using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Win32;
using GunWall.Models;
using GunWall.Services;
using GunWall.Services.Wfp;

namespace GunWall;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    // The engine in this process (stage 4a, 0.99.206). The window talks to it only
    // through IEngine (_firewall); what hosts the engine - start-up, detection,
    // enforcement, timers - uses _engineLocal directly. In 4b an installed copy's
    // window switches _firewall to the background service and stops hosting.
    private readonly FirewallManager _engineLocal = new();

    // The background service's engine, when this window uses the service
    // (stage 4b, 0.99.208; the default since 0.99.224). Then the service keeps the
    // engine while the window is open, every call goes over the engine pipe, and
    // _engineLocal is only a read-only copy of the profile for what the window
    // does itself (GeoIP lookups, exports). Null: the window runs the engine.
    private IEngine? _remote = ((App)Application.Current).TakeRemoteEngine();
    private bool Remote => _remote != null;
    private IEngine _firewall => _remote ?? _engineLocal;
    private readonly NetworkMonitor _monitor = new();
    private readonly ProcessService _processes = new();

    private readonly ObservableCollection<AppInfo> _apps = new();
    private readonly ObservableCollection<ConnectionInfo> _connections = new();
    private readonly ObservableCollection<NetActivityEvent> _activity = new();
    private readonly ObservableCollection<PacketLogEntry> _packets = new();
    private readonly RangeObservableCollection<ServicesService.ServiceItem> _services = new();
    private readonly RangeObservableCollection<NetworkScanner.Device> _devices = new();
    private readonly NetworkStatsService _stats = new();
    private readonly AppUsageService _usage = new();   // approximate per-app data usage
    // In the data folder, not beside the executable. This is the user's traffic
    // history: written there it was destroyed by every upgrade that replaced the
    // application, and left behind by every uninstall.
    // 0.99.229: the window's own folder - %LocalAppData%\GunWall when it runs as the
    // signed-in user (it cannot write the data folder), else the data folder.
    private static string UsageHistoryPath =>
        Services.ProfilePaths.WindowFileIn("usage-history.json");
    private static string KnownFilesPath =>
        Services.ProfilePaths.WindowFileIn("known-files.json");
    private readonly RangeObservableCollection<CountryStat> _trafficCountries = new();
    private readonly RangeObservableCollection<AppStat> _trafficApps = new();

    // §3 GunWall's own local DNS resolver (loopback only; never touches system DNS).
    private readonly DnsResolver _dnsResolver = new();
    private readonly Services.DnsEventMonitorService _dnsObserver = new();
    private readonly ObservableCollection<DnsLogEntry> _dnsLog = new();
    private bool _dnsVisible;
    private const int MaxDnsLog = 500;

    // §VT automatic VirusTotal checks: queue of exe paths awaiting a lookup, and a
    // guard so each version of a file (path and hash) queues once.
    private readonly Queue<string> _vtQueue = new();
    private readonly HashSet<string> _vtQueued = new(StringComparer.OrdinalIgnoreCase);

    // §6 domain heuristics: notify once per suspicious-looking domain.
    private readonly HashSet<string> _dgaSeen = new(StringComparer.OrdinalIgnoreCase);

    // §13 notification center: session-scoped list + unread badge on the sidebar.
    private readonly ObservableCollection<AppNotification> _notifications = new();
    private int _unreadNotifications;
    private bool _alertsVisible;
    private const int MaxNotifications = 200;
    private bool? _lastNotifiedProtection;
    private bool? _lastNotifiedLockdown;

    private const int GraphPoints = 60;
    private readonly double[] _downSeries = new double[GraphPoints];
    private readonly double[] _upSeries = new double[GraphPoints];
    // Live graph sampler: reads NIC byte counters every 250ms (cheap — they're just
    // counters) so the graph's leading edge updates in near-real-time, 4x faster
    // than the 1s stats loop. 240 points x 250ms = the same 60s window.
    private const int GraphFinePoints = 240;

    /// <summary>Height reserved at the bottom of the graph canvas for the time
    /// axis. The plot, the baseline and the cursor line all stop above it.
    ///
    /// Until 0.99.73 there was no band: the series were drawn to the full canvas
    /// height, the baseline sat at h-1, and the labels were placed at h-15 —
    /// inside the plot, with the trace running straight through the digits. The
    /// labels were positioned relative to the same height the chart was drawn
    /// into, which is not a reserved band, it is an overlap expressed as an
    /// offset. Same shape as the connection prompt's actions row: alignment
    /// inside a shared area is not a claim on space.</summary>
    private const double GraphAxisBand = 22;
    private readonly double[] _gDown = new double[GraphFinePoints];

    // Phase 4: footer session counters + graph hover state
    private double _sessionDownBytes, _sessionUpBytes;
    private DateTime _lastThroughputSample;
    private double _lastTickDt = 1.0; // real spacing of the last sample tick
    private readonly Dictionary<string, string> _hostDisplayNames = new(StringComparer.OrdinalIgnoreCase);
    private double? _graphHoverX;
    private readonly double[] _gUp = new double[GraphFinePoints];
    private System.Windows.Threading.DispatcherTimer? _graphTimer;
    private long _gLastRx = -1, _gLastTx;
    private DateTime _gLastAt;
    // Between samples a single shared TranslateTransform slides the geometry left
    // (the "train"); the per-sample rebuild keeps the tip alive.
    private readonly TranslateTransform _graphScroll = new();
    private DateTime _lastGraphSample = DateTime.MinValue;
    private double _graphInterval = 250.0;
    private double _graphStepX;

    private long _lastRx = -1, _lastTx = -1;
    private DateTime _lastSample = DateTime.MinValue;
    private bool _engineReady;

    // Background sampling
    private CancellationTokenSource? _cts;
    private volatile int _intervalMs = 1000;

    // Sampling-pipeline health (surfaced in diagnostics so a stalled/erroring loop
    // is visible instead of silently emptying the Connections/Traffic panels).
    private long _sampleTicks;
    private int _sampleErrors;
    private string _lastSampleError = "";
    private readonly Dictionary<string, int> _stepErr = new();
    private string _appFilter = "";
    private string _connFilter = "";
    private bool _showAllApps;
    private int _lastStoreCount = -1;

    // Activity feed bookkeeping
    private readonly HashSet<string> _seenConnections = new();
    private const int MaxActivity = 300;
    private const int MaxPackets = 1000;

    // Connection alerts (a connection popup)
    private readonly Queue<AlertWindow.AlertInfo> _alertQueue = new();
    private bool _alertOpen;
    // Which apps to prompt for, once per session, and the seeding of monitoring
    // mode: GunWall.Core's ConnectionDetector (0.99.191). Reset when strict mode
    // is toggled so a fresh takeover re-prompts everything.
    // Detection - the 300 ms poll, kernel events and their crash guard - runs in
    // GunWall.Core's DetectionHost (0.99.198), deciding on this window's UI thread
    // exactly as before; the window only shows what it reports.
    private DetectionHost? _detectionHost;
    private DetectionHost _detection
    {
        get
        {
            if (_detectionHost == null)
            {
                _detectionHost = new DetectionHost(_engineLocal, _monitor, _processes,
                    new System.Windows.Threading.DispatcherSynchronizationContext(Dispatcher),
                    () => _engineReady, Environment.ProcessPath, Environment.SystemDirectory);
                _detectionHost.Detected += ShowDetection;
                _detectionHost.Polled += ExpireReviewWindow;
            }
            return _detectionHost;
        }
    }
    private ConnectionDetector _detector => _detection.Detector;

    // Session data totals
    private long _sessionStartRx = -1, _sessionStartTx = -1;

    // Tray
    private System.Windows.Forms.NotifyIcon? _tray;

    // Latest snapshot kept for instant re-filtering when search text changes.
    private List<ConnectionInfo> _lastConns = new();
    /// <summary>True while RebuildConnList is swapping the rows. The list clears
    /// and refills every sample, which deselects transiently, so a null selection
    /// during a rebuild is noise - only one that survives the rebuild is real.</summary>
    private bool _connRebuilding;
    private Dictionary<int, (string Name, string Path)> _lastProcs = new();

    // ---- ETW per-app byte meter (experimental; approximation is the fallback)
    // The ETW byte meter: in this process when it runs the firewall, in the service
    // when it uses it (0.99.229 - a kernel trace needs administrator rights).
    private IByteMeter? _etwMeter;
    private bool _etwDegraded;      // watchdog tripped: session up but no events
    private int _etwIdleTicks;      // consecutive ticks with NIC bytes but no events
    private long _etwLastEvents;    // watchdog comparison point
    private long _etwHealthPrev;    // for the events/sec readout

    public MainWindow()
    {
        // The first list of processes is the slow part of the first data, and needs no window (0.99.270).
        _ = Task.Run(() => { try { _processes.SnapshotProcesses(); } catch { } });
        InitializeComponent();
        if (_remote is not null)
        {
            _engineLocal.ReadOnlyStore = true;   // the service owns the profile
            AttachRemote(_remote);
        }
        AppsList.ItemsSource = _apps;
        ConnList.ItemsSource = _connections;
        ActivityList.ItemsSource = _activity;
        PacketsList.ItemsSource = _packets;
        HistoryList.ItemsSource = _history;
        TrafficCountries.ItemsSource = _trafficCountries;
        TrafficApps.ItemsSource = _trafficApps;
        TrafficMapView.HoverMoved += TrafficMap_HoverMoved;
        UpdateMapLegend();
        DnsLog.ItemsSource = _dnsLog;
        // Carry across anything an older build wrote beside the executable, before
        // anything reads or overwrites it. Copies, and never over a newer file.
        // The vendor database is no longer loaded here: see LoadVendorDatabase. The
        // scanner gets the instance now; its tables arrive when the load finishes.
        Services.NetworkScanner.Oui = _oui;
        Services.NetworkScanner.NoteLookup = m => _firewall.GetDeviceNote(m);
        // Shown from the start. Without this the label stays empty until someone
        // downloads, which reads as a broken control rather than an empty table.
        Dispatcher.BeginInvoke(new Action(RefreshOuiStatus));

        Services.ProfilePaths.MigrateStrayFile("usage-history.json");
        Services.ProfilePaths.MigrateStrayFile("dns-blocklist-preset.txt");

        // One source: UpdateService.CurrentVersion, which the version check
        // already compares against and which the check suite keeps in step with
        // the other three files. A literal here would be a fifth place to forget.
        if (SidebarVersion != null)
            SidebarVersion.Text = "v" + Services.UpdateService.CurrentVersion;

        _dnsResolver.Query += OnDnsQuery;
        // Lets the resolver name the enforcement posture in its own results, so a
        // self-check line still means something when it is read months later in a
        // bundle with no memory of what was switched on at the time.
        // The manager decides whether a shared address may be blocked; only the
        // resolver knows what is on the blocklist. Handing the test across keeps
        // the two from reaching into each other.
        // A window using the service subscribes in AttachRemote, once per connection.
        if (!Remote) _firewall.ProtectionChanged += OnProtectionChanged;
        _engineLocal.DomainBlockTest = n => { try { return _dnsResolver.IsBlocked(n); } catch { return false; } };
        _engineLocal.DomainForceTest = n => { try { return _dnsResolver.IsForced(n); } catch { return false; } };
        _dnsResolver.PostureProbe = () =>
            _firewall.StrictMode ? "protection ON" : "protection OFF";
        AlertsList.ItemsSource = _notifications;
        ServicesList.ItemsSource = _services;
        DevicesList.ItemsSource = _devices;
        Loaded += OnLoaded;
        StateChanged += OnStateChanged;
        IsVisibleChanged += (_, _) => OnScreenChanged();   // tray hide / show
        // The logo builds itself when the window appears - a fresh start or opening
        // from the tray; not a silent start to the tray (never visible) (0.99.220).
        IsVisibleChanged += (_, e) => { if (e.NewValue is true) PlayLogoIntro(); };
        Closing += OnClosing;
        Closed += OnClosed;
    }

    // True only when the user explicitly chooses Exit (tray menu / dialog), so
    // the X button can be redirected to "hide to tray" instead of quitting.
    private bool _reallyExit;

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_reallyExit)
        {
            // Belt-and-braces for the removed routing feature: if a redirect from
            // an older version somehow survived to here, undo it rather than
            // leaving the machine pointing at a resolver that is shutting down.
            try
            {
                if (_firewall.DnsRedirectActive)
                {
                    DnsService.RestoreAdapters(_firewall.DnsSavedAdapters);
                    _firewall.SaveDnsRedirectState(false, false, null);
                }
            }
            catch { }
            try { _dnsResolver.Stop(); } catch { }
            try { _usage.SaveTo(UsageHistoryPath); } catch { }
            try { _etwMeter?.Stop(); } catch { } // stop the OS-level ETW session
            try { _dnsObserver.Stop(); } catch { }
            return; // genuine exit — let it close
        }

        // The X button hides to tray instead of exiting. This keeps the UI one
        // click away while the firewall stays active, so the user is never left
        // with traffic blocked and no way to manage it. A balloon explains it
        // the first time.
        e.Cancel = true;
        Hide();
        ShowTrayHint();
    }

    /// <summary>Once per session, when the window first goes to the tray (closed or
    /// minimised): GunWall's own notice, not a Windows balloon (0.99.235).</summary>
    private bool _startMinimising;

    private void ShowTrayHint()
    {
        if (_tray == null || _trayHintShown || _reallyExit) return;
        _trayHintShown = true;
        ToastWindow.Show("GunWall is still running",
            _firewall.StrictMode
                ? "The firewall stays active here. Right-click the tray icon to open or exit."
                : "GunWall keeps running in the tray. Right-click to open or exit.",
            "info", RestoreFromTray);
    }

    private bool _trayHintShown;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Services.PerfMonitor.MarkStartup("window");
        // The store must be read before any setting is used. Until it is,
        // _data is a default-constructed StoreData and every property returns
        // its DEFAULT - silently. This line read ThemeDark thirty lines above
        // the Initialize() call that loads the store, so every launch applied
        // the default theme (dark) no matter what had been saved. Reported as
        // the theme not being remembered across restarts.
        //
        // The load is not moved later and Initialize() is not moved earlier:
        // the theme has to be applied before the window paints, and Initialize()
        // opens the WFP engine and loads a GeoIP table first. Painting dark and
        // then flipping to light seconds later is a worse defect than the one
        // being fixed. EnsureSettingsLoaded() is idempotent, so this costs one
        // file read and Initialize() still owns everything else.
        if (!Remote) ClaimEngine();
        while (true)
        {
            try { _firewall.EnsureSettingsLoaded(); break; }
            catch (ProfileInUseException ex)
            {
                Services.DiagnosticLog.Log("Startup: " + ex.Message + " Asking whether to try again.");
                if (ThemedMessageBox.Show("Another program is holding GunWall's profile, so GunWall cannot read your rules.\n\n"
                        + "Your rules are safe and nothing was changed. A backup or a virus scan usually lets go after a moment. "
                        + "If this does not end, restart the PC.",
                        "GunWall", MessageBoxButton.YesNo, MessageBoxImage.Warning, "Try again", "Exit") != MessageBoxResult.Yes)
                    Environment.Exit(0);
            }
        }
        _ = Task.Run(() => Services.KnownFiles.Load(KnownFilesPath));   // publishers from last time, until checked again
        // Timed work (temporary-block expiry, the end of a pause) runs here on the
        // UI thread, where every other engine call runs - not on the thread pool.
        _engineLocal.TimerContext = System.Threading.SynchronizationContext.Current;
        bool dark = _firewall.ThemeDark;
        if (ThemeToggle != null) ThemeToggle.IsChecked = !dark; // checked = light
        ApplyTheme(dark);

        SetupTray();

        try
        {
            // The service already runs the engine for a window that uses it.
            if (!Remote) _engineLocal.Initialize();
            Services.PerfMonitor.MarkStartup("engine");
            Services.PerfMonitor.Start();     // five-minute performance summary
            StartUiLagProbe();                // freezes caught as they happen
            FillAppCachesInBackground(DistinctPaths(_firewall.GetRules().Select(r => r.ExecutablePath)));
            _engineReady = true;
            UpdateAway();   // started minimised: the away summary counts from here (0.99.241)
            WarmMenusSoon();
            WarmPagesSoon();   // first visits to pages without the layout pause (0.99.244)

            // AFTER Initialize(), because that is where the store is read. Placed
            // above it in 0.99.93 and 0.99.94, which is why the reconcile kept
            // seeing an empty store and declining to act - the safety guard fired
            // every single run, so the feature never ran at all.
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    // Orphans out, filtering restored after a reboot, own permit and
                    // service blocks re-asserted, dead rules pruned - shared with the
                    // background service (EngineStartup, 0.99.199; the reasons for
                    // each step are recorded there).
                    if (!Remote && EngineStartup.RestoreAndReconcile(_engineLocal) > 0)
                        Dispatcher.Invoke(() => { try { RebuildAppsList(); } catch { } });
                }
                catch (Exception ex) { Services.DiagnosticLog.LogException("StartupReconcile", ex); }
                // A pause saved by the last run (0.99.203): finished on time, or
                // protection put back if it ended while nothing ran. After the
                // restore, and on the UI thread like every other protection change.
                Dispatcher.Invoke(() =>
                {
                    try
                    {
                        string snooze = Remote ? "" : _engineLocal.ReconcileSnooze();
                        if (snooze.Length > 0) Services.DiagnosticLog.Log("Startup: " + snooze);
                        UpdateSnoozeUi();
                        SyncLockdownButton();
                    }
                    catch (Exception ex) { Services.DiagnosticLog.LogException("ReconcileSnooze", ex); }
                });
                // GeoIP after the restore (0.99.158): inside Initialize it took 6.2 s at
                // cold boot, ahead of the restore. Country and ASN blocks lose nothing:
                // a connection seen before the tables arrive matches no rule and is not
                // marked handled, so the next snapshot checks it again. The tables are
                // installed by a single reference write, so lookups racing the load see
                // the old table or the new, never a mix.
                try
                {
                    if (Remote) UseGeoFromService();   // no tables of its own (0.99.233)
                    else _firewall.LoadGeoIp();
                    Dispatcher.BeginInvoke(new Action(() => { try { RefreshAdditionalDataUi(); } catch { } }));
                }
                catch (Exception ex) { Services.DiagnosticLog.LogException("StartupGeoIp", ex); }
                // The vendor database is loaded when a network scan needs it (0.99.233):
                // only the scanner uses it, and it held ~7 MB all session for nothing.
                try { _firewall.WarmBlocklistDomains(); } catch { }   // the Security tab draws without parsing
            });
            _firewall.LoadCategoryColors();      // apply any customised category dot colors
            if (!Remote) EngineStartup.AfterInitialize(_engineLocal); // timed blocks, launch backup, blocklist migration - shared with the service
            // The window's own folder (0.99.229): the data folder as administrator,
            // %LocalAppData%\GunWall as the signed-in user - it cannot write the other.
            Services.DiagnosticLog.Init(Services.ProfilePaths.WindowFolder);
            Services.DiagnosticLog.Log($"Window: running {(Services.Elevation.IsElevated ? "as administrator" : "as the signed-in user (no administrator rights)")}; its log is in {Services.ProfilePaths.WindowFolder}.");
            Services.DiagnosticLog.Log($"GunWall {Services.UpdateService.CurrentVersion} loaded. Engine started: {(Remote ? "in the background service (this window uses it)" : (_engineLocal.EngineHandle != IntPtr.Zero).ToString())}.");

            // Auto-refresh views when the network changes (Wi-Fi switch, VPN up/down).
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += (_, _) =>
                Dispatcher.Invoke(() => { try { RebuildConnList(); RebuildAppsList(); } catch { } });
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += (_, _) =>
                Dispatcher.Invoke(() => { try { RebuildConnList(); } catch { } });
            SetEngineStatus("Engine: active");
            SyncLockdownButton();
            _suppressModeEvent = true;
            AlertsCheck.IsChecked = _firewall.AlertsEnabled;
            StartMinimizedCheck.IsChecked = _firewall.StartMinimized;
            // Moving from the elevated task to this user's Run key (0.99.229): once,
            // when run-at-startup is on and the key is not there yet.
            if (Remote && _firewall.RunAtStartup && !StartupService.IsRunKeySet())
            {
                bool moved = StartupService.SetRunKey(true);
                Services.DiagnosticLog.Log($"Startup: run at sign-in moved to this user's Run key ({(moved ? "done" : "FAILED")}) - GunWall opens without administrator rights now.");
            }
            // The elevated sign-in task older versions made goes, every time this window
            // uses the service (0.99.231). 0.99.229-230 removed it only when the Run key
            // had to be created - on a PC where the key was already there, the task
            // stayed and started the window as administrator after a reboot.
            if (Remote) RemoveOldStartupTaskOnce();
            // A window that runs the firewall itself starts through a task with administrator
            // rights: only for a copy other programs cannot change (0.99.269).
            RunAtStartupCheck.IsEnabled = Remote || StartupService.MayUseTask(Environment.ProcessPath);
            RunAtStartupCheck.IsChecked = Remote ? StartupService.IsRunKeySet() || _firewall.RunAtStartup
                : _firewall.RunAtStartup && RunAtStartupCheck.IsEnabled;
            if (!Remote && StartupService.RemoveUnsafeTask())
            {
                _firewall.RecordRunAtStartup(false);
                const string title = "GunWall no longer starts with Windows", why = "Other programs can change this copy. See the (i) in Settings, Preferences.";
                Notify("warn", title, why, "protection");
                ToastWindow.Show(title, why, "warn", onClick: () => OpenAt("Settings"));
            }
            if (EventLogCheck != null) EventLogCheck.IsChecked = _firewall.EventLogEnabled;
            if (NotifSoundCheck != null) NotifSoundCheck.IsChecked = _firewall.NotificationSound;
            if (TrayNotifCheck != null) TrayNotifCheck.IsChecked = _firewall.TrayNotifications;
            var muted = _firewall.MutedAlertCategories;
            if (AlertCatSecurityCheck != null) AlertCatSecurityCheck.IsChecked = !muted.Contains("security");
            if (AlertCatProtectionCheck != null) AlertCatProtectionCheck.IsChecked = !muted.Contains("protection");
            if (AlertCatNetworkCheck != null) AlertCatNetworkCheck.IsChecked = !muted.Contains("network");
            if (AlertCatRulesCheck != null) AlertCatRulesCheck.IsChecked = !muted.Contains("rules");
            if (TraySingleClickCheck != null) TraySingleClickCheck.IsChecked = _firewall.TraySingleClick;
            if (TamperWatchCheck != null) TamperWatchCheck.IsChecked = _firewall.TamperWatchEnabled;
            SelectZoomItem(_firewall.UiZoomPercent);
            ApplyUiZoom();
            if (AppIconSizeCombo != null)
                AppIconSizeCombo.SelectedIndex = _firewall.AppIconSize switch { 16 => 0, 32 => 2, _ => 1 };
            ApplyAppIconSize();
            if (PacketLogFileCheck != null) PacketLogFileCheck.IsChecked = _firewall.PacketFileLogging;
            if (PopupTimeoutCombo != null)
                PopupTimeoutCombo.SelectedIndex = _firewall.PopupTimeoutSeconds switch
                {
                    0 => 0, 15 => 1, 30 => 2, 60 => 3, _ => 0
                };
            if (PopupDefaultCombo != null)
                PopupDefaultCombo.SelectedIndex = _firewall.PopupDefaultAllow ? 1 : 0;
            if (AutoBackupCheck != null) AutoBackupCheck.IsChecked = _firewall.AutoBackup;
            if (VtKeyStatus != null) VtKeyStatus.Text = VtKeyStatusText();
            RefreshAdditionalDataUi();
            // After an upgrade the profile still records the release that was just
            // installed. Cleared before painting, or the new version starts yellow
            // and offers to install itself.
            _firewall.ClearStalePendingUpdate();
            _firewall.CleanUpdateFolder();
            RefreshUpdatesUi();
            RefreshBackgroundServiceUi();
            RefreshProtectSettingsUi();
            AlwaysOnTopCheck.IsChecked = _firewall.AlwaysOnTop;
            HashesCheck.IsChecked = _firewall.HashesEnabled;
            ExperimentalEventsCheck.IsChecked = _firewall.ExperimentalEvents;
            if (EtwMeterCheck != null) EtwMeterCheck.IsChecked = _firewall.EtwMeterEnabled;
            UploadAlertCheck.IsChecked = _firewall.UploadAlertMB > 0;
            SiteNoticeCheck.IsChecked = _firewall.SiteNoticesOn;
            UploadAlertCombo.SelectedIndex = _firewall.UploadAlertMB switch { 100 => 0, 1024 => 2, _ => 1 };
            if (FullscreenSilentCheck != null) FullscreenSilentCheck.IsChecked = _firewall.FullscreenSilent;
            if (AutoAllowCoreCheck != null) AutoAllowCoreCheck.IsChecked = _firewall.AutoAllowCoreWindows;
            if (GroupPromptsCheck != null) GroupPromptsCheck.IsChecked = _firewall.GroupPrompts;
            if (ConfirmClearCheck != null) ConfirmClearCheck.IsChecked = _firewall.ConfirmClearLogs;
            if (ConfirmExitCheck != null) ConfirmExitCheck.IsChecked = _firewall.AlwaysConfirmExit;
            if (KeepUnusedCheck != null) KeepUnusedCheck.IsChecked = _firewall.KeepUnusedApps;
            if (MaxLogEntriesCombo != null)
                MaxLogEntriesCombo.SelectedIndex = _firewall.MaxLogEntries switch
                { 500 => 0, 1000 => 1, 5000 => 2, 0 => 3, _ => 1 };
            if (MaxLogFileCombo != null)
                MaxLogFileCombo.SelectedIndex = _firewall.MaxLogFileMB switch
                { 2 => 0, 5 => 1, 20 => 2, 50 => 3, _ => 1 };
            PopulateColorUi();
            PopulateFontChoice();
            ApplyUiFont(_firewall.UiFontFamily);
            // A window running its own engine works out how the custom list is
            // enforced here; with the background service, the service did at start.
            try { if (!Remote && _firewall.CustomDomainCount > 0) _firewall.RebuildHostsBlock(); } catch { }
            UpdateCustomListStatus(); // §5 reflect any saved custom blocklist file
            RefreshCustomListIfChanged();
            RefreshEntityRules();     // §1 render saved country/continent/ASN rules + GeoIP status
            try
            {
                var fadeIn = new System.Windows.Media.Animation.DoubleAnimation(0.0, 1.0,
                    TimeSpan.FromMilliseconds(260))
                { EasingFunction = new System.Windows.Media.Animation.CubicEase() };
                BeginAnimation(OpacityProperty, fadeIn);
            }
            catch { }

            // Timer first, then the hook decides whether it runs - the hook used to
            // run before the timer existed, and the timer was then started
            // unconditionally whatever the window's state.
            _graphTimer = new System.Windows.Threading.DispatcherTimer
            { Interval = TimeSpan.FromMilliseconds(250) };
            _graphTimer.Tick += GraphTimer_Tick;
            UpdateGraphFrameHook();   // frame hook and sampling timer, only while on screen
            InitGeoSourceUi();        // reflect saved GeoIP source (local / API)
            InitDnsPanel();           // §3 reflect saved local-resolver settings
            _usage.LoadFrom(UsageHistoryPath);   // 24h usage survives restarts
            if (_firewall.EtwMeterEnabled) StartEtwMeter(); // precise metering, opt-in
            RefreshProfileCombo();    // §10 reflect saved rule profiles
            _suppressModeEvent = false;
            SyncFirewallToggle();
            if (ApplyButton != null) ApplyButton.IsEnabled = false;

            // Apply window prefs immediately.
            Topmost = _firewall.AlwaysOnTop;
            // The start-up minimise is not someone sending the window away: no tray notice.
            if (_firewall.StartMinimized) { _startMinimising = true; WindowState = WindowState.Minimized; _startMinimising = false; }

            // After the settings block above, so the card reads correct state,
            // and after Initialize() so the store is loaded. The loop waits two
            // minutes before its first check; the first-run offer does not,
            // because it is the one thing a new user should see immediately.
            StartDbRefreshLoop();
            StartUpdateCheckLoop();
            _ = OfferFirstRunDownloadsAsync();

            AboutText.Text = $"GunWall v0.99.283 - free, open-source, no telemetry. " +
                             $"Your profile is saved at: {_firewall.ProfileFolder}";

            // Try event-driven detection (kernel net events). If it starts, it
            // becomes the primary detector and we stop relying on polling for
            // new-app prompts. If it fails on this machine, we silently keep the
            // poll-based detector — no regression.
            if (!Remote) _detection.TryStartEventMonitor();

            if (PacketsSubtitle != null)
            {
                PacketsSubtitle.Text = Remote
                    ? "Live connection events from the background service - allowed and blocked, system services included."
                    : _detection.EventDriven
                    ? "Live connection events from the kernel - allowed and blocked, system services included."
                    : "Kernel events are off; this log fills from polling. Enable event detection in Settings for full coverage.";
            }

            if (_detection.EventsRecovered)
            {
                LogActivity(new NetActivityEvent
                {
                    ProcessName = "GunWall",
                    Detail = "Kernel event detection was auto-disabled after repeated crashes; " +
                             "polling is active. Re-enable in Settings if you want to retry."
                });
                // Also on the Alerts page: without kernel events some new apps are
                // never prompted for, which the activity feed alone hid (0.99.194).
                Notify("warn", "Kernel event detection turned off",
                       "GunWall stopped twice in a row shortly after starting kernel event detection, " +
                       "so it was switched off. Some new applications may not be prompted for until it " +
                       "is turned back on in Settings, Preferences.", "general");
            }
        }
        catch (Exception ex)
        {
            _engineReady = false;
            SetEngineStatus("Engine: unavailable");
            ThemedMessageBox.Show(
                "GunWall could not initialise the Windows Filtering Platform.\n\n" +
                "Make sure you are running as administrator.\n\nDetails: " + ex.Message,
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        _cts = new CancellationTokenSource();
        _ = SampleLoopAsync(_cts.Token);
        if (!Remote) _detection.StartPolling();   // the service detects for a window that uses it
        if (_engineReady) ShowPromptsQueuedByService();
        if (_engineReady) ShowHeldNotices();
        _ = VtLoopAsync(_cts.Token);
        _ = KeepFilesLoopAsync(_cts.Token);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        // Popups open, or waiting their turn, are not answered by exiting (0.99.242):
        // each is asked again when it next connects - queued by the service for the
        // window's next start. Said before the engine below is let go.
        try
        {
            // The waiting ones first: closing the open popup shows the next in line.
            while (_alertQueue.Count > 0) _firewall.AskAgain(_alertQueue.Dequeue().ExePath);
            foreach (var alert in Application.Current?.Windows.OfType<AlertWindow>().ToList() ?? new List<AlertWindow>())
                alert.DismissForExit();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("OnClosed/popups", ex); }
        _cts?.Cancel();
        _dbRefreshCts?.Cancel();
        // Clean exit - clears the crash-guard marker. Not for a window that uses the
        // service: that marker is the service's, and it is still running.
        if (!Remote) _detectionHost?.Dispose();
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
        _engineLocal.Dispose();
        if (_remote is not null) Services.Remote.RemoteEngine.Of(_remote)?.Dispose();
        // Last: the background service takes the engine back the moment this goes.
        try { _engineLock?.Dispose(); } catch { }
        _engineLock = null;
    }

    // ================================================================ sampling
    /// <summary>
    /// The heart of the performance fix: ALL expensive work (process snapshot,
    /// TCP/UDP tables, interface statistics) runs on a background thread via
    /// Task.Run. Only the cheap UI application happens on the dispatcher, so
    /// the window stays perfectly responsive regardless of system load.
    /// </summary>
    // ------------------------------------------- hand-over with the background service
    // Exactly one process runs the engine (EngineOwnership, 0.99.199). The window
    // claims it before reading the profile - the service may have just written to
    // it - and holds it until it exits; the service takes it back then.
    private System.IO.FileStream? _engineLock;

    private void ClaimEngine()
    {
        // Claimed in App.OnStartup, before this window existed (no frozen window
        // while the service hands over); adopted here, before the profile is read.
        try { _engineLock = ((App)Application.Current).TakeEngineLock(); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ClaimEngine", ex); }
        if (_engineLock == null) RetryEngineLockInBackground();
    }

    /// <summary>The claim failed (rare: the service would not stop in time). The
    /// window runs as it always did, and keeps trying for the lock, so the service
    /// can never take the engine while this window is open (reviewed 0.99.199).</summary>
    private void RetryEngineLockInBackground()
    {
        Services.DiagnosticLog.Log("Engine hand-over: the window runs without the engine lock; retrying in the background.");
        string path = Services.ProfilePaths.FileIn(EngineOwnership.LockFileName);
        _ = System.Threading.Tasks.Task.Run(async () =>
        {
            while (true)
            {
                var got = EngineOwnership.TryAcquire(path);
                if (got != null)
                {
                    try
                    {
                        Dispatcher.Invoke(() =>
                        {
                            if (_engineLock == null) _engineLock = got;
                            else got.Dispose();
                        });
                        Services.DiagnosticLog.Log("Engine hand-over: the window now holds the engine lock.");
                    }
                    catch { got.Dispose(); }   // the window closed meanwhile
                    return;
                }
                await System.Threading.Tasks.Task.Delay(2000);
            }
        });
    }

    private bool _startupTaskRemoved;

    /// <summary>The elevated sign-in task older versions created: the service removes
    /// it (the window cannot), once a session.</summary>
    private void RemoveOldStartupTaskOnce()
    {
        if (_startupTaskRemoved || !Remote) return;
        _startupTaskRemoved = true;
        var engine = _firewall;
        _ = System.Threading.Tasks.Task.Run(() =>
        {
            try { engine.RemoveStartupTask(); }   // schtasks in the service: off the UI thread
            catch (Exception ex) { Services.DiagnosticLog.LogException("RemoveStartupTask", ex); }
        });
    }

    /// <summary>What Windows says about the background service, last time asked -
    /// for the Settings box and the diagnostics summary.</summary>
    private string _serviceState = "not checked";

    /// <summary>The Settings box shows what Windows will actually do (start type
    /// read from the SCM), never a stored preference that could disagree with it.</summary>
    private async void RefreshBackgroundServiceUi()
    {
        if (BackgroundServiceCheck == null) return;
        try
        {
            var (installed, enabled, running) = await System.Threading.Tasks.Task.Run(() =>
                (BackgroundServiceControl.IsInstalled(), BackgroundServiceControl.IsEnabled(), BackgroundServiceControl.IsRunning()));
            _serviceState = !installed ? "not installed" : $"{(enabled ? "on" : "off")}, {(running ? "running" : "stopped")}";
            // While this window uses the service, turning the service off would take
            // the firewall away from under it.
            BackgroundServiceCheck.IsEnabled = installed && !Remote;
            BackgroundServiceCheck.IsChecked = installed && enabled;
            if (WindowUsesServiceCheck != null)
            {
                // On by default (0.99.224); it can only apply while the service is on.
                WindowUsesServiceCheck.IsEnabled = installed && enabled;
                WindowUsesServiceCheck.IsChecked = installed && enabled && ServiceMode.Preferred;
            }
            if (WindowUsesServiceStatus != null)
                WindowUsesServiceStatus.Text = Remote
                    ? "On - this window is using the service's firewall."
                    : !(installed && enabled)
                        ? ""
                        : ServiceMode.Preferred
                            ? "On from the next start of GunWall."
                            : "Off - this window runs the firewall itself.";
            if (BackgroundServiceStatus != null)
                BackgroundServiceStatus.Text = !installed
                    ? "Not available in this copy - install GunWall with the installer to use it."
                    : enabled
                        ? (running ? "On - it takes over whenever this window is closed." : "On - it starts with Windows.")
                        : "Off - after you exit, filters keep enforcing but nothing watches for new programs.";
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("RefreshBackgroundServiceUi", ex); }
    }

    private void WindowUsesServiceCheck_Click(object sender, RoutedEventArgs e)
    {
        if (WindowUsesServiceCheck == null) return;
        bool want = WindowUsesServiceCheck.IsChecked == true;
        if (Services.Elevation.IsElevated) ServiceMode.Set(want);
        else
        {
            // The choice is a file in the data folder: written as administrator (0.99.229).
            int code = Services.Elevation.RunSelfElevated(want ? "--elevated uses-service-on" : "--elevated uses-service-off", TimeSpan.FromSeconds(60));
            if (code != 0)
            {
                WindowUsesServiceCheck.IsChecked = !want;
                if (WindowUsesServiceStatus != null)
                    WindowUsesServiceStatus.Text = code == Services.Elevation.Cancelled
                        ? "Not changed - administrator approval was declined."
                        : $"Not changed (code {code}).";
                return;
            }
        }
        Services.DiagnosticLog.Log($"Window uses the background service: turned {(want ? "on (the default)" : "off - the window will run the firewall itself")} in Settings (from the next start).");
        if (WindowUsesServiceStatus != null)
            WindowUsesServiceStatus.Text = want == Remote
                ? (Remote ? "On - this window is using the service's firewall." : "")
                : "Restart GunWall to apply (Exit from the tray, then open it again).";
    }

    // ================================================================ stage 4c (0.99.229)

    /// <summary>The banner at the top of every page while the service is stopped.</summary>
    private void ShowServiceStoppedBanner(bool show)
    {
        if (ServiceStoppedBanner == null) return;
        ServiceStoppedBanner.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show && ServiceStartBtn != null) { ServiceStartBtn.IsEnabled = true; ServiceStartBtn.Content = "Start it"; }
    }

    /// <summary>"Start it": the service started as administrator (one UAC); the
    /// reconnect loop - started again if it had given up - connects when it is up.</summary>
    private async void ServiceStart_Click(object sender, RoutedEventArgs e)
    {
        if (ServiceStartBtn == null) return;
        ServiceStartBtn.IsEnabled = false;
        ServiceStartBtn.Content = "Starting...";
        int code = await System.Threading.Tasks.Task.Run(() =>
            Services.Elevation.RunSelfElevated("--elevated start-service", TimeSpan.FromSeconds(90)));
        Services.DiagnosticLog.Log($"Engine: Start it pressed - start-service finished with code {code}.");
        if (code == Services.Elevation.Cancelled || code != 0)
        {
            ServiceStartBtn.IsEnabled = true;
            ServiceStartBtn.Content = "Start it";
            if (ServiceStoppedText != null)
                ServiceStoppedText.Text = code == Services.Elevation.Cancelled
                    ? "Not started - administrator approval was declined. Your filters keep enforcing; press Start it to try again."
                    : $"The service did not start (code {code}). Your filters keep enforcing. Try again, or restart Windows.";
            return;
        }
        ServiceStartBtn.Content = "Connecting...";
        _ = ReconnectToServiceAsync();   // no-op when the loop is still running
    }

    private bool _unlocking;

    /// <summary>
    /// A change was refused: Protect settings is on and it loosens protection. Asks
    /// Windows for administrator approval through "GunWall.exe --authorize" (one UAC);
    /// the service then allows such changes from this window for 5 minutes, and
    /// RemoteEngine sends the change again. On the UI thread; from elsewhere it waits
    /// for it, at most two minutes, so a busy UI can never deadlock the caller.
    /// </summary>
    private bool RequestSettingsUnlock(string member)
    {
        if (!Dispatcher.CheckAccess())
            return Dispatcher.Invoke(() => RequestSettingsUnlock(member), System.Windows.Threading.DispatcherPriority.Send,
                                     System.Threading.CancellationToken.None, TimeSpan.FromMinutes(2));
        if (_unlocking) return false;   // one approval at a time
        _unlocking = true;
        try
        {
            Services.DiagnosticLog.Log($"Protect settings: {member} loosens protection - asking Windows for administrator approval.");
            string nonce = _firewall.BeginSettingsUnlock();
            if (nonce.Length == 0) return false;
            int code = Services.Elevation.RunSelfElevated("--authorize " + nonce, TimeSpan.FromSeconds(120));
            bool ok = code == 0;
            Services.DiagnosticLog.Log(ok ? "Protect settings: unlocked for 5 minutes."
                                          : $"Protect settings: not unlocked ({(code == Services.Elevation.Cancelled ? "approval declined" : "code " + code)}).");
            if (ok) Notify("info", "Settings unlocked for 5 minutes",
                           "Changes that loosen protection are allowed until then, or until you close GunWall.", "protection");
            RefreshProtectSettingsUi();
            return ok;
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("RequestSettingsUnlock", ex);
            return false;
        }
        finally { _unlocking = false; }
    }

    private System.Windows.Threading.DispatcherTimer? _unlockTimer;

    /// <summary>Settings: the switch, "Locked" / "Unlocked - 4 min left", Lock now.
    /// Only meaningful while this window uses the service.</summary>
    private void RefreshProtectSettingsUi()
    {
        if (ProtectSettingsCheck == null || ProtectSettingsStatus == null) return;
        try
        {
            bool on = _firewall.ProtectSettings;
            ProtectSettingsCheck.IsChecked = on;
            ProtectSettingsCheck.IsEnabled = Remote && !_serviceLost;
            int left = Remote && !_serviceLost ? _firewall.SettingsUnlockSecondsLeft() : -1;
            ProtectSettingsStatus.Text = !Remote
                ? "Applies when this window uses the background service (it runs as administrator now)."
                : !on ? "Off - GunWall's window can change everything without asking."
                : left > 0 ? $"Unlocked - {Math.Max(1, (left + 59) / 60)} min left, or until you close GunWall."
                : "On - loosening changes ask for administrator approval first.";
            if (LockSettingsNowBtn != null)
                LockSettingsNowBtn.Visibility = on && left > 0 ? Visibility.Visible : Visibility.Collapsed;
            // While unlocked, the minutes count down on the page.
            if (on && left > 0 && _unlockTimer == null)
            {
                _unlockTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
                _unlockTimer.Tick += (_, _) => RefreshProtectSettingsUi();
                _unlockTimer.Start();
            }
            else if (!(on && left > 0) && _unlockTimer != null) { _unlockTimer.Stop(); _unlockTimer = null; }
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("RefreshProtectSettingsUi", ex); }
    }

    private void ProtectSettingsCheck_Click(object sender, RoutedEventArgs e)
    {
        if (ProtectSettingsCheck == null) return;
        bool want = ProtectSettingsCheck.IsChecked == true;
        try { _firewall.SetProtectSettings(want); }   // off loosens: asks for approval (RequestSettingsUnlock)
        catch (Services.Remote.SettingsLockedException) { Services.DiagnosticLog.Log("Protect settings: not turned off - approval not given."); }
        catch (Exception ex) { ShowError(ex); }
        RefreshProtectSettingsUi();
    }

    private void LockSettingsNow_Click(object sender, RoutedEventArgs e)
    {
        try { _firewall.LockSettingsNow(); } catch (Exception ex) { ShowError(ex); }
        RefreshProtectSettingsUi();
    }

    /// <summary>The service went away while this window was using it (stopped,
    /// crashed, an update). The window cannot run the firewall mid-session from
    /// here, so it says so plainly; restarting GunWall reconnects or, failing
    /// that, runs the firewall in the window.</summary>
    private void OnServiceLost()
    {
        // The wait starts FIRST (0.99.211). In 0.99.209-210 the notice below threw
        // (it read a list from the service that had just gone), and the reconnect
        // after it never started - the window stayed "No control" until restarted.
        _engineReady = false;
        _serviceLost = true;
        Services.DiagnosticLog.Log("Engine: the background service went away while this window was using it - waiting for it to come back.");
        _ = ReconnectToServiceAsync();
        try { ShowServiceStoppedBanner(true); } catch { }
        try { SetEngineStatus("Engine: service stopped - reconnecting"); } catch { }
        try { SyncFirewallToggle(); } catch { /* the last state the service sent */ }
        _filtersCounted = null;
        RefreshSecurityCheck();
        try
        {
            Notify("warn", "GunWall's background service stopped",
                   "This window was using it for the firewall. Your filters keep enforcing. GunWall reconnects by itself "
                   + "when the service is back.", "protection");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("OnServiceLost", ex); }
    }

    /// <summary>Service mode, and the service went away: the window waits for it
    /// and says so - not "Run as administrator", which is the portable copy's
    /// state (0.99.211).</summary>
    private volatile bool _serviceLost;

    /// <summary>Wires a connection to the service's engine into this window - at
    /// start, and again after the service came back (0.99.209).</summary>
    private void AttachRemote(IEngine engine)
    {
        if (Services.Remote.RemoteEngine.Of(engine) is not { } remote) return;
        remote.EventContext = new System.Windows.Threading.DispatcherSynchronizationContext(Dispatcher);
        remote.LocalFallback = _engineLocal;
        remote.ReloadLocal = _engineLocal.ReloadStoreFromDisk;
        remote.PrefetchLocal = _engineLocal.PrefetchStoreFromDisk;   // parsed off this thread (0.99.245)
        remote.Detected += r => ShowDetection(r, "background service");
        remote.Notice += ShowNotice;
        remote.Disconnected += OnServiceLost;
        remote.UnlockRequested = RequestSettingsUnlock;   // Protect settings (0.99.229)
        engine.ProtectionChanged += OnProtectionChanged;
        // Lost between connecting and here: the event has already gone by.
        if (remote.IsClosed) Dispatcher.BeginInvoke(new Action(OnServiceLost));
    }

    private int _reconnecting;

    /// <summary>
    /// The service went away under this window: wait for it to come back and
    /// connect again (0.99.209). It asks "ready" - no side effects - rather than
    /// "attach", which counts as a request to hand the engine over and would hold
    /// a starting service back. Ten minutes, then it stops asking and says so.
    /// </summary>
    private async System.Threading.Tasks.Task ReconnectToServiceAsync()
    {
        if (System.Threading.Interlocked.Exchange(ref _reconnecting, 1) == 1) return;
        try
        {
            var until = DateTime.UtcNow.AddMinutes(10);
            int attempt = 0;
            string lastOutcome = "";
            while (DateTime.UtcNow < until)
            {
                await System.Threading.Tasks.Task.Delay(2000);
                attempt++;
                var (next, outcome) = await System.Threading.Tasks.Task.Run<(IEngine?, string)>(() =>
                {
                    try
                    {
                        // As the signed-in user (0.99.229) the hand-over pipe is out of
                        // reach (administrators only): try the engine pipe itself,
                        // checking that the service serves it.
                        if (!Services.Elevation.IsElevated)
                        {
                            var direct = App.TryConnectService(out string why);
                            return (direct, direct != null ? "connected" : why);
                        }
                        string? answer = EngineOwnership.Ask(EngineOwnership.PipeName, "ready", TimeSpan.FromSeconds(3));
                        if (answer != "ready") return (null, answer == null ? "service not answering" : "service answered '" + answer + "'");
                        return (Services.Remote.RemoteEngine.Connect(Services.UpdateService.CurrentVersion, null), "connected");
                    }
                    catch (Exception ex) { return (null, $"connect failed: {ex.GetType().Name}: {ex.Message}"); }
                });
                // Each change of outcome is logged, so a reconnect that never
                // happens says why (0.99.211) - 0.99.209-210 logged nothing.
                if (next == null)
                {
                    if (outcome != lastOutcome)
                        Services.DiagnosticLog.Log($"Engine: reconnect attempt {attempt}: {outcome}.");
                    lastOutcome = outcome;
                    continue;
                }
                try
                {
                    var old = _remote;
                    _remote = next;
                    if (old is not null) Services.Remote.RemoteEngine.Of(old)?.Dispose();
                    _serviceLost = false;
                    _engineReady = true;
                    ShowServiceStoppedBanner(false);
                    AttachRemote(next);
                    _engineLocal.ReloadStoreFromDisk();
                    SetEngineStatus("Engine: active");
                    OnProtectionChanged();
                    ShowHeldNotices();
                    try { RebuildAppsList(); } catch { }
                    Services.DiagnosticLog.Log($"Engine: reconnected to the background service (attempt {attempt}).");
                    Notify("good", "Reconnected to GunWall's background service", "Everything works again.", "protection");
                }
                catch (Exception ex) { Services.DiagnosticLog.LogException("ReconnectToService", ex); }
                return;
            }
            Services.DiagnosticLog.Log("Engine: the background service did not come back within 10 minutes.");
            Notify("warn", "GunWall's background service is still stopped",
                   "Use Start it at the top of the window to start it again.",
                   "protection");
        }
        finally { System.Threading.Interlocked.Exchange(ref _reconnecting, 0); }
    }

    private async void BackgroundServiceCheck_Click(object sender, RoutedEventArgs e)
    {
        if (BackgroundServiceCheck == null) return;
        bool want = BackgroundServiceCheck.IsChecked == true;
        if (want && _engineLock == null)
        {
            // Started now, it would find the engine free and run a second one
            // beside this window.
            BackgroundServiceCheck.IsChecked = false;
            if (BackgroundServiceStatus != null)
                BackgroundServiceStatus.Text = "Not now - this window has not taken the engine from the service yet. Restart GunWall and try again.";
            return;
        }
        BackgroundServiceCheck.IsEnabled = false;
        if (BackgroundServiceStatus != null) BackgroundServiceStatus.Text = want ? "Turning on..." : "Turning off...";
        string result = await System.Threading.Tasks.Task.Run(() =>
        {
            string r = want ? BackgroundServiceControl.Enable() : BackgroundServiceControl.Disable();
            // On by default since 0.99.205: remember an explicit "off" so the next
            // install does not switch it back on.
            BackgroundServiceControl.RecordUserChoice(want);
            return r;
        });
        Services.DiagnosticLog.Log($"Background service turned {(want ? "on" : "off")} from Settings: {result}.");
        RefreshBackgroundServiceUi();
        RefreshProtectSettingsUi();
    }

    /// <summary>Applications the service saw while the window was closed: asked
    /// about now, one popup each, oldest first. Already-decided ones are skipped.</summary>
    private void ShowPromptsQueuedByService()
    {
        try
        {
            var waiting = PendingPrompts.TakeAll(Services.ProfilePaths.FileIn(PendingPrompts.FileName));
            // Read; the service removes the file - the window cannot (0.99.229).
            if (Remote && waiting.Count > 0)
                try { _firewall.ClearPendingPrompts(); } catch (Exception ex) { Services.DiagnosticLog.LogException("ClearPendingPrompts", ex); }
            int asked = 0;
            foreach (var q in waiting)
            {
                if (_firewall.IsBlocked(q.ExePath) || _firewall.IsAllowed(q.ExePath) || _firewall.IsSilent(q.ExePath)) continue;
                if (!_detector.MarkPrompted(q.ExePath)) continue;
                if (AlertPendingFor(q.ExePath)) continue;
                _alertQueue.Enqueue(new AlertWindow.AlertInfo(
                    q.ProcessName, q.ExePath, q.RemoteAddress, q.RemotePort, q.Protocol, q.Time));
                _promptsQueued++;
                asked++;
            }
            if (waiting.Count > 0)
                Services.DiagnosticLog.Log($"Prompts from the background service: {waiting.Count} waiting, {asked} still undecided and asked now.");
            if (asked > 0) ShowNextAlert();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ShowPromptsQueuedByService", ex); }
    }

    /// <summary>Displays what one detection pass decided: activity lines, the Packet
    /// Log row, first-activity notices and approval prompts. The decisions
    /// themselves are made in GunWall.Core (ConnectionDetector, 0.99.191).</summary>
    // Prompt accounting (0.99.193). A report of "no popup for Telegram" could not be
    // answered from the bundle: nothing recorded whether a prompt was ever queued,
    // shown, or held. Each app is queued at most once per session, so one line each.
    private int _promptsQueued, _promptsShown;

    /// <summary>The last decisions this session, for Undo and the tray's Recent list,
    /// and what happened while the window was in the tray (0.99.241).</summary>
    private readonly RecentDecisions _recent = new();
    private readonly AwayTally _away = new();

    private void ShowDetection(DetectionResult r, string source)
    {
        foreach (var ev in r.Activity)
        {
            LogActivity(ev);
            while (_activity.Count > MaxActivity) _activity.RemoveAt(_activity.Count - 1);
        }
        if (r.Packet is { } p)
        {
            if (p.Blocked && !p.Reason.StartsWith("Blocked by something else", StringComparison.Ordinal)) _away.Blocked(p.AppName);
            LogPacket(new PacketLogEntry
            {
                AppName = p.AppName,
                ExePath = p.ExePath,
                Protocol = p.Protocol,
                Direction = p.Direction,
                RemoteEndpoint = p.RemoteEndpoint,
                Blocked = p.Blocked,
                Reason = p.Reason
            });
            while (_packets.Count > MaxPackets) _packets.RemoveAt(_packets.Count - 1);
        }
        foreach (var path in r.FirstSeen)
            Notify("info",
                   $"First network activity: {System.IO.Path.GetFileNameWithoutExtension(path)}",
                   $"{path} made its first network connection on this system.", "rules");
        // Windows core processes, with "Allow core Windows processes" on (0.99.195).
        foreach (var q in r.AutoAllow)
        {
            _firewall.AllowApp(q.ExePath, q.ProcessName);
            LogActivity(new NetActivityEvent
            {
                ProcessName = q.ProcessName,
                Detail = "allowed automatically (core Windows process)"
            });
            while (_activity.Count > MaxActivity) _activity.RemoveAt(_activity.Count - 1);
            Services.DiagnosticLog.Log($"Allowed automatically: {q.ProcessName} (core Windows process, seen in the {source}).");
        }
        if (r.AutoAllow.Count > 0) RebuildAppsListIfShown();
        // Decided without asking (0.99.241): a program in an allowed folder, an allow
        // whose time ran out. Listed under Recent in the tray, counted while away.
        foreach (var d in r.Decisions)
        {
            _recent.Add(new RecentDecision(DateTime.Now, d.ProcessName, d.ExePath, d.What, true, null));
            _away.Decided(d.What.StartsWith("allowed", StringComparison.Ordinal)
                ? "allowed (in an allowed folder)" : "had a temporary allow end");
            Services.DiagnosticLog.Log($"Decided without asking: {d.ProcessName} - {d.What} (seen in the {source}).");
        }
        if (r.Decisions.Count > 0) RebuildAppsListIfShown();
        // An allowed app offline because WebView2 is blocked (0.99.234.2).
        foreach (var n in r.Notices)
        {
            Notify(n.Level, n.Title, n.Body, n.Category);
            Services.DiagnosticLog.Log($"Notice: {n.Title} (seen in the {source}).");
        }
        foreach (var q in r.Prompts)
        {
            if (AlertPendingFor(q.ExePath)) continue;   // one popup per program (0.99.240)
            _alertQueue.Enqueue(new AlertWindow.AlertInfo(
                q.ProcessName, q.ExePath, q.RemoteAddress, q.RemotePort, q.Protocol, q.Time));
            _promptsQueued++;
            Services.DiagnosticLog.Log($"Prompt queued: {q.ProcessName} (seen in the {source}, {q.Protocol}).");
        }
        if (r.ShowQueued) ShowNextAlert();
    }

    private async Task SampleLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var snap = await Task.Run(() => CollectSnapshot(), ct);
                ApplySnapshot(snap); // continuation resumes on the UI thread
                // Braced. These two lines were added under a brace-less if and only
                // LOOKED inside it: they ran on every snapshot, once a second, for the
                // life of the process - a growing list and an undisposed Process object
                // per second. Caught in the first 24-hour bundle (trap 2.42).
                if (_sampleTicks == 0)
                {
                    Services.DiagnosticLog.Log($"First snapshot applied: {snap.Conns.Count} connections.");
                    Services.PerfMonitor.MarkStartup("first snapshot");
                    Services.PerfMonitor.LogStartup();
                    // Second pass: running applications, which the list also shows.
                    FillAppCachesInBackground(DistinctPaths(
                        _processes.GetAllApps(_lastConns, _lastProcs).Select(app => app.ExecutablePath)));
                }
                _sampleTicks++;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                _sampleErrors++;
                _lastSampleError = $"{ex.GetType().Name}: {ex.Message}";
                Debug.WriteLine($"sample error: {ex.Message}");
                if (_sampleErrors == 1 || _sampleErrors % 20 == 0)
                    Services.DiagnosticLog.Log($"Sample loop error #{_sampleErrors}: {_lastSampleError}");
            }

            try { await Task.Delay(_intervalMs, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private sealed record Snapshot(
        List<ConnectionInfo> Conns,
        Dictionary<int, (string Name, string Path)> Procs,
        double DownRate, double UpRate,
        Dictionary<uint, (long Down, long Up)>? Bytes);   // null: not measured, estimate

    private Snapshot CollectSnapshot()
    {
        var conns = _monitor.GetTcpConnections();
        var procs = _processes.SnapshotProcesses();

        foreach (var c in conns)
        {
            if (procs.TryGetValue(c.ProcessId, out var p))
            {
                c.ProcessName = p.Name;
                c.ExePath = p.Path ?? "";
            }
            else c.ProcessName = $"PID {c.ProcessId}";

            // Attribute service hosts (svchost and friends) so a connection row
            // says WHICH service is talking, not just which container process.
            // Backed by a 20-second cache, so this is a dictionary hit per row.
            c.Services = Services.ServiceAttributionService.LabelForPid(c.ProcessId);
            c.ServicesDetail = c.Services.Length > 0
                ? Services.ServiceAttributionService.DetailForPid(c.ProcessId)
                : "";
        }

        var (rx, tx) = _monitor.GetCumulativeBytes();
        var now = DateTime.UtcNow;
        double downRate = 0, upRate = 0;
        if (_lastRx >= 0)
        {
            double secs = Math.Max(0.001, (now - _lastSample).TotalSeconds);
            downRate = Math.Max(0, (rx - _lastRx) / secs);
            upRate = Math.Max(0, (tx - _lastTx) / secs);
        }
        _lastRx = rx; _lastTx = tx; _lastSample = now;

        // The two per-second questions to the background service, asked here and not in
        // ApplySnapshot (0.99.245.3): with the service or the PC busy they took up to
        // 16 s, and the window waited. _engineLocal, not _firewall, for GeoIp: a Local
        // member may reload the profile copy on the calling thread.
        if (_firewall.GeoIpActive) _engineLocal.GeoIp.Prefetch(conns.Select(c => c.RemoteAddress));
        Dictionary<uint, (long Down, long Up)>? bytes = null;
        if (_etwMeter is { } meter && !_etwDegraded)
        {
            // Read even when inactive: that is how it recovers after the service was
            // away. A meter that is off or was refused answers without a call.
            var drained = meter.Drain();
            if (meter.SessionActive) bytes = drained;
        }

        return new Snapshot(conns, procs, downRate, upRate, bytes);
    }

    private void ApplySnapshot(Snapshot snap)
    {
        using var _perf = PerfMonitor.Measure("ApplySnapshot");
        // Set the shared snapshot FIRST so the Connections panel and the inspector
        // always have data even if a later UI step misbehaves.
        _lastConns = snap.Conns;
        _lastProcs = snap.Procs;

        try
        {
            Shift(_downSeries, snap.DownRate);
            Shift(_upSeries, snap.UpRate);
            Controls.RollingNumber.Set(DownSpeed, snap.DownRate, FormatRate);
            Controls.RollingNumber.Set(UpSpeed, snap.UpRate, FormatRate);
            Controls.RollingNumber.Set(ConnCount, snap.Conns.Count, Whole);

            // Session totals: integrate rate over the real tick spacing so the
            // footer's byte counts stay honest even if the timer drifts.
            // Uptime is a clock, so the dashboard is repainted on every snapshot -
            // by RefreshVisiblePanel below, with the other panels, and only while
            // the window is on screen.

            var nowUtc = DateTime.UtcNow;
            double dt = _lastThroughputSample == default
                ? 1.0 : Math.Clamp((nowUtc - _lastThroughputSample).TotalSeconds, 0.2, 5.0);
            _lastThroughputSample = nowUtc;
            _lastTickDt = dt;
            _sessionDownBytes += snap.DownRate * dt;
            _sessionUpBytes += snap.UpRate * dt;
            UpdateThroughput(snap.DownRate, snap.UpRate);
        }
        catch (Exception ex) { SampleStepError("dashboard-speeds", ex); }

        try { EnrichGeo(snap.Conns); } catch (Exception ex) { SampleStepError("EnrichGeo", ex); }
        // Enforcement on live connections (EngineUpkeep, 0.99.203): P2P, blocked
        // domains, the tamper watch and access rules. After EnrichGeo, so access
        // rules on a country, continent or ASN see the connection's location -
        // before 0.99.203 they ran first and saw none. Every snapshot, on screen
        // or not; the background service runs the same pass while this is closed.
        try
        {
            if (!Remote && _dnsObserver.Ended) StartOrStopDnsObserver();   // stopped by something else (0.99.268)
            // The service enforces for a window that uses it, and sends its notices.
            if (!Remote)
                foreach (var n in Upkeep.Tick(snap.Conns, snap.Procs))
                    ShowNotice(n);
            // The review window's grace period runs off the window's own detection
            // loop, which a window using the service does not have (0.99.216):
            // pending forever, an ordinary day's prompts would be grouped.
            else ExpireReviewWindow();
        }
        catch (Exception ex) { SampleStepError("EngineUpkeep", ex); }
        try { foreach (var popup in Application.Current.Windows.OfType<AlertWindow>()) popup.Follow(snap.Procs); }
        catch (Exception ex) { SampleStepError("FollowPopup", ex); }
        try { ShowNetworkLine(); } catch (Exception ex) { SampleStepError("ShowNetworkLine", ex); }
        try { ShowDevices(); } catch (Exception ex) { SampleStepError("ShowDevices", ex); }
        try { FollowRuleHours(); } catch (Exception ex) { SampleStepError("FollowRuleHours", ex); }
        try { RecordActivity(snap.Conns); } catch (Exception ex) { SampleStepError("RecordActivity", ex); }
        try
        {
            foreach (var c in snap.Conns)
                _stats.RecordOne(c.ProcessName.Length > 0 ? c.ProcessName : "PID " + c.ProcessId,
                                 c.RemoteAddress, c.Country);

            // Watchdog: a live ETW session that stops producing events while the
            // NIC clearly has traffic means the meter is broken (parse drift, a
            // tool stole the session, ...). Degrade to the estimate rather than
            // silently showing an empty usage table.
            bool etwLive = snap.Bytes != null;   // decided once, where it was read
            _mapMeasured = etwLive;
            if (etwLive)
            {
                long ev = _etwMeter!.EventsTotal;
                bool nicBusy = snap.DownRate > 1024 || snap.UpRate > 1024;
                _etwIdleTicks = (ev == _etwLastEvents && nicBusy) ? _etwIdleTicks + 1 : 0;
                _etwLastEvents = ev;
                if (_etwIdleTicks >= 30)
                {
                    _etwDegraded = true;
                    etwLive = false;
                    Services.DiagnosticLog.Log(
                        "ETW meter: 30 ticks with NIC traffic but no kernel events - degraded to estimate");
                    Notify("warn", "ETW meter degraded",
                        "No kernel events arrived while traffic flowed; usage fell back to the estimate.", "network");
                    UpdateUsageModeText();
                }
            }

            if (etwLive)
            {
                // Measured path: record the meter's per-PID bytes exactly, resolving
                // PIDs through this tick's process snapshot.
                var drained = snap.Bytes!;
                if (drained.Count > 0)
                {
                    var exact = new List<(string App, long Down, long Up)>(drained.Count);
                    foreach (var (pid, v) in drained)
                        exact.Add((snap.Procs.TryGetValue((int)pid, out var pi) && pi.Name.Length > 0
                                       ? pi.Name : "PID " + pid,
                                   v.Down, v.Up));
                    _usage.RecordExact(exact);
                }
                AttributeTrafficBytes(snap.Conns, drained, snap.Procs, 0, 0);
            }
            else
            {
                // Approximate per-app usage: this tick's measured bytes, attributed by
                // each app's share of active external connections (estimate by design).
                var perApp = snap.Conns
                    .Where(cn => !string.IsNullOrEmpty(cn.RemoteAddress) && !cn.RemoteAddress.StartsWith("127."))
                    .GroupBy(cn => cn.ProcessName.Length > 0 ? cn.ProcessName : "PID " + cn.ProcessId)
                    .Select(g => (g.Key, g.Count()))
                    .ToList();
                _usage.Record(snap.DownRate, snap.UpRate, perApp);
                AttributeTrafficBytes(snap.Conns, null, snap.Procs, snap.DownRate, snap.UpRate);
            }
        }
        catch (Exception ex) { SampleStepError("stats", ex); }
        // Closed every tick, with or without traffic, so a country that went quiet
        // fades from the map rather than keeping its last rate (0.99.243).
        try { _countryTraffic.EndTick(_lastTickDt, MapConnections(snap.Conns)); }
        catch (Exception ex) { SampleStepError("CountryTraffic", ex); }
        try { UpdateSessionTotals(); } catch (Exception ex) { SampleStepError("UpdateSessionTotals", ex); }

        // Painting only - enforcement above runs whether or not anyone is looking.
        if (OnScreen) RefreshVisiblePanel();
        // graph is driven by its own 250ms live sampler (GraphTimer_Tick)

    }

    // Records (and, on first occurrence, logs) a failure in one ApplySnapshot step
    // so a single bad row or panel can't silently blank the whole UI.
    private void SampleStepError(string step, Exception ex)
    {
        int n = _stepErr.TryGetValue(step, out var v) ? v + 1 : 1;
        _stepErr[step] = n;
        _lastSampleError = $"{step}: {ex.GetType().Name}: {ex.Message}";
        Debug.WriteLine($"ApplySnapshot[{step}] error: {ex.Message}");
        if (n == 1 || n % 25 == 0)
            Services.DiagnosticLog.Log($"ApplySnapshot step '{step}' error #{n}: {ex.GetType().Name}: {ex.Message}");
    }

    /// <summary>Resolve country/ASN for the snapshot's connections (deduped per tick), so the
    /// Traffic history and the connection inspector have location data regardless of which
    /// panel is open. No-op when no GeoIP source is active.</summary>
    private void EnrichGeo(List<ConnectionInfo> conns)
    {
        bool active = _firewall.GeoIpActive;
        // Using the service, answered from what CollectSnapshot asked for.
        Dictionary<string, GunWall.Services.GeoIpService.GeoInfo> memo = new(StringComparer.OrdinalIgnoreCase);
        foreach (var c in conns)
        {
            if (c.Country.Length > 0) continue;
            var g = new GunWall.Services.GeoIpService.GeoInfo("", 0, "");
            if (active && !string.IsNullOrEmpty(c.RemoteAddress) && !memo.TryGetValue(c.RemoteAddress, out g))
            {
                g = _firewall.GeoIp.Lookup(c.RemoteAddress);
                memo[c.RemoteAddress] = g;
            }
            ApplyGeo(c, g, active);
        }
    }

    /// <summary>
    /// Puts a lookup's answer on a connection, or - when there is none - the reason
    /// in words: the kind of address (loopback, local network, multicast ...), an
    /// owner with no country ("Not routed"), no GeoIP data loaded, or a public
    /// address the data does not cover. Both places that fill the Connections table
    /// come through here; a socket with no remote at all (UDP, bound and waiting)
    /// reads "Listening", like a TCP listener, so no Location cell is left blank.
    /// </summary>
    private static void ApplyGeo(ConnectionInfo c, GunWall.Services.GeoIpService.GeoInfo g, bool geoActive)
    {
        if (g.HasData) { c.Country = g.Country; c.Asn = g.Asn; c.AsnOwner = g.Owner; c.LocationNote = ""; return; }
        if (string.IsNullOrEmpty(c.RemoteAddress)) { c.LocationNote = "Listening"; return; }   // UDP: bound, no remote
        // An all-zero remote is a socket waiting for connections, not an address
        // anywhere: "Reserved address" was true and told the reader nothing.
        string kind = c.RemoteAddress is "0.0.0.0" or "::" ? "Listening"
                    : GunWall.Services.GeoIpService.DescribeUnplaced(c.RemoteAddress);
        c.LocationNote = kind.Length > 0 ? kind
                       : g.Owner.Length > 0 ? g.Owner
                       : geoActive ? "Not in GeoIP data"
                       : "No GeoIP data";
    }

    /// <summary>Repopulate the Traffic panel's top-countries / top-apps tables.</summary>
    private void RefreshTraffic()
    {
        using var _perf = PerfMonitor.Measure("RefreshTraffic");
        if (TrafficCountries == null) return;
        // Timed with the layout pass that follows (0.99.245.1): the rows and lists below
        // are rebuilt every second, and the Traffic map pauses about once a second
        // with no measured operation to account for it.
        long started = Stopwatch.GetTimestamp();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
            new Action(() => PerfMonitor.Record("RefreshTraffic+layout", started)));
        // Built aside and swapped in once: this runs on every snapshot while the
        // Traffic panel is showing, and a row-by-row refill raised a notification
        // per row.
        var countryRows = new List<CountryStat>();
        foreach (var (code, count) in _stats.TopCountries(25))
            countryRows.Add(new CountryStat(code, GunWall.Services.GeoData.CountryName(code), count));
        _trafficCountries.SyncTo(countryRows);   // only changed rows (0.99.245.2)
        var appRows = new List<AppStat>();
        foreach (var (app, count, countries) in _stats.TopApps(25))
            appRows.Add(new AppStat(app, count, countries));
        _trafficApps.SyncTo(appRows);
        if (TrafficSubtitle != null)
        {
            if (_stats.TotalDestinations == 0)
            {
                TrafficSubtitle.Text =
                    "No external destinations seen yet - traffic will appear here as apps connect out.";
            }
            else
            {
                // The unresolved count is stated rather than left to be inferred.
                // Without it the two figures simply disagree - "81 destinations
                // across 3 countries" while twenty of those eighty-one belong to
                // no country - and the reader has no way to know whether that is
                // a gap in the data or a fault in the counting.
                int unresolved = _stats.UnresolvedCount;
                string line = $"{_stats.TotalDestinations:N0} distinct destinations since startup, "
                            + $"across {_stats.CountryCount} countries and {_stats.AppCount} apps.";
                if (unresolved > 0)
                    line += $" {unresolved:N0} could not be matched to a country"
                          + (_firewall.GeoIpActive
                                ? " - those addresses are not in the GeoIP data."
                                : " - download the GeoIP data on the Connections tab.");
                TrafficSubtitle.Text = line;
            }
        }

        RefreshTrafficMap();
        RefreshUsage();
        RefreshBreakdown();
    }

    // ------------------------------------------------------------ Traffic map
    // 0.99.243 (Mahabub 2026-11-19): a live map like UniSense's Traffic Map, in
    // place of the dots and dashed arcs. The drawing is Controls/TrafficMap.cs and
    // the logic GunWall.Core's TrafficMapModel; this part feeds them and shows the
    // hover card.

    private readonly CountryTrafficTracker _countryTraffic = new();
    private List<CountryLive> _mapLive = new();
    private Dictionary<string, int> _mapDest = new(StringComparer.OrdinalIgnoreCase);
    private bool _mapMeasured;
    private string? _mapCardCode;
    private static string? _homeRegion;

    /// <summary>Where this PC is set to be: Windows' region setting - offline, no
    /// lookup, and the same with a VPN on (as the previous map did).</summary>
    private static string HomeRegion => _homeRegion ??= ReadHomeRegion();

    private static string ReadHomeRegion()
    {
        try { return System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName.ToUpperInvariant(); }
        catch { return ""; }
    }

    /// <summary>A connection's country for the map, or null for one not placed or
    /// not on the internet (the LAN, loopback).</summary>
    private static string? MapCountry(ConnectionInfo c) =>
        c.Country.Length == 2 && NetworkStatsService.IsExternal(c.RemoteAddress) ? c.Country : null;

    private static IEnumerable<(string Country, string Network)> MapConnections(List<ConnectionInfo> conns)
    {
        foreach (var c in conns)
            if (MapCountry(c) is string cc) yield return (cc, c.AsnOwner);
    }

    /// <summary>The live map's figures, with each Traffic refresh: per-country rates
    /// from this tick's attribution, destinations per country (the shading when
    /// nothing was metered), and home.</summary>
    private void RefreshTrafficMap()
    {
        if (TrafficMapView == null) return;
        using var _perf = PerfMonitor.Measure("RefreshTrafficMap");
        _mapLive = _countryTraffic.Snapshot();
        var dest = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, count) in _stats.TopCountries(250))
            if (code.Length == 2) dest[code.ToUpperInvariant()] = count;
        _mapDest = dest;
        TrafficMapView.SetData(_mapLive, dest, HomeRegion);
        if (_mapCardCode != null && MapCard?.Visibility == Visibility.Visible) FillMapCard(_mapCardCode);
    }

    /// <summary>The map moves only while it is on screen: the Traffic page showing,
    /// the window neither minimised nor in the tray.</summary>
    private void UpdateTrafficMapActive()
    {
        if (TrafficMapView == null) return;
        TrafficMapView.Active = IsVisible && WindowState != WindowState.Minimized
                             && PanelTraffic?.Visibility == Visibility.Visible;
    }

    /// <summary>The legend's heat scale, in the map's own mixed colours.</summary>
    private void UpdateMapLegend()
    {
        if (TrafficMapView == null) return;
        var cells = new[] { MapHeat1, MapHeat2, MapHeat3, MapHeat4, MapHeat5 };
        for (int i = 0; i < cells.Length; i++)
            if (cells[i] != null) cells[i].Background = TrafficMapView.HeatSwatch(i + 1);
    }

    private void TrafficMap_HoverMoved(object? sender, GunWall.Controls.TrafficMapHoverEventArgs e)
    {
        if (MapCard == null || MapOverlay == null) return;
        if (e.Code == null)
        {
            _mapCardCode = null;
            MapCard.Visibility = Visibility.Collapsed;
            return;
        }
        if (!string.Equals(e.Code, _mapCardCode, StringComparison.OrdinalIgnoreCase) || MapCard.Visibility != Visibility.Visible)
        {
            _mapCardCode = e.Code;
            FillMapCard(e.Code);
            MapCard.Visibility = Visibility.Visible;
        }
        PlaceMapCard(e.Position);
    }

    /// <summary>The hover card: flag and name, the rates now, connections and data
    /// this session, and the networks (ASN owners) the connections go to. Rates
    /// carry "≈" without the kernel meter, as the metering banner says.</summary>
    private void FillMapCard(string code)
    {
        CountryLive? live = null;
        foreach (var c in _mapLive)
            if (string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)) { live = c; break; }
        bool home = string.Equals(code, HomeRegion, StringComparison.OrdinalIgnoreCase);

        var flag = GunWall.Converters.CountryFlagConverter.Load(code);
        MapCardFlag.Source = flag;
        MapCardFlag.Visibility = flag != null ? Visibility.Visible : Visibility.Collapsed;
        string name = GunWall.Services.GeoData.CountryName(code);
        MapCardName.Text = home ? name + " \u00b7 this PC" : name;

        if (live != null && live.TotalBps > 0)
        {
            string approx = _mapMeasured ? "" : "\u2248 ";
            MapCardDown.Text = "\u2193 " + approx + FormatRate(live.DownBps);
            MapCardUp.Text = "\u2191 " + approx + FormatRate(live.UpBps);
            MapCardRates.Visibility = Visibility.Visible;
        }
        else MapCardRates.Visibility = Visibility.Collapsed;

        var parts = new List<string>();
        int conns = live?.Connections ?? 0;
        if (conns > 0) parts.Add(conns == 1 ? "1 connection now" : $"{conns:N0} connections now");
        if (_mapDest.TryGetValue(code, out int dests) && dests > 0)
            parts.Add(dests == 1 ? "1 destination" : $"{dests:N0} destinations");
        if (live is { SessionBytes: > 0 }) parts.Add(FormatBytes(live.SessionBytes));
        MapCardDetail.Text = parts.Count > 0 ? string.Join(" \u00b7 ", parts)
                           : home ? "Where Windows' region setting places this PC."
                           : "No traffic since GunWall started.";

        var nets = live?.Networks ?? Array.Empty<string>();
        MapCardNets.Text = nets.Count > 0 ? string.Join(", ", nets) : "";
        MapCardNets.Visibility = nets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Beside the pointer, flipped to the other side near the map's edges.</summary>
    private void PlaceMapCard(Point at)
    {
        var p = TrafficMapView.TranslatePoint(at, MapOverlay);
        MapCard.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = MapCard.DesiredSize;
        double w = MapOverlay.ActualWidth, h = MapOverlay.ActualHeight;
        double x = p.X + 16, y = p.Y + 14;
        if (x + size.Width > w) x = p.X - 16 - size.Width;
        if (y + size.Height > h) y = p.Y - 14 - size.Height;
        Canvas.SetLeft(MapCard, Math.Max(0, x));
        Canvas.SetTop(MapCard, Math.Max(0, y));
    }

    /// <summary>Builds the 90x20 sparkline for one app row from its last 30
    /// minutes of usage. Self-scaled to the app's own peak (standard sparkline
    /// practice); a silent app gets a flat baseline rather than an empty cell.</summary>
    private void ComputeSpark(AppInfo a)
    {
        try
        {
            string key = System.IO.Path.GetFileNameWithoutExtension(a.ExecutablePath);
            if (string.IsNullOrEmpty(key)) key = a.Name;
            long[] series = _usage.AppMinuteSeries(key, TimeSpan.FromMinutes(30));

            const double w = 90, h = 20;
            long max = 0, total = 0;
            foreach (long v in series) { if (v > max) max = v; total += v; }

            var pts = new PointCollection();
            for (int i = 0; i < series.Length; i++)
            {
                double px = series.Length == 1 ? w : i * w / (series.Length - 1);
                double py = max == 0 ? h - 1.5 : h - 1.5 - (h - 3) * ((double)series[i] / max);
                pts.Add(new Point(px, py));
            }
            pts.Freeze();
            a.Spark = pts;
            a.SparkTip = total > 0
                ? $"{AppUsageService.FormatBytes(total)} in the last 30 min"
                : "No traffic in the last 30 min";
        }
        catch { a.Spark = null; a.SparkTip = ""; }
    }

    /// <summary>
    /// Summarises the Windows services hosted by every live process of this
    /// executable. The Apps list is keyed by path, so all svchost instances
    /// collapse into one row - the per-PID breakdown lives in Connections.
    /// This at least tells you the row is a service host and which ones.
    /// </summary>
    private void AttachServices(AppInfo a)
    {
        try
        {
            a.ServicesSummary = "";
            a.ServicesDetail = "";
            if (a.ExecutablePath.Length == 0) return;

            var names = new List<string>();
            var seenPids = new HashSet<int>();
            foreach (var c in _lastConns)
            {
                if (c.ProcessId <= 0 || !seenPids.Add(c.ProcessId)) continue;
                if (!string.Equals(c.ExePath, a.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var svc in Services.ServiceAttributionService.ForPid(c.ProcessId))
                    if (!names.Contains(svc.Best, StringComparer.OrdinalIgnoreCase)) names.Add(svc.Best);
            }
            if (names.Count == 0) return;

            names.Sort(StringComparer.OrdinalIgnoreCase);
            a.ServicesSummary = names.Count == 1
                ? names[0]
                : $"{names.Count} services";
            a.ServicesDetail = $"Hosts {names.Count} service{(names.Count == 1 ? "" : "s")} with " +
                               "network activity:" + Environment.NewLine +
                               string.Join(Environment.NewLine, names.Select(n => "\u2022 " + n));
        }
        catch { a.ServicesSummary = ""; a.ServicesDetail = ""; }
    }

    private static void Shift(double[] series, double newest)
    {
        Array.Copy(series, 1, series, 0, series.Length - 1);
        series[^1] = newest;
    }

    // ============================================================ DNS resolver (§3)
    // GunWall's own local resolver lives here in the UI layer; FirewallManager only
    // persists its configuration. It binds to loopback (127.0.0.1 and ::1) and never
    // points the system at itself — anything that wants it must be aimed at it
    // deliberately. Automatic redirection was removed in 0.95.0: claiming port 53
    // conflicts with other software that claims it too, and the failure looks to the
    // user like the machine losing its internet connection.

    private void InitDnsPanel()
    {
        if (DnsPortBox == null) return;
        DnsPortBox.Text = _firewall.DnsResolverPort.ToString();
        DnsUpstreamBox.Text = _firewall.DnsResolverUpstream;
        InitDnsDohCombo();
        if (DnsObserveCheck != null) DnsObserveCheck.IsChecked = _firewall.DnsObserveSystemLookups;
        StartOrStopDnsObserver();
        if (DnsCloakCheck != null) DnsCloakCheck.IsChecked = _firewall.DnsBlockCloakedCnames;
        DnsBlockBox.Text = string.Join(Environment.NewLine, _firewall.DnsResolverBlocklist);
        ApplyDnsBlocklists();            // preset file + manual lines
        RefreshDnsPresetStatus();
        RestoreSystemDnsIfPreviouslyRouted();   // undo any leftover redirect from older versions
        UpdateDnsUi();
    }

    private static List<string> DnsBlockLines(string text) =>
        (text ?? "")
            .Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    private void DnsStart_Click(object sender, RoutedEventArgs e)
    {
        if (_dnsResolver.Running)
        {
            // Never stop the resolver while system DNS points at it - restore first.
            if (_firewall.DnsRedirectActive)
            {
                DnsService.RestoreAdapters(_firewall.DnsSavedAdapters);
                _firewall.SaveDnsRedirectState(false, false, null);
                Services.DiagnosticLog.Log("DNS routing OFF (resolver stopped): adapters restored.");
            }
            try { _dnsResolver.Stop(); } catch (Exception ex) { ShowError(ex); }
            UpdateDnsUi();
                return;
        }

        if (!int.TryParse(DnsPortBox.Text.Trim(), out int port) || port < 1 || port > 65535)
        {
            ThemedMessageBox.Show("Enter a valid port (1-65535). The standard DNS port is 53.",
                            "DNS resolver", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        string upstream = DnsUpstreamBox.Text.Trim();

        // Secure DNS: resolve the choice before anything is persisted or started.
        string? doh = SelectedDohUrl();
        if (doh == null) return;   // invalid custom URL; the user was told why
        _firewall.SaveDnsDohConfig(doh, DnsDohFallbackCheck?.IsChecked == true);
        _firewall.SaveDnsCloakConfig(DnsCloakCheck?.IsChecked != false);
        // With an IP-addressed DoH endpoint, keep the plaintext peer aligned to the
        // same provider so a permitted fallback doesn't change who sees the query.
        if (doh.Length > 0)
        {
            string peer = Services.DnsResolver.PlainPeerFor(doh);
            if (peer.Length > 0) upstream = peer;
        }

        // Apply + persist the blocklist before the resolver starts serving.
        var block = DnsBlockLines(DnsBlockBox.Text);
        ApplyDnsBlocklists();   // preset file + manual lines
        _firewall.SaveDnsResolverConfig(port, upstream, block);

        try
        {
            _dnsResolver.Start(port, upstream, doh, DnsDohFallbackCheck?.IsChecked == true,
                               DnsCloakCheck?.IsChecked != false);
        }
        catch (Exception ex)
        {
            ThemedMessageBox.Show(
                $"Couldn't start the resolver on 127.0.0.1:{port}.\n\n{ex.Message}\n\n" +
                "Port 53 may already be in use by another DNS service. Try a different " +
                "port (e.g. 5335) and point your test there with:\n" +
                $"    nslookup -port={(port == 53 ? 5335 : port)} example.com 127.0.0.1",
                "DNS resolver", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        UpdateDnsUi();
    }

    private void DnsClearCache_Click(object sender, RoutedEventArgs e)
    {
        _dnsResolver.ClearCache();
        DnsResStatus.Text = _dnsResolver.Running
            ? $"Cache cleared. Listening on 127.0.0.1:{_dnsResolver.Port} - fresh lookups will re-resolve upstream."
            : "Cache cleared.";
    }

    private void DnsApplyBlock_Click(object sender, RoutedEventArgs e)
    {
        var block = DnsBlockLines(DnsBlockBox.Text);

        // Tell the user what their lines actually did. Silently accepting a
        // pasted URL and storing something that can never match was the whole
        // problem: the entry looked applied and simply did nothing.
        var report = Services.DnsResolver.InspectBlocklist(block);
        var rewritten = report.Where(r => r.Rewritten).ToList();
        var rejected = report.Where(r => r.Rejected).ToList();

        ApplyDnsBlocklists();   // preset file + manual lines
        int port = int.TryParse(DnsPortBox.Text.Trim(), out int p) && p > 0 ? p : 53;
        _firewall.SaveDnsResolverConfig(port, DnsUpstreamBox.Text.Trim(), block);

        // A name looked up before the rule existed is still in Windows' own
        // cache and in any open browser connection, so without a flush the new
        // block appears to do nothing for as long as the old answer lives.
        try { Services.HostsFileService.FlushDns(); } catch { }

        RefreshDnsPresetStatus();
        UpdateDnsUi();

        if (rewritten.Count > 0 || rejected.Count > 0)
        {
            var sb = new System.Text.StringBuilder();
            int active = report.Count(r => r.Domain.Length > 0);
            sb.AppendLine($"{active} domain(s) applied from your list.");
            if (rewritten.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Read as a domain name:");
                foreach (var r in rewritten.Take(8))
                    sb.AppendLine($"  {r.Original.Trim()}  \u2192  {r.Domain}");
            }
            if (rejected.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Not usable, so ignored:");
                foreach (var r in rejected.Take(8))
                    sb.AppendLine($"  {r.Original.Trim()}  \u2014  {r.Problem}");
            }
            sb.AppendLine();
            sb.AppendLine("Blocking a domain also covers its subdomains, but not the other "
                        + "way round: an entry for www.example.com will not block example.com. "
                        + "Add the shorter name to cover both.");
            ThemedMessageBox.Show(sb.ToString(), "Blocklist applied",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnDnsQuery(DnsLogEntry entry)
    {
        // §6: score every lookup for DGA-style names, even when the panel is
        // closed. Cheap pure math; notify once per domain via the UI thread.
        if (entry.Action != DnsAction.Error)
        {
            var h = DomainHeuristics.Score(entry.Domain);
            bool firstSight;
            lock (_dgaSeen) firstSight = h.Suspicious && _dgaSeen.Add(entry.Domain);
            if (firstSight)
            {
                Services.DiagnosticLog.Log(
                    $"Domain heuristics: {entry.Domain} looks machine-generated (score {h.Score}: {h.Reason}).");
                Dispatcher.BeginInvoke(new Action(() =>
                    Notify("warn", "Suspicious domain pattern",
                           $"{entry.Domain} looks machine-generated (score {h.Score}: {h.Reason}). " +
                           "If unfamiliar, consider adding it to the DNS blocklist.", "security")));
            }
        }

        if (!_dnsVisible) return; // counters keep ticking on the resolver; UI catches up on open
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_dnsVisible) return;
            _dnsLog.Insert(0, entry);
            while (_dnsLog.Count > MaxDnsLog) _dnsLog.RemoveAt(_dnsLog.Count - 1);
            UpdateDnsStats();
        }));
    }

    /// <summary>
    /// Brings the passive DNS observer in line with the setting. Failure is not
    /// fatal: domain rules and direct-connection detection simply fall back to
    /// whatever GunWall's own resolver has seen, which is what they used before
    /// this existed.
    /// </summary>
    private void StartOrStopDnsObserver()
    {
        try
        {
            // Using the service, the service watches DNS (its domain rules and
            // direct-connection blocks are what use the names). The window has no
            // administrator rights for a kernel trace (0.99.232: "StartTrace failed
            // 0x00000005" twice at every start) and nothing of its own that needs it.
            if (Remote)
            {
                if (_dnsObserver.SessionActive) _dnsObserver.Stop();
                return;
            }
            if (_firewall.DnsObserveSystemLookups)
            {
                // Not during a headless recovery run. Start() returns false there by
                // design, and 0.99.97 logged that as "could not start ()" - a failure
                // with an empty reason, which is the exact shape of message this
                // release series has spent its time removing. Declining is not
                // failing, and a blank parenthesis is not a cause.
                if (!_dnsObserver.SessionActive
                    && !_dnsObserver.Start()
                    && !Services.DnsEventMonitorService.HeadlessRecovery)
                    Services.DiagnosticLog.Log(
                        $"DNS observer could not start ({_dnsObserver.LastError}); domain rules will " +
                        "only see lookups answered by GunWall's own resolver.");
            }
            else if (_dnsObserver.SessionActive)
            {
                _dnsObserver.Stop();
            }
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("StartOrStopDnsObserver", ex); }
    }

    private void DnsObserve_Changed(object sender, RoutedEventArgs e)
    {
        if (DnsObserveCheck == null) return;
        _firewall.SetDnsObserveSystemLookups(DnsObserveCheck.IsChecked == true);
        StartOrStopDnsObserver();
        UpdateDnsUi();
    }

    /// <summary>Fills the Secure-DNS picker and restores the saved choice.</summary>
    private void InitDnsDohCombo()
    {
        if (DnsDohCombo == null) return;
        DnsDohCombo.Items.Clear();
        DnsDohCombo.Items.Add(new ComboBoxItem { Content = "Off - plaintext DNS", Tag = "" });
        foreach (var p in Services.DnsResolver.DohPresets)
            DnsDohCombo.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Url });
        DnsDohCombo.Items.Add(new ComboBoxItem { Content = "Custom...", Tag = "custom" });

        string saved = _firewall.DnsDohUrl;
        int idx = 0;
        if (saved.Length > 0)
        {
            idx = DnsDohCombo.Items.Count - 1; // assume custom until a preset matches
            for (int i = 1; i < DnsDohCombo.Items.Count - 1; i++)
                if (string.Equals((string)((ComboBoxItem)DnsDohCombo.Items[i]).Tag, saved,
                                  StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            if (idx == DnsDohCombo.Items.Count - 1 && DnsDohUrlBox != null)
                DnsDohUrlBox.Text = saved;
        }
        DnsDohCombo.SelectedIndex = idx;
        if (DnsDohFallbackCheck != null) DnsDohFallbackCheck.IsChecked = _firewall.DnsDohFallback;
        UpdateDohCustomVisibility();
    }

    private void UpdateDohCustomVisibility()
    {
        if (DnsDohCustomPanel == null || DnsDohCombo == null) return;
        bool custom = (DnsDohCombo.SelectedItem as ComboBoxItem)?.Tag as string == "custom";
        DnsDohCustomPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DnsDoh_Changed(object sender, SelectionChangedEventArgs e) => UpdateDohCustomVisibility();

    /// <summary>The DoH URL the user has chosen, or "" for plaintext. Shows a
    /// message and returns null if a custom URL is present but invalid.</summary>
    private string? SelectedDohUrl()
    {
        if (DnsDohCombo?.SelectedItem is not ComboBoxItem item) return "";
        string tag = item.Tag as string ?? "";
        if (tag.Length == 0) return "";
        if (tag != "custom") return tag;

        string? url = Services.DnsResolver.ValidateDohUrl(DnsDohUrlBox?.Text, out string err);
        if (url == null)
        {
            ThemedMessageBox.Show(err, "Secure DNS", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        return url;
    }

    private void UpdateDnsUi()
    {
        if (DnsResStatus == null) return;
        bool on = _dnsResolver.Running;
        DnsStartBtn.Content = on ? "Stop resolver" : "Start resolver";
        DnsResStatus.Text = on
            ? $"Listening on 127.0.0.1:{_dnsResolver.Port}, forwarding to {_dnsResolver.UpstreamLabel}. "
              + $"{_dnsResolver.BlockedDomainCount} domains blocked"
              + (_dnsResolver.AllowedDomainCount > 0
                    ? $", {_dnsResolver.AllowedDomainCount} explicitly allowed."
                    : ".")
              + (_dnsResolver.SecureDns
                    ? $" Queries are encrypted; {(_dnsResolver.DohFallbackAllowed ? "plaintext fallback allowed" : "no plaintext fallback")}."
                    : "")
              + " Point this PC's DNS at 127.0.0.1 to use it."
            : "Stopped. Start the resolver, then point a DNS query (or this PC's DNS) at 127.0.0.1 to use it.";
        DnsPortBox.IsEnabled = !on;
        DnsUpstreamBox.IsEnabled = !on;
        if (DnsDohCombo != null) DnsDohCombo.IsEnabled = !on;
        if (DnsDohUrlBox != null) DnsDohUrlBox.IsEnabled = !on;
        if (DnsDohFallbackCheck != null) DnsDohFallbackCheck.IsEnabled = !on;
        if (DnsCloakCheck != null) DnsCloakCheck.IsEnabled = !on;
        UpdateDnsStats();
    }

    private void UpdateDnsStats()
    {
        if (DnsStatQueries == null) return;
        Controls.RollingNumber.Set(DnsStatQueries, _dnsResolver.Total, WholeN0);
        Controls.RollingNumber.Set(DnsStatForwarded, _dnsResolver.Forwarded, WholeN0);
        Controls.RollingNumber.Set(DnsStatCached, _dnsResolver.Cached, WholeN0);
        Controls.RollingNumber.Set(DnsStatBlocked, _dnsResolver.Blocked, WholeN0);
        Controls.RollingNumber.Set(DnsStatCloaked, _dnsResolver.CloakedBlocked, WholeN0);
        Controls.RollingNumber.Set(DnsStatObserved, Services.DnsObservations.Count, WholeN0);
    }

    // ======================================================== rule profiles (§10)
    private void RefreshProfileCombo()
    {
        if (ProfileCombo == null) return;
        ProfileCombo.Items.Clear();
        foreach (var n in _firewall.RuleProfileNames) ProfileCombo.Items.Add(n);
        string ap = _firewall.ActiveRuleProfile;
        if (ProfileCombo.Items.Count > 0)
            ProfileCombo.SelectedItem = ap.Length > 0 && ProfileCombo.Items.Contains(ap)
                ? ap : ProfileCombo.Items[0];
        RuleProfileStatus.Text = ap.Length > 0
            ? $"Active profile: {ap}"
            : "No profile applied yet. Save your current rules to create one.";
    }

    private void ProfileSave_Click(object sender, RoutedEventArgs e)
    {
        string name = ProfileNameBox.Text.Trim();
        if (name.Length == 0) { RuleProfileStatus.Text = "Enter a profile name first."; return; }
        _firewall.SaveRuleProfile(name);
        ProfileNameBox.Text = "";
        RefreshProfileCombo();
        ProfileCombo.SelectedItem = name;
        RuleProfileStatus.Text = $"Saved current app rules as '{name}'.";
        Notify("info", $"Profile saved: {name}", "Current app allow/block rules captured.", "rules");
    }

    private void ProfileApply_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileCombo.SelectedItem is not string name)
        { RuleProfileStatus.Text = "Choose a profile to apply."; return; }
        int changed = _firewall.ApplyRuleProfile(name);
        if (changed < 0) { RuleProfileStatus.Text = "Profile not found."; return; }
        RuleProfileStatus.Text = $"Applied '{name}' — {changed} app rule(s) changed.";
        Notify("info", $"Profile applied: {name}", $"{changed} app rule(s) changed.", "rules");
        RebuildAppsList();
    }

    // =============================================== DNS blocklist preset (§5+§3)
    // Curated list for GunWall's own resolver: StevenBlack unified hosts (ads +
    // malware; credited data source). Kept in a plain file beside the app so the
    // JSON config stays small; the user's manual lines remain separate.
    private const string DnsPresetUrl = DnsResolver.PresetUrl;   // one address, shared with the service (0.99.229)
    // Same reasoning: a 99,000-domain list the user chose to download should not
    // have to be fetched again after every update.
    private static string DnsPresetPath =>
        Services.ProfilePaths.FileIn(DnsResolver.PresetFileName);
    private static readonly System.Net.Http.HttpClient _dnsPresetHttp =
        new() { Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 64 * 1024 * 1024 };

    private static List<string> LoadDnsPresetLines()
    {
        try
        {
            if (System.IO.File.Exists(DnsPresetPath))
                return System.IO.File.ReadAllLines(DnsPresetPath).ToList();
        }
        catch { }
        return new List<string>();
    }

    /// <summary>Feed the resolver the preset file plus the user's manual lines.</summary>
    /// <param name="lines">The saved lines, or null for what the box says.</param>
    private void ApplyDnsBlocklists(IEnumerable<string>? lines = null)
    {
        // Filters installed for previously blocked domains must go when the list
        // changes, or removing a domain would leave its addresses blocked with
        // nothing in the interface explaining why. Using the service, the SERVICE
        // does this when its list changes (0.99.230): from here it ran at every
        // start, counted as loosening, and with Protect settings on asked for
        // administrator approval just for opening GunWall.
        if (!Remote) try
        {
            int cleared = _firewall.ClearDomainReactiveBlocks();
            Upkeep.ResetDomainMemory();
            if (cleared > 0)
                Services.DiagnosticLog.Log($"Blocklist changed: removed {cleared} blocked-domain filter(s).");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ClearDomainReactiveBlocks", ex); }

        var merged = LoadDnsPresetLines();
        merged.AddRange(lines ?? DnsBlockLines(DnsBlockBox.Text));
        _dnsResolver.SetBlocklist(merged);
    }

    private void RefreshDnsPresetStatus()
    {
        if (DnsPresetStatus == null) return;
        DnsPresetStatus.Text = System.IO.File.Exists(DnsPresetPath)
            ? $"Preset active · {_dnsResolver.BlockedDomainCount:N0} domains in the resolver's blocklist. Delete dns-blocklist-preset.txt to remove."
            : "No preset loaded - the resolver only blocks the lines you add below.";
    }

    private async void DnsPreset_Click(object sender, RoutedEventArgs e)
    {
        DnsPresetBtn.IsEnabled = false;
        DnsPresetStatus.Text = "Downloading preset… (a few MB)";
        try
        {
            if (Remote)
            {
                // The service fetches it into the data folder (0.99.229): the window
                // cannot write there. Same address, same size check.
                await _firewall.DownloadDnsPresetInServiceAsync();
            }
            else
            {
                string body = await _dnsPresetHttp.GetStringAsync(DnsPresetUrl);
                if (body.Length < 10000) throw new Exception("Response too small - unexpected content.");
                System.IO.File.WriteAllText(DnsPresetPath, body);
            }
            ApplyDnsBlocklists();
            RefreshDnsPresetStatus();
            Notify("good", "DNS preset loaded",
                   $"{_dnsResolver.BlockedDomainCount:N0} domains now blocked by GunWall's resolver.", "network");
        }
        catch (Exception ex)
        {
            DnsPresetStatus.Text = $"Download failed: {ex.Message}";
        }
        finally { DnsPresetBtn.IsEnabled = true; }
    }

    // ====================================================== captive portal (§9)
    private async void CheckPortal_Click(object sender, RoutedEventArgs e)
    {
        CheckPortalBtn.IsEnabled = false;
        PortalStatus.Text = "Checking connectivity\u2026";
        try
        {
            var r = await CaptivePortalService.CheckAsync();
            PortalStatus.Text = r.Detail;
            if (r.Captive)
                Notify("warn", "Captive portal detected",
                       "A login page is intercepting traffic. Use Portal mode to reach it.", "network");
        }
        finally { CheckPortalBtn.IsEnabled = true; }
    }

    private void PortalMode_Click(object sender, RoutedEventArgs e)
    {
        var until = _firewall.SnoozeProtection(TimeSpan.FromMinutes(5));
        PortalStatus.Text = $"Portal mode: filtering paused until {until.ToLocalTime():HH:mm:ss}. " +
                            "Open a browser, complete the portal login, and protection resumes on its own.";
        UpdateStatusBanner();
    }

    // ===================================================== notification center (§13)
    /// <summary>Record a notable event in the Alerts page and bump the sidebar
    /// badge when the page isn't open. Safe to call from any UI-thread path.</summary>
    private void Notify(string kind, string title, string detail, string cat = "general", DateTime? utc = null, string network = "", SiteBlock? site = null, string program = "", string about = "")
    {
        // Categories the user silenced in Settings never reach the Alerts page.
        // The list comes from the service in service mode: with the service gone
        // the read throws, and a notice that throws took the reconnect down with
        // it (0.99.211) - when it cannot be checked, the notice is shown.
        try { if (_firewall.MutedAlertCategories.Contains(cat)) return; }
        catch (Exception) { /* service not connected: show it */ }

        try
        {
            if (AlertsList == null) return;
            _notifications.Insert(0, new AppNotification { Kind = kind, Title = title, Detail = detail, Time = utc?.ToLocalTime() ?? DateTime.Now, Network = network, Site = site, Program = program, About = about });
            while (_notifications.Count > MaxNotifications)
                _notifications.RemoveAt(_notifications.Count - 1);
            if (!_alertsVisible) _unreadNotifications++;
            RefreshAlertsBadge();
        }
        catch { /* notifications must never break the caller */ }
    }

    /// <summary>What the enforcement wants the user told. One about a program or a new network
    /// also comes up in the corner (0.99.261), except over a full-screen app when popups wait for that.</summary>
    private void ShowNotice(UpkeepNotice n)
    {
        Notify(n.Level, n.Title, n.Body, n.Category, n.Utc, n.Network, n.Site);
        if (!n.InCorner) return;
        try
        {
            if (_firewall.FullscreenSilent && Services.FullscreenDetector.IsFullscreenAppActive()) return;
            if (n.Network.Length > 0)
                ToastWindow.Show(ShortNetwork(n.Title), n.Body, n.Level, onClick: () => OpenAt("Security"),
                                 actionText: "It's home", onAction: () => MakeHome(n.Network));
            else if (n.Site is { } site)
                ToastWindow.Show($"{ShortSite(site.Name)} is blocked", n.Body.Replace($" ({site.Entry})", ""), n.Level, onClick: () => OpenAt("Alerts"),
                                 actionText: "Allow site", onAction: () => AllowSite(site));
            else if (n.Program.Length == 0)
                ToastWindow.Show(n.Title, n.Body, n.Level, onClick: () => OpenAt(n.Category == "network" ? "Network" : "Alerts"));
            else
                ToastWindow.Show(n.Title, n.Body, n.Level, onClick: () => OpenAt("Alerts"),
                                 actionText: "Show", onAction: () => RevealApp(n.Program));
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ShowNotice", ex); }
    }

    private void AlertAllowSite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SiteBlock site }) AllowSite(site);
    }

    /// <summary>Lets a site through on this PC (0.99.267), with Undo in the notice that follows.</summary>
    private async void AllowSite(SiteBlock site)
    {
        if (!await SetSiteAllowed(site, allowed: true)) return;
        // Answered: its button goes from Alerts.
        for (int i = 0; i < _notifications.Count; i++)
            if (_notifications[i] is { } n && n.Site == site)
                _notifications[i] = new AppNotification { Kind = n.Kind, Title = n.Title, Detail = "Allowed on this PC.", Time = n.Time };
        ToastWindow.Show($"{ShortSite(site.Entry)} is allowed", "Reload the page.", actionText: "Undo", onAction: async () =>
        {
            if (await SetSiteAllowed(site, allowed: false)) ToastWindow.Show("Undone", $"{ShortSite(site.Entry)} is blocked again.");
        });
    }

    /// <summary>A long name loses its beginning in the notice: the end says whose site it is.</summary>
    internal static string ShortSite(string name) => name.Length > 21 ? "\u2026" + name[^20..] : name;

    private async Task<bool> SetSiteAllowed(SiteBlock site, bool allowed)
    {
        try
        {
            await OffWindow(() =>
            {
                _firewall.SetSiteAllowed(site.List, site.Entry, allowed);
                Services.HostsFileService.FlushDns();
            });
            if (site.List == SiteBlock.Dns)
            {
                // The box as well: its next Apply writes every line. What is being typed there stays.
                string line = "@@" + site.Entry;
                var lines = DnsBlockLines(DnsBlockBox.Text).Where(l => !l.Equals(line, StringComparison.OrdinalIgnoreCase)).ToList();
                if (allowed) lines.Add(line);
                DnsBlockBox.Text = string.Join(Environment.NewLine, lines);
                ApplyDnsBlocklists(_firewall.DnsResolverBlocklist);
            }
            UpdateCustomListStatus();
            BuildBlocklistCatUi();
            return true;
        }
        catch (Exception ex) { ShowError(ex); return false; }
    }

    /// <summary>Two lines in the notice; Alerts and the card have the whole name.</summary>
    internal static string ShortNetwork(string title) => title.Length > 28 ? title[..27].TrimEnd() + "\u2026" : title;

    /// <summary>Notices raised while no window was open, or by an import.</summary>
    private void ShowHeldNotices()
    {
        try { foreach (var n in _firewall.TakeHeldNotices()) ShowNotice(n); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ShowHeldNotices", ex); }
    }

    private void RefreshAlertsBadge()
    {
        // The count is a badge now rather than text appended to the label. The
        // old form made the row's width jump as the number changed, and in a
        // narrow rail that pushed the label into an ellipsis; the design puts it
        // in a fixed-width pill on the right instead.
        if (AlertsBadge == null || AlertsBadgeText == null) return;
        if (_unreadNotifications > 0)
        {
            AlertsBadgeText.Text = _unreadNotifications > 99 ? "99+" : _unreadNotifications.ToString();
            AlertsBadge.Visibility = Visibility.Visible;
        }
        else AlertsBadge.Visibility = Visibility.Collapsed;
        // The unread count is the nav badge on Alerts; the footer line that
        // also stated it went with the footer in 0.99.43.
        if (AlertsEmpty != null)
            AlertsEmpty.Visibility = _notifications.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ======================================================== data usage (§7b)
    // ------------------------------ enforcement on live connections
    // P2P/direct blocks, blocked-domain blocks, the tamper watch and access rules
    // live in GunWall.Core's EngineUpkeep (0.99.203), so the background service
    // runs them too. Built on first use: it needs the resolver's blocklist.
    private EngineUpkeep? _upkeep;
    private EngineUpkeep Upkeep => _upkeep ??= new EngineUpkeep(_engineLocal,
        () => _dnsResolver.BlockedDomainCount,
        n => { try { return _dnsResolver.IsBlocked(n); } catch { return false; } });

    // ------------------------------ §1: per-app access policy editor dialog
    private void AccessRules_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not AppInfo app) return;
        try { ShowAccessRulesDialog(app); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("AccessRules", ex); ShowError(ex); }
    }

    // ------------------------------ rules on a schedule (0.99.263)
    private void Hours_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is AppInfo app) ShowHours(app);
    }

    private void ShowHours(AppInfo app)
    {
        if (!RequireEngine()) return;
        try
        {
            string path = app.ExecutablePath;
            var had = _firewall.GetProgramHours().FirstOrDefault(p => string.Equals(p.ExecutablePath, path, StringComparison.OrdinalIgnoreCase));
            if (!AskHours(app.Name, had?.Hours, rule: false, out var hours) || had == null && hours == null) return;
            if (had == null && !BlockAnyway(app.Name, path)) return;
            if (had == null) _firewall.AddProgramHours(path, app.Name, hours!);
            else _firewall.SetProgramHours(path, app.Name, hours);
            RebuildAppsList();
        }
        catch (Services.Remote.SettingsLockedException) { }   // approval not given: nothing changed
        catch (Exception ex) { ShowError(ex); }
    }

    private bool AskHours(string name, Services.RuleHours? now, bool rule, out Services.RuleHours? hours)
    {
        string kept = _firewall.HoursZone;
        var zone = TimeZoneInfo.Local;
        if (kept.Length > 0) try { zone = TimeZoneInfo.FindSystemTimeZoneById(kept); } catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { }
        string note = string.Join("\n", new[]
        {
            _firewall.StrictMode ? "" : "Protection is off: hours are not applied.",
            Remote ? "" : "This copy has no background service: hours are kept only while GunWall is open.",
            zone.Id == TimeZoneInfo.Local.Id ? "" : $"Protect settings keeps the time of {zone.DisplayName}. Turn it off and on again to use the time of this PC.",
        }.Where(s => s.Length > 0));
        var dlg = new HoursWindow(name, now, rule, zone, note) { Owner = this };
        bool saved = dlg.ShowDialog() == true;
        hours = saved ? dlg.Hours : now;
        return saved;
    }

    /// <summary>Asked before a program Windows or many apps share is blocked, for good or by hours.</summary>
    private static bool BlockAnyway(string name, string path)
    {
        if (SharedRuntimes.IsWebView2(path)
            && ThemedMessageBox.Show(SharedRuntimes.WebView2Note + "\n\nBlock Microsoft Edge WebView2 anyway?",
                "Caution: shared by many apps", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return false;
        return !FirewallManager.IsCriticalProcess(path)
            || ThemedMessageBox.Show($"{name} is a core Windows process. Blocking it can break networking, " +
                "updates, or sign-in.\n\nBlock it anyway?",
                "Caution: system process", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }

    private Services.RuleHours? _ruleHours;

    private void RuleWhen_Click(object sender, RoutedEventArgs e)
    {
        try { if (AskHours("the new rule", _ruleHours, rule: true, out var hours)) SetRuleWhen(hours); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SetRuleWhen(Services.RuleHours? hours)
    {
        _ruleHours = hours;
        RuleWhen.Content = hours == null ? "Always" : "At set times";
        RuleWhen.ToolTip = hours?.Text;
    }

    /// <summary>A self-contained editor for one app's ordered access policy:
    /// add/remove/reorder/toggle rules, pick the default action, apply presets.
    /// Edits a working copy; only writes back on Save.</summary>
    private void ShowAccessRulesDialog(AppInfo app)
    {
        // Work on a deep copy so Cancel is lossless.
        var live = _firewall.GetAccessPolicy(app.ExecutablePath);
        var work = new GunWall.Models.AppAccessPolicy { AppPath = app.ExecutablePath };
        work.DefaultBlock = live?.DefaultBlock ?? false;
        if (live != null)
            foreach (var r in live.Rules)
                work.Rules.Add(new GunWall.Models.AppAccessRule
                { Action = r.Action, EntityType = r.EntityType, Value = r.Value, Enabled = r.Enabled });

        var list = new ItemsControl { Margin = new Thickness(0, 4, 0, 8) };
        var defaultCombo = new ComboBox
        {
            MinWidth = 150,
            Padding = new Thickness(10, 6, 10, 6),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(defaultCombo, "When no rule matches");
        defaultCombo.Items.Add(new ComboBoxItem { Content = "Allow (default)", Tag = "allow" });
        defaultCombo.Items.Add(new ComboBoxItem { Content = "Block everything else", Tag = "block" });
        defaultCombo.SelectedIndex = work.DefaultBlock ? 1 : 0;

        void Rebuild()
        {
            var panels = new List<UIElement>();
            for (int i = 0; i < work.Rules.Count; i++)
            {
                int idx = i; // capture
                var r = work.Rules[idx];
                var row = new Border
                {
                    Background = (Brush)System.Windows.Application.Current.FindResource("BgElevated"),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var order = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var up = new Button { Content = "\u25B2", Width = 22, Height = 20, Margin = new Thickness(0, 0, 2, 0), FontSize = 8, IsEnabled = idx > 0 };
                var dn = new Button { Content = "\u25BC", Width = 22, Height = 20, Margin = new Thickness(0, 0, 6, 0), FontSize = 8, IsEnabled = idx < work.Rules.Count - 1 };
                up.Click += (_, _) => { (work.Rules[idx - 1], work.Rules[idx]) = (work.Rules[idx], work.Rules[idx - 1]); Rebuild(); };
                dn.Click += (_, _) => { (work.Rules[idx + 1], work.Rules[idx]) = (work.Rules[idx], work.Rules[idx + 1]); Rebuild(); };
                order.Children.Add(up); order.Children.Add(dn);
                Grid.SetColumn(order, 0); g.Children.Add(order);

                var txt = new TextBlock
                {
                    Text = r.Summary,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Brush)System.Windows.Application.Current.FindResource(r.Action == "block" ? "BlockText" : "AllowText")
                };
                Grid.SetColumn(txt, 1); g.Children.Add(txt);

                var actions = new StackPanel { Orientation = Orientation.Horizontal };
                var toggle = new Button { Content = r.Enabled ? "Disable" : "Enable", Height = 24, Margin = new Thickness(0, 0, 4, 0) };
                if (TryFindResource("ActionButton") is Style ab) toggle.Style = ab;
                toggle.Click += (_, _) => { r.Enabled = !r.Enabled; Rebuild(); };
                var del = new Button { Content = "Remove", Height = 24 };
                if (TryFindResource("ActionButton") is Style ab2) del.Style = ab2;
                del.Click += (_, _) => { work.Rules.RemoveAt(idx); Rebuild(); };
                actions.Children.Add(toggle); actions.Children.Add(del);
                Grid.SetColumn(actions, 2); g.Children.Add(actions);

                row.Child = g;
                panels.Add(row);
            }
            if (work.Rules.Count == 0)
                panels.Add(new TextBlock
                {
                    Text = "No rules yet. Connections are allowed unless you add block rules or set the default to block.",
                    Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"),
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 2, 2, 2)
                });
            list.ItemsSource = panels;
        }
        Rebuild();

        // ---- add-rule row ----
        // NO fixed Width and NO fixed Height.
        //
        // WPF UI's ComboBox template lays the content out in a "*" column with
        // Margin="{TemplateBinding Padding}", and its default padding is
        // 10,8,10,8. Forcing Height = 28 therefore left twelve pixels of vertical
        // room for text, and the content grid clipped what would not fit.
        //
        // Two earlier attempts at this changed the WIDTH, once from a chrome
        // constant that had been measured on a different control and reused
        // without checking. The template was fetched and read before this third
        // attempt, rather than reasoned about again.
        //
        // MinWidth keeps a sensible shape when the list is short; nothing caps
        // either dimension, so the control is as large as its own template needs.
        var actionCombo = new ComboBox
        {
            MinWidth = 90,
            Padding = new Thickness(10, 6, 10, 6),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        };
        actionCombo.Items.Add(new ComboBoxItem { Content = "Block", Tag = "block" });
        actionCombo.Items.Add(new ComboBoxItem { Content = "Allow", Tag = "allow" });
        actionCombo.SelectedIndex = 0;
        System.Windows.Automation.AutomationProperties.SetName(actionCombo, "Rule action");
        var typeCombo = new ComboBox
        {
            MinWidth = 110,
            Padding = new Thickness(10, 6, 10, 6),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        };
        foreach (var (label, tag) in new[] { ("Domain", "domain"), ("Country", "country"), ("Continent", "continent"),
                 ("ASN", "asn"), ("IP", "ip"), ("IP range", "cidr"), ("Scope", "scope"), ("Any", "any") })
            typeCombo.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        typeCombo.SelectedIndex = 0;
        System.Windows.Automation.AutomationProperties.SetName(typeCombo, "Rule applies to");
        // Takes the remaining width instead of a fixed 140px. This holds domains and
        // pasted URLs, which are routinely longer than that - a person could not
        // see what they had typed while typing it.
        // Height removed for the same reason as the ComboBoxes beside it: WPF UI's
        // TextBox template binds Height straight to its border and lays the text
        // inside Margin="{TemplateBinding Padding}", so forcing 28px squeezed the
        // text out of view entirely - typed characters were simply not visible.
        //
        // Padding set explicitly rather than inherited. The theme's default is
        // generous enough to leave a visible gap under a single line of text at
        // this size; 6px above and below is enough to breathe without looking
        // half-empty.
        var valueBox = new TextBox
        {
            MinWidth = 220,
            Padding = new Thickness(10, 6, 10, 6),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(valueBox, "Domain, country, ASN or address");
        // Matched to the fields beside it. Left at Height = 28 it would sit short
        // against controls that now size themselves.
        var addBtn = new Button { Content = "Add rule", Padding = new Thickness(14, 6, 14, 6) };
        if (TryFindResource("PrimaryButton") is Style pb) addBtn.Style = pb;
        addBtn.Click += (_, _) =>
        {
            string act = ((ComboBoxItem)actionCombo.SelectedItem).Tag.ToString()!;
            string type = ((ComboBoxItem)typeCombo.SelectedItem).Tag.ToString()!;
            string val = valueBox.Text.Trim();
            if (type != "any" && val.Length == 0) { valueBox.Focus(); return; }

            // A domain rule matches the NAME an address resolved from, so a pasted
            // URL has to be reduced to its hostname or it matches nothing. Without
            // this, pasting "https://www.example.com/" produced a second rule
            // sitting beside the real one, looking identical in the list and
            // silently never firing.
            //
            // Reuses the blocklist box's normaliser rather than repeating it: that
            // one already strips scheme, credentials, path, query, port and the
            // adblock "*." wildcard, and two implementations of one rule is how
            // they drift.
            if (type == "domain")
            {
                string cleaned = Services.DnsResolver.NormalizeBlocklistEntry(val, out string problem);
                if (cleaned.Length == 0)
                {
                    ThemedMessageBox.Show(
                        problem.Length > 0
                            ? $"That is not a domain: {problem}."
                            : "That is not a domain GunWall can match.",
                        "Access rules", MessageBoxButton.OK, MessageBoxImage.Warning);
                    valueBox.Focus();
                    return;
                }
                val = cleaned;
            }

            // Adding the same rule twice is always a mistake, and the duplicate is
            // invisible in a list where both rows read the same.
            if (work.Rules.Any(r => r.EntityType == type
                                    && string.Equals(r.Value, val, StringComparison.OrdinalIgnoreCase)))
            {
                ThemedMessageBox.Show($"There is already a rule for {val}.",
                    "Access rules", MessageBoxButton.OK, MessageBoxImage.Information);
                valueBox.Clear();
                return;
            }

            work.Rules.Add(new GunWall.Models.AppAccessRule { Action = act, EntityType = type, Value = val });
            valueBox.Clear(); Rebuild();
        };
        var addRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        addRow.Children.Add(actionCombo); addRow.Children.Add(typeCombo);
        addRow.Children.Add(valueBox); addRow.Children.Add(addBtn);

        // ---- presets ----
        var presetRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
        void AddPreset(string label, Action apply)
        {
            var b = new Button { Content = label, Height = 26, Margin = new Thickness(0, 0, 6, 6) };
            if (TryFindResource("ActionButton") is Style s2) b.Style = s2;
            b.Click += (_, _) => { apply(); Rebuild(); };
            presetRow.Children.Add(b);
        }
        AddPreset("Allow LAN only", () =>
        {
            work.Rules.Clear();
            work.Rules.Add(new() { Action = "allow", EntityType = "scope", Value = "lan" });
            work.Rules.Add(new() { Action = "allow", EntityType = "scope", Value = "local" });
            work.Rules.Add(new() { Action = "block", EntityType = "scope", Value = "internet" });
            work.DefaultBlock = false; defaultCombo.SelectedIndex = 0;
        });
        AddPreset("Block a domain", () =>
            work.Rules.Add(new() { Action = "block", EntityType = "domain", Value = "doubleclick.net" }));
        AddPreset("Block a country", () =>
            work.Rules.Add(new() { Action = "block", EntityType = "country", Value = "RU" }));
        AddPreset("Block an ASN", () =>
            work.Rules.Add(new() { Action = "block", EntityType = "asn", Value = "AS13335" }));
        AddPreset("Allow only one country", () =>
        {
            work.Rules.Add(new() { Action = "allow", EntityType = "country", Value = "AU" });
            work.DefaultBlock = true; defaultCombo.SelectedIndex = 1;
        });

        // ---- assemble ----
        var content = new StackPanel { Margin = new Thickness(16) };
        content.Children.Add(new TextBlock
        {
            Text = $"Access rules for {app.Name}",
            FontSize = 15, FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("TextPrimary"), Margin = new Thickness(0, 0, 0, 2)
        });
        content.Children.Add(new TextBlock
        {
            Text = "Rules are checked top to bottom; the first match decides. Enforcement is reactive (GunWall blocks a remote when it sees traffic to it) and IPv4-only for geo rules. " +
                   "Domain rules need GunWall's DNS resolver running, since that is what links an address back to the name it came from.",
            Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
        });
        content.Children.Add(new TextBlock { Text = "PRESETS", FontSize = 11, Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"), Margin = new Thickness(0, 0, 0, 4) });
        content.Children.Add(presetRow);
        content.Children.Add(new TextBlock { Text = "RULES", FontSize = 11, Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"), Margin = new Thickness(0, 4, 0, 2) });
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 240, Content = list };
        content.Children.Add(scroll);
        content.Children.Add(new TextBlock { Text = "ADD RULE", FontSize = 11, Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"), Margin = new Thickness(0, 6, 0, 2) });
        content.Children.Add(new TextBlock
        {
            Text = "Value examples:  domain doubleclick.net (covers subdomains)  \u00B7  country RU / AU  \u00B7  " +
                   "continent EU / AS  \u00B7  ASN AS13335  \u00B7  IP 1.2.3.4  \u00B7  range 10.0.0.0/8  \u00B7  " +
                   "scope internet / lan / local",
            FontSize = 10.5, Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4)
        });
        content.Children.Add(addRow);

        var defRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 4) };
        defRow.Children.Add(new TextBlock { Text = "If nothing matches: ", VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)System.Windows.Application.Current.FindResource("TextPrimary"), Margin = new Thickness(0, 0, 8, 0) });
        defRow.Children.Add(defaultCombo);
        content.Children.Add(defRow);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = new Button { Content = "Cancel", Height = 30, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(0, 0, 8, 0) };
        if (TryFindResource("ActionButton") is Style cb) cancel.Style = cb;
        var save = new Button { Content = "Save", Height = 30, Padding = new Thickness(20, 0, 20, 0) };
        if (TryFindResource("PrimaryButton") is Style sb) save.Style = sb;
        btnRow.Children.Add(cancel); btnRow.Children.Add(save);
        content.Children.Add(btnRow);

        var win = new Window
        {
            Title = "Access rules - GunWall",
            Width = 680, SizeToContent = SizeToContent.Height, MaxHeight = 760,
            Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content }
        };
        win.SetResourceReference(BackgroundProperty, "BgPrimary");
        WindowTheme.Attach(win);
        UiZoom.Apply(win);
        cancel.Click += (_, _) => win.Close();
        save.Click += (_, _) =>
        {
            if (!RequireEngine()) return;
            work.DefaultBlock = ((ComboBoxItem)defaultCombo.SelectedItem).Tag.ToString() == "block";
            // Sent whole (0.99.208): editing the object GetOrCreateAccessPolicy
            // returns only works when the engine is in this process.
            _firewall.SetAccessPolicy(app.ExecutablePath, work);
            SayNotYet();
            if (!Remote) Upkeep.ResetAccessMemory(); // let enforcement re-evaluate against the new rules
            RebuildAppsList();
            win.Close();
        };
        win.ShowDialog();
    }

    // ------------------------------ Phase 5: traffic breakdown attribution
    /// <summary>
    /// Attributes this tick's bytes to individual connections and feeds the
    /// breakdown accumulators. With measured ETW bytes each app's real bytes
    /// are split evenly across that app's external connections; otherwise the
    /// NIC total for the tick is split evenly across all external connections
    /// (the same philosophy as the usage estimate).
    /// </summary>
    private void AttributeTrafficBytes(List<ConnectionInfo> conns,
                                       Dictionary<uint, (long Down, long Up)>? measuredByPid,
                                       Dictionary<int, (string Name, string Path)> procs,
                                       double downRate, double upRate)
    {
        try
        {
            var ext = new List<ConnectionInfo>();
            foreach (var c in conns)
            {
                if (string.IsNullOrEmpty(c.RemoteAddress)) continue;
                if (c.RemoteAddress is "127.0.0.1" or "::1" or "0.0.0.0" or "::") continue;
                ext.Add(c); // NetworkStatsService re-guards private/LAN ranges
            }
            if (ext.Count == 0) return;

            if (measuredByPid != null)
            {
                var byPid = new Dictionary<int, List<ConnectionInfo>>();
                foreach (var c in ext)
                {
                    if (!byPid.TryGetValue(c.ProcessId, out var list))
                        byPid[c.ProcessId] = list = new List<ConnectionInfo>();
                    list.Add(c);
                }
                foreach (var (pid, v) in measuredByPid)
                {
                    long bytes = v.Down + v.Up;
                    if (bytes <= 0 || !byPid.TryGetValue((int)pid, out var list)) continue;
                    // The Traffic map: the same even split, with direction kept.
                    long down = v.Down / list.Count, up = v.Up / list.Count;
                    foreach (var c in list) _countryTraffic.AddBytes(MapCountry(c), down, up);
                    long share = bytes / list.Count;
                    if (share <= 0) continue;
                    foreach (var c in list)
                        _stats.RecordTraffic(
                            c.ProcessName.Length > 0 ? c.ProcessName : "PID " + c.ProcessId,
                            c.RemoteAddress, c.Country, c.RemotePort,
                            c.Protocol == "UDP", share);
                }
            }
            else
            {
                long total = (long)((downRate + upRate) * _lastTickDt);
                long share = total / ext.Count;
                long down = (long)(downRate * _lastTickDt / ext.Count), up = (long)(upRate * _lastTickDt / ext.Count);
                foreach (var c in ext) _countryTraffic.AddBytes(MapCountry(c), down, up);
                if (share <= 0) return;
                foreach (var c in ext)
                    _stats.RecordTraffic(
                        c.ProcessName.Length > 0 ? c.ProcessName : "PID " + c.ProcessId,
                        c.RemoteAddress, c.Country, c.RemotePort,
                        c.Protocol == "UDP", share);
            }
        }
        catch (Exception ex) { SampleStepError("AttributeTraffic", ex); }
    }

    // The four Breakdown columns and the usage list keep their collections, so a
    // refresh changes only the rows that changed (0.99.245.2). A new ItemsSource
    // every second made each list recreate every row.
    private readonly RangeObservableCollection<GunWall.Models.BreakRow> _breakApps = new(), _breakHosts = new(),
                                                                       _breakTypes = new(), _breakCountries = new();
    private readonly RangeObservableCollection<UsageRow> _usageRows = new();

    private static void ShowRows<T>(ItemsControl list, RangeObservableCollection<T> rows, List<T> now)
    {
        if (!object.ReferenceEquals(list.ItemsSource, rows)) list.ItemsSource = rows;
        rows.SyncTo(now);
    }

    /// <summary>Refreshes the four Traffic Breakdown columns (top 8 each, bars
    /// scaled to each column's max). Host names arrive via cached reverse DNS
    /// and fill in on the next refresh.</summary>
    private void RefreshBreakdown()
    {
        try
        {
            if (BreakApps == null) return;
            const double maxBar = 110;

            static List<GunWall.Models.BreakRow> ToRows(List<(string Name, long Bytes, string Tip)> src)
            {
                long max = 1;
                foreach (var r in src) if (r.Bytes > max) max = r.Bytes;
                var rows = new List<GunWall.Models.BreakRow>(src.Count);
                foreach (var r in src)
                    rows.Add(new GunWall.Models.BreakRow(
                        r.Name, AppUsageService.FormatBytes(r.Bytes),
                        // Whole pixels (0.99.245.2): scaled to the busiest row, every
                        // bar moved a fraction each second and no row compared equal.
                        Math.Max(2, Math.Round(maxBar * r.Bytes / max)), r.Tip,
                        r.Bytes >= max * 0.6, r.Bytes));
                return rows;
            }

            var apps = new List<(string, long, string)>();
            foreach (var a in _stats.TopAppBytes(8)) apps.Add((a.App, a.Bytes, a.App));
            ShowRows(BreakApps, _breakApps, ToRows(apps));

            var hosts = new List<(string, long, string)>();
            foreach (var hstat in _stats.TopHosts(8))
            {
                if (!_hostDisplayNames.ContainsKey(hstat.Ip))
                {
                    _hostDisplayNames[hstat.Ip] = ""; // pending; resolves in background
                    _ = ResolveHostForBreakdown(hstat.Ip);
                }
                string disp = _hostDisplayNames.TryGetValue(hstat.Ip, out var hn) && hn.Length > 0
                    ? hn : hstat.Ip;
                hosts.Add((disp, hstat.Bytes,
                    $"{hstat.Ip}  \u00B7  {hstat.Apps} app{(hstat.Apps == 1 ? "" : "s")}"));
            }
            ShowRows(BreakHosts, _breakHosts, ToRows(hosts));

            var types = new List<(string, long, string)>();
            foreach (var t in _stats.TopTypes(8)) types.Add((t.Type, t.Bytes, t.Type));
            ShowRows(BreakTypes, _breakTypes, ToRows(types));

            var countries = new List<(string, long, string)>();
            foreach (var cb in _stats.TopCountryBytes(8))
                countries.Add((Services.GeoData.CountryName(cb.Code), cb.Bytes, cb.Code));
            ShowRows(BreakCountries, _breakCountries, ToRows(countries));

            // An empty Countries column looks like "no foreign traffic" when it
            // really means "no geo data" - say which, rather than letting the
            // user draw the wrong conclusion about their own machine.
            if (BreakCountriesHint != null)
                BreakCountriesHint.Visibility =
                    countries.Count == 0 && !_firewall.GeoIpActive
                        ? Visibility.Visible : Visibility.Collapsed;

            bool measured = _etwMeter is { SessionActive: true } && !_etwDegraded;
            BreakSubtitle.Text = measured
                ? "Session totals - measured bytes (ETW), split across each app's connections"
                : "Session totals - estimated per-connection attribution";
        }
        catch (Exception ex) { SampleStepError("RefreshBreakdown", ex); }
    }

    private async Task ResolveHostForBreakdown(string ip)
    {
        try
        {
            string name = await Services.NetInfoService.ResolveHostAsync(ip);
            await Dispatcher.InvokeAsync(() => _hostDisplayNames[ip] = name);
        }
        catch { }
    }

    // ------------------------------ Apps Usage Timeline (Phase 3, rebuilt)
    private DateTime? _usageSelFromUtc, _usageSelToUtc; // active slice, minute-aligned
    private bool _usageDragging;
    private double _usageDragStartX, _usageDragCurX;
    private List<(DateTime MinuteUtc, long Bytes)> _usageSeries = new();
    private int _usageRedrawTick;
    private DateTime _usageDragListRefresh; // throttles live list updates mid-drag

    private TimeSpan CurrentUsageWindow() => UsageWindowCombo?.SelectedIndex switch
    {
        0 => TimeSpan.FromMinutes(5),
        1 => TimeSpan.FromHours(1),
        _ => TimeSpan.FromHours(24)
    };

    private void RefreshUsage()
    {
        if (UsageList == null || UsageWindowCombo == null) return;
        if (!_usageDragging) // mid-drag the list follows the drag handler instead
        {
            if (_usageSelFromUtc is DateTime f && _usageSelToUtc is DateTime t)
                ShowRows(UsageList, _usageRows, _usage.TotalsRange(f, t)); // busiest app first
            else
                ShowRows(UsageList, _usageRows, _usage.Totals(CurrentUsageWindow()));
        }

        // The 5-min and 1-hour strips repaint every tick so the newest minute
        // visibly grows in real time; the 1440-point 24h strip every 5th.
        bool is24h = UsageWindowCombo.SelectedIndex >= 2;
        if (!is24h || ++_usageRedrawTick >= 5)
        {
            _usageRedrawTick = 0;
            RedrawUsageStrip();
        }
    }

    private void UsageWindow_Changed(object sender, SelectionChangedEventArgs e)
    {
        ClearUsageSelection(refresh: false); // a slice belongs to one zoom level
        _usageRedrawTick = 99;
        RefreshUsage();
    }

    /// <summary>Repaints the timeline series: a Catmull-Rom-smoothed area chart
    /// of per-minute totals, same visual language as the main graph. The
    /// selection lives on a separate overlay canvas and is only repositioned,
    /// never rebuilt - that's what keeps dragging smooth.</summary>
    private void RedrawUsageStrip()
    {
        var canvas = UsageStripCanvas;
        if (canvas == null) return;
        try
        {
            double w = canvas.ActualWidth, h = canvas.ActualHeight;
            canvas.Children.Clear();
            if (w < 10 || h < 10) return;

            _usageSeries = _usage.MinuteSeries(CurrentUsageWindow());
            int n = _usageSeries.Count;
            if (n == 0) { UpdateStripSelectionOverlay(); return; }

            long max = 1;
            foreach (var pt in _usageSeries) if (pt.Bytes > max) max = pt.Bytes;

            var pts = new Point[Math.Max(2, n)];
            for (int i = 0; i < pts.Length; i++)
            {
                long bytes = i < n ? _usageSeries[i].Bytes : 0;
                double x = pts.Length == 1 ? w : i * w / (pts.Length - 1);
                double y = h - 3 - (h - 8) * ((double)bytes / max);
                pts[i] = new Point(x, y);
            }
            if (n == 1) pts[1] = new Point(w, pts[0].Y); // degenerate first minute

            // The usage strip was #0A84FF with a gradient from 40% alpha - the
            // same category-colour-as-chrome mistake as the map marker, and the
            // last blue in the interface. Neutral ink over a flat 'fill-up',
            // matching the throughput chart, because brand is already spent here
            // on the drag-selection you pull across this strip: data and
            // selection must not be the same colour.
            var accent = ((SolidColorBrush)System.Windows.Application.Current
                .FindResource("TextPrimary")).Color;
            var stripFill = ((SolidColorBrush)System.Windows.Application.Current
                .FindResource("FillUp")).Color;
            var segs = SplineBeziers(pts);

            var fillGeo = new StreamGeometry();
            using (var ctx = fillGeo.Open())
            {
                ctx.BeginFigure(new Point(pts[0].X, h), isFilled: true, isClosed: true);
                ctx.LineTo(pts[0], isStroked: false, isSmoothJoin: false);
                foreach (var (c1, c2, end) in segs)
                    ctx.BezierTo(c1, c2, end, isStroked: false, isSmoothJoin: true);
                ctx.LineTo(new Point(pts[^1].X, h), isStroked: false, isSmoothJoin: false);
            }
            fillGeo.Freeze();
            var fillBrush = new SolidColorBrush(stripFill);
            fillBrush.Freeze();
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = fillGeo, Fill = fillBrush, IsHitTestVisible = false
            });

            var lineGeo = new StreamGeometry();
            using (var ctx = lineGeo.Open())
            {
                ctx.BeginFigure(pts[0], isFilled: false, isClosed: false);
                foreach (var (c1, c2, end) in segs)
                    ctx.BezierTo(c1, c2, end, isStroked: true, isSmoothJoin: true);
            }
            lineGeo.Freeze();
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = lineGeo, Stroke = new SolidColorBrush(accent), StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false
            });

            UpdateStripSelectionOverlay(); // axis may have slid; re-anchor the slice
        }
        catch (Exception ex) { SampleStepError("UsageStrip", ex); }
    }

    /// <summary>Positions the persistent selection rectangle + handles from the
    /// current drag coordinates or the stored slice times. No allocation.</summary>
    private void UpdateStripSelectionOverlay()
    {
        if (UsageSelRect == null || UsageStripCanvas == null) return;
        double w = UsageStripCanvas.ActualWidth, h = UsageStripCanvas.ActualHeight;
        bool haveSel = _usageSelFromUtc is not null && _usageSelToUtc is not null;
        int n = _usageSeries.Count;
        if (w < 10 || h < 10 || (!_usageDragging && !haveSel) || n == 0)
        {
            UsageSelRect.Visibility = Visibility.Collapsed;
            UsageSelHandleL.Visibility = Visibility.Collapsed;
            UsageSelHandleR.Visibility = Visibility.Collapsed;
            return;
        }

        double x1, x2;
        if (_usageDragging)
        {
            x1 = Math.Min(_usageDragStartX, _usageDragCurX);
            x2 = Math.Max(_usageDragStartX, _usageDragCurX);
        }
        else
        {
            DateTime start = _usageSeries[0].MinuteUtc, end = _usageSeries[n - 1].MinuteUtc;
            double span = Math.Max(1, (end - start).TotalMinutes);
            x1 = (_usageSelFromUtc!.Value - start).TotalMinutes / span * w;
            x2 = (_usageSelToUtc!.Value - start).TotalMinutes / span * w;
        }
        x1 = Math.Clamp(x1, 0, w);
        x2 = Math.Clamp(x2, 0, w);

        UsageSelRect.Height = h;
        UsageSelRect.Width = Math.Max(2, x2 - x1);
        Canvas.SetLeft(UsageSelRect, x1);
        Canvas.SetTop(UsageSelRect, 0);
        UsageSelRect.Visibility = Visibility.Visible;

        UsageSelHandleL.Height = h;
        UsageSelHandleR.Height = h;
        Canvas.SetLeft(UsageSelHandleL, Math.Clamp(x1 - 1, 0, Math.Max(0, w - 3)));
        Canvas.SetLeft(UsageSelHandleR, Math.Clamp(x2 - 1, 0, Math.Max(0, w - 3)));
        Canvas.SetTop(UsageSelHandleL, 0);
        Canvas.SetTop(UsageSelHandleR, 0);
        UsageSelHandleL.Visibility = Visibility.Visible;
        UsageSelHandleR.Visibility = Visibility.Visible;
    }

    private DateTime UsageXToMinuteUtc(double x)
    {
        int n = _usageSeries.Count;
        if (n == 0) return DateTime.UtcNow;
        double w = Math.Max(1, UsageStripCanvas?.ActualWidth ?? 1);
        int idx = (int)Math.Round(Math.Clamp(x, 0, w) / w * (n - 1));
        return _usageSeries[Math.Clamp(idx, 0, n - 1)].MinuteUtc;
    }

    private void UsageStrip_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (UsageStripCanvas == null) return;
        if (_usageSeries.Count == 0) RedrawUsageStrip();
        _usageDragging = true;
        _usageDragStartX = _usageDragCurX = e.GetPosition(UsageStripCanvas).X;
        _usageDragListRefresh = default;
        UsageStripCanvas.CaptureMouse();
        UpdateStripSelectionOverlay();
    }

    private void UsageStrip_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_usageDragging || UsageStripCanvas == null) return;
        _usageDragCurX = e.GetPosition(UsageStripCanvas).X;
        UpdateStripSelectionOverlay();      // cheap: just moves rectangles
        UpdateUsageRangeText(provisional: true);

        // Live A->B feedback: refresh the app list at most ~6x/sec while dragging.
        var now = DateTime.UtcNow;
        if ((now - _usageDragListRefresh).TotalMilliseconds >= 150)
        {
            _usageDragListRefresh = now;
            var f = UsageXToMinuteUtc(Math.Min(_usageDragStartX, _usageDragCurX));
            var t = UsageXToMinuteUtc(Math.Max(_usageDragStartX, _usageDragCurX));
            ShowRows(UsageList, _usageRows, _usage.TotalsRange(f, t));
        }
    }

    private void UsageStrip_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_usageDragging || UsageStripCanvas == null) return;
        _usageDragging = false;
        UsageStripCanvas.ReleaseMouseCapture();
        double a = Math.Min(_usageDragStartX, _usageDragCurX);
        double b = Math.Max(_usageDragStartX, _usageDragCurX);
        if (b - a < 3) { ClearUsageSelection(refresh: true); return; } // plain click clears
        _usageSelFromUtc = UsageXToMinuteUtc(a);
        _usageSelToUtc = UsageXToMinuteUtc(b);
        UpdateUsageRangeText(provisional: false);
        if (UsageRangeClearBtn != null) UsageRangeClearBtn.Visibility = Visibility.Visible;
        UpdateStripSelectionOverlay();
        _usageRedrawTick = 99;
        RefreshUsage();
    }

    private void UsageStrip_SizeChanged(object sender, SizeChangedEventArgs e) => RedrawUsageStrip();

    private void UsageRangeClear_Click(object sender, RoutedEventArgs e) => ClearUsageSelection(refresh: true);

    private void ClearUsageSelection(bool refresh)
    {
        _usageSelFromUtc = _usageSelToUtc = null;
        _usageDragging = false;
        if (UsageRangeClearBtn != null) UsageRangeClearBtn.Visibility = Visibility.Collapsed;
        if (UsageRangeText != null)
            UsageRangeText.Text = "Drag from point A to point B on the timeline to see which apps were active then, busiest first.";
        UpdateStripSelectionOverlay();
        if (refresh) { _usageRedrawTick = 99; RefreshUsage(); }
    }

    private void UpdateUsageRangeText(bool provisional)
    {
        if (UsageRangeText == null) return;
        DateTime f, t;
        if (provisional)
        {
            f = UsageXToMinuteUtc(Math.Min(_usageDragStartX, _usageDragCurX));
            t = UsageXToMinuteUtc(Math.Max(_usageDragStartX, _usageDragCurX));
        }
        else if (_usageSelFromUtc is DateTime sf && _usageSelToUtc is DateTime st) { f = sf; t = st; }
        else return;
        int mins = (int)(t - f).TotalMinutes + 1;
        UsageRangeText.Text =
            $"Slice: {f.ToLocalTime():HH:mm} - {t.ToLocalTime().AddMinutes(1):HH:mm} ({mins} min) - busiest apps in this slice below.";
    }

    // ============================================================ app health (§12)
    /// <summary>Live self-diagnostics card in Settings: the same counters the
    /// diagnostics export records, refreshed each tick while the page is open.</summary>
    private void UpdateHealthCard()
    {
        using var _perf = PerfMonitor.Measure("UpdateHealthCard");
        UploadAlertStatus.Text = _firewall.UploadAlertState;
        UploadAlertStatus.Visibility = UploadAlertStatus.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        SiteNoticeStatus.Text = _firewall.SiteNoticeProblem;
        SiteNoticeStatus.Visibility = SiteNoticeStatus.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (HealthPipeline == null) return;

        HealthPipeline.Text =
            $"Monitoring: {_sampleTicks} ticks, {_sampleErrors} sample / {_detection.DetectErrors} detection errors"
            + (string.IsNullOrEmpty(_lastSampleError) ? "" : $"  \u2014  last: {_lastSampleError}");

        var geo = _firewall.GeoIp;
        HealthGeo.Text = _firewall.GeoIpApiActive
            ? $"GeoIP: API server \u00B7 {geo.ApiOkCount} ok / {geo.ApiFailCount} failed"
            : _firewall.GeoIpRangeCount > 0
                ? $"GeoIP: local database \u00B7 {_firewall.GeoIpRangeCount:N0} ranges"
                : "GeoIP: NO DATA \u2014 country, continent and ASN rules are inactive. "
                  + "Download the database in Security \u2192 GeoIP.";

        HealthDnsObserver.Text = Remote
            ? (_firewall.DnsObserveSystemLookups ? "DNS watch: in the background service" : "DNS watch: off")
            : _dnsObserver.SessionActive
            ? $"DNS watch: active \u00B7 {Services.DnsObservations.Count:N0} names known"
            : Services.DnsObservations.Count > 0
                ? $"DNS watch: off \u00B7 {Services.DnsObservations.Count:N0} names known from GunWall's resolver"
                : "DNS watch: off \u2014 domain rules and 'block direct connections' have no data to match on.";

        HealthDns.Text = _dnsResolver.Running
            ? $"DNS resolver: listening on 127.0.0.1:{_dnsResolver.Port} \u00B7 {_dnsResolver.Total} queries, {_dnsResolver.Blocked} blocked"
            : "DNS resolver: stopped";

        HealthVt.Text = _firewall.VirusTotalKeyState switch
        {
            FirewallManager.VtKeyState.Unreadable => "VirusTotal: key saved on another computer - enter it again in Settings",
            FirewallManager.VtKeyState.Saved =>
                $"VirusTotal: {_firewall.VtCacheCount} verdicts cached \u00B7 {_vtQueue.Count} queued",
            _ => "VirusTotal: no API key set",
        };

        HealthRules.Text =
            $"Rules: {_firewall.AppRuleCount} app \u00B7 {_firewall.CustomRuleCount} custom \u00B7 " +
            $"{_firewall.SystemRuleCount} system  \u2014  engine {(_engineReady ? "active" : "unavailable")}";

        if (HealthEtw != null)
        {
            if (_etwMeter is { SessionActive: true } m)
            {
                long tot = m.EventsTotal;
                long rate = Math.Max(0, tot - _etwHealthPrev);
                _etwHealthPrev = tot;
                HealthEtw.Text =
                    $"ETW meter: active \u00B7 {tot:N0} events ({rate}/s) \u00B7 {m.ParseFailures} parse failures"
                    + (_etwDegraded ? "  \u2014  DEGRADED, estimate in use" : "");
            }
            else
            {
                HealthEtw.Text = _firewall.EtwMeterEnabled
                    ? $"ETW meter: failed \u2014 {(string.IsNullOrEmpty(_etwMeter?.LastError) ? "not started" : _etwMeter!.LastError)} (estimate in use)"
                    : "ETW meter: off (estimate in use)";
            }
        }
    }

    // ---------------------------------------------- ETW byte meter lifecycle
    /// <summary>Starts precise metering. On any failure the estimate stays in
    /// charge and the user is told once - never a blank usage table.</summary>
    private void StartEtwMeter()
    {
        try
        {
            // Through the engine in the portable copy too (0.99.261): it shares the one
            // kernel session with the upload alerts.
            _etwMeter ??= new RemoteByteMeter(() => _firewall);
            _etwDegraded = false;
            _etwIdleTicks = 0;
            _etwLastEvents = 0;
            if (!_etwMeter.Start())
                Notify("warn", "ETW meter unavailable",
                    (_etwMeter.LastError.Length > 0 ? _etwMeter.LastError + " - " : "") +
                    "usage stays on the estimate.", "network");
            UpdateUsageModeText();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("StartEtwMeter", ex); }
    }

    private void StopEtwMeter()
    {
        try { _etwMeter?.Stop(); _etwDegraded = false; UpdateUsageModeText(); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("StopEtwMeter", ex); }
    }

    /// <summary>The usage panel says which engine produced its numbers.</summary>
    private void UpdateUsageModeText()
    {
        if (UsageModeText == null) return;
        bool live = _etwMeter is { SessionActive: true } && !_etwDegraded;
        UsageModeText.Text = live
            ? "Measured: per-app bytes come straight from the Windows kernel network provider (ETW). Pick a short window right after a spike to see what caused it."
            : "Estimated: totals are attributed to apps by their share of active connections in each interval. Pick a short window right after a spike to see what caused it.";
    }

    // ---------------------------------------------- §3 Phase 2: system routing

    /// <summary>Reflect persisted routing state in the toggles + status line.</summary>
    /// <summary>
    /// One-time safety migration. Earlier versions could point this PC's
    /// adapters at 127.0.0.1 ("route this PC's DNS through GunWall"). That
    /// feature has been removed, so anyone upgrading with it still switched on
    /// would be left with adapters aimed at a resolver they can no longer
    /// manage - and no way to undo it from the interface. This restores their
    /// DNS once and clears the saved state, so removing the feature can never
    /// strand a machine.
    /// </summary>
    private void RestoreSystemDnsIfPreviouslyRouted()
    {
        try
        {
            if (!_firewall.DnsRedirectActive) return;

            int n = DnsService.RestoreAdapters(_firewall.DnsSavedAdapters);

            // Restoring the saved list is not sufficient on its own - see
            // ClearLoopbackRedirects. Sweep for anything still aimed at our own
            // resolver so no adapter can be left stranded.
            int swept = DnsService.ClearLoopbackRedirects();

            _firewall.SaveDnsRedirectState(false, false, null);
            Services.DiagnosticLog.Log(
                $"System DNS routing has been removed from GunWall; restored {n} saved adapter(s)" +
                (swept > 0 ? $" and cleared {swept} further leftover redirect(s)" : "") + ".");
            Notify("info", "System DNS restored",
                   "GunWall no longer changes this PC's DNS settings. Your adapters have been "
                   + "returned to the servers they used before.", "network");
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("RestoreSystemDnsIfPreviouslyRouted", ex);
        }
    }

    // ================================================================ activity
    private void RecordActivity(List<ConnectionInfo> conns)
    {
        foreach (var c in conns)
        {
            if (string.IsNullOrEmpty(c.RemoteAddress)) continue;          // UDP listeners
            if (c.RemoteAddress is "0.0.0.0" or "::") continue;            // unbound
            string key = $"{c.ProcessId}|{c.RemoteAddress}:{c.RemotePort}";
            if (!_seenConnections.Add(key)) continue;

            LogActivity(new NetActivityEvent
            {
                ProcessName = c.ProcessName,
                Detail = $"connected to {c.RemoteEndpoint} ({c.Protocol})"
            });
            while (_activity.Count > MaxActivity) _activity.RemoveAt(_activity.Count - 1);
        }
        // Keep the dedupe set bounded.
        if (_seenConnections.Count > 8000) _seenConnections.Clear();
    }

    /// <summary>Inserts an activity row and trims the in-memory log to the configured cap.</summary>
    private void LogActivity(NetActivityEvent ev)
    {
        _activity.Insert(0, ev);
        int max = _firewall.MaxLogEntries;
        if (max > 0) while (_activity.Count > max) _activity.RemoveAt(_activity.Count - 1);
    }

    /// <summary>Inserts a packet row and trims the in-memory log to the configured cap.</summary>
    private void LogPacket(PacketLogEntry ev)
    {
        _packets.Insert(0, ev);
        int max = _firewall.MaxLogEntries;
        if (max > 0) while (_packets.Count > max) _packets.RemoveAt(_packets.Count - 1);
    }

    private void ClearActivity_Click(object sender, RoutedEventArgs e)
    {
        if (_firewall.ConfirmClearLogs && ThemedMessageBox.Show(
                "Clear the activity log?", "GunWall",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _activity.Clear();
    }

    private void ClearPackets_Click(object sender, RoutedEventArgs e)
    {
        if (_firewall.ConfirmClearLogs && ThemedMessageBox.Show(
                "Clear the packets log?", "GunWall",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _packets.Clear();
    }

    // ========================================== connection history (0.99.258)
    private readonly RangeObservableCollection<HistoryRow> _history = new();
    private System.Windows.Threading.DispatcherTimer? _historyTimer;
    private int _historyAsk;              // the latest question; an older answer is dropped
    private bool _historyFilling;         // the page's controls are being set, not used
    private int _historyDays = 7, _historyStored;
    private bool? _historyBlocked;
    private bool _historyStart;           // what the button in the frame does

    /// <summary>The page's controls from the engine, then the rows. Called when the page
    /// opens and after every change; it does not refresh by itself.</summary>
    private async void LoadHistory()
    {
        int ask = ++_historyAsk;
        try
        {
            RefreshHistoryControls();
            SyncTableQueries();
            if (_history.Count == 0) GunWall.Controls.Table.SetPhase(HistoryList, GunWall.Controls.TablePhase.Loading);
            var r = await _firewall.SearchHistoryAsync(new HistoryQuery(HistorySearch.Text,
                DateTime.Today.AddDays(1 - _historyDays).ToUniversalTime(), _historyBlocked));
            if (ask != _historyAsk || r.Replaced) return;
            ShowHistory(r);
        }
        catch (Exception ex)
        {
            if (ask != _historyAsk) return;
            bool locked = ex is Services.Remote.SettingsLockedException;
            if (!locked) Services.DiagnosticLog.LogException("LoadHistory", ex);
            ShowHistoryState(locked ? "The history is locked" : "The history could not be read",
                locked ? "Protect settings is on, so reading it needs an administrator's approval." : ex.Message,
                locked ? "Unlock" : "Try again", start: false);
        }
    }

    private void RefreshHistoryControls()
    {
        _historyFilling = true;
        try
        {
            int keep = _firewall.HistoryDays;
            HistoryKeep.SelectedIndex = Array.IndexOf(ConnectionHistory.DayChoices, keep);
            HistoryToggle.Content = _firewall.HistoryRecording ? "Stop recording" : "Start recording";
            History30.Visibility = keep >= 30 ? Visibility.Visible : Visibility.Collapsed;
            History90.Visibility = keep >= 90 ? Visibility.Visible : Visibility.Collapsed;
            if (_historyDays > keep) _historyDays = 7;
            (_historyDays switch { 1 => HistoryToday, 30 => History30, 90 => History90, _ => History7 }).IsChecked = true;
            if (_historyBlocked == null) HistoryAll.IsChecked = true;
        }
        finally { _historyFilling = false; }
    }

    private void ShowHistory(HistoryResult r)
    {
        bool on = _firewall.HistoryRecording;
        _historyStored = r.DaysStored;
        _history.ReplaceAll(r.Rows.Select(hit => new HistoryRow(hit)));
        GunWall.Controls.Table.SetPhase(HistoryList, GunWall.Controls.TablePhase.Ready);
        if (!on && r.DaysStored == 0 && r.Total == 0)
        {
            ShowHistoryState("Connection history is off",
                r.Problem.Length > 0 ? r.Problem
                    : "Start it to see later what a program connected to and whether it was blocked. It stays on this PC and is deleted after " + _firewall.HistoryDays + " days.",
                "Start recording", start: true);
            return;
        }
        SetHistoryFrame(false);
        HistoryStatus.Text = $"{(on ? "Recording" : "Not recording")}  \u00B7  {r.DaysStored:N0} {(r.DaysStored == 1 ? "day" : "days")}, {FormatBytes(r.Bytes)}";
        HistoryWarning.Text = string.Join(" ", new[]
        {
            r.Problem,
            on && !_firewall.ExperimentalEvents ? "Kernel event detection is off in Settings, so nothing new is recorded." : "",
            r.LeftOut > 0 ? $"{r.LeftOut:N0} connections were left out: a size limit was reached, or the disk could not be written." : "",
        }.Where(s => s.Length > 0));
        HistoryWarning.Visibility = HistoryWarning.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryCount.Text = r.Total > r.Rows.Count ? $"{r.Rows.Count:N0} of {r.Total:N0} - search to narrow it down"
                          : r.Total == 0 ? "" : $"{r.Total:N0} {(r.Total == 1 ? "result" : "results")}";
    }

    private void ShowHistoryState(string title, string text, string button, bool start)
    {
        _historyStart = start;
        _history.Clear();   // locked: what was shown before goes as well
        HistoryStateTitle.Text = title;
        HistoryStateText.Text = text;
        HistoryStateButton.Content = button;
        SetHistoryFrame(true);
    }

    private void SetHistoryFrame(bool shown)
    {
        HistoryState.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        HistoryTools.Visibility = HistoryBar.Visibility = HistoryFilters.Visibility = HistoryBody.Visibility =
            shown ? Visibility.Collapsed : Visibility.Visible;
    }

    private void HistoryStateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_historyStart) HistoryToggle_Click(sender, e); else LoadHistory();
    }

    private void HistoryToggle_Click(object sender, RoutedEventArgs e) =>
        ChangeHistory(() => _firewall.SetHistoryRecording(!_firewall.HistoryRecording));

    private void ChangeHistory(Action change)
    {
        try { change(); }
        catch (Services.Remote.SettingsLockedException) { }   // approval not given: nothing changed
        catch (Exception ex) { ShowError(ex); }
        LoadHistory();
    }

    private void HistoryKeep_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_historyFilling || HistoryKeep.SelectedIndex < 0) return;
        int days = ConnectionHistory.DayChoices[HistoryKeep.SelectedIndex];
        if (days < _historyStored && ThemedMessageBox.Show(
                $"Everything older than {days} days is deleted now. This cannot be undone.", "Keep history for",
                MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) { RefreshHistoryControls(); return; }
        ChangeHistory(() => _firewall.SetHistoryDays(days));
    }

    private void HistoryRange_Checked(object sender, RoutedEventArgs e)
    {
        if (_historyFilling || sender is not RadioButton { Tag: string days }) return;
        _historyDays = int.Parse(days);
        LoadHistory();
    }

    private void HistoryVerdict_Checked(object sender, RoutedEventArgs e)
    {
        if (_historyFilling || sender is not RadioButton { Tag: string verdict }) return;
        _historyBlocked = verdict == "all" ? null : verdict == "blocked";
        LoadHistory();
    }

    private void HistorySearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_historyTimer == null)
        {
            _historyTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _historyTimer.Tick += (_, _) => { _historyTimer.Stop(); LoadHistory(); };
        }
        _historyTimer.Stop();
        _historyTimer.Start();
    }

    /// <summary>Always asks, whatever "Confirm before clearing" says: these rows exist
    /// nowhere else.</summary>
    private async void HistoryClear_Click(object sender, RoutedEventArgs e)
    {
        if (ThemedMessageBox.Show("Delete the whole connection history? This cannot be undone."
                + (_firewall.UploadAlertMB > 0 ? " Upload alerts start learning again for 7 days." : ""), "Clear history",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try { await _firewall.ClearHistoryAsync(); }
        catch (Services.Remote.SettingsLockedException) { }
        catch (Exception ex) { ShowError(ex); }
        LoadHistory();
    }

    private void HistorySelected(object sender, SelectionChangedEventArgs e)
    {
        var row = HistoryList.SelectedItem as HistoryRow;
        HistoryInspector.Visibility = row == null ? Visibility.Collapsed : Visibility.Visible;
        if (row == null) return;
        HistoryApp.Text = row.App;
        HistorySite.Text = row.Site;
        HistoryDetails.ItemsSource = row.Details();
    }

    // ================================================================ custom rules
    private string _ruleHoursShown = "";
    private string RuleHoursState() => string.Join('|', _firewall.CustomRules.Where(r => r.Hours != null).Select(r => r.StatusText));

    /// <summary>A rule with hours changes by itself while the page is open (0.99.263).</summary>
    private void FollowRuleHours()
    {
        if (!_serviceLost && PanelRules.Visibility == Visibility.Visible && RuleHoursState() != _ruleHoursShown) RefreshRulesList();
    }

    private void RefreshRulesList()
    {
        if (RulesList == null) return;
        _ruleHoursShown = RuleHoursState();
        RulesList.ItemsSource = null;
        RulesList.ItemsSource = _firewall.CustomRules;
        if (BlocklistCount != null)
            BlocklistCount.Text = $"{_firewall.Blocklist.Count} address(es) blocked. " +
                                  "Paste IPv4 addresses (one per line) to add more.";
    }

    private void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        try
        {
            bool block = (RuleAction.SelectedIndex == 0);
            bool outbound = (RuleDirection.SelectedIndex == 0);
            string protocol = ((ComboBoxItem)RuleProtocol.SelectedItem)?.Content?.ToString() ?? "Any";
            string addr = RuleAddress.Text?.Trim() ?? "";
            int port = 0;
            if (!string.IsNullOrWhiteSpace(RulePort.Text) && (!int.TryParse(RulePort.Text.Trim(), out port) || port is < 1 or > 65535))
            {
                ThemedMessageBox.Show("Port must be a number from 1 to 65535 (or blank for any).", "GunWall",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            int localPort = 0;
            if (!string.IsNullOrWhiteSpace(RuleLocalPort.Text) && (!int.TryParse(RuleLocalPort.Text.Trim(), out localPort) || localPort is < 1 or > 65535))
            {
                ThemedMessageBox.Show("Local port must be a number from 1 to 65535 (or blank for any).", "GunWall",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!string.IsNullOrEmpty(addr) && !FirewallManager.IsFilterableBlocklistEntry(addr))
            {
                ThemedMessageBox.Show("Address must be a valid IPv4 (e.g. 1.2.3.4) or subnet " +
                    "(e.g. 192.168.1.0/24), or blank for any.", "GunWall",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var rule = new CustomRule
            {
                Block = block,
                Outbound = outbound,
                Protocol = protocol,
                RemoteAddress = addr,
                RemotePort = port,
                LocalPort = localPort,
                Enabled = true,
                Hours = _ruleHours
            };
            _firewall.AddCustomRule(rule);
            RefreshRulesList();

            // From the profile: the service's copy knows, not the one that was sent to it.
            // One with hours is not in force while it waits, or while protection is off.
            if (_firewall.CustomRules.FirstOrDefault(r => r.Id == rule.Id) is { Applied: false } saved
                && _firewall.StrictMode && (saved.Hours == null || saved.HoursOn))
                ThemedMessageBox.Show(
                    "The rule was saved but the firewall filter could not be applied on this " +
                    "system (the condition may be unsupported). It shows as 'Not applied'.",
                    "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);

            RuleAddress.Clear();
            RulePort.Clear();
            RuleLocalPort.Clear();
            SetRuleWhen(null);
            SayNotYet();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void RemoveRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string id)
        {
            try
            {
                if (!_firewall.RemoveCustomRule(id))
                    ThemedMessageBox.Show("This rule is protected. Unprotect it first to delete it.",
                        "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
                RefreshRulesList();
            }
            catch (Exception ex) { ShowError(ex); }
        }
    }

    private void ProtectRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string id)
        {
            var rule = _firewall.CustomRules.FirstOrDefault(r => r.Id == id);
            if (rule == null) return;
            _firewall.SetCustomRuleProtected(id, !rule.Protected);
            RefreshRulesList();
        }
    }

    private void AddBlocklist_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        try
        {
            var lines = (BlocklistInput.Text ?? "")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var notUsable = lines.Where(l => !l.StartsWith('#') && !FirewallManager.IsFilterableBlocklistEntry(l)).ToList();
            int n = _firewall.AddToBlocklist(lines);
            BlocklistInput.Text = string.Join(Environment.NewLine, notUsable);   // left to correct
            RefreshRulesList();
            ThemedMessageBox.Show($"Added {n} address(es) to the blocklist." + (n > 0 ? NotYet : "")
                + (notUsable.Count == 0 ? "" : $"\n\n{notUsable.Count} line(s) not added - only IPv4 addresses and subnets, such as 203.0.113.0/24, can be blocked here:\n"
                    + string.Join("\n", notUsable.Take(5).Select(l => l.Length > 60 ? l[..60] + "..." : l)) + (notUsable.Count > 5 ? "\n..." : "")),
                "GunWall", MessageBoxButton.OK, notUsable.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ClearBlocklist_Click(object sender, RoutedEventArgs e)
    {
        try { _firewall.ClearBlocklist(); RefreshRulesList(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void PacketsSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        SyncTableQueries();
        string q = PacketsSearch.Text?.Trim() ?? "";
        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_packets);
        if (string.IsNullOrEmpty(q))
        {
            view.Filter = null;
        }
        else
        {
            view.Filter = o =>
            {
                if (o is not PacketLogEntry p) return false;
                return p.AppName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.RemoteEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.Protocol.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.Action.Contains(q, StringComparison.OrdinalIgnoreCase);
            };
        }
    }

    // ================================================================ alerts
    /// <summary>
    /// Shows a popup the first time an executable is ever observed using the
    /// network. Detection is PER-PROCESS, not per-remote: any app with a TCP
    /// connection OR a UDP socket (so VPNs that only use outbound UDP, like
    /// WireGuard/OpenVPN tunnels, are caught) triggers exactly one alert. On
    /// the very first run, everything currently networked is seeded as known
    /// so the user isn't flooded. Runs on the fast detection loop.
    /// </summary>
    /// <summary>Waiting popups from which they are grouped into one window.</summary>
    private const int GroupPromptsFrom = 3;

    /// <summary>How long protection may be on with the review window pending and
    /// no burst, before it stops being pending (0.99.196).</summary>
    private static readonly TimeSpan ReviewWindowGrace = TimeSpan.FromMinutes(3);
    private DateTime? _strictSinceUtc;

    /// <summary>The burst after a fresh install or reset comes within moments of
    /// protection going on. If it never comes (few apps running), the window must
    /// not wait for a later, ordinary day - so it stops being pending.</summary>
    private void ExpireReviewWindow()
    {
        if (!_engineReady || !_firewall.StrictMode) { _strictSinceUtc = null; return; }
        _strictSinceUtc ??= DateTime.UtcNow;
        if (_firewall.ReviewWindowPending && !_alertOpen && _alertQueue.Count == 0
            && DateTime.UtcNow - _strictSinceUtc.Value > ReviewWindowGrace)
            _firewall.ClearReviewWindowPending("protection on for 3 minutes without a burst");
    }

    private void ShowReviewWindow()
    {
        var batch = new List<AlertWindow.AlertInfo>();
        while (_alertQueue.Count > 0) batch.Add(_alertQueue.Dequeue());
        _firewall.ClearReviewWindowPending("shown once");
        _promptsShown += batch.Count;
        Services.DiagnosticLog.Log($"Prompts grouped: {batch.Count} applications in one review window ({string.Join(", ", batch.Select(b => b.ProcessName))}).");
        _alertOpen = true;

        if (_firewall.NotificationSound)
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        if (_firewall.TrayNotifications && _tray != null)
        {
            ToastWindow.Show("New applications", $"{batch.Count} applications are waiting for a decision.");
        }

        var win = new ReviewAppsWindow(batch, _firewall.StrictMode,
            onAllow: async a =>
            {
                await PromptAllow(a.ExePath, a.ProcessName, null, undoToast: false);
                Services.DiagnosticLog.Log($"Review window: allowed {a.ProcessName}.");
            },
            onBlock: async a =>
            {
                await PromptBlock(a.ExePath, a.ProcessName, undoToast: false);
                Services.DiagnosticLog.Log($"Review window: blocked {a.ProcessName}.");
            });
        win.Closed += (_, _) => { _alertOpen = false; ShowNextAlert(); };
        win.Show();
    }

    /// <summary>The program whose popup is on screen, or null.</summary>
    private string? _openAlertPath;

    /// <summary>A popup for this program is open or already waiting (0.99.240). The
    /// service can report one program from two sources in the same instant; the
    /// window shows it once whatever reaches it.</summary>
    private bool AlertPendingFor(string exePath) =>
        string.Equals(_openAlertPath, exePath, StringComparison.OrdinalIgnoreCase)
        || _alertQueue.Any(a => string.Equals(a.ExePath, exePath, StringComparison.OrdinalIgnoreCase));

    /// <summary>Takes out the waiting popups nobody needs to answer: decided meanwhile - in the
    /// Applications list, by a popup for the same program, or by the background service
    /// (0.99.240) - or of a program that has closed and whose file is gone (0.99.283).</summary>
    private void DropAnswered()
    {
        for (int n = _alertQueue.Count; n > 0; n--)
        {
            var next = _alertQueue.Dequeue();
            bool decided;
            try { decided = _firewall.IsAllowed(next.ExePath) || _firewall.IsBlocked(next.ExePath) || _firewall.IsSilent(next.ExePath); }
            catch { decided = false; }
            if (decided)
                Services.DiagnosticLog.Log($"Prompt dropped: {next.ProcessName} was decided while it waited.");
            else if (ProcessService.FileGone(next.ExePath) && !ProcessService.MayBeRunning(_lastProcs, next.ExePath))
            {
                Services.DiagnosticLog.Log($"Prompt dropped: {next.ProcessName} closed while it waited, and its file is gone.");
                ProgramClosed(next);
            }
            else _alertQueue.Enqueue(next);
        }
    }

    /// <summary>A popup that went because its program had closed (0.99.283): asked again when it
    /// next connects, and one line in Alerts, so that a program which connects and quits does not
    /// go unseen. It can be allowed there while its file exists.</summary>
    private void ProgramClosed(AlertWindow.AlertInfo info)
    {
        for (int i = _notifications.Count - 1; i >= 0; i--)
            if (_notifications[i].About.Equals(info.ExePath, StringComparison.OrdinalIgnoreCase)) _notifications.RemoveAt(i);
        bool gone = ProcessService.FileGone(info.ExePath);
        string where = info.RemoteAddress.Length == 0 ? "" : $"To {info.RemoteAddress}{(info.RemotePort > 0 ? ":" + info.RemotePort : "")}. ";
        Notify("info", $"{ShownName.Safe(info.ProcessName)} tried to connect and closed",
               where + (gone ? "Nothing was decided, and its file is gone: there is nothing left to allow."
                             : "Nothing was decided: it stays blocked, and is asked about again when it next connects."),
               "rules", program: gone ? "" : info.ExePath, about: info.ExePath);
        _ = AskAgainLater(info.ExePath);
    }

    private async Task AskAgainLater(string exePath)
    {
        try { await OffWindow(() => _firewall.AskAgain(exePath)); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("AskAgain", ex); }
    }

    /// <summary>The program was answered: its line in Alerts keeps the answer, not the button.</summary>
    private void SettleAlerts(string exePath, string what)
    {
        for (int i = 0; i < _notifications.Count; i++)
            if (_notifications[i] is { Program.Length: > 0 } n && n.Program.Equals(exePath, StringComparison.OrdinalIgnoreCase))
                _notifications[i] = new AppNotification { Kind = n.Kind, Title = n.Title, Detail = $"Answered: {what}.", Time = n.Time, About = n.About };
    }

    private async void AlertAllowProgram_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AppNotification n }) return;
        if (ProcessService.FileGone(n.Program)) { SettleAlerts(n.Program, "its file is gone, so there is nothing left to allow"); return; }
        try
        {
            // The line can be hours old: a decision made since on the Applications page stands.
            if (_firewall.IsAllowed(n.Program) || _firewall.IsBlocked(n.Program)) { SettleAlerts(n.Program, "on the Applications page"); return; }
            await PromptAllow(n.Program, System.IO.Path.GetFileNameWithoutExtension(n.Program), null);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowNextAlert()
    {
        if (!_alertOpen) DropAnswered();
        if (_alertOpen || _alertQueue.Count == 0) return;
        // Fullscreen-silent: hold approval popups while a game/fullscreen app is
        // foreground. The alert stays queued and appears once fullscreen ends.
        if (_firewall.FullscreenSilent && Services.FullscreenDetector.IsFullscreenAppActive()) return;

        // Several waiting at once after a fresh install or Remove all: one review
        // window instead of a popup each (0.99.195). Only then (0.99.196) - never
        // after an ordinary upgrade or on a normal day.
        if (_firewall.GroupPrompts && _firewall.ReviewWindowPending && _alertQueue.Count >= GroupPromptsFrom)
        {
            ShowReviewWindow();
            return;
        }

        var info = _alertQueue.Dequeue();
        _promptsShown++;
        Services.DiagnosticLog.Log($"Prompt shown: {info.ProcessName}.");
        _alertOpen = true;
        _openAlertPath = info.ExePath;
        _away.Asked();

        // Optional notification sound.
        if (_firewall.NotificationSound)
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }

        // Optional tray balloon for the newly detected app.
        if (_firewall.TrayNotifications && _tray != null)
        {
            try
            {
                // Name where it is going, not just that it is going somewhere:
                // "trying to connect" tells the reader nothing they can judge.
                string where = info.RemoteAddress ?? "";
                if (info.RemotePort > 0 && where.Length > 0) where += ":" + info.RemotePort;
                ToastWindow.Show("First network activity",
                    where.Length > 0
                        ? $"{info.ProcessName}  \u2192  {where}"
                        : $"{info.ProcessName} is connecting for the first time.");
            }
            catch { }
        }

        // Timed (0.99.240): a 661 ms freeze after a popup answer could not be
        // attributed - the call goes to the background service and waits for it.
        var win = new AlertWindow(info,
            onBlock: () => PromptBlock(info.ExePath, info.ProcessName),
            onAllow: () => PromptAllow(info.ExePath, info.ProcessName, null),   // permits in strict mode
            strictMode: _firewall.StrictMode,
            timeoutSeconds: _firewall.PopupTimeoutSeconds,
            defaultAllow: _firewall.PopupDefaultAllow,
            geo: _firewall.GeoIp,
            onAllowFor: kind => PromptAllow(info.ExePath, info.ProcessName, kind),   // ends by itself (0.99.235, 0.99.241)
            waiting: _alertQueue.Count,
            onDismissed: () => _firewall.AskAgain(info.ExePath));   // no rule, ask again (0.99.242)
        // Owned only while this window is on screen. An owned window is hidden
        // with its owner, so a popup raised while GunWall was starting minimised -
        // the prompts the background service queued - flashed and vanished until
        // the window was restored (reported 2026-10-10). Unowned, it is still
        // topmost in the corner like every prompt.
        if (IsVisible && WindowState != WindowState.Minimized) win.Owner = this;
        win.Closed += (_, _) =>
        {
            _alertOpen = false; _openAlertPath = null;
            if (win.LeftByItself) ProgramClosed(info);
            ShowNextAlert();
        };
        // The Undo notice for the last answer moves above this popup, not under it (0.99.241).
        win.ContentRendered += (_, _) => ToastWindow.Reposition();
        win.Show();
    }

    private void UpdateSessionTotals()
    {
        if (_sessionStartRx < 0) { _sessionStartRx = _lastRx; _sessionStartTx = _lastTx; }
        Controls.RollingNumber.Set(SessionDown, Math.Max(0, _lastRx - _sessionStartRx), v => $"Session: {FormatBytes((long)v)}");
        Controls.RollingNumber.Set(SessionUp, Math.Max(0, _lastTx - _sessionStartTx), v => $"Session: {FormatBytes((long)v)}");
    }

    /// <summary>A count while it rolls: whole numbers only.</summary>
    private static string Whole(double v) => Math.Round(v).ToString("0");
    private static string WholeN0(double v) => Math.Round(v).ToString("N0");

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024L * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):0.0} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):0.00} GB";
    }

    // ================================================================ decisions
    private Task _engineQueue = Task.CompletedTask;

    /// <summary>
    /// Runs a change to the rules without holding the window (0.99.246). The service
    /// takes up to 800 ms to write one, and the window was frozen for all of it. One at
    /// a time, in the order they were made. The caller awaits it, inside its own try:
    /// a refusal arrives there as it did before.
    ///
    /// Inside <paramref name="work"/> call only members the service answers. The
    /// window's own copy of the profile belongs to this thread, and so does an engine
    /// running in this process - which is why without the service it runs right here.
    /// </summary>
    private Task OffWindow(Action work)
    {
        if (!Remote) { work(); return Task.CompletedTask; }
        return _engineQueue = _engineQueue.ContinueWith(_ => work(), CancellationToken.None,
                                                        TaskContinuationOptions.None, TaskScheduler.Default);
    }

    /// <summary>A popup's Allow (0.99.240: timed - a 661 ms freeze after a popup answer
    /// could not be attributed; the call goes to the background service and waits).</summary>
    private async Task PromptAllow(string exePath, string name, TemporaryAllow? temp, bool undoToast = true)
    {
        IReadOnlyList<DecisionSnapshot>? before = null;
        await OffWindow(() =>
        {
            using var _perf = PerfMonitor.Measure("PromptAllow");
            before = CaptureForUndo(new[] { (exePath, name) });
            if (temp is TemporaryAllow kind) _firewall.AllowAppFor(exePath, name, kind);
            else _firewall.AllowApp(exePath, name);
        });
        Decided(name, exePath, AllowedWords(temp), before, undoToast);
        RebuildAppsListIfShown();
    }

    /// <summary>A popup's Block, timed like PromptAllow.</summary>
    private async Task PromptBlock(string exePath, string name, bool undoToast = true)
    {
        IReadOnlyList<DecisionSnapshot>? before = null;
        await OffWindow(() =>
        {
            using var _perf = PerfMonitor.Measure("PromptBlock");
            before = CaptureForUndo(new[] { (exePath, name) });
            _firewall.BlockApp(exePath, name);
        });
        Decided(name, exePath, "blocked", before, undoToast);
        RebuildAppsListIfShown();
    }

    private static string AllowedWords(TemporaryAllow? temp) => temp switch
    {
        null => "allowed",
        TemporaryAllow.OneHour => "allowed for 1 hour",
        TemporaryAllow.UntilClosed => "allowed until it closes",
        _ => "allowed until restart",
    };

    // ------------------------------------------------------------- undo (0.99.241)
    /// <summary>Each program's rule before a decision, read from the engine so Undo can
    /// put it back. Null when it cannot be read - the decision still goes ahead, it
    /// just cannot be undone.</summary>
    private IReadOnlyList<DecisionSnapshot>? CaptureForUndo(IEnumerable<(string Path, string Name)> apps)
    {
        try { return apps.Select(a => _firewall.CaptureDecision(a.Path, a.Name)).ToList(); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("CaptureForUndo", ex); return null; }
    }

    /// <summary>Added to what a block says while protection is off (0.99.264); "" while it is on.</summary>
    private string NotYet => _firewall.StrictMode ? "" : "\n\nProtection is off, so nothing is blocked yet. This takes effect when you turn it on.";

    /// <summary>The same for a switch that says nothing itself.</summary>
    private void SayNotYet()
    {
        if (!_firewall.StrictMode) ToastWindow.Show("Saved", "Protection is off. This takes effect when you turn it on.");
    }

    /// <summary>Records a decision for the tray's Recent list and, unless asked not
    /// to, offers to undo it for a few seconds.</summary>
    private void Decided(string name, string exePath, string what, IReadOnlyList<DecisionSnapshot>? before, bool undoToast = true)
    {
        var d = new RecentDecision(DateTime.Now, name, exePath, what, false, before);
        _recent.Add(d);
        SettleAlerts(exePath, what);
        if (!undoToast || before is not { Count: > 0 }) return;
        ToastWindow.Show($"{name} {what}", what == "blocked" && !_firewall.StrictMode ? "Takes effect when protection is on." : "",
                         actionText: "Undo", onAction: () => UndoDecision(d));
    }

    /// <summary>Puts every program in <paramref name="d"/> back as it was before.</summary>
    private async void UndoDecision(RecentDecision d)
    {
        if (d.Undo is not { Count: > 0 } undo || !_recent.Items.Contains(d)) return;
        _recent.Remove(d);   // first: a second press while the service works does nothing
        try
        {
            await OffWindow(() =>
            {
                using var _perf = PerfMonitor.Measure("UndoDecision");
                foreach (var snap in undo.Reverse()) _firewall.RestoreDecision(snap);
            });
            Services.DiagnosticLog.Log($"Undo: {d.Name} - {d.What} undone ({undo.Count} program(s)).");
            RebuildAppsListIfShown();
            ToastWindow.Show("Undone", undo.Count > 1 ? $"{undo.Count} programs are back as they were." : $"{d.Name} is back as it was.");
        }
        catch (Exception ex) { _recent.Add(d); ShowError(ex); }
    }

    /// <summary>Rebuilds the Applications list only when it is on screen (0.99.240).
    /// A popup answered from the tray rebuilt the hidden list - 30 to 300 ms on the UI
    /// thread for a table nobody could see. Hidden, it is rebuilt when it is shown, as
    /// it always was (page switch and return from the tray both rebuild it).</summary>
    private void RebuildAppsListIfShown()
    {
        if (OnScreen && PanelFirewall.Visibility == Visibility.Visible) RebuildAppsList();
    }

    private void RebuildAppsList()
    {
        using var _perf = PerfMonitor.Measure("RebuildAppsList");
        // The rebuild and the layout pass after it, together: the 532 ms freeze on the
        // Firewall tab (0.99.160 bundle) was outside every timed method. If this is slow
        // while RebuildAppsList is not, the cost is WPF laying out the list.
        long layoutStart = Stopwatch.GetTimestamp();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
            new Action(() => PerfMonitor.Record("RebuildAppsList+layout", layoutStart)));
        var source = _showAllApps
            ? _processes.GetAllApps(_lastConns, _lastProcs)
            : _processes.GetNetworkedApps(_lastConns, _lastProcs);

        var known = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in source) known[a.ExecutablePath] = a;

        var untilRestart = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The Status pill's note (0.99.241): when a temporary allow ends, or the
        // allowed folder an allow came from. A rule of any kind is "decided" for the
        // No rule chip.
        var notes = new Dictionary<string, (bool Temporary, string Note)>(StringComparer.OrdinalIgnoreCase);
        var ruled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in _firewall.GetRules())
        {
            ruled.Add(rule.ExecutablePath);
            if (rule.UntilRestart) untilRestart.Add(rule.ExecutablePath);
            if (rule.Status == AppStatus.Allowed)
            {
                string keep = " Right-click and choose Allow to keep it for good.";
                if (rule.AllowUntilUtc is DateTime until) notes[rule.ExecutablePath] = (true, $"Allowed until {until.ToLocalTime():HH:mm}, then asked again.{keep}");
                else if (rule.UntilExit) notes[rule.ExecutablePath] = (true, "Allowed until it closes, then asked again." + keep);
                else if (rule.UntilRestart) notes[rule.ExecutablePath] = (true, "Allowed until the next restart, then asked again." + keep);
                else if (!string.IsNullOrEmpty(rule.AllowedByFolder)) notes[rule.ExecutablePath] = (false, $"Allowed because it is in {rule.AllowedByFolder}, an allowed folder.");
            }
            if (!known.TryGetValue(rule.ExecutablePath, out var app))
            {
                app = new AppInfo { Name = rule.DisplayName, ExecutablePath = rule.ExecutablePath };
                known[rule.ExecutablePath] = app;
            }
        }

        var withHours = new Dictionary<string, Services.ProgramHours>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in _firewall.GetProgramHours())
        {
            withHours[p.ExecutablePath] = p;
            if (!known.ContainsKey(p.ExecutablePath)) known[p.ExecutablePath] = new AppInfo { Name = p.DisplayName, ExecutablePath = p.ExecutablePath };
            if (p.Blocked && !_firewall.IsBlocked(p.ExecutablePath))
                notes[p.ExecutablePath] = (notes.TryGetValue(p.ExecutablePath, out var n) && n.Temporary,
                    "Blocked by its hours" + (p.UntilUtc is { } on ? $" until {Services.RuleHours.At(on)}." : "."));
        }

        foreach (var a in known.Values)
        {
            a.HasHours = withHours.TryGetValue(a.ExecutablePath, out var its);
            a.OutsideHours = its is { Blocked: true } && !_firewall.IsBlocked(a.ExecutablePath);
            a.Status = _firewall.EffectiveStatus(a.ExecutablePath);
            a.UntilRestart = untilRestart.Contains(a.ExecutablePath);
            if (notes.TryGetValue(a.ExecutablePath, out var note)) { a.Temporary = note.Temporary; a.TemporaryNote = note.Note; }
            else { a.Temporary = false; a.TemporaryNote = ""; }
            a.Silent = _firewall.IsSilent(a.ExecutablePath);
            a.Hash = HashService.IfKnown(a.ExecutablePath) ?? "";
            a.Category = ComputeCategory(a.ExecutablePath);
            // Peek, never compute: an application that appeared after launch is not
            // cached, and verifying it here took 805 ms on the UI thread (0.99.154
            // bundle). Anything missing is filled in the background, then redrawn.
            string? pub = a.Category == AppCategory.System
                ? "Windows / system"
                : Services.SignatureService.PublisherLabelIfKnown(a.ExecutablePath);
            a.Publisher = pub ?? (NeedAppCacheFill(a.ExecutablePath) ? "Checking\u2026" : "Unknown");
            if (Services.IconService.TryGetCached(a.ExecutablePath, out var cachedIcon)) a.Icon = cachedIcon;
            else { a.Icon = null; NeedAppCacheFill(a.ExecutablePath); }
            a.Note = _firewall.GetNote(a.ExecutablePath);
            a.BypassBlocklists = _firewall.BypassesBlocklists(a.ExecutablePath);
            ApplyVtStatus(a);   // §VT cached verdict + auto-queue on first sight

            var store = Services.StoreAppService.Resolve(a.ExecutablePath);
            a.IsStoreApp = store.IsStore;
            a.StoreName = store.DisplayName;
            a.PackageFamily = store.PackageFamily;
            // Show the friendly Store name in the Publisher column when we have one
            // and the signature didn't already give a clear publisher.
            if (store.IsStore && !string.IsNullOrWhiteSpace(store.DisplayName) &&
                (string.IsNullOrWhiteSpace(a.Publisher) || a.Publisher is "Unsigned" or "Unknown"))
                a.Publisher = $"Store: {store.DisplayName}";
        }

        int storeCount = known.Values.Count(a => a.IsStoreApp);
        if (storeCount != _lastStoreCount)
        {
            _lastStoreCount = storeCount;
            Services.DiagnosticLog.Log($"Apps list: {known.Count} apps, {storeCount} detected as Store/UWP.");
        }

        IEnumerable<AppInfo> view = known.Values;
        if (!string.IsNullOrWhiteSpace(_appFilter))
            view = view.Where(a =>
                a.Name.Contains(_appFilter, StringComparison.OrdinalIgnoreCase) ||
                a.ExecutablePath.Contains(_appFilter, StringComparison.OrdinalIgnoreCase));

        // Keep-unused toggle: when off, hide apps with no rule and no live connections.
        if (!_firewall.KeepUnusedApps)
            view = view.Where(a => a.ActiveConnections > 0
                || _firewall.IsBlocked(a.ExecutablePath)
                || _firewall.IsAllowed(a.ExecutablePath)
                || _firewall.IsSilent(a.ExecutablePath)
                || a.HasHours);

        // The status chips (0.99.241): counted before they filter, so each says how
        // many it would show.
        var counted = view.ToList();
        UpdateStatusChips(counted, ruled);
        view = _statusFilter switch
        {
            "allowed" => counted.Where(a => a.Status == AppStatus.Allowed),
            "blocked" => counted.Where(a => a.Status == AppStatus.Blocked),
            "temporary" => counted.Where(a => a.Temporary),
            "hours" => counted.Where(a => a.HasHours),
            "norule" => counted.Where(a => !ruled.Contains(a.ExecutablePath)),
            _ => counted,
        };

        // Preserve selection across the periodic rebuild: the timer replaces every
        // AppInfo object, which would otherwise null out SelectedItem mid-interaction
        // (e.g. while a right-click context menu is open).
        string? keepPath = (AppsList.SelectedItem as AppInfo)?.ExecutablePath;

        var desired = new List<AppInfo>();
        foreach (var a in view
                     .OrderByDescending(a => a.Status == AppStatus.Blocked) // blocked pinned on top
                     .ThenByDescending(a => a.ActiveConnections)
                     .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
        {
            ComputeSpark(a);
            AttachServices(a);
            desired.Add(a);
        }

        // Every value of an existing row is updated IN PLACE (0.99.177). AppInfo
        // announces each change, so only the cells whose value moved redraw.
        //
        // It used to replace the row whenever anything other than the connection
        // count or sparkline differed. AppInfo.Equals compares by path, so the
        // replacement was "equal" to the row it replaced, and WPF skips a change
        // to an equal value: after Block or Allow the row kept its old status
        // and button until the list was rebuilt some other way. Unfiltered, the
        // row also moved (blocked apps sort to the top), which redrew it and hid
        // the fault; filtered to a few rows it often did not move. Reported from
        // use; 0.99.176's click log showed every click arriving and acting.
        // A row that appears while the list is on screen fades in (0.99.241) - not
        // the first fill, and not when a search, chip or "Show all" changed the view.
        string viewKey = $"{_appFilter}|{_showAllApps}|{_statusFilter}";
        bool fadeNew = _apps.Count > 0 && viewKey == _appsViewKey && Animations;
        _appsViewKey = viewKey;
        HashSet<string>? shownBefore = fadeNew
            ? new HashSet<string>(_apps.Select(a => a.ExecutablePath), StringComparer.OrdinalIgnoreCase) : null;

        SyncList(_apps, desired,
                 a => a.ExecutablePath.ToLowerInvariant(),
                 (_, _) => true,
                 CopyAppRow,
                 NoteAppRowReplaced);
        EndAppRowChurnPass();
        if (shownBefore != null)
            foreach (var a in _apps)
                if (!shownBefore.Contains(a.ExecutablePath)) FlashRow(a, newRow: true);

        if (!string.IsNullOrEmpty(keepPath))
        {
            var reselect = _apps.FirstOrDefault(a =>
                string.Equals(a.ExecutablePath, keepPath, StringComparison.OrdinalIgnoreCase));
            // Only when it is not selected already (0.99.240): setting SelectedItem
            // on a list that allows several selected rows selects that one ALONE, so
            // a periodic rebuild could undo a Shift+click selection.
            if (reselect != null && !AppsList.SelectedItems.Contains(reselect)) AppsList.SelectedItem = reselect;
        }
    }

    /// <summary>
    /// Brings an existing Applications row up to date from a freshly computed
    /// one. Every displayed property, through its notifying setter, so a value
    /// that did not change raises nothing and one that did redraws its cell.
    /// The sparkline is compared by its points: it is rebuilt as a new object
    /// every second.
    /// </summary>
    private void CopyAppRow(AppInfo cur, AppInfo next)
    {
        cur.Name = next.Name;
        // A row whose Block or Allow is still being applied keeps the status the
        // click already showed; a refresh landing in between would otherwise flick
        // it back for a moment (0.99.179).
        if (!_appActionsPending.Contains(cur.ExecutablePath))
        {
            if (cur.Status != next.Status) FlashRow(cur, newRow: false);   // the pill cross-fades (0.99.241)
            cur.Status = next.Status;
        }
        cur.Category = next.Category;
        cur.Publisher = next.Publisher;
        cur.Icon = next.Icon;
        cur.Note = next.Note;
        cur.BypassBlocklists = next.BypassBlocklists;
        cur.IsStoreApp = next.IsStoreApp;
        cur.StoreName = next.StoreName;
        cur.PackageFamily = next.PackageFamily;
        cur.ActiveConnections = next.ActiveConnections;
        cur.Hash = next.Hash;
        cur.VtText = next.VtText;
        cur.VtLevel = next.VtLevel;
        cur.ServicesSummary = next.ServicesSummary;
        cur.ServicesDetail = next.ServicesDetail;
        cur.Silent = next.Silent;
        cur.UntilRestart = next.UntilRestart;
        cur.Temporary = next.Temporary;
        cur.TemporaryNote = next.TemporaryNote;
        cur.HasHours = next.HasHours;
        cur.OutsideHours = next.OutsideHours;
        if (!SamePoints(cur.Spark as PointCollection, next.Spark as PointCollection)) cur.Spark = next.Spark;
        cur.SparkTip = next.SparkTip;
    }

    // ---- Status chips and row motion (0.99.241) --------------------------------
    /// <summary>Which rows the Applications list shows: all, allowed, blocked,
    /// temporary, or programs with no rule yet. The chip's Tag.</summary>
    private string _statusFilter = "all";
    private string _appsViewKey = "";

    private void StatusChip_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string tag }) return;
        _statusFilter = tag;
        if (IsLoaded && _engineReady) RebuildAppsList();
    }

    /// <summary>"Allowed 41" on each chip; set only when the number changed.</summary>
    private void UpdateStatusChips(List<AppInfo> rows, HashSet<string> ruled)
    {
        void Set(RadioButton? chip, string label, int n)
        {
            if (chip == null) return;
            string text = $"{label}  {n:N0}";
            if (!Equals(chip.Content as string, text)) chip.Content = text;
        }
        Set(ChipAll, "All", rows.Count);
        Set(ChipAllowed, "Allowed", rows.Count(a => a.Status == AppStatus.Allowed));
        Set(ChipBlocked, "Blocked", rows.Count(a => a.Status == AppStatus.Blocked));
        Set(ChipTemporary, "Temporary", rows.Count(a => a.Temporary));
        Set(ChipHours, "Hours", rows.Count(a => a.HasHours));
        Set(ChipNoRule, "No rule", rows.Count(a => !ruled.Contains(a.ExecutablePath)));
    }

    /// <summary>Windows' "Animation effects" setting: off means no motion anywhere.</summary>
    private static bool Animations => SystemParameters.ClientAreaAnimation;

    private readonly List<AppInfo> _flashing = new();
    private System.Windows.Threading.DispatcherTimer? _flashTimer;

    /// <summary>Marks a row for its fade-in (new) or its status pill's cross-fade, and
    /// clears the mark a moment later so a recycled row never replays it.</summary>
    private void FlashRow(AppInfo a, bool newRow)
    {
        if (!Animations) return;
        if (newRow) a.IsNew = true; else a.StatusFlash = true;
        _flashing.Add(a);
        if (_flashTimer == null)
        {
            _flashTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _flashTimer.Tick += (_, _) =>
            {
                _flashTimer!.Stop();
                foreach (var r in _flashing) { r.IsNew = false; r.StatusFlash = false; }
                _flashing.Clear();
            };
        }
        _flashTimer.Stop();
        _flashTimer.Start();
    }

    // ---- Row churn diagnostics (0.99.176) --------------------------------------
    // Replacing a row object re-creates its controls, including its Block/Allow
    // button. A row replaced on every one-second rebuild has a button that is
    // destroyed between the mouse going down and coming up, so clicks on it do
    // nothing - with no error anywhere. Reported from use (Block did nothing on a
    // filtered list) and not reproducible from the code, so this records it:
    // a row replaced on three rebuilds running is logged once, naming the value
    // that keeps changing.
    private readonly Dictionary<string, int> _appChurn = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _appChurnSeen = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _appChurnThisPass = new(StringComparer.OrdinalIgnoreCase);

    private void NoteAppRowReplaced(AppInfo cur, AppInfo next)
    {
        string k = next.ExecutablePath;
        _appChurnThisPass.Add(k);
        _appChurn.TryGetValue(k, out int n);
        _appChurn[k] = ++n;
        if (n < 3) return;
        string prop = RowProps<AppInfo>.All
            .Where(pi => !AppLiveProps.Contains(pi.Name))
            .FirstOrDefault(pi => !Equals(pi.GetValue(cur), pi.GetValue(next)))?.Name ?? "?";
        if (_appChurnSeen.Add(k + "|" + prop))
            Services.DiagnosticLog.Log($"Apps list: the row for {next.Name} is rebuilt every second "
                + $"(its '{prop}' value differs each time) - its buttons are re-created and can miss clicks. "
                + $"Filter: '{_appFilter}'.");
    }

    /// <summary>A row not replaced in this rebuild starts its count again.</summary>
    private void EndAppRowChurnPass()
    {
        foreach (var k in _appChurn.Keys.Where(k => !_appChurnThisPass.Contains(k)).ToList())
            _appChurn.Remove(k);
        _appChurnThisPass.Clear();
    }

    /// <summary>Cheap visual category: missing file, system path, signed, or unsigned.</summary>
    private static AppCategory ComputeCategory(string path)
    {
        if (string.IsNullOrEmpty(path)) return AppCategory.System;
        try
        {
            if (!System.IO.File.Exists(path)) return AppCategory.Unknown;
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(win) &&
                path.StartsWith(win, StringComparison.OrdinalIgnoreCase))
                return AppCategory.System;

            // Real Authenticode validation, not just a name read: a file with a
            // broken, expired, untrusted or forged signature is flagged Invalid
            // rather than trusted. Peeked, never computed (0.99.244): this ran
            // WinVerifyTrust for every program on the UI thread - 20 s frozen on the
            // first start after an update. Not verified yet: Unknown for now; the
            // publisher peek below queues the background fill, which redraws.
            return SignatureService.IfKnown(path)?.Status switch
            {
                SignatureStatus.Valid    => AppCategory.Signed,
                SignatureStatus.Unsigned => AppCategory.Unsigned,
                SignatureStatus.Invalid  => AppCategory.Invalid,
                _                        => AppCategory.Unknown
            };
        }
        catch { return AppCategory.Unknown; }
    }

    // ---- Keeping lists in step without rebuilding them ------------------------

    /// <summary>
    /// Makes <paramref name="target"/> hold exactly <paramref name="desired"/>, in
    /// order, with the fewest edits - instead of Clear() then Add() for every row.
    ///
    /// The Applications and Connections lists were cleared and refilled every
    /// second while visible. On an ObservableCollection, Clear() tells the list to
    /// discard every row's visual container and build it again, and each Add()
    /// raises its own notification - several hundred a second on Connections. The
    /// selection was lost and hunted back by key each time, rows flickered under
    /// the pointer, and a right-click menu could lose the row it was opened on.
    ///
    /// Here an unchanged row is left alone: same object, same container, same
    /// selection. A row whose key moved is moved; a new row is inserted; a gone
    /// row is removed. When a kept row's values differ, <paramref name="same"/>
    /// decides whether <paramref name="refresh"/> can update it in place (values
    /// that announce their own changes) or whether the row object is replaced.
    ///
    /// Duplicate keys are numbered by occurrence so they pair up one-to-one. That
    /// numbering is what keeps step 3 purely defensive: an unnumbered variant still
    /// produced the right list in a 20,000-case fuzz against a full rebuild, but
    /// only by leaning on step 3 27,581 times. With it, step 3 never fired.
    /// </summary>
    private static void SyncList<T>(ObservableCollection<T> target, IReadOnlyList<T> desired,
                                    Func<T, string> key, Func<T, T, bool> same,
                                    Action<T, T>? refresh = null,
                                    Action<T, T>? replaced = null) where T : class
    {
        static List<string> Keys(IEnumerable<T> items, Func<T, string> key)
        {
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var it in items)
            {
                string k = key(it);
                seen.TryGetValue(k, out int n);
                seen[k] = n + 1;
                result.Add(n == 0 ? k : k + "\u0001" + n);
            }
            return result;
        }

        List<string> want = Keys(desired, key);
        var wanted = new HashSet<string>(want, StringComparer.Ordinal);
        List<string> have = Keys(target, key);

        // 1. Remove rows that are no longer wanted.
        for (int i = have.Count - 1; i >= 0; i--)
            if (!wanted.Contains(have[i])) { target.RemoveAt(i); have.RemoveAt(i); }

        // 2. Walk the wanted order, fixing one position at a time. Positions before
        //    i are final, and keys are unique, so a match can only lie after i.
        for (int i = 0; i < want.Count; i++)
        {
            T next = desired[i];
            if (!(i < have.Count && have[i] == want[i]))
            {
                int j = i + 1 <= have.Count ? have.IndexOf(want[i], i + 1) : -1;
                if (j >= 0)
                {
                    target.Move(j, i);
                    string k = have[j]; have.RemoveAt(j); have.Insert(i, k);
                }
                else
                {
                    target.Insert(i, next);
                    have.Insert(i, want[i]);
                    continue;
                }
            }

            T cur = target[i];
            if (object.ReferenceEquals(cur, next)) continue;
            if (same(cur, next)) refresh?.Invoke(cur, next);
            else { replaced?.Invoke(cur, next); target[i] = next; }
        }

        // 3. Defensive: with occurrence-numbered keys this never fires.
        while (target.Count > want.Count) target.RemoveAt(target.Count - 1);
    }

    /// <summary>Public readable properties of a row type, looked up once.</summary>
    private static class RowProps<T>
    {
        public static readonly System.Reflection.PropertyInfo[] All =
            typeof(T).GetProperties(System.Reflection.BindingFlags.Public
                                  | System.Reflection.BindingFlags.Instance)
                     .Where(pi => pi.CanRead && pi.GetIndexParameters().Length == 0)
                     .ToArray();
    }

    /// <summary>
    /// True when every public property of two rows holds an equal value, except
    /// those named in <paramref name="ignore"/>.
    ///
    /// Every property, not a hand-picked list of columns: a list of columns goes
    /// stale the first time someone adds one, and the symptom - a cell that stops
    /// updating - is silent. Comparing everything costs a replacement too many,
    /// never a stale value.
    /// </summary>
    private static bool SameValues<T>(T a, T b, HashSet<string>? ignore = null)
    {
        foreach (var pi in RowProps<T>.All)
        {
            if (ignore != null && ignore.Contains(pi.Name)) continue;
            if (!Equals(pi.GetValue(a), pi.GetValue(b))) return false;
        }
        return true;
    }

    /// <summary>Sparklines are rebuilt as new objects every second, so they are
    /// compared by their points: an unchanged curve does not redraw.</summary>
    private static bool SamePoints(PointCollection? a, PointCollection? b)
    {
        if (object.ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }

    /// <summary>The three AppInfo values that update in place rather than
    /// replacing the row.</summary>
    private static readonly HashSet<string> AppLiveProps =
        new HashSet<string>(StringComparer.Ordinal)
        { nameof(AppInfo.ActiveConnections), nameof(AppInfo.Spark), nameof(AppInfo.SparkTip) };

    private static string ConnKey(ConnectionInfo c) =>
        $"{c.ProcessId}|{c.Protocol}|{c.LocalAddress}:{c.LocalPort}|{c.RemoteAddress}:{c.RemotePort}";

    private void RebuildConnList()
    {
        using var _perf = PerfMonitor.Measure("RebuildConnList");
        IEnumerable<ConnectionInfo> view = _lastConns;
        if (!string.IsNullOrWhiteSpace(_connFilter))
            view = view.Where(c =>
                c.ProcessName.Contains(_connFilter, StringComparison.OrdinalIgnoreCase) ||
                c.RemoteAddress.Contains(_connFilter, StringComparison.OrdinalIgnoreCase) ||
                c.LocalAddress.Contains(_connFilter, StringComparison.OrdinalIgnoreCase) ||
                c.State.Contains(_connFilter, StringComparison.OrdinalIgnoreCase));

        string? keepConn = (ConnList.SelectedItem as ConnectionInfo) is { } sc
            ? $"{sc.ProcessId}|{sc.Protocol}|{sc.LocalAddress}:{sc.LocalPort}|{sc.RemoteAddress}:{sc.RemotePort}"
            : null;

        if (!_geoDownloading && GeoStatus != null)
            GeoStatus.Text = _firewall.GeoIpApiActive
                ? "GeoIP: API server"
                : _firewall.GeoIpLoaded
                    ? $"GeoIP: {_firewall.GeoIpRangeCount:N0} ranges"
                    : "GeoIP: not downloaded";
        if (!_geoDownloading && GeoDownloadBtn != null)
            GeoDownloadBtn.IsEnabled = !_firewall.GeoIpApiActive; // download is for local mode only

        _connRebuilding = true;
        try
        {
            var desired = new List<ConnectionInfo>();
            bool geo = _firewall.GeoIpActive;
            // Dedupe GeoIP lookups within this refresh: many sockets often share one remote
            // IP (e.g. a browser holding dozens of connections to the same CDN), so resolve
            // each distinct address once instead of once per row.
            Dictionary<string, GunWall.Services.GeoIpService.GeoInfo>? geoMemo =
                geo ? new(StringComparer.OrdinalIgnoreCase) : null;
            foreach (var c in view.OrderBy(c => c.ProcessName, StringComparer.OrdinalIgnoreCase))
            {
                if (c.Country.Length == 0)
                {
                    var g = new GunWall.Services.GeoIpService.GeoInfo("", 0, "");
                    if (geo && !string.IsNullOrEmpty(c.RemoteAddress) && !geoMemo!.TryGetValue(c.RemoteAddress, out g))
                    {
                        g = _firewall.GeoIp.Lookup(c.RemoteAddress);
                        geoMemo[c.RemoteAddress] = g;
                    }
                    ApplyGeo(c, g, geo);
                }
                desired.Add(c);
            }

            SyncList(_connections, desired, ConnKey, (a, b) => SameValues(a, b));

            if (keepConn != null)
            {
                var re = _connections.FirstOrDefault(c =>
                    $"{c.ProcessId}|{c.Protocol}|{c.LocalAddress}:{c.LocalPort}|{c.RemoteAddress}:{c.RemotePort}" == keepConn);
                if (re != null) ConnList.SelectedItem = re;
            }
        }
        finally { _connRebuilding = false; }

        // The rebuild has settled. If the row that was selected did not come back
        // - socket closed, or the filter no longer matches it - that is a real
        // deselection and the panel closes. Handled here rather than in the
        // SelectionChanged handler because only here is it known that the refill
        // is finished and nothing further is coming.
        if (ConnList.SelectedItem is null) CollapseConnInspector();
    }

    // ===== §11 connection inspector (read-only detail pane) =====
    /// <summary>What LOCATION wants before anything else is asked to give way.
    /// Enough for a flag and a country name; the ASN and operator trim after it.</summary>
    private const double ConnLocationWant = 150;

    /// <summary>Declared widths of the fixed columns, captured once. The handler
    /// shrinks from these and must be able to restore them, so it cannot read the
    /// live values - after one squeeze they are no longer the declared ones.</summary>
    private double[]? _connDeclaredWidths;

    /// <summary>How far each fixed column may be squeezed, in declaration order:
    /// PROCESS, PID, PROTO, LOCAL, REMOTE. PID and PROTO do not move — they are
    /// already sized to their content, and taking pixels from "TCP" buys nothing.
    /// The others carry slack because addresses vary in length.</summary>
    private static readonly double[] ConnColumnFloors = { 130, 56, 66, 130, 140 };

    /// <summary>Fits the columns to the table.
    ///
    /// A GridView column is a fixed width and nothing in it stretches, so the sum
    /// of the columns and the width of the table have to be reconciled by hand.
    /// Too small a sum leaves ruled empty space; too large a sum clips — and
    /// clipping here happens OUTSIDE the reach of TextTrimming, because a column
    /// that overflows the viewport is cut by the scroll area, not by the TextBlock,
    /// which still believes it has all the room it asked for. That is the
    /// difference between a value that ends in "..." and a header that reads
    /// "LOCATIO".
    ///
    /// 0.99.73 derived the last column but floored it at 150. When the inspector
    /// opened there were only about 47px left, the floor forced 150 anyway, and the
    /// total went past the viewport — producing exactly the mid-glyph cut above.
    /// A floor on the growing column does not create space; it only decides which
    /// end the overflow comes out of.
    ///
    /// So the floor moved. LOCATION still wants 150, but that want is satisfied by
    /// taking slack from the columns that have it, and the last column itself is
    /// only ever given what is genuinely left. When the slack runs out everything
    /// trims with an ellipsis, which is a legible failure rather than a silent
    /// one.</summary>
    private void ConnList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        try
        {
            if (ConnList?.View is not GridView gv || gv.Columns.Count < 2) return;
            int n = gv.Columns.Count - 1; // fixed columns; the last one absorbs

            // Declared widths, captured once and never re-read from the live
            // columns: after a squeeze those are the squeezed values, and
            // restoring from them would ratchet the table permanently narrower.
            if (_connDeclaredWidths is null)
            {
                _connDeclaredWidths = new double[n];
                for (int i = 0; i < n; i++)
                {
                    var c = gv.Columns[i];
                    _connDeclaredWidths[i] = double.IsNaN(c.Width) ? c.ActualWidth : c.Width;
                }
            }
            var declared = _connDeclaredWidths;
            if (declared.Length != n) return; // columns changed shape; leave it alone

            double chrome = SystemParameters.VerticalScrollBarWidth + 2;
            double avail = ConnList.ActualWidth - chrome;
            if (avail <= 0) return;

            double declaredSum = 0;
            for (int i = 0; i < n; i++) declaredSum += declared[i];

            var target = new double[n];
            double want = declaredSum + ConnLocationWant;

            if (avail >= want)
            {
                // Room to spare: the fixed columns go back to their declared widths
                // and LOCATION takes the remainder. This is the common case and the
                // reason the restore has to work — the inspector opens and closes.
                for (int i = 0; i < n; i++) target[i] = declared[i];
            }
            else
            {
                // Short: buy LOCATION its 150 from whichever columns have slack,
                // in proportion to how much each has. Proportional rather than
                // first-come so no single column carries the whole squeeze.
                double pool = 0;
                for (int i = 0; i < n; i++) pool += Math.Max(0, declared[i] - ConnColumnFloors[i]);
                double take = Math.Min(want - avail, pool);

                for (int i = 0; i < n; i++)
                {
                    double slack = Math.Max(0, declared[i] - ConnColumnFloors[i]);
                    target[i] = declared[i] - (pool > 0 ? take * slack / pool : 0);
                }
            }

            double targetSum = 0;
            for (int i = 0; i < n; i++) targetSum += target[i];

            // Never a floor here. Whatever is actually left, even if it is little:
            // a column forced wider than the table does not gain space, it just
            // pushes the overflow off the right-hand edge where nothing can trim it.
            double last = avail - targetSum;

            if (last < 0)
            {
                // Past every floor — a narrow window with the inspector open can
                // reach this. The floors are preferences, not hard limits, and the
                // choice here is between columns narrower than they would like and
                // a total wider than the table. Narrower wins every time: a squeezed
                // column still ends in "...", whereas an overflowing total is cut by
                // the scroll area, outside TextTrimming's reach, mid-glyph.
                last = ConnLocationWant;
                double k = avail / (targetSum + last);
                for (int i = 0; i < n; i++) target[i] *= k;
                last *= k;
                targetSum *= k;
            }

            // Assigning Width re-enters this handler; only act on real changes or
            // the two feed each other and the layout pass never settles.
            for (int i = 0; i < n; i++)
                if (Math.Abs(gv.Columns[i].Width - target[i]) > 0.5) gv.Columns[i].Width = target[i];
            if (Math.Abs(gv.Columns[n].Width - last) > 0.5) gv.Columns[n].Width = last;

            System.Diagnostics.Debug.Assert(targetSum + last <= avail + 0.5,
                $"Connections columns total {targetSum + last:F0} into {avail:F0} of table - "
                + "the overflow will be cut by the scroll area, not trimmed.");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ConnList_SizeChanged", ex); }
    }

    /// <summary>Closes the inspector. The panel is the only switch - there is no
    /// empty state inside it, because a panel that collapses when nothing is
    /// selected has no state in which a placeholder could ever be seen. 0.99.73
    /// kept one and it was unreachable; it is gone rather than left to look like
    /// a feature.</summary>
    private void CollapseConnInspector()
    {
        if (ConnInspector != null) ConnInspector.Visibility = Visibility.Collapsed;
    }

    private void ConnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (ConnList.SelectedItem is not ConnectionInfo c)
        {
            // Clear + re-add deselects on every sample. Ignore that; RebuildConnList
            // decides once it has finished refilling. A deselection outside a rebuild
            // is the user clicking away, and closes the panel.
            if (!_connRebuilding) CollapseConnInspector();
            return;
        }

        // Opens on selection. The table gives up the width, and its last column
        // absorbs the change rather than the rows clipping - which is why this
        // panel can come and go without the table jumping badly.
        if (ConnInspector != null) ConnInspector.Visibility = Visibility.Visible;

        InspProcess.Text = string.IsNullOrEmpty(c.ProcessName) ? "(unknown)" : c.ProcessName;
        InspSub.Text = $"PID {c.ProcessId}  \u00B7  {c.Protocol}";

        bool listening = c.State.IndexOf("listen", StringComparison.OrdinalIgnoreCase) >= 0;
        InspType.Text = listening ? "Listening (inbound)" : "Active connection";
        InspLocal.Text = c.LocalEndpoint;
        InspRemote.Text = c.RemoteEndpoint;
        InspState.Text = string.IsNullOrEmpty(c.State) ? "\u2014" : c.State;

        // Location
        if (c.Country.Length > 0 || c.Asn != 0)
        {
            var flag = GunWall.Converters.CountryFlagConverter.Load(c.Country);
            InspFlag.Source = flag;
            InspFlag.Visibility = flag != null ? Visibility.Visible : Visibility.Collapsed;
            InspCountry.Text = c.Country.Length > 0
                ? GunWall.Services.GeoData.CountryName(c.Country)
                : "Unknown country";
            InspAsnRow.Visibility = c.Asn != 0 ? Visibility.Visible : Visibility.Collapsed;
            InspAsn.Text = c.Asn != 0 ? $"AS{c.Asn}" : "\u2014";
            InspOwnerRow.Visibility = c.AsnOwner.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            InspOwner.Text = c.AsnOwner;
        }
        else
        {
            InspFlag.Source = null;
            InspFlag.Visibility = Visibility.Collapsed;
            InspCountry.Text = "Local / private address";
            InspAsnRow.Visibility = Visibility.Collapsed;
            InspOwnerRow.Visibility = Visibility.Collapsed;
        }

        // Application policy (best-effort, read-only)
        if (!string.IsNullOrEmpty(c.ExePath))
        {
            InspPath.Text = Services.ShownName.Safe(c.ExePath);
            var status = _firewall.EffectiveStatus(c.ExePath);
            bool blocked = status == AppStatus.Blocked;
            InspStatus.Text = blocked ? "Blocked" : "Allowed";
            InspStatus.Foreground = (Brush)System.Windows.Application.Current.FindResource(blocked ? "BlockText" : "AllowText");

            InspScopeRow.Visibility = Visibility.Visible;
            if (_firewall.IsKnownApp(c.ExePath))
            {
                var blocks = new System.Collections.Generic.List<string>();
                if (_firewall.IsScopeBlocked(c.ExePath, "local")) blocks.Add("localhost");
                if (_firewall.IsScopeBlocked(c.ExePath, "lan")) blocks.Add("LAN");
                if (_firewall.IsScopeBlocked(c.ExePath, "incoming")) blocks.Add("incoming");
                InspScope.Text = blocks.Count == 0 ? "No scope restrictions" : "Blocked: " + string.Join(", ", blocks);
            }
            else InspScope.Text = "Not individually managed";

            // §8 part two: the same verdict reason the Packets Log shows.
            InspVerdict.Text = _firewall.ExplainVerdict(c.ExePath, c.RemoteAddress ?? "",
                c.RemotePort, c.Protocol ?? "", outbound: true, out _);
        }
        else
        {
            InspPath.Text = "\u2014";
            InspStatus.Text = "No owning process";
            InspStatus.Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary");
            InspScopeRow.Visibility = Visibility.Collapsed;
            InspVerdict.Text = "\u2014";
        }
    }

    private bool _geoDownloading;

    private async void GeoDownload_Click(object sender, RoutedEventArgs e)
    {
        _geoDownloading = true;
        GeoDownloadBtn.IsEnabled = false;
        GeoStatus.Text = "Downloading GeoIP data\u2026";
        try
        {
            int n = await DownloadGeoIpAsync();
            GeoStatus.Text = $"GeoIP: {n:N0} ranges loaded";
        }
        catch (Exception ex)
        {
            GeoStatus.Text = "GeoIP: download failed";
            ThemedMessageBox.Show("Could not download the GeoIP database:\n\n" + ex.Message +
                "\n\nData source: iptoasn.com (free, public domain).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _geoDownloading = false;
            GeoDownloadBtn.IsEnabled = true;
            RebuildConnList();
        }
    }

    // ===== GeoIP data source (local download vs self-hosted API) =====
    private void GeoSourceApply_Click(object sender, RoutedEventArgs e)
    {
        string mode = (GeoSourceCombo?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "local";
        string url = (GeoApiUrlBox?.Text ?? "").Trim();
        if (mode == "api" && url.Length == 0)
        {
            if (GeoSourceStatus != null) GeoSourceStatus.Text = "Enter the API server URL first.";
            return;
        }
        _firewall.SetGeoIpSource(mode, url);
        if (Remote)
        {
            // The service answers lookups under its new source; forget the old answers.
            _engineLocal.ReloadStoreFromDisk();
            UseGeoFromService();
        }
        if (GeoSourceStatus != null) GeoSourceStatus.Text = GeoSourceSummary();
        RebuildConnList();     // re-enrich under the new source
        UpdateEntityStatus();  // §1 status reflects the new source
    }

    private async void GeoApiTest_Click(object sender, RoutedEventArgs e)
    {
        string url = (GeoApiUrlBox?.Text ?? "").Trim();
        if (GeoSourceStatus != null) GeoSourceStatus.Text = "Testing\u2026";
        string result = await _firewall.TestGeoIpApiAsync(url);
        if (GeoSourceStatus != null) GeoSourceStatus.Text = result;
    }

    private string GeoSourceSummary() => _firewall.GeoIpApiActive
        ? $"Using API server: {_firewall.GeoIpApiUrl}"
        : _firewall.GeoIpLoaded
            // Both families. A single "ranges" figure silently meant IPv4 only,
            // which is the same half-truth the diagnostics line carried.
            ? $"Using local database ({_firewall.GeoIpRangeCount:N0} IPv4 + "
              + $"{_firewall.GeoIpRangeCountV6:N0} IPv6 ranges)."
            : "Using local database - not downloaded yet (Connections tab).";

    private void InitGeoSourceUi()
    {
        if (GeoSourceCombo != null) GeoSourceCombo.SelectedIndex = _firewall.GeoIpMode == "api" ? 1 : 0;
        if (GeoApiUrlBox != null) GeoApiUrlBox.Text = _firewall.GeoIpApiUrl;
        if (GeoSourceStatus != null) GeoSourceStatus.Text = GeoSourceSummary();
    }

    private void AppSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        SyncTableQueries();
        _appFilter = AppSearch.Text;
        RebuildAppsList();
    }

    // ---------------------------------------------- connection context menu
    private void KillProcess_Click(object sender, RoutedEventArgs e)
    {
        if (ConnList.SelectedItem is not ConnectionInfo c) return;
        if (c.ProcessId <= 0)
        {
            ThemedMessageBox.Show("No process is associated with this row.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (FirewallManager.IsCriticalProcessName(c.ProcessName))
        {
            var crit = ThemedMessageBox.Show(
                $"{c.ProcessName} is a core Windows process. Ending it can crash Windows or force a restart.\n\nEnd it anyway?",
                "Caution: system process", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (crit != MessageBoxResult.Yes) return;
        }
        var ask = ThemedMessageBox.Show(
            $"End process {c.ProcessName} (PID {c.ProcessId})?\n\nUnsaved work in that program will be lost.",
            "End process", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.OK) return;

        if (ProcessService.KillProcess(c.ProcessId))
        {
            _firewall.EventLog($"Ended process {c.ProcessName} (PID {c.ProcessId})");
            RebuildConnList();
        }
        else
        {
            ThemedMessageBox.Show("Couldn't end that process (it may have already exited, or it needs higher privileges).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async void CloseConn_Click(object sender, RoutedEventArgs e)
    {
        if (ConnList.SelectedItem is not ConnectionInfo c) return;
        if (!c.Protocol.StartsWith("TCP", StringComparison.OrdinalIgnoreCase))
        {
            ThemedMessageBox.Show("Only TCP connections can be closed (UDP is connectionless).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        // Through the engine (0.99.229): closing needs an administrator, which the
        // service is and this window, using it, no longer is.
        bool ok = false;
        try { await OffWindow(() => ok = _firewall.CloseTcpConnection(c.LocalAddress, c.LocalPort, c.RemoteAddress, c.RemotePort)); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("CloseConn", ex); ok = false; }
        if (ok)
        {
            _firewall.EventLog($"Closed connection {c.RemoteEndpoint} ({c.ProcessName})");
            RebuildConnList();
        }
        else
        {
            ThemedMessageBox.Show("Couldn't close that connection. It may have already closed, or it's " +
                "owned by a protected system process.", "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private string ResolveConnPath(ConnectionInfo c)
    {
        try
        {
            var procs = _processes.SnapshotProcesses();
            if (procs.TryGetValue(c.ProcessId, out var info)) return info.Path;
        }
        catch { }
        return "";
    }

    private async void BlockConnApp_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        if (ConnList.SelectedItem is not ConnectionInfo c) return;
        string path = ResolveConnPath(c);
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
        {
            ThemedMessageBox.Show("Couldn't resolve this connection's program (it may be a protected " +
                "system process).", "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            await OffWindow(() => _firewall.BlockApp(path, c.ProcessName));
            ThemedMessageBox.Show($"Blocked {c.ProcessName}." + NotYet, "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void BlockAndCloseConn_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        if (ConnList.SelectedItem is not ConnectionInfo c) return;
        string path = ResolveConnPath(c);
        try
        {
            // Close every current TCP connection belonging to that process.
            bool block = !string.IsNullOrEmpty(path) && System.IO.File.Exists(path);
            var open = _lastConns.Where(x => x.ProcessId == c.ProcessId &&
                                             x.Protocol.StartsWith("TCP", StringComparison.OrdinalIgnoreCase)).ToList();
            int closed = 0;
            await OffWindow(() =>
            {
                if (block) _firewall.BlockApp(path, c.ProcessName);
                foreach (var other in open)
                    if (_firewall.CloseTcpConnection(other.LocalAddress, other.LocalPort,
                            other.RemoteAddress, other.RemotePort)) closed++;
            });
            _firewall.EventLog($"Blocked {c.ProcessName} and closed {closed} connection(s)");
            RebuildConnList();
            ThemedMessageBox.Show($"Blocked {c.ProcessName} and closed {closed} active connection(s)." + NotYet,
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void CopyConnRemote_Click(object sender, RoutedEventArgs e)
    {
        if (ConnList.SelectedItem is not ConnectionInfo c) return;
        try { Clipboard.SetText(c.RemoteAddress); } catch { /* clipboard busy */ }
    }

    private void ConnSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        SyncTableQueries();
        _connFilter = ConnSearch.Text;
        RebuildConnList();
    }

    private void ShowAllApps_Changed(object sender, RoutedEventArgs e)
    {
        _showAllApps = ShowAllAppsCheck.IsChecked == true;
        RebuildAppsList();
    }

    // ================================================================ graph
    // Frame-driven smoothing: the sampler updates the target series once a second;
    // this eases the displayed values toward the target every rendered frame (at
    // the monitor's refresh rate) and draws smooth Catmull-Rom curves. That's what
    // turns the old 1-fps snap into a fluid, continuously-eased graph. Runs only while
    // the dashboard is visible, and stops drawing once values have settled.
    // 250ms live sampler: instantaneous rates from NIC counter deltas feed the
    // fine series, then the geometry rebuilds so the tip reflects traffic that
    // happened a quarter-second ago — real-time, not a delayed recording.
    private void GraphTimer_Tick(object? sender, EventArgs e)
    {
        // Guarded as well as stopped, and measured only past the guard, so the
        // timing reflects drawing rather than ticks that did nothing.
        if (!OnScreen || PanelDashboard == null || PanelDashboard.Visibility != Visibility.Visible) return;
        using var _perf = PerfMonitor.Measure("GraphTimer_Tick");
        try
        {
            var (rx, tx) = _monitor.ReadKnownAdapters();
            var now = DateTime.UtcNow;
            if (_gLastRx >= 0)
            {
                double secs = Math.Max(0.05, (now - _gLastAt).TotalSeconds);
                double down = Math.Max(0, (rx - _gLastRx) / secs);
                double up = Math.Max(0, (tx - _gLastTx) / secs);
                Array.Copy(_gDown, 1, _gDown, 0, GraphFinePoints - 1); _gDown[^1] = down;
                Array.Copy(_gUp, 1, _gUp, 0, GraphFinePoints - 1); _gUp[^1] = up;
                RedrawGraph();
            }
            _gLastRx = rx; _gLastTx = tx; _gLastAt = now;
        }
        catch { /* counters are best-effort; graph must never throw */ }
    }

    // Per frame (monitor refresh rate): slide the already-built waveform left by
    // the fraction of the way to the next sample. No geometry work here — just a
    // transform offset — so it glides continuously instead of snapping/refreshing.
    /// <summary>
    /// True when the window can actually be seen.
    ///
    /// Tab visibility alone is not that. A panel's Visibility stays Visible while
    /// the whole window is minimised or hidden in the tray - which is how GunWall
    /// spends most of its life - so the connection table, the application list
    /// and the traffic breakdown were rebuilt on every snapshot for a window
    /// nobody could see.
    /// </summary>
    private bool OnScreen => IsVisible && WindowState != WindowState.Minimized;

    /// <summary>
    /// Repaints whichever panel is showing. Called on every snapshot while the
    /// window is on screen, and once the moment it comes back, so returning from
    /// the tray never shows a table that stopped updating when it was hidden.
    /// </summary>
    private void RefreshVisiblePanel()
    {
        try { if (PanelTraffic.Visibility == Visibility.Visible) RefreshTraffic(); }
        catch (Exception ex) { SampleStepError("RefreshTraffic", ex); }
        try { if (PanelConnections.Visibility == Visibility.Visible) RebuildConnList(); }
        catch (Exception ex) { SampleStepError("RebuildConnList", ex); }
        try { if (PanelFirewall.Visibility == Visibility.Visible) RebuildAppsList(); }
        catch (Exception ex) { SampleStepError("RebuildAppsList", ex); }
        try { if (PanelSettings.Visibility == Visibility.Visible) UpdateHealthCard(); }
        catch (Exception ex) { SampleStepError("UpdateHealthCard", ex); }
        try
        {
            if (PanelDashboard.Visibility == Visibility.Visible)
            {
                UpdateHero();
                RefreshDashboardLists();
                RefreshDashboardStats();   // counts stay live while Overview is open
            }
        }
        catch (Exception ex) { SampleStepError("Dashboard", ex); }
    }

    /// <summary>
    /// Everything that depends on whether the window is on screen, re-evaluated
    /// at each transition that can change it.
    ///
    /// The repaint waits for IsLoaded. IsVisibleChanged is raised when the window
    /// is first shown, BEFORE Loaded - before the profile is read and the engine
    /// started - and a rebuild attempted then would fail inside its guard and be
    /// recorded as a session error on every launch.
    /// </summary>
    private void OnScreenChanged()
    {
        if (OnScreen && !_probeWanted) _heroSeen = "";   // the heading plays each time the window comes back, as the logo does (0.99.281)
        _probeWanted = OnScreen;   // the freeze probe sleeps while nothing is shown
        if (OnScreen && _warmTimer is { IsEnabled: false }) _warmTimer.Start();   // pages laid out ahead (0.99.244)
        UpdateGraphFrameHook();
        if (OnScreen && IsLoaded) RefreshVisiblePanel();
        if (OnScreen && IsLoaded) RefreshSecurityCheck();
        UpdateHiddenTrim();
        UpdateAway();
    }

    /// <summary>"While you were away" (0.99.241, Mahabub 2026-11-17): the tally starts
    /// when the window goes to the tray and is said once when it comes back - in the
    /// corner for a few seconds and on the Alerts page, where it stays.</summary>
    private void UpdateAway()
    {
        try
        {
            if (!OnScreen) { if (_engineReady) _away.Begin(DateTime.Now); return; }
            if (!IsLoaded || _away.End(DateTime.Now) is not { } sum) return;
            Notify("info", sum.Title, sum.Body, "general");
            ToastWindow.Show(sum.Title, sum.Body, onClick: () => OpenAt("Alerts"));
            Services.DiagnosticLog.Log($"Away summary shown: {sum.Title} - {sum.Body.Replace('\n', ' ')}");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("UpdateAway", ex); }
    }

    // In the tray or minimised (0.99.233): the window gives back the memory it is not
    // using - 15 s after it goes, then every 10 minutes while it stays away. Mahabub:
    // ~205 MB for a window in the tray, beside the service's ~80 MB.
    private System.Windows.Threading.DispatcherTimer? _trimTimer;
    private bool _trimLogged;

    private bool _trimmedSinceHidden;

    private void UpdateHiddenTrim()
    {
        if (OnScreen)
        {
            _trimTimer?.Stop();
            return;
        }
        if (_trimTimer == null)
        {
            _trimTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background);
            _trimTimer.Tick += (_, _) =>
            {
                if (OnScreen) { _trimTimer!.Stop(); return; }
                // The first trim after hiding always runs; later ones only when memory
                // has grown again (0.99.235) - a routine trim every 10 minutes took back
                // pages the next snapshot needed and stalled it.
                bool first = !_trimmedSinceHidden;
                _trimmedSinceHidden = true;
                _trimTimer!.Interval = TimeSpan.FromMinutes(10);
                if (!first && !MemoryTrim.WorthTrimming(MemoryTrim.WorkingSetMb(), MemoryTrim.WindowRepeatAboveMb)) return;
                var (before, after) = MemoryTrim.Trim();
                if (!_trimLogged)
                {
                    _trimLogged = true;
                    Services.DiagnosticLog.Log($"Memory: window hidden - working set {before:F0} -> {after:F0} MB (memory not in use given back to Windows; again only if it grows past {MemoryTrim.WindowRepeatAboveMb:F0} MB).");
                }
            };
        }
        // Two minutes hidden before the first trim (0.99.245; was 15 s). Trimming
        // empties the working set to a few MB, and everything the window touches when
        // it comes back is read in again: the 0.99.244 bundle's slow page switch and
        // its 490 ms Applications rebuild each came on the first use after a trim. A
        // quick trip to the tray now comes back to a warm window.
        _trimmedSinceHidden = false;
        _trimTimer.Interval = TimeSpan.FromMinutes(2);
        _trimTimer.Start();
    }

    /// <summary>
    /// Fills the signature and icon caches on a background thread, so the first
    /// build of the application list finds them ready.
    ///
    /// The first 24-hour bundle showed RebuildAppsList taking 3.3 s, 2.8 s and
    /// 2.5 s, freezing the UI for 3.3 s, 1.9 s and 1.7 s - once per launch, on the
    /// first build, which pays for a
    /// signature check and an icon extraction per application. Every later build
    /// is fast because both are cached. This does that first round off the UI
    /// thread.
    ///
    /// Mirrors what the list asks for: icons for every application, signatures
    /// only outside the Windows folder, which ComputeCategory treats as System
    /// without verifying. STA, because icon extraction goes through the shell;
    /// below-normal priority, because nothing waits on it. Both caches are
    /// concurrent and the icons are frozen before caching, so the UI thread can
    /// use what this thread made. If the list is built before this finishes, it
    /// computes whatever is still missing exactly as before.
    /// </summary>
    // Applications whose signature or icon is not cached yet are filled in the
    // background and the Apps list redrawn once. A path is queued at most once, so a
    // fill can never loop; one that is done but still uncached shows "Unknown".
    private readonly HashSet<string> _appFillQueued = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _appFillDone = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _appFillBatch = new();
    private bool _appFillScheduled;

    /// <summary>Queues a path for a background fill. True while it is still being filled.</summary>
    private bool NeedAppCacheFill(string path)
    {
        if (string.IsNullOrEmpty(path) || _appFillDone.Contains(path)) return false;
        if (_appFillQueued.Add(path)) _appFillBatch.Add(path);
        if (!_appFillScheduled && _appFillBatch.Count > 0)
        {
            _appFillScheduled = true;   // one batch per rebuild, sent after it finishes
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
                                   new Action(FlushAppCacheFill));
        }
        return true;
    }

    private void FlushAppCacheFill()
    {
        _appFillScheduled = false;
        if (_appFillBatch.Count == 0) return;
        var batch = new List<string>(_appFillBatch);
        _appFillBatch.Clear();
        FillAppCachesInBackground(batch);
    }

    /// <summary>Warms the caches off the UI thread, then marks the paths done and
    /// redraws the Apps list once.</summary>
    private void FillAppCachesInBackground(List<string> paths)
    {
        if (paths.Count == 0) return;
        foreach (var p in paths) _appFillQueued.Add(p);
        bool hash = !string.IsNullOrWhiteSpace(_firewall.VirusTotalApiKey);
        WarmAppCaches(paths, hash, () => Dispatcher.BeginInvoke(new Action(() =>
        {
            foreach (var p in paths) _appFillDone.Add(p);
            // Redraw only if the list is on screen. Unconditionally (0.99.160) it rebuilt
            // a hidden list right after a cold boot: 29 s on the UI thread, which held up
            // the tray, prompts and every snapshot (0.99.161 bundle). Hidden, the list
            // rebuilds when shown, as it always did.
            try { if (OnScreen && PanelFirewall.Visibility == Visibility.Visible) RebuildAppsList(); } catch { }
        })));
    }

    private const int THREAD_MODE_BACKGROUND_BEGIN = 0x00010000;
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetThreadPriority(IntPtr thread, int priority);

    private static void WarmAppCaches(List<string> paths, bool hash, Action? done = null)
    {
        if (paths.Count == 0) return;
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var t = new System.Threading.Thread(() =>
        {
            // Background mode (0.99.235): low disk and memory priority as well as low
            // CPU priority. At sign-in this read ~100 program files for 4-10 s while
            // everything else was starting; now it yields the disk to them.
            try { SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_BEGIN); } catch { }
            using (PerfMonitor.Measure("WarmAppCaches"))
            {
                foreach (string path in paths)
                {
                    bool system = win.Length > 0
                        && path.StartsWith(win, StringComparison.OrdinalIgnoreCase);
                    if (!system)
                    {
                        try { Services.SignatureService.Verify(path); } catch { }
                    }
                    if (hash) HashService.Compute(path);   // for VirusTotal; never throws
                    try { Services.IconService.GetIcon(path); } catch { }
                }
            }
            Services.KnownFiles.Save(KnownFilesPath);
            try { done?.Invoke(); } catch { }
            // Creating the icons gave this thread a Dispatcher it will never run.
            try { System.Windows.Threading.Dispatcher.FromThread(System.Threading.Thread.CurrentThread)?.InvokeShutdown(); }
            catch { }
        })
        {
            IsBackground = true,
            Name = "GunWall-WarmAppCaches",
            Priority = System.Threading.ThreadPriority.BelowNormal,
        };
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
    }

    /// <summary>Every five minutes (0.99.246): saves the usage history, which only Exit
    /// saved before - a restart of Windows lost the day - and checks the listed programs
    /// again, so an updated file shows its own publisher and VirusTotal verdict. An
    /// unchanged file costs a stat.</summary>
    private async Task KeepFilesLoopAsync(CancellationToken ct)
    {
        while (true)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(5), ct);
                await Task.Run(() => _usage.SaveTo(UsageHistoryPath), ct);
                WarmAppCaches(_appFillDone.ToList(), !string.IsNullOrWhiteSpace(_firewall.VirusTotalApiKey));
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { Services.DiagnosticLog.LogException("KeepFilesLoop", ex); }
        }
    }

    private static List<string> DistinctPaths(IEnumerable<string?> paths) =>
        paths.Where(p => !string.IsNullOrWhiteSpace(p))
             .Select(p => p!)
             .Distinct(StringComparer.OrdinalIgnoreCase)
             .ToList();

    private int _uiProbeOutstanding;

    /// <summary>True when one of GunWall's windows - the main window or a prompt - is
    /// the foreground window. Open but behind other windows is background time.</summary>
    private static bool AnyGunWallWindowActive()
    {
        foreach (Window w in Application.Current.Windows)
            if (w.IsActive) return true;
        return false;
    }

    /// <summary>The top-level panel on screen, for freeze lines: the code name of a
    /// direct child of PanelHost, never anything it shows. IsVisible, not Visibility,
    /// so a panel inside a collapsed parent is not mistaken for the one on screen.</summary>
    private string VisiblePanelName()
    {
        foreach (var child in PanelHost.Children)
            if (child is FrameworkElement fe && fe.IsVisible && fe.Name.StartsWith("Panel", StringComparison.Ordinal))
                return fe.Name.Substring(5);
        return "none";
    }
    private volatile bool _probeWanted = true;   // written on the UI thread, read by the probe

    /// <summary>
    /// Measures UI responsiveness once a second: posts an empty item to the UI
    /// thread at input priority and records how long it waited to run. That wait
    /// is what a click or keystroke would have waited.
    ///
    /// One probe at a time. Posting on a fixed beat while the thread was frozen
    /// would queue a probe per second and turn one ten-second freeze into ten
    /// recorded ones as they drained.
    /// </summary>
    private void StartUiLagProbe()
    {
        _probeWanted = OnScreen;
        _ = System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    await System.Threading.Tasks.Task.Delay(1000);
                    if (Dispatcher.HasShutdownStarted) return;
                    // Hidden: no wake-up. The 0.99.153 bundle showed probing a hidden
                    // window costs a UI-thread wake per second for figures nobody
                    // feels - Windows throttles an idle background process, so its
                    // waits measure the throttling. Slow work is still timed by Measure.
                    if (!_probeWanted) continue;
                    if (System.Threading.Interlocked.CompareExchange(ref _uiProbeOutstanding, 1, 0) != 0)
                        continue;
                    long t0 = Stopwatch.GetTimestamp();
                    _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
                    {
                        // OnScreen is read here, on the UI thread, where WPF allows it.
                        Services.PerfMonitor.RecordUiLag(
                            (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency,
                            OnScreen && AnyGunWallWindowActive(), VisiblePanelName());
                        System.Threading.Interlocked.Exchange(ref _uiProbeOutstanding, 0);
                    }));
                }
            }
            catch (Exception ex) { Services.DiagnosticLog.LogException("UiLagProbe", ex); }
        });
    }

    private bool _graphFrameHooked;

    /// <summary>
    /// Attaches the per-frame graph handler only while there is a graph on screen.
    ///
    /// CompositionTarget.Rendering is raised once per displayed frame, and while
    /// any handler is attached WPF keeps producing frames. It used to be attached
    /// once at startup and never removed, so GunWall rendered at the monitor's
    /// refresh rate - up to 240 times a second - for its whole lifetime: minimised,
    /// hidden in the tray, on another tab, and underneath a fullscreen game. The
    /// handler's own early return saved its few lines and none of the frames.
    ///
    /// Called on every transition that can hide the graph: switching tabs,
    /// minimising, and hiding to or showing from the tray.
    /// </summary>
    private void UpdateGraphFrameHook()
    {
        UpdateTrafficMapActive();
        bool want = IsVisible
                 && WindowState != WindowState.Minimized
                 && PanelDashboard?.Visibility == Visibility.Visible;

        // The sampling timer follows the same rule. It was stopped only by the
        // tab, so with the Dashboard selected and the window minimised it went on
        // reading counters and redrawing four times a second - 1,175 ticks at
        // about 6 ms per five minutes in the first 24-hour bundle, with zero
        // frames on screen. Stopped, it does not even wake the thread. On return
        // the first tick averages over the gap, as it always did after a tab
        // switch.
        if (_graphTimer != null) _graphTimer.IsEnabled = want;

        if (want == _graphFrameHooked) return;

        if (want) System.Windows.Media.CompositionTarget.Rendering += OnGraphFrame;
        else      System.Windows.Media.CompositionTarget.Rendering -= OnGraphFrame;
        _graphFrameHooked = want;
    }

    private void OnGraphFrame(object? sender, EventArgs e)
    {
        if (PanelDashboard == null || PanelDashboard.Visibility != Visibility.Visible) return;
        if (_graphStepX <= 0 || _lastGraphSample == DateTime.MinValue) return;
        double elapsed = (DateTime.UtcNow - _lastGraphSample).TotalMilliseconds;
        double frac = Math.Clamp(elapsed / _graphInterval, 0.0, 1.0);
        _graphScroll.X = -frac * _graphStepX;
        Services.PerfMonitor.RecordFrame();   // counted, not timed: this runs every frame
    }

    // Rebuilt once per sample (~1/sec). Lays out points so the newest sits just off
    // the right edge and slides in over the next second; the oldest slides off the
    // clipped left edge. That right-to-left march is the continuous "train" motion.
    private void RedrawGraph()
    {
        var canvas = GraphCanvas;
        if (canvas == null) return;
        double w = canvas.ActualWidth, h = canvas.ActualHeight;
        if (w <= 1 || h <= 1) { _graphStepX = 0; return; }
        // Built once, then only the curves change (0.99.223). Clearing the canvas
        // and creating every path, the baseline and five axis labels four times a
        // second cost ~11.5 ms a tick on the UI thread - a dropped frame or two at
        // 120 Hz, four times a second: the glide stepped and the numbers with it.
        EnsureGraphVisuals(canvas);

        double max = 64 * 1024;
        for (int i = 0; i < GraphFinePoints; i++)
        {
            max = Math.Max(max, _gDown[i]);
            max = Math.Max(max, _gUp[i]);
        }

        // Everything below draws into the PLOT area, not the canvas. The bottom
        // GraphAxisBand pixels belong to the time axis and nothing else may enter
        // them - that is what makes the labels legible rather than overprinted.
        double ph = Math.Max(1, h - GraphAxisBand);

        // Must match SeriesPoints' spacing exactly. This is the distance the
        // trace slides between samples, so a mismatch would leave the geometry
        // creeping in one direction over time.
        _graphStepX = w / Math.Max(1, GraphFinePoints - 3);
        LayoutGraphFrame(w, ph); // baseline and axis labels: moved only when the size changes
        // Download: blue gradient area. Upload: thin magenta line.
        // Series colours come from the theme, not from literals. They were
        // hardcoded blue and pink here, which is why changing the palette had no
        // effect on the chart and why it stayed the one place in the interface
        // using hues that mean nothing. SPEC.md section 9: download is the brand
        // and is drawn FIRST so it sits underneath, upload is the text colour on
        // top - the brand area should read as the larger mass.
        Color Series(string key) =>
            ((SolidColorBrush)System.Windows.Application.Current.FindResource(key)).Color;

        // Both series carry an area, and each takes its own palette token rather
        // than deriving one from its stroke. The tokens have existed since
        // 0.99.42 and nothing read them: the chart was building a three-stop
        // gradient from 59% alpha down to nothing, on the download series only.
        //
        // Section 9 asks for a flat tint under each line - 'fill-down' is the
        // brand at 10%, 'fill-up' is the text colour at 7% - because the fill is
        // there to give the line a body, not to draw attention on its own. A
        // gradient starting near 60% opacity is a second graphic competing with
        // the trace it is supposed to support, and only one of the two lines had
        // it, so the chart read as one important series and one afterthought.
        //
        // Stroke is 1.3 on both for the same reason: they are the same kind of
        // measurement and neither outranks the other.
        SetSmoothSeries(_gDownFillPath!, _gDownLinePath!, _gDown, max, w, ph, Series("InboundBrush"), Series("FillDown"));
        SetSmoothSeries(_gUpFillPath!,   _gUpLinePath!,   _gUp,   max, w, ph, Series("OutboundBrush"), Series("FillUp"));

        var now = DateTime.UtcNow;
        if (_lastGraphSample != DateTime.MinValue)
        {
            double dt = (now - _lastGraphSample).TotalMilliseconds;
            if (dt is > 100 and < 5000) _graphInterval = dt; // adapt to the real cadence
        }
        _lastGraphSample = now;
        _graphScroll.X = 0; // new data appended at the right; restart the slide

        UpdateGraphHover(); // values under a resting cursor stay current
    }


    // Screen points for one series, laid out so the newest point (index n-1) sits
    // one step BEYOND the right edge, ready to slide in.
    private static Point[] SeriesPoints(double[] series, double max, double w, double h)
    {
        int n = series.Length;
        var pts = new Point[n];
        // ONE STEP OF OVERHANG AT EACH END, hence n-3 rather than n-1.
        //
        // The trace slides left by one step between samples. It already hung one
        // step off the right, which is why new traffic arrived smoothly - but it
        // STARTED one step inside the left edge, so during every slide the left
        // end travelled from +stepX down to 0 and snapped back on redraw. The
        // endpoint of a spline also carries its own curvature, so that end did
        // not merely move: it flexed, once per second, which reads as a shake at
        // exactly the place data leaves the chart.
        //
        // With a step of overhang on both sides the visible span is covered for
        // the whole slide and nothing terminates inside the plot. The canvas is
        // ClipToBounds, so the overhang costs nothing.
        double stepX = w / Math.Max(1, n - 3);
        for (int i = 0; i < n; i++)
        {
            double x = (i - 1) * stepX;
            double y = h - (series[i] / max * (h - 6)) - 3;
            pts[i] = new Point(x, y);
        }
        return pts;
    }

    // Catmull-Rom spline through pts, expressed as cubic Bezier segments.
    private static (Point C1, Point C2, Point End)[] SplineBeziers(Point[] pts)
    {
        int n = pts.Length;
        var segs = new (Point, Point, Point)[n - 1];
        for (int i = 0; i < n - 1; i++)
        {
            Point p0 = i > 0 ? pts[i - 1] : pts[i];
            Point p1 = pts[i];
            Point p2 = pts[i + 1];
            Point p3 = i + 2 < n ? pts[i + 2] : pts[i + 1];
            var c1 = new Point(p1.X + (p2.X - p0.X) / 6.0, p1.Y + (p2.Y - p0.Y) / 6.0);
            var c2 = new Point(p2.X - (p3.X - p1.X) / 6.0, p2.Y - (p3.Y - p1.Y) / 6.0);
            segs[i] = (c1, c2, p2);
        }
        return segs;
    }

    // ---- Persistent graph visuals (0.99.223) ----
    private System.Windows.Shapes.Path? _gDownFillPath, _gDownLinePath, _gUpFillPath, _gUpLinePath;
    private Line? _gBaseLine;
    private TextBlock[]? _gAxisLabels;
    private double _gFrameW = -1, _gFramePh = -1;
    private static readonly (double Frac, string Label)[] GraphAxis =
        { (0.0, "-60s"), (0.25, "-45s"), (0.5, "-30s"), (0.75, "-15s"), (1.0, "now") };
    private readonly Dictionary<Color, SolidColorBrush> _graphBrushes = new();

    private SolidColorBrush GraphBrush(Color c)
    {
        if (_graphBrushes.TryGetValue(c, out var b)) return b;
        b = new SolidColorBrush(c); b.Freeze();
        return _graphBrushes[c] = b;
    }

    /// <summary>The graph's elements, created once: baseline, a fill and a line per
    /// series (download drawn first, underneath), and the time-axis labels. The
    /// series share the per-frame scroll transform; baseline and labels do not move.
    /// Theme colours follow by resource reference.</summary>
    private void EnsureGraphVisuals(Canvas canvas)
    {
        if (_gBaseLine != null && canvas.Children.Contains(_gBaseLine)) return;
        canvas.Children.Clear();
        _gBaseLine = new Line { StrokeThickness = 1, IsHitTestVisible = false };
        _gBaseLine.SetResourceReference(Shape.StrokeProperty, "BorderBrush");
        canvas.Children.Add(_gBaseLine);
        System.Windows.Shapes.Path NewPath(bool line) => new()
        {
            IsHitTestVisible = false, RenderTransform = _graphScroll,
            StrokeThickness = line ? 1.3 : 0, StrokeLineJoin = PenLineJoin.Round,
        };
        _gDownFillPath = NewPath(false); _gDownLinePath = NewPath(true);
        _gUpFillPath = NewPath(false);   _gUpLinePath = NewPath(true);
        foreach (var p in new[] { _gDownFillPath, _gDownLinePath, _gUpFillPath, _gUpLinePath }) canvas.Children.Add(p);
        _gAxisLabels = GraphAxis.Select(a =>
        {
            var tb = new TextBlock { Text = a.Label, FontSize = 9.5, IsHitTestVisible = false };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            canvas.Children.Add(tb);
            return tb;
        }).ToArray();
        _gFrameW = _gFramePh = -1;
    }

    /// <summary>Baseline and axis labels to the current size - only when it changed.
    /// Labels sit in the reserved band BELOW the baseline: a label a line is drawn
    /// through is not a label.</summary>
    private void LayoutGraphFrame(double w, double ph)
    {
        if (_gBaseLine == null || _gAxisLabels == null) return;
        if (Math.Abs(w - _gFrameW) < 0.5 && Math.Abs(ph - _gFramePh) < 0.5) return;
        _gFrameW = w; _gFramePh = ph;
        _gBaseLine.X1 = 0; _gBaseLine.X2 = w; _gBaseLine.Y1 = _gBaseLine.Y2 = ph - 1;
        for (int i = 0; i < GraphAxis.Length; i++)
        {
            double frac = GraphAxis[i].Frac;
            Canvas.SetLeft(_gAxisLabels[i], Math.Clamp(frac * w - (frac >= 1.0 ? 24 : frac > 0 ? 11 : 0), 0, Math.Max(0, w - 26)));
            Canvas.SetTop(_gAxisLabels[i], ph + 6);
        }
    }

    /// <summary>New curves into the existing paths: one frozen geometry each, no
    /// new elements, so no layout pass.</summary>
    private void SetSmoothSeries(System.Windows.Shapes.Path fillPath, System.Windows.Shapes.Path linePath,
                                 double[] series, double max, double w, double h, Color color, Color fill)
    {
        var pts = SeriesPoints(series, max, w, h);

        var fillGeo = new StreamGeometry();
        using (var ctx = fillGeo.Open())
        {
            ctx.BeginFigure(new Point(pts[0].X, h), isFilled: true, isClosed: true);
            ctx.LineTo(pts[0], isStroked: false, isSmoothJoin: false);
            foreach (var (c1, c2, end) in SplineBeziers(pts))
                ctx.BezierTo(c1, c2, end, isStroked: false, isSmoothJoin: true);
            ctx.LineTo(new Point(pts[^1].X, h), isStroked: false, isSmoothJoin: false);
        }
        fillGeo.Freeze();
        fillPath.Fill = GraphBrush(fill);
        fillPath.Data = fillGeo;

        var lineGeo = new StreamGeometry();
        using (var ctx = lineGeo.Open())
        {
            ctx.BeginFigure(pts[0], isFilled: false, isClosed: false);
            foreach (var (c1, c2, end) in SplineBeziers(pts))
                ctx.BezierTo(c1, c2, end, isStroked: true, isSmoothJoin: true);
        }
        lineGeo.Freeze();
        linePath.Stroke = GraphBrush(color);
        linePath.Data = lineGeo;
    }

    private void GraphCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RedrawGraph();

    // ------------------------------------------ view & diagnostics niceties
    /// <summary>Applies the saved UI zoom. 100% clears the transform entirely
    /// so the default rendering path is untouched.</summary>
    /// <summary>Sets the Applications-list icon size. Replaced in the application's
    /// resources - not this window's - so the DynamicResource in the row template
    /// and every row already drawn pick it up without rebuilding the list.</summary>
    private void ApplyAppIconSize()
    {
        try
        {
            if (Application.Current != null)
                Application.Current.Resources["AppIconSize"] = (double)_firewall.AppIconSize;
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ApplyAppIconSize", ex); }
    }

    private void ApplyUiZoom()
    {
        try
        {
            if (RootGrid == null) return;
            int z = _firewall.UiZoomPercent;
            // 100% draws at UiScale.BaseFactor of the design size (0.99.219).
            double f = UiScale.Factor(z);
            UiZoom.Set(z);   // windows opened from now on follow it (0.99.227)
            RootGrid.LayoutTransform = Math.Abs(f - 1.0) < 0.001
                ? Transform.Identity
                : new ScaleTransform(f, f);

            // The minimum window size follows the scale (0.99.188). It was fixed
            // at 1000 x 640, which at a small UI size forced a window far larger
            // than its content and defeated the point of choosing one - on a
            // 1080p display especially. Scaled from the old 90% default (0.72 of the
            // design size since 0.99.219 rescaled 100% to 0.8), never below
            // a size where the sidebar and one column still fit.
            MinWidth = Math.Max(560, Math.Round(1000 * f / 0.9));
            MinHeight = Math.Max(420, Math.Round(640 * f / 0.9));
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ApplyUiZoom", ex); }
    }

    /// <summary>The UI sizes offered, smallest first - read from the Settings
    /// list so the shortcuts and the list cannot disagree.</summary>
    private List<int> ZoomSteps() =>
        UiZoomCombo?.Items.OfType<ComboBoxItem>()
            .Select(i => int.TryParse(i.Tag?.ToString(), out int v) ? v : 0)
            .Where(v => v > 0).OrderBy(v => v).ToList()
        ?? new List<int> { UiScale.DefaultPercent };

    /// <summary>Shows a size in the Settings list without it counting as an
    /// unsaved change. A saved value that is not on the list (an older build
    /// allowed others) selects the nearest step.</summary>
    private void SelectZoomItem(int z)
    {
        if (UiZoomCombo == null) return;
        bool was = _suppressModeEvent;
        _suppressModeEvent = true;
        try
        {
            var items = UiZoomCombo.Items.OfType<ComboBoxItem>().ToList();
            var best = items.OrderBy(i => Math.Abs((int.TryParse(i.Tag?.ToString(), out int v) ? v : 999) - z))
                            .FirstOrDefault();
            UiZoomCombo.SelectedItem = best;
        }
        finally { _suppressModeEvent = was; }
    }

    /// <summary>Ctrl +/- and Ctrl+wheel step through the sizes; Ctrl+0 returns to
    /// the default. Saved at once, as a browser does - waiting for Apply would
    /// make a keyboard shortcut feel broken.</summary>
    private void StepUiZoom(int direction)
    {
        var steps = ZoomSteps();
        int cur = _firewall.UiZoomPercent;
        int next = direction == 0 ? UiScale.DefaultPercent
                 : direction > 0 ? steps.FirstOrDefault(v => v > cur, steps[^1])
                 : steps.LastOrDefault(v => v < cur, steps[0]);
        if (next == cur) return;
        _firewall.SetUiZoomPercent(next);
        ApplyUiZoom();
        SelectZoomItem(next);
        Services.DiagnosticLog.Log($"UI size {next}% (keyboard or wheel).");
    }

    private void Window_PreviewMouseWheel_Zoom(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == 0) return;
        StepUiZoom(e.Delta > 0 ? +1 : -1);
        e.Handled = true;      // otherwise the list under the pointer scrolls too
    }

    // ===== Opening animation of the logo (0.99.220) =====

    /// <summary>
    /// The 4 x 4 mark builds itself in a diagonal wave (about 0.6 s), then the red
    /// "blocked" cell lands with a small pulse. Never blocks input; skipped when
    /// Windows' animation effects are off, or the window opens minimised.
    /// </summary>
    private void PlayLogoIntro()
    {
        try
        {
            if (BrandMark == null || WindowState == WindowState.Minimized) return;
            if (!SystemParameters.ClientAreaAnimation) return;
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            foreach (var cell in BrandMark.Children.OfType<System.Windows.Shapes.Rectangle>())
            {
                int row = Grid.GetRow(cell), col = Grid.GetColumn(cell);
                bool blocked = cell == BrandMarkBlocked;
                var begin = TimeSpan.FromMilliseconds(blocked ? 520 : (row + col) * 45);
                var scale = new ScaleTransform(0.3, 0.3);
                cell.RenderTransformOrigin = new Point(0.5, 0.5);
                cell.RenderTransform = scale;
                cell.Opacity = 0;

                // Holds its end value: hidden until its turn, then fully shown.
                var fade = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
                    { BeginTime = begin, EasingFunction = ease };
                cell.BeginAnimation(UIElement.OpacityProperty, fade);

                System.Windows.Media.Animation.AnimationTimeline grow;
                if (blocked)
                {
                    var pulse = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { BeginTime = begin };
                    pulse.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(1.35, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180)), ease));
                    pulse.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(1.0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360)), ease));
                    grow = pulse;
                }
                else
                    grow = new System.Windows.Media.Animation.DoubleAnimation(0.3, 1, TimeSpan.FromMilliseconds(220)) { BeginTime = begin, EasingFunction = ease };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            }
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("PlayLogoIntro", ex); }
    }

    // ===== Applications table fits the window (0.99.220) =====

    /// <summary>Design width, smallest width, and the order columns are hidden in
    /// when even the smallest widths do not fit (0 = never hidden). The ACTION
    /// column is never hidden or shrunk: Mahabub had to widen the window to reach
    /// Block/Allow.</summary>
    private static readonly Dictionary<string, (double Design, double Min, int HideOrder)> AppsColumnPlan = new()
    {
        ["APPLICATION"] = (220, 150, 0),
        ["PUBLISHER"]   = (190, 110, 4),
        ["VIRUSTOTAL"]  = (130, 130, 1),
        ["PATH"]        = (300, 120, 0),
        ["CONNS"]       = (86, 86, 0),
        ["STATUS"]      = (90, 90, 0),
        ["BLOCKLISTS"]  = (114, 114, 2),
        ["ACTIVITY"]    = (106, 106, 3),
        ["ACTION"]      = (100, 100, 0),
    };
    private List<GridViewColumn>? _appsColumnsAll;
    private double _appsFitWidth = -1;

    private void AppsList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged) FitAppsColumns();
    }

    /// <summary>
    /// Fits the Applications table to its width: the spare room goes to PATH; when
    /// short, PATH, PUBLISHER and APPLICATION shrink to their minimum, then
    /// VIRUSTOTAL, BLOCKLISTS, ACTIVITY and PUBLISHER are hidden in that order.
    /// Hidden columns come back, in their place, when the window grows.
    /// </summary>
    private void FitAppsColumns()
    {
        try
        {
            if (AppsList?.View is not GridView gv) return;
            double avail = AppsList.ActualWidth - SystemParameters.VerticalScrollBarWidth - 12;
            if (avail <= 0 || Math.Abs(avail - _appsFitWidth) < 1) return;
            _appsFitWidth = avail;
            _appsColumnsAll ??= gv.Columns.ToList();

            string KeyOf(GridViewColumn c) => (c.Header as string ?? "").Trim().ToUpperInvariant();
            var plan = _appsColumnsAll.Select(c => (Col: c, Key: KeyOf(c),
                P: AppsColumnPlan.TryGetValue(KeyOf(c), out var p) ? p : (Design: Math.Max(60, c.ActualWidth), Min: Math.Max(60, c.ActualWidth), HideOrder: 0)))
                .ToList();

            var hidden = new HashSet<string>();
            double MinTotal() => plan.Where(x => !hidden.Contains(x.Key)).Sum(x => x.P.Min);
            foreach (var h in plan.Where(x => x.P.HideOrder > 0).OrderBy(x => x.P.HideOrder))
            {
                if (MinTotal() <= avail) break;
                hidden.Add(h.Key);
            }

            var shown = plan.Where(x => !hidden.Contains(x.Key)).ToList();
            double designTotal = shown.Sum(x => x.P.Design);
            var widths = shown.ToDictionary(x => x.Key, x => x.P.Design);
            if (designTotal <= avail)
                widths["PATH"] = widths.GetValueOrDefault("PATH") + (avail - designTotal);   // spare room to PATH
            else
            {
                double over = designTotal - avail;
                foreach (var k in new[] { "PATH", "PUBLISHER", "APPLICATION" })
                {
                    if (over <= 0 || !widths.ContainsKey(k)) continue;
                    double can = widths[k] - AppsColumnPlan[k].Min;
                    double take = Math.Min(can, over);
                    widths[k] -= take; over -= take;
                }
            }

            // Columns in their original order; only what changed is touched.
            var want = shown.Select(x => x.Col).ToList();
            if (!gv.Columns.SequenceEqual(want))
            {
                gv.Columns.Clear();
                foreach (var c in want) gv.Columns.Add(c);
            }
            foreach (var x in shown)
                if (widths.TryGetValue(x.Key, out var w) && widths.ContainsKey(x.Key))
                    x.Col.Width = Math.Floor(w);
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("FitAppsColumns", ex); }
    }

    /// <summary>
    /// End-to-end check of the path Windows actually uses: a real query sent to
    /// GunWall's own resolver over loopback. Answers the question the counters
    /// cannot - whether replies are reaching the client at all.
    /// </summary>
    private async void DnsPathTest_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_dnsResolver.Running)
            {
                ThemedMessageBox.Show("Start the resolver first, then run this test.",
                    "Test DNS path", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var probes = await _dnsResolver.TestLoopbackPathAsync();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Listening on: {_dnsResolver.ListenerStatus}");
            sb.AppendLine();
            foreach (var p in probes)
                sb.AppendLine($"{(p.Ok ? "OK   " : "FAIL ")}{p.Endpoint}  -  {p.Detail}");
            sb.AppendLine();
            sb.AppendLine($"Queries received: {_dnsResolver.ReceivedV4} on IPv4, {_dnsResolver.ReceivedV6} on IPv6");
            sb.AppendLine($"Replies sent: {_dnsResolver.RepliesSent}, failed: {_dnsResolver.ReplySendFailures}");
            if (_dnsResolver.LastSendError.Length > 0)
                sb.AppendLine($"Last send error: {_dnsResolver.LastSendError}");

            bool rawOk = probes.Any(p => p.Endpoint.StartsWith("raw UDP") && p.Ok);
            bool shapedOk = probes.Any(p => p.Endpoint.StartsWith("DNS-shaped") && p.Ok);
            bool dnsOk = probes.Any(p => p.Endpoint.Contains(":") && !p.Endpoint.StartsWith("raw UDP")
                                         && !p.Endpoint.StartsWith("DNS-shaped") && p.Ok);
            sb.AppendLine();
            if (rawOk && !dnsOk)
            {
                // The decisive comparison: arbitrary bytes cross loopback, DNS
                // does not. Nothing in GunWall treats those two cases
                // differently, so the difference is being imposed from outside.
                sb.AppendLine(shapedOk
                    ? "VERDICT: plain UDP and DNS-shaped UDP both cross loopback normally, but "
                      + "replies from the resolver on port 53 are discarded. Another program is "
                      + "intercepting traffic on port 53 specifically - security software with DNS "
                      + "protection, or a VPN client's DNS leak protection, are the usual causes."
                    : "VERDICT: plain UDP crosses loopback, but DNS messages are discarded even "
                      + "between two ordinary sockets. Something on this PC is inspecting and "
                      + "dropping DNS traffic regardless of port.");
                sb.AppendLine();
                sb.AppendLine("This is happening below the application, so GunWall cannot work around "
                            + "it in software - and no other local DNS server would work either. "
                            + "To confirm which program is responsible, disable them one at a time "
                            + "and re-run this test:");
                sb.AppendLine("  1. GunWall's own filtering (the Disable Firewall button above)");
                sb.AppendLine("  2. Any security suite's network or DNS protection");
                sb.AppendLine("  3. Any VPN client's DNS leak protection");
                sb.AppendLine();
                sb.AppendLine("You can also set the listen port above to 5353 and re-test: if the "
                            + "resolver answers on 5353 but not on 53, that confirms port 53 is "
                            + "being taken over by something else.");
            }
            else if (!rawOk)
                sb.AppendLine(
                    "VERDICT: plain UDP loopback does not work on this PC. A packet sent between "
                    + "two sockets inside GunWall itself never arrived, and the resolver was not "
                    + "involved at all. Another network filter driver - security software or a VPN "
                    + "client - is dropping loopback UDP. No local DNS server of any kind can work "
                    + "until that is changed, so this is not something GunWall can fix in software. "
                    + "Try temporarily disabling other network-filtering software to confirm which.");
            else if (!dnsOk)
                sb.AppendLine(
                    "VERDICT: loopback UDP works, but the resolver did not answer. The detail above "
                    + "says whether the query failed on the way in or the reply failed on the way "
                    + "back.");
            else
                sb.AppendLine(
                    "VERDICT: GunWall answers correctly on loopback. If this PC still can't resolve "
                    + "names while routing is on, something is intercepting DNS before it reaches "
                    + "GunWall - a VPN or mesh client's name-resolution policy is the usual cause, "
                    + "and those rules are now captured in the diagnostics export.");
            bool anyOk = rawOk && dnsOk;

            Services.DiagnosticLog.Log("DNS path test: " + string.Join(" | ",
                probes.Select(p => $"{p.Endpoint} {(p.Ok ? "OK" : "FAIL")} {p.Detail}")));

            ThemedMessageBox.Show(sb.ToString(), "Test DNS path",
                MessageBoxButton.OK, anyOk ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("DnsPathTest", ex); ShowError(ex); }
    }

    /// <summary>
    /// Reports whether GunWall's filters are still in the kernel, and whether
    /// GunWall can still remove its own filtering. The second half matters as
    /// much as the first: every safeguard here depends on that escape hatch
    /// working, so it is proved rather than assumed.
    /// </summary>
    private void CheckIntegrity_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!RequireEngine()) return;

            var report = _firewall.CheckIntegrity(repair: false);
            bool recovery = _firewall.VerifyRecoveryPath(out string recoveryDetail);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine(report.Expected == 0
                ? "No filters are currently installed, so there is nothing to verify."
                : report.Intact
                    ? $"All {report.Expected} filters are present in the kernel."
                    : $"{report.Missing} of {report.Expected} filters are MISSING - something outside "
                      + "GunWall removed them.");
            sb.AppendLine();
            sb.AppendLine(recovery
                ? $"Recovery path: working ({recoveryDetail})."
                : $"Recovery path: FAILED - {recoveryDetail}. GunWall may not be able to remove its "
                  + "own filtering; use Reset all filtering before relying on it.");
            sb.AppendLine();
            sb.AppendLine("Note: GunWall runs elevated as you, not as the system, so it cannot stop a "
                        + "program with administrator rights from deleting these filters. What the "
                        + "integrity watch does is notice when that happens and put them back.");

            Services.DiagnosticLog.Log(
                $"Manual integrity check: expected={report.Expected}, missing={report.Missing}, " +
                $"recovery={(recovery ? "ok" : "FAILED")} [{recoveryDetail}]");

            if (!report.Intact)
            {
                var fix = ThemedMessageBox.Show(sb + Environment.NewLine + "Re-apply the missing filters now?",
                    "Filter integrity", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (fix == MessageBoxResult.Yes)
                {
                    var repaired = _firewall.CheckIntegrity(repair: true);
                    ThemedMessageBox.Show(repaired.Detail, "Filter integrity",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return;
            }
            ThemedMessageBox.Show(sb.ToString(), "Filter integrity", MessageBoxButton.OK,
                recovery ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("CheckIntegrity", ex); ShowError(ex); }
    }

    /// <summary>Runs the WFP layer self-test and shows the results. Confirms
    /// which kernel layers this Windows build accepts, so an unsupported (or
    /// mis-specified) layer is visible rather than silently doing nothing.</summary>
    private void VerifyLayers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!RequireEngine()) return;
            var results = _firewall.VerifyKernelLayers();

            var panel = new StackPanel { Margin = new Thickness(18) };
            int ok = results.Count(r => r.Supported);
            panel.Children.Add(new TextBlock
            {
                Text = $"{ok} of {results.Count} kernel layers accepted",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)System.Windows.Application.Current.FindResource("TextPrimary"),
                Margin = new Thickness(0, 0, 0, 2)
            });
            panel.Children.Add(new TextBlock
            {
                Text = ok == results.Count
                    ? "Every filtering layer GunWall uses is available on this system. A test filter was added and immediately removed on each; nothing was changed."
                    : "Some layers were rejected by this build of Windows. Features relying on them will silently do nothing - the details are in the diagnostics log.",
                Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            foreach (var r in results)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
                var dot = new System.Windows.Shapes.Ellipse
                {
                    Width = 8, Height = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 9, 0),
                    // #30D158 and #FF453A are the valid and invalid CATEGORY
                    // colours. Supported/unsupported is a state, so it takes the
                    // state tokens.
                    Fill = (Brush)System.Windows.Application.Current.FindResource(
                        r.Supported ? "AllowText" : "BlockText")
                };
                DockPanel.SetDock(dot, Dock.Left);
                row.Children.Add(dot);
                var detail = new TextBlock
                {
                    Text = r.Detail,
                    FontSize = 11,
                    Foreground = (Brush)System.Windows.Application.Current.FindResource("TextSecondary"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 0, 0)
                };
                DockPanel.SetDock(detail, Dock.Right);
                row.Children.Add(detail);
                row.Children.Add(new TextBlock
                {
                    Text = r.Name,
                    Foreground = (Brush)System.Windows.Application.Current.FindResource("TextPrimary"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                panel.Children.Add(row);
            }

            var copyBtn = new Button { Content = "Copy results", Height = 30, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(0, 0, 8, 0) };
            var closeBtn = new Button { Content = "Close", Height = 30, Padding = new Thickness(20, 0, 20, 0) };
            if (TryFindResource("ActionButton") is Style ab) copyBtn.Style = ab;
            if (TryFindResource("PrimaryButton") is Style pb) closeBtn.Style = pb;
            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            btnRow.Children.Add(copyBtn);
            btnRow.Children.Add(closeBtn);
            panel.Children.Add(btnRow);

            var win = new Window
            {
                Title = "Kernel layer check - GunWall",
                Width = 560,
                SizeToContent = SizeToContent.Height,
                MaxHeight = 720,
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new ScrollViewer
                { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel }
            };
            win.SetResourceReference(BackgroundProperty, "BgPrimary");
            WindowTheme.Attach(win);
            UiZoom.Apply(win);
            copyBtn.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText($"GunWall kernel layer check: {ok}/{results.Count} accepted" +
                        Environment.NewLine +
                        string.Join(Environment.NewLine,
                            results.Select(r => $"{(r.Supported ? "OK  " : "FAIL")}  {r.Name}  -  {r.Detail}")));
                }
                catch { }
            };
            closeBtn.Click += (_, _) => win.Close();
            win.ShowDialog();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("VerifyLayers", ex); ShowError(ex); }
    }

    /// <summary>Error-log viewer: this session's captured exceptions, newest
    /// first, separate from the full mixed diagnostics.log on disk.</summary>
    private void ErrorLog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var box = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = (FontFamily)FindResource("MonoFont"),
                FontSize = 12,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12)
            };
            System.Windows.Automation.AutomationProperties.SetName(box, "Error log");
            box.SetResourceReference(BackgroundProperty, "BgCard");
            box.SetResourceReference(ForegroundProperty, "TextPrimary");

            void Fill()
            {
                var errors = Services.DiagnosticLog.RecentErrors();
                string header =
                    $"{Services.DiagnosticLog.DistinctErrorCount} distinct error(s), " +
                    $"{Services.DiagnosticLog.TotalErrorCount} total occurrence(s)." +
                    Environment.NewLine +
                    "Expected network-teardown faults: " + Services.DiagnosticLog.BenignFaultSummary() +
                    Environment.NewLine + new string('-', 78) + Environment.NewLine;
                box.Text = errors.Length == 0
                    ? header + "No errors recorded this session."
                    : header + string.Join(Environment.NewLine, errors);
            }
            Fill();

            var copyBtn = new Button { Content = "Copy all", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            var clearBtn = new Button { Content = "Clear", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            var refreshBtn = new Button { Content = "Refresh", Padding = new Thickness(14, 6, 14, 6) };
            foreach (var b in new[] { copyBtn, clearBtn, refreshBtn })
                if (TryFindResource("ActionButton") is Style st) b.Style = st;
            copyBtn.Click += (_, _) => { try { Clipboard.SetText(box.Text); } catch { } };
            clearBtn.Click += (_, _) => { Services.DiagnosticLog.ClearRecentErrors(); Fill(); };
            refreshBtn.Click += (_, _) => Fill();

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(12)
            };
            buttons.Children.Add(copyBtn);
            buttons.Children.Add(clearBtn);
            buttons.Children.Add(refreshBtn);

            var root = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            root.Children.Add(box);

            var win = new Window
            {
                Title = "Error log - GunWall",
                Width = 780,
                Height = 500,
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = root
            };
            win.SetResourceReference(BackgroundProperty, "BgPrimary");
            WindowTheme.Attach(win);
            UiZoom.Apply(win);
            win.ShowDialog();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ErrorLog", ex); ShowError(ex); }
    }

    // --------------------------------------- top bar throughput and metering
    /// <summary>Paints the two rate readouts in the top bar. The session totals
    /// the footer used to show are tooltips here: the rate is the number you
    /// glance at, the total is the one you go looking for, and the design's
    /// 54px bar has room for one line rather than two.</summary>
    private void UpdateThroughput(double downRate, double upRate)
    {
        try
        {
            // The top-bar rates were removed in 0.99.224; the Overview shows them.

            // Metering mode. Estimated numbers are a caveat on how a figure
            // should be read, so it is surfaced on Traffic, where the figures
            // are, and only when it is actually estimated. Carrying it on every
            // screen at all times made a permanent label out of an occasional
            // condition.
            bool measured = _etwMeter is { SessionActive: true } && !_etwDegraded;
            if (MeteringBanner != null)
                MeteringBanner.Visibility = measured ? Visibility.Collapsed : Visibility.Visible;
        }
        catch (Exception ex) { SampleStepError("throughput", ex); }
    }

    // ------------------------------------------ Phase 4: graph hover readout
    /// <summary>Maps a cursor x back through the train layout
    /// (x = (i - 1) * step) to a fine-series index and shows the
    /// values under the cursor. Overlay elements live outside GraphCanvas so
    /// the per-sample redraw never clears them.</summary>
    private void UpdateGraphHover()
    {
        if (GraphTooltip == null || GraphCursorLine == null || GraphCanvas == null) return;
        if (_graphHoverX is not double x || _graphStepX <= 0)
        {
            GraphTooltip.Visibility = Visibility.Collapsed;
            GraphCursorLine.Visibility = Visibility.Collapsed;
            return;
        }
        double w = GraphCanvas.ActualWidth, h = GraphCanvas.ActualHeight;
        if (w <= 1 || h <= 1) return;

        int n = GraphFinePoints;
        // Inverts SeriesPoints' mapping, x = (i - 1) * stepX, so it must change
        // whenever that does. It previously inverted the old formula and would
        // have reported the wrong sample under the cursor after the overhang
        // change - a silent error, since a plausible number would still appear.
        int i = (int)Math.Round(x / _graphStepX) + 1;
        i = Math.Clamp(i, 0, n - 1);
        double secondsAgo = (n - 1 - i) * 60.0 / (n - 1);

        GraphTooltipTime.Text = secondsAgo < 0.75 ? "now" : $"{secondsAgo:F0}s ago";
        GraphTooltipDown.Text = $"\u2193 {FormatRate(_gDown[i])}";
        GraphTooltipUp.Text = $"\u2191 {FormatRate(_gUp[i])}";

        GraphCursorLine.Height = Math.Max(1, h - GraphAxisBand);
        Canvas.SetLeft(GraphCursorLine, Math.Clamp(x, 0, w - 1));
        Canvas.SetTop(GraphCursorLine, 0);
        GraphCursorLine.Visibility = Visibility.Visible;

        GraphTooltip.Visibility = Visibility.Visible;
        GraphTooltip.UpdateLayout();
        double tipW = GraphTooltip.ActualWidth > 0 ? GraphTooltip.ActualWidth : 110;
        Canvas.SetLeft(GraphTooltip, x + 14 + tipW > w ? Math.Max(0, x - tipW - 14) : x + 14);
        Canvas.SetTop(GraphTooltip, 10);
    }

    private void GraphCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        _graphHoverX = e.GetPosition(GraphCanvas).X;
        UpdateGraphHover();
    }

    private void GraphCanvas_MouseLeave(object sender, MouseEventArgs e)
    {
        _graphHoverX = null;
        UpdateGraphHover();
    }

    // ================================================================ nav
    // ====================================================== command palette
    /// <summary>One thing the palette can do. Actions carry a delegate;
    /// destinations carry the nav button; applications carry neither and are
    /// resolved on activation.</summary>
    private sealed record PaletteHit(string Label, string Group, string Detail,
                                     Action? Run = null, RadioButton? Target = null);

    private List<PaletteHit> BuildPaletteIndex()
    {
        bool on = _firewall.StrictMode;
        bool ld = _firewall.LockdownEngaged;

        // Actions first, and stated as actions. Section 11: say what pressing it
        // does, not the abstraction.
        var hits = new List<PaletteHit>
        {
            new(on ? "Turn firewall off" : "Turn firewall on", "Actions", "Enter",
                () => EnableFirewall_Click(this, new RoutedEventArgs())),
            new(ld ? "Release lockdown" : "Engage lockdown", "Actions", "",
                () => LockdownButton_Click(this, new RoutedEventArgs())),
            new("Snooze filtering for 15 minutes", "Actions", "",
                () => Snooze_Click(new Button { Tag = "15" }, new RoutedEventArgs())),
            new("Scan the local network", "Actions", "",
                () => { NavNetwork.IsChecked = true; ScanNetwork_Click(this, new RoutedEventArgs()); }),
            new("Check for updates", "Actions", "",
                () => CheckUpdate_Click(this, new RoutedEventArgs())),
        };

        foreach (var (label, target) in new (string, RadioButton)[]
        {
            ("Overview", NavDashboard), ("Activity", NavActivity), ("Packet log", NavPackets), ("History", NavHistory),
            ("Connections", NavConnections), ("Traffic", NavTraffic), ("Alerts", NavAlerts),
            ("Applications", NavFirewall), ("Rules", NavRules), ("Security", NavSecurity),
            ("DNS resolver", NavDns), ("Windows services", NavServices),
            ("Network scan", NavNetwork), ("Settings", NavSettings),
        })
            hits.Add(new(label, "Go to", "", null, target));

        // Applications are searched by name and by path, because "where did that
        // come from" is as often a path question as a name one.
        foreach (var a in _apps.Take(400))
            hits.Add(new(a.Name, "Applications", a.ExecutablePath, () =>
            {
                NavFirewall.IsChecked = true;
                if (AppSearch != null) { AppSearch.Text = a.Name; SyncTableQueries(); }
            }));

        return hits;
    }

    /// <summary>Ctrl+K opens the palette, per the chip in the top bar. A shortcut
    /// printed on a control that does not respond to it is worse than none.</summary>
    private void Window_PreviewKeyDown_Search(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // UI size shortcuts (0.99.188). Both the main-keyboard and keypad keys;
        // Ctrl+= is accepted for "+" because on most layouts that is the same key.
        if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            var k = e.Key;
            if (k is System.Windows.Input.Key.OemPlus or System.Windows.Input.Key.Add)
            { StepUiZoom(+1); e.Handled = true; return; }
            if (k is System.Windows.Input.Key.OemMinus or System.Windows.Input.Key.Subtract)
            { StepUiZoom(-1); e.Handled = true; return; }
            if (k is System.Windows.Input.Key.D0 or System.Windows.Input.Key.NumPad0)
            { StepUiZoom(0); e.Handled = true; return; }
        }
        if (e.Key == System.Windows.Input.Key.K &&
            (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            OpenPalette(); e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Escape && Palette?.Visibility == Visibility.Visible)
        {
            ClosePalette(); e.Handled = true;
        }
    }

    private void SearchBox_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => OpenPalette();
    private void PaletteScrim_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => ClosePalette();

    private void OpenPalette()
    {
        if (Palette == null) return;
        Palette.Visibility = Visibility.Visible;
        PaletteInput.Text = "";
        FilterPalette("");
        PaletteInput.Focus();
    }

    private void ClosePalette()
    {
        if (Palette == null) return;
        Palette.Visibility = Visibility.Collapsed;
        PaletteInput.Text = "";
    }

    private void PaletteInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        string q = PaletteInput.Text ?? "";
        if (PaletteHint != null)
            PaletteHint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        FilterPalette(q.Trim());
    }

    private void FilterPalette(string q)
    {
        if (PaletteList == null) return;
        try
        {
            var hits = BuildPaletteIndex();
            if (q.Length > 0)
                hits = hits.Where(h =>
                    h.Label.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    h.Detail.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

            // Grouped through a view rather than by building headers as rows:
            // WPF skips group headers during keyboard navigation, which a
            // hand-built flat list would not.
            var view = new System.Windows.Data.ListCollectionView(hits);
            view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription("Group"));
            PaletteList.ItemsSource = view;
            if (hits.Count > 0) PaletteList.SelectedIndex = 0;
        }
        catch (Exception ex) { SampleStepError("palette", ex); }
    }

    private void PaletteInput_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (PaletteList == null) return;
        int n = PaletteList.Items.Count;
        switch (e.Key)
        {
            case System.Windows.Input.Key.Down when n > 0:
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex + 1) % n;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem); e.Handled = true; break;
            case System.Windows.Input.Key.Up when n > 0:
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex - 1 + n) % n;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem); e.Handled = true; break;
            case System.Windows.Input.Key.Enter:
                ActivatePaletteHit(); e.Handled = true; break;
            case System.Windows.Input.Key.Escape:
                ClosePalette(); e.Handled = true; break;
        }
    }

    private void PaletteList_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => ActivatePaletteHit();

    private void ActivatePaletteHit()
    {
        if (PaletteList?.SelectedItem is not PaletteHit hit) return;
        // Closed BEFORE running: several of these open a dialog or change the
        // posture, and a palette still sitting over the result would have to be
        // dismissed afterwards to see what happened.
        ClosePalette();
        if (hit.Target != null) hit.Target.IsChecked = true;
        else hit.Run?.Invoke();
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PanelDashboard == null) return; // during init
        string tag = (string)((RadioButton)sender).Tag;
        // Timed with the layout pass that follows (0.99.241): showing a page builds
        // it, and the 649 and 1670 ms freezes on the Applications page were outside
        // every timed method.
        using var _perf = PerfMonitor.Measure("Nav_Checked");
        PerfMonitor.Moment("page " + tag);
        _pagesShown.Add(tag);   // laid out now: not warmed ahead (0.99.244)
        long shown = Stopwatch.GetTimestamp();
        // And by page (0.99.245): the totals said page switches cost 53 ms on average,
        // not which pages.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
            new Action(() => { PerfMonitor.Record("Nav_Checked+layout", shown); PerfMonitor.Record("Open " + tag, shown); }));
        PanelDashboard.Visibility = tag == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
        UpdateGraphFrameHook();
        PanelFirewall.Visibility = tag == "Firewall" ? Visibility.Visible : Visibility.Collapsed;
        PanelConnections.Visibility = tag == "Connections" ? Visibility.Visible : Visibility.Collapsed;
        PanelTraffic.Visibility = tag == "Traffic" ? Visibility.Visible : Visibility.Collapsed;
        UpdateTrafficMapActive();
        PanelDns.Visibility = tag == "Dns" ? Visibility.Visible : Visibility.Collapsed;
        _dnsVisible = tag == "Dns";
        PanelAlerts.Visibility = tag == "Alerts" ? Visibility.Visible : Visibility.Collapsed;
        _alertsVisible = tag == "Alerts";
        if (_alertsVisible) { _unreadNotifications = 0; RefreshAlertsBadge(); }
        PanelServices.Visibility = tag == "Services" ? Visibility.Visible : Visibility.Collapsed;
        PanelNetwork.Visibility = tag == "Network" ? Visibility.Visible : Visibility.Collapsed;
        PanelPackets.Visibility = tag == "Packets" ? Visibility.Visible : Visibility.Collapsed;
        PanelHistory.Visibility = tag == "History" ? Visibility.Visible : Visibility.Collapsed;
        PanelRules.Visibility = tag == "Rules" ? Visibility.Visible : Visibility.Collapsed;
        PanelSecurity.Visibility = tag == "Security" ? Visibility.Visible : Visibility.Collapsed;
        PanelActivity.Visibility = tag == "Activity" ? Visibility.Visible : Visibility.Collapsed;
        PanelSettings.Visibility = tag == "Settings" ? Visibility.Visible : Visibility.Collapsed;

        // Populate immediately on switch instead of waiting for the next tick.
        if (tag == "Dashboard") RefreshDashboardStats();
        if (tag == "Firewall") RebuildAppsList();
        if (tag == "Connections") RebuildConnList();
        if (tag == "Traffic") RefreshTraffic();
        if (tag == "History") LoadHistory();
        if (tag == "Network") ShowDevices();
        if (tag == "Dns") UpdateDnsUi();
        // Written once at startup, before the GeoIP tables finish loading in the
        // background, so it said "not downloaded yet" beside a loaded database
        // for the whole session. Re-read whenever the page is opened.
        if (tag == "Security" && GeoSourceStatus != null) GeoSourceStatus.Text = GeoSourceSummary();
        // Same reason for Settings: its database lines describe loads that finish in
        // the background after the window is built.
        if (tag == "Settings") { try { RefreshAdditionalDataUi(); } catch { } }
        if (tag == "Settings") UpdateHealthCard();
        if (tag == "Rules") RefreshRulesList();
        if (tag == "Services" && _services.Count == 0) LoadServices();
        // The system rule library shares the Rules page now, so it has to be
        // built when that page opens - it was previously built only for a tab
        // that no longer exists, which would have left it permanently empty.
        if (tag == "Rules") BuildSystemRulesUi();
        if (tag == "Security") { BuildBlocklistCatUi(); RefreshDnsCombo(); ShowSecurityFine(false); SaySecurity(""); }
        if (tag is "Security" or "Dashboard") RefreshSecurityCheck();
        if (tag == "Security") LoadNetworks();
        if (tag == "Settings") { RefreshProfilesCombo(); RefreshProfileCombo(); RefreshBackupsCombo(); RefreshWinFwStatus(); }

        if (tag == "Dashboard") RedrawGraph();
        AnimatePanelIn(tag); // choreographed entrance: fade + rise (or fall, moving up the list), 200ms
    }

    /// <summary>The sidebar's order, for which way a page arrives (0.99.241): from
    /// below when moving down the list, from above when moving up.</summary>
    private static readonly string[] NavOrder =
        { "Dashboard", "Activity", "Packets", "History", "Connections", "Traffic", "Alerts", "Firewall",
          "Rules", "Security", "Dns", "Services", "Network", "Settings" };
    private int _navIndex = -1;

    /// <summary>Panel-switch motion: the content host fades in and slides 30 px into
    /// place - up from below, or down from above when moving up the sidebar (0.99.241).
    /// Small and fast (~200ms) so it reads as polish, never as delay; none at all with
    /// Windows' animation effects off; failures are swallowed so navigation can never break.</summary>
    private void AnimatePanelIn(string? tag = null)
    {
        try
        {
            if (PanelHost == null || PanelHostShift == null) return;
            int index = tag == null ? -1 : Array.IndexOf(NavOrder, tag);
            bool up = index >= 0 && _navIndex >= 0 && index < _navIndex;
            if (index >= 0) _navIndex = index;
            // Windows' "Animation effects" off: the page simply appears (0.99.241).
            if (!Animations)
            {
                _slideGen++;   // a slide still waiting for its layout pass does not start
                PanelHost.CacheMode = null;
                PanelHost.BeginAnimation(OpacityProperty, null);
                PanelHostShift.BeginAnimation(TranslateTransform.YProperty, null);
                PanelHost.Opacity = 1;
                PanelHostShift.Y = 0;
                return;
            }

            // The library's FadeInWithSlide, matched exactly: translate from 30
            // with DecelerationRatio 0.7, opacity 0 to 1, one duration for both.
            // A deceleration ratio is not an easing function - it front-loads
            // the movement so content arrives and settles, where an ease-out
            // distributes it evenly and reads as a slower slide. This used 12
            // pixels with a cubic ease, which is why the motion felt unlike the
            // rest of the Fluent surface.
            //
            // 0.99.244: the start pose is set now and the slide begins after the
            // page's layout pass. Started here, its clock ran during the layout (up
            // to 180 ms on a first visit), so its first drawn frame was already most
            // of the way through - a jump instead of a slide.
            double slideFrom = up ? -30.0 : 30.0;
            PanelHost.BeginAnimation(OpacityProperty, null);
            PanelHostShift.BeginAnimation(TranslateTransform.YProperty, null);
            PanelHost.Opacity = 0;
            PanelHostShift.Y = slideFrom;
            int gen = ++_slideGen;
            bool live = tag is "Traffic" or "Dashboard";
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
                new Action(() => StartSlide(gen, slideFrom, live)));
        }
        catch
        {
            // Motion is cosmetic - never let it break navigation, or leave a page
            // in its invisible start pose.
            try { PanelHost.Opacity = 1; PanelHostShift.Y = 0; } catch { }
        }
    }

    private int _slideGen;

    /// <summary>The page's slide, begun once it is laid out. While it moves, the page
    /// is drawn once into a bitmap and the bitmap moved and faded (0.99.244): fading a
    /// whole page otherwise re-renders all of it through a layer on every frame. Not
    /// for pages that change every frame themselves (the Traffic map, the live graph),
    /// where the bitmap would be redrawn every frame anyway.</summary>
    private void StartSlide(int gen, double slideFrom, bool live)
    {
        if (gen != _slideGen) return;   // a later page switch owns the slide
        try
        {
            var span = TimeSpan.FromMilliseconds(200);
            if (!live)
            {
                double dpi = 1;
                try { dpi = VisualTreeHelper.GetDpi(PanelHost).DpiScaleX; } catch { }
                PanelHost.CacheMode = new BitmapCache(dpi > 0 ? dpi : 1) { SnapsToDevicePixels = true };
            }
            var fade = new System.Windows.Media.Animation.DoubleAnimation(0.0, 1.0, span) { DecelerationRatio = 0.7 };
            var rise = new System.Windows.Media.Animation.DoubleAnimation(slideFrom, 0.0, span) { DecelerationRatio = 0.7 };
            rise.Completed += (_, _) =>
            {
                if (gen != _slideGen) return;
                // Settled: plain values again, and the page drawn live, not as a bitmap.
                PanelHost.CacheMode = null;
                PanelHost.BeginAnimation(OpacityProperty, null);
                PanelHostShift.BeginAnimation(TranslateTransform.YProperty, null);
                PanelHost.Opacity = 1;
                PanelHostShift.Y = 0;
            };
            PanelHost.BeginAnimation(OpacityProperty, fade);
            PanelHostShift.BeginAnimation(TranslateTransform.YProperty, rise);
        }
        catch
        {
            PanelHost.CacheMode = null;
            PanelHost.Opacity = 1;
            PanelHostShift.Y = 0;
        }
    }

    // ================================================================ actions
    private void ToggleApp_Click(object sender, RoutedEventArgs e)
    {
        // Logged before anything can return: whether the click arrived at all is
        // the first question for "the button did nothing" (0.99.176).
        var clicked = ((Button)sender).DataContext as AppInfo;
        Services.DiagnosticLog.Log($"Apps list: action clicked for {clicked?.Name ?? "(no row)"} "
            + $"(shown as {clicked?.Status.ToString() ?? "?"}, filter '{_appFilter}', "
            + $"row current: {(clicked != null && _apps.Contains(clicked))}).");
        if (!RequireEngine()) return;
        if (clicked is not AppInfo app) return;

        string path = app.ExecutablePath;
        if (_appActionsPending.Contains(path)) return;     // a second click while the first applies
        if (app.OutsideHours) { ShowHours(app); return; }  // what its button says then
        bool block = _firewall.EffectiveStatus(path) != AppStatus.Blocked;
        if (block && !BlockAnyway(app.Name, path)) return;

        // The row shows the result at once and the work follows (0.99.179). The
        // first Block or Allow of a program hashes its file for the rule, which
        // took 140-170 ms on the UI thread in the 0.99.178 bundle - long enough
        // that the click visibly hung before the row changed. Queued below render
        // priority, the new status is drawn first. If the work fails, the rebuild
        // in finally puts back whatever is actually true.
        _appActionsPending.Add(path);
        app.Status = block ? AppStatus.Blocked : AppStatus.Allowed;
        FlashRow(app, newRow: false);
        string name = app.Name;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(async () =>
        {
            try
            {
                // Read before the change, after the row has redrawn (0.99.241).
                IReadOnlyList<DecisionSnapshot>? before = null;
                await OffWindow(() =>
                {
                    before = CaptureForUndo(new[] { (path, name) });
                    if (block) _firewall.BlockApp(path, name);
                    else       _firewall.AllowApp(path, name);
                });
                Decided(app.Name, path, block ? "blocked" : "allowed", before);
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
            finally
            {
                _appActionsPending.Remove(path);
                RebuildAppsList();
                Services.DiagnosticLog.Log($"Apps list: {app.Name} is now {_firewall.EffectiveStatus(path)}.");
            }
        }));
    }

    /// <summary>Paths whose Block or Allow has been shown but not yet applied.
    /// Compared without case, as Windows paths are.</summary>
    private readonly HashSet<string> _appActionsPending = new(StringComparer.OrdinalIgnoreCase);

    // ------------------------------------------- the right-click menu, built ahead (0.99.242)
    // 0.99.241's diagnostics named the Applications page's freezes: "UI froze for 1721
    // ms on Firewall ... Around: context menu" and 460 ms in the next session - the
    // first right-click of each session. AppsContextMenu_Opened itself is timed and
    // fast; the cost is WPF building the menu's 18 items and their templates the first
    // time it opens. Built here instead, once, when the app has been idle a few
    // seconds after start-up - timed, so the next bundle says what it costs.
    private bool _menusWarm;

    private void WarmMenusSoon()
    {
        var t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle)
        // 2.5 s (0.99.244): at 8 s the 0.99.243 bundle's first right-click, 6 s after
        // start-up, still came first - "UI froze for 535 ms ... Around: context menu".
        { Interval = TimeSpan.FromSeconds(2.5) };
        t.Tick += (_, _) => { t.Stop(); WarmMenus(); };
        t.Start();
    }

    private void WarmMenus()
    {
        if (_menusWarm) return;
        _menusWarm = true;
        using var _perf = PerfMonitor.Measure("WarmMenus");
        var menu = AppsList?.ContextMenu;
        if (menu == null || menu.IsOpen) return;
        try
        {
            menu.ApplyTemplate();
            menu.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
            // Submenus too (0.99.244, Mahabub: "bit laggy when menu hopping starts" -
            // moving onto Allow for or Block traffic built them the first time).
            foreach (var item in menu.Items.OfType<MenuItem>())
            {
                item.ApplyTemplate();
                foreach (var sub in item.Items.OfType<MenuItem>()) sub.ApplyTemplate();
            }
            WarmPopupWindow();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("WarmMenus", ex); }
    }

    /// <summary>A menu opens in a window of its own; the first such window of a
    /// session pays for setting up transparent popup windows. Paid here, at idle, by
    /// a one-pixel transparent popup that takes no clicks and closes at once.</summary>
    private void WarmPopupWindow()
    {
        var warm = new System.Windows.Controls.Primitives.Popup
        {
            AllowsTransparency = true,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute,
            HorizontalOffset = -10000, VerticalOffset = -10000,
            StaysOpen = true, Focusable = false, IsHitTestVisible = false,
            Child = new Border { Width = 1, Height = 1, Opacity = 0, IsHitTestVisible = false },
        };
        warm.IsOpen = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
            new Action(() => { try { warm.IsOpen = false; } catch { } }));
    }

    // ------------------------------------------- pages built ahead (0.99.244)
    // Mahabub (0.99.243 tests): page hopping lags when it starts. The 0.99.243 bundle:
    // "Nav_Checked+layout 8x avg 56.4 max 179 ms" - the first visit to a page builds
    // and lays it out (templates, lists, the Traffic map's layers) inside the click.
    // Each page is laid out once ahead instead, one at a time while the app is idle
    // and on screen: made Hidden (measured and arranged, not drawn, takes no input)
    // for one layout pass, then Collapsed again. The pages share one grid cell of a
    // fixed size, so a page being laid out cannot move the one showing.
    // Packets fourth (0.99.245): the 0.99.244 bundle's slow first visit was Packets.
    private static readonly string[] WarmOrder =
        { "Firewall", "Traffic", "Connections", "Packets", "Activity", "Settings", "Rules",
          "Security", "Alerts", "Dns", "Services", "Network", "History", "Dashboard" };
    private readonly HashSet<string> _pagesShown = new(StringComparer.Ordinal);
    private int _warmIndex;
    private System.Windows.Threading.DispatcherTimer? _warmTimer;

    private void WarmPagesSoon()
    {
        _warmTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle)
        // From 2 s, one page every 0.5 s (0.99.245; was 4 s and 0.7 s): every page is
        // ready about 8 s after start-up, the most used in the first 4. A click in the
        // first 2 s still lays its page out then. Idle priority keeps the warm-up
        // behind anything the user does.
        { Interval = TimeSpan.FromSeconds(2) };
        _warmTimer.Tick += (_, _) => WarmNextPage();
        _warmTimer.Start();
    }

    private FrameworkElement? PageFor(string tag) => tag switch
    {
        "Dashboard" => PanelDashboard, "Firewall" => PanelFirewall, "Connections" => PanelConnections,
        "Traffic" => PanelTraffic, "Dns" => PanelDns, "Alerts" => PanelAlerts, "Packets" => PanelPackets,
        "Rules" => PanelRules, "Services" => PanelServices, "Network" => PanelNetwork,
        "History" => PanelHistory, "Security" => PanelSecurity, "Activity" => PanelActivity, "Settings" => PanelSettings,
        _ => null,
    };

    private void WarmNextPage()
    {
        if (_warmTimer == null) return;
        _warmTimer.Interval = TimeSpan.FromMilliseconds(500);
        // Only while the window is on screen (a hidden window is not laid out) and
        // the map is still (a layout pass is a hitch in its motion).
        // Not while off screen: stopped, and started again when the window returns.
        if (!OnScreen) { _warmTimer.Stop(); return; }
        if (TrafficMapView?.Active == true) { _warmTimer.Interval = TimeSpan.FromSeconds(3); return; }
        while (_warmIndex < WarmOrder.Length)
        {
            string tag = WarmOrder[_warmIndex++];
            var page = PageFor(tag);
            if (page == null || _pagesShown.Contains(tag) || page.Visibility != Visibility.Collapsed) continue;
            using var _perf = PerfMonitor.Measure("WarmNextPage");
            long started = Stopwatch.GetTimestamp();
            page.Visibility = Visibility.Hidden;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                // Only if still being warmed: a click may have shown it meanwhile.
                if (page.Visibility == Visibility.Hidden) page.Visibility = Visibility.Collapsed;
                PerfMonitor.Record("WarmNextPage+layout", started);
                PerfMonitor.Record("Warm " + tag, started);   // by page (0.99.245)
            }));
            _pagesShown.Add(tag);
            return;
        }
        _warmTimer.Stop();
        _warmTimer = null;
    }

    // ------------------------------------------- selection, folders (0.99.241)
    private void AllowSelected_Click(object sender, RoutedEventArgs e) => DecideSelected(block: false, temp: null);
    private void BlockSelected_Click(object sender, RoutedEventArgs e) => DecideSelected(block: true, temp: null);

    private void AllowSelectedFor_Click(object sender, RoutedEventArgs e) =>
        DecideSelected(block: false, temp: ((sender as FrameworkElement)?.Tag as string) switch
        {
            "hour" => TemporaryAllow.OneHour,
            "close" => TemporaryAllow.UntilClosed,
            _ => TemporaryAllow.UntilRestart,
        });

    /// <summary>Allow, Allow for or Block on every selected row (0.99.241, Mahabub
    /// 2026-11-17: bulk actions). One Undo puts them all back.</summary>
    private async void DecideSelected(bool block, TemporaryAllow? temp)
    {
        if (!RequireEngine()) return;
        var apps = AppsList.SelectedItems.OfType<AppInfo>().Where(a => !_appActionsPending.Contains(a.ExecutablePath)).ToList();
        if (apps.Count == 0) return;
        if (block)
        {
            var careful = apps.Where(a => SharedRuntimes.IsWebView2(a.ExecutablePath) || FirewallManager.IsCriticalProcess(a.ExecutablePath)).ToList();
            if (careful.Count > 0)
            {
                string names = string.Join(", ", careful.Select(a => a.Name).Take(5));
                string text = $"{names} {(careful.Count == 1 ? "is" : "are")} shared by Windows or by many apps. Blocking "
                            + (careful.Count == 1 ? "it" : "them") + " can break networking, updates, sign-in, or every app built on Microsoft Edge WebView2."
                            + $"\n\nBlock {(apps.Count == 1 ? apps[0].Name : $"all {apps.Count}")} anyway?";
                if (ThemedMessageBox.Show(text, "Caution: shared programs", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
            }
        }
        // Shown at once, like one row's button; the rebuild below shows what is true.
        var chosen = apps.Select(a => (Path: a.ExecutablePath, a.Name)).ToList();
        foreach (var a in apps)
        {
            _appActionsPending.Add(a.ExecutablePath);
            a.Status = block ? AppStatus.Blocked : AppStatus.Allowed;
        }
        IReadOnlyList<DecisionSnapshot>? before = null;
        int done = 0;
        await OffWindow(() =>
        {
            using var _perf = PerfMonitor.Measure("DecideSelected");
            before = CaptureForUndo(chosen);
            foreach (var (path, name) in chosen)
            {
                try
                {
                    if (block) _firewall.BlockApp(path, name);
                    else if (temp is TemporaryAllow kind) _firewall.AllowAppFor(path, name, kind);
                    else _firewall.AllowApp(path, name);
                    done++;
                }
                catch (Exception ex) { Services.DiagnosticLog.LogException("DecideSelected", ex); }
            }
        });
        foreach (var (path, _) in chosen) _appActionsPending.Remove(path);
        string what = block ? "blocked" : AllowedWords(temp);
        Services.DiagnosticLog.Log($"Applications: {done} of {apps.Count} selected application(s) {what}.");
        if (done > 0)
            Decided(apps.Count == 1 ? apps[0].Name : $"{apps.Count} programs", apps.Count == 1 ? apps[0].ExecutablePath : "", what, before);
        RebuildAppsList();
    }

    /// <summary>"Allow ▾" on the toolbar: programs, a folder, and the folders allowed
    /// now - pressing one stops allowing it. Built as it opens.</summary>
    private void AllowMenu_Click(object sender, RoutedEventArgs e)
    {
        if (AllowMenu == null || AllowMenuButton == null) return;
        AllowMenu.Items.Clear();
        var programs = new MenuItem { Header = "Programs...", ToolTip = "Choose one or more programs to allow before they ever ask." };
        programs.Click += BrowseAllow_Click;
        var folder = new MenuItem { Header = "Every program in a folder...", ToolTip = "A game library or a launcher's folder: its programs connect without asking, including ones added later." };
        folder.Click += AllowFolder_Click;
        AllowMenu.Items.Add(programs);
        AllowMenu.Items.Add(folder);
        IReadOnlyList<string> folders;
        try { folders = _firewall.AllowedFolders; } catch { folders = Array.Empty<string>(); }
        if (folders.Count > 0)
        {
            AllowMenu.Items.Add(new Separator());
            AllowMenu.Items.Add(new MenuItem { Header = "Allowed folders - choose one to stop allowing it", IsEnabled = false });
            foreach (var f in folders)
            {
                // Underscores doubled: a single one would mark an access key and vanish.
                var mi = new MenuItem { Header = f.Replace("_", "__"), Tag = f, ToolTip = $"Stop allowing every program in {f}" };
                mi.Click += StopAllowingFolder_Click;
                AllowMenu.Items.Add(mi);
            }
        }
        AllowMenu.PlacementTarget = AllowMenuButton;
        AllowMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        AllowMenu.IsOpen = true;
    }

    private void AllowFolder_Click(object sender, RoutedEventArgs e) => AllowFolderFlow(null);

    /// <summary>Right-click a program: allow its folder, starting the folder picker there
    /// so a parent - "Kaspersky Lab" rather than its cache - is one click up.</summary>
    private void AllowFolderOf_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not AppInfo app) return;
        string? dir = null;
        try { dir = System.IO.Path.GetDirectoryName(app.ExecutablePath); } catch { }
        AllowFolderFlow(dir);
    }

    /// <summary>"Allow a folder" (0.99.241, Mahabub 2026-11-17: Q1 = A): every program
    /// in it, and in the folders inside it, connects without asking. Folders anyone
    /// can write to are refused (FolderAllows.Refusal); the engine checks again.</summary>
    private async void AllowFolderFlow(string? start)
    {
        if (!RequireEngine()) return;
        var dlg = new OpenFolderDialog { Title = "Choose a folder - every program in it will be allowed" };
        try { if (!string.IsNullOrEmpty(start) && System.IO.Directory.Exists(start)) dlg.InitialDirectory = start; } catch { }
        if (dlg.ShowDialog(this) != true) return;
        string folder = FolderAllows.Normalize(dlg.FolderName);
        if (FolderAllows.Refusal(folder) is string why)
        {
            // Logged (0.99.242): 0.99.241's test bundle could not tell a refusal from
            // a folder picker that was closed.
            Services.DiagnosticLog.Log($"Folder not allowed (refused): {folder} - {why}");
            ThemedMessageBox.Show(why, "Choose a different folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        string? cover;
        try { cover = _firewall.AllowedFolders.FirstOrDefault(x => string.Equals(x, folder, StringComparison.OrdinalIgnoreCase) || FolderAllows.Contains(x, folder)); }
        catch { cover = null; }
        if (cover != null)
        {
            ThemedMessageBox.Show(string.Equals(cover, folder, StringComparison.OrdinalIgnoreCase)
                    ? $"{folder} is already allowed."
                    : $"{folder} is already allowed: it is inside {cover}.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        string caution = FolderAllows.Caution(folder) is string c ? "\n\nCaution: " + c : "";
        string text = $"Allow every program in {folder}?\n\n"
                    + "Programs in it, and in the folders inside it, will connect without asking - including programs added there later. "
                    + "A program you blocked stays blocked." + caution;
        if (ThemedMessageBox.Show(text, "Allow a folder", MessageBoxButton.YesNo,
                caution.Length > 0 ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            Services.DiagnosticLog.Log($"Folder not allowed (answered No): {folder}");
            return;
        }
        try
        {
            int now = 0;
            await OffWindow(() => now = _firewall.AddAllowedFolder(folder));
            Services.DiagnosticLog.Log($"Folder allowed from the Applications page: {folder} ({now} program(s) allowed now).");
            RebuildAppsList();
            if (!_firewall.StrictMode)
                ThemedMessageBox.Show("Protection is off, so nothing is being blocked yet. The folder is saved and takes effect when protection is on.",
                                      "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            else
                ToastWindow.Show("Folder allowed", now > 0
                    ? $"{folder} - {now} program(s) already seen there are allowed now."
                    : $"{folder} - its programs connect without asking.");
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void StopAllowingFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string folder }) return;
        if (!RequireEngine()) return;
        if (ThemedMessageBox.Show($"Stop allowing every program in {folder}?\n\n"
                + "Programs it allowed are asked about again the next time they connect. "
                + "Programs you allowed or blocked yourself keep their rules.",
                "Stop allowing a folder", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            int n = 0;
            await OffWindow(() => n = _firewall.RemoveAllowedFolder(folder));
            Services.DiagnosticLog.Log($"Folder no longer allowed (Applications page): {folder} ({Math.Max(n, 0)} rule(s) removed).");
            RebuildAppsList();
            ToastWindow.Show("Folder no longer allowed", n > 0 ? $"{n} program(s) it allowed will ask again." : folder);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>Opens the Applications page with one program selected - from the
    /// tray's Recent list (0.99.241). Clears a search or chip that would hide it.</summary>
    private void RevealApp(string exePath)
    {
        OpenAt("Firewall");
        if (string.IsNullOrEmpty(exePath)) return;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
        {
            try
            {
                if (ChipAll != null && ChipAll.IsChecked != true) ChipAll.IsChecked = true;
                if (AppSearch != null && AppSearch.Text.Length > 0) AppSearch.Text = "";
                RebuildAppsList();
                var row = _apps.FirstOrDefault(a => string.Equals(a.ExecutablePath, exePath, StringComparison.OrdinalIgnoreCase));
                if (row == null) return;
                AppsList.SelectedItem = row;
                AppsList.ScrollIntoView(row);
                FlashRow(row, newRow: true);
            }
            catch (Exception ex) { Services.DiagnosticLog.LogException("RevealApp", ex); }
        }));
    }

    private async void BrowseBlock_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        var dlg = new OpenFileDialog
        {
            Title = "Select an application to block",
            Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            string file = dlg.FileName;
            IReadOnlyList<DecisionSnapshot>? before = null;
            await OffWindow(() =>
            {
                before = CaptureForUndo(new[] { (file, name) });
                _firewall.BlockApp(file, name);
            });
            Decided(name, dlg.FileName, "blocked", before);
            RebuildAppsList();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    /// <summary>"Allow an app" (0.99.239): programs chosen ahead of time connect without
    /// ever asking - a launcher and its games, so nobody has to leave a game to answer
    /// a popup. Several files can be chosen at once.</summary>
    private async void BrowseAllow_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        var dlg = new OpenFileDialog
        {
            Title = "Select the applications to allow",
            Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            int done = 0;
            var chosen = dlg.FileNames.Select(f => (f, System.IO.Path.GetFileNameWithoutExtension(f))).ToList();
            IReadOnlyList<DecisionSnapshot>? before = null;
            await OffWindow(() =>
            {
                before = CaptureForUndo(chosen);
                foreach (var (file, name) in chosen)
                {
                    _firewall.AllowApp(file, name);
                    Services.DiagnosticLog.Log($"Allowed ahead of time: {System.IO.Path.GetFileName(file)}.");
                    done++;
                }
            });
            if (done > 0 && _firewall.StrictMode)
                Decided(done == 1 ? chosen[0].Item2 : $"{done} programs", done == 1 ? chosen[0].f : "", "allowed", before);
            RebuildAppsList();
            if (!_firewall.StrictMode && done > 0)
                ThemedMessageBox.Show("Protection is off, so nothing is being blocked and there is no rule to add yet. "
                                    + "Turn protection on and allow the programs again.",
                                      "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>"Remove from list (ask again)" (0.99.239), for every selected row: the
    /// rule and everything kept for the program go, and it is asked about the next
    /// time it connects. Asked first - in Zero Trust a forgotten program is blocked
    /// until it is answered again.</summary>
    private async void ForgetApps_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        var apps = AppsList.SelectedItems.OfType<AppInfo>().ToList();
        if (apps.Count == 0) return;
        bool critical = apps.Any(a => FirewallManager.IsCriticalProcess(a.ExecutablePath));
        string what = apps.Count == 1 ? apps[0].Name : $"{apps.Count} applications";
        string text = $"Remove {what} from the list?\n\n"
                    + "GunWall forgets the rule, timed and scope blocks, access rules and note. "
                    + (_firewall.StrictMode ? "The program is blocked until it next connects and you answer its popup again."
                                            : "It is asked about again the next time it connects with protection on.")
                    + (critical ? "\n\nCaution: this includes a Windows system process. Until you allow it again, parts of Windows may lose their connection." : "");
        if (ThemedMessageBox.Show(text, critical ? "Caution: system process" : "Remove from list",
                                  MessageBoxButton.YesNo, critical ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            var chosen = apps.Select(a => (Path: a.ExecutablePath, a.Name)).ToList();
            IReadOnlyList<DecisionSnapshot>? before = null;
            int n = 0;
            await OffWindow(() =>
            {
                before = CaptureForUndo(chosen);
                foreach (var (path, _) in chosen)
                    if (_firewall.ForgetApp(path)) n++;
            });
            Services.DiagnosticLog.Log($"Applications: {n} of {apps.Count} selected application(s) removed from the list.");
            // Undo puts the Allow or Block back; notes, scopes and timed blocks are gone.
            if (n > 0) Decided(what, apps.Count == 1 ? apps[0].ExecutablePath : "", "removed from the list",
                               before?.Where(b => b.HadRule).ToList());
            RebuildAppsList();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void AppsList_ForgetKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Delete || AppsList.SelectedItems.Count == 0) return;
        e.Handled = true;
        ForgetApps_Click(sender, new RoutedEventArgs());
    }

    private void RefreshApps_Click(object sender, RoutedEventArgs e) => RebuildAppsList();

    private async void MuteApp_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not AppInfo app) return;
        try { await OffWindow(() => _firewall.SetSilent(app.ExecutablePath, app.Name, true)); RebuildAppsList(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void UnmuteApp_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not AppInfo app) return;
        try { await OffWindow(() => _firewall.SetSilent(app.ExecutablePath, app.Name, false)); RebuildAppsList(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        var app = AppsList.SelectedItem as AppInfo;
        Services.DiagnosticLog.Log($"CopyPath_Click fired; path='{app?.ExecutablePath ?? "<null>"}'");
        if (app == null || string.IsNullOrEmpty(app.ExecutablePath)) return;
        try
        {
            Clipboard.SetDataObject(app.ExecutablePath, true); // more robust than SetText
            ThemedMessageBox.Show($"Copied to clipboard:\n{app.ExecutablePath}",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("CopyPath", ex); ShowError(ex); }
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        var app = AppsList.SelectedItem as AppInfo;
        Services.DiagnosticLog.Log($"OpenLocation_Click fired; path='{app?.ExecutablePath ?? "<null>"}'");
        if (app == null || string.IsNullOrEmpty(app.ExecutablePath)) return;
        if (!System.IO.File.Exists(app.ExecutablePath))
        {
            ThemedMessageBox.Show($"The file no longer exists at:\n{app.ExecutablePath}",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!Services.ShellHelper.RevealInExplorer(app.ExecutablePath))
            ThemedMessageBox.Show($"Could not open the location in Explorer.\nThe file is at:\n{app.ExecutablePath}",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>Selects the row under the cursor on right-click, so context-menu
    /// actions (which read SelectedItem) operate on the row you clicked. WPF does
    /// not select on right-click by default. Handled at the ListView level and
    /// walking up to the row container, which is more reliable than a per-item
    /// EventSetter.</summary>
    private void Row_RightClickSelect(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var item = FindAncestor<System.Windows.Controls.ListViewItem>(e.OriginalSource as DependencyObject);
        if (item != null)
        {
            // A right-click on a row OUTSIDE the selection starts a new one (0.99.239).
            // It used to add the row to whatever was selected, which did not matter
            // while every menu command acted on one row; "Remove from list" acts on
            // them all, and must not take rows nobody is looking at.
            if (!item.IsSelected && sender is System.Windows.Controls.ListView list
                && list.SelectionMode != System.Windows.Controls.SelectionMode.Single)
                list.SelectedItems.Clear();
            item.IsSelected = true;
            item.Focus();
        }
    }

    /// <summary>Walks up the visual (and, for text, logical) tree to the first
    /// ancestor of type T.</summary>
    private static T? FindAncestor<T>(DependencyObject? start) where T : DependencyObject
    {
        DependencyObject? d = start;
        while (d != null)
        {
            if (d is T match) return match;
            DependencyObject? parent =
                d is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                    ? System.Windows.Media.VisualTreeHelper.GetParent(d)
                    : null;
            parent ??= System.Windows.LogicalTreeHelper.GetParent(d);
            d = parent;
        }
        return null;
    }

    private async void Properties_Click(object sender, RoutedEventArgs e)
    {
        var app = AppsList.SelectedItem as AppInfo;
        Services.DiagnosticLog.Log($"Properties_Click fired; path='{app?.ExecutablePath ?? "<null>"}'");
        if (app == null) return;
        try
        {
            Services.DiagnosticLog.Log("Properties: creating window...");
            var win = new AppPropertiesWindow(app, _firewall) { Owner = this };
            Services.DiagnosticLog.Log("Properties: showing dialog...");
            bool? changed = win.ShowDialog();
            Services.DiagnosticLog.Log($"Properties: dialog closed (result={changed}).");
            if (win.BlockIt is bool block)   // Allow or Block was pressed in the dialog
            {
                if (block) await PromptBlock(app.ExecutablePath, app.Name);
                else await PromptAllow(app.ExecutablePath, app.Name, null);
            }
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("Properties", ex); ShowError(ex); }
    }

    /// <summary>Opens the Clean up menu under its button (0.99.240).</summary>
    private void CleanUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.ContextMenu is not ContextMenu menu) return;
        menu.PlacementTarget = b;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void PurgeUnused_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            int removed = _firewall.PurgeUnusedApps();
            RebuildAppsList();
            ThemedMessageBox.Show(
                removed == 0 ? "No unused apps to remove." : $"Removed {removed} unused app(s).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void PurgeExpiredTimers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            int purged = _firewall.PurgeExpiredTimers();
            RebuildAppsList();
            ThemedMessageBox.Show(
                purged == 0 ? "No expired timed blocks to clear." : $"Cleared {purged} expired timed block(s).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ---- category color customization ----
    private void PopulateColorUi()
    {
        try
        {
            ColorSignedBox.Text = Services.CategoryPalette.Get("Signed");
            ColorUnsignedBox.Text = Services.CategoryPalette.Get("Unsigned");
            ColorSystemBox.Text = Services.CategoryPalette.Get("System");
            ColorInvalidBox.Text = Services.CategoryPalette.Get("Invalid");
            ColorUnknownBox.Text = Services.CategoryPalette.Get("Unknown");
            RefreshSwatches();
        }
        catch { }
    }

    // ============================================================== interface font
    // Deliberately not a pack URI constant any more - nothing in code should be
    // building one. The bundled faces live as resources; see ApplyUiFont.
    private bool _fontUiLoading;

    /// <summary>Fills the picker with the bundled face plus everything installed.
    /// Installed rather than bundled is a licence constraint, not a preference:
    /// this repository is MIT, which grants commercial use, so it cannot carry a
    /// font whose own terms forbid it. Reading a face the user already has
    /// installed puts no obligation on the repository at all.</summary>
    private void PopulateFontChoice()
    {
        if (FontChoice == null) return;
        _fontUiLoading = true;
        try
        {
            var names = new List<string> { "JetBrains Mono (bundled default)", "Instrument Sans (bundled)" };
            names.AddRange(System.Windows.Media.Fonts.SystemFontFamilies
                .Select(f => f.Source)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            FontChoice.ItemsSource = names;

            string saved = _firewall.UiFontFamily;
            FontChoice.SelectedIndex = 0;
            if (!string.IsNullOrEmpty(saved))
            {
                int i = saved == "Instrument Sans" ? 1
                      : names.FindIndex(n => string.Equals(n, saved, StringComparison.OrdinalIgnoreCase));
                // A saved font can disappear - uninstalled, or the settings file
                // moved to another machine. Say so rather than silently reverting.
                if (i > 0) FontChoice.SelectedIndex = i;
                else ShowFontWarning($"\"{saved}\" is no longer installed, so the default is in use.");
            }
        }
        catch (Exception ex) { SampleStepError("font list", ex); }
        finally { _fontUiLoading = false; }
    }

    private void FontChoice_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_fontUiLoading || FontChoice?.SelectedItem is not string pick) return;
        ApplyUiFont(FontChoice.SelectedIndex switch
        {
            0 => "",                                  // bundled default
            1 => "Instrument Sans",                   // the other bundled face
            _ => pick                                 // installed on this machine
        });
    }

    private void FontReset_Click(object sender, RoutedEventArgs e)
    {
        if (FontChoice != null) FontChoice.SelectedIndex = 0;
        ApplyUiFont("");
    }

    /// <summary>Swaps the UiFont resource. Everything binds it with
    /// DynamicResource, so this repaints without a restart.</summary>
    private void ApplyUiFont(string family)
    {
        try
        {
            // Bundled faces are COPIED from the XAML resources, never rebuilt.
            // new FontFamily("pack://...") has no base URI to resolve against and
            // silently matches nothing; see the note beside UiFontMono in
            // Controls.xaml. Installed faces resolve by plain name and are safe
            // to construct here.
            var res = System.Windows.Application.Current.Resources;
            var ff = string.IsNullOrEmpty(family) ? (FontFamily)res["UiFontMono"]
                   : family == "Instrument Sans" ? (FontFamily)res["UiFontSans"]
                   : new FontFamily(family);
            System.Windows.Application.Current.Resources["UiFont"] = ff;
            _firewall.SetUiFontFamily(family);

            // A face with one weight cannot express the interface's hierarchy:
            // every SemiBold heading and column header falls back to Regular, or
            // to a synthesised bold, and the design leans on 450/500/600/700 to
            // separate a label from its value. Worth saying out loud, because
            // nothing else will report it.
            if (!string.IsNullOrEmpty(family))
            {
                int weights = ff.FamilyTypefaces
                    .Select(t => t.Weight.ToOpenTypeWeight()).Distinct().Count();
                ShowFontWarning(weights > 1 ? "" :
                    $"\"{family}\" ships a single weight, so headings and column " +
                    "headers cannot render heavier than body text. Addresses and " +
                    "byte counts stay in JetBrains Mono either way.");
            }
            else ShowFontWarning("");
        }
        catch (Exception ex) { SampleStepError("font apply", ex); }
    }

    private void ShowFontWarning(string text)
    {
        if (FontWarning == null) return;
        FontWarning.Text = text;
        FontWarning.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    // ===================================================== table lifecycle
    /// <summary>Keeps each filtered table's Query in step with its box, so the
    /// empty state can tell "there is nothing" from "nothing matches what you
    /// typed". Those need different words and have different remedies - one is
    /// a state of the world, the other is undone by clearing a box.</summary>
    private void SyncTableQueries()
    {
        try
        {
            SetQ(AppsList, AppSearch);
            SetQ(ConnList, ConnSearch);
            SetQ(PacketsList, PacketsSearch);
            SetQ(HistoryList, HistorySearch);
            SetQ(ServicesList, SystemSearch);
        }
        catch (Exception ex) { SampleStepError("table query", ex); }

        static void SetQ(System.Windows.Controls.ListView? list, System.Windows.Controls.TextBox? box)
        {
            if (list == null) return;
            GunWall.Controls.Table.SetQuery(list, box?.Text?.Trim() ?? "");
        }
    }

    private void RefreshSwatches()
    {
        // The Settings swatches preview what is TYPED, so they read the boxes.
        SetSwatch(ColorSignedSwatch, ColorSignedBox.Text);
        SetSwatch(ColorUnsignedSwatch, ColorUnsignedBox.Text);
        SetSwatch(ColorSystemSwatch, ColorSystemBox.Text);
        SetSwatch(ColorInvalidSwatch, ColorInvalidBox.Text);
        SetSwatch(ColorUnknownSwatch, ColorUnknownBox.Text);

        // The Applications legend explains the dots in that table, so it reads
        // what is APPLIED - deliberately a different source from the boxes above.
        // A half-typed hex should not repaint a legend on another page.
        SetLegendDot(LegendSignedDot, "Signed");
        SetLegendDot(LegendUnsignedDot, "Unsigned");
        SetLegendDot(LegendSystemDot, "System");
        SetLegendDot(LegendInvalidDot, "Invalid");
    }

    private static void SetLegendDot(System.Windows.Shapes.Ellipse? dot, string key)
    {
        if (dot == null) return;
        try
        {
            dot.Fill = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(
                    Services.CategoryPalette.Get(key)));
        }
        catch { dot.Fill = System.Windows.Media.Brushes.Gray; }
    }

    private static void SetSwatch(System.Windows.Controls.Border swatch, string hex)
    {
        try
        {
            swatch.Background = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        }
        catch { swatch.Background = System.Windows.Media.Brushes.Gray; }
    }

    private void ApplyColors_Click(object sender, RoutedEventArgs e)
    {
        var entries = new (string key, System.Windows.Controls.TextBox box)[]
        {
            ("Signed", ColorSignedBox), ("Unsigned", ColorUnsignedBox),
            ("System", ColorSystemBox), ("Invalid", ColorInvalidBox), ("Unknown", ColorUnknownBox)
        };
        foreach (var (key, box) in entries)
        {
            string hex = (box.Text ?? "").Trim();
            if (!Services.CategoryPalette.IsValidHex(hex))
            {
                if (ColorStatus != null) ColorStatus.Text = $"\u201c{hex}\u201d isn't a valid hex color (use #RRGGBB).";
                return;
            }
            Services.CategoryPalette.Set(key, hex);
        }
        _firewall.SaveCategoryColors();
        RefreshSwatches();
        RebuildAppsList(); // re-evaluate the dot brushes with the new colors
        if (ColorStatus != null) ColorStatus.Text = "Colors applied.";
    }

    private void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        var answer = ThemedMessageBox.Show(
            "Put every preference back to its default?\n\n"
            + "Theme, colours, font, interface scale, alert categories, popup timeout, "
            + "logging and DNS options will be reset. Connection history stops recording; "
            + "what it holds is kept.\n\n"
            + "Your application rules, custom rules and blocklists are KEPT, and "
            + "filtering is not touched.",
            "GunWall", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            int n = _firewall.ResetSettingsToDefaults();

            // Only the three that can be re-applied to a live window are applied
            // here. The rest of the settings controls are populated once during
            // startup and there is no routine to repopulate them, so they would
            // still be showing the old values - and a reset whose own settings
            // page disagrees with it is worse than one that asks for a restart.
            // Said plainly rather than papered over.
            ApplyTheme(_firewall.ThemeDark);
            ApplyUiZoom();
            ApplyAppIconSize();
            ApplyUiFont(_firewall.UiFontFamily);

            ThemedMessageBox.Show(
                n == 0
                    ? "Everything was already at its defaults."
                    : $"{n} setting(s) reset. Your rules, blocklists and filtering are unchanged.\n\n"
                      + "Theme, scale and font have been applied now. Restart GunWall for the "
                      + "remaining checkboxes on this page to show their new values - the settings "
                      + "themselves are already saved.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ResetColors_Click(object sender, RoutedEventArgs e)
    {
        Services.CategoryPalette.Reset();
        _firewall.SaveCategoryColors();
        PopulateColorUi();
        RebuildAppsList();
        if (ColorStatus != null) ColorStatus.Text = "Reset to defaults.";
    }

    // ================================================================ dashboard / snooze / updates
    /// <summary>Dashboard stat cards are clickable: jump to the relevant tab.</summary>
    private void Stat_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string target) return;
        RadioButton? nav = target switch
        {
            "Firewall" => NavFirewall,
            "Rules" => NavRules,
            // The system rule library shares the Rules page now, so the
            // dashboard's "System rules" figure leads there too. Left pointing
            // at the old element this would have thrown on click.
            "System" => NavRules,
            "Connections" => NavConnections,
            "Traffic" => NavTraffic,   // Top countries (0.99.234)
            // BLOCKLISTED: its Tag was "Dns" with no case here, so the click did
            // nothing (found 0.99.234).
            "Dns" => NavDns,
            _ => null
        };
        if (nav != null) nav.IsChecked = true; // fires Nav_Checked -> switches panel
    }

    /// <summary>
    /// Overview APPS SEEN / BLOCKED / ALLOWED (0.99.192): every application with a
    /// live connection, plus every application GunWall holds a rule for.
    ///
    /// Counted here, from the connection snapshot and the rules, NOT from the
    /// Applications list. They used to be the list's own row count, so typing
    /// "edge" into the Applications search made the Overview report 3 apps seen
    /// until the search was cleared, and "Show all running apps" inflated it with
    /// programs that never touched the network. The same set the Applications tab
    /// shows with no search and that option off.
    /// </summary>
    private (int Apps, int Blocked, int Allowed) CountOverviewApps()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in _processes.GetNetworkedApps(_lastConns, _lastProcs))
            if (!string.IsNullOrEmpty(a.ExecutablePath)) paths.Add(a.ExecutablePath);
        foreach (var rule in _firewall.GetRules()) paths.Add(rule.ExecutablePath);
        foreach (var p in _firewall.GetProgramHours()) paths.Add(p.ExecutablePath);
        int blocked = 0, allowed = 0;
        foreach (var p in paths)
        {
            if (_firewall.EffectiveStatus(p) == AppStatus.Blocked) blocked++;
            else allowed++;
        }
        return (paths.Count, blocked, allowed);
    }

    private void RefreshDashboardStats()
    {
        if (StatApps == null) return;
        try
        {
            // Independent of the Applications search and view options.
            var (apps, blocked, allowed) = CountOverviewApps();
            Controls.RollingNumber.Set(StatApps, apps, Whole);
            Controls.RollingNumber.Set(StatBlocked, blocked, Whole);
            Controls.RollingNumber.Set(StatAllowed, allowed, Whole);
            Controls.RollingNumber.Set(StatRules, _firewall.CustomRules.Count, Whole);
            Controls.RollingNumber.Set(StatBlocklist, _firewall.Blocklist.Count, Whole);
            int sys = 0;
            foreach (var k in new[] { "block_inbound", "block_ipv6", "block_smb", "block_netbios", "block_rdp_in", "block_telnet" })
                if (_firewall.IsSystemRuleOn(k)) sys++;
            Controls.RollingNumber.Set(StatSystem, sys, Whole);
            UpdateSnoozeUi();
        }
        catch { /* stats are cosmetic */ }
    }

    private void UpdateSnoozeUi()
    {
        if (SnoozeStatus == null) return;
        if (_firewall.IsSnoozed)
        {
            SnoozeStatus.Text = $"Protection paused until {_firewall.SnoozeUntil:t}";
            if (ResumeButton != null) ResumeButton.Visibility = Visibility.Visible;
        }
        else
        {
            SnoozeStatus.Text = "";
            if (ResumeButton != null) ResumeButton.Visibility = Visibility.Collapsed;
        }
        UpdateStatusBanner(); // keep the shield (protected/paused) in sync
    }

    private void Snooze_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string mins) return;
        if (!int.TryParse(mins, out int minutes)) return;
        // "Resume now" carries Tag 0. It used to start a zero-minute pause that
        // ended at once ("Protection snoozed for 0 min" in the log) - resuming is
        // ending the pause, a Tighten, not a new pause, a Loosen.
        if (minutes <= 0) { Resume_Click(sender, e); return; }
        try
        {
            var until = _firewall.SnoozeProtection(TimeSpan.FromMinutes(minutes));
            UpdateSnoozeUi();
            SyncLockdownButton();
            ThemedMessageBox.Show($"Protection paused until {until:t}. It resumes automatically " +
                "(and always comes back if you restart GunWall).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void Resume_Click(object sender, RoutedEventArgs e)
    {
        try { _firewall.EndSnooze(); UpdateSnoozeUi(); SyncLockdownButton(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string folder = _firewall.ProfileFolder;
            System.IO.Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void ExportDiag_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Save GunWall diagnostics",
            Filter = "Zip archive (*.zip)|*.zip",
            FileName = "GunWall-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (dlg.ShowDialog() != true) return;
        // Timed from here: the seconds spent choosing a folder are not work. The
        // first 0.99.153 bundle logged an unattributed 280 ms freeze at export.
        using var _perf = PerfMonitor.Measure("ExportDiag_Click");

        string path = dlg.FileName;
        if (ExportDiagBtn != null) ExportDiagBtn.IsEnabled = false;
        if (DiagStatus != null) DiagStatus.Text = "Collecting diagnostics\u2026 this takes a few seconds.";
        // Record the UI snapshot pipeline's health so the bundle shows whether the
        // Posture first: every line below is only interpretable against it. A
        // path test that fails while enforcement is off means something other
        // than GunWall; the same result with it on means the opposite. Reading a
        // bundle without this was guesswork.
        string protection = _firewall.StrictMode ? "ON (zero-trust enforcing)" : "OFF (monitoring only)";
        string snoozed = _firewall.SnoozeUntil > DateTime.Now
            ? _firewall.SnoozeUntil.ToString("HH:mm:ss")
            : "not snoozed";
        Services.DiagnosticLog.Log(
            $"Posture: protection={protection}, lockdown={_firewall.LockdownEngaged}, "
            + $"snoozedUntil={snoozed}");

        // sampling loop is actually feeding the Connections/Traffic panels.
        Services.DiagnosticLog.Log(
            $"UI pipeline: sampleTicks={_sampleTicks}, sampleErrors={_sampleErrors}, " +
            $"detectErrors={_detection.DetectErrors}, lastConns={_lastConns.Count}, " +
            $"statsDestinations={_stats.TotalDestinations}, statsCountries={_stats.CountryCount}, " +
            $"geoApiOk={_firewall.GeoIp.ApiOkCount}, geoApiFail={_firewall.GeoIp.ApiFailCount}, " +
            $"dnsRunning={_dnsResolver.Running}, lastSampleError=[{_lastSampleError}]");
        // Which detectors are running decides which apps can be prompted at all:
        // without kernel events, an app whose first connection is blocked before it
        // reaches the connection table is never seen.
        Services.DiagnosticLog.Log(
            $"Detection: kernel events={(Remote ? "in the background service" : _detection.EventDriven ? "on" : _firewall.ExperimentalEvents ? "enabled but not running" : "off")}, " +
            $"connection table=on, alerts={(_firewall.AlertsEnabled ? "on" : "off")}, " +
            $"prompts queued={_promptsQueued}, shown={_promptsShown}, waiting={_alertQueue.Count}, " +
            $"popup open={_alertOpen}");
        Services.DiagnosticLog.Log($"Background service: {_serviceState}; "
            + (Remote ? "this window uses the service's engine (the default)."
                      : $"window owns the engine: {(_engineLock != null ? "yes" : "NO")}."));
        if (Remote)
        {
            // What the service is running now (0.99.217) - the window's own lines
            // above describe only the window.
            try
            {
                foreach (var line in _firewall.ServiceStatusReport().Split('\n'))
                    if (line.Trim().Length > 0) Services.DiagnosticLog.Log(line.TrimEnd('\r'));
            }
            catch (Exception ex) { Services.DiagnosticLog.Log($"Service status: not available ({ex.GetType().Name}: {ex.Message})."); }
        }
        Services.DiagnosticLog.Log($"UI preferences: {_engineLocal.UiPrefsPath} (this Windows user's own; theme {(_firewall.ThemeDark ? "dark" : "light")}, zoom {_firewall.UiZoomPercent}%).");
        Services.DiagnosticLog.Log(
            $"Secure DNS: url=[{_dnsResolver.DohUrl}], active={_dnsResolver.SecureDns}, " +
            $"ok={_dnsResolver.DohSuccess}, failures={_dnsResolver.DohFailures}, " +
            $"plaintextFallback={_dnsResolver.DohFallbackAllowed}, " +
            $"upstreamRefused={_dnsResolver.UpstreamRefused}");
        // The line above is a scoreboard; this one is the reason. Split because
        // a reader who sees failures>0 has exactly one next question.
        Services.DiagnosticLog.Log($"Secure DNS failures: {_dnsResolver.DohFailureDetail}");
        if (_dnsResolver.DroppedFailClosed > 0)
            Services.DiagnosticLog.Log(
                $"Secure DNS: {_dnsResolver.DroppedFailClosed} query(ies) received and deliberately "
                + "left unanswered - the encrypted upstream failed and plaintext fallback is off. "
                + "Anything pointed at this resolver saw a DNS timeout, not an error.");
        Services.DiagnosticLog.Log(
            $"DNS observation: observer={(_dnsObserver.SessionActive ? "active" : "off")}, " +
            $"events={_dnsObserver.EventsSeen}, answers={_dnsObserver.AnswersRecorded}, " +
            $"parseFailures={_dnsObserver.ParseFailures}, lastError=[{_dnsObserver.LastError}], " +
            $"knownNames={Services.DnsObservations.Count} " +
            $"(resolver {Services.DnsObservations.RecordedByResolver}, observer {Services.DnsObservations.RecordedByObserver})");
        Services.DiagnosticLog.Log(
            $"DNS loopback path: selfCheck=[{_dnsResolver.SelfCheck}], "
            + $"listening=[{_dnsResolver.ListenerStatus}], " +
            $"receivedV4={_dnsResolver.ReceivedV4}, receivedV6={_dnsResolver.ReceivedV6}, " +
            $"repliesSent={_dnsResolver.RepliesSent}, sendFailures={_dnsResolver.ReplySendFailures}, " +
            $"lastSendError=[{_dnsResolver.LastSendError}]");
        Services.DiagnosticLog.Log(
            $"Errors this session: {Services.DiagnosticLog.DistinctErrorCount} distinct, " +
            $"{Services.DiagnosticLog.TotalErrorCount} total  |  benign faults: " +
            Services.DiagnosticLog.BenignFaultSummary());
        Services.DiagnosticLog.Log(
            $"GeoIP: mode={(_firewall.GeoIpApiActive ? "api" : "local")}, " +
            $"rangesV4={_firewall.GeoIpRangeCount:N0}, rangesV6={_firewall.GeoIpRangeCountV6:N0}, "
            + $"active={_firewall.GeoIpActive}" +
            (_firewall.GeoIpActive ? "" : "  WARNING: no country/ASN data - those rules cannot match"));
        // The five-minute window still open (0.99.245.1): a test run just before the
        // export otherwise has no "Perf:" line - its map figures, raised frames and
        // late causes were only in the session totals.
        Services.DiagnosticLog.Log(Services.PerfMonitor.SampleLine());
        // Performance evidence for the whole session: memory, GC, CPU,
        // responsiveness, the costliest operations and startup phases.
        foreach (var perfLine in Services.PerfMonitor.SessionSummaryLines())
            Services.DiagnosticLog.Log(perfLine);
        var tamper = _firewall.CheckIntegrity(repair: false);
        // Rules whose executable is gone. An application that updates into a
        // versioned folder - Kaspersky 21.25 -> 21.26, GitHub Desktop app-3.5.12
        // -> app-3.6.3 - leaves its old rule behind pointing at nothing. The rule
        // still lists as Allowed, holds no filters, and throws
        // FwpmGetAppIdFromFileName0 / ERROR_FILE_NOT_FOUND if anything re-applies
        // it. Two of these sat in a bundle looking exactly like working rules.
        try
        {
            // IsApplicablePath, not File.Exists: "System" and "Idle" are kernel
            // identities with no file behind them and rules for them are valid.
            // The first version flagged System as an orphan - a check reporting a
            // fault in something that was working correctly.
            var orphans = _firewall.GetRules()
                .Where(r => !Services.FirewallManager.IsApplicablePath(r.ExecutablePath))
                .ToList();
            Services.DiagnosticLog.Log(orphans.Count == 0
                ? "Rule targets: every rule points at a file that exists."
                : $"Rule targets: {orphans.Count} rule(s) point at a missing file - "
                  + string.Join("; ", orphans.Select(r =>
                        $"{r.DisplayName} [{r.FilterIds.Count} filter(s)] {r.ExecutablePath}")));
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("OrphanRuleScan", ex); }

        Services.DiagnosticLog.Log(
            $"Filter integrity: watch={_firewall.TamperWatchEnabled}, " +
            $"expected={tamper.Expected}, missing={tamper.Missing} ({tamper.Detail})");
        Services.DiagnosticLog.Log(
            $"Service rules: {_firewall.BlockedServiceNames.Count} blocked service(s)" +
            (_firewall.BlockedServiceNames.Count > 0
                ? " [" + string.Join(", ", _firewall.BlockedServiceNames) + "]" : ""));
        Services.DiagnosticLog.Log(
            $"Service attribution: {Services.ServiceAttributionService.HostingProcessCount} host process(es), " +
            $"{Services.ServiceAttributionService.MappedServiceCount} service(s) mapped, " +
            $"lastError=[{Services.ServiceAttributionService.LastError}]");
        if (!Remote) Services.DiagnosticLog.Log(_detection.EventReport + " " + _engineLocal.HistoryReport() + " " + _engineLocal.UploadReport());   // the service reports its own
        var skips = Services.Wfp.WfpEngine.SkippedFilterReasons();
        Services.DiagnosticLog.Log(skips.Length == 0
            ? "WFP optional filters: none skipped (all requested layers accepted)"
            : $"WFP optional filters skipped ({skips.Length} distinct): {string.Join(" | ", skips)}");
        Services.DiagnosticLog.Log(Services.Wfp.WfpEngine.EnumerationSummary());
        Services.DiagnosticLog.Log(
            $"CNAME cloaking: enabled={_dnsResolver.BlockCloakedCnames}, " +
            $"caught={_dnsResolver.CloakedBlocked}, last=[{_dnsResolver.LastCloak}]");
        Services.DiagnosticLog.Log(
            $"ETW meter: enabled={_firewall.EtwMeterEnabled}, active={_etwMeter?.SessionActive == true}, " +
            $"events={_etwMeter?.EventsTotal ?? 0}, parseFailures={_etwMeter?.ParseFailures ?? 0}, " +
            $"degraded={_etwDegraded}, lastError=[{_etwMeter?.LastError ?? ""}]");
        try
        {
            if (Remote) _engineLocal.ReloadStoreFromDisk();   // the profile as the service has it now
            await System.Threading.Tasks.Task.Run(() => _firewall.ExportDiagnostics(path));
            if (DiagStatus != null) DiagStatus.Text = "Saved to: " + path;
            // Reveal the file in Explorer so it's easy to attach.
            try { Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{path}\"") { UseShellExecute = true }); }
            catch { }
        }
        catch (Exception ex)
        {
            ShowError(ex);
            if (DiagStatus != null) DiagStatus.Text = "Export failed: " + ex.Message;
        }
        finally
        {
            if (ExportDiagBtn != null) ExportDiagBtn.IsEnabled = true;
        }
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (UpdateStatus == null) return;
        UpdateStatus.Text = "Checking for updates...";
        try
        {
            var r = await UpdateService.CheckAsync();
            UpdateStatus.Text = r.Message;
            // Same bookkeeping as the UPDATES card, so a release found here turns
            // the tray yellow and appears there too, instead of the two update
            // paths disagreeing about whether anything is waiting.
            RecordReleaseCheck(r);
            RefreshUpdatesUi();
            if (!r.Ok || !r.UpdateAvailable) return;

            string size = r.AssetSize > 0 ? $" ({r.AssetSize / 1024 / 1024} MB)" : "";
            var ask = ThemedMessageBox.Show(
                $"{r.Message}\n\nDownload and install it now{size}?\n\n"
                + "GunWall will close while the installer runs. Your rules and "
                + "settings are kept.",
                "Update available", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (ask != MessageBoxResult.Yes) return;

            await InstallUpdateAsync(text => UpdateStatus.Text = text);
        }
        catch (Exception ex) { UpdateStatus.Text = "Update check failed."; Debug.WriteLine(ex.Message); }
    }

    // ================================================================ VirusTotal
    private void SaveVtKey_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _firewall.SetVirusTotalApiKey(VtApiKeyBox.Password);
            if (VtKeyStatus != null)
                VtKeyStatus.Text = _firewall.VirusTotalKeyState == FirewallManager.VtKeyState.Saved
                    ? "Key saved and encrypted on this PC. Right-click an app in the Apps tab to scan it."
                    : "Key removed.";
        }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            // The box is never left holding the key, and never refilled with it.
            VtApiKeyBox.Clear();
        }
    }

    /// <summary>
    /// What the VirusTotal card says about the stored key. The box itself stays
    /// empty by design - a stored secret is not echoed back - so this line carries
    /// the state, masked, and says what an empty box plus Save would do.
    /// </summary>
    private string VtKeyStatusText() => _firewall.VirusTotalKeyState switch
    {
        FirewallManager.VtKeyState.Saved =>
            "Key saved \u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022, encrypted on this PC. "
            + "Enter a new key to replace it, or save an empty box to remove it.",
        FirewallManager.VtKeyState.Unreadable =>
            "A key is saved, but this PC cannot decrypt it - the profile came from another computer or "
            + "Windows was reinstalled. Enter the key again to use VirusTotal.",
        _ => "No key set.",
    };

    /// <summary>Fill an app row's VirusTotal verdict from the cache, queueing an
    /// automatic background lookup the first time we see a file. Costs only
    /// dictionary lookups, so it's safe to run on every list rebuild.</summary>
    private void ApplyVtStatus(AppInfo a)
    {
        a.VtText = ""; a.VtLevel = "";
        if (string.IsNullOrWhiteSpace(_firewall.VirusTotalApiKey)) return;
        if (string.IsNullOrEmpty(a.ExecutablePath) || a.IsStoreApp) return;

        // The hash of the file as it is now. The one stored with the rule is from when
        // the rule was made: after an update it kept showing the old file's verdict (0.99.246).
        string? hash = HashService.IfKnown(a.ExecutablePath);
        string version = a.ExecutablePath + "|" + hash;

        if (hash == "")   // we tried to hash this file and couldn't (locked/protected)
            return;

        var cached = hash != null ? _firewall.GetVtCached(hash) : null;
        if (cached != null)
        {
            if (cached.Found && cached.Flagged > 0)
            { a.VtText = $"{cached.Flagged}/{cached.Total} flagged"; a.VtLevel = "flagged"; }
            else if (cached.Found)
            { a.VtText = $"Clean \u00B7 0/{cached.Total}"; a.VtLevel = "clean"; }
            else
            { a.VtText = "Not on VirusTotal"; a.VtLevel = "none"; }

            // Refresh very old verdicts in the background (result keeps showing).
            if ((DateTime.UtcNow - cached.CheckedUtc).TotalDays > 30 &&
                _vtQueued.Add(version))
                _vtQueue.Enqueue(a.ExecutablePath);
            return;
        }

        // Not cached yet: queue one automatic check for this version of the file.
        if (_vtQueued.Add(version)) _vtQueue.Enqueue(a.ExecutablePath);
        a.VtText = "Checking\u2026"; a.VtLevel = "pending";
    }

    /// <summary>Background worker for automatic VirusTotal checks. Processes the
    /// queue one file at a time with a ~16s gap (safely under the free tier's
    /// 4 requests/minute), hashing on a worker thread when needed, and caching
    /// every verdict so a file is never looked up twice.</summary>
    private async Task VtLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_firewall.VirusTotalApiKey) || _vtQueue.Count == 0)
                {
                    await Task.Delay(3000, ct);
                    continue;
                }

                string path = _vtQueue.Dequeue();

                string hash = await Task.Run(() => HashService.Compute(path), ct);
                if (string.IsNullOrEmpty(hash)) continue;

                if (_firewall.GetVtCached(hash) is { } fresh &&
                    (DateTime.UtcNow - fresh.CheckedUtc).TotalDays <= 30)
                    continue; // another path with the same file already resolved it

                var result = await VirusTotalService.LookupAsync(hash, _firewall.VirusTotalApiKey);

                if (result.Ok)
                {
                    await OffWindow(() => _firewall.SaveVtResult(hash, true, result.Malicious, result.Total));
                    if (result.Malicious > 0)
                    {
                        string name = System.IO.Path.GetFileNameWithoutExtension(path);
                        Services.DiagnosticLog.Log(
                            $"VirusTotal: {name} flagged by {result.Malicious}/{result.Total} engines.");
                        LogActivity(new NetActivityEvent
                        {
                            ProcessName = name,
                            Detail = $"VirusTotal: {result.Malicious}/{result.Total} engines flagged this file"
                        });
                        Notify("warn", $"VirusTotal flagged {name}",
                               $"{result.Malicious}/{result.Total} engines flagged this file.", "security");
                        ToastWindow.Show("VirusTotal alert",
                            $"{name}: {result.Malicious}/{result.Total} engines flagged this file.",
                            "warn", RestoreFromTray);
                    }
                }
                else if (result.Message.Contains("Not found", StringComparison.OrdinalIgnoreCase))
                {
                    await OffWindow(() => _firewall.SaveVtResult(hash, false, 0, 0));
                }
                else if (result.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase))
                {
                    // Put it back and let the quota window pass.
                    _vtQueue.Enqueue(path);
                    await Task.Delay(65_000, ct);
                    continue;
                }
                // Other failures (network, bad key): leave uncached; it can retry
                // next session. _vtQueued keeps it from hot-looping this session.

                await Task.Delay(16_000, ct); // ~3.75 requests/min, under the free cap
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                Debug.WriteLine($"vt loop error: {ex.Message}");
                try { await Task.Delay(5000, ct); } catch (OperationCanceledException) { return; }
            }
        }
    }

    private async void ScanVt_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not AppInfo app) return;
        if (string.IsNullOrWhiteSpace(_firewall.VirusTotalApiKey))
        {
            ThemedMessageBox.Show(_firewall.VirusTotalKeyState == FirewallManager.VtKeyState.Unreadable
                    ? "The saved VirusTotal key cannot be decrypted on this PC. Enter it again in Settings."
                    : "Add your VirusTotal API key in Settings first.", "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string path = app.ExecutablePath;
        string hash = await Task.Run(() => HashService.Compute(path));
        if (string.IsNullOrEmpty(hash))
        {
            ThemedMessageBox.Show("Could not read this file to hash it (it may be protected).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = await VirusTotalService.LookupAsync(hash, _firewall.VirusTotalApiKey);
        try
        {
            if (result.Ok)
                await OffWindow(() => _firewall.SaveVtResult(hash, true, result.Malicious, result.Total));
            else if (result.Message.Contains("Not found", StringComparison.OrdinalIgnoreCase))
                await OffWindow(() => _firewall.SaveVtResult(hash, false, 0, 0));
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ScanVt", ex); }   // the answer is still shown
        var icon = result.Ok && result.Malicious == 0 ? MessageBoxImage.Information
                 : result.Ok ? MessageBoxImage.Warning
                 : MessageBoxImage.Error;
        ThemedMessageBox.Show($"{app.Name}\n\n{result.Message}", "VirusTotal scan",
            MessageBoxButton.OK, icon);
    }

    // ================================================================ system rules
    private string _systemFilter = "";

    // ---------------------------------------------- curated blocklists UI
    // Typed to the base class rather than the concrete control: everything this
    // list does is IsEnabled and IsChecked, both of which live on ToggleButton,
    // so it keeps working whichever switch implementation is in use.
    private readonly List<System.Windows.Controls.Primitives.ToggleButton> _blocklistToggles = new();
    private bool _blocklistBusy;

    private void BuildBlocklistCatUi()
    {
        if (BlocklistCatList == null) return;
        _blocklistToggles.Clear();
        BlocklistCatList.Children.Clear();
        foreach (var cat in Models.BlocklistCatalog.All)
            BlocklistCatList.Children.Add(BuildBlocklistCard(cat));
    }

    private Border BuildBlocklistCard(Models.BlocklistCategory cat)
    {
        using var _perf = PerfMonitor.Measure("BuildBlocklistCard");
        bool on = _firewall.IsBlocklistOn(cat.Key);
        int count = _firewall.BlocklistDomainCount(cat.Key);
        int unticked = _firewall.BlocklistExcludedCount(cat.Key);

        var name = new TextBlock { Text = cat.Name, FontWeight = FontWeights.SemiBold };
        var desc = new TextBlock
        {
            Text = $"{cat.Description}  ({count:n0} domains"
                 + (unticked > 0 ? $", {unticked:n0} unticked and kept working)" : ")"),
            Style = (Style)FindResource("Muted"),
            Margin = new Thickness(0, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        var left = new StackPanel { MaxWidth = 620 };
        left.Children.Add(name);
        left.Children.Add(desc);
        DockPanel.SetDock(left, Dock.Left);

        // The library's switch rather than a hand-templated CheckBox: it derives
        // from ToggleButton, so IsChecked, Click and Tag carry over unchanged,
        // and it brings the knob animation and the states Windows users know.
        var toggle = new Wpf.Ui.Controls.ToggleSwitch
        {
            VerticalAlignment = VerticalAlignment.Center,
            Tag = cat.Key,
            IsChecked = on
        };
        System.Windows.Automation.AutomationProperties.SetName(toggle, cat.Name);
        toggle.Click += Blocklist_Click;
        _blocklistToggles.Add(toggle);
        DockPanel.SetDock(toggle, Dock.Right);

        // Per-domain choices inside the category (0.99.173): the list with a tick
        // per name, where unticking keeps that one name working.
        var show = new Button
        {
            Content = "Show domains",
            Style = (Style)FindResource("ActionButton"),
            Tag = cat.Key,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 14, 0),
            ToolTip = "See every domain in this category, and untick any you want to keep working",
        };
        show.Click += BlocklistShowDomains_Click;
        DockPanel.SetDock(show, Dock.Right);

        var dock = new DockPanel { LastChildFill = false };
        dock.Children.Add(toggle);
        dock.Children.Add(show);
        dock.Children.Add(left);
        return new Border
        {
            Style = (Style)FindResource("Card"),
            Margin = new Thickness(0, 0, 0, 8),
            Child = dock
        };
    }

    private async void BlocklistShowDomains_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string key) return;
        var cat = Models.BlocklistCatalog.All.FirstOrDefault(c => c.Key == key);
        if (cat == null) return;
        if (_blocklistBusy) return;   // a category is being applied; its list is about to change

        var domains = _firewall.BlocklistDomains(key);
        if (domains.Count == 0)
        {
            ThemedMessageBox.Show($"\u201c{cat.Name}\u201d has no domains to show yet. Press Update lists from online to fetch them.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var before = _firewall.BlocklistExclusions(key);
        var dlg = new BlocklistDomainsWindow(cat.Name, domains, before) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var after = dlg.Excluded;
        // Names unticked earlier that are not in today's list are kept, so a
        // choice survives a list update that briefly drops and restores a name.
        var listed = new HashSet<string>(domains, StringComparer.OrdinalIgnoreCase);
        after.UnionWith(before.Where(d => !listed.Contains(d)));
        if (after.SetEquals(before)) return;

        _blocklistBusy = true;
        foreach (var t in _blocklistToggles) t.IsEnabled = false;
        if (BlocklistProgress != null) BlocklistProgress.Visibility = Visibility.Visible;
        if (BlocklistCatStatus != null) BlocklistCatStatus.Text = $"Applying your choices to \u201c{cat.Name}\u201d\u2026";
        try
        {
            bool ok = await System.Threading.Tasks.Task.Run(() => _firewall.SetBlocklistExclusions(key, after));
            int unticked = after.Count(listed.Contains);
            if (BlocklistCatStatus != null)
                BlocklistCatStatus.Text = !ok
                    ? $"Your choices for \u201c{cat.Name}\u201d were saved, but re-applying the category failed - it may need switching off and on."
                    : unticked == 0
                        ? $"Every domain in \u201c{cat.Name}\u201d is blocked while it is on."
                        : $"\u201c{cat.Name}\u201d: {unticked:n0} domain(s) unticked and kept working"
                          + (_firewall.IsBlocklistOn(key) ? "." : " when you switch it on.");
            try { Services.HostsFileService.FlushDns(); } catch { }
        }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            _blocklistBusy = false;
            foreach (var t in _blocklistToggles) t.IsEnabled = true;
            if (BlocklistProgress != null) BlocklistProgress.Visibility = Visibility.Collapsed;
            BuildBlocklistCatUi();
        }
    }

    private async void Blocklist_Click(object sender, RoutedEventArgs e)
    {
        // Matched on ToggleButton, not CheckBox: the switch is a ToggleSwitch
        // now, so a CheckBox pattern would compile, never match, and make every
        // click silently do nothing.
        if (sender is not System.Windows.Controls.Primitives.ToggleButton cb ||
            cb.Tag is not string key) return;
        var cat = Models.BlocklistCatalog.All.FirstOrDefault(c => c.Key == key);
        if (cat == null) return;

        // Serialize: a hosts-file rewrite must not overlap another. Ignore clicks
        // while one is running (and revert this checkbox so it doesn't desync).
        if (_blocklistBusy) { cb.IsChecked = _firewall.IsBlocklistOn(key); return; }

        bool on = cb.IsChecked == true;
        _blocklistBusy = true;
        foreach (var t in _blocklistToggles) t.IsEnabled = false;   // freeze all toggles
        if (UpdateListsBtn != null) UpdateListsBtn.IsEnabled = false;
        if (BlocklistProgress != null) BlocklistProgress.Visibility = Visibility.Visible;
        if (BlocklistCatStatus != null)
            BlocklistCatStatus.Text = on
                ? $"Applying \u201c{cat.Name}\u201d\u2026 this can take a few seconds."
                : $"Removing \u201c{cat.Name}\u201d\u2026";
        try
        {
            // Run the work, but keep the loading state visible for a moment so the
            // toggle reads as a deliberate action rather than an instant flicker.
            var op = System.Threading.Tasks.Task.Run(() => _firewall.SetBlocklistEnabled(key, on));
            await System.Threading.Tasks.Task.WhenAll(op, System.Threading.Tasks.Task.Delay(600));
            bool ok = op.Result;

            if (!ok) cb.IsChecked = !on; // revert the visual to match reality (nothing was applied)
            if (BlocklistCatStatus != null)
            {
                if (!ok)
                    BlocklistCatStatus.Text =
                        $"Couldn't apply \u201c{cat.Name}\u201d \u2014 it's too large to block without the hosts file, which Windows Defender is blocking here. Use the Filtering DNS option below for ads/trackers.";
                else if (on && _firewall.IsBlocklistViaWfp(key))
                    BlocklistCatStatus.Text =
                        $"\u201c{cat.Name}\u201d is on \u2014 enforced via firewall rules (Windows Defender blocked the hosts-file method, so GunWall blocked the addresses directly)." + NotYet.Replace("\n\n", " ");
                else
                    BlocklistCatStatus.Text = $"\u201c{cat.Name}\u201d is {(on ? "on" : "off")}.";
            }
        }
        catch (Exception ex)
        {
            cb.IsChecked = !on; // revert on error
            ShowError(ex);
        }
        finally
        {
            _blocklistBusy = false;
            foreach (var t in _blocklistToggles) t.IsEnabled = true;
            if (UpdateListsBtn != null) UpdateListsBtn.IsEnabled = true;
            if (BlocklistProgress != null) BlocklistProgress.Visibility = Visibility.Collapsed;
        }
    }

    private async void UpdateLists_Click(object sender, RoutedEventArgs e)
    {
        if (_blocklistBusy) return;
        _blocklistBusy = true;
        foreach (var t in _blocklistToggles) t.IsEnabled = false;
        if (UpdateListsBtn != null) UpdateListsBtn.IsEnabled = false;
        if (BlocklistProgress != null) BlocklistProgress.Visibility = Visibility.Visible;
        if (BlocklistCatStatus != null)
            BlocklistCatStatus.Text = "Downloading the latest community blocklists\u2026 this can take up to a minute.";
        try
        {
            string summary = await _firewall.UpdateBlocklistsOnlineAsync();
            if (BlocklistCatStatus != null) BlocklistCatStatus.Text = "Updated \u2014 " + summary;
        }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            _blocklistBusy = false;
            if (UpdateListsBtn != null) UpdateListsBtn.IsEnabled = true;
            if (BlocklistProgress != null) BlocklistProgress.Visibility = Visibility.Collapsed;
            BuildBlocklistCatUi(); // domain counts changed; rebuild reflects them (toggles re-enabled here)
        }
    }


    /// <summary>Builds the System Rules cards from the catalog (filtered by search).</summary>
    private void BuildSystemRulesUi()
    {
        if (SystemBlockList == null || SystemAllowList == null) return;
        if (WfpCoverageText != null)
        {
            int n = _firewall.ActiveFilterCount;
            WfpCoverageText.Text = !_firewall.StrictMode ? "Protection is off: the rules switched on here take effect when you turn it on."
                                 : $"Kernel coverage: {n} active WFP filter{(n == 1 ? "" : "s")} installed by GunWall " +
                                   "across the connect, accept, transport and ICMP-error layers (plus listen, if you apply that rule below).";
        }
        SystemBlockList.Children.Clear();
        SystemAllowList.Children.Clear();

        foreach (var preset in Models.SystemRuleCatalog.All)
        {
            if (_systemFilter.Length > 0 &&
                !preset.Name.Contains(_systemFilter, StringComparison.OrdinalIgnoreCase) &&
                !preset.Description.Contains(_systemFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            var target = preset.Category == "allow" ? SystemAllowList : SystemBlockList;
            target.Children.Add(BuildSystemRuleCard(preset));
        }
    }

    private Border BuildSystemRuleCard(Models.SystemRulePreset preset)
    {
        var name = new TextBlock { Text = preset.Name, FontWeight = FontWeights.SemiBold };
        var desc = new TextBlock
        {
            Text = preset.Description,
            Style = (Style)FindResource("Muted"),
            Margin = new Thickness(0, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        var left = new StackPanel { MaxWidth = 640 };
        left.Children.Add(name);
        left.Children.Add(desc);
        DockPanel.SetDock(left, Dock.Left);

        // The library's switch rather than a hand-templated CheckBox: it derives
        // from ToggleButton, so IsChecked, Click and Tag carry over unchanged,
        // and it brings the knob animation and the states Windows users know.
        var toggle = new Wpf.Ui.Controls.ToggleSwitch
        {
            VerticalAlignment = VerticalAlignment.Center,
            Tag = preset.Key,
            IsChecked = _firewall.IsSystemRuleOn(preset.Key)
        };
        System.Windows.Automation.AutomationProperties.SetName(toggle, preset.Name);
        toggle.Click += SystemRule_Click;
        DockPanel.SetDock(toggle, Dock.Right);

        var dock = new DockPanel { LastChildFill = false };
        dock.Children.Add(toggle);
        dock.Children.Add(left);

        return new Border
        {
            Style = (Style)FindResource("Card"),
            Margin = new Thickness(0, 0, 0, 10),
            Child = dock
        };
    }

    private void SystemSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        SyncTableQueries();
        _systemFilter = SystemSearch.Text?.Trim() ?? "";
        BuildSystemRulesUi();
    }

    private void SecureBaseline_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        var ask = ThemedMessageBox.Show(
            "Turn on a recommended hardening baseline?\n\n" +
            "This enables: block inbound RDP, block SMB, block NetBIOS, and block Telnet. " +
            "It won't touch your other rules, and you can turn any of them back off.",
            "Secure baseline", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (ask != MessageBoxResult.OK) return;
        try
        {
            foreach (var key in new[] { "block_rdp_in", "block_smb", "block_netbios", "block_telnet" })
                if (!_firewall.IsSystemRuleOn(key)) _firewall.SetSystemRule(key, true);
            BuildSystemRulesUi();
            ThemedMessageBox.Show("Secure baseline applied." + NotYet, "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SystemRule_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) { BuildSystemRulesUi(); return; }
        // Matched on ToggleButton, not CheckBox: the switch is a ToggleSwitch
        // now, so a CheckBox pattern would compile, never match, and make every
        // click silently do nothing.
        if (sender is not System.Windows.Controls.Primitives.ToggleButton cb ||
            cb.Tag is not string key) return;
        try
        {
            bool on = cb.IsChecked == true;
            _firewall.SetSystemRule(key, on);
            // Reflect the real applied state (a rule may not apply on some systems).
            bool actual = _firewall.IsSystemRuleOn(key);
            if (actual != on)
            {
                cb.IsChecked = actual;
                if (on)
                    ThemedMessageBox.Show("This rule couldn't be applied on this system (the filter " +
                        "condition may be unsupported).", "GunWall",
                        MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex) { ShowError(ex); BuildSystemRulesUi(); }
    }

    // ================================================================ temporary rules
    private async void BlockDirection_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        if (AppsList.SelectedItem is not AppInfo app) return;
        if (sender is not FrameworkElement fe || fe.Tag is not string dir) return;
        try
        {
            bool outbound = dir == "out";
            await OffWindow(() => _firewall.BlockAppDirection(app.ExecutablePath, app.Name, outbound));
            RebuildAppsList();
            ThemedMessageBox.Show($"{app.Name} is now blocked for {(outbound ? "outbound" : "inbound")} " +
                "connections only." + NotYet, "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // Reflect each app's current scope-block state in the context-menu checkmarks.
    private void AppsContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        using var _perf = PerfMonitor.Measure("AppsContextMenu_Opened");
        int picked = AppsList.SelectedItems.Count;
        if (AllowSelectedItem != null) AllowSelectedItem.Header = picked > 1 ? $"Allow {picked} selected" : "Allow";
        if (BlockSelectedItem != null) BlockSelectedItem.Header = picked > 1 ? $"Block {picked} selected" : "Block";
        // An allow that ends by itself is a rule only in Zero Trust (0.99.241).
        if (AllowForItem != null) AllowForItem.IsEnabled = _firewall.StrictMode;
        if (AppsList.SelectedItem is AppInfo app)
        {
            if (ScopeLocalItem != null) ScopeLocalItem.IsChecked = _firewall.IsScopeBlocked(app.ExecutablePath, "local");
            if (ScopeLanItem != null) ScopeLanItem.IsChecked = _firewall.IsScopeBlocked(app.ExecutablePath, "lan");
            if (ScopeIncomingItem != null) ScopeIncomingItem.IsChecked = _firewall.IsScopeBlocked(app.ExecutablePath, "incoming");
            if (ScopeInternetItem != null) ScopeInternetItem.IsChecked = _firewall.IsScopeBlocked(app.ExecutablePath, "internet");
            if (ScopeServerItem != null) ScopeServerItem.IsChecked = _firewall.IsScopeBlocked(app.ExecutablePath, "server");
            if (ScopeP2pItem != null) ScopeP2pItem.IsChecked = _firewall.IsP2pBlocked(app.ExecutablePath);
        }
        else
        {
            if (ScopeLocalItem != null) ScopeLocalItem.IsChecked = false;
            if (ScopeLanItem != null) ScopeLanItem.IsChecked = false;
            if (ScopeIncomingItem != null) ScopeIncomingItem.IsChecked = false;
            if (ScopeInternetItem != null) ScopeInternetItem.IsChecked = false;
            if (ScopeServerItem != null) ScopeServerItem.IsChecked = false;
            if (ScopeP2pItem != null) ScopeP2pItem.IsChecked = false;
        }
    }

    private async void ScopeBlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi || mi.Tag is not string scope) return;
        if (AppsList.SelectedItem is not AppInfo app) { mi.IsChecked = !mi.IsChecked; return; }
        if (!RequireEngine()) { mi.IsChecked = !mi.IsChecked; return; }
        try
        {
            // The checkable item has already toggled to the desired state.
            bool on = mi.IsChecked;
            if (scope == "p2p")
            {
                if (mi.IsChecked && !(_dnsResolver?.Running ?? false))
                    ThemedMessageBox.Show(
                        "P2P/direct blocking watches which IPs were resolved through GunWall's DNS resolver. " +
                        "The resolver isn't running, so enforcement begins once you enable it (DNS panel).",
                        "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
                await OffWindow(() => _firewall.SetP2pBlock(app.ExecutablePath, on));
            }
            else
            {
                await OffWindow(() => _firewall.SetScopeBlock(app.ExecutablePath, scope, on));
            }
            if (on) SayNotYet();
            RebuildAppsList();
        }
        catch (Exception ex)
        {
            mi.IsChecked = !mi.IsChecked; // revert the visual on failure
            ShowError(ex);
        }
    }

    private async void BlockTemp_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        if (AppsList.SelectedItem is not AppInfo app) return;
        if (sender is not FrameworkElement fe || fe.Tag is not string mins) return;
        if (!int.TryParse(mins, out int minutes)) return;
        try
        {
            DateTime until = default;
            await OffWindow(() => until = _firewall.BlockAppTemporarily(
                app.ExecutablePath, app.Name, TimeSpan.FromMinutes(minutes)));
            RebuildAppsList();
            ThemedMessageBox.Show($"{app.Name} is blocked until {until:t}. It will be unblocked " +
                "automatically." + NotYet,
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ================================================================ services
    private void LoadServices()
    {
        try
        {
            // One notification for a few hundred services, not one each.
            var serviceRows = new List<ServicesService.ServiceItem>();
            foreach (var s in ServicesService.GetServices())
            {
                s.Blocked = _firewall.IsServiceBlocked(s.Name);
                serviceRows.Add(s);
            }
            _services.ReplaceAll(serviceRows);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void RefreshServices_Click(object sender, RoutedEventArgs e) => LoadServices();

    /// <summary>
    /// Blocks or unblocks a single service by its own identity, rather than the
    /// process hosting it. This is the difference between stopping telemetry and
    /// stopping every service that happens to share the same svchost.exe.
    /// </summary>
    private void BlockThisService_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!RequireEngine()) return;
            if (sender is not Button b || b.Tag is not string name || name.Length == 0) return;

            bool nowBlocked = !_firewall.IsServiceBlocked(name);
            if (nowBlocked)
            {
                var confirm = ThemedMessageBox.Show(
                    $"Block network access for the service \"{name}\"?\n\n" +
                    "Only this service is affected - others sharing the same process keep working. " +
                    "Blocking a service Windows relies on (networking, updates, time) can have " +
                    "side effects, and the rule persists until you remove it here.",
                    "Block service", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.OK) return;
            }

            if (!_firewall.SetServiceBlocked(name, nowBlocked))
            {
                ThemedMessageBox.Show(
                    $"The rule for \"{name}\" could not be applied - this build of Windows did not accept " +
                    "the filter. Nothing was changed; the diagnostics log has the detail.",
                    "Block service", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LoadServices();
            Notify(nowBlocked ? "warn" : "info",
                   nowBlocked ? $"Service blocked: {name}" : $"Service unblocked: {name}",
                   nowBlocked
                     ? NotYet.Length > 0 ? NotYet.Trim() : $"{ServiceSidService.AccountNameFor(name)} can no longer reach the network. "
                       + "Other services in the same process are unaffected."
                     : $"{name} may reach the network again.",
                   "rules");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("BlockThisService", ex); ShowError(ex); }
    }

    private void ServicesSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        string q = ServicesSearch.Text?.Trim() ?? "";
        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_services);
        view.Filter = string.IsNullOrEmpty(q) ? null : o =>
        {
            if (o is not ServicesService.ServiceItem s) return false;
            return s.Display.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Name.Contains(q, StringComparison.OrdinalIgnoreCase);
        };
    }

    private async void BlockService_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        if (sender is not FrameworkElement fe || fe.Tag is not string svcName) return;
        try
        {
            string exe = ServicesService.GetBinaryPath(svcName);
            if (string.IsNullOrEmpty(exe) || !System.IO.File.Exists(exe))
            {
                ThemedMessageBox.Show(
                    "Could not resolve this service's host program (it may be a shared svchost " +
                    "service, which can't be blocked individually by image).",
                    "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            await OffWindow(() => _firewall.BlockApp(exe, System.IO.Path.GetFileName(exe)));
            ThemedMessageBox.Show($"Blocked the host program for '{svcName}':\n{exe}" + NotYet,
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void BlockServiceHost_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        if (sender is not FrameworkElement fe || fe.Tag is not string exe) return;
        if (string.IsNullOrEmpty(exe) || !System.IO.File.Exists(exe))
        {
            ThemedMessageBox.Show(
                "This service's host program couldn't be resolved (often a shared svchost " +
                "service, which can't be blocked individually by image).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            await OffWindow(() => _firewall.BlockApp(exe, System.IO.Path.GetFileName(exe)));
            ThemedMessageBox.Show($"Blocked host program:\n{exe}\n\n(Note: shared host programs like " +
                "svchost.exe carry many services — blocking affects all of them.)" + NotYet,
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ================================================================ network scanner
    private readonly Services.OuiService _oui = new();

    /// <summary>
    /// Loads the vendor database, off the UI thread and after the startup restore.
    ///
    /// It loaded in the window's constructor: 57 ms warm, but 5.9 s and 6.4 s at cold
    /// boot in the two restart bundles - in front of the window, the engine and the
    /// restore, so after every reboot protection came back that much later. Safe off
    /// the UI thread because OuiService builds its tables privately and swaps them in
    /// by reference at the end: a lookup sees the old tables or the new, never half
    /// of one. A scan started in the first seconds after boot shows no vendors until
    /// the load finishes; a rescan fills them in.
    /// </summary>
    private void LoadVendorDatabase()
    {
        using var _perf = PerfMonitor.Measure("LoadVendorDatabase");
        try
        {
            _oui.LoadFromFile(OuiCachePath);
            Services.NetworkScanner.Oui = _oui;
            // The Additional data card too: it was refreshed when GeoIP finished
            // loading, which is just BEFORE this load, so it said "Vendor database:
            // not downloaded" all session beside "Last vendor attempt: Downloaded"
            // (seen on hardware, 0.99.174 - trap 2.51 again).
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { RefreshOuiStatus(); } catch { }
                try { RefreshAdditionalDataUi(); } catch { }
            }));
            if (_oui.Loaded) Services.DiagnosticLog.Log($"Vendor database: {_oui.Count:N0} prefixes loaded.");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("OuiLoad", ex); }
    }
    private string OuiCachePath => Services.ProfilePaths.WindowFileIn("oui.csv");   // the window's own (0.99.229)

    // ================= Additional data: GeoIP and vendor databases =========
    //
    // The downloads themselves are unchanged and still only run when asked. What
    // is new is the schedule, and the schedule is why 0.99.132 had to make the
    // writes safe first: automation removes the person who would have noticed a
    // truncated file.

    private bool _dbBusyGeo, _dbBusyOui;
    private System.Threading.CancellationTokenSource? _dbRefreshCts;
    private System.Threading.CancellationTokenSource? _updateCts;

    /// <summary>Reads current state onto the Additional data card. Safe to call
    /// at any time; every control is null-checked because Settings may not have
    /// been realised yet.</summary>
    private void RefreshAdditionalDataUi()
    {
        if (DbGeoStatus != null)
        {
            string when = Stamp(_firewall.GeoIpLastRefresh);
            DbGeoStatus.Text = _firewall.GeoIpRangeCount > 0
                ? $"GeoIP database: {_firewall.GeoIpRangeCount:N0} IPv4 and "
                  + $"{_firewall.GeoIpRangeCountV6:N0} IPv6 ranges. {when}"
                : "GeoIP database: not downloaded. Connections will show no country.";
        }
        if (DbOuiStatus != null)
        {
            string when = Stamp(_firewall.OuiLastRefresh);
            DbOuiStatus.Text = _oui.Loaded
                ? $"Vendor database: {_oui.Count:N0} prefixes. {when}"
                : System.IO.File.Exists(OuiCachePath)
                    ? $"Vendor database: downloaded - loaded when you scan the network. {when}"
                    : "Vendor database: not downloaded. Devices will show no manufacturer.";
        }
        if (DbAutoRefreshCheck != null) DbAutoRefreshCheck.IsChecked = _firewall.DbAutoRefresh;
        if (DbIntervalCombo != null)
        {
            foreach (var obj in DbIntervalCombo.Items)
                if (obj is ComboBoxItem ci &&
                    ci.Tag is string tag && tag == _firewall.DbRefreshHours.ToString())
                { DbIntervalCombo.SelectedItem = ci; break; }
        }
        // Failures are shown, not only successes. A refresh failing every night
        // for a month must read as exactly that.
        if (DbGeoResult != null)
            DbGeoResult.Text = _firewall.GeoIpLastResult.Length > 0
                ? "Last GeoIP attempt: " + _firewall.GeoIpLastResult : "";
        if (DbOuiResult != null)
            DbOuiResult.Text = _firewall.OuiLastResult.Length > 0
                ? "Last vendor attempt: " + _firewall.OuiLastResult : "";

        static string Stamp(DateTime? utc) =>
            utc is null ? "Never refreshed." : $"Updated {utc.Value.ToLocalTime():yyyy-MM-dd HH:mm}.";
    }

    // ---- Updates -----------------------------------------------------------

    /// <summary>One check, download or install at a time. The hourly loop, Check
    /// now, Update now and switching the download option on can all start work,
    /// and two of them downloading to the same path, or one deleting the file the
    /// other is verifying, is not a state worth reasoning about.</summary>
    private bool _updateBusy;

    /// <summary>A version fit for display. The tag is typed by hand on GitHub and
    /// nothing bounds it.</summary>
    private static string ShortVersion(string v) =>
        v.Length <= 20 ? v : v[..20] + "...";

    /// <summary>Paints the UPDATES card from the store. Called after every check,
    /// download and toggle so the card never describes a previous state.</summary>
    private void RefreshUpdatesUi()
    {
        // Saved and RESTORED - never forced to false. This runs inside OnLoaded's
        // own suppression block, and the first version ended with
        // `finally { _suppressModeEvent = false; }`, which switched suppression
        // off for every settings control initialised after it: ten change
        // handlers fired during startup. Trap 2.34's shape, found by audit.
        bool wasSuppressed = _suppressModeEvent;
        _suppressModeEvent = true;
        try
        {
            if (UpdAutoCheck != null) UpdAutoCheck.IsChecked = _firewall.AutoUpdateCheck;
            if (UpdAutoDownload != null)
            {
                UpdAutoDownload.IsChecked = _firewall.AutoUpdateDownload;
                // Downloading has nothing to act on without checking.
                UpdAutoDownload.IsEnabled = _firewall.AutoUpdateCheck;
            }
            if (UpdIntervalCombo != null)
                foreach (System.Windows.Controls.ComboBoxItem it in UpdIntervalCombo.Items)
                    if (it.Tag is string t && int.TryParse(t, out int d)
                        && d == _firewall.UpdateCheckDays)
                    { UpdIntervalCombo.SelectedItem = it; break; }
        }
        finally { _suppressModeEvent = wasSuppressed; }

        if (UpdCheckStatus != null)
        {
            var last = _firewall.LastUpdateCheck;
            string when = last is null
                ? "Never checked."
                : $"Last successful check {last.Value.ToLocalTime():yyyy-MM-dd HH:mm}.";
            string res = _firewall.LastUpdateCheckResult;
            UpdCheckStatus.Text = res.Length > 0 ? $"{when} {res}" : when;
        }

        string pendingVer = ShortVersion(_firewall.PendingUpdateVersion);
        bool havePending = pendingVer.Length > 0;
        bool haveFile = havePending && _firewall.PendingUpdatePath.Length > 0
                        && System.IO.File.Exists(_firewall.PendingUpdatePath);
        if (UpdNowBtn != null)
            UpdNowBtn.Visibility = havePending ? Visibility.Visible : Visibility.Collapsed;
        if (UpdPendingStatus != null)
            UpdPendingStatus.Text = !havePending ? ""
                : haveFile ? $"Version {pendingVer} is downloaded and verified, ready to install."
                           : $"Version {pendingVer} is available. Update now will download it first.";

        UpdateTrayIcon();   // the yellow dot follows the pending state
        RefreshSecurityCheck();   // also at start: the first page opened before there was an engine to ask
    }

    /// <summary>
    /// Records what a check found, without downloading. True when THIS check
    /// found a newer release that can be acted on.
    ///
    /// Three outcomes, which the first version did not keep apart:
    ///
    ///   - the check FAILED - offline, rate-limited, GitHub down. Record that and
    ///     change nothing else. The first version cleared the pending update and
    ///     deleted its verified installer here, so an hour without connectivity
    ///     erased what was known.
    ///   - no newer release - clear pending state. This is what tidies up after
    ///     an update has been installed.
    ///   - a newer release - record it, KEEPING an already-downloaded file when it
    ///     is for the same version. The first version passed an empty path, and
    ///     SetPendingUpdate deletes the stored file whenever the path changes, so
    ///     every check threw away the installer it downloaded last time.
    /// </summary>
    private bool RecordReleaseCheck(UpdateService.Result r)
    {
        if (!r.Ok)
        {
            _firewall.NoteUpdateCheck("The last attempt could not reach the release: "
                                    + r.Message, succeeded: false);
            return false;
        }

        _firewall.NoteUpdateCheck(r.Message, succeeded: true);

        if (!r.UpdateAvailable)
        {
            _firewall.SetPendingUpdate("", "");
            return false;
        }

        string keep = string.Equals(_firewall.PendingUpdateVersion, r.Latest,
                                    StringComparison.OrdinalIgnoreCase)
                      ? _firewall.PendingUpdatePath : "";
        _firewall.SetPendingUpdate(r.Latest, keep);
        return true;
    }

    private void UpdAutoCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressModeEvent) return;
        _firewall.SetAutoUpdateCheck(UpdAutoCheck?.IsChecked == true);
        RefreshUpdatesUi();
        // Switched on means "check", not "check sometime within a month".
        if (_firewall.AutoUpdateCheck) _ = RunUpdateCheckAsync(manual: true);
    }

    private async void UpdAutoDownload_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressModeEvent) return;
        _firewall.SetAutoUpdateDownload(UpdAutoDownload?.IsChecked == true);
        RefreshUpdatesUi();

        // Switched on with a release already waiting: fetch it now rather than at
        // the next scheduled check, which could be a month away. Needs a fresh
        // check - the download URL and checksum come from the release itself.
        if (!_firewall.AutoUpdateDownload || _firewall.PendingUpdateVersion.Length == 0
            || _updateBusy) return;
        _updateBusy = true;
        try
        {
            var r = await UpdateService.CheckAsync();
            if (RecordReleaseCheck(r)) await FetchPendingIfNeededAsync(r);
            RefreshUpdatesUi();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("UpdateAutoDownload", ex); }
        finally { _updateBusy = false; }
    }

    private void UpdInterval_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressModeEvent) return;
        if (UpdIntervalCombo?.SelectedItem is System.Windows.Controls.ComboBoxItem it
            && it.Tag is string t && int.TryParse(t, out int days))
            _firewall.SetUpdateCheckDays(days);
    }

    private async void UpdCheckNow_Click(object sender, RoutedEventArgs e)
        => await RunUpdateCheckAsync(manual: true);

    /// <summary>Checks for a release and, when the download option is on, fetches
    /// it. `manual` only bypasses the interval - it is not a request to download
    /// over a metered connection, which is Update now's job alone.</summary>
    private async System.Threading.Tasks.Task RunUpdateCheckAsync(bool manual)
    {
        if (!manual && !_firewall.UpdateCheckDue()) return;
        if (_updateBusy)
        {
            if (manual && UpdCheckStatus != null)
                UpdCheckStatus.Text = "A check or download is already in progress.";
            return;
        }

        _updateBusy = true;
        try
        {
            if (manual && UpdCheckStatus != null) UpdCheckStatus.Text = "Checking...";
            var r = await UpdateService.CheckAsync();
            bool found = RecordReleaseCheck(r);
            RefreshUpdatesUi();
            if (found && _firewall.AutoUpdateDownload)
                await FetchPendingIfNeededAsync(r);
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("UpdateCheck", ex);
            _firewall.NoteUpdateCheck("The check could not be completed: " + ex.Message,
                                      succeeded: false);
            RefreshUpdatesUi();
        }
        finally { _updateBusy = false; }
    }

    /// <summary>
    /// Downloads the pending release unless a file is already on disk, honouring
    /// the metered setting.
    ///
    /// Reached from the schedule, from Check now, and from switching the download
    /// option on - none of which is a request to download. The card says
    /// downloads are skipped on metered connections and that has to be true for
    /// all three; only Update now overrides it, because pressing it is the
    /// request.
    /// </summary>
    private async System.Threading.Tasks.Task FetchPendingIfNeededAsync(UpdateService.Result r)
    {
        string path = _firewall.PendingUpdatePath;
        if (path.Length > 0 && System.IO.File.Exists(path)) return;   // re-verified at install

        if (Services.NetworkCost.IsMetered())
        {
            _firewall.NoteUpdateCheck(
                $"Version {ShortVersion(r.Latest)} is available. The download was skipped - "
                + "this connection is metered. Update now will fetch it.", succeeded: true);
            RefreshUpdatesUi();
            return;
        }

        await DownloadPendingUpdateAsync(r);
    }

    /// <summary>Fetches the installer into the profile folder, keeping it only if
    /// its hash is the signed one. Any other file is never kept: offering to run it
    /// later is exactly what the signature exists to prevent.</summary>
    private async System.Threading.Tasks.Task<bool> DownloadPendingUpdateAsync(
        UpdateService.Result release)
    {
        if (Remote)
        {
            // The service downloads and verifies it into the updates folder
            // (0.99.229) - the window cannot write there. It looks the release up
            // itself rather than trusting what this window found.
            try
            {
                string why = await _firewall.DownloadUpdateInServiceAsync();
                _firewall.NoteUpdateCheck(why.Length == 0
                    ? $"Version {ShortVersion(_firewall.PendingUpdateVersion)} is downloaded and verified."
                    : $"Version {ShortVersion(release.Latest)} is available, but {why}.", succeeded: true);
                RefreshUpdatesUi();
                return why.Length == 0;
            }
            catch (Exception ex)
            {
                Services.DiagnosticLog.LogException("UpdateDownload/service", ex);
                _firewall.NoteUpdateCheck("The download failed: " + ex.Message, succeeded: true);
                RefreshUpdatesUi();
                return false;
            }
        }
        try
        {
            System.IO.Directory.CreateDirectory(_firewall.UpdateFolder);
            var dl = await UpdateService.DownloadInstallerAsync(release);

            if (!dl.Ok)
            {
                _firewall.SetPendingUpdate(release.Latest, "");
                _firewall.NoteUpdateCheck($"Version {ShortVersion(release.Latest)} is "
                    + "available, but the download was not kept: " + dl.Message, succeeded: true);
                RefreshUpdatesUi();
                return false;
            }

            string dest = System.IO.Path.Combine(_firewall.UpdateFolder,
                                                 System.IO.Path.GetFileName(dl.Path));
            try
            {
                if (!string.Equals(dl.Path, dest, StringComparison.OrdinalIgnoreCase))
                    System.IO.File.Move(dl.Path, dest, overwrite: true);
            }
            catch (Exception ex)
            {
                // Keeping it where it landed beats losing it; it is re-verified
                // before it is run either way.
                Services.DiagnosticLog.LogException("UpdateDownload/move", ex);
                dest = dl.Path;
            }

            _firewall.SetPendingUpdate(release.Latest, dest);
            _firewall.NoteUpdateCheck($"Version {ShortVersion(release.Latest)} is downloaded "
                                    + "and verified.", succeeded: true);
            RefreshUpdatesUi();
            return true;
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("UpdateDownload", ex);
            _firewall.NoteUpdateCheck("The download failed: " + ex.Message, succeeded: true);
            RefreshUpdatesUi();
            return false;
        }
    }

    private async void UpdNow_Click(object sender, RoutedEventArgs e) =>
        await InstallUpdateAsync(text => { if (UpdPendingStatus != null) UpdPendingStatus.Text = text; });

    /// <summary>
    /// Installs a pending update - on a deliberate press, and never otherwise.
    ///
    /// The release is re-read and the file hashed AGAIN against what is signed
    /// NOW, not when the file was fetched. And it is hashed and launched through
    /// one open handle that denies writers, so nothing can replace the file in the
    /// gap between the two. A verified path is not a verified file; this runs
    /// elevated.
    ///
    /// The one way an installer is started (0.99.250): Update now and the dashboard's
    /// Check for updates both come here. The dashboard had its own, which ran the
    /// file by its path some time after checking it.
    /// </summary>
    /// <param name="say">Shows progress where the button is.</param>
    private async Task InstallUpdateAsync(Action<string> say)
    {
        if (_updateBusy)
        {
            say("A check or download is already in progress.");
            return;
        }

        _updateBusy = true;
        if (UpdNowBtn != null) UpdNowBtn.IsEnabled = false;
        try
        {
            say("Checking the release...");
            var r = await UpdateService.CheckAsync();

            if (!RecordReleaseCheck(r))
            {
                RefreshUpdatesUi();
                // A failed check changes nothing and runs nothing - including not
                // deleting the file that is waiting. No newer release has already
                // been cleared by RecordReleaseCheck.
                say(r.Ok ? r.Message
                    : "Could not reach the release to verify the installer, so nothing was "
                      + "run. Try again when online.");
                return;
            }

            // Pressing Update now IS the request, so metered is not consulted.
            string path = _firewall.PendingUpdatePath;
            if (path.Length == 0 || !System.IO.File.Exists(path))
            {
                say("Downloading...");
                if (!await DownloadPendingUpdateAsync(r)) { say(_firewall.LastUpdateCheckResult); return; }
                path = _firewall.PendingUpdatePath;
                if (path.Length == 0) return;
            }

            bool launched = false;
            using (var hold = new System.IO.FileStream(path, System.IO.FileMode.Open,
                                   System.IO.FileAccess.Read, System.IO.FileShare.Read))
            {
                string actual = Convert.ToHexString(
                    await System.Security.Cryptography.SHA256.HashDataAsync(hold))
                    .ToLowerInvariant();

                if (string.Equals(actual, r.AssetSha256, StringComparison.OrdinalIgnoreCase))
                {
                    Services.DiagnosticLog.Log($"Update: running the verified installer for "
                                             + $"{r.Latest}.");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                    {
                        UseShellExecute = true,
                        Verb = "runas",
                    });
                    launched = true;
                }
            }

            if (!launched)
            {
                Services.DiagnosticLog.Log("Update: the stored installer no longer matches "
                    + "the signed checksum. Deleted rather than run.");
                _firewall.SetPendingUpdate(r.Latest, "");   // deletes the file
                RefreshUpdatesUi();
                say("The stored installer no longer matched the "
                        + "signed checksum and was deleted. Press Update now to fetch it "
                        + "again.");
                return;
            }

            ExitForUpdate();
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("UpdateNow", ex);
            say("The installer was not started.");
            ShowError(ex);
        }
        finally
        {
            _updateBusy = false;
            if (UpdNowBtn != null) UpdNowBtn.IsEnabled = true;
        }
    }

    /// <summary>
    /// Exits so the installer can replace the files, keeping protection ON and
    /// asking nothing.
    ///
    /// The dashboard updater called ExitFromTray, which - with protection on -
    /// asks whether to turn the firewall off, and puts that question on screen at
    /// the same moment as the installer's own prompt. During an upgrade it has one
    /// right answer: keep filtering, because the new version picks the filters up
    /// at startup. Yes would leave the machine unprotected until someone noticed;
    /// Cancel would keep this process alive for the installer to kill.
    /// </summary>
    private void ExitForUpdate()
    {
        _reallyExit = true;
        Close();
    }

    private void StartUpdateCheckLoop()
    {
        _updateCts = new System.Threading.CancellationTokenSource();
        var ct = _updateCts.Token;
        _ = System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromMinutes(3), ct);
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        await Dispatcher.InvokeAsync(async () =>
                            await RunUpdateCheckAsync(manual: false));
                    }
                    catch (Exception ex)
                    { Services.DiagnosticLog.LogException("UpdateCheckLoop", ex); }

                    await System.Threading.Tasks.Task.Delay(TimeSpan.FromHours(1), ct);
                }
            }
            catch (OperationCanceledException) { }
        }, ct);
    }

    private async void DbGeoDownload_Click(object sender, RoutedEventArgs e)
        => await RefreshGeoIpAsync(manual: true);

    private async void DbOuiDownload_Click(object sender, RoutedEventArgs e)
        => await RefreshOuiAsync(manual: true);

    private void DbAutoRefresh_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressModeEvent || DbAutoRefreshCheck == null) return;
        bool on = DbAutoRefreshCheck.IsChecked == true;
        _firewall.SetDbAutoRefresh(on);
        Services.DiagnosticLog.Log($"Database auto-refresh {(on ? "enabled" : "disabled")}"
            + (on ? $" (every {_firewall.DbRefreshHours}h)." : "."));

        // Turning it on fetches anything missing straight away. "Keep these up to
        // date" reasonably includes "get them", and waiting up to a day to act on
        // a switch the user just pressed reads as the switch not working.
        if (on) _ = RunDueRefreshesAsync(force: false);
    }

    private void DbInterval_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressModeEvent || DbIntervalCombo?.SelectedItem is not ComboBoxItem ci) return;
        if (ci.Tag is string tag && int.TryParse(tag, out int hours))
            _firewall.SetDbRefreshHours(hours);
    }

    /// <summary>Downloads and loads the GeoIP database. Returns whether it is now
    /// loaded and a one-line detail, for the first-run screen (0.99.184); with
    /// <paramref name="manual"/> it also reports the failure in a dialog.</summary>
    /// <summary>
    /// The GeoIP tables. Using the service (0.99.229), the SERVICE downloads them -
    /// the window can no longer write the data folder - off its engine thread, and
    /// loads them; the window then loads its own copy from the same files. Running the
    /// engine itself, the window downloads and loads as before.
    /// </summary>
    private async System.Threading.Tasks.Task<int> DownloadGeoIpAsync()
    {
        if (!Remote) return await System.Threading.Tasks.Task.Run(() => _firewall.DownloadAndLoadGeoIp());
        int n = await _firewall.DownloadGeoIpInServiceAsync();
        UseGeoFromService();   // new tables in the service: ask again
        return n;
    }

    /// <summary>
    /// Using the service, the window keeps no GeoIP tables (0.99.233): ~30 MB of its
    /// memory and half a second at every start, a second copy of the service's. The
    /// service answers, one call per refresh for addresses not seen yet.
    /// </summary>
    private void UseGeoFromService()
    {
        _engineLocal.GeoIp.UseRemote(ips =>
        {
            var answers = _firewall.LookupGeo(ips.ToList());
            return answers.Select(a => new GunWall.Services.GeoIpService.GeoInfo(a.Country, a.Asn, a.Owner)).ToList();
        });
    }

    private async System.Threading.Tasks.Task<(bool Ok, string Detail)> RefreshGeoIpAsync(bool manual)
    {
        if (_dbBusyGeo) return (false, "a download is already running");
        _dbBusyGeo = true;
        if (DbGeoBtn != null) { DbGeoBtn.IsEnabled = false; DbGeoBtn.Content = "Downloading..."; }
        try
        {
            int n = await DownloadGeoIpAsync();
            _firewall.NoteDbRefresh(geo: true, success: true, $"{n:N0} ranges loaded.");
            return (true, $"{n:N0} address ranges loaded");
        }
        catch (Exception ex)
        {
            // The previous database is untouched - AtomicFile only moves a file
            // that validated - so the failure costs nothing but the attempt.
            _firewall.NoteDbRefresh(geo: true, success: false,
                $"failed, previous data kept: {ex.Message}");
            if (manual) ThemedMessageBox.Show($"The GeoIP download failed.\n\n{ex.Message}\n\n"
                + "Your existing database has not been changed.",
                "GeoIP", MessageBoxButton.OK, MessageBoxImage.Warning);
            return (false, ex.Message);
        }
        finally
        {
            _dbBusyGeo = false;
            if (DbGeoBtn != null) { DbGeoBtn.IsEnabled = true; DbGeoBtn.Content = "Download now"; }
            RefreshAdditionalDataUi();
        }
    }

    /// <summary>Downloads and loads the vendor database; result as for
    /// <see cref="RefreshGeoIpAsync"/>.</summary>
    private async System.Threading.Tasks.Task<(bool Ok, string Detail)> RefreshOuiAsync(bool manual)
    {
        if (_dbBusyOui) return (false, "a download is already running");
        _dbBusyOui = true;
        if (DbOuiBtn != null) { DbOuiBtn.IsEnabled = false; DbOuiBtn.Content = "Downloading..."; }
        try
        {
            var (written, message) = await Services.OuiService.DownloadAsync(OuiCachePath);
            if (written > 0)
            {
                _oui.LoadFromFile(OuiCachePath);
                Services.NetworkScanner.Oui = _oui;
                RefreshOuiStatus();
            }
            _firewall.NoteDbRefresh(geo: false, success: written > 0, message);
            if (manual)
                ThemedMessageBox.Show(message, "Vendor database", MessageBoxButton.OK,
                    written > 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
            return written > 0 ? (true, $"{_oui.Count:N0} manufacturer prefixes loaded") : (false, message);
        }
        catch (Exception ex)
        {
            _firewall.NoteDbRefresh(geo: false, success: false,
                $"failed, previous data kept: {ex.Message}");
            if (manual) ThemedMessageBox.Show($"The vendor download failed.\n\n{ex.Message}\n\n"
                + "Your existing database has not been changed.",
                "Vendor database", MessageBoxButton.OK, MessageBoxImage.Warning);
            return (false, ex.Message);
        }
        finally
        {
            _dbBusyOui = false;
            if (DbOuiBtn != null) { DbOuiBtn.IsEnabled = true; DbOuiBtn.Content = "Download now"; }
            RefreshAdditionalDataUi();
        }
    }

    /// <summary>
    /// Refreshes whichever database is due. Each is attempted independently, so a
    /// failure on one cannot cost the other - the same reasoning the v4/v6 split
    /// and the three IEEE registries already follow.
    /// </summary>
    private async System.Threading.Tasks.Task RunDueRefreshesAsync(bool force)
    {
        if (!_firewall.DbAutoRefresh) return;

        // Only the SCHEDULE respects this. A download the user pressed happens
        // regardless; they can see what they asked for.
        if (Services.NetworkCost.IsMetered())
        {
            if (_firewall.DbRefreshDue(true))
                _firewall.NoteDbRefresh(true, false, Services.NetworkCost.HeldBackMessage);
            if (_firewall.DbRefreshDue(false))
                _firewall.NoteDbRefresh(false, false, Services.NetworkCost.HeldBackMessage);
            RefreshAdditionalDataUi();
            return;
        }

        if (force || _firewall.DbRefreshDue(true)) await RefreshGeoIpAsync(manual: false);
        if (force || _firewall.DbRefreshDue(false)) await RefreshOuiAsync(manual: false);
    }

    /// <summary>
    /// Background scheduler. Wakes hourly rather than sleeping for the whole
    /// interval, so a machine that was suspended for two days acts on resume
    /// instead of waiting out a timer that stopped counting.
    /// </summary>
    private void StartDbRefreshLoop()
    {
        _dbRefreshCts = new System.Threading.CancellationTokenSource();
        var ct = _dbRefreshCts.Token;
        _ = System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                // Not at startup: launch already contends for disk and network,
                // and a 4 MB download competing with the engine coming up is the
                // wrong first impression.
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromMinutes(2), ct);
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        await Dispatcher.InvokeAsync(async () =>
                            await RunDueRefreshesAsync(force: false));
                    }
                    catch (Exception ex)
                    { Services.DiagnosticLog.LogException("DbRefreshLoop", ex); }

                    await System.Threading.Tasks.Task.Delay(TimeSpan.FromHours(1), ct);
                }
            }
            catch (OperationCanceledException) { }
        }, ct);
    }

    /// <summary>
    /// Offers the two databases once, on a genuinely fresh install.
    ///
    /// Never after an upgrade: the installer writes FirstRunCompleted when it
    /// finds an existing installation, so the marker is already set. Users enable
    /// and disable these deliberately, and re-asking every release is how a
    /// prompt becomes something people dismiss without reading.
    /// </summary>
    private async System.Threading.Tasks.Task OfferFirstRunDownloadsAsync()
    {
        // The installer leaves this when it finds an existing profile folder,
        // which means GunWall has run on this machine before. Consumed here and
        // deleted, so it cannot suppress the offer on some later clean install.
        try
        {
            string marker = Services.ProfilePaths.FileIn("upgraded.marker");
            if (System.IO.File.Exists(marker))
            {
                if (Remote) _firewall.ConsumeUpgradeMarker();   // the service deletes it (0.99.229)
                else
                {
                    _firewall.MarkFirstRunComplete(freshInstall: false);
                    System.IO.File.Delete(marker);
                    Services.DiagnosticLog.Log("Upgrade marker consumed; the first-run "
                                             + "database offer will not be shown.");
                }
            }
        }
        catch (Exception ex)
        { Services.DiagnosticLog.LogException("UpgradeMarker", ex); }

        if (!_firewall.IsFirstRun)
        {
            ShowUpgradeScreenIfUpgraded();
            return;
        }

        // Recorded before the question, not after. If it is asked and GunWall is
        // killed before an answer, asking again on the next launch is worse than
        // not asking at all.
        _firewall.MarkFirstRunComplete();
        if (Remote)
            try { _firewall.MarkVersionSeen(); }
            catch (Exception ex) { Services.DiagnosticLog.LogException("MarkVersionSeen", ex); }

        // On disk, not loaded: both now load after startup, and the offer can run first.
        bool haveGeo = _firewall.GeoIpRangeCount > 0 || _firewall.GeoIpDatabaseOnDisk;
        bool haveOui = _oui.Loaded || System.IO.File.Exists(OuiCachePath);

        // The first-run screen (0.99.184) replaces the popup that offered these:
        // it shows while GunWall settles, offers whatever is missing, stays until
        // each download has finished and loaded, and ends with the welcome. With
        // both databases already present it is just the welcome.
        var offer = new List<FirstRunScreen.Item>();
        if (!haveGeo)
            offer.Add(new FirstRunScreen.Item(
                "Country and network owner for each connection", "about 25 MB",
                () => RefreshGeoIpAsync(manual: false)));
        if (!haveOui)
            offer.Add(new FirstRunScreen.Item(
                "Device manufacturers for network scans", "about 4 MB",
                () => RefreshOuiAsync(manual: false)));

        try
        {
            var screen = new FirstRunScreen(offer,
                // Said on the screen, so done here - and done BEFORE the first
                // request rather than relying on startup having got there first.
                // On a clean install this is the first thing that tries to reach
                // the network, and if the permit is missing the download fails
                // against GunWall's own baseline with nothing explaining why.
                beforeDownload: () => _firewall.EnsureSelfConnectivity(),
                done: HeroFromStart);
            Grid.SetRow(screen, 1);
            WindowRoot.Children.Add(screen);
        }
        catch (Exception ex)
        {
            // Without the screen the app is still fully usable; the databases
            // stay one click away in Settings -> Additional data.
            Services.DiagnosticLog.LogException("FirstRunScreen", ex);
        }
        await System.Threading.Tasks.Task.CompletedTask;
    }

    /// <summary>Where "See what's new" goes. HEAD resolves to the repository's
    /// default branch, so the link survives a branch rename.</summary>
    internal const string ChangelogUrl = "https://github.com/ox1d3x3/gunwall/blob/HEAD/CHANGELOG.md";

    /// <summary>The "update complete" screen, on the first launch after updating to
    /// a newer version (0.99.186). Once per upgrade: the version it compares with
    /// is the one recorded at the previous launch, and this launch records its own.
    /// Not after a downgrade, and not on a fresh install (the first-run screen is
    /// shown instead).</summary>
    private void ShowUpgradeScreenIfUpgraded()
    {
        string from = _firewall.UpgradedFrom;
        // Service mode: the service keeps the profile, so it records that this
        // version has been seen - once, not on every start (0.99.211).
        if (Remote)
            try { _firewall.MarkVersionSeen(); }
            catch (Exception ex) { Services.DiagnosticLog.LogException("MarkVersionSeen", ex); }
        if (from.Length == 0) return;
        try
        {
            var screen = FirstRunScreen.ForUpgrade(from, UpdateService.CurrentVersion,
                openChangelog: () => Process.Start(new ProcessStartInfo(ChangelogUrl) { UseShellExecute = true }),
                done: HeroFromStart);
            Grid.SetRow(screen, 1);
            WindowRoot.Children.Add(screen);
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("UpgradeScreen", ex);
        }
    }

    /// <summary>Shows how many prefixes are loaded, or invites the download.</summary>
    private void RefreshOuiStatus()
    {
        if (OuiStatus == null) return;
        OuiStatus.Text = _oui.Loaded
            ? $"{_oui.Count:N0} vendor prefixes"
            : System.IO.File.Exists(OuiCachePath) ? "Vendor data ready" : "No vendor data";
    }

    /// <summary>Edits the note attached to the selected device.
    ///
    /// Keyed by MAC, so the note stays with the device when its address changes.
    /// The warning about randomised addresses is raised only for rows that
    /// actually randomise - GunWall already knows which those are from the U/L
    /// bit, so a blanket caution on every device would be noise that teaches
    /// people to dismiss it.</summary>
    // ---- Network scan: copying ---------------------------------------------

    /// <summary>Column order for copied rows. Tab-separated so a paste into a
    /// spreadsheet lands one field per cell.</summary>
    private const string DeviceHeader =
        "IP address\tName\tMAC address\tHost\tVendor\tModel\tLikely OS\tFlags\tNote";

    private static string DeviceLine(NetworkScanner.Device d) =>
        string.Join("\t", d.Ip, d.Name, d.Mac, d.Host, d.Vendor, d.Model, d.Os, d.Flags, d.Note);

    /// <summary>The selection, in the order the list shows it. ListView returns
    /// SelectedItems in the order they were CLICKED, so a shift-selected range
    /// copied bottom-up otherwise.</summary>
    private List<NetworkScanner.Device> SelectedDevices() =>
        DevicesList == null
            ? new List<NetworkScanner.Device>()
            : DevicesList.SelectedItems.OfType<NetworkScanner.Device>()
                .OrderBy(d => _devices.IndexOf(d)).ToList();

    /// <summary>Clipboard access can fail when another process holds it open.
    /// Recorded rather than shown - a copy that did not happen is visible the
    /// moment the user pastes.</summary>
    private static void CopyText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try { Clipboard.SetText(text); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("Clipboard", ex); }
    }

    /// <summary>One value per selected device, one per line. Empty values are
    /// skipped rather than copied as blank lines - a device with no vendor match
    /// should not leave a gap in a list of vendors.</summary>
    private void CopyDeviceField(Func<NetworkScanner.Device, string> field) =>
        CopyText(string.Join(Environment.NewLine,
            SelectedDevices().Select(field).Where(v => !string.IsNullOrWhiteSpace(v))));

    private void CopyDeviceIp_Click(object sender, RoutedEventArgs e) => CopyDeviceField(d => d.Ip);
    private void CopyDeviceMac_Click(object sender, RoutedEventArgs e) => CopyDeviceField(d => d.Mac);
    private void CopyDeviceVendor_Click(object sender, RoutedEventArgs e) => CopyDeviceField(d => d.Vendor);
    private void CopyDeviceHost_Click(object sender, RoutedEventArgs e) => CopyDeviceField(d => d.Host);
    private void CopyDeviceName_Click(object sender, RoutedEventArgs e) => CopyDeviceField(d => d.Name);

    private void CopyDeviceRow_Click(object sender, RoutedEventArgs e)
    {
        var rows = SelectedDevices();
        if (rows.Count == 0) return;
        CopyText(string.Join(Environment.NewLine, rows.Select(DeviceLine)));
    }

    /// <summary>Every device, with a header row, so the scan can be pasted into a
    /// spreadsheet or a ticket as a table.</summary>
    private void CopyAllDevices_Click(object sender, RoutedEventArgs e)
    {
        if (_devices.Count == 0) return;
        CopyText(DeviceHeader + Environment.NewLine
               + string.Join(Environment.NewLine, _devices.Select(DeviceLine)));
    }

    private void DevicesList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
        {
            CopyDeviceRow_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && DevicesList.SelectedItem is NetworkScanner.Device d)
        {
            ShowDevice(d);
            e.Handled = true;
        }
    }

    // ---------------------------------------------- one device, and its block (0.99.279)
    private NetworkScanner.Device? _device;   // what the panel shows; null while it is closed
    private (List<string> Addresses, string WhyNot)? _deviceSeen;
    private bool _deviceBusy;
    private List<BlockedDeviceRow> _blockedDevices = new();
    private int _deviceChanges = -1;
    private (string Ip, string Url) _deviceWeb = ("", "");
    private readonly SeenDevices _seenDevices = new(SeenDevices.DefaultPath);

    private void Device_Open(object sender, MouseButtonEventArgs e)
    {
        // Not the heading or the scroll bar.
        if (e.OriginalSource is DependencyObject at && ItemsControl.ContainerFromElement(DevicesList, at) is ListViewItem { Content: NetworkScanner.Device d }) ShowDevice(d);
    }

    private void DeviceDetails_Click(object sender, RoutedEventArgs e)
    {
        if (DevicesList.SelectedItem is NetworkScanner.Device d) ShowDevice(d);
    }

    /// <summary>While the panel is open it follows the selection. It stays when a row is replaced.</summary>
    private void Device_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (_device != null && DevicesList.SelectedItem is NetworkScanner.Device d && d != _device) ShowDevice(d);
    }

    private void DevicePanel_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _device == null) return;
        CloseDevice();
        e.Handled = true;
    }

    private void DevicePanelClose_Click(object sender, RoutedEventArgs e) => CloseDevice();

    private void CloseDevice()
    {
        bool inside = DevicePanel.IsKeyboardFocusWithin;
        _device = null;
        DevicePanel.Visibility = Visibility.Collapsed;
        if (!inside) return;
        if (DevicesList.SelectedItem is { } row && DevicesList.ItemContainerGenerator.ContainerFromItem(row) is ListViewItem item) item.Focus();
        else DevicesList.Focus();
    }

    private async void ShowDevice(NetworkScanner.Device d)
    {
        bool other = _device?.Mac != d.Mac;
        _device = d;
        if (other) _deviceSeen = null;
        RefreshDevice();
        DevicePanel.Visibility = Visibility.Visible;
        LookForWebPage(d);
        if (d.Mac.Length == 0) return;
        try
        {
            var seen = await System.Threading.Tasks.Task.Run(() => LanProbe.About(d.Mac));
            if (_device?.Mac != d.Mac) return;
            _deviceSeen = seen;
            RefreshDevice();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("ShowDevice", ex); }
    }

    /// <summary>One connection to port 80 and one to 443, closed again: only for the device whose details are opened.</summary>
    private async void LookForWebPage(NetworkScanner.Device d)
    {
        if (d.Ip.Length == 0 || _deviceWeb.Ip == d.Ip || _blockedDevices.Exists(b => b.Mac == d.Mac)) return;
        try
        {
            string url = await DeviceWeb.FindAsync(d.Ip);
            if (_device?.Ip != d.Ip) return;
            _deviceWeb = (d.Ip, url);
            RefreshDevice();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("LookForWebPage", ex); }
    }

    private void RefreshDevice()
    {
        if (_device is not { } d) return;
        var card = DeviceCard.Of(d, _blockedDevices.Find(b => b.Mac == d.Mac), _deviceSeen,
            d.Mac.Length == 0 ? new() : _devices.Where(x => x.Mac == d.Mac && x.Ip.Length > 0).Select(x => x.Ip).ToList(), _lastConns, _deviceBusy,
            _seenDevices?.Of(d.Mac), _deviceWeb.Ip == d.Ip ? _deviceWeb.Url ?? "" : "");
        if (DevicePanel.DataContext is DeviceCard was)
        {
            // The same lists again: a button in them keeps the keyboard focus.
            if (was.Facts.SequenceEqual(card.Facts)) card = card with { Facts = was.Facts };
            if (was.Talking.SequenceEqual(card.Talking)) card = card with { Talking = was.Talking };
            if (card == was) return;
        }
        DevicePanel.DataContext = card;
    }

    private void DeviceFact_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DeviceFact fact }) return;
        if (fact.Action == "Open") OpenLink(fact.Value);
        else if (fact.Action == "Edit") { if (_device is { } d) EditDeviceNote(d); }
        else CopyText(fact.Value.Replace("\n", Environment.NewLine));
    }

    private async void DeviceBlock_Click(object sender, RoutedEventArgs e)
    {
        if (_device is not { } d || _deviceBusy || DevicePanel.DataContext is not DeviceCard card || !RequireEngine()) return;
        _deviceBusy = true;
        RefreshDevice();
        try
        {
            string name = DeviceCard.NameOf(d);
            await System.Threading.Tasks.Task.Run(() => { if (card.Blocked) _firewall.UnblockDevice(d.Mac); else _firewall.BlockDevice(d.Mac, name); });
        }
        catch (Services.Remote.SettingsLockedException) { }   // approval not given: nothing changed
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            _deviceBusy = false;
            LoadBlockedDevices();
            RefreshDevice();
            if (_device is { } now) LookForWebPage(now);   // allowed again, it may have one
        }
    }

    /// <summary>With every snapshot: the list again only when the engine says one changed.</summary>
    private void ShowDevices()
    {
        if (PanelNetwork.Visibility != Visibility.Visible || !_engineReady || _serviceLost) return;
        if (_firewall.DeviceChanges != _deviceChanges) LoadBlockedDevices();
        RefreshDevice();
    }

    private void LoadBlockedDevices()
    {
        if (!_engineReady || _serviceLost) return;
        try
        {
            int changes = _firewall.DeviceChanges;   // before the list: a change meanwhile is asked for again
            _blockedDevices = _firewall.GetBlockedDevices();
            _deviceChanges = changes;
            PutBlockedDevices();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("LoadBlockedDevices", ex); }
    }

    /// <summary>Blocked devices are in the list without a scan: it is where they are allowed again.</summary>
    private void PutBlockedDevices()
    {
        foreach (var d in _devices.ToList()) PutDevice(d);
        foreach (var b in _blockedDevices)
            if (!_devices.Any(d => d.Mac == b.Mac && !d.Unscanned)) PutDevice(NetworkScanner.Device.Of(b));
    }

    private void DeviceNoteMenu_Click(object sender, RoutedEventArgs e)
    {
        if (DevicesList.SelectedItem is NetworkScanner.Device d) EditDeviceNote(d);
    }

    private void EditDeviceNote(NetworkScanner.Device d)
    {
        if (string.IsNullOrWhiteSpace(d.Mac)) return;

        string current = _firewall.GetDeviceNote(d.Mac);
        string who = d.Name.Length > 0 ? d.Name
                   : d.Vendor.Length > 0 ? d.Vendor
                   : d.Host.Length > 0 ? d.Host
                   : d.Ip;

        string prompt =
            $"Note for {who}\n{d.Ip}  -  {d.Mac}\n\n"
            + "The note is saved against this device's MAC address, so it stays "
            + "with the device even if your router gives it a different IP.";

        if (d.MacIsRandom)
            prompt += "\n\nThis device uses a RANDOMISED MAC address - many phones "
                    + "and some laptops do by default. That address is stable while "
                    + "the device stays on this network, but if it re-randomises the "
                    + "device will appear as a new one and this note will not follow "
                    + "it. Turn off private or randomised Wi-Fi addressing on the "
                    + "device if you want the note to persist.";

        var dlg = new NoteWindow(prompt, current) { Owner = this };
        if (dlg.ShowDialog() != true) return;

        try
        {
            _firewall.SetDeviceNote(d.Mac, dlg.Note);
            // Replace in place so the column updates without a rescan; the record
            // is immutable, which is why this is a swap rather than an assignment.
            // Found by address: a scan may have put its name in since (0.99.278).
            if (_devices.FirstOrDefault(x => x.Ip == d.Ip && x.Mac == d.Mac) is { } row) PutDevice(row with { Note = dlg.Note.Trim() });
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("DeviceNote", ex);
            ShowError(ex);
        }
    }

    private async void DownloadOui_Click(object sender, RoutedEventArgs e)
    {
        if (OuiBtn == null) return;
        OuiBtn.IsEnabled = false;
        string was = (string)OuiBtn.Content;
        OuiBtn.Content = "Downloading...";
        try
        {
            var (written, message) = await Services.OuiService.DownloadAsync(OuiCachePath);
            if (written > 0)
            {
                _oui.LoadFromFile(OuiCachePath);
                Services.NetworkScanner.Oui = _oui;
                RefreshOuiStatus();
                Services.DiagnosticLog.Log($"MAC vendor registry: {message} "
                                         + $"{_oui.Count:N0} prefixes loaded.");
                // Re-scan so the column fills without the user having to ask twice.
                if (_devices.Count > 0) ScanNetwork_Click(this, new RoutedEventArgs());
            }
            ThemedMessageBox.Show(message, "Vendor database",
                MessageBoxButton.OK,
                written > 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("DownloadOui", ex);
            ThemedMessageBox.Show($"Could not download the vendor database: {ex.Message}",
                "Vendor database", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            OuiBtn.Content = was;
            OuiBtn.IsEnabled = true;
        }
    }

    /// <summary>The device's row, in place, so that the other rows keep their selection and the
    /// list its position; a new one in the order of the addresses.</summary>
    private void PutDevice(NetworkScanner.Device d)
    {
        var blocked = _blockedDevices?.Find(b => b.Mac == d.Mac);
        d = d with { Blocked = blocked != null, New = _seenDevices?.IsNew(d.Mac, DateTime.UtcNow) == true, Name = d.Name.Length == 0 && blocked != null ? blocked.Name : d.Name,
                     Note = d.Unscanned && d.Note.Length == 0 && _firewall != null ? _firewall.GetDeviceNote(d.Mac) : d.Note };
        int i = 0;
        while (i < _devices.Count && !_devices[i].SameRow(d)) i++;
        if (i < _devices.Count)
        {
            var was = _devices[i];
            if (was == d) return;
            bool selected = DevicesList?.SelectedItem is NetworkScanner.Device s && s == was;
            if (_device == was) _device = d;
            if (was.RowOrder == d.RowOrder) _devices[i] = d;
            else { _devices.RemoveAt(i); Insert(); }
            if (selected) DevicesList!.SelectedItem = d;
        }
        else Insert();

        void Insert()
        {
            int at = 0;
            while (at < _devices.Count && _devices[at].RowOrder.CompareTo(d.RowOrder) < 0) at++;
            _devices.Insert(at, d);
        }
    }

    /// <summary>The radar is there while a scan runs. Then the list slides up into its place in
    /// 200 ms, moved as drawn, not laid out again.</summary>
    private void ShowRadar(bool on)
    {
        if (on) { ScanStage.Visibility = Visibility.Visible; ScanRadar.Start(); return; }
        ScanRadar.Stop();
        double from = ScanStage.IsVisible ? ScanStage.ActualHeight : 0;
        ScanStage.Visibility = Visibility.Collapsed;
        if (Animations && from > 0)
            DevicesShift.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(200))
                { DecelerationRatio = 0.7, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
    }

    private async void ScanNetwork_Click(object sender, RoutedEventArgs e)
    {
        if (!ScanBtn.IsEnabled) return;   // one at a time: the search box and the vendor download ask for one too
        bool scanFinished = false;   // see the callback below
        var started = DateTime.UtcNow;
        try
        {
            ScanBtn.IsEnabled = false;
            ScanBtn.Content = "Scanning...";
            _devices.Clear();
            PutBlockedDevices();
            // The one table with a real lifecycle: a scan takes seconds and can
            // fail. Everything else here populates in one pass, so it stays on
            // Ready - claiming a loading state that lasts a frame would add a
            // flicker and describe nothing.
            GunWall.Controls.Table.SetPhase(DevicesList, GunWall.Controls.TablePhase.Loading);
            if (NetworkSubtitle != null) NetworkSubtitle.Text = "Scanning your local network...";
            if (!_oui.Loaded && System.IO.File.Exists(OuiCachePath))
                await System.Threading.Tasks.Task.Run(LoadVendorDatabase);   // first scan: loaded now (0.99.233)

            // Devices arrive through BeginInvoke, so the last one can be queued just before the
            // scan returns and handled just AFTER the "Found" line below - leaving "Scanning..."
            // on screen for good (seen in 0.99.184). What lands after the end is dropped.
            _deviceWeb = ("", "");   // an address may be somebody else's by now
            var there = new HashSet<string>(); int named = 0;
            ShowRadar(true);
            var found = await NetworkScanner.ScanAsync(d => Dispatcher.BeginInvoke(() =>
            {
                if (scanFinished) return;
                _seenDevices.Found(d.Mac, started);
                PutDevice(d);
                if (!there.Add(d.Ip)) named++;
                ScanRadar.Add(d.Ip, d.Kind == "Gateway");
                GunWall.Controls.Table.SetPhase(DevicesList, GunWall.Controls.TablePhase.Ready);
                if (NetworkSubtitle != null) NetworkSubtitle.Text = $"Scanning... {there.Count} found, names checked for {named}.";
            }));
            scanFinished = true;

            foreach (var d in found) { _seenDevices.Found(d.Mac, started); PutDevice(d); }
            _seenDevices.ScanDone(started);
            GunWall.Controls.Table.SetPhase(DevicesList, GunWall.Controls.TablePhase.Ready);
            if (NetworkSubtitle != null)
                NetworkSubtitle.Text = $"Found {found.Count} device(s) on your local network.";
        }
        catch (Exception ex)
        {
            // Section 10: say what is STILL TRUE before what is broken. Someone
            // reading a failure on a firewall needs to know whether they are
            // exposed before they need to know which call threw, and the mono
            // line is a code to paste rather than a raw exception.
            scanFinished = true;     // a late "100%" must not cover the error line either
            // Blocked devices stay in sight: here is where they are allowed again.
            GunWall.Controls.Table.SetPhase(DevicesList, _devices.Count > 0 ? GunWall.Controls.TablePhase.Ready : GunWall.Controls.TablePhase.Error);
            GunWall.Controls.Table.SetErrorText(DevicesList,
                "Your firewall rules are unaffected and still enforcing - this is the " +
                "local network scan only. It needs ARP and ICMP, which some networks " +
                "and security software block.");
            GunWall.Controls.Table.SetErrorCode(DevicesList,
                $"SCAN-{ex.GetType().Name}  ·  {DateTime.Now:HH:mm:ss}");
            if (NetworkSubtitle != null) NetworkSubtitle.Text = "Scan could not finish.";
        }
        finally
        {
            ShowRadar(false);
            ScanBtn.IsEnabled = true;
            ScanBtn.Content = "Scan network";
        }
    }

    // ================================================================ profiles
    private void RefreshProfilesCombo()
    {
        if (ProfilesCombo == null) return;
        var sel = ProfilesCombo.SelectedItem as string;
        ProfilesCombo.ItemsSource = null;
        ProfilesCombo.ItemsSource = _firewall.ListProfiles();
        if (sel != null) ProfilesCombo.SelectedItem = sel;
    }

    // ---------------------------------------------- Windows Firewall integration
    private void RefreshWinFwStatus()
    {
        if (WinFwStatus == null) return;
        try
        {
            var s = WindowsFirewallService.GetState();
            if (s.Domain == null && s.Private == null && s.Public == null)
            {
                WinFwStatus.Text = "Windows Firewall status: unavailable.";
                return;
            }
            string On(bool? b) => b == null ? "?" : (b.Value ? "On" : "Off");
            WinFwStatus.Text = s.AllOff
                ? "Windows Firewall is OFF on all profiles."
                : $"Windows Firewall - Domain: {On(s.Domain)}, Private: {On(s.Private)}, Public: {On(s.Public)}.";
        }
        catch { WinFwStatus.Text = "Windows Firewall status: unavailable."; }
    }

    private void WinFwRefresh_Click(object sender, RoutedEventArgs e) => RefreshWinFwStatus();

    // ---------------------------------------------- filtering DNS
    private void RefreshDnsCombo()
    {
        if (DnsCombo == null) return;
        if (DnsCombo.Items.Count == 0)
            foreach (var p in Services.DnsService.All)
                DnsCombo.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Key });
        string cur = _firewall.CurrentDnsProvider;
        foreach (ComboBoxItem it in DnsCombo.Items)
            if ((it.Tag as string) == cur) { DnsCombo.SelectedItem = it; break; }
        if (DnsCombo.SelectedItem == null && DnsCombo.Items.Count > 0) DnsCombo.SelectedIndex = 0;
    }

    // ===== §5 custom blocklist file =====
    private async void ChooseCustomList_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select a custom blocklist file",
            Filter = "Blocklist / hosts files (*.txt;*.hosts)|*.txt;*.hosts|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            int n = await SendCustomListAsync(dlg.FileName);
            if (n < 0) return;
            _firewall.RebuildHostsBlock(); // fold the new domains into the active hosts block
            UpdateCustomListStatus();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ClearCustomList_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _firewall.SetCustomListDomains("", Array.Empty<string>(), first: true, last: true);
            _firewall.RebuildHostsBlock(); // drop the custom domains from the hosts block
            UpdateCustomListStatus();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>
    /// Reads a custom blocklist file as the signed-in user and sends its domains to
    /// the engine in parts (0.99.215). The engine - the background service in
    /// service mode, running as SYSTEM - keeps its own copy and never opens a file
    /// the window chose. Returns the number of domains, or -1 if the file could not
    /// be read (already said so).
    /// </summary>
    private async System.Threading.Tasks.Task<int> SendCustomListAsync(string path)
    {
        List<string>? domains = await System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in System.IO.File.ReadLines(path))
                {
                    string d = FirewallManager.CleanDomainLine(raw);
                    if (FirewallManager.IsPlainDomain(d)) set.Add(d);
                    if (set.Count > FirewallManager.CustomListMaxDomains) break;
                }
                return set.ToList();
            }
            catch (Exception ex) { Services.DiagnosticLog.LogException("CustomList.Read", ex); return null; }
        });
        if (domains == null)
        {
            ThemedMessageBox.Show("GunWall could not read that file.", "GunWall", MessageBoxButton.OK, MessageBoxImage.Warning);
            return -1;
        }
        if (domains.Count > FirewallManager.CustomListMaxDomains)
        {
            ThemedMessageBox.Show($"That list has more than {FirewallManager.CustomListMaxDomains:N0} domains - too many to use.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Warning);
            return -1;
        }
        if (domains.Count == 0)
            return _firewall.SetCustomListDomains(path, domains, first: true, last: true);
        // Parts bounded by count AND size: the engine pipe takes 1 MB a message,
        // and 25,000 long names would not fit.
        const int MaxPartChars = 512 * 1024;
        int n = 0, i = 0;
        bool first = true;
        while (i < domains.Count)
        {
            int start = i, chars = 0;
            while (i < domains.Count && i - start < FirewallManager.CustomListMaxChunk
                   && chars + domains[i].Length + 3 <= MaxPartChars)
            { chars += domains[i].Length + 3; i++; }
            var part = domains.GetRange(start, i - start);
            n = _firewall.SetCustomListDomains(path, part, first, last: i >= domains.Count);
            first = false;
        }
        return n;
    }

    /// <summary>At start: the chosen file changed since it was last sent (edited by
    /// hand, or updated by another tool) - send it again (0.99.215). Before, the
    /// engine re-read the file itself at every start.</summary>
    private async void RefreshCustomListIfChanged()
    {
        try
        {
            if (!_engineReady) return;
            string path = _firewall.CustomListPath;
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return;
            if (System.IO.File.GetLastWriteTimeUtc(path) <= _firewall.CustomListImportedUtc) return;
            // Replacing the list can remove domains - a loosening change. Not asked
            // for without the person (0.99.230): with Protect settings locked it would
            // be an administrator prompt out of nowhere. Said once; reloaded from the
            // Security page, or here on a later start once unlocked.
            if (Remote && _firewall.ProtectSettings && _firewall.SettingsUnlockSecondsLeft() <= 0)
            {
                Services.DiagnosticLog.Log("Custom blocklist: the file changed, but Protect settings is locked - not re-read automatically.");
                Notify("info", "Your custom blocklist file changed",
                       "Protect settings is on, so GunWall did not re-read it by itself. Load it again on the Security page.", "rules");
                return;
            }
            int n = await SendCustomListAsync(path);
            if (n < 0) return;
            _firewall.RebuildHostsBlock();
            UpdateCustomListStatus();
            Services.DiagnosticLog.Log($"Custom blocklist: the file changed since it was last read - {n:N0} domain(s) sent again.");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("RefreshCustomList", ex); }
    }

    private bool _customListWarned;

    private void UpdateCustomListStatus()
    {
        if (CustomListStatus == null) return;
        string path = _firewall.CustomListPath;
        if (string.IsNullOrEmpty(path))
        {
            CustomListStatus.Text = "No custom list selected.";
        }
        else
        {
            int n = _firewall.CustomDomainCount;
            // Loaded is not blocked (0.99.235), and blocked means by NAME (0.99.238):
            // Windows' hosts file, or - when that cannot be written - Windows' DNS
            // policy. The engine reports which, and why when it is neither.
            string mode = "", detail = "";
            try
            {
                var parts = (_firewall.CustomListEnforcement() ?? "").Split('|', 2);
                mode = parts[0]; detail = parts.Length > 1 ? parts[1] : "";
            }
            catch { }
            string state = n == 0 ? "" : mode switch
            {
                "hosts" => "  -  blocking (Windows' hosts file)",
                "dns-policy" => "  -  blocking (Windows' DNS policy; the hosts file could not be changed). A browser using its own secure DNS is not covered",
                "none" => "  -  NOT blocking: " + (detail.Length > 0 ? detail : "neither the hosts file nor Windows' DNS policy could be changed"),
                _ => "  -  checking...",
            };
            int allowed = _firewall.BlocklistExclusions(SiteBlock.Custom).Count;
            if (allowed > 0) state += $"  -  {allowed:N0} allowed from a notice (Clear, then choose the list again, to block them)";
            CustomListStatus.Text = $"{n:N0} domain(s) loaded from {System.IO.Path.GetFileName(path)}{state}  -  {path}";
            if (n > 0 && mode == "none" && !_customListWarned)
            {
                _customListWarned = true;
                Notify("warn", "Your custom blocklist is not blocking anything",
                       $"GunWall could not block its {n:N0} domain(s): {(detail.Length > 0 ? detail : "the hosts file and Windows' DNS policy both refused the change")}. "
                       + "Security software that protects these settings usually has an exclusion list - add GunWall to it, then load the list again.",
                       "rules");
            }
            // Windows takes a second or two to apply DNS policy rules: look again.
            if (n > 0 && (mode == "pending" || mode == "") && _customStatusRetries < 6)
            {
                _customStatusRetries++;
                var again = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                again.Tick += (_, _) => { again.Stop(); UpdateCustomListStatus(); };
                again.Start();
            }
            else if (mode is "hosts" or "dns-policy" or "none") _customStatusRetries = 0;
        }
    }
    private int _customStatusRetries;

    // ===== §1 entity rules (country / continent / ASN blocking) =====
    private readonly RangeObservableCollection<EntityRule> _entityRules = new();
    private string _entityAppPath = "";

    private void RefreshEntityRules()
    {
        if (EntityRuleList == null) return;
        if (EntityRuleList.ItemsSource != _entityRules) EntityRuleList.ItemsSource = _entityRules;
        _entityRules.ReplaceAll(_firewall.EntityRules);
        UpdateEntityStatus();
    }

    private void UpdateEntityStatus()
    {
        if (EntityStatus == null) return;
        string geo = _firewall.GeoIpApiActive
            ? "GeoIP via API server."
            : _firewall.GeoIpLoaded
                ? $"GeoIP ready ({_firewall.GeoIpRangeCount:N0} IPv4 + "
                  + $"{_firewall.GeoIpRangeCountV6:N0} IPv6 ranges)."
                : "GeoIP not loaded - choose a source in Settings to enable matching.";
        int active = _firewall.EntityReactiveBlockCount;
        EntityStatus.Text = active > 0 ? $"{geo}  {active} active block(s)." : geo;
    }

    private void EntityChooseApp_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Limit this rule to an application",
            Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;
        _entityAppPath = dlg.FileName;
        if (EntityAppLabel != null)
            EntityAppLabel.Text = "Applies to: " + Services.ShownName.Safe(System.IO.Path.GetFileName(_entityAppPath));
    }

    private void EntityAllApps_Click(object sender, RoutedEventArgs e)
    {
        _entityAppPath = "";
        if (EntityAppLabel != null) EntityAppLabel.Text = "Applies to: All apps";
    }

    private void EntityAddRule_Click(object sender, RoutedEventArgs e)
    {
        string type = (EntityTypeCombo?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "country";
        string value = (EntityValueBox?.Text ?? "").Trim();
        if (value.Length == 0)
        {
            ThemedMessageBox.Show("Enter a value to block (e.g. RU, EU, or AS13335).",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        // Normalise: country / continent codes are upper-case; ASN keeps the user's text.
        if (type is "country" or "continent") value = value.ToUpperInvariant();

        _firewall.AddEntityRule(new EntityRule
        {
            AppPath = _entityAppPath,
            Type = type,
            Value = value
        });
        if (EntityValueBox != null) EntityValueBox.Text = "";
        RefreshEntityRules();
        SayNotYet();
    }

    private void EntityRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string id && id.Length > 0)
        {
            _firewall.RemoveEntityRule(id);
            RefreshEntityRules();
        }
    }

    private void EntityClearBlocks_Click(object sender, RoutedEventArgs e)
    {
        _firewall.ClearEntityReactiveBlocks();
        UpdateEntityStatus();
    }

    private void DnsApply_Click(object sender, RoutedEventArgs e)
    {
        if (DnsCombo?.SelectedItem is not ComboBoxItem it || it.Tag is not string key) return;
        var preset = Services.DnsService.ByKey(key);
        if (key != "auto")
        {
            var ask = ThemedMessageBox.Show(
                $"Set DNS to {preset.Name} on all active adapters?\n\n" +
                "You can return to your network's automatic DNS here at any time.",
                "Apply filtering DNS", MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (ask != MessageBoxResult.OK) { RefreshDnsCombo(); return; }
        }
        try
        {
            int n = _firewall.SetDnsProvider(key);
            if (DnsStatus != null)
                DnsStatus.Text = n > 0
                    ? $"{preset.Name} applied to {n} adapter(s)."
                    : "No active adapters were changed (the command may have been blocked).";
            BuildBlocklistCatUi(); // the Ads toggle mirrors the AdGuard DNS selection
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void WinFwOff_Click(object sender, RoutedEventArgs e)
    {
        var ask = ThemedMessageBox.Show(
            "Turn off Windows Defender Firewall for all network profiles?\n\n" +
            "GunWall will keep protecting you, but turning the Windows firewall back on " +
            "later is recommended if you stop using GunWall.",
            "Turn off Windows Firewall", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (ask == MessageBoxResult.OK) await SwitchWindowsFirewall(false);
    }

    private async void WinFwOn_Click(object sender, RoutedEventArgs e) => await SwitchWindowsFirewall(true);

    /// <summary>As administrator (0.99.260): the window has no such rights since 0.99.229,
    /// and Windows refused the command. Returns what to say, "" when it worked.</summary>
    private async Task<string> SwitchWindowsFirewall(bool on)
    {
        string said = NotDone(await RunAsAdmin(on ? "winfw-on" : "winfw-off"));
        try { if (said.Length == 0) _firewall.EventLog($"Windows Firewall turned {(on ? "on" : "off")}"); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("SwitchWindowsFirewall", ex); }
        RefreshWinFwStatus();
        if (said.Length > 0 && WinFwStatus != null) WinFwStatus.Text += " " + said;
        return said;
    }

    /// <summary>One of <see cref="Services.Elevation.Tasks"/>, here when the window is
    /// elevated and otherwise in a second GunWall that Windows asks about.</summary>
    private static Task<int> RunAsAdmin(string task) => Task.Run(() => Services.Elevation.IsElevated
        ? App.RunElevatedTask(task)
        : Services.Elevation.RunSelfElevated("--elevated " + task, TimeSpan.FromSeconds(60)));

    private static string NotDone(int code) =>
        code == 0 ? "" : code == Services.Elevation.Cancelled ? "Not changed - administrator approval was declined." : $"Not changed (code {code}).";

    private void WinFwImport_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        var ask = ThemedMessageBox.Show(
            "Import the BLOCK rules from Windows Firewall as GunWall blocks?\n\n" +
            "(Allow rules are skipped, since GunWall allows by default.)",
            "Import Windows Firewall rules", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (ask != MessageBoxResult.OK) return;
        try
        {
            int n = _firewall.ImportWindowsFirewallRules();
            RebuildAppsList();
            if (WinFwImportStatus != null)
                WinFwImportStatus.Text = n > 0
                    ? $"Imported {n} blocked program(s)."
                    : "No new block rules with a program path were found.";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ---------------------------------------------- versioned backups
    private void RefreshBackupsCombo()
    {
        if (BackupsCombo == null) return;
        BackupsCombo.Items.Clear();
        foreach (var (name, when) in _firewall.ListBackups())
            BackupsCombo.Items.Add(new ComboBoxItem
            {
                Content = when.ToString("ddd dd MMM yyyy, h:mm tt"),
                Tag = name
            });
        if (BackupsCombo.Items.Count > 0) BackupsCombo.SelectedIndex = 0;
    }

    private void BackupNow_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _firewall.CreateBackup();
            RefreshBackupsCombo();
            if (BackupStatus != null) BackupStatus.Text = "Backup created.";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void RestoreBackup_Click(object sender, RoutedEventArgs e)
    {
        if (BackupsCombo?.SelectedItem is not ComboBoxItem item || item.Tag is not string name)
        {
            if (BackupStatus != null) BackupStatus.Text = "Select a backup to restore.";
            return;
        }
        try
        {
            if (ReviewProfile(_engineLocal.BackupPath(name), $"Restore the backup of {item.Content}?", "Restore") is not { } json) return;
            int n = 0;
            await OffWindow(() => n = _firewall.ImportProfileJson(json));
            RefreshAfterProfileChange();
            if (BackupStatus != null) BackupStatus.Text = $"Restored ({n} app rules).";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _firewall.SaveProfile(NewProfileName.Text);
            NewProfileName.Clear();
            RefreshProfilesCombo();
            if (ProfileStatus != null) ProfileStatus.Text = "Profile saved.";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void LoadProfile_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesCombo.SelectedItem is not string name)
        {
            if (ProfileStatus != null) ProfileStatus.Text = "Select a profile to load.";
            return;
        }
        try
        {
            if (ReviewProfile(_engineLocal.ProfilePath(name), $"Load \"{name}\"?", "Load") is not { } json) return;
            int n = 0;
            await OffWindow(() => n = _firewall.ImportProfileJson(json));
            RefreshAfterProfileChange();
            if (ProfileStatus != null) ProfileStatus.Text = $"Loaded '{name}' ({n} rules).";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesCombo.SelectedItem is not string name) return;
        try
        {
            _firewall.DeleteProfile(name);
            RefreshProfilesCombo();
            if (ProfileStatus != null) ProfileStatus.Text = $"Deleted '{name}'.";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void LockdownButton_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        try
        {
            bool on = !_firewall.LockdownEngaged;
            await OffWindow(() => _firewall.SetLockdown(on));
            SyncLockdownButton();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void RemoveAll_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireEngine()) return;
        var answer = ThemedMessageBox.Show(
            "Remove every GunWall filter and clear all saved rules?\n\n" +
            "Your settings are kept. Rules cannot be brought back.",
            "GunWall", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            // Both halves, because the confirmation above says both: "Remove
            // every GunWall filter and clear all saved rules?". The command-line
            // --unblock path calls only the first - see App.xaml.cs.
            bool complete = _firewall.RemoveAllFiltering();
            _firewall.ClearStore();
            // Clearing the store turns protection OFF; until 0.99.189 only the
            // lockdown button and the Applications list were redrawn, so the
            // protection switch, sidebar and Overview kept saying "Protected"
            // until clicked (reported from use).
            RefreshAfterProfileChange();
            // Report what actually happened. "Some filters were kept, they are
            // inactive" was the old message and it was wrong: four kept filters
            // were a condition-less BLOCK, and they were the reason a machine had
            // no network with protection off. A reset that cannot finish has to
            // say so in terms the reader can act on.
            var purge = _firewall.LastPurge;
            string detail = purge is null
                ? ""
                : $"\n\nSwept the sublayer in {purge.Value.Passes} pass(es): "
                  + $"{purge.Value.Removed} filter(s) removed"
                  + (purge.Value.Failed > 0
                        ? $", {purge.Value.Failed} would not delete" : "")
                  + (purge.Value.Remaining < 0
                        ? ", remaining count unknown (the final listing failed)."
                        : $", {purge.Value.Remaining} remaining.");

            ThemedMessageBox.Show(
                complete
                    ? "All GunWall filtering removed. This machine is back to Windows "
                      + "defaults." + detail
                    : "GunWall's own filters and saved rules are gone, but the sublayer "
                      + "could not be removed - filters remain in it that this "
                      + "installation cannot delete." + detail
                      + "\n\nRESTART THE MACHINE. GunWall's filters are not persistent, "
                      + "so a reboot clears anything still in there. If the network is "
                      + "still wrong after a restart, it is not GunWall.",
                "GunWall", MessageBoxButton.OK,
                complete ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private bool _suppressModeEvent;
    private bool _settingsDirty;

    /// <summary>
    /// The prominent "Enable Firewall" action. Toggles full network control
    /// (whitelist takeover): when enabled, every app is blocked except those
    /// you allow. This is the same protective engine the Settings mode selects,
    /// surfaced as a one-click button.
    /// </summary>
    private async void EnableFirewall_Click(object sender, RoutedEventArgs e)
    {
        if (RequireEngine()) await SetProtectionAsync(!_firewall.StrictMode);
    }

    private async Task SetProtectionAsync(bool turningOn)
    {
        if (turningOn)
        {
            // GunWall's own dialog, like every other prompt (0.99.182). This used
            // WPF UI's message box, which was themed but looked different from
            // the rest - at the single most important moment.
            var answer = ThemedMessageBox.Show(
                "GunWall will take full control of this PC's network.\n\n" +
                "Every application is blocked until you allow it. Core Windows " +
                "networking - DNS, DHCP and loopback - stays on automatically, but " +
                "everything else, including your browser, will need an Allow. You " +
                "will be prompted as each one asks, or you can decide in advance " +
                "on the Apps page.",
                "Enable protection", MessageBoxButton.OKCancel, MessageBoxImage.Warning,
                "Enable protection", "Cancel");
            if (answer != MessageBoxResult.OK)
            {
                // A ToggleSwitch has already moved by the time Click is raised,
                // so returning here leaves it showing "on" while protection is
                // off - the interface lying about the single state that matters
                // most. Put it back to what the firewall actually reports.
                SyncFirewallToggle();
                return;
            }
        }

        EnableFirewallButton.IsEnabled = false;   // one press at a time while the service works
        try
        {
            await OffWindow(() => _firewall.SetStrictMode(turningOn));
            SyncFirewallToggle();
            UpdateSnoozeUi();   // switching protection ends a running pause
            RebuildAppsList();
            // After the state is applied and the indicator has been repainted,
            // so the pulse confirms what actually happened rather than what was
            // requested.
            if (turningOn) PulseProtection();
        }
        catch (Exception ex) { SyncFirewallToggle(); ShowError(ex); }
        finally { EnableFirewallButton.IsEnabled = true; }
    }

    /// <summary>
    /// A short pulse on the protection indicator when the firewall is switched
    /// on. Turning protection on is the most consequential thing this window
    /// does, and it currently happens with no acknowledgement at all - the
    /// switch moves and nothing else confirms it took effect. A brief scale and
    /// fade on the shield gives the action a result you can see.
    ///
    /// Deliberately only on the way ON. Celebrating the removal of protection
    /// would be the wrong signal, and motion that fires in both directions
    /// stops meaning anything.
    /// </summary>
    private void PulseProtection()
    {
        try
        {
            if (PostureDot == null) return;

            var scale = new System.Windows.Media.ScaleTransform(1, 1);
            PostureDot.RenderTransformOrigin = new Point(0.5, 0.5);
            PostureDot.RenderTransform = scale;

            // A single animation that reverses, rather than a key-frame
            // sequence: 1 -> 1.35 -> 1 in 360ms, expressed in one object with
            // no KeyTime involved. Fewer moving parts, and it avoids depending
            // on a namespace this file does not import.
            var grow = new System.Windows.Media.Animation.DoubleAnimation(1.0, 1.35,
                TimeSpan.FromMilliseconds(180))
            {
                AutoReverse = true,
                EasingFunction = new System.Windows.Media.Animation.CubicEase
                { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };

            scale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, grow);
        }
        catch { /* motion is cosmetic - it must never block protection */ }
    }

    /// <summary>
    /// Drives the dashboard hero from real state.
    ///
    /// The design leads the page with a claim about posture, so every part of it
    /// has to be true: the kicker names where the rules actually live, the
    /// sentence states the consequence of the current mode, and the primary
    /// button offers the action that mode is missing. A hero that says
    /// "Protected" while the engine is idle would be worse than no hero.
    /// </summary>
    /// <summary>Fills the dashboard's two lists. Cheap enough to run on the
    /// dashboard tick; both are capped at what the design shows.</summary>
    private void RefreshDashboardLists()
    {
        using var _perf = PerfMonitor.Measure("RefreshDashboardLists");
        try
        {
            if (TopTalkersList != null)
            {
                var top = _stats.TopAppBytes(5);
                long max = top.Count > 0 ? top[0].Bytes : 0;
                var rows = new List<Models.TopTalker>();
                foreach (var (app, bytes) in top)
                    rows.Add(new Models.TopTalker
                    {
                        Name = app,
                        Bytes = bytes,
                        // Width in pixels against the widest row; the template
                        // draws it over a full-width track.
                        BarWidth = max > 0 ? Math.Max(2, 300.0 * bytes / max) : 0,
                        Dominant = max > 0 && bytes >= max * 0.6
                    });
                TopTalkersList.ItemsSource = rows;
                if (TopTalkersEmpty != null)
                    TopTalkersEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            if (TopCountriesList != null)
            {
                var top = _stats.TopCountries(5);
                int max = top.Count > 0 ? top.Max(t => t.Count) : 0;
                var rows = new List<Models.TopCountryRow>();
                foreach (var (code, count) in top)
                    rows.Add(new Models.TopCountryRow
                    {
                        Code = code,
                        Name = GunWall.Services.GeoData.CountryName(code),
                        Count = count,
                        BarWidth = max > 0 ? Math.Max(2, 300.0 * count / max) : 0,
                        Dominant = max > 0 && count >= max * 0.6
                    });
                TopCountriesList.ItemsSource = rows;
                if (TopCountriesEmpty != null)
                    TopCountriesEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            if (RecentDecisionsList != null)
            {
                var recent = new List<PacketLogEntry>();
                foreach (var p in _packets) { recent.Add(p); if (recent.Count == 6) break; }
                RecentDecisionsList.ItemsSource = recent;
                if (RecentDecisionsEmpty != null)
                    RecentDecisionsEmpty.Visibility = recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("RefreshDashboardLists", ex); }
    }

    /// <summary>Opens the packet log from the dashboard's decisions block.</summary>
    // ---------------------------------------------- security check (0.99.260)
    private int _securityAsk;
    private bool _securityFixing;
    private (int Expected, int Missing)? _filtersCounted;

    /// <summary>Reads the facts and shows the card and the Overview's line, when one of the
    /// two is on screen. On opening a page and after a change, never on a timer. The filters
    /// are counted for the Security page only: the engine looks up every one of them.</summary>
    private async void RefreshSecurityCheck()
    {
        bool card = PanelSecurity?.Visibility == Visibility.Visible;
        if (!OnScreen || !(card || PanelDashboard?.Visibility == Visibility.Visible)) return;
        int ask = ++_securityAsk;
        try
        {
            bool engine = _engineReady && !_serviceLost;
            // Not answered means not known, for that line only.
            T? Engine<T>(Func<T> read) where T : struct { try { return engine ? read() : null; } catch { return null; } }
            string? newer = null;
            try { if (engine) newer = ShortVersion(_firewall.PendingUpdateVersion); } catch { }
            var f = new SecurityFacts
            {
                Protecting = Engine(() => _firewall.StrictMode),
                Paused = Engine(() => _firewall.IsSnoozed) == true,
                Lockdown = Engine(() => _firewall.LockdownEngaged) == true,
                PopupAllows = Engine(() => _firewall.PopupDefaultAllow && _firewall.PopupTimeoutSeconds > 0),
                TamperWatch = Engine(() => _firewall.TamperWatchEnabled),
                NewerVersion = newer,
                UsesService = Remote,
                ProtectSettings = Engine(() => _firewall.ProtectSettings),
                NetworkModes = Engine(() => _firewall.NetworkModesEnabled),
            };
            f = await Task.Run(() => f with
            {
                // 1060: no such service. Anything else is no answer.
                ServiceInstalled = BackgroundServiceControl.Sc($"query {BackgroundServiceControl.ServiceName}").Code switch { 0 => true, 1060 => false, _ => null },
                ServiceEnabled = BackgroundServiceControl.IsEnabled(),
                ServiceRunning = BackgroundServiceControl.IsRunning(),
                WindowsFirewall = WindowsFirewallService.GetState(),
            });
            if (ask != _securityAsk) return;
            if (card && engine)
            {
                if (!Remote) await Task.Delay(250);   // counted on this thread there: after the page has arrived
                if (ask != _securityAsk) return;
                (int, int) counted = (0, 0);   // the engine's own answer for "could not look"
                try { await OffWindow(() => { var r = _firewall.CheckIntegrity(repair: false); counted = (r.Expected, r.Missing); }); }
                catch (Exception ex) { Services.DiagnosticLog.LogException("SecurityCheck.Filters", ex); }
                if (ask != _securityAsk) return;
                _filtersCounted = counted;
            }
            if (_filtersCounted is { } c) f = f with { FiltersCounted = true, FiltersExpected = c.Expected, FiltersMissing = c.Missing };
            ShowSecurityCheck(SecurityCheck.Rows(f));
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("RefreshSecurityCheck", ex); }
    }

    private void ShowSecurityCheck(List<SecurityRow> rows)
    {
        var fine = rows.Where(r => r.State == SecurityState.Fine).ToList();
        SecurityOpenList.ItemsSource = rows.Where(r => r.State != SecurityState.Fine).ToList();
        SecurityFineList.ItemsSource = fine;
        SecurityHeadline.Text = SecurityCheck.Headline(rows);
        SecurityDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,
            rows.Any(r => r.State == SecurityState.LookAt) ? "WarnText" : rows.Any(r => r.State == SecurityState.Unknown) ? "TextTertiary" : "AllowText");
        SecurityFineCount.Text = fine.Count == 1 ? "1 check is fine" : $"{fine.Count} checks are fine";
        SecurityFineBar.Visibility = fine.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        MetaSecurity.Content = SecurityCheck.Short(rows);
    }

    private void ShowSecurityFine(bool show)
    {
        SecurityFineList.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        SecurityFineToggle.Content = show ? "Hide" : "Show";
    }

    private void SaySecurity(string text)
    {
        SecurityNote.Text = text;
        SecurityNote.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SecurityFineToggle_Click(object sender, RoutedEventArgs e) => ShowSecurityFine(SecurityFineList.Visibility != Visibility.Visible);

    private void OpenSecurityCheck_Click(object sender, RoutedEventArgs e)
    {
        NavSecurity.IsChecked = true;
        SecurityScroll.ScrollToTop();
    }

    /// <summary>A line's button. Each one only makes protection stricter: the state is set,
    /// never toggled, because the card may be older than the state.</summary>
    private async void SecurityFix_Click(object sender, RoutedEventArgs e)
    {
        // One at a time: a refresh meanwhile draws the button again, enabled.
        if (_securityFixing || e.OriginalSource is not Button { Tag: string key } button) return;
        _securityFixing = true;
        button.IsEnabled = false;
        SaySecurity("");
        try
        {
            switch (key)
            {
                case "protection":
                    if (!RequireEngine()) break;
                    if (_firewall.IsSnoozed) Resume_Click(sender, e);
                    else if (!_firewall.StrictMode) await SetProtectionAsync(true);
                    break;
                case "filters":
                    await OffWindow(() => _firewall.CheckIntegrity(repair: true));
                    break;
                case "service":
                    if (!Remote && _engineLock == null)
                    {
                        // As in Settings: started now, it would run a second engine beside this window.
                        SaySecurity("Not now - this window has not taken the engine from the service yet. Restart GunWall and try again.");
                        break;
                    }
                    int code = await RunAsAdmin("service-on");
                    if (code == 0) await Task.Run(() => { for (int i = 0; i < 20 && !BackgroundServiceControl.IsRunning(); i++) System.Threading.Thread.Sleep(500); });
                    SaySecurity(NotDone(code));
                    RefreshBackgroundServiceUi();
                    if (code == 0 && _serviceLost) _ = ReconnectToServiceAsync();
                    break;
                case "popup":
                    _firewall.SetPopupDefaultAllow(false);
                    ShowSaved(() => PopupDefaultCombo.SelectedIndex = 0);
                    break;
                case "tamper":
                    _firewall.SetTamperWatch(true);
                    ShowSaved(() => TamperWatchCheck.IsChecked = true);
                    break;
                case "winfw":
                    SaySecurity(await SwitchWindowsFirewall(true));
                    break;
                case "update":
                    await InstallUpdateAsync(SaySecurity);
                    break;
                case "protect":
                    _firewall.SetProtectSettings(true);
                    RefreshProtectSettingsUi();
                    break;
                case "networks":
                    _firewall.SetNetworkModes(true);
                    LoadNetworks();
                    break;
            }
        }
        catch (Exception ex) { ShowError(ex); }
        finally { _securityFixing = false; button.IsEnabled = true; }
        Services.DiagnosticLog.Log($"Security check: button of \"{key}\" pressed. {SecurityNote.Text}".TrimEnd());
        RefreshSecurityCheck();
    }

    // ---------------------------------------------- home and public networks (0.99.262)
    private (string Summary, int Changes) _networkShown = ("", 0);

    /// <summary>"Home: name of the network" is the summary; the state is all that fits (0.99.278).</summary>
    private static string NetworkState(string summary) => summary.Split(':')[0];

    /// <summary>The Overview's line, with every snapshot: the engine sends its summary along.
    /// The card is asked for again only when that changed.</summary>
    private void ShowNetworkLine()
    {
        if (_serviceLost) return;
        string now = _firewall.NetworkSummary;
        var shown = (now, _firewall.NetworkChanges);
        if (shown == _networkShown) return;
        _networkShown = shown;
        MetaNetwork.Text = NetworkState(now);
        MetaNetwork.ToolTip = now;
        MetaNetworkLabel.Visibility = MetaNetwork.Visibility = now.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        LoadNetworks();
    }

    private void LoadNetworks()
    {
        if (PanelSecurity?.Visibility != Visibility.Visible || !_engineReady || _serviceLost) return;
        try { ShowNetworks(_firewall.GetNetworks(), _firewall.NetworkModesEnabled); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("LoadNetworks", ex); }
    }

    private void ShowNetworks(NetworkView view, bool on)
    {
        NetworksList.ItemsSource = NetworkModes.Lines(view);
        NetworksNote.Text = view.Note;
        NetworksNote.Visibility = view.Note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        NetworksToggle.Content = on ? "Turn off" : "Turn on";
        NetworksToggle.Tag = !on;
        System.Windows.Automation.AutomationProperties.SetName(NetworksToggle, $"Home and public networks: turn {(on ? "off" : "on")}");
    }

    private bool ChangeNetworks(Action change)
    {
        bool done = false;
        try { if (RequireEngine()) { change(); done = true; } }
        catch (Services.Remote.SettingsLockedException) { }   // approval not given: nothing changed
        catch (Exception ex) { ShowError(ex); }
        LoadNetworks();
        return done;
    }

    private void NetworksToggle_Click(object sender, RoutedEventArgs e)
    {
        // What the button said, not the opposite of now.
        ChangeNetworks(() => _firewall.SetNetworkModes(NetworksToggle.Tag is not false));
        RefreshSecurityCheck();
    }

    private void Network_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not Button { Tag: string key }) return;
        string id = key[(key.IndexOf(':') + 1)..];
        if (key.StartsWith("home:", StringComparison.Ordinal)) MakeHome(id);
        else ChangeNetworks(() => _firewall.MakeNetworkPublic(id));
    }

    private void AlertHome_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) MakeHome(id);
    }

    private void MakeHome(string id)
    {
        if (!ChangeNetworks(() => _firewall.MakeNetworkHome(id))) return;
        // Answered: its button goes from Alerts.
        for (int i = 0; i < _notifications.Count; i++)
            if (_notifications[i] is { } n && n.Network == id)
                _notifications[i] = new AppNotification { Kind = n.Kind, Title = n.Title, Detail = "Marked as home.", Time = n.Time };
    }

    /// <summary>Settings shows what the card saved, without counting it as a change to
    /// apply: Apply writes every box, and an old one would undo the fix.</summary>
    private void ShowSaved(Action set)
    {
        bool was = _suppressModeEvent;
        _suppressModeEvent = true;
        try { set(); } finally { _suppressModeEvent = was; }
    }

    private void OpenPacketLog_Click(object sender, RoutedEventArgs e)
    {
        if (NavPackets != null) NavPackets.IsChecked = true;
    }

    private string _heroSeen = "";

    /// <summary>The heading decrypts itself each time the window opens and when the state changes
    /// (0.99.278), never on a repaint. A fault is said at once. At a start it waits for the first
    /// snapshot: before that the window is still loading and it went unseen (0.99.281).</summary>
    private void ShowHeroTitle(string title)
    {
        bool seen = OnScreen && _lastProcs.Count > 0 && PanelDashboard.Visibility == Visibility.Visible;
        if (title == _heroSeen || !seen && HeroTitle.Text == title) return;
        bool move = Animations && seen && _engineReady && !_serviceLost;
        GunWall.Controls.DecryptText.Play(HeroTitle, title, move);
        _heroSeen = seen ? title : "";
        // Once more from the start when the window has been drawn: while it opens, most of it would pass unseen.
        if (move) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
        {
            if (_heroSeen != title) return;
            GunWall.Controls.DecryptText.Play(HeroTitle, title, true);
            Services.DiagnosticLog.Log($"Overview: the heading's animation started, {PerfMonitor.SinceStartMs():F0} ms after the process.");
        });
    }

    /// <summary>The first-run and the "Updated" screen cover the window: what played behind them was not seen (0.99.280).</summary>
    private void HeroFromStart()
    {
        _heroSeen = "";
        UpdateHero();
    }

    private void UpdateHero()
    {
        using var _perf = PerfMonitor.Measure("UpdateHero");
        try
        {
            if (HeroTitle == null) return;

            bool admin = _engineReady;
            bool snoozed = _firewall.IsSnoozed;
            bool lockdown = _firewall.LockdownEngaged;
            bool strict = _firewall.StrictMode;

            string kicker, title, body;
            System.Windows.Media.Brush tone;

            if (_serviceLost)
            {
                // Service mode, service gone (0.99.211): the filters it set keep
                // enforcing in the kernel, but nothing new is decided until it is back.
                kicker = "BACKGROUND SERVICE STOPPED"; title = "Reconnecting";
                body = "Filters already in place keep enforcing. New connections are not decided until the service is back - this window reconnects by itself."; tone = (System.Windows.Media.Brush)FindResource("WarnText");
            }
            else if (!admin)
            {
                kicker = "ENGINE NOT RUNNING"; title = "No control";
                body = "GunWall could not open the filtering engine. Restart it as administrator to enforce anything."; tone = (System.Windows.Media.Brush)FindResource("BlockText");
            }
            else if (lockdown)
            {
                kicker = "ALL TRAFFIC BLOCKED"; title = "Lockdown";
                body = "Nothing reaches the network, including this PC's own services. Lift lockdown to return to your ruleset."; tone = (System.Windows.Media.Brush)FindResource("BlockText");
            }
            else if (snoozed)
            {
                kicker = "FILTERING PAUSED"; title = "Snoozed";
                body = "Your rules are still saved but nothing is being enforced. Protection returns automatically when the timer ends."; tone = (System.Windows.Media.Brush)FindResource("WarnText");
            }
            else if (strict)
            {
                kicker = "RULES ENFORCED IN KERNEL"; title = "Protected";
                body = "Your ruleset is live in the kernel. New applications raise a prompt before their first connection is allowed through."; tone = (System.Windows.Media.Brush)FindResource("AllowText");
            }
            else
            {
                kicker = "WATCHING, NOT BLOCKING"; title = "Monitoring only";
                body = "GunWall is recording what connects but stopping nothing. Turn the firewall on to deny by default and decide app by app."; tone = (System.Windows.Media.Brush)FindResource("WarnText");
            }

            HeroKicker.Text = kicker; HeroBody.Text = body;
            ShowHeroTitle(title);
            HeroKicker.Foreground = tone; HeroDot.Fill = tone;
            // HeroPrimary is Resume only, shown only while snoozed. Its other
            // three labels moved to the posture module in 0.99.46, so the local
            // that carried them is gone too - assigned in four branches and read
            // nowhere is CS0219, and a variable kept "in case" is how dead state
            // survives a refactor.
            if (HeroPrimary != null)
                HeroPrimary.Visibility = snoozed ? Visibility.Visible : Visibility.Collapsed;
            if (HeroSnooze != null)
                HeroSnooze.Visibility = strict && !snoozed && !lockdown ? Visibility.Visible : Visibility.Collapsed;

            // Meta column. Uptime is measured from when this session began
            // filtering, not from process start - they differ whenever the user
            // toggles protection, and the honest number is the one that answers
            // "how long have I actually been covered?".
            if (MetaSince != null)
                MetaSince.Text = _protectionSince == null ? "\u2014" : _protectionSince.Value.ToString("HH:mm:ss");
            if (MetaUptime != null)
            {
                if (_protectionSince == null) MetaUptime.Text = "\u2014";
                else
                {
                    var d = DateTime.Now - _protectionSince.Value;
                    MetaUptime.Text = d.TotalHours >= 1
                        ? $"{(int)d.TotalHours}h {d.Minutes:00}m"
                        : $"{d.Minutes}m {d.Seconds:00}s";
                }
            }
            // Fetched from the service on demand: not while it is gone.
            if (MetaRuleset != null && !_serviceLost) MetaRuleset.Text = _firewall.RulesetFingerprint;
            if (MetaMode != null)
                MetaMode.Text = lockdown ? "Lockdown" : snoozed ? "Snoozed" : strict ? "Zero Trust" : "Alert";
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("UpdateHero", ex); }
    }

    /// <summary>When the current protection state began, or null if not protecting.</summary>
    private DateTime? _protectionSince;

    /// <summary>
    /// Every view of the posture, repainted whenever the firewall reports a change
    /// (0.99.204): the protection switch, the Settings mode, the pause line and its
    /// Resume button, the lockdown button, the sidebar, hero and tray. Snooze, the
    /// Wi-Fi sign-in pause and a pause ending on its own changed protection without
    /// moving the switch - it read ON while nothing was enforced, until clicked.
    /// One handler, so a new path that changes protection cannot forget a view.
    /// </summary>
    private void OnProtectionChanged()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(OnProtectionChanged)); return; }
        try
        {
            SyncFirewallToggle();
            UpdateSnoozeUi();
            SyncLockdownButton();
            if (!_firewall.IsSnoozed && PortalStatus != null
                && PortalStatus.Text.StartsWith("Portal mode:", StringComparison.Ordinal))
                PortalStatus.Text = "Portal mode ended - protection is back to normal.";
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("OnProtectionChanged", ex); }
        _filtersCounted = null;   // of the state before
        RefreshSecurityCheck();
        LoadNetworks();
        if (PanelRules.Visibility == Visibility.Visible && _engineReady) { RefreshRulesList(); BuildSystemRulesUi(); }   // what is in force
    }

    private void SyncFirewallToggle()
    {
        if (EnableFirewallButton == null) return;
        // The switch shows the state rather than naming the next action, so it
        // is set from the state directly instead of relabelled.
        EnableFirewallButton.IsChecked = _firewall.StrictMode;
        // Nothing to send a change to while the service is gone (0.99.211): the
        // switch shows the last state it reported and waits.
        EnableFirewallButton.IsEnabled = !_serviceLost;
        if (LockdownButton != null) LockdownButton.IsEnabled = !_serviceLost;
        // A mode change resets per-session prompt tracking, so entering Zero
        // Trust re-prompts for every undecided app.
        _detector.ResetPrompts();
        if (StrictModeRadio != null && AlertModeRadio != null)
        {
            _suppressModeEvent = true;
            StrictModeRadio.IsChecked = _firewall.StrictMode;
            AlertModeRadio.IsChecked = !_firewall.StrictMode;
            _suppressModeEvent = false;
        }
        UpdateStatusBanner();
    }

    // Settings are now STAGED and committed with Apply, so the user can select
    // options and confirm rather than each click taking effect immediately.
    private void Settings_Staged(object sender, RoutedEventArgs e)
    {
        if (_suppressModeEvent) return;
        MarkSettingsDirty();
    }

    private void Mode_Changed(object sender, RoutedEventArgs e) => Settings_Staged(sender, e);

    private void IntervalCombo_Changed(object sender, SelectionChangedEventArgs e)
        => MarkSettingsDirty();

    private void AlertsCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressModeEvent) return;
        MarkSettingsDirty();
    }

    private void Pref_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressModeEvent) return;
        MarkSettingsDirty();
    }

    private void ExportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export GunWall profile",
            Filter = "GunWall profile (*.gwprofile)|*.gwprofile|JSON (*.json)|*.json",
            FileName = "gunwall-profile.gwprofile"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            if (Remote) _engineLocal.ReloadStoreFromDisk();   // the profile as the service has it now
            _firewall.ExportProfile(dlg.FileName);
            ThemedMessageBox.Show("Profile exported.", "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>Shows what a profile changes (0.99.271): its text when the user goes on, null when
    /// not. That text is what is imported, so nothing can be put in its place after the preview;
    /// and the service never opens a path chosen by a caller.</summary>
    private string? ReviewProfile(string path, string question, string action)
    {
        string json = FirewallManager.ReadProfileFile(path);
        if (Remote) _engineLocal.ReloadStoreFromDisk();   // the profile as the service has it now
        var preview = new ImportPreviewWindow(ShownName.Safe(question), action, _engineLocal.PreviewProfile(json)) { Owner = this };
        return preview.ShowDialog() == true ? json : null;
    }

    private async void ImportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import GunWall profile",
            Filter = "GunWall profile (*.gwprofile)|*.gwprofile|JSON (*.json)|*.json|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            if (ReviewProfile(dlg.FileName, $"Import \"{dlg.SafeFileName}\"?", "Import") is not { } json) return;
            int count = 0;
            await OffWindow(() => count = _firewall.ImportProfileJson(json));
            RefreshAfterProfileChange();
            ThemedMessageBox.Show($"Imported {count} rule(s).", "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>Redraws everything a profile-wide change can alter: protection
    /// switch and posture (sidebar, Overview, tray), lockdown, Applications,
    /// Rules, system rules, per-app rules, blocklists, Overview counts and the
    /// open page. Used after Remove all GunWall filtering and Import profile,
    /// which replace the whole profile at once (0.99.189). Each step is
    /// independent: one failing to redraw must not leave the rest stale.</summary>
    private void RefreshAfterProfileChange()
    {
        foreach (var (name, step) in new (string, Action)[]
        {
            ("toggle", SyncFirewallToggle),        // also posture, hero and tray
            ("lockdown", SyncLockdownButton),
            ("apps", RebuildAppsList),
            ("rules", RefreshRulesList),
            ("systemRules", BuildSystemRulesUi),
            ("entityRules", RefreshEntityRules),
            ("blocklists", BuildBlocklistCatUi),
            ("dashboard", RefreshDashboardStats),
            ("panel", RefreshVisiblePanel),
            ("notices", ShowHeldNotices),          // a blocklist this PC could not take (0.99.266)
        })
        {
            try { step(); }
            catch (Exception ex) { Services.DiagnosticLog.LogException($"RefreshAfterProfileChange/{name}", ex); }
        }
    }

    private void MarkSettingsDirty()
    {
        _settingsDirty = true;
        if (ApplyButton != null) ApplyButton.IsEnabled = true;
    }

    private async void ApplySettings_Click(object sender, RoutedEventArgs e)
    {
        if (!_engineReady || !_settingsDirty) { _settingsDirty = false; return; }

        // 1) Refresh interval
        if (IntervalCombo?.SelectedItem is ComboBoxItem item &&
            int.TryParse((string)item.Tag, out int ms))
            _intervalMs = ms;

        // 2) Alerts toggle
        _firewall.SetAlertsEnabled(AlertsCheck?.IsChecked == true);

        // Preferences
        _firewall.SetStartMinimized(StartMinimizedCheck?.IsChecked == true);
        try
        {
            bool run = RunAtStartupCheck?.IsChecked == true;
            if (Remote)
            {
                // This user's Run key (0.99.229): the window opens without
                // administrator rights, so it needs no elevated task - and cannot
                // create one. The service only records the choice, and removes the
                // task older versions made.
                if (run != StartupService.IsRunKeySet())
                {
                    bool ok = StartupService.SetRunKey(run);
                    _firewall.RecordRunAtStartup(run && ok);
                    RemoveOldStartupTaskOnce();
                    if (!ok && run)
                        throw new InvalidOperationException("Could not add GunWall to this user's startup programs.");
                }
                else if (_firewall.RunAtStartup != run) _firewall.RecordRunAtStartup(run);
            }
            // Not offered: nothing to change. The task may be another copy's.
            else if (RunAtStartupCheck?.IsEnabled == true) _firewall.SetRunAtStartup(run);
        }
        catch (Exception ex)
        {
            ShowError(ex);
            if (RunAtStartupCheck != null) RunAtStartupCheck.IsChecked = _firewall.RunAtStartup;
        }
        _firewall.SetAlwaysOnTop(AlwaysOnTopCheck?.IsChecked == true);
        _firewall.SetEventLogEnabled(EventLogCheck?.IsChecked == true);
        _firewall.SetNotificationSound(NotifSoundCheck?.IsChecked == true);
        _firewall.SetTrayNotifications(TrayNotifCheck?.IsChecked == true);
        _firewall.SetAlertCategoryMuted("security", AlertCatSecurityCheck?.IsChecked != true);
        _firewall.SetAlertCategoryMuted("protection", AlertCatProtectionCheck?.IsChecked != true);
        _firewall.SetAlertCategoryMuted("network", AlertCatNetworkCheck?.IsChecked != true);
        _firewall.SetAlertCategoryMuted("rules", AlertCatRulesCheck?.IsChecked != true);
        _firewall.SetTraySingleClick(TraySingleClickCheck?.IsChecked == true);
        _firewall.SetTamperWatch(TamperWatchCheck?.IsChecked == true);
        if (UiZoomCombo?.SelectedItem is ComboBoxItem uzi &&
            int.TryParse(uzi.Tag?.ToString(), out int uzv))
        {
            _firewall.SetUiZoomPercent(uzv);
            ApplyUiZoom();
        }
        if (AppIconSizeCombo?.SelectedItem is ComboBoxItem ais &&
            int.TryParse(ais.Tag?.ToString(), out int aisv))
        {
            _firewall.SetAppIconSize(aisv);
            ApplyAppIconSize();
        }
        _firewall.SetPacketFileLogging(PacketLogFileCheck?.IsChecked == true);
        _firewall.SetFullscreenSilent(FullscreenSilentCheck?.IsChecked == true);
        if (AutoAllowCoreCheck != null) _firewall.SetAutoAllowCoreWindows(AutoAllowCoreCheck.IsChecked == true);
        if (GroupPromptsCheck != null) _firewall.SetGroupPrompts(GroupPromptsCheck.IsChecked == true);
        _firewall.SetConfirmClearLogs(ConfirmClearCheck?.IsChecked == true);
        _firewall.SetAlwaysConfirmExit(ConfirmExitCheck?.IsChecked == true);
        _firewall.SetKeepUnusedApps(KeepUnusedCheck?.IsChecked == true);
        if (MaxLogEntriesCombo?.SelectedItem is ComboBoxItem mle &&
            int.TryParse(mle.Tag?.ToString(), out int mlev)) _firewall.SetMaxLogEntries(mlev);
        if (MaxLogFileCombo?.SelectedItem is ComboBoxItem mlf &&
            int.TryParse(mlf.Tag?.ToString(), out int mlfv)) _firewall.SetMaxLogFileMB(mlfv);
        // Only when changed (0.99.246): any new timeout counts as loosening, so with
        // Protect settings on every Apply asked for approval, and a refusal skipped the rest.
        if (PopupTimeoutCombo?.SelectedItem is ComboBoxItem pti &&
            int.TryParse(pti.Tag?.ToString(), out int secs))
            if (secs != _firewall.PopupTimeoutSeconds)
                _firewall.SetPopupTimeoutSeconds(secs);
        // The same for the upload alerts (0.99.261): only off or a higher limit is looser.
        int upload = UploadAlertCheck?.IsChecked == true && UploadAlertCombo?.SelectedItem is ComboBoxItem uai
                     && int.TryParse(uai.Tag?.ToString(), out int uav) ? uav : 0;
        if (upload > 0 && (_firewall.UploadAlertMB <= 0 || upload < _firewall.UploadAlertMB)) _firewall.TightenUploadAlertMB(upload);
        else if (upload != _firewall.UploadAlertMB) _firewall.SetUploadAlertMB(upload);
        _firewall.SetSiteNotices(SiteNoticeCheck?.IsChecked == true);
        if (PopupDefaultCombo?.SelectedItem is ComboBoxItem pdi)
            // Fallback is "block": if the tag is ever missing, fail closed.
            _firewall.SetPopupDefaultAllow((pdi.Tag?.ToString() ?? "block") == "allow");
        _firewall.SetAutoBackup(AutoBackupCheck?.IsChecked == true);
        _firewall.SetHashesEnabled(HashesCheck?.IsChecked == true);
        bool eventsWant = ExperimentalEventsCheck?.IsChecked == true;
        if (eventsWant != _firewall.ExperimentalEvents)
        {
            _firewall.SetExperimentalEvents(eventsWant);
            // At once (0.99.216), not at the next start. A window that uses the
            // service: the service follows the setting within a few seconds.
            if (!Remote && _engineReady)
            {
                if (eventsWant) _detection.TryStartEventMonitor(); else _detection.StopEventMonitor();
                Services.DiagnosticLog.Log($"Kernel event detection {(eventsWant ? (_detection.EventDriven ? "on" : "could not start") : "off")} (setting changed).");
            }
        }
        bool etwWant = EtwMeterCheck?.IsChecked == true;
        if (etwWant != _firewall.EtwMeterEnabled)
        {
            _firewall.SetEtwMeterEnabled(etwWant);
            if (etwWant) StartEtwMeter(); else StopEtwMeter();
        }
        Topmost = _firewall.AlwaysOnTop;

        // Everything above is saved. Before the wait below, so a setting changed
        // during it lights Apply again.
        _settingsDirty = false;
        if (ApplyButton != null) ApplyButton.IsEnabled = false;

        // 3) Firewall mode (the heavy one) - confirm before a takeover.
        bool wantStrict = StrictModeRadio?.IsChecked == true;
        if (wantStrict != _firewall.StrictMode)
        {
            if (wantStrict)
            {
                var answer = ThemedMessageBox.Show(
                    "Strict mode blocks every app except the ones you allow. " +
                    "Continue?",
                    "GunWall", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes)
                {
                    _suppressModeEvent = true;
                    if (AlertModeRadio != null) AlertModeRadio.IsChecked = true;
                    if (StrictModeRadio != null) StrictModeRadio.IsChecked = false;
                    _suppressModeEvent = false;
                }
                else
                {
                    try { await OffWindow(() => _firewall.SetStrictMode(true)); } catch (Exception ex) { ShowError(ex); }
                }
            }
            else
            {
                try { await OffWindow(() => _firewall.SetStrictMode(false)); } catch (Exception ex) { ShowError(ex); }
            }
            try { UpdateSnoozeUi(); } catch { }   // switching protection ends a running pause
        }

        SyncFirewallToggle();
        RebuildAppsList();
        if (ApplyStatus != null) ApplyStatus.Text = "Settings applied.";
    }

    /// <summary>The one-line posture and its colour role ("Allow", "Warn",
    /// "Block"), shared by the sidebar and the tray menu so they cannot disagree.
    ///
    /// Lockdown is checked before the pause, matching the dashboard hero. They are
    /// different states and can both be on: a pause turns Zero-Trust off for a
    /// while, but the lockdown filters stay, so everything is still blocked.
    /// Until 0.99.179 the sidebar said "Paused" in that case while the hero said
    /// "Lockdown".</summary>
    private (string Title, string Role) PostureTitle()
    {
        if (_serviceLost)                   return ("Service stopped", "Warn");
        if (!_engineReady)                  return ("Not protected",   "Block");
        if (_firewall.LockdownEngaged)      return ("Locked down",     "Block");
        if (_firewall.IsSnoozed)            return ("Paused",          "Warn");
        if (_firewall.StrictMode)           return ("Protected",       "Allow");
        return ("Monitoring only", "Warn");
    }

    private void UpdateStatusBanner()
    {
        // The hero replaced the shield-and-banner block; this method now only
        // paints the sidebar indicator and drives the hero, so it must not bail
        // out on an element that no longer exists.

        // The role colour, which is a THREE-state idea and was being answered by
        // a boolean. The design states it plainly: lockdown is 'brand',
        // protected is 'ok', anything else is 'warn'. Collapsing that to
        // protected/not-protected painted "Monitoring Only" in the blocked
        // colour - claiming a state that blocks nothing looks like the state
        // that blocks everything - and painted lockdown green, which is worse.
        // UpdateHero has carried the correct five-condition mapping since
        // 0.99.35; this now agrees with it instead of contradicting it two
        // inches away on the same screen.
        var (title, role) = PostureTitle();

        var fill = (Brush)System.Windows.Application.Current.FindResource(role + "Text");

        // Always-visible status in the sidebar (mirrors the dashboard shield).
        string sideSub = _serviceLost ? "Reconnecting to the service"
            : !_engineReady ? "Run as administrator"
            : _firewall.LockdownEngaged ? (_firewall.IsSnoozed ? "All traffic blocked, pause running"
                                                               : "All traffic blocked")
            : _firewall.IsSnoozed ? "Filtering paused"
            : _firewall.StrictMode ? "Zero-Trust active"
            : "Watching, not blocking";
        // One word for the rail, because 92 pixels is one word wide. The full
        // title and sentence still exist - they are the tooltip.
        string sideWord = _serviceLost ? "Stopped"
            : !_engineReady ? "No admin"
            : _firewall.LockdownEngaged ? "Lockdown"
            : _firewall.IsSnoozed ? "Paused"
            : _firewall.StrictMode ? "Protected"
            : "Watching";
        // Track when the current protected stretch began, so Uptime answers
        // "how long have I actually been covered?" rather than how long the
        // process has been running - they diverge the moment anyone toggles.
        bool coveredNow = _engineReady && _firewall.StrictMode
                          && !_firewall.IsSnoozed && !_firewall.LockdownEngaged;
        if (coveredNow && _protectionSince == null) _protectionSince = DateTime.Now;
        else if (!coveredNow) _protectionSince = null;
        UpdateHero();

        // The posture module. The old rail carried one word and hid the sentence
        // in a tooltip because 92 pixels allowed nothing else; at 238 both fit,
        // so 'sideWord' is gone and the full title and sentence are on screen.
        if (PostureDot != null) PostureDot.Fill = fill;
        if (PostureName != null) PostureName.Text = title;
        if (PostureLine != null) PostureLine.Text = sideSub;

        // §13: notify on real state transitions (never on the initial paint).
        bool protNow = _engineReady && _firewall.StrictMode && !_firewall.IsSnoozed;
        // While the service is gone, its own notice says so; "Protection off"
        // would be wrong (the filters stay) and the reconnect must not then say
        // "Protection active" for a state that never changed.
        if (_serviceLost) protNow = _lastNotifiedProtection ?? protNow;
        if (_lastNotifiedProtection != null && _lastNotifiedProtection != protNow)
            Notify(protNow ? "good" : "warn",
                   protNow ? "Protection active" : "Protection off",
                   protNow ? "Zero-Trust filtering is enforcing again."
                           : "Firewall filtering is disabled or snoozed.", "protection");
        _lastNotifiedProtection = protNow;

        bool ldNow = _firewall.LockdownEngaged;
        if (_lastNotifiedLockdown != null && _lastNotifiedLockdown != ldNow)
            Notify(ldNow ? "warn" : "good",
                   ldNow ? "Lockdown engaged" : "Lockdown lifted",
                   ldNow ? "All network traffic is being blocked."
                         : "Normal filtering restored.", "protection");
        _lastNotifiedLockdown = ldNow;

        UpdateTrayIcon(); // tray dot mirrors protection state (green active / red off)
    }

    // Support links (0.99.210). Fixed addresses, opened in the default browser.
    private const string SupportKofiUrl = "https://ko-fi.com/mahabubsubhany";
    private const string SupportPaypalUrl = "https://www.paypal.com/paypalme/mason7gg";

    private void SupportKofi_Click(object sender, RoutedEventArgs e) => OpenLink(SupportKofiUrl);
    private void SupportPaypal_Click(object sender, RoutedEventArgs e) => OpenLink(SupportPaypalUrl);

    private static void OpenLink(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("OpenLink", ex); }
    }

    private void Repo_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch { /* no browser available */ }
        e.Handled = true;
    }

    private void SyncLockdownButton()
    {
        UpdateStatusBanner();
        bool ld = _firewall.LockdownEngaged;

        // Tag drives the template trigger that fills the button with the brand
        // while lockdown holds. Setting Content directly would replace the icon
        // and label with a bare string, which is what an earlier version did.
        if (LockdownButton != null) LockdownButton.Tag = ld ? "Engaged" : null;
        if (LockdownLabel != null) LockdownLabel.Text = ld ? "Release lockdown" : "Engage lockdown";
        SetEngineStatus(ld ? "Engine: lockdown" : _engineReady ? "Engine: active" : "Engine: unavailable");
    }

    /// <summary>Sets the top bar engine line and the 6px dot beside it together.
    /// They were separate before and could disagree; a dot that says one thing
    /// next to text that says another is worse than either alone.</summary>
    private void SetEngineStatus(string text)
    {
        // Shown beside the "Engine" label on the Overview (0.99.224): the value only.
        if (EngineStatus != null)
            EngineStatus.Text = text.StartsWith("Engine: ", StringComparison.Ordinal) ? text[8..] : text;
        if (EngineDot == null) return;
        string token = text.Contains("lockdown", StringComparison.OrdinalIgnoreCase) ? "BlockText"
            : text.Contains("active", StringComparison.OrdinalIgnoreCase) ? "AllowText"
            : text.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ? "BlockText"
            : "WarnText";
        EngineDot.Fill = (Brush)System.Windows.Application.Current.FindResource(token);
    }

    // ================================================================ tray
    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private System.Drawing.Icon? _trayIconOn, _trayIconOff, _trayIconUpdate;

    /// <summary>Renders the app icon with a glowing status dot bottom-right:
    /// green when protection is active, red when the firewall is disabled.
    /// Fully qualified System.Drawing throughout (WPF types share names).</summary>
    /// <summary>What the tray dot is saying. Ordered by how badly the reader
    /// needs to know: Off outranks UpdateAvailable, always.</summary>
    private enum TrayState { Off, UpdateAvailable, Active }

    private System.Drawing.Icon? MakeTrayIcon(TrayState state)
    {
        try
        {
            var dot = state switch
            {
                TrayState.Active          => System.Drawing.Color.FromArgb(48, 209, 88),  // iOS green
                TrayState.UpdateAvailable => System.Drawing.Color.FromArgb(255, 204, 0),  // iOS yellow
                _                         => System.Drawing.Color.FromArgb(255, 69, 58),  // iOS red
            };
            using var bmp = new System.Drawing.Bitmap(32, 32);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                string? exe = Environment.ProcessPath;
                var baseIcon = exe != null ? System.Drawing.Icon.ExtractAssociatedIcon(exe) : null;
                if (baseIcon != null)
                    using (baseIcon) g.DrawIcon(baseIcon, new System.Drawing.Rectangle(0, 0, 32, 32));

                int cx = 23, cy = 23, r = 6;
                for (int i = 3; i >= 1; i--)   // soft glow rings
                {
                    using var glow = new System.Drawing.SolidBrush(
                        System.Drawing.Color.FromArgb(26 * i, dot));
                    g.FillEllipse(glow, cx - r - i * 2, cy - r - i * 2, (r + i * 2) * 2, (r + i * 2) * 2);
                }
                using (var ring = new System.Drawing.SolidBrush(
                           System.Drawing.Color.FromArgb(235, 10, 10, 12)))
                    g.FillEllipse(ring, cx - r - 1, cy - r - 1, (r + 1) * 2, (r + 1) * 2);
                using (var fill = new System.Drawing.SolidBrush(dot))
                    g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            }

            IntPtr h = bmp.GetHicon();
            try
            {
                using var tmp = System.Drawing.Icon.FromHandle(h);
                return (System.Drawing.Icon)tmp.Clone(); // owns its own handle
            }
            finally { DestroyIcon(h); }                  // release the GDI handle
        }
        catch { return null; }
    }

    /// <summary>
    /// Swap the tray icon + tooltip to match the current state.
    ///
    /// RED ALWAYS WINS. Yellow means "there is a newer version"; red means "you
    /// are not protected right now". An update notice must never be the reason
    /// someone stops seeing that the firewall is off, so the pending update is
    /// only allowed to colour the dot while protection is actually active.
    /// </summary>
    private void UpdateTrayIcon()
    {
        if (_tray == null) return;
        try
        {
            // Lockdown blocks more than Zero-Trust does, so it counts as active
            // whatever the mode underneath - and a pause does not lift it (the
            // snooze only turns Zero-Trust off; the lockdown filters stay). Before
            // 0.99.178 the tooltip said "protection active" during lockdown, and
            // "firewall disabled" if lockdown was engaged from Monitoring.
            bool lockdown = _engineReady && _firewall.LockdownEngaged;
            bool active = lockdown
                          || (_engineReady && _firewall.StrictMode && !_firewall.IsSnoozed);
            bool pending = _firewall.PendingUpdateVersion.Length > 0;

            var state = !active ? TrayState.Off
                      : pending ? TrayState.UpdateAvailable
                                : TrayState.Active;

            var icon = state switch
            {
                TrayState.Active          => _trayIconOn     ??= MakeTrayIcon(TrayState.Active),
                TrayState.UpdateAvailable => _trayIconUpdate ??= MakeTrayIcon(TrayState.UpdateAvailable),
                _                         => _trayIconOff    ??= MakeTrayIcon(TrayState.Off),
            };
            if (icon != null) _tray.Icon = icon;

            string tip = lockdown ? "GunWall - lockdown, all traffic blocked"
                : state switch
            {
                TrayState.Active          => "GunWall - protection active",
                TrayState.UpdateAvailable =>
                    $"GunWall - protected, {ShortVersion(_firewall.PendingUpdateVersion)} available",
                _                         => "GunWall - firewall disabled",
            };
            // Capped. The version comes from a hand-typed GitHub tag that nothing
            // bounds, and NotifyIcon limits tooltip length - an over-long value
            // fails inside this try, leaving the icon changed and the tooltip
            // describing the previous state.
            // The icon is already Off (no engine); the tooltip says why (0.99.211).
            if (_serviceLost) tip = "GunWall - service stopped, reconnecting";
            _tray.Text = tip.Length <= 63 ? tip : tip[..63];
        }
        catch { }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilter(uint message, uint flag);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);
    private const uint MSGFLT_ADD = 1;

    /// <summary>
    /// The tray icon survives a logon race and an Explorer restart (0.99.212).
    /// GunWall runs elevated; Explorer is not, so Windows (UIPI) dropped its
    /// "TaskbarCreated" broadcast - the message that tells a program to put its icon
    /// back. Started by the logon task before the taskbar was ready, the icon was
    /// never added and never came back. The message is let through, and an early
    /// start re-adds the icon a few times while the desktop settles.
    /// </summary>
    private void PrepareTrayForShell(out bool taskbarReady)
    {
        taskbarReady = true;
        try
        {
            uint msg = RegisterWindowMessage("TaskbarCreated");
            bool allowed = msg != 0 && ChangeWindowMessageFilter(msg, MSGFLT_ADD);
            taskbarReady = FindWindow("Shell_TrayWnd", null) != IntPtr.Zero;
            Services.DiagnosticLog.Log($"Tray: taskbar {(taskbarReady ? "ready" : "NOT ready yet")}; "
                + $"Explorer's 'taskbar created' message {(allowed ? "allowed" : "could not be allowed")}; "
                + $"uptime {Environment.TickCount64 / 1000} s.");
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("PrepareTrayForShell", ex); }
    }

    /// <summary>Re-adds the icon after 5, 15, 30, 60 and 120 s when GunWall started
    /// before the taskbar or within ten minutes of boot (0.99.212).</summary>
    private void ReassertTrayWhileDesktopSettles()
    {
        var marks = new[] { 5, 15, 30, 60, 120 };
        int next = 0;
        var started = DateTime.UtcNow;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            if (next >= marks.Length || _tray == null) { timer.Stop(); return; }
            if ((DateTime.UtcNow - started).TotalSeconds < marks[next]) return;
            next++;
            try
            {
                _tray.Visible = false;
                _tray.Visible = true;
                if (next == marks.Length)
                    Services.DiagnosticLog.Log("Tray: icon re-added while the desktop started "
                        + $"(taskbar {(FindWindow("Shell_TrayWnd", null) != IntPtr.Zero ? "present" : "STILL MISSING")}).");
            }
            catch (Exception ex) { Services.DiagnosticLog.LogException("ReassertTray", ex); }
        };
        timer.Start();
    }

    private const int TrayRecentCount = 3;
    private List<RecentDecision> _trayRecent = new();

    private void SetupTray()
    {
        PrepareTrayForShell(out bool taskbarReady);
        try
        {
            _tray = new System.Windows.Forms.NotifyIcon
            {
                Text = "GunWall",
                Visible = true
            };
            string? exe = Environment.ProcessPath;
            if (exe != null)
                _tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(exe);
            UpdateTrayIcon(); // status-colored icon (green active / red disabled)

            _tray.DoubleClick += (_, _) => RestoreFromTray();
            _tray.MouseClick += (_, me) =>
            {
                // Optional single-click restore; double-click always works.
                if (me.Button == System.Windows.Forms.MouseButtons.Left && _firewall.TraySingleClick)
                    RestoreFromTray();
            };

            // Drawn in the app's palette with Fluent icons (Controls/TrayMenu.cs);
            // it was the stock grey Windows menu, reported from use as not
            // matching the app (0.99.179).
            var tray = new Controls.TrayMenu();
            var menu = tray.Strip;

            // A reading of the posture, the same words and dot colour as the
            // sidebar, so the menu answers "is it on?" before anything is clicked.
            var statusItem = tray.AddStatus();
            tray.AddSeparator();
            tray.Add("Open GunWall", Controls.TrayMenu.Glyphs.Open, RestoreFromTray);
            tray.AddSeparator();

            // Straight to a screen, without opening the window and then hunting for
            // it in the sidebar. Flat rather than nested under a "Go to" submenu:
            // the entire point is fewer clicks, and a submenu adds one back.
            //
            // Five of thirteen screens, chosen as the ones reached in a hurry -
            // something was blocked, or something looks wrong. Listing all thirteen
            // would make the menu long enough to have to read rather than aim at.
            foreach (var (label, tag, glyph) in new[]
            {
                ("Applications", "Firewall",    Controls.TrayMenu.Glyphs.Applications),
                ("Connections",  "Connections", Controls.TrayMenu.Glyphs.Connections),
                ("Activity",     "Activity",    Controls.TrayMenu.Glyphs.Activity),
                ("Security",     "Security",    Controls.TrayMenu.Glyphs.Security),
                ("Settings",     "Settings",    Controls.TrayMenu.Glyphs.Settings),
            })
            {
                string t = tag;                       // captured per iteration
                tray.Add(label, glyph, () => OpenAt(t));
            }

            tray.AddSeparator();

            // Recent decisions (0.99.241, Mahabub 2026-11-17): the last three, yours or
            // GunWall's - each opens the program in Applications - and Undo for the
            // newest one that can be undone. Filled each time the menu opens; hidden
            // until there is something to show.
            var recentItems = new System.Windows.Forms.ToolStripMenuItem[TrayRecentCount];
            for (int i = 0; i < TrayRecentCount; i++)
            {
                int slot = i;
                recentItems[i] = tray.Add("", Controls.TrayMenu.Glyphs.Recent, () => Dispatcher.Invoke(() =>
                {
                    if (slot < _trayRecent.Count) RevealApp(_trayRecent[slot].ExePath);
                }));
                recentItems[i].Visible = false;
            }
            var undoItem = tray.Add("Undo", Controls.TrayMenu.Glyphs.Undo, () => Dispatcher.Invoke(() =>
            {
                if (_recent.LastUndoable is { } last) UndoDecision(last);
            }));
            undoItem.Visible = false;
            var recentSeparator = tray.AddSeparator();
            recentSeparator.Visible = false;
            menu.Opening += (_, _) =>
            {
                try
                {
                    _trayRecent = _recent.Items.Take(TrayRecentCount).ToList();
                    for (int i = 0; i < TrayRecentCount; i++)
                    {
                        bool on = i < _trayRecent.Count;
                        recentItems[i].Visible = on;
                        if (!on) continue;
                        var d = _trayRecent[i];
                        Controls.TrayMenu.Set(recentItems[i], (d.Automatic ? "Auto: " : "") + d.MenuText.Replace("&", "&&"),
                            Controls.TrayMenu.Glyphs.Recent,
                            d.What.StartsWith("blocked", StringComparison.Ordinal) ? Controls.TrayTone.Block
                            : d.What.StartsWith("allowed", StringComparison.Ordinal) ? Controls.TrayTone.Allow
                            : Controls.TrayTone.Normal);
                    }
                    var undoable = _recent.LastUndoable;
                    undoItem.Visible = undoable != null;
                    if (undoable != null)
                        Controls.TrayMenu.Set(undoItem, $"Undo: {undoable.Name} {undoable.What}".Replace("&", "&&"),
                            Controls.TrayMenu.Glyphs.Undo, Controls.TrayTone.Normal);
                    recentSeparator.Visible = _trayRecent.Count > 0 || undoable != null;
                }
                catch { }
            };

            // Named for what pressing it will do, read fresh each time the menu
            // opens. It said "Toggle lockdown" in both states, so after engaging it
            // from the tray nothing there said lockdown was on or offered to release
            // it (reported from use, 0.99.177). The click toggles, as before.
            // While engaged it is drawn in the brand red with an open padlock,
            // instead of the checkbox tick 0.99.178 used.
            var lockItem = tray.Add("Engage lockdown", Controls.TrayMenu.Glyphs.Lock,
                () => Dispatcher.Invoke(() => LockdownButton_Click(this, new RoutedEventArgs())));
            menu.Opening += (_, _) =>
            {
                try
                {
                    bool engaged = _firewall.LockdownEngaged;
                    Controls.TrayMenu.Set(lockItem,
                        engaged ? "Release lockdown" : "Engage lockdown",
                        engaged ? Controls.TrayMenu.Glyphs.Unlock : Controls.TrayMenu.Glyphs.Lock,
                        engaged ? Controls.TrayTone.Block : Controls.TrayTone.Normal);

                    var (title, role) = PostureTitle();
                    Controls.TrayMenu.SetStatus(statusItem, title,
                        role == "Allow" ? Controls.TrayTone.Allow
                        : role == "Warn" ? Controls.TrayTone.Warn
                        : Controls.TrayTone.Block);
                }
                catch { }
            };
            tray.AddSeparator();
            tray.Add("Exit", Controls.TrayMenu.Glyphs.Exit, () => Dispatcher.Invoke(ExitFromTray));
            _tray.ContextMenuStrip = menu;
            if (!taskbarReady || Environment.TickCount64 < 10 * 60 * 1000)
                ReassertTrayWhileDesktopSettles();
        }
        catch (Exception ex)
        {
            // Logged (0.99.212): a missing tray icon used to leave no trace at all.
            Services.DiagnosticLog.LogException("SetupTray", ex);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        // Minimize hides to tray (filters keep enforcing - they live in the OS).
        if (WindowState == WindowState.Minimized && _tray != null)
        {
            Hide();
            // Not at start-up: "start minimised" goes to the tray before anyone looked.
            if (_engineReady && IsLoaded && !_startMinimising) ShowTrayHint();
        }
        OnScreenChanged();
    }

    /// <summary>Opens the window on a chosen screen, from the tray.
    ///
    /// Drives the sidebar's own RadioButton rather than setting panel visibility
    /// directly, so there is exactly ONE navigation path. A second implementation
    /// would need updating every time a screen is added or renamed, and would be
    /// the one nobody remembers - Nav_Checked already sets fourteen visibilities
    /// and maintains three pieces of state alongside them.
    ///
    /// Matched on Tag rather than on the "Nav" + tag naming convention, because
    /// the Tag is what Nav_Checked actually reads; the names merely happen to
    /// agree with it today.</summary>
    private void OpenAt(string tag)
    {
        Dispatcher.Invoke(() =>
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();

            foreach (var rb in FindRadioButtons(this))
            {
                if (!string.Equals(rb.Tag as string, tag, StringComparison.Ordinal)) continue;
                // Setting IsChecked raises Checked, which runs Nav_Checked. If the
                // screen is already showing, that event does not fire - and does
                // not need to, since the window has just been brought forward.
                rb.IsChecked = true;
                return;
            }
        });
    }

    private static IEnumerable<RadioButton> FindRadioButtons(DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is RadioButton rb) yield return rb;
            foreach (var deeper in FindRadioButtons(child)) yield return deeper;
        }
    }

    /// <summary>GunWall was launched again while running: show this window, rather
    /// than a second firewall manager starting on the same profile (trap 2.46).</summary>
    internal void ShowForSecondLaunch()
    {
        RestoreFromTray();
        Services.DiagnosticLog.Log("Second launch: brought the running window to the front.");
    }

    private void RestoreFromTray()
    {
        Dispatcher.Invoke(() =>
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        });
    }

    // ================================================================ theme
    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        // Checked = light, unchecked = dark.
        bool dark = !(ThemeToggle.IsChecked == true);
        ApplyTheme(dark);
        _firewall.SetThemeDark(dark);
    }

    /// <summary>
    /// Hands the theme to the control library so it derives its own palette.
    ///
    /// The first attempt at this restated a dozen of the library's colour keys
    /// by hand. That was the wrong shape: the library COMPUTES its accent
    /// palette from one seed - lighter variants for a dark theme, darker ones
    /// for a light theme - and writes around fourteen resources from it. Fixing
    /// a handful of them by hand left the rest at their defaults, so half the
    /// accent system was ours and half was not, which is exactly why the result
    /// looked flat and why the light theme never came right.
    ///
    /// Giving it the seed colour and the theme instead lets it derive the whole
    /// set consistently, the way its own controls expect.
    /// </summary>
    private void ApplyControlLibraryTheme(bool dark)
    {
        try
        {
            var theme = dark
                ? Wpf.Ui.Appearance.ApplicationTheme.Dark
                : Wpf.Ui.Appearance.ApplicationTheme.Light;

            // GunWall's accent, seeded once so both themes derive from the same
            // hue rather than drifting apart.
            // From the console design. It is a bright blue, and it works because
            // the foreground on it is near-black rather than white - the pairing
            // matters more than the fill. Fluent already does this in dark mode
            // (TextOnAccentFillColorPrimary is #000000 there), so the two agree.
            // The design's single accent, and it is red in both themes - darker in
            // light (#C4270F) because the dark-mode value fails on white. Red does
            // double duty as the primary action AND the blocked verdict, which is
            // the design's decision rather than an oversight: in a firewall the
            // destructive action and the blocked outcome are the same idea.
            // Read from the palette rather than restated. These two were correct,
            // but a correct copy is still a copy: retune 'brand' and the library's
            // derived accent would quietly keep the old value. Safe to read here -
            // ApplyTheme has already merged the palette by this point.
            var seed = ((SolidColorBrush)System.Windows.Application.Current
                .FindResource("BlockText")).Color;
            Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(seed, theme);

            // Mica is the translucent window material Windows 11 uses. It is
            // requested rather than assumed: the library checks support and
            // falls back on its own where the OS cannot provide it.
            Wpf.Ui.Appearance.ApplicationThemeManager.Apply(
                theme,
                Wpf.Ui.Controls.WindowBackdropType.Mica,
                updateAccent: false);   // the accent was just set deliberately

            // The library takes the seed and, for a dark theme, uses a variant
            // brightened by 17 and desaturated by 45 as the accent fill. That is
            // the right call for a chrome accent on a dark surface, but it is
            // what makes a filled button read as pale sky blue no matter which
            // seed is supplied - the lightening happens after the choice.
            //
            // Filled buttons are restored to the seed itself, which is the
            // colour actually chosen and the one measured for contrast. The
            // lightened variant stays where the library intends it: text,
            // indicators and the selection accent on dark backgrounds.
            var app = System.Windows.Application.Current;
            if (app != null)
            {
                app.Resources["AccentFillColorDefault"] = seed;
                app.Resources["AccentFillColorDefaultBrush"] =
                    new System.Windows.Media.SolidColorBrush(seed);
                // --on-brand is white in BOTH themes. Fluent pairs a light accent
                // with black text in dark mode; this accent is dark enough that
                // white is correct either way, so the library's default is wrong
                // here and is replaced rather than worked around.
                var onBrand = System.Windows.Media.Colors.White;
                app.Resources["TextOnAccentFillColorPrimary"] = onBrand;
                app.Resources["TextOnAccentFillColorPrimaryBrush"] =
                    new System.Windows.Media.SolidColorBrush(onBrand);
            }
        }
        catch (Exception ex)
        {
            // A theme that fails to apply must not take the window down.
            Services.DiagnosticLog.LogException("ApplyControlLibraryTheme", ex);
        }
    }

    private void ApplyTheme(bool dark)
    {
        try
        {
            var dicts = Application.Current.Resources.MergedDictionaries;
            var palette = new ResourceDictionary
            {
                Source = new Uri(dark
                    ? "Themes/Theme.Dark.xaml"
                    : "Themes/Theme.Light.xaml", UriKind.Relative)
            };

            // Find the palette by what it is, not by where it sits. This used to
            // assume index 0, which was true only while GunWall's own palette
            // happened to be merged first; adding any dictionary ahead of it -
            // a control library, for instance - would have made theme switching
            // silently overwrite that library instead.
            int idx = -1;
            for (int i = 0; i < dicts.Count; i++)
            {
                string src = dicts[i].Source?.OriginalString ?? "";
                if (src.Contains("Theme.Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                    src.Contains("Theme.Light.xaml", StringComparison.OrdinalIgnoreCase))
                { idx = i; break; }
            }
            if (idx >= 0) dicts[idx] = palette;
            else dicts.Insert(0, palette);

            ApplyControlLibraryTheme(dark);

            // Repaint everything whose brush was resolved in code. A DynamicResource
            // in markup re-resolves itself when this dictionary is replaced; a brush
            // fetched with FindResource and assigned to a property does not - it is a
            // concrete object from the palette that was in force at the time, and it
            // keeps the colour that palette had forever.
            //
            // This is the same freeze the 'late-binding' check was written for in
            // 0.99.42, in its code-behind form, and 0.99.43 shipped one: the posture
            // state name was assigned TextPrimary here, which both froze it AND
            // overrode the DynamicResource the markup already had, so it rendered in
            // the previous theme's ink and vanished against the card. The check only
            // reads XAML, so it passed.
            //
            // Role colours have to be assigned in code because they depend on state
            // rather than theme. So they are re-resolved on every swap instead.
            if (IsLoaded)
            {
                UpdateStatusBanner();
                SyncLockdownButton();
            }
            // The Traffic map is drawn in code, so its colours are re-read (0.99.243).
            TrafficMapView?.RefreshTheme();
            UpdateMapLegend();

            // Match the OS title bar to the theme.
            TrySetTitleBarTheme(dark);
            WindowTheme.ApplyAll();   // open secondary windows follow the switch
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ApplyTheme failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Genuine exit path. If the firewall is still engaged, the persistent WFP
    /// filters will keep blocking traffic after GunWall closes — and the user
    /// would have no UI to manage them. So we warn and offer to disable the
    /// firewall on the way out, preventing the "stuck with no internet and no
    /// app" trap.
    /// </summary>
    private void ExitFromTray()
    {
        // Optional: confirm exit even when the firewall is not active.
        if (!_firewall.StrictMode && !_firewall.LockdownEngaged && _firewall.AlwaysConfirmExit &&
            ThemedMessageBox.Show("GunWall will close and leave the tray.",
                "Exit GunWall", MessageBoxButton.YesNo, MessageBoxImage.Question,
                "Exit", "Cancel") != MessageBoxResult.Yes)
            return;

        if (_firewall.StrictMode || _firewall.LockdownEngaged)
        {
            // The buttons say what they do. The system box could only offer
            // Yes / No / Cancel, so the message carried a legend explaining them.
            var result = ThemedMessageBox.Show(
                (_firewall.LockdownEngaged
                    ? "Lockdown is on. "
                    : "The firewall is on. ") +
                "If GunWall exits with it on, it keeps blocking in the background, " +
                "and you'll need to open GunWall again to change anything.",
                "Exit GunWall",
                MessageBoxButton.YesNoCancel, MessageBoxImage.Warning,
                "Turn off and exit", "Keep on and exit", "Cancel");

            if (result == MessageBoxResult.Cancel) return;
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    if (_firewall.LockdownEngaged) _firewall.SetLockdown(false);
                    if (_firewall.StrictMode) _firewall.SetStrictMode(false);
                    // A pause running under lockdown is saved and would put
                    // protection back at the next start - "off" means off.
                    _firewall.CancelSnooze();
                }
                catch (Exception ex) { ShowError(ex); }
            }
        }

        _reallyExit = true;
        Close();
    }

    // ================================================================ helpers
    private bool RequireEngine()
    {
        if (_engineReady) return true;
        ThemedMessageBox.Show(Remote
            ? "GunWall's background service stopped, and this window was using it. Restart GunWall: Exit from the tray, then open it again."
            : "The firewall engine is not available. Run GunWall as administrator.",
            "GunWall", MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    private static void ShowError(Exception ex)
    {
        if (ex is Services.Remote.EngineUnavailableException)
        {
            Services.DiagnosticLog.NoteBenignFault("background service not connected (reconnecting)");
            ThemedMessageBox.Show("GunWall's background service is restarting. Try again in a moment.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Services.DiagnosticLog.LogException("ShowError", ex);
        ThemedMessageBox.Show(ex.Message, "GunWall", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private static string FormatRate(double bytesPerSec)
    {
        if (bytesPerSec < 1024) return $"{bytesPerSec:0} B/s";
        if (bytesPerSec < 1024 * 1024) return $"{bytesPerSec / 1024:0.0} KB/s";
        return $"{bytesPerSec / (1024 * 1024):0.00} MB/s";
    }

    // Dark native title bar (Windows 10 2004+ / Windows 11).
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private void TryEnableDarkTitleBar() => TrySetTitleBarTheme(true);

    /// <summary>
    /// Kept, but now only for the system's own frame - the shadow, the border
    /// and the taskbar preview - since the caption itself is drawn by the
    /// application. Telling the system its caption is dark while the window no
    /// longer has one is harmless, and it stays because the value still
    /// influences how the frame is composited around a light or dark window.
    /// </summary>
    private void TrySetTitleBarTheme(bool dark)
    {
        try
        {
            var helper = new WindowInteropHelper(this);
            helper.EnsureHandle();
            int useDark = dark ? 1 : 0;
            const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
            DwmSetWindowAttribute(helper.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
        }
        catch
        {
            Debug.WriteLine("Frame theme hint not supported on this build.");
        }
    }
}
