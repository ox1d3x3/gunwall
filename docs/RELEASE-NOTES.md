<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../branding/png/banner-slim-dark.png">
  <img src="../branding/png/banner-slim-light.png" alt="GunWall" width="100%">
</picture>

</div>

# GunWall 0.99.283 — public beta

A zero-trust application firewall for Windows 11, built on the Windows Filtering
Platform. Free, MIT-licensed, no telemetry.

## Downloads

| File | Use |
|---|---|
| `GunWall-0.99.283-setup.exe` | **Recommended.** Installs, upgrades in place keeping your rules, and its uninstaller removes every GunWall filter before deleting anything |
| `GunWall-0.99.283-setup.exe.sig` | Signature for GunWall's own updater. You do not need it |
| `GunWall.exe` | Portable. Create `portable.txt` beside it to keep the data next to the executable |

Each release lists the SHA-256 of every file. Check yours with
`certutil -hashfile <file> SHA256` before running it.

## Upgrading

Install over the previous version. Your rules and settings are kept, and before
this version first writes to them it saves the profile as
`rules.pre-<previous version>.json` in `C:\ProgramData\GunWall`. A VirusTotal key
saved by an earlier version is encrypted on first start; an older build started
afterwards cannot read it and needs the key entered again.

If **Block file sharing (SMB)** or **Block NetBIOS** is on, other devices can no longer open
folders shared by this PC: until 0.99.270 these rules stopped only connections made by this PC.
Turn the rule off on the Rules page if you share folders. **Block inbound Remote Desktop** now
works too, so turn it off before updating a PC you reach by Remote Desktop.

A saved custom rule whose port is outside 1 to 65535 is not applied any more. Delete it on the Rules
page and add it again with the right port.

Going back to a version before 0.99.282 switches off the settings that version does not have, such as
**Home and public networks**. After updating again, check them on the Security and Settings pages.

## New in 0.99.235 to 0.99.283

- A live **Traffic map**: countries shaded by the data exchanged with them, a line to
  each busy country with download and upload streaks moving along it, and a hover
  card with each country's rates, connections, data and networks. It moves only
  while the Traffic page is on screen, smoothly on high-refresh monitors.
- Faster page switching, and no long pause on the Applications page at the first
  start after an update.
- **Allow for** on the connection popup: 1 hour, until the program closes, or until
  the next restart.
- **Allow a folder**: every program in a game library or launcher folder connects
  without asking.
- **Undo** after every decision, **Allow** and **Block** on several selected rows,
  status chips on Applications, recent decisions in the tray menu, and a summary of
  what happened while GunWall was in the tray.
- GunWall's notifications are its own themed cards instead of Windows balloons.
- The **Packet log** lists allowed connections as well as blocked ones, with real IPv6
  addresses and the direction.
- **History**: what each program connected to over the last days and whether it was blocked,
  with search. Off until you start it; kept on this PC only, for 7, 30 or 90 days.
- **Security check**: one card on the Security page says what protects this PC and is off, with
  a button to turn it on. The Overview shows the result in one line.
- **Upload alerts**: a notice when a program sends far more to the internet than it normally
  does, also while the window is closed. Off until you switch it on in Settings; quiet for the
  first 7 days while it learns.
- **Import preview**: importing a profile, restoring a backup or loading a saved profile first shows
  what would change, with everything that makes protection looser marked.
- **Rules that also hold for incoming connections**: the Remote Desktop, file sharing, NetBIOS
  and Telnet blocks, the IP blocklist, country rules and a program's network blocks.
- **Site blocked**: a notice that names the site and the list when one of GunWall's lists is why a
  page does not open, with a button to allow it. Off until you switch it on in Settings.
- **Network scan** lists each device as soon as it is found, under a radar, and adds its name when it arrives.
  Double-click a device for its details and to **block** it: this PC and the device can no longer reach
  each other, also after the device gets another address. A device that was never seen before is marked *New*,
  and a router, printer or NAS has a button that opens its web page.
- **Home and public networks**: on a network that is not your home, nobody else on it can
  connect to this PC, and network drives, shared folders and device search are off. GunWall asks
  once per network, and once more when it refuses a network drive: mark your own as home. Off until you turn it on, on the Security page.
- **Hours**: give a program the internet only at some times, for example a game from 16:00
  to 21:30 on weekdays. A notice comes 5 minutes before the end. A custom rule can have
  hours too.
- **Protection off means off**: a block or rule made while protection is off is saved and
  takes effect when you turn it on. Until now it was in force at once. Turning protection
  off, or pausing it, no longer lifts lockdown.
- The popup closes by itself when its program has closed, without making a rule. **Alerts** keeps a line,
  with **Allow**, so nothing goes unseen.
- The popup says how many other programs are waiting. Popup and notifications are easy to
  read on high-resolution screens and open with a smooth motion.
- Sharp on every monitor, also when monitors use different scales.
- A program you blocked is recognised when it runs from a new folder.
- A custom blocklist works when Windows' hosts file cannot be changed: GunWall then
  blocks the listed names through Windows' own DNS policy, and the Security page
  says how the list is being enforced, or why it is not.
- **Remove from list (ask again)** on the Applications page forgets a program
  completely; **Allow an app** approves programs before they ever ask.
- Click a column header to sort any table; a second click reverses it, a third brings
  back the usual order.
- Security: GunWall runs on .NET 10, checks an installer at the moment it starts it, takes
  nothing about this PC from an imported profile, uses no rules file that another program put in
  its data folder, accepts only genuine DNS replies, and
  shows a mark where a file name tries to look like another.
- Updates are signed: GunWall installs a new version only when it was signed with the
  project's own key, which is not on GitHub.
- Tables and rows of buttons fit the window at any size: long text is shortened, and
  nothing is out of reach past the edge.
- Allow, Block and the other decisions no longer hold the window while the service
  applies them.
- VirusTotal looks up the program file as it is now, also after an update has
  replaced it.
- Usage history is saved every five minutes, not only on exit.
- Easier to read and to use with a screen reader: stronger small text in both themes,
  and a name on every field, list and switch.
- Less work in the background: the country database is not reloaded when unchanged,
  and rules for removed programs are cleaned up daily.

## What has changed since the first public beta (0.99.109)

**Protection you can rely on after a restart**
- Kernel filters no longer survive a reboot, so a reboot always gets a machine back
  online. GunWall reinstalls everything at startup — application rules, system
  rules, scope and country blocks, custom rules and blocklists — with protection
  back about seven seconds after launch on a typical boot.
- GunWall acts only on filters proven to be its own, and only one copy runs at a
  time; starting it again shows the running window.
- Approvals and blocks are rules: kept across restarts and when protection is
  switched off and on.
- A fresh install starts in **Monitoring only** - nothing is blocked until
  protection is turned on.
- Lockdown outranks a snooze: with both on, everything is still blocked and
  GunWall says *Locked down*.
- A snooze survives closing GunWall or a restart: protection comes back when it was
  due, never stays off.
- A background service, on by default in the installed version, keeps protection
  running while the window is closed and from boot, enforcing everything the window
  does. Untick it in Settings to turn it off; updates keep your choice.
- The window uses that service: the firewall stays in the service while GunWall is
  open too, so protection never changes hands as the window opens and closes. If
  the service stops, the window says so and reconnects by itself when it is back.
- GunWall finds its own filters by asking the Windows filter engine directly,
  rather than running `netsh` - faster, and complete.
- Microsoft Store apps keep their rule when they update.

**No administrator rights to open GunWall**
- The installed GunWall opens without a UAC prompt: its background service runs the
  firewall and the window asks it for every change. Windows asks for approval only
  when something needs it - starting the service, the portable copy, the recovery
  commands.
- Only the installed GunWall at this PC's screen can change the firewall; any other
  program that talks to the service can only read.
- **Protect settings** (Settings → Preferences, off by default): changes that make
  protection looser ask for administrator approval once, then are allowed for five
  minutes or until GunWall closes. Stricter changes never ask.
- If the service stops, a banner says so with **Start it**; if it is not running
  when GunWall opens, GunWall offers to start it.
- Run at startup uses your own startup entry instead of an administrator task.

**Smaller things in this release**
- Programs that update into a new version folder (Edge WebView2, OneDrive) keep
  their rule; an allow carries over only to the same signed publisher.
- Traffic page numbers roll; small countries such as Singapore appear on the map.
- Popups, right-click menus and hover tips follow the UI size.
- The Overview is more compact and shows **Top countries** beside Top talkers.
- Much less memory: about 60 MB for GunWall and its service while it sits in the
  tray. The window no longer keeps its own copy of the country database, loads the
  device-manufacturer database only when you scan, and returns unused memory to
  Windows while hidden.

**Updates and upkeep**
- Update checking — off by default, Daily, Weekly or Monthly — with optional
  download. The installer is verified again when **Update now** is pressed, and
  nothing installs itself. A yellow tray dot shows a waiting update.
- GeoIP and MAC-vendor databases are downloaded on request, validated before use,
  and can be refreshed automatically (off by default; skipped on metered
  connections).
- The profile is snapshotted before every upgrade; automatic backups are available.
- Uninstall removes the **Run at startup** task too, not just the startup entry.

**Privacy and trust**
- The VirusTotal API key is stored encrypted with Windows DPAPI, readable only on
  the PC that saved it, including in backups and upgrade snapshots. Settings shows
  that a key is saved and never shows the key.
- The diagnostics export redacts the key and records performance and filter
  integrity, so a bug report carries evidence rather than guesses.

**Network scan**
- Device manufacturer from the MAC address, your own note per device, and copying
  of any field, row or the whole table.
- Device names announced over mDNS / Bonjour ("Living Room TV", "Kitchen
  Speaker"), with the model on hover, and `.local` host names for phones, Macs and
  smart-home devices that reverse DNS and NetBIOS cannot name.

**Interface**
- A first-run welcome screen offers the optional databases, shows each download
  until it is loaded, and ends with the welcome - instead of a popup over a
  half-ready window. After an update, an **Update complete** screen links to
  what's new.
- Explanations sit behind an **ⓘ** icon beside each heading and option, shown on
  hover, instead of paragraphs under every heading.
- Blocklist categories can be trimmed domain by domain (**Show domains**), and a
  domain can be blocked everywhere with `!!`.
- Application icon size: small, medium or large.
- UI size from 50% to 125%, also with Ctrl + mouse wheel, Ctrl + plus / minus and
  Ctrl + 0.
- The tray menu is drawn in GunWall's own colours, with a status line at the top,
  and offers **Engage lockdown** or **Release lockdown** as it applies; the tray
  tooltip says when lockdown is on.
- Block and Allow change the Applications row the moment they are pressed; the
  Application properties window keeps **Open file location** and **Copy path**
  under the path, with **Allow**, **Block** and **Close** along the bottom.
- **Remove all GunWall filtering** and **Import profile** redraw the whole window
  at once, protection switch included.
- Every confirmation and error uses GunWall's own themed dialog, with buttons that
  say what they do where it matters (e.g. **Turn off and exit**), and every
  window's title bar follows the light or dark theme.
- The Location column says why an address has no country.

**Performance**
- Idle CPU about 0.2%; about 60 MB in the tray, window and service together.
- No redrawing while the window is hidden or behind other windows.

**Removed**
- The *Ads & trackers* switch, which only pointed Windows DNS at a public filtering
  service and could take the connection down. The DNS resolver's ads and malware
  preset and the Filtering DNS card remain.

## Known limitations

- When Windows starts, the network can come up shortly before the background service has put the
  filters back. Programs can connect in that moment. Windows Firewall, if it is on, still applies its
  own rules then.
- The portable version has no background service, so its filters are not enforced
  from boot until GunWall starts; turn on **Run GunWall when Windows starts**
  (Settings → Preferences), or use the installer. That option needs the copy to be in a folder
  inside `C:\Program Files`; a start set up earlier for another folder is removed.
- Releases have no Windows code-signing certificate, so SmartScreen warns about a download.
  The published checksums are the integrity check for a first download; updates from inside
  GunWall are checked against the project's own key.

The full detail of every release is in [CHANGELOG.md](../CHANGELOG.md).
