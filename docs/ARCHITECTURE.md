<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../branding/png/banner-slim-dark.png">
  <img src="../branding/png/banner-slim-light.png" alt="GunWall" width="100%">
</picture>

</div>

# GunWall — Architecture

This document describes how GunWall is **actually built** — the current state of
the tree, not a plan. It carries no version number on purpose: it should be true
of whatever is checked out, and a stamped version only tells you how stale it
might be. It
reflects the code in this repository, not an aspirational design. Where the
long-term plan differs from what ships today, that is called out explicitly.

---

## 1. Design goals

1. **One portable executable.** Builds cleanly from Visual Studio with no exotic
   SDKs, no installer, and no packaging step.
2. **Never silently touch the network.** Every filter that exists corresponds to
   an action the user took. A fresh install changes nothing until protection is
   turned on.
3. **Fail loudly, not silently.** A filter that cannot be installed must say so.
   Hiding a failure so the interface looks correct is worse than showing it: the
   user believes they are protected when they are not.
4. **Recover from anything with a restart.** Rules persist on disk; kernel
   filters do not survive a reboot, and GunWall reinstalls them at startup. Every
   filter is removable — including after a crash.
5. **No telemetry, no accounts, no cloud.** Everything stays on the machine.
6. **Minimal dependencies.** One control library (WPF UI) for the interface;
   everything else is the .NET base class library and Win32 (see §11).

GunWall uses **WPF on .NET 10** (`net10.0-windows`) rather than WinUI 3, because
WPF compiles to a clean native-host EXE without MSIX packaging or the Windows
App SDK — which is what makes "open the solution, build, run the EXE" reliable.

---

## 2. High-level structure

```
┌───────────────────────────────────────────────────────────────┐
│                       WPF UI (MainWindow)                      │
│  Overview · Apps · Traffic · Connections · Packets · DNS       │
│  Rules · Security · Network · Alerts · Settings                │
├───────────────────────────────────────────────────────────────┤
│  Event-driven detection  +  1-second sampling loop             │
│                                                                │
│  FirewallManager   orchestration, policy, persistence          │
│  AppRuleEngine     pure first-match-wins policy evaluation     │
│  DnsResolver       caching resolver, DoH, blocklists, CNAME    │
│  GeoIpService      country / ASN attribution                   │
│  EtwByteMeter      per-process byte metering (kernel events)   │
│  NetworkMonitor    live connections, throughput                │
│  RuleStore         JSON persistence                            │
├───────────────────────────────────────────────────────────────┤
│  WfpEngine → fwpuclnt.dll     WinVerifyTrust     ETW/advapi32  │
│  hosts file · system DNS · scheduled task                      │
└───────────────────────────────────────────────────────────────┘
```

The window runs as **one elevated process** (`requireAdministrator` in
`app.manifest`), because opening the WFP engine and adding filters needs it.
Enforcement does not depend on the app staying open — the filters stay in the
kernel until removed or until the next reboot (see §6).

**Background service (0.99.199; on by default since 0.99.205).** With *Keep
protection running when GunWall is closed* on - the installer turns it on unless
the user unticked it before (`service-off.marker` in the data folder) - `GunWall.exe --service` runs as a Windows service
(LocalSystem) and runs the same engine whenever the window does not: after exit,
after sign-out, and from boot. Exactly one process owns the engine at a time —
ownership is an exclusive lock on `engine.lock` in the data folder, released by
Windows if the owner dies. The window claims it at startup by asking the service
over a named pipe (`GunWall.Handover.v1`, SYSTEM and Administrators only) and
holds it until it exits; the service takes it back then. Programs needing a
decision while the window is closed are queued in `pending-prompts.json` and
asked about when it opens. An open popup follows its program with every snapshot
(0.99.283): two in a row without it, compared by path or, where Windows hides the
path, by name, and the popup closes after a grace, saves no rule and has the engine
ask again. The rest of the enforcement on live connections -
direct-connection blocks, blocked domains, per-app access rules and the tamper
watch - is `EngineUpkeep`, which the window runs on every snapshot and the service
on its poll (0.99.203). A pause of protection is saved and finished by whichever
runs next. Since 0.99.229 the installed window runs as the signed-in user, without
administrator rights: the service runs the firewall and the window asks it for
every change over the engine pipe. Only the installed GunWall.exe at the console
may change anything, and with **Protect settings** on a change that loosens
protection needs an administrator unlock (one UAC, five minutes). A copy that runs
the firewall in its own window (portable, or the service turned off) still starts
elevated.

The code is already divided for that split. Everything below the window — the
firewall engine, rule store, DNS, metering, GeoIP, scanning — is a separate
library, **GunWall.Core**, with no WPF or WinForms in it. The window project
references it. A background service can host the same library later without the
engine being rewritten.

---

## 3. Projects and folders

Two projects in `GunWall.sln`:

| Project | What it is |
|---------|------------|
| `src/GunWall.Core` | The engine library: `Services/` and `Models/`. No WPF, no WinForms; the release checks enforce it. |
| `src/GunWall` | The window: XAML, controls, themes, tray, dialogs. References GunWall.Core. Builds `GunWall.exe`. |

Paths below are relative to the project that holds them: the first six rows and
the icon cache (`Services/IconService.cs`) are in `src/GunWall`; the rest are in
`src/GunWall.Core`.

| Path | Responsibility |
|------|----------------|
| `Program.cs` | Entry point (0.99.277). Runs the service, the emergency commands and the elevated helpers before the application object and its theme exist, then opens the window. |
| `App.xaml(.cs)` | The commands without a window (`RunWithoutWindow`), window start-up, theme dictionaries, global exception traps and fault classification. |
| `MainWindow.xaml(.cs)` | The shell: navigation rail, all panels, sampling loop, hand-drawn charts, dialogs. |
| `Controls/ScanRadar.cs`, `DecryptText.cs` | The network scan's radar, drawn only while a scan runs and it is on screen, and the Overview heading's decrypt effect (0.99.278). The heading's real text is there throughout, for screen readers. |
| `Themes/` | Dark and light palettes and all control styles (no third-party theme library). |
| `Models/` | Data types: connections, apps, rules, access policies, notifications, the system-rule catalog. |
| `Services/Wfp/WfpNative.cs` | Raw P/Invoke surface for WFP: layer and condition GUIDs, structs, entry points. |
| `Services/Wfp/WfpEngine.cs` | Safe managed facade over WFP. Filter construction, weights, removal, self-test. |
| `Services/Wfp/NetEventMonitor.cs` | Kernel net-event subscription for event-driven detection. |
| `Services/FirewallManager.cs` | The one class the UI talks to for policy. Owns the engine and the store. |
| `Services/HandoverService.cs`, `EngineOwnership.cs`, `ServiceEngineSession.cs`, `EngineThread.cs`, `PendingPrompts.cs`, `EngineStartup.cs` | The optional background service: who owns the engine, the hand-over, the service's engine on its own thread, prompts queued while the window is closed, and the startup steps the window and service share. The Windows service shell itself is `ServiceShell.cs` in the window project. |
| `Services/IEngine.cs`, `EngineAccess.cs` | Every operation the window asks of the engine, each tagged Read, Preference, Tighten, Loosen or Private (0.99.206). `FirewallManager` implements it in-process; the remote engine sends it to the background service. |
| `Services/Remote/` | The engine pipe: wire format, the allowlist built from `IEngine`, the service-side server and the window-side client. Built and tested; not yet switched on. |
| `Services/EngineUpkeep.cs` | Enforcement on live connections, shared by the window and the background service: direct-connection (P2P) blocks, blocked-domain blocks, per-app access rules, and the tamper watch. Returns what the user should be told; the window shows it, the service logs it. |
| `Services/DetectionHost.cs` | Runs detection: the 300 ms connection-table poll, kernel event subscription and its crash guard (`EventCrashGuard`). Hands every decision to one engine thread - the window's today, a service's later. |
| `Services/ConnectionHistory.cs` | The connection history (0.99.258): counts connections in memory on the engine thread, writes one text file per UTC day from a timer, keeps the limits, searches. Owns the `history` folder (SYSTEM and administrators only) and its settings, which are not in the profile. |
| `Services/UploadWatch.cs` | Upload alerts (0.99.261): bytes per minute and program for two hours in memory, the busiest finished hour per day for 30 days in `history\uploads.txt`, and the rule. Called once a second from `EngineUpkeep`. |
| `Services/SiteNotices.cs` | "Site blocked" notices (0.99.267). `BlockedLookups` carries names from the DNS watch, and addresses of dropped connections no rule explains, to the engine thread, in memory for about a second. `SiteNotices` is the rule: once per site and day, one a minute in the corner. `FirewallManager.FindSiteBlock` decides whether the block is GunWall's: an answer of `0.0.0.0` counts only for a list that is in the hosts file, no answer only for the custom list in Windows' DNS policy. Event 3008 arrives twice per lookup, the first time always with status 87 and no result. |
| `Services/DeviceBlocks.cs`, `DeviceCard.cs` | Blocked devices (0.99.279). `DeviceKeeper` decides from what is known which addresses are blocked: those of the device's hardware address, on the adapter they were seen on. An address goes when another device answers for it; behind another router it is not enforced; what is not known changes nothing. Router, DNS and DHCP server of any connected adapter never get a filter. `LanProbe` reads the neighbour table (`GetIpNetTable2`, both address families) every 5 seconds and on a network change, only while a device is blocked, and asks each blocked address directly every 30 seconds (`ResolveIpNetEntry2`), because the block itself stops the traffic that would refresh the table. `WfpEngine.AddDeviceBlock` installs both directions or none, at the weight of the blocklist. The profile holds hardware address, name and date; addresses and filter ids stay on the PC. `DeviceCard`: the panel's content. |
| `Services/SeenDevices.cs` | First and last time a network scan found a device, and the *New* mark (0.99.281). A file of the Windows user beside `ui.json`, written once at the end of a scan that finished; a file that cannot be read is not written over. `DeviceWeb`: whether ports 80 or 443 of a device take a connection, closed with a reset. |
| `Services/NetworkModes.cs` | Home and public networks (0.99.262). `NetworkModes`: which adapters are closed, a pure function from what is known; not known is closed. `NetworkProbe`: reads adapters, router address and the Network List Manager off the engine thread, when Windows reports a change and every 5 to 15 seconds. `FirewallManager` installs `WfpEngine.AddClosedNetworkRules` per closed adapter (`FWPM_CONDITION_IP_LOCAL_INTERFACE`), above app rules and below lockdown, new filters before the old ones go. |
| `Services/RuleHours.cs` | Rules on a schedule (0.99.263). `RuleHours`: is it time, and until when, with the time passed in. `HoursKeeper`: once a second and after every change it compares what should be blocked with the filters that exist; there is no timer to miss. A program's hours are an extra `BlockApplication` beside its rule (`StoreData.ProgramHours`), installed before any allow at start-up, repair, import and protection on. A custom rule with hours is installed or removed by the clock. With Protect settings on, the time zone is kept in `StoreData.HoursZone`, because every Windows user may change it. |
| `Services/SecurityCheck.cs` | The Security page's check card and the Overview's line (0.99.260): a pure function from facts to lines, where null means "not known" and is never fine. The window reads the facts when a page opens or something changes, and its buttons use the existing switches. |
| `Services/UpdateService.cs`, `ReleaseSignature.cs` | The update check and download (0.99.259): the `.sig` file of a release is verified (ECDSA P-256, two built-in public keys), must name the release's version, and is the only source of the checksum the installer is compared with. |
| `Services/ConnectionDetector.cs` | The approval pipeline: which apps to prompt for, monitoring-mode seeding, Packet Log verdicts (including drops by other software), country/ASN reactions. The window only displays its results. |
| `Services/AppRuleEngine.cs` | Pure, testable first-match-wins evaluator plus the IP scope classifier. |
| `Services/DnsResolver.cs`, `DnsMessage.cs` | Resolver, DoH transport, blocklists, CNAME-chain inspection, wire-format parsing. |
| `Services/EtwByteMeterService.cs` | Real-time ETW session against the kernel network provider. One per process that runs the engine, owned by `FirewallManager`, with a separate count for each of its two readers: the window and the upload alerts. |
| `Services/GeoIpService.cs`, `GeoData.cs` | Country and ASN attribution, local database or self-hosted API. |
| `Services/NetworkMonitor.cs`, `ConnectionService.cs` | Live connection tables and throughput. `IpAdapters` is the only place that asks Windows for its network adapters: on .NET 10 the list also holds the filter layers of each card, with the same byte counters. |
| `Services/ServiceAttributionService.cs` | Maps process identifiers to the Windows services they host. |
| `Services/ServiceSidService.cs` | Derives a service's own security identifier, so one service can be filtered inside a shared host. |
| `Services/DnsObservations.cs` | Shared name-to-address memory behind domain rules and direct-connection detection. |
| `Services/DnsEventMonitorService.cs` | Passive ETW observer of the Windows DNS client; records answers without intercepting them. |
| `Services/AppUsageService.cs`, `NetworkStatsService.cs` | Usage history and traffic attribution. |
| `Services/RuleStore.cs` | JSON persistence of every rule and setting. |
| `Services/ProfilePreview.cs` | What importing a profile would change (0.99.271): compares two profiles and changes nothing. It runs in the window, which then sends the service the text it previewed. A new setting is shown unless `LeftOut` names it. |
| `Services/UiPrefs.cs` | Per-user UI preferences (`%AppData%\GunWall\ui.json`): theme, zoom, tray, notifications, colours. Copied from the profile once; Local on `IEngine`, so the window answers them itself and the service never sees them. |
| `Services/DiagnosticLog.cs` | Always-on log with a deduplicating in-memory error buffer. |
| `Services/SignatureService.cs`, `HashService.cs` | Authenticode verification and SHA-256 hashing, cached per version of a file (path, size, write time). `KnownFiles.cs` keeps the last results for display between starts; no decision reads it. |

---

## 4. The WFP engine (`Services/Wfp`)

### Identity

Every object GunWall creates is tagged with its own **provider** and lives in
its own **sublayer**. This is what makes clean removal possible: the sublayer can
be deleted by key, which removes every filter inside it, even if the stored list
of filter identifiers is lost to a crash.

### Policy model — Zero-Trust default-deny

At startup the engine installs only GunWall's own self-permit and whatever the saved
profile calls for; a fresh install adds no blocking filters. When Zero-Trust mode is enabled it
installs a low-weight block-all baseline plus per-app permits above it, so an
application reaches the network only once it has been approved. Loopback and
core Windows networking are permitted by infrastructure filters at the highest
weight so the machine keeps working.

With Zero-Trust off, GunWall observes without enforcing and only the explicit
rules the user created apply.

### Weights

Filter weight decides which rule wins within the sublayer — highest first, first
terminating match ends evaluation. The ordering, from the top:

| Weight | Purpose |
|--------|---------|
| Highest 64-bit value | A program's **Block device-local** (0.99.270): it has to outrank the loopback permit |
| `0x0F` | Loopback permit |
| `0x0E` | Lockdown |
| `0x0C` | Block rules - per-app, custom, and blocked devices |
| `0x0B` | Allow rules - per-app, custom, and GunWall's own self-permit |
| `0x08` | Zero-Trust block-all baseline |

While protection is off, `WfpEngine` installs nothing but lockdown: every method that adds a rule's
filters first asks `ProtectionOn` (0.99.264). The rules are recorded, and turning protection on
installs them from the store.

Lockdown deliberately sits *below* the loopback permit so that "block
everything" cannot hard-lock the local stack.

A rule on a service's port names the remote port on the connect layers and the local port on the
receive/accept layers (`WfpEngine.PortsFor`). Address blocks are installed on both.

### Layer coverage

Sixteen layers are wired: outbound connect, inbound accept, listen, resource
assignment (bind), inbound and outbound transport, outbound ICMP error, and IP
forwarding — each in v4 and v6. Forwarding matters because traffic merely
*routed through* the machine, via a bridged VM or a mesh VPN peer, never reaches
the ALE layers at all.

### Verifying the kernel surface

Layer and condition identifiers cannot be validated by compiling; a wrong one
either fails silently or, worse, resolves to a different real layer and filters
the wrong thing. `WfpEngine.VerifyLayers()` therefore probes every layer and
condition by installing a filter and immediately deleting it. The probe is a
**permit** action at **weight 0** (below every real weight), **non-persistent**,
and removed within microseconds, so it cannot block traffic, weaken a block, or
survive a crash. Conditions are probed separately, because a layer probe
structurally cannot catch a bad condition identifier.

This exists because three incorrect identifiers shipped undetected for months.
Anyone touching this layer should run it (Settings → Preferences → *Verify
kernel layers*) and check the result.

### Fault tolerance

Optional filters go through `TryAdd`, which tolerates a layer this Windows build
does not expose. Failures are recorded to the diagnostics log, deduplicated —
previously they went only to the debugger and were invisible in release builds.

### Reactive enforcement

Entity rules (country, ASN, scope, P2P) cannot be expressed as a single static
filter, because the facts are not known until a connection appears. These are
enforced **reactively**: the sampling loop evaluates each new connection, and a
block verdict installs a per-address filter and tears down the
session. Filter identifiers are stored under the owning rule so that changing
the rule removes everything it accumulated.

---

## 5. Detection

Detection is **event-driven** off the WFP kernel event stream rather than
polling, with a 1-second sampling loop for the interface, throughput, and
reactive rule evaluation. Process enumeration is cached with a short TTL, since
the naive approach called `Process.GetProcesses()` several times a second.

Each sampling step is isolated: one failing step degrades its own feature rather
than blanking the interface, and errors are counted and surfaced in the
diagnostics export.

---

## 6. Persistence

Rules and settings live in `%ProgramData%\GunWall`, or beside the executable
when a `portable.txt` file sits next to it (`ProfilePaths`). The format is plain
JSON that can be read, backed up, or deleted by hand; the VirusTotal API key is
the one encrypted value (DPAPI, machine scope, `SecretProtector`). Backups are
taken on demand or on each launch, and the profile is copied to
`rules.pre-<version>.json` before a new version first writes to it.

Settings in `rules.json` that this version does not know come from a newer one. `RuleStore` holds them
beside the profile and writes them back with every save (0.99.282), so a version that runs in between does
not switch them off. They are in no export, backup or diagnostics file; an import neither brings nor
removes them, and *Remove all GunWall filtering* discards them. Fields inside a rule are not kept. `ui.json`
works the same way.

Any program may create folders and files under `%ProgramData%`, so the data folder is
claimed before anything in it is read (`DataFolderAccess.Claim`): while users other than
SYSTEM and Administrators can write to it, entries those two do not own are renamed to
`<name>.not-trusted-<date>`, then the folder is closed. A closed folder is trusted as it
is. The installer runs this (`--elevated claim-data-folder`) before it changes any owner,
and the service and an elevated window run it at every start.

Persistence is two-layered, and both layers matter:

- **On disk** — so the interface can show what is configured.
- **In the kernel** — filters stay installed when the app is closed. They are
  not persistent across a reboot, by design: a reboot is a guaranteed way back
  from any filter GunWall lost track of. GunWall reinstalls them from the profile
  at startup, before anything else.

Because the two can drift (a crash between adding a filter and saving its
identifier), removal never relies solely on the stored list: deleting the
sublayer by key clears everything GunWall ever installed, and a stored identifier
is acted on only after the filter is proven to be in GunWall's sublayer — the
kernel reissues identifiers after a reboot.

---

## 7. DNS

The resolver is written from scratch — message parsing, caching, and forwarding
— with no DNS library. It listens on both IPv4 (127.0.0.1) and IPv6 (::1) loopback and nothing else.

GunWall does **not** point the machine's DNS at itself. An earlier version could
redirect every adapter to the resolver; that was removed in 0.95.0. (The separate
*Filtering DNS* setting still assigns a public resolver such as Quad9 when asked
— that is a choice of upstream provider, not a local interception, and carries
none of the conflict below.) Claiming
port 53 puts a firewall in direct competition with other software that also
claims it - security suites' DNS protection and VPN leak protection especially -
and on hardware the losing case was stark: plain UDP and DNS-shaped UDP crossed
loopback normally while replies from port 53 were discarded before delivery,
with the resolver reporting every query answered. The machine appeared to lose
its internet connection for a reason no amount of application code could fix.
Anything that wants the resolver now points at it deliberately.

Forwarding is either plaintext UDP or **DNS-over-HTTPS** (RFC 8484: the wire
query POSTed as `application/dns-message`). Built-in DoH endpoints are addressed
by IP, so enabling encryption needs no plaintext lookup to bootstrap itself.
When DoH fails, the default is to **fail closed** rather than silently
downgrade; plaintext fallback is opt-in and stays with the same provider.

Upstream replies are validated before use: only a genuine answer (`NOERROR`) or
a definitive "no such name" (`NXDOMAIN`) counts as a result, and only those are
cached. A failure code carried inside an otherwise-valid HTTPS response is a
failure, not an answer - caching one would replay it to every retry until the
entry expired, and clients retry hardest exactly when they are failing.

Blocklists are applied two ways. A lookup sent to this resolver for a blocked
name is refused outright. Separately - and this is what makes the list effective
on a machine that does not use this resolver at all - the passive observer
reports which addresses a blocked name resolved to, and connections to those
addresses are blocked in the kernel. The second path cannot be evaded by an
application choosing its own DNS server. The resolver also inspects the
**CNAME chain** of every answer, so a tracker cannot evade a blocklist by
aliasing from a clean first-party name; a cloaked answer is refused and never
cached. Answers additionally feed a resolved-address memory, which is what makes
"block direct connections" meaningful — a public address an application dials
without ever looking it up by name is a direct connection.

---

## 8. Metering

Per-application bandwidth has two engines:

- **Measured** — a real-time ETW session against the Microsoft-Windows-Kernel-
  Network provider, hand-parsed from the raw event records, attributing bytes to
  process identifiers. Opt-in.
- **Estimated** — measured adapter totals apportioned across applications by
  their share of active connections. Always available.

The measured engine is opt-in because it is the most delicate interop in the
project. A watchdog degrades to the estimate if the session stops producing
events while traffic is flowing, so a metering failure can never blank the usage
data, and the interface always states which engine produced the numbers.

The upload alerts use the measured engine only, whether or not the option is on for the
window. They count sends whose destination address in the event is on the internet: not
loopback, private, link-local, multicast or broadcast, and not an IPv6 address in the same
/64 as this PC. The estimate is never used for them: it cannot say which program sent.

---

## 9. Threading and the UI

The interface is a single WPF window with panels rather than pages. Long
operations — reverse DNS, VirusTotal lookups, blocklist downloads, GeoIP —
run off the UI thread and marshal back through the dispatcher. Shared state
crossing threads is lock-guarded; an early bug came from unsynchronised
dictionary writes across sampling loops.

Charts are drawn by hand onto a canvas rather than with a charting library, in
keeping with the zero-dependency rule.

### Window chrome

The window is a sidebar and a content column. The sidebar is 238px: brand, a
scrolling nav in three groups, and the **posture module** docked to the bottom —
state, the sentence explaining it, the firewall control and lockdown, together,
because the controls that change the posture belong with the posture they change.

Docking order matters. The posture module is declared *before* the nav
`ScrollViewer` so it claims the bottom edge first and the nav takes what remains.
Declared after, the nav would take the remaining space and push it out of view.

The content column is a 54px top bar over the panel host. The top bar answers
what the machine is doing — engine state, throughput — not what the operator
wants done, which is the sidebar's question. Search sits at its left: Ctrl+K
focuses it, typing filters the thirteen destinations, Enter navigates.

**Each control appears once.** The firewall toggle lives in the posture module
and nowhere else; lockdown likewise. The hero keeps only Snooze / Resume
(plus Check for updates), because a snooze is the one state the posture module
cannot exit. This is not tidiness —
a control offered twice is a state you have to verify twice, and when the two
copies were labelled differently they read as disagreeing.

There is **no footer**. One existed until 0.99.43 and was removed when the
posture module and top bar made three of its five readouts duplicates. Its two
unique readouts were rehomed: session totals to tooltips on the top bar rates,
and metering mode to a degraded banner on Traffic shown only while metering is
estimated. The rule that produced that split is worth keeping: a caveat about
how to read a figure belongs on the screen with the figure, and only while it
applies.

### Icons

`Themes/Icons.xaml` holds every icon as a `Geometry`, converted from the design
source. Icons are **stroked, never filled** — `Fill="{x:Null}"` is required, not
stylistic; a Lucide glyph left to fill renders as a blob. They are authored on a
24-unit canvas and drawn smaller through a `Viewbox`, which scales the stroke
with the shape exactly as SVG does.

The dictionary is merged into the shared set rather than either palette, because
geometry does not invert with theme — only the ink flowing through it does. That
ink is inherited from `Foreground` rather than assigned, so an icon in a nav row
takes that row's colour without anything repainting it, which also keeps it clear
of the binding-override rule below.

### Tables

Ten screens are `ListView` + `GridView`, and all of them draw from three styles in
`Themes/Controls.xaml`. Retemplated rather than replaced with `ItemsControl`:
that keeps selection, sorting and virtualisation,
and the visual delta at the end is small.

Each table carries its empty message in `Tag`, shown on `HasItems=False`. Each
also carries an implicit `TextBlock` style in its `Resources` giving every cell
`TextTrimming="CharacterEllipsis"` — most columns are `DisplayMemberBinding`,
which yields a bare `TextBlock` with no template to set it on. That scope is
required rather than convenient: resource lookup walks the **logical** tree, and
a generated row's logical parent is the `ListView`, so the same style placed in
the `ControlTemplate` would never be found. On
several screens an empty table is the good outcome, so it says so rather than
looking broken.

Sorting is one class handler in `Controls/Table.cs`. A `GridViewColumn` names the row
property it sorts by in `gw:Table.SortBy`: the number, time or address behind the
cell, not its formatted text. Only the view is sorted; the collection keeps its own
order, so the per-second updates still touch only the rows that changed. Columns of
buttons have no `SortBy` and do not react to the pointer.

Tables do not scroll sideways, so their columns have to fit the window. A second class
handler in `Controls/Table.cs` narrows the columns that carry `gw:Table.Min` when a
table is short of room, each in proportion to what it can spare, and restores the
declared widths when the window grows. Columns without a `Min` (buttons, times,
verdicts) keep their width. Applications and Connections have their own fitting code.
One trap is worth stating because it is invisible until it bites: overriding the
`ListView` template **must** keep
`Style="{DynamicResource {x:Static GridView.GridViewScrollViewerStyleKey}}"` on
the inner `ScrollViewer`. The column header row lives in that ScrollViewer's
template. Drop it and every table renders its rows correctly with no headers at
all, which looks like a layout fault rather than a missing style.

Rows sit on the background separated by hairlines — no card, no radius, no gap.
**Hover and selection must not look alike**: hover is `row-hover`, half the
strength of `hover`, because it only says where the pointer is. Selection is
`brand-bg` with a 2px `brand` inset, because it says which row a rule is about
to change. Both live in `BorderThickness` so selection does not alter row height.

### Theming, and the one rule that keeps being broken

Colour has exactly one home: `Themes/Theme.Dark.xaml` and `Themes/Theme.Light.xaml`.
A colour defined anywhere else is a defect, and the release checks enforce it. `Themes/Controls.xaml` holds styles, metrics and type sizes — no
brushes, no `Color` resources.

The two palettes are written out separately on the design's explicit
instruction. Light is **not** an inversion of dark: the accent darkens, the
status hues darken hard because the saturated dark-mode green and amber fail on
white, and `brand-hi` darkens in light where it lightens in dark. Nothing is
derived programmatically from the other theme.

`ApplyTheme` switches themes by **replacing** the palette dictionary in
`Application.Current.Resources.MergedDictionaries` — it finds the existing one
by source name rather than by index, so merging another dictionary ahead of it
cannot make theme switching overwrite the wrong thing.

That replacement is the source of a defect this project has now shipped twice:

> **A `StaticResource` reference to a palette key freezes at load.** It resolves
> once against whatever `App.xaml` merged, which is always the dark palette, and
> never moves again. The element keeps the dark value for the life of the
> process, in both themes.

Every reference to a palette key must be `DynamicResource`, or a runtime lookup
through `Application.Current.FindResource` from code. There is a second half to
that rule, learned the hard way in 0.99.43:

> **Code must not assign a brush property that markup already bound.** A local
> value does not bypass a DynamicResource for one assignment — it destroys the
> binding. The element keeps that colour in every theme thereafter.

Properties that vary with *state* rather than theme — a role dot, a status pill —
have to be painted in code. Those are allow-listed in the check, and the
allow-list is only safe because `ApplyTheme` re-runs the painters after every
swap. That repaint is itself asserted; without it, every allow-listed element
freezes. The check named
`late-binding` fails the build on any static reference to a palette-only key.

Two related rules, both learned the same way:

- A value that must **invert between themes** belongs in the palettes, not the
  shared dictionary. The chart series were in the shared dictionary until
  0.99.41 and the upload line was invisible on light.
- **Theme parity compares key names, not values.** Both palettes defining a key
  proves nothing about either value being right; the light row-hover carried the
  dark value through several releases with parity passing.

The five category colours (signature status) are the deliberate exception. They
are **user data**, not chrome: they live in `Services/CategoryPalette`, are
editable on Settings, and appear only as the swatch in that list, the dot in the
Applications table, and the legend above it. They are not used anywhere else in
the interface, and the interface's own colours are never used for them.

---

## 10. What is intentionally not here yet

- **Filters cannot be protected from other administrator processes.** The
  installed window no longer runs elevated (0.99.229) - the background service
  does, and checks who asks it for a change - but anything running as an
  administrator can still remove WFP filters. Removal is detected and undone
  instead (see §4). The portable copy runs the firewall in its own window, so it
  still runs elevated.
- **No code signing.** Builds carry no Windows (Authenticode) signature, which is also why
  behavioural antivirus sometimes flags them. Updates are signed with the project's own key
  instead (`ReleaseSignature.cs`), which GunWall checks and Windows does not.
- **No kernel-mode callout driver.** Mature user-mode WFP firewalls do not use
  one either; it would require driver signing and carry BSOD risk that
  contradicts being free, portable, and install-free.
- **No packet payload inspection.** GunWall filters connections and resolves
  names; it does not read traffic contents.
- **No secure (tamper-protected) filters or boot-time filters.** Both carry
  lockout risk and need a guaranteed recovery path first.

These are tracked in [`ROADMAP.md`](../ROADMAP.md). The WFP facade is kept
deliberately small and honest so they can be layered on without rework.

---

## 11. Dependency policy

**One third-party NuGet package: WPF-UI**, for the Fluent window, title bar,
toggle switches and its base control dictionaries (MIT; licence in
`third-party-licenses/`). Everything else uses the .NET base class library, the
Windows Desktop framework and direct Win32 P/Invoke - credential encryption
included, through the framework's DPAPI wrapper. This keeps the supply chain
trivial to audit — a firewall that pulls in a dozen opaque dependencies undermines
its own promise.

This applies to functionality that would normally justify a library: the DNS
resolver, the ETW metering, the GeoIP lookups, the domain heuristics, and the
charts are all hand-written.

---

<div align="center"><sub>Guard your network. Bismillah.</sub></div>
