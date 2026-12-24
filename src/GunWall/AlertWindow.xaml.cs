using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using GunWall.Services;

namespace GunWall;

/// <summary>
/// A connection alert. Shown when an executable GunWall has
/// never seen before makes its first network connection.
///
/// Honest note on semantics: GunWall is allow-by-default, so this alert is
/// "a new app just connected — keep allowing it?" rather than the
/// "a connection was blocked — allow it?". The Block button creates real,
/// persistent WFP filters immediately.
/// </summary>
public partial class AlertWindow : Window
{
    /// <summary>Everything the popup displays.</summary>
    public sealed record AlertInfo(
        string ProcessName,
        string ExePath,
        string RemoteAddress,
        int RemotePort,
        string Protocol,
        DateTime Time);

    private readonly AlertInfo _info;
    private readonly Func<Task> _onBlock;
    private readonly Func<Task>? _onAllow;
    private readonly bool _strictMode;
    private readonly int _timeoutSeconds;   // 0 = never auto-decide
    private readonly bool _defaultAllow;     // what happens on timeout
    private bool _decided;                   // guards against deciding twice
    private System.Windows.Threading.DispatcherTimer? _countdown;
    private int _secondsLeft;

    private readonly GunWall.Services.GeoIpService? _firewallGeo;

    private readonly Func<GunWall.Models.TemporaryAllow, Task>? _onAllowFor;
    private GunWall.Models.TemporaryAllow? _for;   // chosen under "Allow for" (0.99.241)
    private readonly Action? _onDismissed;
    /// <param name="onAllowFor">An allow that ends by itself - for an hour, until the
    /// program closes, or until the next restart (0.99.241; until restart only, as
    /// "Allow until restart", in 0.99.235). The link is hidden without it.</param>
    /// <param name="waiting">How many more applications are queued behind this one.</param>
    /// <param name="onDismissed">Closed without an answer (0.99.242): no rule, ask again.</param>
    public AlertWindow(AlertInfo info, Func<Task> onBlock, Func<Task>? onAllow = null, bool strictMode = false,
                       int timeoutSeconds = 0, bool defaultAllow = false,
                       GunWall.Services.GeoIpService? geo = null,
                       Func<GunWall.Models.TemporaryAllow, Task>? onAllowFor = null, int waiting = 0,
                       Action? onDismissed = null)
    {
        _firewallGeo = geo;
        _onAllowFor = onAllowFor;
        _onDismissed = onDismissed;
        InitializeComponent();
        // "Allow for" only where an allow is a rule at all (Zero Trust).
        AllowForButton.Visibility = onAllowFor != null && strictMode ? Visibility.Visible : Visibility.Collapsed;
        if (waiting > 0)
        {
            QueueText.Text = QueueLabel(waiting);
            QueueText.Visibility = Visibility.Visible;
        }

        UiZoom.Apply(this);   // popups follow the UI size (0.99.227)
        _info = info = info with { ProcessName = GunWall.Services.ShownName.Safe(info.ProcessName) };
        _onBlock = onBlock;
        _onAllow = onAllow;
        _strictMode = strictMode;
        _timeoutSeconds = timeoutSeconds;
        _defaultAllow = defaultAllow;
        _secondsLeft = timeoutSeconds;

        NameText.Text = info.ProcessName;

        // The app's own icon. Recognised before the name is read, which on a
        // prompt answered in two seconds is most of the decision.
        try { AppIcon.Source = Services.IconService.GetIcon(info.ExePath); }
        catch { /* no icon is a cosmetic loss, never a reason to fail the prompt */ }
        AddressText.Text = string.IsNullOrEmpty(info.RemoteAddress)
            ? "\u2014 (no remote yet)"
            : $"{info.Protocol.ToLowerInvariant()}://{info.RemoteAddress}";
        PortText.Text = info.RemotePort == 0 ? "\u2014" : PortLabel(info.RemotePort);
        PathText.Text = GunWall.Services.ShownName.Safe(info.ExePath);
        DateText.Text = info.Time.ToString("g");
        SignatureText.Text = "Checking...";
        SignatureText.ToolTip = "Checking the digital signature...";
        HostText.Text = "Resolving...";
        if (Services.SharedRuntimes.IsWebView2(info.ExePath))
        {
            SharedNote.Text = Services.SharedRuntimes.WebView2Note;
            SharedNote.Visibility = Visibility.Visible;
        }

        ShowFlag();
        UpdateSummary();

        // In Zero Trust (strict) mode the app is currently BLOCKED and stays
        // blocked unless approved; reflect that in the header.
        if (_strictMode)
        {
            // HeaderText is the SUBTITLE under the question, not a kicker - the
            // state strip that held the kicker was retired in 0.99.71 and this
            // comment described it for one release after it stopped existing.
            // SummaryText above is the question and keeps naming the app.
            HeaderText.Text = "Blocked - awaiting approval";
            SetSubjectRole("Block");
        }

        Loaded += OnLoaded;
        PositionBottomRight();   // provisional, before layout knows the height

        // Once the window has actually been laid out its height is real, so
        // place it properly; and re-place it on every size change, because
        // opening Details makes it taller and it should grow up from the corner
        // rather than walk down past the bottom of the screen.
        ContentRendered += (_, _) => { PositionBottomRight(); _shownAt = Environment.TickCount64; };
        SizeChanged += (_, _) => PositionBottomRight();
    }

    /// <summary>Country flag beside the destination. Deliberately best-effort: the
    /// lookup is instant and empty for a LAN address or one not known yet, and a
    /// missing flag simply leaves the row reading as it did before. A prompt must
    /// never wait on GeoIP to appear.</summary>
    private void ShowFlag()
    {
        try
        {
            string code = _firewallGeo?.Lookup(_info.RemoteAddress).Country ?? "";
            if (code.Length == 0) return;
            FlagIcon.Source = (System.Windows.Media.ImageSource?)
                new GunWall.Converters.CountryFlagConverter()
                    .Convert(code, typeof(System.Windows.Media.ImageSource),
                             null!, System.Globalization.CultureInfo.InvariantCulture);
            // The flag is recognised; the name is what someone reaches for when
            // it is not. Hovering answers that without spending a row on it.
            FlagIcon.ToolTip = GunWall.Services.GeoData.CountryName(code);
        }
        catch { }
    }

    /// <summary>A blocked program is not in the connection list, so nothing has asked
    /// the service about its destination yet: asked here, off this thread (0.99.245.3).</summary>
    private async Task AskForFlagAsync()
    {
        if (FlagIcon.Source != null || _firewallGeo is not { } geo) return;
        await Task.Run(() => geo.Prefetch(new[] { _info.RemoteAddress }));
        ShowFlag();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        TryEnableDarkTitleBar();
        PlayEntrance();
        StartCountdown();

        // Enrich asynchronously so the popup appears instantly.
        _ = AskForFlagAsync();
        var path = _info.ExePath;
        var ip = _info.RemoteAddress;

        var sig = await Task.Run(() => SignatureService.Verify(path));
        // One word in the chip, the whole verdict on hover: the prompt has room
        // for a label, not a sentence, and the sentence is what matters only
        // once someone is actually weighing it up.
        SignatureText.Text = sig.Status switch
        {
            SignatureStatus.Valid    => "Signed",
            SignatureStatus.Unsigned => "Unsigned",
            SignatureStatus.Invalid  => "Invalid",
            _                        => "Info"
        };
        SignatureText.ToolTip = sig.Status switch
        {
            SignatureStatus.Valid    => $"Verified publisher: {sig.Signer}",
            SignatureStatus.Unsigned => "No digital signature. Anyone could have produced this file.",
            SignatureStatus.Invalid  => $"INVALID signature - {sig.Detail}",
            _                        => "The digital signature could not be checked."
        };
        // Four more raw literals, same family as the footer dot in 0.99.42:
        // built with new SolidColorBrush, so they never followed a theme, and
        // none of them was a palette value - the "green" was #3FB868, which is
        // not --ok in either theme. Role tokens now, resolved at use.
        SignatureText.Foreground = (Brush)System.Windows.Application.Current.FindResource(
            sig.Status switch
            {
                SignatureStatus.Valid    => "AllowText",
                SignatureStatus.Unsigned => "WarnText",
                SignatureStatus.Invalid  => "BlockText",
                _                        => "TextTertiary"
            });

        if (string.IsNullOrEmpty(ip)) { HostText.Text = "\u2014"; return; }
        string host = await NetInfoService.ResolveHostAsync(ip);
        HostText.Text = string.IsNullOrEmpty(host) ? "\u2014" : host;
        UpdateSummary();   // the name is better than the address, so re-state it
    }

    private static string PortLabel(int port) => port switch
    {
        443 => "443 (https)",
        80 => "80 (http)",
        53 => "53 (dns)",
        21 => "21 (ftp)",
        22 => "22 (ssh)",
        25 => "25 (smtp)",
        _ => port.ToString()
    };

    private long _shownAt = long.MaxValue;

    /// <summary>A click in the first half second was aimed at something else (0.99.250):
    /// what was on screen before, or the previous question - the next one opens in the
    /// same place, and the second half of a double-click answered it unread. The
    /// countdown answers with the window itself as sender.</summary>
    private bool TooSoon(object sender) =>
        sender != this && Environment.TickCount64 < Math.Min(_shownAt, long.MaxValue - 500) + 500;

    private async void Allow_Click(object sender, RoutedEventArgs e)
    {
        if (_decided || TooSoon(sender)) return;
        _decided = true;
        StopCountdown();
        // In alert mode this is a no-op (app already allowed by default);
        // in strict mode the callback creates persistent PERMIT filters.
        // Checked BEFORE the WFP call, not after it throws. A prompt can outlive
        // the process it is about - GitHub Desktop's updater copies itself into a
        // temp folder, connects, and deletes itself - and asking the kernel to
        // build a rule for a file that has gone produces an error code where a
        // sentence belongs.
        if (!GunWall.Services.FirewallManager.IsApplicablePath(_info.ExePath))
        {
            GunWall.Services.DiagnosticLog.Log(
                $"Allow declined: {_info.ProcessName} no longer exists at {_info.ExePath}");
            ThemedMessageBox.Show(
                $"{_info.ProcessName} has already closed and its file is gone, so there is "
                + "nothing left to write a rule for.\n\nThis is normal for updaters, which "
                + "copy themselves to a temporary folder and delete it when they finish. "
                + "Nothing was blocked that would not have been blocked anyway - the program "
                + "had already stopped.",
                "GunWall", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
            return;
        }

        IsEnabled = false;   // on screen until the rule is written, so a failure is shown (0.99.246)
        try
        {
            if (_for is GunWall.Models.TemporaryAllow kind && _onAllowFor != null) await _onAllowFor(kind);
            else if (_onAllow != null) await _onAllow();
        }
        catch (Exception ex)
        {
            // LOGGED, not only shown. This dialog appeared on a machine whose
            // diagnostics bundle then read "Errors this session: 0 distinct, 0
            // total" - a failure the user watched happen and the log denied. An
            // error worth interrupting someone for is worth recording.
            Services.DiagnosticLog.LogException("AlertWindow/Allow", ex);
            ThemedMessageBox.Show(ExplainRuleFailure("allow", ex), "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Close();
    }

    /// <summary>Turns a WFP failure into something the reader can act on.
    ///
    /// ERROR_FILE_NOT_FOUND out of FwpmGetAppIdFromFileName0 means precisely one
    /// thing: the rule points at an executable that is no longer on disk. That
    /// happens every time an application updates into a versioned folder -
    /// Kaspersky 21.25 becoming 21.26, GitHub Desktop app-3.5.12 becoming
    /// app-3.6.3 - and the raw message named an API nobody outside this project
    /// has heard of.</summary>
    private static string ExplainRuleFailure(string verb, Exception ex)
    {
        if (ex.Message.Contains("FwpmGetAppIdFromFileName0", StringComparison.Ordinal)
            && ex.Message.Contains("0x00000002", StringComparison.Ordinal))
            return $"Could not {verb} this program: the file it points at no longer "
                 + "exists.\n\nThis usually means the application updated into a new "
                 + "versioned folder, leaving the old rule behind. Open Applications, "
                 + "find the entry with the old path, and remove it - then allow the "
                 + "current one.";
        return $"Could not {verb}: {ex.Message}";
    }

    /// <summary>"Allow for ▾" (0.99.241): opens the three allows that end by
    /// themselves. Opening it is deciding, so the countdown stops.</summary>
    private void AllowForMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_decided) return;
        StopCountdown();
        if (CountdownHint != null) CountdownHint.Text = "";
        var menu = AllowForButton.ContextMenu;
        if (menu == null) return;
        menu.PlacementTarget = AllowForButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>One of the "Allow for" choices: the same path as Allow, with the rule
    /// marked to end by itself (0.99.235 for until restart, 0.99.241 for the others).</summary>
    private void AllowFor_Click(object sender, RoutedEventArgs e)
    {
        if (_decided || TooSoon(sender)) return;
        _for = ((sender as FrameworkElement)?.Tag as string) switch
        {
            "hour" => GunWall.Models.TemporaryAllow.OneHour,
            "close" => GunWall.Models.TemporaryAllow.UntilClosed,
            _ => GunWall.Models.TemporaryAllow.UntilRestart,
        };
        Allow_Click(sender, e);
    }

    /// <summary>"2 more waiting" under the buttons.</summary>
    public static string QueueLabel(int waiting) =>
        waiting <= 0 ? "" : waiting == 1 ? "1 more waiting" : $"{waiting} more waiting";

    // No keyboard shortcuts (removed in 0.99.237, Mahabub 2026-11-16): the prompt
    // takes the focus when it opens, so any shortcut is a way to answer it by
    // accident, and nobody asked for one.

    /// <summary>Fades in and rises 14 px into the corner (0.99.235). It used to appear
    /// in one frame, the only window in GunWall that did. Skipped when Windows'
    /// animation effects are off.</summary>
    private void PlayEntrance()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        try
        {
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            RootGrid.BeginAnimation(OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            RootShift.BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(210)) { EasingFunction = ease });
        }
        catch { /* an animation is never a reason to fail a prompt */ }
    }

    private async void Block_Click(object sender, RoutedEventArgs e)
    {
        if (_decided || TooSoon(sender)) return;
        _decided = true;
        StopCountdown();
        IsEnabled = false;
        try { await _onBlock(); }
        catch (Exception ex)
        {
            GunWall.Services.DiagnosticLog.LogException("Popup/Block", ex);
            ThemedMessageBox.Show($"Could not block: {ex.Message}", "GunWall",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Close();
    }

    // Dismissing the prompt is not "no answer" - the connection is pending a
    // decision, so the safe answer is deny. Closing by accident must never
    // grant network access.
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Expands the detail panel. The chevron flips to point up, and a
    /// running countdown is stopped on the way: someone reading the detail is
    /// deciding rather than ignoring it, and the fail-closed timer should not
    /// answer the question out from under them.</summary>
    private void Details_Click(object sender, RoutedEventArgs e)
    {
        if (DetailsPanel == null) return;
        bool showing = DetailsPanel.Visibility == Visibility.Visible;

        DetailsPanel.Visibility = showing ? Visibility.Collapsed : Visibility.Visible;

        // A Path carries geometry, not a glyph. The previous version set Symbol
        // on a SymbolIcon, which was correct for that control; this one has to
        // swap Data, and setting Text on either would compile and quietly do
        // nothing.
        if (DetailsChevron != null)
            DetailsChevron.Data = (System.Windows.Media.Geometry)
                System.Windows.Application.Current.FindResource(
                    showing ? "IconChevronDown" : "IconChevronUp");

        if (!showing)
        {
            StopCountdown();
            SetHint(FailClosedHint);
        }
        SizeToContent = SizeToContent.Height;
    }

    private void UpdateSummary()
    {
        if (HostText == null) return;
        string host = HostText.Text ?? "";
        if (host.Length == 0 || host == "\u2014" || host.StartsWith("Resolving"))
        {
            string addr = AddressText?.Text ?? "";
            if (addr.Length > 0 && addr != "\u2014") host = addr;
        }
        if (host.Length == 0 || host == "\u2014") return;

        string port = PortText?.Text ?? "";
        int colon = port.IndexOf(' ');
        if (colon > 0) port = port[..colon];          // "443 (HTTPS)" -> "443"
        HostText.Text = port.Length > 0 && port != "\u2014" && !host.Contains(':')
            ? $"{host}:{port}" : host;
    }

    private bool _exitPlayed;

    /// <summary>Fades out and sinks 8 px as it closes (0.99.240), the reverse of
    /// PlayEntrance, so a popup no longer vanishes in one frame. The answer is already
    /// given when this runs - Allow and Block act first and close after - so the
    /// 140 ms never delays a rule. Skipped when Windows' animation effects are off,
    /// when the window is not on screen, and while the application is shutting down.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || _exitPlayed || !IsVisible || !SystemParameters.ClientAreaAnimation
            || Dispatcher.HasShutdownStarted || Application.Current?.Dispatcher.HasShutdownStarted == true)
            return;
        _exitPlayed = true;
        try
        {
            e.Cancel = true;
            IsHitTestVisible = false;   // no second click while it fades
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn };
            var fade = new System.Windows.Media.Animation.DoubleAnimation(RootGrid.Opacity, 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };
            fade.Completed += (_, _) => { try { Close(); } catch { } };
            RootShift.BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 8, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
            RootGrid.BeginAnimation(OpacityProperty, fade);
        }
        catch
        {
            e.Cancel = false;   // an animation is never a reason to keep a prompt open
        }
    }

    /// <summary>GunWall is exiting with this popup open (0.99.242): no rule, and the
    /// engine is told to ask again now - while the window can still reach it; by the
    /// time the application closes its windows, the main window has let go of the
    /// background service.</summary>
    public void DismissForExit()
    {
        if (_decided) return;
        _decided = true;
        StopCountdown();
        try { _onDismissed?.Invoke(); }
        catch (Exception ex) { GunWall.Services.DiagnosticLog.LogException("AlertWindow.Dismissed", ex); }
        GunWall.Services.DiagnosticLog.Log($"Prompt closed without an answer (GunWall exiting): {_info.ProcessName} stays blocked with no rule, and is asked again when it next connects.");
        _exitPlayed = true;   // no fade on the way out
        try { Close(); } catch { }
    }

    protected override void OnClosed(EventArgs e)
    {
        StopCountdown();
        if (!_decided)
        {
            // Closed without an answer - Alt+F4, or GunWall exiting with the popup open:
            // no rule (0.99.242, Mahabub 2026-11-17). Popups appear only in Zero Trust,
            // where a program with no rule is blocked already, so this still fails
            // closed. The engine is told to ask again when it next connects - queued
            // for the window's next start if no window is open by then. It used to
            // save a permanent block rule, so exiting GunWall with a popup open
            // blocked that program for good without a word.
            _decided = true;
            try { _onDismissed?.Invoke(); }
            catch (Exception ex) { GunWall.Services.DiagnosticLog.LogException("AlertWindow.Dismissed", ex); }
            GunWall.Services.DiagnosticLog.Log($"Prompt closed without an answer: {_info.ProcessName} stays blocked with no rule, and is asked again when it next connects.");
        }
        base.OnClosed(e);
    }

    // ---------------------------------------------------------------- hint text
    //
    // The hint sits in the middle column of the actions row, between the chevron
    // and the buttons, and that column's width is not a choice - it is whatever
    // the other two leave behind:
    //
    //     368  row width (430 window - 14 margin - 1 border - 16 padding, twice)
    //   -  30  chevron (PromptChevron Width)
    //   - 192  Block 92 + gap 8 + Allow 92 (PromptSecondary MinWidth)
    //   -  20  the hint's own 10px margins
    //   = 126px, and JetBrainsMono is 0.600em per glyph flat, so at 11.5px
    //     every character is 6.9px and the budget is 17 CHARACTERS - 18 until
    //     0.99.149, when the action buttons gained icons and widened to 96.
    //
    // "Blocks automatically in 18s" was 27 and ran under the Block button. The
    // word "automatically" carried none of the meaning - the sentence says the
    // same thing without it.
    //
    // This limit is checked by the hint-width release check rather
    // than trusted to this comment, because trap 2.11 is exactly a documented
    // limit that nothing enforced: the tracking helper's "proportional fonts
    // only" sat at the top of its file for three releases and then the default
    // font became monospace.
    private const int HintBudgetChars = 17;

    /// <summary>Shown when no timer is running: closing the prompt without
    /// answering blocks the app. Fail-closed is the guarantee, so it is stated
    /// rather than left to be discovered.</summary>
    private const string FailClosedHint = "Closing blocks";

    private string CountdownText() =>
        $"{(_defaultAllow ? "Allow" : "Block")}s in {_secondsLeft}s";

    /// <summary>The only place the hint is written, so the budget is enforced
    /// rather than merely declared. The release checks catch this
    /// before a build; the assert catches anything the check's regexes cannot
    /// see, such as a string built at runtime. Release builds drop it.</summary>
    private void SetHint(string text)
    {
        System.Diagnostics.Debug.Assert(
            text.Length <= HintBudgetChars,
            $"Prompt hint \"{text}\" is {text.Length} chars against a "
            + $"{HintBudgetChars}-char column. It will ellipsise.");
        if (CountdownHint != null) CountdownHint.Text = text;
    }

    private void StartCountdown()
    {
        // "Never" (0): no auto-decision — the popup stays until the user chooses.
        if (_timeoutSeconds <= 0)
        {
            SetHint(FailClosedHint);
            return;
        }

        // Stated before the timer starts. Previously the first Tick was the
        // first thing to write the hint, so it was blank for a second and then
        // opened one short - a 20s timeout appeared as "19s". The countdown is
        // the one number here with a deadline attached; it should be right from
        // the first frame.
        SetHint(CountdownText());

        // Otherwise count down and, on expiry, apply the user's chosen default
        // action (Allow or Block).
        _countdown = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _countdown.Tick += (_, _) =>
        {
            _secondsLeft--;
            SetHint(CountdownText());
            if (_secondsLeft <= 0)
            {
                _countdown?.Stop();
                if (_defaultAllow) Allow_Click(this, new RoutedEventArgs());
                else Block_Click(this, new RoutedEventArgs());
            }
        };
        _countdown.Start();
    }

    private void StopCountdown() => _countdown?.Stop();

    /// <summary>Tints the subject tile by role, so a blocked-app prompt arrives
    /// visibly different from a first-connection one before a word is read.</summary>
    private void SetSubjectRole(string role)
    {
        try
        {
            SubjectTile.Background = (Brush)System.Windows.Application.Current.FindResource(role + "Fill");
            SubjectIcon.Stroke = (Brush)System.Windows.Application.Current.FindResource(role + "Text");
        }
        catch { }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    // The card is inset from the window by its shadow margin, so the window has
    // to overhang the corner by that much for the card to sit the right distance
    // from the screen edge.
    private const double ShadowMargin = 12;
    private const double EdgeGap = 12;

    /// <summary>
    /// Parks the prompt in the corner of the work area, above the taskbar.
    ///
    /// This used to subtract a hardcoded 380 pixels for the height, which was a
    /// guess made when the window was that tall; the prompt is now around half
    /// that, so it floated well above where it belonged. Height is measured
    /// rather than assumed, which means positioning has to happen once the
    /// window has actually been laid out - and again whenever it changes size,
    /// since opening Details makes it taller and it should grow upward from the
    /// corner rather than walking down off the screen.
    /// </summary>
    private void PositionBottomRight()
    {
        var area = WorkAreaForCursor();

        double h = ActualHeight > 0 ? ActualHeight : (Height > 0 ? Height : 220);
        double w = ActualWidth > 0 ? ActualWidth : Width;

        // The card's shadow margin is scaled with the content (UiZoom, 0.99.227).
        double shadow = ShadowMargin * UiZoom.Factor;
        Left = area.Right - w + shadow - EdgeGap;
        Top = area.Bottom - h + shadow - EdgeGap;

        // Never let it leave the work area, however small the screen.
        if (Left < area.Left) Left = area.Left;
        if (Top < area.Top) Top = area.Top;
    }

    /// <summary>
    /// The work area of the display the pointer is on, so on a multi-monitor
    /// desk the prompt appears where the person is looking rather than always
    /// on the primary screen. Falls back to the primary work area.
    /// </summary>
    private static Rect WorkAreaForCursor()
    {
        try
        {
            var p = System.Windows.Forms.Cursor.Position;
            var screen = System.Windows.Forms.Screen.FromPoint(p);
            var wa = screen.WorkingArea;

            // Screen coordinates are physical pixels; WPF positions in device
            // independent units, so scale by the current DPI.
            var src = PresentationSource.FromVisual(Application.Current?.MainWindow ?? (Visual)new Window());
            double sx = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            if (sx <= 0) sx = 1.0;
            if (sy <= 0) sy = 1.0;

            return new Rect(wa.Left / sx, wa.Top / sy, wa.Width / sx, wa.Height / sy);
        }
        catch { return SystemParameters.WorkArea; }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private void TryEnableDarkTitleBar()
    {
        try
        {
            var helper = new WindowInteropHelper(this);
            helper.EnsureHandle();
            int useDark = 1;
            DwmSetWindowAttribute(helper.Handle, 20, ref useDark, sizeof(int));
        }
        catch { /* older builds */ }
    }
}
