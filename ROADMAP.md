<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="branding/png/banner-slim-dark.png">
  <img src="branding/png/banner-slim-light.png" alt="GunWall" width="100%">
</picture>

</div>

# GunWall Roadmap

This document tracks GunWall's path to **full feature parity with mature reference firewalls** on the Windows Filtering Platform, and beyond. It is exhaustive: every capability a complete WFP firewall is expected to have is listed, marked ✅ done, ◐ partial, or ☐ planned.

**Nothing here is tied to a version number.** Work is grouped by what it touches
and how risky it is, not by the release it lands in. Ordering within a group is a
rough sense of value, not a queue — items get picked up when they make sense, and
a version number attached to a plan is a promise about sequencing that this
project has no reason to make. What shipped and when lives in
[`CHANGELOG.md`](CHANGELOG.md); this file is only about what is true now and what
is still open.

GunWall remains **WPF / .NET 10, window and background service in one EXE (installed or portable), one NuGet dependency (WPF-UI), MIT**. See the "Architecture & language" note at the bottom for why it stays single-language.

---

## ✅ Shipped

**Engine & enforcement** — event-driven WFP detection (kernel net-event stream, not polling) with crash-loop self-recovery · Zero-Trust default-deny with persistent per-app approval · lockdown · stealth mode · per-app allow/block, directional, timed (auto-expiring) and silent (muted) rules · temporary allows (an hour, until the program closes, until restart) · allowed folders · undo for every decision · critical-process protection · persistent filters with stored IDs for clean removal.

**Rules** — custom rules by IP / CIDR / port / protocol / direction / local-port · manual IP blocklist · curated system-rule library (~21 presets + secure baseline).

**Threat & privacy blocking** — telemetry & Windows-Update blocklists via hosts file **with automatic WFP firewall-rule fallback** when the hosts file is blocked · filtering-DNS selection (AdGuard / Quad9) · on-demand online list updates.

**App trust** — **Authenticode signature verification** (valid / unsigned / invalid via WinVerifyTrust) · SHA-256 tamper detection · VirusTotal hash lookup · verified-publisher column and colored signature in alerts.

**Visibility** — connection inspector (TCP+UDP, IPv4+IPv6) with close / block / terminate · live Packet log (+CSV) · searchable connection history (off by default) · throughput graph · activity feed · LAN network scanner · reverse-DNS host resolution.

**Management & UI** — profiles (import/export, with a preview) · versioned backups (auto + manual) · Windows Firewall status/on-off/import · diagnostics export · run-at-startup (UAC-skipping scheduled task) · start-minimized · close-to-tray with active-firewall exit warning · configurable alerts (timeout, default action, sound, tray, snooze) · light/dark theme · search bar · always-on-top · update checker.

---

## ☐ Open

### Fix bucket — known faults, reported from use
- ✅ **Ads & trackers takes the whole internet down** *(0.99.159)* — removed: it only
  switched DNS to AdGuard, and the failure lies outside GunWall. The Filtering DNS
  card uses the same mechanism and now logs every change to diagnostics.
- ✅ **Signature check off the UI thread for new applications** *(0.99.160)*
- ☐ **Occasional first-draw freezes, ~270–500 ms** *(0.99.154 onwards)* — one-off,
  on the first render of a panel (seen on the Rules and Firewall tabs). Watched,
  not chased: the `RebuildAppsList+layout` timing and the per-panel freeze lines
  attribute any that recur. Acted on only if they repeat or grow.

- ✅ **Single instance** *(0.99.157)* — a second launch shows the running window
  and exits (trap 2.46); likely explains the 18 September protection-OFF case
- ✅ **GeoIP after the restore** *(0.99.158)* — 6.2 s at cold boot no longer stands
  ahead of protection; tables now swapped in one write (trap 2.47)
- ◐ **Store app rules follow updates** *(0.99.163)* — a rule moves to the new
  versioned package folder instead of being pruned as dead. In the build; not yet
  observed on hardware, because no Store app has updated during a logged session.
- ☑ **UWP / Microsoft Store app support** — Store/UWP apps are detected from their package path, shown with their real display name and a "Store" badge, with package-family identity surfaced in the Properties dialog. They are ruled by executable path (the proven enforcement path), which covers the common case without package-SID interop.
- ✅ **Service & network-app categorization** — connections name the hosted service, and services can be blocked individually by their own identity.
- ✅ **Complete country coverage** — ✅ IPv6 GeoIP, which was the largest gap. ✅ **destinations with no country are counted and reported** instead of silently dropped, and the map draws twice as many connection arcs. ✅ *(0.99.172)* the Connections table names why an address has no country — this PC, local network, multicast, not routed, not in the GeoIP data, or no GeoIP data — instead of leaving the cell blank.
- ✅ **Network scan** — ✅ likely OS from reply TTL, gateway identification from the routing table, NetBIOS names where reverse DNS has none, and randomised-MAC detection. ✅ vendor identification from the MAC address (IEEE registry), device notes, and copying. ✅ mDNS / Bonjour device names, models and `.local` host names (0.99.181).

- ☐ **Pico / subsystem process support** — identify WSL and other minimal-process traffic.
- ✅ **App icons in the list** — each executable's icon is shown in the Application column.
- ✅ **App properties dialog** — a per-app detail window (path, publisher, hash, signature, type/package, counts) with **Open file location**, **Copy path** and a notes field.
- ✅ **Purge unused apps** + **keep-unused toggle** + **purge expired timers** — manual purge buttons plus a setting to hide apps with no rule and no live connections.
- ✅ **Protected ("undeletable") rules** — a custom rule can be marked protected; it then refuses deletion until unprotected. (Per-app *disable-notifications* is the existing Mute action.)
- ◐ **Color-highlight customization** — ✅ user-editable colors for signed / unsigned / system / invalid / unknown (Settings → Appearance - Category colors). Remaining: the **special**, **pico**, **undeletable** and **connection** categories (need the underlying detection).
- ✅ **Per-app notes** — attach a free-text note to any app (in the Properties dialog).

### Notifications, blocklists & logging
*Managed C# throughout. No kernel risk.*
- ✅ **Fullscreen-silent mode** — approval popups are held back while a fullscreen app/game/presentation is foreground (detected via the OS notification-state signal), and appear once it ends.
- ✅ **Confirmation prompts** — confirm-before-clearing the Activity / Packets logs, and an always-confirm-on-exit option (on top of the existing active-firewall exit warning).
- ✅ **Notification exclusions** — alerts are categorised (security, protection changes, network, rules) and each category can be silenced independently. *(GunWall currently raises a single new-app approval prompt, so this waits on having multiple notification categories to exclude.)*
- ◐ **Domain blocking beyond the application layer** — a blocked domain is enforced against the application that requested it, which carries no collateral. Where the process cannot be identified, GunWall falls back to a global address block and withholds it if the address serves anything the user has not blocked. ✅ *(0.99.173)* **per-domain override**: `!!name` in the DNS resolver's blocklist forces the address block even when the address is shared, and the Alerts page names what else it cut off.
- ◐ **Blocklist controls** — ✅ an allow level: `@@name` permits a name even when a category or preset blocks it, using the syntax adblock lists already use. ✅ **excluding an application**: an app can be exempted from kernel domain blocking, so a browser used for development is not cut off by a list. ✅ *(0.99.173)* **per-domain choices inside a category**: Security - a category - **Show domains** lists every name with a tick; unticked names keep working while the category is on, and the choice survives list updates. Remaining: an additional curated list.
- ✅ **Logging upgrades** *(complete)* — blocked/allowed events to the **Windows Event Log** (toggle), a configurable **log-size limit** (live-row cap + CSV rotation size), and a separate **error log viewer** with deduplicated entries.
- ✅ **View & tray niceties** — ✅ autosize columns, **tray single-click**, and **UI size / zoom**. ✅ *(0.99.173)* **app icon size** (small / medium / large). Full icon/tile view modes were considered and not taken: the Applications list is a table people sort and scan, which those modes do not serve.

### Upgrade and data preservation
*Managed C# and the installer script. No kernel risk. Nothing a user configured may
be altered by installing, uninstalling, resetting filters, or by a profile that
fails to parse.*

- ✅ **`--unblock` must not clear the store** *(0.99.130)* — `RemoveAllFiltering()` ends with
  `_data = new StoreData(); _store.Save(_data);`, and the uninstaller calls it via
  `GunWall.exe --unblock` in `InitializeUninstall()` *before* asking whether to
  keep the profile. Choosing **No** at that prompt therefore preserves a file that
  was emptied minutes earlier, so an uninstall-then-reinstall loses every rule and
  the VirusTotal key while reporting that it kept them. Removing filters and
  discarding decisions are two operations sharing one path; the uninstaller needs
  only the first. Splitting them makes the prompt honest.
- ✅ **Credentials must survive a filter reset** *(0.99.130)* — `ResetSettingsToDefaults` has a
  keep-list naming `VirusTotalApiKey`; `RemoveAllFiltering` writes
  `new StoreData()` unconditionally and has no equivalent. The key is issued by
  another service and cannot be regenerated from inside GunWall, so it should
  outlive an operation about filters.
- ✅ **A corrupt profile is discarded silently** *(0.99.135 — kept as `rules.json.unreadable-<timestamp>`)* — `RuleStore.Load()` catches every
  exception and returns a fresh `StoreData` with no log line. The next save then
  overwrites a possibly recoverable file with defaults. Log it, and keep a `.bak`
  before the first overwrite.
- ✅ **Pre-upgrade profile snapshot** *(0.99.164)* — `rules.json` is copied to
  `rules.pre-<version>.json` on the first run after a version change, before
  anything writes to it; the newest three are kept.

- ✅ **Credential at rest** *(0.99.167)* — the key is stored only as a DPAPI
  machine-scope blob; a plain-text key from an earlier version is encrypted on
  first start, and the copies beside the profile (snapshots, backups, named
  profiles) are re-encrypted with it. *Was:* `rules.json` held the VirusTotal API key in plain
  text. The diagnostics bundle redacts it correctly, but the raw profile does not,
  and users are routinely asked to attach a profile to a bug report with nothing
  warning them a credential is in it.
  Encrypt with DPAPI at machine scope, which also makes the profile safe to
  attach.
- ✅ **Show that a key is set** *(0.99.167)* — the card states the key is saved and
  encrypted, masked, and what an empty box plus Save does; a key this machine
  cannot decrypt is reported as such. *Was:* `VtApiKeyBox` is a `PasswordBox` that is never
  populated, deliberately: a stored secret is not echoed back. The only indication
  is a `"A key is saved."` line beside an empty-looking box, which reads as data
  loss. Show masked dots or the last four characters. Never the key.

- ✅ **Restore toggle-applied blocks after a restart** *(0.99.154)* — system rules,
  scope blocks, custom rules, the IP blocklist and the WFP half of curated
  blocklists come back on restart, repair and protection ON; reactive blocks
  re-form from traffic (trap 2.43)

### Updates
- ✅ **Automatic update checking** *(0.99.147)* — Daily / Weekly / Monthly, off by
  default; optional download, skipped on metered connections; the installer is
  re-verified at install time and never run without a press; yellow tray dot while
  protection is on.

### Network scan
- ✅ **Copy device details** *(0.99.147)* — IP, MAC, vendor, host, a row, or the whole
  table as tab-separated text; `Ctrl+C` on selected rows.
- ✅ **Device names over mDNS** *(0.99.181)* — the name a device announces
  (Bonjour / DNS-SD), its model on hover, and its `.local` host name.

### Optimisation
Ranked by evidence. Items below the line are measured from 0.99.152 onwards by
`PerfMonitor` and will be ordered by what the diagnostics show.

- ✅ **Idle rendering, hidden-window painting, list refills, scrolling** *(0.99.148)*
- ✅ **GeoIP memory** *(0.99.151)* — shared strings, streaming, freed memory
  returned: 364 MB to 116 MB for the tables, lookups byte-identical. Measured in
  use: 354 MB to 221 MB for the whole application.
- ✅ **Layout-free animation** *(0.99.151)* — nothing animates a size or margin
- ✅ **Performance evidence in diagnostics** *(0.99.152)*
- ✅ **Vendor database off the startup path** *(0.99.156)* — 5.9–6.4 s at cold boot
  no longer stands ahead of the restore
- ✅ **Self-permit installed once at startup** *(0.99.156)* — and service blocks no
  longer race the repair
- ✅ **Embedded fonts** *(0.99.153)* — plain JetBrains Mono 2.304 replaces the Nerd
  Font build of the same version: 9.6 MB to 1.1 MB. Measured identical in every
  width, the line metrics and all but 13 outlines, which the patcher had redrawn as
  icons and the interface does not use.
- ✅ **First application-list build off the UI thread** *(0.99.153)* — signature and
  icon caches warmed in the background; the first build froze the UI for up to 3.3 s
- ✅ **Graph timer stops while hidden** *(0.99.153)* — ~980 idle ticks per five
  minutes with nothing on screen
- ✅ **GeoIP parse garbage** *(0.99.172)* — a load allocated 518 MB of short-lived
  data; lines are now read into a reusable buffer and split as spans, and it
  allocates 154 MB. The benchmark's 250,000 lookups were unchanged.
- ✅ **Recovery commands no longer load GeoIP** *(0.99.158)*
- ✅ **Filter enumeration** *(0.99.169–0.99.171)* — GunWall lists its own filters
  with `FwpmFilterEnum0` instead of `netsh`, reading a `FWPM_FILTER0` layout checked
  field by field against the Windows headers. Both listings were compared on two
  machines and gave the same ids; `netsh` was then removed.
- ☐ *To be ranked from 0.99.152 diagnostics* — per-snapshot cost of each panel and
  enforcement step, UI freezes and their causes, GC pause share, idle CPU, and
  whether threads, handles or memory climb over a long session.

### Database freshness
*Managed C# throughout. No kernel risk. Both databases are already downloaded on
demand and stored beside the profile; this is about keeping them current and about
the first-run experience.*

- ✅ **Daily background refresh of the GeoIP and MAC vendor databases** *(0.99.134)* —
  **off by default**, enabled from Settings. A stale country table quietly
  misattributes connections and a stale IEEE registry quietly misattributes
  hardware, and neither failure announces itself. Requirements:
  - Opt-in only. A firewall that reaches the network on a schedule the user did
    not ask for is the thing GunWall exists to prevent.
  - Each database refreshes independently; a failure on one must not lose the
    other, matching the existing per-registry behaviour for MA-L / MA-M / MA-S.
  - Host pinned and re-checked after redirects, as the updater and the vendor
    download already are.
  - Failures recorded and surfaced, never silent — a refresh that has been
    failing for a month must be visible, not assumed working.
  - Replace only on a complete, validated download. A truncated file must not
    overwrite a working table.
- ✅ **First-run offer to download the databases** *(0.99.134; since 0.99.184 part of the
  first-run welcome screen, which shows each download until it is loaded; 0.99.186 adds an
  "Update complete" screen after upgrades)* — on a genuinely fresh install
  with neither database present, ask once whether to download them. Conditions:
  - **Never shown after an upgrade.** Users enable and disable these deliberately,
    and re-asking every release is how a prompt becomes something people dismiss
    without reading.
  - Shown only when there is **no sign of a prior installation** — no profile, no
    stored databases, no prior version recorded. Any evidence of previous use
    means the absence of a database is a choice, not a gap.
  - Asked once and the answer recorded, so declining is durable.

  *To decide before building:* what counts as proof of a prior installation.
  A profile that exists but is empty is ambiguous — it is what a fresh install
  produces on first launch, and also what the uninstall defect above leaves
  behind. The marker should be something written deliberately on first run rather
  than inferred from the presence of a file.

### Kernel hardening

- ✅ **Privileged service** *(0.99.199–0.99.232)* — a Windows service runs the
  firewall from boot, before anyone signs in; the window is a client that opens
  without administrator rights. Only the installed GunWall at the console may change
  anything, and **Protect settings** puts loosening changes behind an administrator
  unlock.
*Touches the WFP filter set. Every item here needs hardware verification and a removal path before it ships.*
- ◐ **Kernel verdict visibility** — ✅ the packet log records what the kernel did, not only what GunWall would have decided, and names a drop caused by other software on the machine. Remaining: attributing that drop to the specific filter responsible.
- ◐ **Expanded WFP layers** — **16 layers wired and verified on hardware**: outbound connect, inbound accept, listen, **resource assignment** (bind, TCP *and* UDP), inbound/outbound transport, outbound ICMP error, and **IP forwarding** — each v4 and v6. Shipped as opt-in, removable rules through the fault-tolerant filter path.
  - ✅ **Kernel layer self-test** — probes every layer *and condition* the kernel accepts, using a permit filter at weight 0 that is non-persistent and deleted immediately. This surfaced three incorrect WFP identifiers that had been failing silently, including one that had disabled IPv4 stealth-mode ICMP suppression entirely.
  - Remaining: ALE_CONNECT_REDIRECT and the matching *_DISCARD* layers (v4/v6).
- ✅ **Quick rule toggles** — *Windows Update* (Delivery Optimization 7680 TCP/UDP, WSUS 8530/8531), *Teredo* (UDP 3544) and *6to4 / ISATAP* (IP protocol 41) as one-tap entries in the system-rule library. Adding 6to4 required the engine to express raw IP protocol numbers: it previously mapped only TCP and UDP and dropped anything else, which would have turned protocol 41 into a permit for every protocol.
- ◐ **Filter tamper resistance** — ✅ detection and self-healing have shipped. Remaining: true prevention via an access-control list, now possible with the service in place. *Carries a lockout risk; needs a guaranteed recovery path before shipping.* The sublayer-delete-by-key removal path is now proven, which is a prerequisite.

### Advanced and dangerous
*Opt-in, heavily warned, and each one needs a guaranteed recovery path. These are last for a reason, not for a release date.*
- ☐ **Boot-time filters** — enforce blocking during boot before GunWall starts. *Can break boot networking; must be reversible from Safe Mode.*
- ☐ **Windows Update repair (WUFix)** — registry repair for a stuck Update service. *Edits HKLM; gated behind explicit confirmation.*
- ☐ **Compressed / encrypted profile formats** — alongside today's plain JSON.

### Installation and updates
- ✅ **Installation and updates** — ✅ an installer whose uninstaller removes all filtering before deleting anything, keeps the profile across upgrades, and asks before removing it. ✅ the update check resolves the release's installer asset. ✅ downloading it, verifying it again at install time, and launching it from **Update now**.

### Localization
- ☐ **Multi-language UI** — externalize strings and ship language packs.

---

## 🧭 Architecture & language note

GunWall stays **single-language C# / .NET 10** on purpose. The work a WFP firewall does is dominated by **kernel transitions (WFP filter add/remove, the kernel event stream) and I/O**, not CPU-bound managed code — so rewriting parts in C, Go, or Rust would add cross-language interop, a heavier build, and a larger footprint **without a measurable performance gain**, while breaking the portable single-EXE / zero-dependency goals. The one place native code would matter — a kernel-mode callout driver — is **not used** by mature user-mode WFP firewalls either, and would require driver signing, kernel debugging, and BSOD risk that contradict GunWall being free, portable, and install-free. The right tool here is exactly what's in use.

---

<div align="center"><sub>Guard your network. Bismillah.</sub></div>
