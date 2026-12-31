<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="branding/png/banner-slim-dark.png">
  <img src="branding/png/banner-slim-light.png" alt="GunWall" width="100%">
</picture>

</div>

# Changelog

All notable changes to GunWall are recorded here. Format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow
[Semantic Versioning](https://semver.org/) with a `0.x` pre-1.0 series.

---

## [0.99.283] — 2026-12-31

### Added
- The connection popup closes by itself when its program has closed: at once when the program's file is gone
  as well, otherwise after 10 seconds. It stays while the pointer is on it, while its details or its
  **Allow for** menu are open, and when the program starts again.
- Alerts: a line for each program that closed before its popup was answered, with **Allow** while its file
  still exists.

### Fixed
- With a time limit set for popups, a program that had already closed was given a permanent rule when the time
  ran out. The time limit now stops when the program closes.
- A popup waiting in the queue is no longer shown when its program has closed and its file is gone.

---

## [0.99.282] — 2026-12-31

### Fixed
- Running an older version for a while switched off every setting that version did not have, such as
  **Home and public networks** and the upload alerts. GunWall now keeps settings it does not know, and a
  newer version finds them as they were. This holds when going back to 0.99.282 or later; earlier
  versions still drop them.

---

## [0.99.281] — 2026-12-29

### Added
- Network scan: a device that no earlier scan has found is marked *New* for a day.
- Device details: when the device was first and last seen. The list is kept on this PC and is not part of a
  profile, a backup or a Diagnostics export.
- Device details: **Open** for the web page of a router, printer or NAS, when the device has one.

### Changed
- Overview: the heading's animation plays each time the window is opened, also from the tray and after
  minimising. At a start it waits until the page has its data.

---

## [0.99.280] — 2026-12-29

### Fixed
- Overview: on the first start after an update, the heading's animation played behind the *Updated* screen and
  was over when that was closed. It now starts when the screen is gone.

---

## [0.99.279] — 2026-12-29

### Added
- Network scan: a double-click, or Enter, opens a panel with everything known about a device and the
  programs that are connected to it now.
- **Block this device** in that panel: this PC and the device can no longer reach each other, over IPv4 and
  IPv6. The block follows the device when it gets another address, and is lifted from an address that
  somebody else has now. The router, the DNS server and the DHCP server of this PC cannot be blocked; a
  blocked device that becomes one of them is let through, with a notice, for as long as it is.
- Blocked devices are at the top of the list, also before a scan and while they are switched off.
- The packet log gives *Blocked device* and its name as the reason, and no popup asks about a connection
  to a blocked device.

### Changed
- Network scan: the note is edited from the panel or the right-click menu.
- Network scan: in a narrow window the least important columns give way; the panel shows what they held.

---

## [0.99.278] — 2026-12-29

### Added
- A radar while the network is scanned, with a dot for each device as it answers.
- The Overview's heading decrypts itself when it is first seen and when the state changes. It does not
  move when Windows' animation effects are off.

### Changed
- Network scan: devices are listed as soon as they are found and get their names as these arrive.
- The Overview's **Network** line says *Home* or *Public*. The network's name is in its tooltip.

### Fixed
- Network scan: the progress stood at 99% for seconds while names were looked up. Names are now asked
  for while the sweep is still running.
- Network scan: no device was listed when listening for announced names (mDNS) failed.
- Network scan: starting a scan from the search box while one was running ran both at once.

---

## [0.99.277] — 2026-12-29

### Fixed
- The background service, `--unblock` and `--purge-sublayer` no longer load the window's theme first.
  The service starts sooner, so filtering is back earlier after Windows starts, and a fault in the
  theme can no longer stop the service or the emergency commands.

---

## [0.99.276] — 2026-12-28

### Security
- A rules file that another program had put in GunWall's data folder before GunWall was first installed
  or started was used as GunWall's own. It could allow programs, and change the PC's DNS servers when
  GunWall was uninstalled. What an administrator or Windows did not make is now renamed to
  `<name>.not-trusted-<date>` and not used. Rules of an installed GunWall are not affected.
- A copy of GunWall that runs without the installer now closes its data folder to other programs, as
  the installer does. A portable copy keeps its data beside `GunWall.exe` as before.
- Repairing the permissions of the data folder no longer follows links to other folders.

---

## [0.99.275] — 2026-12-28

### Added
- With **Home and public networks** on, a notice comes up when a network drive or shared folder is
  refused because the network is public, with **It's home** to open it. It comes once per network, and
  again after **Make it public**. An address on the internet never brings it up.

---

## [0.99.274] — 2026-12-27

### Fixed
- With **Home and public networks** on, network drives and shared folders stop working on a network
  that is not marked as home, and nothing said so. The notice for a new network, the card on the
  Security page and the security check now say it.
- The **Packet log** said *Blocked by something else* when a public network or a system rule such as
  **Block file sharing (SMB)** stopped a connection of an allowed program. It now names the cause.

---

## [0.99.273] — 2026-12-26

### Security
- When another program held the profile open while GunWall started, GunWall ran without rules and with
  protection off, and could replace the saved rules with an empty profile. It now leaves the filters
  that are in Windows as they are and starts only with your rules: the background service tries again
  every 30 seconds, and the window says what is wrong and offers **Try again**. If the profile is held
  while Windows starts, filtering begins when it is let go.

---

## [0.99.272] — 2026-12-26

### Security
- When protection could not be turned back on after a pause, GunWall reported it as resumed and it
  stayed off. The pause now continues and GunWall tries again every 30 seconds.
- **Reset settings to defaults** during a pause no longer leaves protection off after a restart.
- A profile that another program holds open for a moment, such as a backup or a virus scan, is waited
  for. Before, GunWall could start without rules and with protection off.
- The profile is written to the disk completely before it replaces the old one, so that a power cut
  cannot damage it.
- An allow for one hour or until the program closes keeps its end when the program updates itself.
  Before, it became permanent.

### Fixed
- **Block** or **Allow** after a timed block no longer ends when the time of the old block is over.
- **Undo** brings back a timed block with its end, and the end of a timed block follows an updated
  program.
- **Mute** on a program without a rule allows it. It was listed as allowed and stayed blocked.
- **Allow** on an allowed program while protection is off no longer removes its rule.
- The **IP blocklist** lists only what it blocks. Lines that are not IPv4 addresses or subnets are
  named and stay in the box to correct.
- **Reset settings to defaults** no longer forgets the DNS provider in use, the start with Windows,
  the active rule profile and a downloaded update.
- The reason of a blocked connection names a timed block and its end.

### Changed
- Adding many addresses to the IP blocklist is much faster: checking 20,000 for duplicates took
  about a second.

---

## [0.99.271] — 2026-12-26

### Added
- **Import preview**: **Import profile**, **Restore** and **Load** first list what would change in
  protection, programs, rules, blocklists and other settings. Changes that make protection looser
  come first and are marked. Nothing changes until you confirm, and **Cancel** is the default.

### Changed
- **Load** no longer replaces every rule and setting without asking.
- A file that is not a GunWall profile, or is damaged, is refused with a plain message.

---

## [0.99.270] — 2026-12-26

### Security
- **Block inbound Remote Desktop** had no effect, and **Block file sharing (SMB)**, **Block NetBIOS**
  and **Block Telnet** stopped only connections made by this PC. They now stop other devices from
  connecting to it. With SMB or NetBIOS blocked, other devices can no longer open folders shared by
  this PC.
- The **IP blocklist**, the country, network and access rules, and **Block local network** and
  **Block Internet** of a program now also stop connections that come in from these addresses.
  Before, only outgoing ones were stopped.
- **Block device-local (loopback)** of a program had no effect.
- **Block Internet** also covers IPv6-only networks that reach IPv4 sites by translation (NAT64).
- A port above 65535 in a custom rule became another port, and a negative one became every port.
  The form now accepts 1 to 65535 only. A rule with an unknown protocol is not applied, instead of
  applying to every protocol.
- After an update the corrected rules are in force without a restart. Country, network and access
  blocks made earlier stop incoming connections from the next restart on.

### Fixed
- Programs on a volume whose number begins with that of another (12 and 1) were shown on the wrong
  drive. A drive connected while GunWall runs is recognised.

### Changed
- The first list of programs is ready sooner after GunWall opens.

---

## [0.99.269] — 2026-12-26

### Security
- **Run GunWall when Windows starts** is offered to a portable copy only when it is in a folder
  inside `C:\Program Files`, and only administrators can change it. Such a copy starts with
  administrator rights without asking, so anywhere else a program could replace `GunWall.exe` and
  get those rights. A start set up earlier for another folder is removed, with a notice. The
  installed version works as before.

---

## [0.99.268] — 2026-12-26

### Security
- A program that opened connections to the background service could use up all of them, so the
  GunWall window could not connect. Half are now kept for the window.
- Such a program also counted as an open window, and the background service then did not keep its
  questions about new programs. Only GunWall's own window counts now.
- The live list of connections, and the self-test that adds temporary filters, are only for
  GunWall's own window.
- When GunWall runs without its background service, the PowerShell it starts as administrator (for a
  custom blocklist the hosts file refuses) loads Windows' own modules only. Before, a module in
  the user's Documents folder came first.
- A program that is refused again and again can no longer push everything else out of the log.

### Fixed
- When another program ended GunWall's DNS watch, it went on showing as active and saw nothing
  more. It is started again.
- The first name looked up after the start is no longer written to the log.

---

## [0.99.267] — 2026-12-26

### Added
- **Site blocked** notice: when a page or a program does not work because one of GunWall's lists
  blocks its site, a notice names the site and the list, with **Allow site** and then **Undo**.
  Once per site per day. Off by default: Settings, *Tell me when a list blocks a site*.
- **Allow site** on the Alerts page, also for *Blocked domain reached* from the DNS blocklist.

### Changed
- A site allowed this way stays allowed when the list is downloaded again or its file changes.

---

## [0.99.266] — 2026-12-26

### Fixed
- Importing a profile, loading a saved one or restoring a backup takes effect at once while
  protection is on. Until now the profile before stayed in force, for up to 30 seconds and then
  reported as tampering, or until the next restart when the tamper watch was off.
- The blocklists of an imported profile are applied as well, not only shown as on.
- A timed block of the profile before no longer lifts a lasting block of the new one.
- When Windows refuses the filters of a profile, nothing is changed and GunWall says so.
- The window shows the new profile everywhere after loading one or restoring a backup.

---

## [0.99.265] — 2026-12-26

### Changed
- The window needs less processor time, most of all while it is hidden: the network adapters
  are listed when an address changes, not every second.

### Fixed
- Download and upload speed, the Overview graph and the estimated data usage were several times
  too high since 0.99.250. The same traffic was counted once for every filter layer Windows
  puts on a network card, and once more for a VPN.
- A network cable plugged in again, or Wi-Fi coming back, could show a huge peak and add all
  data since Windows started to the session total.
- **Apply DNS** no longer changes the DNS of a WireGuard or Tailscale adapter, which could take
  away the VPN's own DNS. It also no longer tries the filter layers of each card.

---

## [0.99.264] — 2026-12-25

### Changed
- With protection off nothing is blocked any more, as the documentation says. A blocked
  program, custom rule, system rule, blocked service, scope, address, country or access rule
  made while protection is off is saved, says so, and takes effect when protection is turned
  on. Until now it was in force at once. Lockdown works as before, with or without protection.

### Fixed
- With protection off, rules for direct connections, blocked domains, access and countries no
  longer close connections or add blocks.
- Turning protection off, or pausing it, removed lockdown's filters while GunWall went on
  showing *Locked down*. Lockdown now stays until it is released, also after a restart.
- Lockdown engaged with protection off also blocked connections inside the PC (loopback).
- Blocked Windows services were not blocked again when protection was turned off and on, only
  after the next restart.
- Importing a profile that has protection off left the previous profile's filters in place.
- System rules and scope blocks read as off while protection was off, although they were kept.
- The Packet log no longer names a block rule as the reason while protection is off.

---

## [0.99.263] — 2026-12-25

### Added
- **Rules on a schedule** (Applications, right-click a program, *Hours...*). A program has the
  internet only at the chosen days and times, or not at them; up to ten lines per program, also
  over midnight. Outside its hours it is blocked and its open connections are stopped; its own
  rule is not changed. A notice comes 5 minutes before the end while the program runs. The
  filter chip *Hours* lists these programs, and the Packet log names the reason.
- Custom rules can have hours as well (Rules, *When*). Such a rule exists only at its times.
- With *Protect settings* on, changing or removing hours asks for approval, and the hours keep
  their time zone when the PC's is changed.

### Fixed
- Adding a custom rule in the installed version always reported that the rule could not be
  applied, also when it was.

---

## [0.99.262] — 2026-12-25

### Added
- **Home and public networks** (Security page, off by default). A network is public until it is
  marked as home: nobody on it can connect to this PC, and Windows file sharing and the search
  for devices and names are off there, also for allowed programs. Everything else works as
  before. A home is recognised by its router, not by its name. A new network is reported once,
  with an *It's home* button; the Overview shows the state. The rules are per network adapter
  and, with the background service, follow the network while the window is closed.
- The security check has a line for public networks.

---

## [0.99.261] — 2026-12-25

### Added
- **Upload alerts**: a notice when a program sends more than 100 MB, 500 MB or 1 GB to the
  internet within one hour and more than three times its busiest hour of the last 30 days.
  Off by default (Settings, Preferences). It also counts while the window is closed, stays
  quiet for the first 7 days, ignores the home network and never blocks anything.

---

## [0.99.260] — 2026-12-25

### Added
- **Security check**, the first card on the Security page: what protects this PC and is off,
  with a button to turn it on. It covers protection, GunWall's filters in Windows, the
  background service, the popup time limit, the tamper watch, Windows Firewall, updates and
  Protect settings. What is fine is folded away; what is optional is not counted.
- The Overview shows its result in one line. Click it to open the card.

### Fixed
- **Turn off / Turn on Windows Firewall** in Settings did not work in the installed version,
  whose window runs without administrator rights. Windows now asks for approval.
- The connection history lost up to five minutes when another program held its file open at
  that moment. The connections are now written with the next ones.

## [0.99.259] — 2026-12-25

### Added
- Updates are signed. GunWall installs a new version from inside the app only when the release
  carries a signature made with the project's own key, for exactly that version and that
  installer. A replaced file, or an older version published again as a new one, is refused.

### Changed
- The checksum GunWall compares an update with comes from the signature, no longer from GitHub.
- A release without a valid signature is not offered or downloaded; GunWall says why and does
  not link to its page.

## [0.99.258] — 2026-12-25

### Added
- **History** page: which programs connected to which sites, for up to 90 days, and whether
  they were allowed or blocked. Search by program, site, address, country or network; choose
  a range; select a row for the details. Connections are recorded with the window closed too.
- Recording is off until **Start recording** is pressed. Days are kept for 30 days, or 7 or
  90. **Clear history** deletes everything at once.
- The history stays on this PC, in a folder only Windows and administrators can open. It is
  never part of a diagnostics export, a profile or a backup, and the uninstaller always
  deletes it. With **Protect settings** on, reading it needs an administrator's approval.

## [0.99.257] — 2026-12-25

### Fixed
- **Packet log**: allowed connections are requested from Windows. Until now the request
  named a different kind of event, so they could be missing.
- **Packet log**: *Allowed* and *Blocked* are Windows' own answer. The value was read from the
  wrong place in the event. A connection Windows allowed is shown as allowed, also when a
  GunWall rule says block, and the reason then says that a filter may be missing.
- IPv6 addresses are shown as they are. They appeared as unrelated IPv4 addresses in the
  Packet log and in the connection popup, with the wrong country. Country and network rules
  on kernel events now act on the real address.
- **Direction** is *Out*, *In*, or — when it cannot be told. It was always *Out*.
- A connection popup can no longer be lost while very many connections arrive at once.
- Windows' event recording is set back to its default when kernel event detection is turned
  off or GunWall's service stops. Windows keeps that setting, also across a restart.

### Added
- The diagnostics export contains how many connections Windows reported that day, allowed
  and blocked, and how many in the busiest minute. Numbers only.

## [0.99.256] — 2026-12-25

### Added
- A line along the bottom of every notification shows the time left before it closes. It
  refills while the pointer is on the notification.
- The connection popup's details name the address's **Location** and **Network**, from the
  same data as the Connections page.
- The details open like a declassified file: black bars over the values are wiped off one by
  one. With Windows' animation effects off, the values are simply there.

### Changed
- The connection popup is 10% larger than in 0.99.255.
- Message boxes are about 20% smaller. **Properties**, **Review apps** and the other dialogs
  are drawn at the main window's size.

### Fixed
- The text on the red buttons in **Review apps** is white again, not black.

## [0.99.255] — 2026-12-25

### Changed
- The connection popup is about 20% smaller, like the notifications. Long program names and
  addresses wrap instead of being cut off.

### Fixed
- At a small **UI size** the popup's hint beside its buttons is no longer cut off.

## [0.99.254] — 2026-12-25

### Changed
- Notifications are about 20% smaller. The connection popup keeps its size.
- Every notification closes by itself after 5 seconds. It stays while the pointer is on it
  and closes 5 seconds after the pointer leaves.

### Fixed
- A notification that opened under a pointer at rest, as after answering a popup, stayed on
  screen until the pointer was moved away.
- A long "While you were away" summary no longer loses its last lines.

## [0.99.253] — 2026-12-25

### Changed
- The connection popup and notifications are only a little larger than before 0.99.251.
- Popups, notifications and dialogs open more smoothly: the motion starts when the card is
  on screen, so its beginning is no longer skipped.

### Fixed
- The connection popup no longer opens several times too tall, with a large empty space above
  its buttons.
- The popup and notifications sit exactly in the corner at every **UI size**.

## [0.99.252] — 2026-12-24

### Changed
- The connection popup, notifications and dialogs follow GunWall's design throughout: they
  open and close faster and more quietly, buttons sink slightly when pressed, and a
  notification is dismissed with a proper icon that is easier to hit.
- In the popup, what happens if you do not answer is written in a stronger colour.
- Paths and technical values in **Properties**, notes and the error log use GunWall's own
  typeface.

## [0.99.251] — 2026-12-24

### Changed
- The connection popup and GunWall's notifications are larger and easier to read: they are
  drawn at full size, like Windows' own notifications, instead of at the main window's more
  compact scale. Dialogs are slightly larger too. All of them still follow **UI size**.
- Popups and notifications open and close with a smoother motion, and a new notification
  fades over the one before it. Buttons in them respond to a press. Nothing moves when
  animation effects are turned off in Windows.

### Fixed
- GunWall is drawn sharply on every monitor when monitors use different scales. Windows
  stretched the window on any monitor whose scale differed from the main one.
- Notifications open on the monitor in use, not always on the main one, and sit exactly in
  the corner at every scale.
- The **Undo** notification sits in the corner after the last popup is answered. It stayed
  a popup's height above it.
- App icons and flags are smoother, and large app icons are no longer enlarged from a
  smaller picture.

## [0.99.250] — 2026-12-24

### Security
- An imported profile, a restored backup or a saved profile could make the background
  service delete any file on the PC, or set the PC's DNS servers, because those entries
  were taken from the file. They no longer are, and only an installer in GunWall's own
  updates folder is ever deleted. Where GunWall has no copy of a custom blocklist, the
  list has to be chosen again after an import.
- GunWall runs on .NET 10. .NET 8, which the installer carried, stopped receiving
  security updates in November 2026.
- **Check for updates** on the dashboard installs the way **Update now** does: the
  installer is checked against the published checksum at the moment it is started. A
  release without a checksum is no longer installed; the releases page is offered.
- Other programs can no longer load their code into GunWall through .NET's startup hook
  setting, or by leaving a copy of a Windows library or tool beside a portable GunWall.
- DNS resolver without encryption accepts a reply only from the DNS server it asked and
  only for the question it asked. A forged reply was passed on and remembered.
- A file name can no longer be made to look like another one with text-direction
  characters, such as a program shown as "photoexe.jpg". They appear as a visible mark.
- Downloaded blocklists are checked name by name before they reach the hosts file, and
  every download has a size limit.

### Fixed
- The second click of a double-click on the connection popup answered the next program's
  question unread. A popup ignores clicks in its first half second.
- A profile with empty entries could stop GunWall from starting properly after an import.
- Blocklist lines separated by a tab were not read.
- The DNS resolver's memory of answers had no upper limit.

## [0.99.249] — 2026-12-24

### Fixed
- Tables fit the window. Columns past the edge of a table could not be reached: YOUR
  NOTE of Network scan in a window of the default size, and in a narrow one also its
  LIKELY OS and FLAGS, and part of **Block host** in Windows services, of REASON in
  Packet log and of ACTION in DNS resolver. Text columns now become narrower and end in
  "...", and take their width back when the window grows.
- Rows of controls wrap onto a second line when they do not fit. In a narrow window
  **Check filter integrity** in Settings was cut and **Fall back to plaintext if
  encryption fails** in DNS resolver was out of reach.
- The text of **Remove** and **Unprotect** in Rules was cut at the edge of the button,
  and in a narrow window that of **Download ads + malware preset** in DNS resolver.

## [0.99.248] — 2026-12-24

### Fixed
- The text of red buttons vanished in the light theme while the pointer was on them,
  while they were pressed, and while they were busy or unavailable. They turned
  near-white under white text. They keep their red now, darker under the pointer and
  darker again when pressed, in both themes.
- **Allow** on the connection popup became lighter under the pointer in the dark theme,
  which made its text harder to read. It becomes darker, as in the light theme.
- The theme button in the top bar showed Windows' dotted box when reached with the
  keyboard, not GunWall's focus ring.
- A program that had ended while Windows still held on to it could be listed as "PID"
  and a number on the Applications page, with **Show all running apps** ticked. It is
  listed by its name.

## [0.99.247] — 2026-12-24

### Fixed
- 0.99.246 did not start: Windows reported error 14001, "side-by-side configuration is
  incorrect", for the window and the background service. The version number in the
  application manifest was not in the four-part form Windows requires.

## [0.99.246] — 2026-12-24

### Added
- Every table sorts by a click on a column header. The second click reverses the
  order, the third brings back the table's own. Sizes, times and addresses sort by
  value, not as text, and the order is kept while the table updates.

### Fixed
- VirusTotal was asked about the file a program had when its rule was made, so an
  updated program kept the verdict of its old version. The file as it is now is looked
  up, and looked up again when an update replaces it. The setting that stores a hash
  with each rule now says what it does.
- Usage history was written only on a normal exit; a crash or power cut lost
  everything since GunWall started. It is saved every five minutes, and an interrupted
  save no longer damages the history already on disk.
- The window stopped for up to 0.8 seconds on Allow, Block, strict mode and other
  decisions while the background service applied them. It stays responsive, and a
  decision takes effect in the order it was made.
- **Apply** on the Settings page sent the popup timeout to the service even when it had
  not been changed.
- A program replaced by an update while GunWall was running kept the signature result
  of the old file until a restart. The signature is checked again when the file
  changes.
- Publisher names showed "Checking..." after every start until each file had been read
  again. The last known name is shown meanwhile; decisions still check the file itself.
- Small grey text in both themes, and the red, amber and green text of the light theme
  on their tinted labels, were below the 4.5:1 contrast recommended for text of that
  size. The light theme's red buttons and markers darken with the text.
- The text on red buttons was near-black in the light theme. It is white, as in the
  dark theme.
- Text fields, lists, drop-downs and switches had no name for screen readers.
- Needless work each second: the upload and download graph no longer lists every network
  adapter, finding new processes no longer reads the details of all running ones, and
  the rules are searched once per program instead of once per connection.

---

## [0.99.245.3] — 2026-12-22

### Fixed
- The window froze whenever the background service was slow to answer. Every second
  it asked the service for the bytes each app had moved, and for the countries of new
  addresses, and waited for both answers on its own thread: usually a fraction of a
  second on a busy PC, and 16 seconds in the longest case recorded. Both are now
  asked for in the background, so a slow answer delays the figures, not the window.
- Usage figures stayed on the estimate until GunWall was restarted once a single
  reading from the background service had failed, for example after the service was
  restarted. Measuring now resumes by itself when the service answers again.

---

## [0.99.245.2] — 2026-11-21

### Fixed
- Traffic map: the streaks and the rings around home paused about once a second.
  Every second the Traffic page recreated every row of its country and app tables,
  its four Breakdown columns and its usage list, which with the layout that followed
  held the window for 166 ms on average. Those lists now keep their rows and change
  only the rows whose figures changed; Breakdown bars move in whole pixels, so a
  row whose total is unchanged stays as it is.

---

## [0.99.245.1] — 2026-11-21

### Fixed
- Traffic map: uneven pacing of the download and upload streaks on high-refresh
  monitors. The map held each drawn frame for a count of the frames WPF raised
  rather than for a time, so a frame stayed on screen longer whenever a refresh
  passed without one, and its estimate of the refresh rate, an average of the gaps
  between frames, read a 240 Hz display as anything from 93 to 234 Hz. A frame is
  now drawn when its time is due, to within half a refresh, and the refresh rate is
  taken from the shorter gaps of the last second. A single slow frame no longer
  halves the map's frame rate for eight seconds, and a frame is counted as late
  against the map's own frame time rather than one refresh.

### Added
- Diagnostics: the Traffic map's line records how many frames WPF raised per
  second, and a delayed frame is put down to the last timed operation of 2 ms or
  more on the window's thread instead of "other".
- Diagnostics: the Traffic page's once-a-second refresh is timed together with the
  layout pass that follows it, and an export records the five-minute performance
  window still in progress, so a test run just before exporting has its own line.

---
## [0.99.245] — 2026-11-20

### Changed
- The window answers more of its own questions. Three lookups it made through the
  background service, one round trip at a time, only read the saved profile, which
  the window already keeps a copy of: VirusTotal results, blocked services and
  which blocklists are on. With a VirusTotal key set, the Applications list made
  one such round trip per program every second while it was open.
- When the service saves the profile on its own (a timer, a decision made without
  asking), the window's copy is read again in the background rather than on the
  window's thread the next time it is needed. After a change made in the window,
  the copy is still read on the window's thread, as before.
- GunWall now waits two minutes after the window is hidden before giving its
  unused memory back to Windows (was 15 seconds). Coming back from a short trip to
  the tray no longer has to read the window back in.
- Pages start being prepared 2 seconds after start-up instead of 4, one every half
  second, with Packets fourth.

### Added
- Diagnostics: a call to the background service that takes longer than 15 ms is
  recorded by name (including calls that time out or fail), and opening and
  preparing each page are timed separately, so a pause can be traced to its cause.

---

## [0.99.244] — 2026-11-20

### Added
- Traffic map: a new line now draws itself out from this PC instead of appearing
  at once, with its streaks following behind the tip. Your country glows briefly as
  downloads arrive, and a destination blinks green as an upload reaches it. Home
  has two slow rings instead of one, and streak tails taper like a comet.
- Diagnostics: the five-minute performance line reports the map's frame rate over
  the time it was drawing, the display's refresh rate, how many frames came late
  and what the map had just done before each, and the longest gap.

### Changed
- Traffic map motion is smoother. It now draws on a whole number of the display's
  refreshes (every third on a 240 Hz monitor) rather than by elapsed time, which
  alternated between three and four refreshes and juddered. A frame no longer
  creates any drawing objects (0.99.243 made several per frame, which the .NET
  memory manager then had to collect). Arc shapes are kept between frames. After a
  hitch, streaks catch up over a few frames instead of jumping.
- Pages are laid out ahead, a few seconds after start-up, one at a time while
  GunWall is idle and on screen, so the first visit to a page does not have to lay
  it out. The page slide now starts after the page is laid out, and moves the page
  as one image while it slides.
- The right-click menu on the Applications page, including its submenus, is built
  2.5 seconds after start-up instead of 8.

### Fixed
- A long freeze (20 seconds in one report) on the Applications page at the first
  start after an update. Its category column checked every program's digital
  signature on the window's own thread; it now uses only checks already made and
  fills in the rest from the background. The Properties window also checks the
  signature in the background.

---

## [0.99.243] — 2026-11-19

### Added
- **A live Traffic map.** The Traffic page's map now moves with the traffic, after
  the Traffic Map in the UniSense OPNsense theme. Countries are shaded in five steps
  by the data exchanged with them this session; a line runs from this PC to each of
  the twenty busiest countries right now, with streaks travelling along it - red for
  downloads arriving, green for uploads leaving - more of them, and faster, the more
  traffic there is; each destination pulses. Hovering a country outlines it, dims the
  other lines and shows a card with its download and upload rates (marked ≈ when
  estimated), connections open now, destinations, data this session and the networks
  reached. A legend under the map explains the colours and the shading.
- New map data: every country from Natural Earth's 1:50m set as its own shape (235),
  with small countries drawn as dots and places without a shape kept as points, so
  every country the previous map placed is still placed.

### Changed
- The map animates only while the Traffic page is on screen, with Windows' animation
  effects on, and while something is moving. Still layers are drawn once and kept as
  bitmaps; only the streaks are redrawn each frame, at most about 80 times a second
  (30 without graphics acceleration), and at half that rate while preparing a frame
  takes long. With animation effects off the map is drawn still. A failure in the
  map leaves it still and is logged once; the page carries on.
- The green country marking this PC is a dot with a ring instead of the device icon.

## [0.99.242] — 2026-11-17

### Changed
- **A folder inside Downloads, Desktop, Documents or OneDrive can be allowed.** In
  0.99.241 everything under those folders was refused, so a test copy of a program
  kept in its own folder inside Downloads could not be allowed. The folders
  themselves are still refused, and the confirmation now warns that anything placed
  in the chosen folder connects without asking. A refusal, and answering No, are
  written to the diagnostics log.
- **Closing a popup without answering no longer saves a rule.** Alt+F4, or exiting
  GunWall while a popup is open, leaves the program blocked with no rule - as it
  already is in Zero Trust, the only mode that asks - and it is asked again the next
  time it connects (after exiting, when the window next opens), as the user guide
  says. It used to save a permanent block rule, so exiting with a popup open blocked
  that program for good without a word.

### Fixed
- **The first right-click on the Applications page could freeze the window** for up
  to 1.7 s while WPF built the menu. 0.99.241's diagnostics named it ("Around:
  context menu"). The menu is now built a few seconds after start-up, when nothing
  else is happening, and that step is timed.

## [0.99.241] — 2026-11-17

### Added
- **Allow a folder.** Applications → **Allow ▾ → Every program in a folder...**, or
  right-click a program → **Allow every program in its folder...**. Every program in
  the folder, and in the folders inside it, connects without asking - including
  programs added later, such as new games in a Steam or Epic Games library, or the
  file Kaspersky renames after each of its updates. A program you blocked stays
  blocked. Folders that collect files from anywhere are refused: a whole drive,
  Windows, Program Files and ProgramData themselves, a user's own folder, Desktop,
  Downloads, Documents, AppData itself and Temp folders - checked by the window and
  again by the background service. The folders allowed now are listed in the same
  menu; choosing one stops allowing it, and the programs it allowed ask again.
- **Allow for 1 hour, or until it closes.** The popup's **Allow until restart** link
  is now **Allow for ▾** with three choices: 1 hour, until it closes, until the next
  restart. The same three are on the Applications right-click menu. When the time is
  up the rule goes and the program asks again. The star in the Status column marks
  all three; hovering it says when it ends.
- **Undo.** Every Allow, Block and Remove from list - from a popup or from the
  Applications page - shows a notice with **Undo** for six seconds. Undo puts each
  program back exactly as it was; one never decided before asks again.
- **Allow or block several at once.** Select rows (Ctrl+click, Shift+click) and
  right-click → **Allow** or **Block**; one Undo puts them all back.
- **Status chips** on the Applications page: All, Allowed, Blocked, Temporary and
  No rule, each with its count.
- **Recent decisions in the tray menu.** The last three, yours or GunWall's (marked
  *Auto*), each opening the program in Applications, and **Undo** for the latest.
- **While you were away.** Back from the tray after ten minutes or more, a notice
  sums up what happened: programs blocked from connecting and how often, decisions
  GunWall made by itself, popups shown. It stays on the Alerts page.

### Changed
- **Motion.** A program that appears in the Applications list fades in; a status
  pill cross-fades when it changes; a page slides in from below, or from above when
  moving up the sidebar; tables that are loading, and the Publisher column while a
  signature is checked, show a gently pulsing bar. All of it is off with Windows'
  animation effects turned off - the page change used to ignore that setting.
- **Diagnostics name what a freeze happened around.** A freeze no timed operation
  explains now says what had just opened - a page, a menu, a message box, a window -
  and whether a full garbage collection ran during it. Showing a page is timed with
  its layout. The 0.99.239 and 0.99.240 bundles had 649 and 1,670 ms freezes on the
  Applications page with nothing to go on.

### Fixed
- **Allow until restart on a program allowed for a while** made it permanent; it
  now replaces the earlier temporary allow.

## [0.99.240] — 2026-11-16

### Fixed
- **Two popups for one program after Remove from list.** A program removed from
  the list before it had ever been asked about was asked twice a moment apart -
  once from the kernel's report of its connection, once from the connection table.
  The "ask again" mark is now used up by the first popup. The window also never
  queues a second popup for a program whose popup is open or waiting, and drops a
  waiting popup for a program that was decided meanwhile.
- **The Applications right-click menu could freeze the window for a third of a
  second** as it opened. It asked the background service six separate questions;
  they are now answered from the window's own copy of the settings.
- **A Shift+click selection could be lost** when the list refreshed.
- **Custom blocklist through Windows' DNS policy:**
  - Blocked names are now sent to 127.0.0.2. They were sent to 127.0.0.1, where
    GunWall's own DNS resolver listens when it is on - and other local DNS tools
    often do - which would have answered them. Rules made by 0.99.238 and 0.99.239
    are replaced once.
  - The check that the block is in effect tested an entry like `.example.com`,
    which is not a host name and always read as blocked; it now tests a real name.
  - If the rules were removed outside GunWall, they are made again instead of the
    list showing as not blocking.

### Changed
- **The connection popup fades out** as it closes, matching the way it fades in.
  The answer is applied first, so the fade never delays a rule.
- **Clean up** replaces the two purge buttons on the Applications page, so the
  toolbar fits on one line with **Allow an app** added.
- **Answering a popup while GunWall is in the tray no longer rebuilds the hidden
  Applications list.** It is rebuilt when shown.
- **Popup answers are timed in the diagnostics,** so a slow answer can be traced
  to the service.
- **One log line per change** instead of two for Remove from list, Allow until
  restart and a blocked program found in a new folder.

## [0.99.239] — 2026-11-16

### Added
- **Remove from list (ask again).** Right-click one or more applications on the
  Applications page, or select them and press Delete. GunWall forgets the rule and
  everything kept for the program - timed and scope blocks, access rules, the note -
  and treats it as a program it has never seen: the next time it connects, it asks.
  It asks for confirmation first, with a stronger warning for Windows system
  processes, and with Protect settings on it needs administrator approval like any
  change that can loosen protection.
- **Allow an app.** A button beside **Block an app**: choose one or more programs
  and they are allowed before they ever ask. Meant for a launcher and its games, so
  a popup does not appear in the middle of one.

### Fixed
- **A right-click added the row to whatever was already selected** instead of
  selecting it alone. Commands that act on every selected row would have reached
  rows that were not in view.

## [0.99.238] — 2026-11-16

### Fixed
- **Pressing a key on a connection popup showed an error.** The popup's buttons
  named a focus-ring style that was defined further down the same file, which WPF
  cannot resolve; the first keyboard focus on a button threw
  "'{DependencyProperty.UnsetValue}' is not a valid value for property
  'FocusVisualStyle'". The focus styles are now defined before anything uses them.
- **A read-only hosts file.** Windows refuses every writer, the system account
  included, when the hosts file is marked read-only. GunWall now lifts the mark for
  its write and puts it back, and the log says whether the file is read-only or
  something else is protecting it.

### Changed
- **A custom blocklist is blocked by name, not by address.** When Windows' hosts
  file cannot be written, GunWall now uses Windows' own DNS policy (the Name
  Resolution Policy Table): lookups for exactly the listed names are sent nowhere,
  so they fail for every program that uses Windows' resolver, and no other name is
  touched. GunWall checks with a real lookup that the block is in effect before
  saying so. The rules carry GunWall's name, only those are ever removed, and
  **Remove all GunWall filtering** and the uninstaller remove them. Up to 2,000
  names; a browser using its own secure DNS (DNS over HTTPS) does not ask Windows
  and is not covered.
- **Blocking the custom list by server address (0.99.236) is withdrawn.** It could
  only act after a first connection, so a large site stayed reachable, and it cut
  applications off from other sites on the same server - a password manager and a
  browser both lost a self-hosted vault that shares addresses with a listed name.
  Address blocks made by 0.99.236 and 0.99.237 are removed on upgrade.
- **The Security page states how the list is enforced:** *blocking (Windows' hosts
  file)*, *blocking (Windows' DNS policy)*, or *NOT blocking* with the reason.

## [0.99.237] — 2026-11-16

### Fixed
- **Blocking one site could cut an application off from another site on the same
  server.** With `www.example.com` on a blocklist, an application reaching a
  different, unblocked name on the same shared address was blocked from that
  address too. A password manager lost its own vault this way. An address that has
  also served a name you have not blocked is now left alone for single applications
  as well, and the Alerts page says so once. `!!name` still blocks it regardless.
- **A blocked name could be missed** when another name had been seen on the same
  address more recently. Every name seen on an address is now considered.
- **A hosts-file write that fails now records why** (access denied, or written and
  then restored) in the diagnostics log.

### Changed
- **The custom blocklist status is stated as it is.** Enforcement by server address
  (0.99.236) blocks small sites on their own servers but cannot keep a large site
  out: such a site uses many addresses and each is only blocked after the first
  connection to it. The Security page now says **PARTLY blocking** in that case.

### Removed
- **Keyboard shortcuts on the connection popup** (added in 0.99.235, never
  released). The popup takes the focus when it opens, so a shortcut is a way to
  answer it by accident.

## [0.99.236] — 2026-11-16

### Changed
- **A custom blocklist no longer depends on Windows' hosts file.** With the
  background service running and DNS watching on, the service now enforces the
  custom list the way it enforces the other DNS blocklist names: by blocking the
  server addresses those names resolve to. Security software that locks or restores
  the hosts file can no longer switch the list off. An address shared with a site
  you have not blocked is left alone and listed on the Alerts page, as for any
  other name. The Security page says which way the list is being enforced.

## [0.99.235] — 2026-11-15

### Added
- **Allow until restart.** The connection popup has a third answer for installers
  and other one-off programs: **Allow until restart**. The program is allowed now,
  marked with a star on the Applications page, and asked about again after the next
  restart instead of keeping a permanent rule. Clicking **Allow** on it later keeps
  it for good.
- **GunWall's own notifications.** "GunWall is still running", "First network
  activity", "New applications" and VirusTotal alerts were Windows balloons, drawn
  in Windows' style. They are now GunWall's own cards in the corner of the screen,
  in the app's theme, font and size, and they never take the keyboard. Minimising
  the window shows the notice too, once per session.
- **"N more waiting"** on the popup when other applications are queued behind it.

### Changed
- **The connection popup fades in and rises into place** instead of appearing in
  one frame. Off when Windows' animation effects are off.
- **A blocked program is recognised in a new folder.** Visual Studio's background
  downloader runs from a new temporary folder each day and asked 9 times in 11 days.
  When a program has the same file name and the same SHA-256 as one you blocked, it
  is blocked too, without a prompt, and earlier copies whose file is gone are
  removed. Only blocks carry over; an allowed program in a new place still asks.
- **Rules for programs that are gone are cleaned up once a day,** not only at a
  restart.
- **The country database is not reloaded when it has not changed.** It was the same
  data on ten consecutive days; each reload took about 5 seconds and briefly doubled
  the background service's memory.
- **Memory is handed back to Windows once when the window goes to the tray,** then
  again only if it grows. Doing it every 10 minutes could stall the hidden window
  for a few seconds on a PC short of memory.
- **Start-up reads program signatures at background disk priority,** so it no
  longer competes with everything else starting at sign-in.

### Fixed
- **A custom blocklist could be "loaded" without blocking anything.** The list works
  through Windows' hosts file, which security software often locks or puts back.
  GunWall said nothing when that happened. The Security page now says whether the
  list is blocking, the Alerts page warns once when it is not, and the diagnostics
  report how many of its domains are in the hosts file.
- **Misleading log lines:** a rule whose program had updated was logged as "not
  installed - program file not found"; a Store app's rule was said to follow it "to
  resources"; the service reported its memory as "121 -> 1 MB".

## [0.99.234.3] — 2026-10-29

### Fixed
- **Store apps asked for permission again after updating.** When a Microsoft Store
  app updates, it moves to a new folder, and GunWall moves your rule with it. Since
  the background service took over (0.99.224) it could no longer see apps installed
  for your Windows account - only those installed for every user - so WhatsApp,
  Xbox Game Bar and the Microsoft Store lost their rules at the next restart and
  asked again. The service now reads every user's list of installed apps, and a new
  version of a Store app that connects before the next restart keeps the rule
  straight away.
- **The window could stop updating for about 13 seconds once a day,** while the
  background service downloaded the daily GeoIP update. The window's other requests
  waited behind the download. Downloads now run alongside them.

## [0.99.234.2] — 2026-10-23

### Fixed
- **An allowed app could stay offline with no explanation when Microsoft Edge
  WebView2 was blocked.** WhatsApp (since 2025), new Outlook, Teams, Widgets and
  other apps are built on WebView2: their connections are made by
  `msedgewebview2.exe`, not by the app itself, and Windows identifies a connection
  only by the program that made it. One block on WebView2 therefore cuts off every
  one of those apps, even ones shown as Allowed - WhatsApp showed "reconnecting"
  whenever GunWall was on. GunWall now notices this: when a blocked WebView2
  connection is working for an app you allowed, the Alerts page names that app,
  once per session, and says how to fix it.

### Changed
- **Blocking WebView2 says what else it blocks.** The connection prompt, the review
  window and **Block** on the Applications page now explain that WebView2 is shared
  by many apps; **Block** asks for confirmation first.

## [0.99.234.1] — 2026-10-17

### Fixed
- **Network shares and other local traffic stopped working after a restart.** The
  allow rule for **System** - the Windows kernel, which makes SMB file-share and
  NetBIOS connections on your behalf - was skipped every time the background
  service restored the rules at boot, because System has no program file. Its
  traffic then fell to the default block until protection was switched off and on
  again. The rule is now restored with the others, and any rule that cannot be
  restored is named in the log.

## [0.99.234] — 2026-10-16

### Changed
- **The Overview fits the window.** The network activity meter is shorter, so Top
  talkers and Recent decisions are visible without resizing.

### Added
- **Top countries on the Overview**, beside Top talkers: where this session's
  destinations are, with flags. Click the heading to open Traffic.

### Fixed
- Clicking **Blocklisted** on the Overview did nothing; it opens the DNS resolver page.

## [0.99.233] — 2026-10-16

### Changed
- **Less memory.** The GunWall window no longer keeps its own copy of the country
  and network database - the background service, which has it already, answers the
  window's lookups. The device manufacturer database is loaded the first time you
  scan the network instead of at every start. While GunWall sits in the tray or is
  minimised, it gives memory it is not using back to Windows; the background service
  does the same after starting and every 30 minutes.

## [0.99.232] — 2026-10-15

### Fixed
- **"DNS observer could not start" at every start.** The window tried to start its
  own DNS watch, which needs administrator rights it no longer has. The background
  service already watches DNS for the rules that use it; the window now leaves it
  to the service, and the Diagnostics health line says so.

## [0.99.231] — 2026-10-15

### Fixed
- **After a restart GunWall could still start as administrator.** The sign-in task
  from older versions was removed only when GunWall had to create its new startup
  entry; where that entry already existed, the old task stayed and started GunWall
  elevated. It is now removed whenever GunWall uses the background service.

## [0.99.230] — 2026-10-15

### Fixed
- **With Protect settings on, opening GunWall asked for administrator approval.**
  The window tidied up blocked-domain filters at every start, which counts as a
  loosening change. The background service now does that itself when the blocklist
  changes. GunWall also no longer asks on its own for a changed custom blocklist file
  or a background VirusTotal result.
- **Traffic said every destination "could not be matched to a country"** right
  after GunWall opened, even while listing them by country. Addresses seen before
  the country data had finished loading stayed counted as unmatched.

## [0.99.229] — 2026-10-15

### Changed
- **GunWall opens without a UAC prompt.** The installed GunWall's background service
  runs the firewall, and the window now runs as you, without administrator rights.
  Windows asks for approval only when something really needs it: starting the
  service, switching it in Settings, the portable copy (which runs the firewall in
  its own window), and the recovery commands.
- **Only GunWall itself can change the firewall.** The service checks every
  program that talks to it: only the installed GunWall at this PC's screen may
  change settings or rules; anything else can only read.
- **Run GunWall when Windows starts** uses your own startup entry instead of an
  administrator task, so GunWall starts at sign-in without a prompt. The old task is
  removed.
- **Right-click menus and hover tips follow the UI size.**
- The service now fetches the GeoIP data, the DNS blocklist preset and updates
  into GunWall's data folder, closes connections and measures per-app traffic for
  the window.

### Added
- **Protect settings** (Settings, Preferences). With it on, any change that makes
  protection looser — allowing an app, turning protection off, pausing, removing a
  rule — asks for administrator approval once, then allows such changes for five
  minutes or until you close GunWall. Changes that make protection stricter never
  ask.
- **"Protection service is stopped" banner** with **Start it**, when the service
  stops while GunWall is open. If it is not running when GunWall opens, GunWall
  offers to start it.

## [0.99.228] — 2026-10-14

### Fixed
- **Traffic page numbers were blank in 0.99.227** - the new rolling cells could
  receive their row before knowing which figure to show, and then never showed one.

## [0.99.227] — 2026-10-14

### Fixed
- **Programs that update into a new version folder were asked about again** -
  Edge WebView2, OneDrive and similar install each update beside the old one
  (`...\Application\141.0.3537.71\`), so your rule stopped matching, the new
  version prompted, and the old rule was later removed as "program gone". The new
  version now keeps your decision: a block always carries over; an allow carries
  over only when the new version is validly signed by the same publisher, so a
  file dropped into a look-alike folder is still asked about. The startup clean-up
  moves such rules to the new version instead of deleting them.
- **Small countries were missing from the connection map** - Singapore, Hong Kong,
  Bahrain, Malta's neighbours and island states showed in TOP COUNTRIES but had no
  dot or line on the map. Seventy small countries and territories now have a place.

### Changed
- **Popups follow the UI size** - the connection prompt, Review apps, dialogs and
  message boxes are drawn at the same size as the main window instead of always at
  full size.
- **Traffic page numbers roll** - destination counts, data usage and the breakdown
  figures count to their new value like the Overview's, instead of jumping.

## [0.99.226] — 2026-10-12

### Fixed
- **After a restart, the window could still end up running the firewall itself**
  (seen on the domain laptop). Right after boot the background service sends many
  updates; one could reach a window that was still connecting, ahead of the
  service's greeting, and the window took that as a refusal. The service now sends
  nothing to a window until it has greeted it, and the window ignores anything
  that arrives before the greeting. It also tries the connection again twice before
  giving up. Protection was not affected - the firewall was always running.

## [0.99.225] — 2026-10-12

### Fixed
- **After a restart, the window could run the firewall itself instead of using the
  background service** - when GunWall opened at sign-in before Windows had started
  the service (seen on a domain laptop: the service started a minute after boot).
  The window now waits for a service that is starting, and starts it if Windows
  has not, for up to 90 seconds in the first minutes after boot. Protection is
  unchanged either way: the firewall was always running.

## [0.99.224] — 2026-10-12

### Changed — the window uses the background service by default
In the installed version, with the background service on, the service now keeps
running the firewall while the window is open as well, and the window asks it for
everything. Protection no longer changes hands each time you open or close
GunWall. Untick **Settings → This window uses the background service** to have the
window run the firewall itself, as before. A portable copy, or one with the
background service turned off, is unchanged.

### Changed
- The engine status moved from the top bar to the Overview, above **Since**; the
  top-bar transfer rates were removed (the Overview shows them).

## [0.99.223] — 2026-10-11

### Fixed
- **Smoother Overview on high-refresh displays.** The traffic graph rebuilt all of
  its parts four times a second, which cost a frame or two each time on a 120 Hz+
  screen - the graph and the live numbers stepped instead of gliding. It now keeps
  its parts and only updates the curves.
- Live numbers no longer make the text beside them shift when they gain or lose a
  digit.

## [0.99.222] — 2026-10-11

### Changed
- **Live numbers roll to their new value** instead of jumping once a second: the
  upload and download rates (Overview and the top bar), active connections,
  session totals, the Overview counts and the DNS resolver counters. Off when
  Windows' animation effects are off.
- The search box reads "Search apps, rules, IPs..." and is a little wider, so the
  text is no longer cut off.
- "Reset column widths" is gone from the right-click menus: the tables fit the
  window by themselves.

## [0.99.221] — 2026-10-11

### Fixed
- **The Overview no longer stutters every second** with the experimental service
  option on. Each refresh asked the background service about every application
  one by one, and the traffic graph stepped while it waited. The window now reads
  rules and lists from its own copy of the profile, refreshed whenever the service
  saves it.
- **"Fit columns to content" is gone.** It made the Path column as wide as the
  longest path and pushed Block / Allow off screen.
- **The window's title bar** (minimise / maximise / close) is the standard
  Windows 11 height instead of a taller one.

## [0.99.220] — 2026-10-11

### Changed — a tidier window
- **Less empty space at the top.** The top bar is lower, page titles are smaller,
  and pages start closer to the top.
- **Block / Allow is always in reach.** The Applications table fits the window:
  the path and publisher columns shrink first, then VirusTotal, Blocklists,
  Activity and Publisher step aside on a narrow window and come back when it is
  wider. The toolbar wraps under the title instead of pushing the table off
  screen.
- **The GunWall logo builds itself** when the window opens - at start and when
  opened from the tray. It is skipped when Windows' animation effects are off.

## [0.99.219] — 2026-10-11

### Changed — a more compact window
The window is drawn smaller at its default size: the new **100%** looks like the
old 80%, so text, icons and spacing no longer look oversized at an ordinary display
scale. If you used the old default (90%) you get the new default; if you chose
your own size, it is converted so the window looks the same as before. Sizes now
run from 50% to 150% (**Settings → UI size**, or **Ctrl + mouse wheel**; **Ctrl + 0**
returns to 100%).

## [0.99.218] — 2026-10-11

### Fixed — with the experimental service option on
- Long lists (a large blocklist category, a long pasted list) could fail with
  "over the message limit" between the window and the background service. Large
  messages now travel in parts.
- Opening GunWall could, rarely, start a second firewall engine in the window
  instead of connecting to the service, when the service was answering the
  previous question at that moment. The question is now asked again.

## [0.99.217] — 2026-10-11

### Changed — with the experimental service option on
- **Settings → Diagnostics → Export** now includes what the background service is
  running at that moment: protection, kernel event detection, DNS watching, the
  DNS blocklist and the custom list, and how many windows are connected.

## [0.99.216] — 2026-10-11

### Changed
- **Kernel event detection** takes effect a few seconds after **Apply**, with no
  restart.

### Fixed — with the experimental service option on
- Turning kernel event detection on or off did nothing until Windows restarted:
  restarting GunWall does not restart the background service. The service now
  follows the setting.
- The one-time review window (several new programs at once after a fresh install
  or Remove all) never stopped waiting, so a later, ordinary burst of prompts could
  still be grouped.

## [0.99.215] — 2026-10-11

### Changed — custom blocklist file
GunWall now reads your custom blocklist file when you choose it and keeps its own
copy in the data folder, instead of opening your file every time it starts. If you
edit the file, GunWall reads it again at the next start. With the experimental
service option on, choosing a file now works (it was refused before).

### Fixed
- Pasted URLs in a custom blocklist (`https://site/path`) are now understood; they
  were kept whole and never matched.
- Lines that are not a plain domain name are skipped instead of being written to
  the hosts file.

## [0.99.214] — 2026-10-11

### Changed — your UI preferences are your own
Theme, zoom, font, icon size, tray and notification habits, confirmations,
category colours and muted alert categories now live per Windows user in
`%AppData%\GunWall\ui.json` instead of the machine-wide profile. Two people on
one PC each keep their own. The first start copies your current choices across,
so nothing changes on screen. Importing a profile or restoring a backup changes
rules and settings, no longer your look and feel.

### Fixed
- With the experimental service option on, changed category colours were not
  saved.

## [0.99.213] — 2026-10-11

### Fixed — with the experimental service option on
- A background request that failed while the service was restarting was recorded
  as an error in the diagnostics log. It is now counted as expected, like the
  other "service not connected" moments.

## [0.99.212] — 2026-10-11

### Fixed
- **The tray icon could be missing after signing in to Windows.** When GunWall
  started with Windows before the taskbar was ready, or Explorer restarted, the
  icon was never added back: Windows blocked the taskbar's "put your icon back"
  message to GunWall because GunWall runs as administrator. That message is now
  allowed, and GunWall re-adds its icon a few times while the desktop starts.

## [0.99.211] — 2026-10-11

### Fixed — with the experimental service option on
- **The window really reconnects after the background service restarts.** In
  0.99.209 and 0.99.210 it still stayed on "No control" until GunWall was
  restarted: the notice saying the service had stopped failed before the
  reconnect began. While it waits, the overview, sidebar and tray now say
  **Service stopped — reconnecting** instead of "Run as administrator", and the
  protection switch and lockdown button wait too.
- **"Update complete" appeared on every start** after an update, and the profile
  was copied again each time the service started. The version is now recorded
  once.

## [0.99.209] — 2026-10-11

### Fixed — with the experimental service option on
- **The window reconnects when the background service restarts.** Stopping or
  restarting the service left the window unable to make changes until GunWall was
  restarted, and every repaint raised "An unexpected error occurred: the GunWall
  service is not connected". The window now says once that the service stopped,
  waits for it, and reconnects by itself.
- **"Run GunWall when Windows starts" failed** with "Could not register the
  startup task": the service tried to register it, for its own account. The
  window registers it for you again; the service only records the choice.

## [0.99.208] — 2026-10-11

### Added — experimental: the window uses the background service
A new option under **Keep protection running when GunWall is closed**:
**Experimental: this window uses the background service**. With it on, the service
keeps running the firewall while the GunWall window is open, and the window asks
the service for everything instead of taking the firewall over. Nothing should look
different; it is the step before GunWall can open without administrator rights.
Takes effect the next time GunWall starts, and if the service cannot be reached the
window runs the firewall itself, as before. Off by default. While it is on, a
custom blocklist file cannot be chosen.

### Fixed — the profile could be read half-written by another process
The profile is now replaced in one step when it is saved, so the window and the
background service never see half of an old file and half of a new one.

### Changed — the background service follows setting changes while it runs
Turning **Watch system DNS lookups** on or off, and changing the DNS blocklist,
take effect in the background service without a restart. Switching protection on
asks again about programs still undecided, in the service as in the window.

## [0.99.207] — 2026-10-11

### Fixed — "Resume now" started a zero-minute pause
The **Resume now** button under a running snooze started a new pause of zero
minutes, which ended at once - the log read "Protection snoozed for 0 min". It now
simply ends the pause.

## [0.99.206] — 2026-10-11

### Internal — groundwork for opening GunWall without administrator rights
Nothing changes in use. The window now reaches the firewall engine through one
defined interface, in which every operation is labelled by what it does to
protection: reads, preferences, changes that make protection stricter, and changes
that loosen it. The pieces that will let the background service answer the window
over a local pipe are built and tested, but not switched on. A later release uses
them so the window opens without a UAC prompt, with an optional **Protect settings**
that asks for administrator confirmation before anything loosens protection.

### Fixed — a custom rule could carry filter ids it did not install
Adding a custom rule now always starts it with no recorded filters, so removing it
later can only remove filters it installed itself.

## [0.99.205] — 2026-10-11

### Changed — protection while GunWall is closed is now on by default
The background service (**Keep protection running when GunWall is closed**) is
switched on by the installer: protection runs from the moment installation
finishes, while the window is closed, and from boot before anyone signs in. If you
untick it in Settings, GunWall remembers that, and later updates leave it off. The
portable version is unchanged: it has no service.

## [0.99.204] — 2026-10-11

### Fixed — the protection switch showed ON after Snooze turned protection off
**Snooze 15 min**, the Wi-Fi sign-in pause (**Portal mode**) and a pause ending on
its own changed protection without moving the switch on Overview: it read ON while
nothing was enforced, until clicked. Every change to protection, lockdown or a
pause - from a button, a timer, a reset, an emergency unblock or a profile import -
now updates the switch, the Settings mode, the pause line, the lockdown button, the
sidebar and the tray together. A cancelled pause also no longer shows its old end
time in the diagnostics.

## [0.99.203] — 2026-10-10

### Changed — the background service now enforces everything the window does
While GunWall's window was closed, the background service kept your rules and asked
about new programs, but four protections only ran while the window was open:
**direct-connection (P2P) blocking**, **blocked domains** from your DNS blocklist,
**per-app access rules** (country, continent, ASN, domain), and the **tamper
watch** that puts back filters something else removed. The service now runs all
four, and watches system DNS lookups (when that setting is on) so they have names
to work with. What it blocks or repairs is written to `service.log`.

### Fixed — pausing protection, then closing GunWall or restarting, left it off for good
**Snooze 15 min** (and the 5-minute pause for a Wi-Fi sign-in page) turned
protection off and remembered only in memory to turn it back on. Closing GunWall,
signing out or restarting during the pause meant nothing ever did: protection
stayed off. The pause is now saved, and whichever runs next - the window or the
background service - ends it on time, or puts protection back straight away if the
pause ran out while nothing was running. Switching protection on or off yourself,
**Turn off and exit**, an emergency unblock, **Remove all** or importing a profile
cancels a pause instead.

### Fixed — country, continent and ASN access rules never matched
Per-app access rules were checked before each connection's location was looked up,
so rules on a country, continent or ASN never applied. They are now checked after.

### Fixed — timed blocks ran beside the engine instead of on it
A temporary block ending, or a pause ending, ran on a background thread at the same
time as everything else GunWall was doing to the firewall. They now run in turn
with it. A timed block armed by the background service no longer fires after the
service has handed over to the window.

## [0.99.202] — 2026-10-10

### Fixed — a popup flashed and vanished when GunWall started minimised
With **Start minimised** on, a popup raised at startup - such as one for a program
the background service saw while GunWall was closed - appeared for a moment and
disappeared until the GunWall window was opened, because it was attached to the
minimised window. Popups are now attached to the GunWall window only while it is on
screen, and otherwise stand on their own in the corner as usual.

## [0.99.201] — 2026-10-10

### Fixed — the background service would not start; --unblock ended with a crash
In 0.99.199 and 0.99.200 the background service crashed the moment Windows
started it ("did not respond in a timely fashion", error 1053), and
**GunWall.exe --unblock** crashed after finishing its work - so the uninstaller
received a crash code instead of a result. Both came from one line that tried to
stop the main window opening in those modes in a way Windows' UI framework
rejects. Those modes now simply exit when done. Do not use 0.99.199 or 0.99.200.

## [0.99.200] — 2026-10-10

### Fixed — "Access to the path ...rules.json is denied" after installing 0.99.199
0.99.199's installer locked down GunWall's data folder incorrectly: it applied the
folder's permissions to every file inside as well, which Windows refuses for
files, and the files were left with no permissions at all - unreadable even to an
administrator. GunWall then started with no rules (your rules file itself was not
changed). The installer now sets the folder's permissions on the folder only and
lets everything inside inherit them, and GunWall repairs the folder's permissions
itself at startup if it finds the profile unreadable. Do not use 0.99.199.

## [0.99.199] — 2026-10-09

### Added — protection while GunWall is closed (background service, optional)
A new setting, **Keep protection running when GunWall is closed (background
service)** in Settings → Preferences, off by default. When it is on, a small
Windows service runs GunWall's protection whenever the GunWall window is not open:
after you exit, after you sign out, and from the moment Windows starts - before
anyone signs in. It restores your rules at startup and watches for new programs.
Programs that need a decision wait until you next open GunWall and stay blocked
until then in Zero Trust; you are asked about each of them when the window opens.
Opening GunWall hands protection back to the window, which works exactly as before.

The service is GunWall.exe itself started by Windows with `--service`; the
installer registers it (manual start until you turn it on). Its log is
`service.log`, included in the diagnostics bundle. **GunWall.exe --unblock** and
uninstall stop and remove it before anything else.

### Changed
- GunWall's data folder (`C:\ProgramData\GunWall`) can now be changed only by
  Windows and administrators; other users can read it. It used to inherit
  ProgramData's "any user may create files".
- The installer now writes its upgrade marker as intended (the check looked at the
  wrong path, so the marker was never written).

## [0.99.198] — 2026-10-09

### Changed — detection moved into the engine
The connection watch (every 300 ms), kernel event detection and its crash guard
now run in the engine library instead of the window. Decisions are still made on
the window's thread, exactly as before, so nothing changes in use. This completes
the groundwork for running protection as a background service.

## [0.99.197] — 2026-10-09

### Fixed — Remove all no longer resets your settings
**Remove all GunWall filtering** cleared your preferences along with your rules:
Run at startup, Start minimised, precise per-app metering, the UI size and the
rest went back to their defaults (while the startup task itself stayed
registered). It now clears only rules, blocklists and app decisions. Settings,
app and device notes, colours, saved profiles, the VirusTotal key and the custom
blocklist path are kept, and the confirmation says so. **Reset settings to
defaults** remains the way to reset preferences. A reset no longer shows the
first-run screen again either.

## [0.99.196] — 2026-10-09

### Changed — the review window is for a fresh start only
The window that lists several waiting applications now opens only for the first
burst after a fresh install or **Remove all GunWall filtering** - once. After
that, after ordinary upgrades, and on any normal day, each application asks with
its own popup as before. If protection has been on for three minutes after a fresh
start without three applications waiting at once, the window is not used at all.
The setting is now named **After a fresh install or reset, show waiting apps in
one window**.

### Build
The GitHub build now stops with a plain message naming any file left behind in
`src/GunWall` by an older upload (the engine moved to `src/GunWall.Core` in
0.99.190), instead of a list of duplicate-definition compiler errors.

## [0.99.195] — 2026-10-09

### Added — fewer popups at once
After a reset or a fresh install every running program asks at the same moment;
fourteen popups in three seconds was reported. Two new settings, both on by
default (Settings → Preferences):

- **Show several waiting apps in one window** — when three or more applications
  are waiting, they appear in one list with **Allow** and **Block** for each, plus
  **Allow all remaining** and **Block all remaining**. Anything left undecided
  stays blocked, as with a single popup.
- **Allow core Windows processes without asking** — System, smss, csrss,
  wininit, winlogon, services, lsass, lsaiso and spoolsv, and only from the
  System32 folder. Blocking these breaks Windows, so asking adds nothing.
  `svchost` is not included: it hosts most Windows services, telemetry included,
  and stays your decision.

Turn either off for the strictest zero trust, where every program asks on its own.

## [0.99.194] — 2026-10-09

### Fixed — new applications sometimes got no popup
Kernel event detection, which is on by default, could switch itself off silently.
A safety guard turned it off after any exit that was not a normal close, to stop
a crash repeating - but the installer closes GunWall that way on every upgrade,
and so does a Windows restart. Without it, an application whose first connection
is blocked before it shows in Windows' connection list is never asked about
(reported for Telegram and UniGetUI).

The guard now switches detection off only after two crashes in a row, each within
two minutes of starting. An upgrade, restart or power cut no longer counts. When
the guard does act, the Alerts page says so, and the diagnostics log records every
decision it makes.

If kernel event detection is off on your PC, turn it back on once: **Settings →
Preferences → Experimental: kernel event detection**.

## [0.99.193] — 2026-10-09

### Diagnostics — approval popups are recorded
Each approval popup is now written to the diagnostics log when it is queued
(with where the application was seen: the connection table or kernel events) and
when it is shown. The diagnostics summary states which detectors are running and
how many popups were queued, shown and still waiting. A report that an application
never got a popup can now be answered from the diagnostics file.

## [0.99.192] — 2026-10-09

### Fixed — Overview counts followed the Applications search
**Apps seen**, **Blocked** and **Allowed** on the Overview were counted from the
Applications list as it was displayed. A search there (for example "edge") made
the Overview report 3 apps seen until the search was cleared, and **Show all
running apps** added programs that had never used the network. The Overview now
counts on its own: every application with a live connection, plus every
application GunWall holds a rule for. The numbers also stay up to date while the
Overview is open.

## [0.99.191] — 2026-10-09

### Changed — approval decisions moved into the engine
Deciding which applications to ask about, when monitoring mode stays quiet, what
the Packet Log says about each connection, and when a country or ASN rule blocks
one now happens in the engine library rather than in the window. The window only
shows the result. Nothing changes in use. These decisions now have their own
automated tests, and a background service will be able to make them later
without the window open.

## [0.99.190] — 2026-10-09

### Changed — the engine is now its own library
The firewall engine, rule store, DNS, metering, GeoIP and network scanning moved
into a separate library, `GunWall.Core.dll`, with no user-interface code in it.
Nothing changes in use. This is the first step toward running protection as a
background Windows service, so that it no longer depends on the window and no
longer needs an administrator prompt to open GunWall.

### Fixed — uninstall left the startup task behind
When **Run at startup** had been turned on in Settings, uninstalling left its
scheduled task in place, pointing at a GunWall.exe that no longer existed. Uninstall
now removes it.

### Documentation
- Code comments no longer describe GunWall's filters as surviving a reboot. They
  survive closing or a crash, not a restart; only GunWall's filter group does.
- ARCHITECTURE and CONTRIBUTING describe the two projects.

## [0.99.189] — 2026-10-08

### Fixed — the protection switch after "Remove all GunWall filtering"
Removing all filtering turns protection off, but the protection switch, the
sidebar and the Overview went on showing it as on until the switch was clicked.
The whole window is now redrawn at once - protection switch and status, lockdown,
Applications, Rules, blocklists and Overview counts. **Import profile** had the
same gap and gets the same fix.

### Documentation
- README: a demo of GunWall in use, new screenshots in light and dark (each
  follows the reader's GitHub theme), the features added in recent releases, and
  the first-run welcome in the install steps. Blocklist credits now name
  WindowsSpyBlocker for the Windows telemetry and update lists.
- User Guide: corrected how rules are weighed (custom rules have no order of their
  own; a block always beats an allow), the connection prompt's fields, opening
  **Properties...** from the right-click menu, custom-rule directions and subnets,
  where **Verify kernel layers** and **Check filter integrity** live (Preferences),
  **Profiles** versus **Rule profiles**, and *Overview* (not Dashboard). Added the
  GeoIP data source, country and ASN blocking, filtering DNS, Firewall mode, the
  rest of the Preferences options, and the exit prompt.
- Architecture, Roadmap, Contributing and Comparison brought in line with the code.

## [0.99.188] — 2026-10-08

### Changed — UI size from 50% to 125%, with shortcuts
On a high-resolution display GunWall read too large, with a lot of empty space,
and the smallest UI size was 90%. **Settings → Preferences → UI size** now offers
50%, 60%, 70%, 75%, 80%, 90% (default), 100%, 110% and 125%. Anywhere in the app:
- **Ctrl + mouse wheel** makes everything smaller or larger,
- **Ctrl + plus / minus** does the same from the keyboard,
- **Ctrl + 0** returns to the default 90%.
Shortcut changes are saved at once. The window's minimum size now follows the UI
size, so a smaller size can also live in a smaller window - useful on 1080p.

## [0.99.187] — 2026-10-08

### Fixed — more machine tags shown as device names
After 0.99.186 an Android phone still showed a tag as its name - *I1g20E38n14AAA*.
The filter now also recognises a single unbroken word of ten or more characters
that mixes upper case, lower case and three or more digits, and it applies to every
service a device announces, not only unrecognised ones. Names people choose -
*Living Room TV*, *Kitchen-Speaker*, *MacBookPro16*, *Pixel7a* - are unaffected. The
diagnostics log now records which service each announced name came from.

## [0.99.186] — 2026-10-08

### Added — an "Update complete" screen after upgrading
The first time GunWall opens after updating to a newer version, it shows the same
animated screen as a fresh install, ending in **Update complete** - the new
version, the version it replaced, and a reminder that your rules and settings were
kept. **See what's new** opens this changelog on GitHub (the screen stays open);
**Continue** goes into the app. It appears once per update, not after a downgrade
and not on a fresh install, which has its own welcome.

### Fixed — Network scan names from unrecognised services
A device announcing only an unrecognised or generic service could be named by an
internal tag - Android's Nearby service showed as *nearby-presence-nsd-...*. Names
from those services are now used only when they look like a name someone gave
the device; the device's `.local` host name still shows in **Host**.

## [0.99.185] — 2026-10-08

### Fixed — Network scan said "Scanning... 100%" after it had finished
The line under **Network Scanner** kept reading *Scanning... 100%* when the scan was
done, instead of *Found N device(s) on your local network*. The last progress
update could arrive just after the result and cover it. Progress that arrives
after the scan has finished is now ignored, and the same applies when a scan
fails.

## [0.99.184] — 2026-10-08

### Added — a first-run welcome screen
On a fresh install GunWall used to open with a popup offering the two optional
databases, and the app sat half-ready behind it while they downloaded. It now opens
with a full screen of its own, under the title bar:

1. **Setting up GunWall** - the GunWall mark animates while the app settles.
2. **Two optional databases** - what each is for and its size, with **Download
   now** and **Not now**. Shown only if a database is missing.
3. **Getting GunWall ready** - each download shows *Waiting*, *Downloading*, then
   *Ready* with what was loaded. The screen moves on only when every download has
   finished and its data is in use. If one fails, it says why and offers
   **Continue** - GunWall works fully without either database.
4. **Welcome to GunWall** - *Take back control of your internet.* **Get started**
   fades the screen away.

It appears once, on a genuine first run - never after an upgrade - and the window
can be moved or closed throughout. With Windows' *reduce animations* setting on,
the mark is drawn still.

## [0.99.183] — 2026-10-08

### Fixed — Application properties buttons cut off
The Application properties window had five buttons in one row - Allow, Block, Open
file location, Copy path, Close - more than its width holds, so **Allow** was out
of sight and **Block** cut in half. **Open file location** and **Copy path** now sit
under the path they act on; the bottom row has **Allow** and **Block** on the left
and **Close** on the right. The window also sizes itself to its content instead of
opening part-scrolled.

## [0.99.182] — 2026-10-08

### Changed — every window and prompt matches the app
An audit of every window and prompt GunWall can show:
- **Title bars.** App properties, device note, blocklist domains, access rules,
  kernel layer check and error log kept the standard Windows title bar, which
  stayed white under the dark theme. Their title bars are now drawn in the window's
  own colours - dark or light with the theme, rounded on Windows 11 - and follow a
  theme switch while open.
- **Enable protection** used a different dialog style from every other prompt; it
  now uses GunWall's own, with an **Enable protection** button.
- **The first-run offer** of the optional databases (GunWall's own dialog since
  0.99.180) now has **Download now** and **Not now** buttons.

Unchanged by design: tray notifications and the open/save file pickers are
Windows' own and follow Windows' style; the emergency error box shown if
GunWall's interface itself fails stays the plain Windows one, so it can still
appear when nothing else can.

## [0.99.181] — 2026-10-07

### Added — device names in Network scan
Network scan has a new **Name** column showing the name a device announces about
itself on your network over mDNS (Bonjour): "Living Room TV" for a Chromecast,
"Kitchen Speaker" for an AirPlay speaker, a printer's model name, a NAS share
name. Hovering the name shows the model when the device gives one (e.g. *Google
Nest Hub*) and what it announced (Google Cast, AirPlay, Printer...).

The **Host** column also fills for many more devices: where reverse DNS and
NetBIOS have nothing, the device's own `.local` name is used - the name phones,
Macs, Linux machines and most smart-home devices answer to.

How it asks: one query to the whole network while the ping sweep runs, a short
follow-up for anything new it learned, and a direct question to each device still
without a name. It adds little or nothing to the scan time. It only asks - nothing
is announced, registered or changed on your network - and replies from devices
are checked strictly before anything is shown.

**Copy name** is in the right-click menu, and copied rows now include the name and
model.

## [0.99.180] — 2026-10-07

### Changed — every prompt matches the app
Confirmations, warnings and errors used the grey Windows message box. They now
use GunWall's own: a rounded card in the app's colours and font, an icon in the
state colour (amber warning, red error), the title over the message, and the
buttons in a footer band with the default one in the brand colour. Enter presses
the default button and Esc cancels, as before.

The exit prompt now says what its buttons do - **Turn off and exit**, **Keep on
and exit**, **Cancel** - instead of Yes / No / Cancel with a legend in the text.

### Changed — a compact tray menu
The tray menu introduced in 0.99.179 was too tall for a tray menu. Rows, icons and
separators are smaller, close to the size of a standard Windows menu.

## [0.99.179] — 2026-10-07

### Changed — the tray menu matches the app
The tray icon's right-click menu used the stock grey Windows menu, with a checkbox
tick for lockdown. It is now drawn in GunWall's own colours, light or dark as the
app is set: rounded corners and border on Windows 11, a rounded highlight, an icon
beside each item, and a status line at the top showing the same coloured dot and
word as the sidebar (*Protected*, *Monitoring only*, *Paused*, *Locked down*).
While lockdown is on, **Release lockdown** is shown in red with an open padlock
instead of a tick.

### Changed — Block and Allow show at once
On the Applications screen, the row now changes the moment **Block** or **Allow**
is pressed, and the rule is applied straight after. The first Block of a program
used to pause for about a sixth of a second before the row changed, while the
program file was fingerprinted for the rule. A second click on the same row while
it is being applied is ignored; if the change fails, the row goes back to what is
actually in force.

### Fixed — the sidebar said "Paused" during lockdown
With lockdown on and a pause running, the sidebar said *Paused* while the dashboard
said *Lockdown*. A pause does not lift lockdown - all traffic is still blocked - so
the sidebar and the tray menu now say *Locked down* (the sidebar adds *pause
running*).

## [0.99.178] — 2026-10-07

### Fixed — the tray menu's lockdown item did not show lockdown was on
The tray menu item read **Toggle lockdown** whether lockdown was on or off, so after
engaging it from the tray nothing there said it was on or offered to release it -
the window had to be opened. The item now names what it will do: **Engage
lockdown**, or **Release lockdown** with a tick while lockdown holds. It is read
fresh every time the menu opens, so it is right whichever place lockdown was
changed from.

### Fixed — the tray tooltip said "protection active" during lockdown
Hovering the tray icon during lockdown said *protection active*; with lockdown
engaged from Monitoring or during a pause it said *firewall disabled*, while all
traffic was blocked. It now says *GunWall - lockdown, all traffic blocked*, and the
icon shows the protected state.

## [0.99.177] — 2026-10-07

### Fixed — Block and Allow did not show on a filtered Applications list
With the list filtered, **Block** or **Allow** took effect but the row kept its old
status and button until the filter was typed again. 0.99.176's log showed every
click arriving and the status changing, so the fault was in the display.

Each refresh replaced a changed row with a newly built one. An application row
counts as equal to another with the same path, and WPF treats a value equal to the
old one as no change - so the replacement was ignored and the old row stayed on
screen. Unfiltered it was hidden, because blocking also moves a row to the top,
which redraws it; filtered to a few rows, it often did not move.

Rows are now updated in place: every value a row shows announces its own change,
and only the cells whose value moved are redrawn. No row object is replaced, so a
row's button is never re-created under the pointer either.

### Added — check `app-rows`
Fails if a displayed application value stops announcing its changes, if the
in-place update misses one, or if the list goes back to replacing rows. Five
defects were reintroduced individually and the checks confirmed failing on each.

---

## [0.99.176] — 2026-10-07

### Added — diagnostics for a Block/Allow button that does nothing
Reported from use: with the Applications list filtered, **Block** on an allowed
application did nothing, while the same action worked unfiltered. The code path is
the same in both cases, so this release records what happens instead of guessing:

- Every **Block** / **Allow** click is logged with the row it came from, the
  status shown, the filter text and whether the row was still current - then the
  status the application ended with. A click that never arrives leaves no line.
- A row that is rebuilt on three refreshes running is logged once, naming the
  value that keeps changing. Rebuilding a row re-creates its button, and a button
  re-created every second can lose the click between mouse down and mouse up.

No behaviour changes.

---

## [0.99.175] — 2026-10-07

### Fixed — "Vendor database: not downloaded" beside a downloaded database
Settings → **ADDITIONAL DATA** said *Vendor database: not downloaded* while the
line below it read *Last vendor attempt: Downloaded MA-L, MA-M, MA-S*. The card is
refreshed when the GeoIP tables finish loading at start-up, and the vendor
database loads just after that, so its line was never updated. It is now refreshed
when the vendor database finishes loading and whenever Settings is opened, and the
log records how many prefixes were loaded.

### Changed — check `blocklist-levels`
Also fails if the vendor database load or opening Settings stops refreshing the
card. Both defects were reintroduced and the check confirmed failing on each.

---

## [0.99.174] — 2026-10-07

### Fixed — the domain list showed five domains at a time
In **Show domains** each row was about 70 pixels tall: the control library pads a
list item by 12 on every side, and its check box has a 32-pixel minimum plus
padding outside the box. Rows are now about 30 pixels, so a few hundred domains
can be scanned. The filter box also says what it is for (*Filter domains…*) and
has a clear button; it was a bare box under the explanation.

### Fixed — the GeoIP source card said "not downloaded yet" with the data loaded
Security → **GEOIP DATA SOURCE** wrote its status once at start-up, a moment
before the tables finished loading in the background, and never again - so it
reported no database for the whole session while Connections showed 538,904
ranges. It is now re-read each time the Security page is opened.

### Changed — sockets with no remote read "Listening"
UDP sockets, which are bound but have no remote at all, still left the Location
cell blank. They now read *Listening*, like TCP listeners, so no cell is blank.

### Changed — check `blocklist-levels`
Also fails if the domain list goes back to the library's row metrics, if the GeoIP
source line is never refreshed, or if a socket with no remote has a blank
Location. Three more defects were reintroduced individually and the check
confirmed failing on each.

---

## [0.99.173] — 2026-10-07

### Added — untick single domains in a blocklist category
A category (Windows telemetry, Windows Update) was all or nothing: one entry that
broke something meant turning off the other few hundred. **Show domains**, beside
each category on the Security page, lists every domain with a tick and a filter
box. Unticked domains are kept working while the category is on; the choice is
stored by name, so it survives **Update lists from online**, and the category's
description says how many are unticked. Every path that enforces a category - the
hosts file, the firewall-rule fallback when security software locks the hosts
file, and its restore after a restart - reads the list without the unticked names.
Changing the choices re-applies a category that is on.

### Added — `!!` blocks a domain everywhere
When GunWall cannot tell which program asked for a blocked domain, it blocks the
server's address only if every name seen on that address is blocked too, because a
shared server also serves sites the user has not blocked. `!!example.com` in the DNS
resolver's **BLOCKLIST** box overrides that for that domain: the address is blocked
anyway, and the Alerts page names the other sites it also cut off. It is a block as
well; an `@@` allow still beats it.

### Fixed — every `@@` line was reported as invalid
Applying the DNS resolver blocklist listed each `@@name` line as "'@' isn't valid in
a hostname", although the resolver applied it correctly. The report now reads the
prefix (`@@` or `!!`) separately from the name.

### Added — application icon size
**Settings → PREFERENCES → App icon size**: Small, Medium (the size it has always
been) or Large, for the Applications list. Applied at once, without a restart.

### Changed — listening sockets read "Listening"
A socket waiting for connections has an all-zero remote; its Location cell said
*Reserved address*. It now says *Listening*.

### Added — check `blocklist-levels`
Fails if any category enforcement path uses the full list instead of the list
without unticked names, if changing the choices does not re-apply the category, if
the shared-address protections are skipped for anything but a `!!` name or the skip
is not logged, if a prefixed line is reported as invalid, if `!!` stops also
blocking or beats an allow, or if the icon size is hard-coded, preset in markup, or
not re-applied at load, on Apply and after a reset. Thirteen defects were
reintroduced individually and the check confirmed failing on each.

---

## [0.99.172] — 2026-10-07

### Changed — loading GeoIP creates 70% less throwaway memory
Loading the GeoIP tables allocated about 518 MB of short-lived data to keep about
34 MB, nearly all of it a string for every line and an array plus five strings for
every field split, across more than 700,000 lines. Lines are now read into one
reusable buffer and their fields parsed in place; a value already seen (a country,
an owner) is found by its characters without making a new string. On the
benchmark the load allocates 154 MB, peaks lower and is slightly faster, and its
250,000 lookups give the same answers as before. The new line reader was checked
against `ReadLine` on more than 18,000 inputs - every line-break style, breaks
split across reads, and lines longer than the buffer - and the new parser against
the old one on 1.2 million lookups over malformed files.

### Fixed — an unrouted IPv6 range reported the country "None"
The IPv4 loader has always dropped the placeholder countries in the iptoasn data
("None", "Unknown", "-"); the IPv6 loader did not, so addresses in unrouted v6
ranges showed "None" as their country and were counted as if it were one. Both
loaders now treat them the same way.

### Changed — the Location column says why it is empty
A connection with no country used to show a blank Location cell, so a loopback
connection, a printer on the local network and a public server missing from the
GeoIP data all looked the same. The cell now names the reason: **This PC
(loopback)**, **Local network**, **Local link**, **Carrier network (CGNAT)**,
**Multicast**, **Reserved address**, the range's owner when it has no country
(such as **Not routed**), **Not in GeoIP data**, or **No GeoIP data** when none is
loaded.

### Added — check `geo-parse`
Fails if a GeoIP loader splits lines or reads them into strings again, if the v6
placeholders return as countries, if a Connections fill site writes geo data
without its reason, or if the Location cell ignores the reason. Six defects were
reintroduced individually and the checks confirmed failing on each.

---

## [0.99.171] — 2026-10-07

### Removed — `netsh` from GunWall's filter listing
0.99.169 and 0.99.170 listed GunWall's filters natively and checked the result
against `netsh` once per session. On hardware both gave the same ids every time
(`native 188, netsh 188 - identical`, in separate sessions), with no fallbacks
used. The `netsh` path and the comparison are removed; GunWall no longer starts a
second process or writes a temporary file to find its own filters.

### Changed — a failed listing is reported, never read as "none"
If listing GunWall's filters fails, the operation now stops and logs why, rather
than continuing as though the sublayer were empty. Every caller already handled
that. The reset's summary previously said "0 remaining" when its final count could
not be taken; it now says the remaining count is unknown.

### Changed — check `wfp-enum`
Now asserts that a failed listing throws rather than returning an empty list, that
`netsh` does not return to the listing, and that the reset never reports an
unknown count as zero. Four more defects were reintroduced individually and the
check confirmed failing on each.

---

## [0.99.170] — 2026-10-07

### Fixed — the filter listing comparison reported a difference that was not there
0.99.169 compares GunWall's new native filter listing with `netsh` once per
session. On two machines it reported `DIFFERENT (only native 4, only netsh 4)`
with both totals equal. The listings were both right: the native one was taken at
start-up, and before `netsh` ran GunWall re-asserted its self-permit, replacing
those 4 filters with new ids. The startup reconcile on the same machines found
every native id in the profile (`184 filter(s) in the sublayer, all accounted
for`), which a misread id could not produce.

The comparison now lists natively immediately before and after `netsh`, and
judges only when those two listings agree - nothing changed while `netsh` ran -
retrying up to four times, two seconds apart. If GunWall's filters keep changing
it says so rather than reporting a difference.

### Changed — check `wfp-enum`
Also asserts that the comparison brackets `netsh` with two native listings and
does not judge when they differ. Three more defects were reintroduced
individually and the check confirmed failing on each (nineteen in all).

---

## [0.99.169] — 2026-10-07

### Changed — GunWall lists its own kernel filters directly
Finding every filter in GunWall's sublayer - for the startup reconcile, the reset,
and the clean-up after protection is switched off - ran `netsh wfp show filters`,
waited for it to write an XML file, and parsed it. That started a second process,
took seconds, and was once seen listing 4 of 144 live filters. It now asks the
filter engine directly (`FwpmFilterCreateEnumHandle0` / `FwpmFilterEnum0`).

- **Layout verified, not assumed.** Reading filters back means reading
  `FWPM_FILTER0` structs the engine returns, where a wrong offset ends the process
  without a message. The x64 layout was compiled from the Windows headers and
  matched against the win32metadata declaration; both agree, and every field of the
  managed struct now matches them.
- **Two fields read.** Each entry's sublayer is compared first; only GunWall's own
  have their id read. Every page is freed and the listing handle closed on all
  paths, and the loop is bounded.
- **Fallback.** If the native listing fails, that call uses `netsh` as before, and
  the reason is logged once. A failed listing is never treated as an empty one.
- **Proof on hardware.** The first listing of each session is compared with
  `netsh` in the background, and the log records both counts and whether the ids
  match. The diagnostics export records which listing was last used.

### Fixed — a field of `FWPM_FILTER0` declared 4 bytes early
The `rawContext` / `providerContextKey` union holds a 64-bit value, so it is
8-aligned and starts at offset 152. Declared as a bare `Guid` it started at 148.
Nothing read it and the following field realigned by chance, so filters were added
correctly; an explicit alignment field now places it where Windows does.
`FwpmFreeMemory0` is also declared as returning nothing, as Windows declares it.

### Added — check `wfp-enum`
Recomputes the `FWPM_FILTER0` layout from its declaration and compares every
offset and field type with the header-derived values, and asserts the listing
reads offsets from the struct, checks the sublayer before the id, frees every
page, closes its handle, is bounded, falls back to `netsh`, compares once, and is
reported in the diagnostics export. Sixteen defects were reintroduced individually
and the check confirmed failing on each. It replaces a guard that refused any
filter enumeration until the layout was verified.

---

## [0.99.168] — 2026-10-07

### Changed — explanations moved behind an information icon
Section and page descriptions were muted paragraphs under every heading, and the
longer ones (DNS resolver, Blocklist, Diagnostics) pushed the controls they
introduced half a screen down. Each now sits behind a small information icon
beside its heading or option; resting the pointer on it shows the explanation.
36 places: 5 page titles, 27 section headings and 4 options.

- **`InfoTip` control** (`Controls/InfoTip.cs`). The tooltip is a wrapped TextBlock
  limited to 340 px; a plain string tooltip does not wrap and runs off the screen.
  It opens after 150 ms and stays for up to a minute, since the default five
  seconds closes a paragraph mid-sentence. The text is also exposed as the
  element's help text, because screen readers do not announce tooltips.
- **Glyph:** `IconInfo` in `Icons.xaml`, stroked in `TextSecondary` and
  `TextPrimary` on hover, so it follows the theme.
- **Kept visible:** status lines that change (key state, database state, update
  state, counts), the rule-editor tip, the metering warning, and labels.
- **"Keep these up to date automatically"** had both a tooltip and a paragraph
  saying slightly different things; it now has one explanation.

### Fixed — explanation text that described removed or changed behaviour
- **Threat & telemetry blocklists** still described the Ads & trackers switch
  removed in 0.99.159 and the list source it used.
- **GeoIP data source** sent people to a download button for an IPv4-only table;
  the table covers IPv6 and is downloaded in **Settings → Additional data**.
- **Reset firewall** referred to persistent filters, which GunWall has not
  created since 0.99.143, and did not say what is kept.

### Added — check `info-tips`
Fails if an explanation paragraph returns under a heading or an option, an icon
has no text, the tooltip does not wrap, the display time drops under 30 seconds,
help text is missing, the style or glyph is missing, a colour is hard-coded, or a
check box keeps its own tooltip beside an icon. Fifteen defects were reintroduced
individually and the check confirmed failing on each.

### Changed
Code comments no longer name internal documents.

---

## [0.99.167] — 2026-10-06

### Security — the VirusTotal key is encrypted at rest
The profile held the key in plain text. The diagnostics bundle redacted it, but the
profile itself did not, and the profile is the file people export to share a rule
set and attach to bug reports. The key is
now stored only as a DPAPI blob at machine scope (`dpapi1:` + base64), bound to
GunWall by an entropy value, and decrypted into memory. A copied profile carries
nothing usable off this computer.

- **Machine scope, not user scope.** The profile is machine-wide and GunWall may be
  started elevated from more than one account; a user-scope blob would read as lost
  for every account but one.
- **Encrypt before writing, or write nothing.** Each encrypted value is decrypted
  back and compared before it is stored. If encryption fails, the key is not saved,
  the previous one is unchanged, and the user is told. There is no plain-text
  fallback.
- **Migration.** A plain-text key from an earlier version is encrypted on the first
  start of this version, and on import or backup restore. It runs straight after
  the profile is read, so its save is not refused (trap 2.25) and the upgrade
  snapshot still records the profile as the previous version left it.
- **Copies beside the profile.** Upgrade snapshots, unreadable-profile keepsakes,
  `backups\` and `profiles\` held the same plain text one file over. Each is
  rewritten with the encrypted value by exact text replacement, through a
  temporary file, leaving every other byte as it was. Restores from them keep
  working on this machine. Exported profiles saved elsewhere are out of reach and
  are not claimed to be covered.
- **A key this machine cannot decrypt is kept, not deleted** (trap 2.20). That is
  the case for a profile from another computer or after a Windows reinstall. It is
  marked unreadable; Settings, the App health card and **Scan with VirusTotal** say
  to enter it again.
- **Never logged, never echoed.** Log lines record only that a key was saved,
  removed, migrated or unreadable. The settings box is cleared after every Save and
  never refilled.

**Downgrade note:** an older build reads the encrypted value as the key itself, and
VirusTotal lookups fail there until the key is entered again. Rules are unaffected.

### Changed — the VirusTotal card says what is stored
"A key is saved." beside an empty box read as data loss. It now reads `Key saved
••••••••••••, encrypted on this PC`, and says that an empty box plus **Save key**
removes it. No part of the key is shown.

### Added — check `vt-key-at-rest`
Asserts DPAPI at machine scope with the entropy for both directions, the round-trip
proof, exactly two writers of the stored field (set and migration) each storing only
`SecretProtector.Protect` output or an explicit removal, no fallback on failure, the
getter returning the in-memory key, migration straight after the load and after
import, copies re-encrypted, an unreadable key never cleared, no log statement
naming the key, and the settings box neither filled nor left holding it. Seventeen
defects were reintroduced individually and the check confirmed failing on each.
Recorded as trap 2.48.

### Changed — installer default publish folder
Updated to the current build machine. Passing `/DPublishDir` still overrides it.

### Documentation
- Internal working documents are no longer part of the public repository: the
  engineering trap notes (`docs/ENGINEERING.md`), the per-build test guide
  (`docs/TESTING.md`), the design hand-off material (`docs/design/`), the banner
  source files (`branding/source/`), the research roadmap (`ROADMAP_ADVANCED.md`),
  the developer benchmarks (`tools/bench/`) and the release check suite
  (`tools/checks/`). The checks still run before every release. Earlier entries that refer to
  them describe the repository as it was then. Trap numbers in this changelog and
  in code comments remain as labels.
- `README.md`, `DOCUMENTATION.md`, `RELEASE-NOTES.md`, `ARCHITECTURE.md`,
  `SECURITY.md`, `CONTRIBUTING.md` reviewed against the current release: update
  checking, upgrade snapshots, the encrypted key, Store-app rules, network-scan
  vendor names and copying, single instance, and non-persistent filters are now
  described; claims that predated them are corrected.
- `ROADMAP.md`: pre-upgrade snapshot, credential at rest and key display marked
  done; Store-app rule following recorded as awaiting hardware evidence.
- `README.md`, `DOCUMENTATION.md`: Ads & trackers references removed (the feature
  was removed in 0.99.159); a FAQ entry on where the key is kept.
- `ARCHITECTURE.md`, `ROADMAP.md`: the dependency statement corrected — WPF-UI is
  one NuGet package; it said zero.

---

## [0.99.166] — 2026-10-05

### Fixed — the DNS self-check's false alarm, properly this time
0.99.165 treated it as timing and added retries. The 0.99.165 bundle showed the real
cause: after 16 s of retries it still logged FAILED with `rcode=3, answers=0, 0 ms` on
both loopback addresses — while Secure DNS reported `ok=2, failures=0`. The self-check
asks for `gunwall-selfcheck.invalid`, a name that by definition does not exist (RFC
6761); its one correct answer is NXDOMAIN (rcode 3), and the resolver gave it
instantly. But "ok" required a successful answer with records — so the check could
never pass in DoH mode. A probe for a name that must not exist now passes on NXDOMAIN;
probes for real names keep the old rule. The retries stay: harmless, and useful if the
listener is ever slow to start.

---

## [0.99.165] — 2026-10-05

### Fixed — the DNS self-check raised a false alarm
It probed the loopback resolver once, 0.4 s after start, and logged `self-check
FAILED … nothing pointed at this resolver will resolve names` while the path was
still coming up; it answered seconds later. It now retries with backoff (0, 1, 2, 4,
8 s — about 15 s), fails only if the last attempt fails, and when it recovers logs how
long the path took to come up.

### Verified — 0.99.164
`Upgrade unknown -> 0.99.164: profile saved as rules.pre-unknown.json` once across two
sessions; `LastRunVersion` recorded; 0 errors; 464/464 filters.

---

## [0.99.164] — 2026-10-05

### Added — the profile is saved before every upgrade
When a new version starts for the first time, it copies `rules.json` — exactly as the
previous version left it — to `rules.pre-<old version>.json` beside it, before it
writes anything. If an upgrade ever mishandles a profile, copying that file back over
`rules.json` restores every rule and setting. Taken straight after the load (trap
2.34); only on a version change; the newest three are kept. The profile now records
`LastRunVersion`; the first start of this version records the previous one as
"unknown".

### Verified — 0.99.163
0 errors; 464/464 filters; no freezes. Rebuild plus layout of the Apps list: 4 times,
average 23 ms, worst 55 ms — the 532 ms freeze did not recur. No Store app updated
during the session, so the rule-following has not run yet.

---

## [0.99.163] — 2026-10-05

### Fixed — a Store app update deleted its rule
Store apps live in versioned folders (`…\WindowsApps\Name_Version_Arch__Publisher\`);
an update replaces the folder, so the rule's path vanished and the rule was pruned as
dead — the decision lost at every Store update (Calculator, 0.99.161 bundle). Dead
rules are now first checked against the installed packages: the same package name,
architecture and publisher at a newer version, with the same file inside. If found,
the rule moves there and its filters are reinstalled (when protection is on). The
installed versions come from the registry, because WindowsApps cannot be listed even
elevated. The version picker is unit-tested (5 cases, incl. other architecture,
other publisher, older only). The repair now skips a rule whose file is missing
instead of logging an error.

### Changed — the Firewall tab's freeze is now measurable
`RebuildAppsList+layout` times the rebuild together with WPF's layout pass after it.
The 532 ms freeze fell outside every timed method; if layout is the cause, the next
bundle will show it.

### Closed — 85 threads at export
Threads held at 21–25 throughout the session; 85 only at the moment of export, from
the export's own parallel work. No leak.

---

## [0.99.162] — 2026-10-04

### Fixed — a 32-second UI block after a cold boot (regression from 0.99.160)
The background fill redrew the Apps list when it finished, whether or not the list
was on screen. After a restart, with the window hidden, that rebuild took 29 s on the
UI thread — 31.9 s blocked in all — holding up the tray, prompts and every snapshot.
Before 0.99.160 a hidden list was never rebuilt. The redraw now happens only when the
Apps tab is on screen; otherwise the list rebuilds when shown, as it always did.

The 29 s itself is not the signature or icon (no longer computed there) nor the hash
(a stored lookup). The remaining cold-disk suspects are now timed —
`StoreAppService.Resolve` and `ProcessService.GetAllApps` / `GetNetworkedApps` — so
if opening the Apps tab after a cold boot is slow, the next bundle names the step.

### Noted
A rule for a Store app (Calculator) points at a versioned folder that an app update
removed: one `FwpmGetAppIdFromFileName0` error (path not found) during the restore.
`PruneDeadRules` removes such rules right after, so it does not recur.

---

## [0.99.161] — 2026-10-04

### Removed — the "remember approvals" setting from 0.99.160
It answered a problem that did not exist. Approvals and blocks are **rules**: saved,
kept across restarts, and reinstalled when protection comes back ON — the
maintainer's two OFF→ON cycles in the 0.99.160 bundle prompted nothing. What
protection ON clears is only the "seen" list: applications GunWall noticed but the
user never decided on, which prompt again when they next connect. A code comment
("every app must be approved or denied again") read as clearing approvals; it is
rewritten. Original behaviour restored; maintainer decision recorded. A profile
saved by 0.99.160 still loads — the leftover field is ignored.

### Noted — one freeze on the Firewall tab, 532 ms, unattributed
Not the signature check (that is timed and was not involved). Most likely the list's
layout pass after a refresh, which runs after the timed code returns. In the fix
bucket.

---

## [0.99.160] — 2026-10-04

### Verified — 0.99.159 on hardware
Ads & trackers gone; DNS automatic; both blocklists switched on and off twice through
the WFP fallback (117/119 and 67/68 filters — addresses vary between lookups); 0
errors; all filters present.

### Fixed — a new application froze the Apps list while its signature was checked
`RebuildAppsList` verified signatures and extracted icons inline; for an application
that appeared after launch that meant WinVerifyTrust on the UI thread — 805 ms,
freezing the UI for 518 ms, in the 0.99.154 bundle. It now only *peeks* at the
caches (`SignatureService.PublisherLabelIfKnown`, `IconService.TryGetCached`). A
missing entry shows "Checking…", is filled by the existing background warmer, and
the list redraws once when the batch completes. Each path is queued at most once, so
a fill cannot loop; one that finishes uncached shows "Unknown". Launch-time warming
goes through the same path, so nothing is warmed twice.

### Fixed — the Security tab froze on its first draw
Each blocklist card counted its domains by re-reading and re-parsing the list file,
on the UI thread — the 251 ms "froze on Security" in the 0.99.159 bundle. Parsed
lists are now cached, stamped with the file's time and size so a refreshed list is
re-read and an unchanged one never is; the cache is warmed in the startup task; and
`BuildBlocklistCard` and `DomainsFor` are timed, so if anything else is slow there,
the next bundle names it. Callers get a copy, so none can change the cached list.

### Added — remember approvals across a protection cycle (Settings)
Turning protection OFF and ON cleared every approval, so each application prompted
again. That stays the default — the strictest choice — and a new setting beside
"Watch for tampering" keeps approvals instead: **Remember approvals when protection is
turned off and on again**. Logged either way.

### Check `fill-approvals`
The Apps list never computes a signature or icon; a path is queued once and marked
done; lists cached by stamp and warmed at startup; approvals kept only when the
setting is on; off by default; the checkbox loads and saves it. 9 mutations, each
shown failing — one escaped the first version (`if (false && …)` still contained the
condition's text) and the check now anchors the whole condition.

---

## [0.99.159] — 2026-10-04

### Verified — 0.99.158 on hardware
After a restart, protection was back ~6.6 s after launch (0.99.156: ~14 s;
0.99.155: ~20 s). Restore at 17:23:15.5, GeoIP 6.7 s later in the background.
Most of what remains is Windows starting the process at boot: 3.9 s to GunWall's
first line, 1.8 s to the window; GunWall's own engine and restore take ~0.7 s.

### Removed — Ads & trackers
It only switched Windows' DNS on each active adapter to AdGuard's servers
(`netsh … set dnsservers static 94.140.14.14`) — no list, no filters — and on the
maintainer's network that took the whole internet down. Traced: GunWall's filters
are not the cause (`svchost.exe`, which carries Windows' DNS lookups, has a full
permit under zero-trust), and nothing in GunWall reacts to the change. The failure
lies in the network or Windows' DNS settings for that adapter — not something
GunWall could verify, or make work, from here. Anyone who wants AdGuard can set it
in Windows Settings. Removed completely: the category, its host list, and every
special case for it.

### Changed — DNS provider changes are logged to diagnostics
The Filtering DNS card changes DNS by the same mechanism. It stays, and every change
now writes the provider, its servers and the adapter count to diagnostics; until
now it went to the activity log only, which is why the Ads & trackers failure left
no trace in the bundle.

### Check `ads-removed`
No special case for the removed key anywhere; DNS changes logged. 2 mutations, each
shown failing.

---

## [0.99.158] — 2026-10-04

### Verified — 0.99.157 on hardware
Two launches while GunWall ran: each exited 8 ms after starting, and the running
window came forward 21 ms after launch. One process throughout; 0 errors.

### Changed — GeoIP loads after the startup restore
With the vendor database moved (0.99.156), GeoIP was the longest step ahead of the
restore: 6.2 s at cold boot inside `Initialize`. It now loads in the startup task
after the restore, before the vendor database. Country and ASN blocks lose nothing:
`ApplyEntityBlocks` looks an address up before marking it handled, so a connection
seen before the tables arrive matches no rule, is not remembered, and is checked
again on the next snapshot. Recovery commands (`--unblock`, `--purge-sublayer`)
call `Initialize` and so no longer load GeoIP at all — a roadmap item, closed.

### Fixed — a GeoIP lookup could see half of two tables (trap 2.47)
Each table was five fields written one after another; a lookup landing between two
writes saw new starts with old ends. Stress-tested — loads racing lookups on two
threads — the 0.99.157 code threw `IndexOutOfRangeException` 8 times in 22.1 million
lookups across three runs; the fix none in 23.8 million. It mattered once the
startup load ran beside every snapshot's lookups, and it was always latent in the
background GeoIP refresh. Each table is now one immutable object installed by a
single `volatile` reference write, and a lookup reads that reference once. The
GeoIP benchmark's 250,000 lookups hash identically (`BF9B055E54EA0950`), with
retained memory unchanged at 33.6 MB.

### Fixed — smaller
- The first-run download offer asked whether the databases were *loaded*; both now
  load after startup, so it asks whether they are *on disk*.
- `PerfMonitor` learns the UI thread first thing in `OnStartup`. It learned it in
  `Start()`, after `Initialize`, so GeoIP's load was logged "in the background"
  while it ran on the UI thread.
- `tools/bench/geoip/gen.py` creates its `data/` folder, which the package does not
  ship; on a fresh checkout it failed.

### Checks
- `geoip-atomic` (new): each table one volatile reference, installed by one write,
  read once per lookup — no second read of either table
- `startup-order`: GeoIP not in `Initialize`; loaded between the restore and the
  vendor database; the first-run offer checks the disk; UI thread registered first

10 mutations, each shown failing. One escaped the first version: a lookup reading
the *other* table's reference; the check now rejects any table read after the one.

---

## [0.99.157] — 2026-10-04

### Verified — 0.99.156 on hardware
Restart: `456 of 456 absent` → `456 installed, 0 superseded` → all present. The
self-permit is installed once; the vendor database is off the startup path, and
protection returned ~14 s after launch at cold boot (was ~20 s).

### Fixed — a second GunWall could run alongside the first (trap 2.46)
Nothing stopped a second instance. Opening GunWall from the Start menu or a shortcut
while it sat in the tray started a complete second firewall manager on the same
profile and WFP sublayer. The 0.99.156 bundle caught two overlapping pairs:

- each instance's repair deleted the other's filters, which the other then read as
  tampering and "repaired" — on two 30-second clocks, 8 s apart
- a full second set of 456 filters was left untracked; protection OFF's sweep
  caught them as orphans
- six seconds after protection was switched OFF in one window, the other instance
  reinstalled every filter: OFF on screen, blocking in fact

This is the likely explanation of the 18 September case (protection OFF left 352
filters live), unexplained until now — likely, not proven.

Now the first instance holds a machine-wide named mutex for its whole life. A later
launch tells it to show its window — bringing it out of the tray, with foreground
permission granted — and exits before reading the profile or touching a filter.
Recovery commands (`--unblock`, `--purge-sublayer`) still run regardless: they exist
for emergencies. If GunWall crashed, its mutex is abandoned and the next launch takes
it; if the guard itself cannot be checked, GunWall starts anyway rather than leave
the machine without its firewall. The claim logic was compiled as written and run
across real processes: refused while an owner runs, taken over after the owner is
killed, claimed after a clean exit.

### Check `single-instance`
Claim placed after the recovery commands and before the rest of startup; a refused
launch exits there; machine-wide name; mutex in a static; abandoned counts as
acquired; fails open; a later launch restores the window. 8 mutations, each shown
failing — one escaped the first version (a local `var _instanceMutex` matched as a
substring) and the check now anchors the statement.

---

## [0.99.156] — 2026-10-04

### Verified — 0.99.155 on hardware
Restart with three system rules on: `448 of 452 absent` → `452 installed` →
`452/452 present`, no `left alone` lines, 0 errors. Protection OFF→ON reinstalled
the system rules (`4 filter(s) reinstalled`). Both restore paths are now proven.

### Changed — after a reboot, protection comes back first
The vendor database loaded in the window's constructor: 57 ms warm, but **5.9 s and
6.4 s at cold boot** in the two restart bundles, on the UI thread ahead of the
window, the engine and the restore. It now loads in the startup task, after the
restore, off the UI thread (`LoadVendorDatabase`, timed). Safe because `OuiService`
builds its tables privately and swaps them in by reference at the end. A network
scan in the first seconds after boot shows no vendors until the load finishes.

### Fixed — the self-permit was installed twice at every startup
`EnsureSelfConnectivity` and `ReapplyServiceBlocks` ran on the UI thread while the
repair rebuilt both in the background: the self-permit was installed twice (the
constant "4 present / 4 superseded" in every restart log), and `BlockedServices`
was written by two threads at once. Both now run in the startup task, after the
restore, and only when the restore did not run. Expect `N of N absent` and `0
superseded` after a restart.

### Changed — the responsiveness probe knows foreground from background
The 0.99.155 bundle logged an hour as 112 "freezes", median 50–100 ms — at 0.1% CPU
throughout. A thread doing that much work would show several percent; it was
waiting, not working: Windows throttles an app that is open but behind other
windows, and the probe counted any window not minimised as visible. Responsiveness
is now reported for time **in front** — on screen with a GunWall window active —
and everything else as background. Every freeze line names the panel on screen.

### Checks
- `startup-order` (new): no vendor load in the constructor; `LoadVendorDatabase`
  timed and run after the restore; self-permit and service blocks refreshed only
  when the restore did not run, and never on the UI thread at startup
- `perf-evidence`: the probe passes in-front and the panel; all three freeze lines
  name the panel; background time kept out of the in-front histogram

9 mutations, each shown failing.

---

## [0.99.155] — 2026-10-04

### Verified — restart restore (0.99.154), on hardware
Two system rules on, PC restarted: `444 of 448 filter(s) are absent` →
`Filtering re-applied: 448 filter(s) installed` → `448/448 present`, 0 errors.

### Fixed — a saved filter id was trusted and deleted without checking whose filter it was (trap 2.44)
Filter ids are numbers the kernel hands out afresh each boot, and GunWall's filters
do not survive one. After a restart every saved id names nothing — or a filter that
another program, Windows' own firewall included, was given that number this time.
GunWall treated the number as its own:

- the integrity check counted any filter by that number as present
- every delete went by number alone — and at each startup the self-permit's
  previous-boot ids were deleted before anything else, numbers that belong to
  someone else whenever Windows made more boot-time filters than last time

A successful delete was silent, so nothing in the logs can say whether it ever hit
another program's filter. Every restart log does show "N−4 of N absent" and "4
superseded removed"; traced, those 4 are GunWall's own self-permit, installed at
startup on the UI thread while the restore runs in the background — benign, and
recorded in the roadmap for tidying.

Now a filter counts as GunWall's only if it sits in GunWall's sublayer, read at an
offset taken from the same `FWPM_FILTER0` definition every add relies on (80 bytes
on x64, measured, matching the documented layout). `CheckFilters` and
`MissingFilterIds` count a foreign filter as missing; `TryDeleteFilter` leaves it
alone, logs that it did, and reports not-found; `RemoveFilters` goes through it.

### Check `own-filters-only`
Ownership tested on every check and delete; the offset from the struct, not a
literal; raw deletes only in the three self-tests, which delete a filter created
moments earlier in the same call; every one of the 15 filter-creation sites places
its filter in GunWall's sublayer, since the ownership test would otherwise orphan
it. 8 mutations, each shown failing.

---

## [0.99.154] — 2026-10-04

### Fixed — features switched on did not come back after a restart, or after protection OFF and ON (trap 2.43)
Each feature records what you switched on separately from the filter ids it
installed, and only the ids are lost: to a restart, since 0.99.143 made filters
non-persistent, and to protection OFF, which removes every filter and empties every
id list but keeps each record. The repair and protection ON put back strict mode,
app rules, blocked services and lockdown — and nothing else.

- **After a restart**, system rules, per-app scope blocks, custom rules, your IP
  blocklist and the WFP half of curated blocklists read ON while nothing enforced
  them. Their stale ids were counted missing by every integrity check and
  "repaired" every thirty seconds by a repair that could not restore them.
- **After protection OFF and ON**, the same features read OFF and stayed off, and
  reactive blocks — P2P, access policy, blocked domains, country and ASN — did not
  re-form for the rest of the session, because each enforcer's memory still said
  "already handled".
- **Custom rules were not counted by the integrity check at all**, so their loss was
  invisible. Not on the roadmap's list; found while tracing it.

Now, on restart, repair and protection ON:
- `ReinstallRecordedFeatures` rebuilds system rules (through `InstallSystemRule`,
  now the only install path), all five scope blocks — `local`, `lan`, `incoming`,
  `internet`, `server`; the code comment listed three — custom rules with their
  original arguments, and the IP blocklist, from what the store records as ON.
- `PruneLostReactiveFilters` drops reactive ids the kernel no longer has — they
  cannot be rebuilt, since only their ids are kept — and advances
  `ReactiveGeneration`, which clears every enforcer's memory on its own thread so
  the blocks re-form as the traffic is next seen. `WfpEngine.MissingFilterIds`
  reports which ids are gone, by `CheckFilters`' rule: GunWall's own failure to query
  is never counted as missing.
- Curated blocklists on the WFP fallback are re-resolved in the background, outside
  the store lock, retried five times a minute apart if the network is not up yet,
  and kept only if protection and the list are still on when they finish.

The services layer — `FirewallManager`, the engine, every model — now compiles
here against stand-ins for WPF and Event Log types only, and did with these changes:
0 errors, no warnings in new code.

### Changed — the log shows Task Manager's memory figure
`taskmgr=` on every five-minute line and in the session summary: the private
working set, which Task Manager shows as Memory. The `ws` figure counts shared
Windows, .NET and graphics-driver pages — about 480 MB beside Task Manager's 141 MB
in the last bundle — so the two could not be compared.

### Changed — the freeze probe sleeps while the window is hidden
It woke the UI thread every second for figures nobody feels: Windows throttles an
idle background process, so hidden waits measured the throttling. Slow work is still
timed wherever it runs.

### Changed — the export is timed
From after the Save dialog closes, so time spent choosing a folder is not counted.
The last bundle's one visible freeze, 280 ms, was at export and unattributed.

### Checks
- `restore-everything` is structural: every filter-id store in `RuleStore` and each
  model's `FilterIds` must be counted by the integrity check and handled by the
  repair path, so a store added later fails until it is restored; each declarative
  store must be rebuilt by its actual statement, not merely mentioned; the scopes
  the restore knows must equal the scopes the UI uses; and every "already handled"
  set an enforcer keeps must be cleared on reset.
- `perf-evidence` asserts the Task Manager figure, the export timing after the
  dialog, and no probing while hidden.

21 mutations, each shown failing — including a store added in future and a scope
the restore does not know. One escaped the first version of the check, which only
asked whether a store was *mentioned*; it now requires the rebuild statement.

---

## [0.99.153] — 2026-10-03

Two parts, kept separate: fixes found by the first 24-hour bundle from 0.99.152,
then the font optimisation.

### Fixed — a startup mark that ran every second (trap 2.42)
0.99.152 placed two lines under a brace-less `if` that only looked inside it. They
ran on every snapshot for the life of the process: `MarkStartup` grew a list once
a second and created an undisposed `Process` each time. After 6.7 hours the export
wrote one 1.36 MB line. Now braced, and `MarkStartup` is bounded in itself —
sixteen marks, none after the startup line is written, the process start read
once — so a misplaced call costs nothing. A harness run of 100,000 repeated marks
leaves the line at three entries. New check `misleading-indent` fails any line
indented as part of a brace-less body; it catches this exact defect.

### Fixed — the first application-list build froze the UI
The bundle attributed three freezes to `RebuildAppsList`: the operation took 3.3,
2.8 and 2.5 s, freezing the UI for 3.3, 1.9 and 1.7 s — once per launch, on the
first build, which pays for a signature check and an icon extraction per
application. `WarmAppCaches` now does that first round on a background thread at
launch: STA for the shell, below-normal priority, its Dispatcher shut down after.
Safe because both caches are `ConcurrentDictionary` filled with `GetOrAdd` and
icons are frozen before caching. If the list builds first, it computes whatever is
missing exactly as before. `GetIcon` and `Verify` are now timed on their uncached
path.

### Fixed — the graph timer ran while nothing was on screen
It was stopped only by the tab. With the Dashboard selected and the window
minimised it went on ticking, about 980 times per five minutes, drawing nothing.
It now follows the same visibility rule as the frame hook, and the tick refuses to
work while off screen.

### Fixed — responsiveness figures mixed hidden and visible time
Overnight, with the window hidden, Windows throttles a background process: waits
sat at multiples of the 15.6 ms timer tick and 132 unattributed "freezes" were
logged. Responsiveness is now reported for visible time only; hidden waits are
counted separately and a hidden freeze is logged only when a measured operation
caused it. Freezes are attributed only to work on the UI thread — background work
runs in parallel and cannot cause one — and slow operations say which thread.

### Changed — JetBrains Mono replaces JetBrainsMono Nerd Font
The four embedded monospace weights drop from 9.6 MB to 1.1 MB. The Nerd build is
JetBrains Mono 2.304 with about 10,400 icon glyphs patched in; GunWall draws none
of them. Plain 2.304, from its official release, was compared glyph by glyph
against what shipped:

- all 1,363 characters present; every advance width identical
- typographic line metrics identical, and `USE_TYPO_METRICS` set in both, so line
  height does not change (the legacy Windows ascent/descent differ, which WPF does
  not use when that flag is set — still confirmed on screen in testing)
- 13 outlines differ per weight: glyphs the patcher redrew as icons (U+23FB–23FE,
  U+26A1, U+2B58 and Powerline private-use points). The interface uses none.

The current upstream release, 2.305, was rejected: it redraws 22–74 glyphs per
weight, including ASCII letters in Medium and SemiBold. The files and their names
are exactly as upstream ships them. All four weights resolve to the family
"JetBrains Mono" — ID 16 where present, ID 1 otherwise — and the theme references
that name in all three places. The bundled-font name in Settings now reads
"JetBrains Mono"; a saved choice of the default is stored as empty, not by name, so
existing profiles are unaffected. The OFL licence is replaced to match.

### Checks
- `idle-bounded`: graph timer follows visibility; cache warming is background, STA,
  below normal, started at launch, and its caches concurrent with frozen icons;
  startup marks bounded; no undisposed `Process`
- `bundled-font`: four weights, version 2.304, one family that every resource
  names, no Nerd files, plain size, licence present. Reads the name table itself,
  so it runs where fontTools is not installed — the older `font-family` check
  silently skips there
- `perf-evidence`: hidden time is now checked by structure — the visible histogram
  must sit in the `else` of the on-screen test — after a mutation pouring hidden
  waits back into the visible figures passed the old name-based assertion
- `font-family`: an unreadable file now fails the check instead of crashing the
  suite, which had hidden every result after it

Mutations: 15 for the fixes and 8 for the font, each shown failing — including
trap 2.42 itself, and the 0.99.61 family split reproduced by editing a name table.

---

## [0.99.152] — 2026-10-02

### Added — performance evidence in the diagnostics
The log recorded lifecycle events and errors, and nothing about cost: no memory,
CPU, garbage collection or responsiveness figures, and no timing for any
operation. Every optimisation had to begin by reading code. `PerfMonitor` now
records:

- **A summary every five minutes** — working set, private bytes, managed heap and
  committed GC memory; collections per generation and the share of time paused for
  them; CPU; threads and handles; UI responsiveness as median, 95th percentile and
  worst; graph frames per second; and the costliest operations in that window
- **Timing for 21 operations** — each snapshot and its enforcement steps, each panel
  rebuild, repair, purge, reconcile, the untracked-filter sweep, protection on and
  off, the integrity check, and the GeoIP load
- **UI freezes as they happen** — a probe asks the UI thread to run an empty item
  once a second and records how long it waited, which is how long a click would
  have waited. A wait of 250 ms or more is logged with the operation that most
  likely caused it, or marked *unattributed*, which says the cause lies in code not
  yet measured
- **Startup phases**, from process start: app, vendor database, window, engine and
  first snapshot
- **What returning GeoIP's freed memory achieved**, as the working set before and
  after, each time the tables load
- **A session summary in every export** — uptime, average CPU, memory and its peak,
  collections and total pause, responsiveness, the costliest operations over the
  whole session, and the startup phases

Cost is kept below what it measures: a measured operation adds two timestamp reads
and one short lock, with nothing allocated; the probe keeps a single item in flight,
so one long freeze is recorded once rather than once per second it lasted; the
per-frame graph handler is counted, not timed. The summary adds about 290 lines a
day to a log that rotates at 2 MB.

Nothing recorded identifies the user. Operation names are fixed code names; a check
fails any label that is not a plain literal, since an interpolated one could carry
a path, an address or an application name into a bundle that gets shared.

`PerfMonitor`, `DiagnosticLog` and `ProfilePaths` were compiled together and
exercised in a harness against the .NET 8.0.31 runtime before integration: a slow
operation is named, a freeze straight after it is attributed to it, a later one is
marked unattributed, a third inside five seconds is counted without a duplicate
line, and each window resets cleanly. That run also exposed a CPU figure of 117.9%
from two samples taken milliseconds apart; a window under a second now reports
`n/a`.

`GeoIpService.ReturnFreedMemory` now returns the working set before and after and
the pause, so its effect is logged rather than assumed. The GeoIP benchmark still
returns byte-identical lookups.

### Added — the remaining optimisation work, in `ROADMAP.md`
Ranked by evidence: the vendor database load, which repeats the pattern GeoIP had;
9.6 MB of embedded Nerd Font weights whose icon glyphs nothing uses; GeoIP's parse
garbage; recovery commands that load GeoIP they never use; and filter enumeration.
The rest will be ranked from what these diagnostics show.

### Added — check `perf-evidence`
Asserts the summary, the probe and the export summary are all wired; that every
timed method carries its own name, since a copied label would send an optimisation
after the wrong code; that labels are plain literals; that the per-frame handler is
counted and not timed; that the probe cannot pile up and runs no more than once a
second; that the summary runs no more than once a minute; and that the core
operations stay timed. Twelve defects reintroduced, twelve caught — including a
mislabelled timing and a label carrying a file path.

---

## [0.99.151] — 2026-10-01

### Performance — the GeoIP tables use about a third of the memory
Measured by compiling the real `GeoIpService.cs` against data shaped like the
published iptoasn files — 538,417 IPv4 and 182,861 IPv6 ranges — with the .NET
8.0.31 runtime, median of five interleaved runs:

| | 0.99.150 | 0.99.151 |
|---|---|---|
| Load time | 1362 ms | 1110 ms |
| Retained after load | 106.6 MB | 33.6 MB |
| Peak working set during load | 363 MB | 205 MB |
| Working set once settled | 364 MB | 116 MB |
| Garbage allocated by the load | 728 MB | 518 MB |

**All 250,000 sampled lookups return byte-identical answers** before and after.

Three changes:

- **Identical strings are shared.** Every range kept its own copy of its country
  and owner, because splitting each line creates fresh strings, so the same "US"
  and the same owner name were held hundreds of thousands of times. There are a
  few hundred countries and tens of thousands of owners against more than 700,000
  ranges. Each distinct value is now stored once.
- **The files are streamed.** Both loaders read the whole file into a single
  string first, holding the dataset as UTF-16 at twice the file's size before
  parsing began. They now read line by line, and permit the file to be replaced
  while they read, as before.
- **Freed memory is returned after each load.** The runtime freed the load's
  half-gigabyte of temporary data internally but kept the pages committed: the
  working set after settling equalled the working set immediately after the load.
  One aggressive collection, straight after the tables load — at startup and after
  a database refresh, never on a schedule — returns it in about 50 ms.

The load runs on the startup path, before the first connection is judged, because
country and ASN blocks depend on it. It was deliberately left there; loading it in
the background would leave a window at startup in which those blocks silently do
not apply. Making it faster shortens every launch instead.

### Smoother — the sidebar selection marker
The bar beside the selected sidebar item grew by animating its height, which forced
a layout pass on every frame of the transition — up to 240 a second on a
high-refresh display. It now scales with a transform, applied at render time with
no layout, growing from its centre exactly as before. No animation anywhere in the
interface now drives a layout property.

### Added — `tools/bench/geoip`
The benchmark behind the figures above: a deterministic generator for
realistically shaped data, and a console program that compiles
`GeoIpService.cs` unchanged and reports load time, memory and a hash of 250,000
lookups. Running it against old and new source on the same data proves a loader
change preserves behaviour. It needs no network access, is not part of the
solution, and its `nuget.config` does not apply to the application's build.

### Added — checks `geoip-load` and `layout-free-animation`
`geoip-load` holds the streaming, the string sharing in both loaders, replacement
of the file while it is read, and the memory release after both load paths — and
fails if that release is ever called from anywhere else. `layout-free-animation`
fails any animation, in XAML or code, that targets a size, margin, padding or font
size, and requires the marker to scale from its centre. Twelve defects
reintroduced, twelve caught.

---

## [0.99.150] — 2026-10-01

### Fixed — Block was an empty white box in the light theme
0.99.149 measured the secondary button's **border** against the card and never its
**fill**, and the fill is the button's body. In the dark theme the fill sits a step
above the card at 1.15:1 and reads as a raised shape. In the light theme it was
pure white on a near-white card, 1.09:1, and read as an empty box with a pale
outline.

The light fill now sits a step **below** the card at 1.17:1 — mirroring the dark
theme's step above — with a firmer edge at 1.89:1. Hover deepens both. The chevron
shares the tokens and gains the same body. The dark theme is unchanged.

### Fixed — button labels ignored their button's colour
`Controls.xaml` carries an application-wide `TextBlock` style that sets
`Foreground` to `TextPrimary`. A style setter outranks an inherited value, so a
`TextBlock` inside a button ignores the button's foreground — while a `Path` beside
it, bound to that foreground, follows it. Text generated from a plain-string
`Content` escapes the style, which kept the difference invisible until a label was
written out as a `TextBlock`.

- **Allow** (since 0.99.149): its label would have been near-black on red in the
  light theme, beside a white check. The labels in the prompt now opt out of the
  base style and inherit their button's colour, size and weight — which also makes
  `hint-width`'s measurement true, since the base style's 13px would otherwise have
  applied where 12.5px was measured.
- **Lockdown** (since 0.99.43): engaged turns the button red with a white
  foreground. The padlock turned white; **"Release lockdown" stayed near-black on
  red** in the light theme. Its label is now bound to the button's foreground, as
  the padlock already was.

Both read correctly in the dark theme, where `TextPrimary` is already near-white —
which is how the lockdown case went unseen for over a hundred releases.

### Added — check `button-labels`; extended `prompt-buttons`
`button-labels` fails any `TextBlock` inside any `Button`, in every window, that
states neither a `Foreground` nor a `Style` and would therefore take the app-wide
colour. `prompt-buttons` now also requires the secondary fill to reach 1.12:1
against the card in both themes, and the prompt's labels to inherit from their
buttons. Six defects reintroduced, six caught — including the white fill at its
measured 1.09:1.

Recorded as trap 2.41.

---

## [0.99.149] — 2026-10-01

### Changed — the connection prompt's action row
The square buttons of 0.99.148 read as bland. The underlying fault was never the
corners: Block was a pale fill with a hairline border on a pale card, so the row
had no edge of its own and dissolved into the card around it.

- **8px corners** on Block, Allow and the details chevron, proportioned to the
  44px subject tile above them rather than borrowed from the library's 4px control
  radius
- **A real border on every button**, defined against its own fill: a cool-grey edge
  on Block and the chevron, a deeper brand step on Allow — darker than the fill in
  the light theme, lighter in the dark
- **Icons** — a circle-and-slash on Block, a check on Allow — drawn in each button's
  own foreground, so they follow hover and both themes
- **A pressed state**, which the row did not have, and a disabled state
- **A concentric focus ring**: drawn 3px outside 8px corners, its radius is 11

The border is held as a measured contrast ratio, because a border that exists but
cannot be seen is the defect being fixed. Block's edge reaches 1.54:1 against the
card in light and 1.70:1 in dark, where the hairline it replaces managed 1.22:1 and
1.20:1. Allow's edge differs from its own fill by 1.36:1 and 1.26:1.

Hover colours are six new prompt tokens in each theme rather than `BrandHi`, which
the theme scopes to link hover. The previous Allow hover used it; that use is gone.

### Changed — the countdown hint's budget is 17 characters
Each button gained a 13px icon and a 7px gap, so `MinWidth` rose from 92 to 96 —
enough that Allow, the wider of the two at 93.5px measured, still renders exactly
at `MinWidth`. That costs the hint one character of budget, from 18 to 17. The
longest string it ever shows is 14, so nothing it displays changes.

### Changed — check `hint-width` measures the buttons
It derived the hint's budget from the buttons' `MinWidth` on the assumption that
`MinWidth` is their rendered width. That holds only while the content fits inside
it — with the icons, Allow would have measured 93.5px against the old 92, grown,
and taken the difference from the hint while the budget still assumed 92. The check
now measures each button's content — padding, border, icon, gap and label at the
font's real advance width, read from the TTF — and fails if it exceeds `MinWidth`.

### Changed — check `prompt-corners` is now `prompt-buttons`
It asserts the 8px radius on all three styles; the secondary border at 1.4:1 or more
against the card and Allow's edge at 1.2:1 or more against its own fill, in both
themes; every token present in both themes; a pressed state on each; no `BrandHi`;
a concentric focus ring, computed from the button radius and the ring's offset;
the two icons drawn in the button's foreground; and an accessible name on each
button now that its content is no longer a plain string.

Seventeen defects were reintroduced individually across both checks and each
confirmed failing — including the original hairline colours, which fail at their
measured 1.22:1 and 1.20:1.

---

## [0.99.148] — 2026-10-01

### Performance — GunWall no longer renders while nobody is looking
The traffic graph's per-frame handler was attached to
`CompositionTarget.Rendering` once at startup and never removed. While any handler
is attached WPF keeps producing frames, so GunWall rendered at the monitor's
refresh rate — up to 240 frames a second on a 240 Hz display — for its entire
lifetime: minimised, hidden in the tray, on other tabs, and underneath fullscreen
games. The handler returned early when the dashboard was hidden, which saved its
own few lines and none of the frames.

It is now attached only while the graph is actually on screen, and re-evaluated on
every transition that can change that: switching tabs, minimising and restoring,
and hiding to or showing from the tray.

A background application drawing continuously while a game owns the GPU is the
kind of contention behind the two rendering faults classified in 0.99.128 and
0.99.145. That link is not proven; the continuous rendering is.

### Performance — panels are not rebuilt for a hidden window
The connection table, the application list, the traffic breakdown, the Settings
health card and the dashboard were rebuilt on every connection snapshot whenever
their **tab** was selected. A tab stays selected while the whole window is
minimised or in the tray — how GunWall spends most of its time — so with the
Connections or Firewall tab open, those tables were rebuilt indefinitely for a
window nobody could see.

Painting now runs only while the window is visible and not minimised, and the
visible panel is repainted the moment the window returns, so it never shows a
table that stopped updating while hidden. The repaint waits for the window to
finish loading: it is first shown before the profile is read, and an earlier
attempt would have recorded paint failures as session errors on every launch.

**Enforcement is unaffected.** P2P, domain, access-policy and tamper enforcement
run on every snapshot whether or not the window is visible; a check fails if any
of them is ever moved behind the on-screen guard.

### Performance — lists refill with one notification
Five lists were refilled by clearing them and adding rows one at a time, raising a
change notification per row: the traffic breakdown (fifty-two per snapshot while
that tab is open), the services list (one per Windows service, a few hundred), the
network scan results and the country rules. They are now built aside and swapped
in with a single notification — the same one clearing the list raised before, so
each list ends in exactly the state it reached before.

### Smoother — scrolling
All twelve virtualised lists scrolled a whole row per mouse-wheel notch. They now
scroll by pixel, with virtualisation kept. Five of them also created and destroyed
row containers while scrolling; all twelve now recycle them. No code reads or
writes state on row containers, so recycling changes nothing but the cost.

### Changed — the connection prompt's action row is square
**Block**, **Allow** and the details chevron were rounded at 4px, following the
radius the main window's buttons use. At 125% display scaling those corners still
read as rounded in the prompt, and the row is meant to read as boxes. All three
are square — squaring two buttons of one row would look like a mistake — and they
use a square focus ring, since the shared ring is rounded at 8px and drawn 3px
outside the control.

This is a deliberate difference from the main window's buttons, recorded in the
style and held by a check so it is not later "fixed" back as drift.

### Not changed — the prompt's shadow
The connection prompt's 30px shadow and the command palette's 60px shadow were
examined as candidates. Both are already drawn by an empty, non-interactive layer
behind the content, so they render once and are not recomputed when content
changes. `effect-layers` already enforces that for every XAML file.

### Added — checks `ui-idle-and-scrolling` and `prompt-corners`
`ui-idle-and-scrolling` asserts that the per-frame handler is attached in exactly
one place, is detached, and considers visibility, minimisation and the selected
tab; that tab switches, tray hide/show and minimise/restore are all observed; that
per-snapshot painting goes only through the on-screen guard while all four
enforcement calls stay outside it; that the repaint on return waits for load; that
no collection is refilled row by row; and that every virtualised list pixel-scrolls
and recycles.

`prompt-corners` asserts the three action styles are square, the two that set a
focus ring use the square one, `PromptPrimary` still inherits it, and the square
ring is square. It replaces the assertion inside `effect-layers` that held the
previous, rounded decision.

Nineteen defects were reintroduced individually across both checks and each
confirmed failing — including enforcement gated on visibility, and the repaint
running before load.

### Verified — framework members
`RangeObservableCollection<T>` calls `CheckReentrancy`, `OnPropertyChanged` and
`OnCollectionChanged`, inherited from `ObservableCollection<T>`. Their signatures
and the namespaces of `PropertyChangedEventArgs` and
`NotifyCollectionChangedEventArgs` were read from `dotnet/runtime` release/8.0
before being added to the suite's allow-lists.

Recorded as trap 2.40.

---

## [0.99.147] — 2026-09-26

*Developed and tested as `0.99.120`, deliberately below the published release so the
updater had something to find. The `version-not-lowered` check refused to let that
build pass as a release, and this entry is the same code at its real number.*

### Added — automatic update checking
**Settings → UPDATES**, alongside the existing *Check for updates* on the
dashboard.

- ☐ **Check for updates automatically** → **Daily / Weekly / Monthly**
- ☐ **Download updates when one is found** — disabled unless checking is on,
  because it has nothing to act on otherwise
- When the check last ran and what it found, including failures
- **Update now**, shown only when a release is waiting

**Off by default**, both settings. A firewall that contacts a server on a
schedule nobody chose is the behaviour GunWall exists to make visible, and its
own traffic gets no exemption. The interval is clamped on read as well as write,
so a hand-edited profile cannot produce a busy loop against someone else's
server.

**Nothing installs itself.** Downloading ahead is a convenience so *Update now*
does not then wait; running the installer is always a deliberate press. There is
no silent upgrade and no setting that produces one — asserted by a check that
fails if a second code path ever runs the pending installer.

**The checksum is verified again at install time**, against the release that is
current at that moment rather than the one published when the file was fetched. A
file that has sat in a folder for a month is not the file that was verified a
month ago, and it runs elevated. If it no longer matches, or is for a different
version, it is discarded and fetched again rather than run.

**Metered connections** skip the download and still perform the check: a release
listing is kilobytes, an installer is tens of megabytes of someone else's
allowance. *Update now* always works.

Pending installers are kept in `%ProgramData%\GunWall\updates`, not `%TEMP%` —
Windows clears temp, and "downloaded and ready" would quietly stop being true.

### Fixed — turning protection off could block every connection
With protection **off**, Chrome reported `ERR_NETWORK_ACCESS_DENIED`; turning it
back on restored everything. Reported on 0.99.146.

Cause: repair created orphans, and nothing removed them.

`RepairFiltering` rebuilt filtering by overwriting every id it installed, without
removing the filter the old id named. After a reboot that is harmless — the kernel
is empty. But the watchdog called it whenever filters were missing, and four were
**always** missing:

```
17:34:47  Startup: filtering restored, 380 filter(s) installed.
17:35:27  TAMPERING DETECTED: 4 of 384 missing. Re-applying.
17:35:27  Filtering re-applied: 380 filter(s) installed.
17:35:57  TAMPERING DETECTED: 4 of 384 missing. Re-applying.
...
18:38:43  Startup reconcile: 1140 filter(s) in the sublayer, 384 tracked
```

The four were a **Blocked** rule. Neither repair nor engaging protection ever
reinstalled Blocked rules, so after a reboot — filters have not survived one since
0.99.143 — their ids named nothing, permanently. Each repair installed 380
duplicates to fix four it could not fix, and forgot the 380 originals.

Those orphans included copies of the condition-less block-all. Protection OFF
removes only what the store names, so they survived it, and every connection was
denied until protection came back and fresh permits outranked them.

Four changes:

- **Repair snapshots, rebuilds, then removes.** The store's ids are captured before
  anything is reinstalled; whatever is no longer named afterwards is deleted. In
  that order, so enforcement never drops — briefly doubled, never empty.
- **Blocked rules are restored** by repair and by engaging protection, including
  directional blocks, which are recorded only in the rule's display name. An
  explicit block carries veto, so losing it on every OFF/ON cycle mattered even
  though the baseline still denied the app.
- **Protection OFF deletes one filter at a time, then sweeps.** It used
  `RemoveFilters`, which stops at the first failure — and `ClearAllFilterIds` then
  forgot the rest, leaving them installed. A background sweep now removes every
  filter in the sublayer the store does not name. It subtracts the tracked set and
  stops when protection is re-engaged, so it cannot touch a filter a later engage
  installs.
- **Service blocks re-applied at every launch** now remove what they replace; they
  had the same overwrite-and-forget defect on any restart that was not a reboot.

The protection-off sweep also now holds `_dataLock`, the one store walk left
outside it.

### Known limitation — some blocks are not restored after a restart
Since 0.99.143 a restart clears every filter, and at startup GunWall reinstalls the
baseline, itself, application rules — allowed **and** blocked — service blocks and
lockdown. Three kinds of block are not reinstalled:

- **system rules** (the presets in Settings)
- **per-application scope blocks** (for example, blocking an app's direct
  connections)
- **the address filters behind a curated blocklist**. The blocklist's hosts-file
  and DNS entries persist on their own; only the WFP half is lost

Each is only ever applied from its settings toggle, so after a restart it still
reads as enabled while nothing enforces it. Switching it off and on again restores
it. With the tamper watchdog on, the ids those filters left behind are also
reported missing, and repair runs every thirty seconds — no longer harmful, since
repair now removes what it replaces, but wasteful.

Blocks created per connection are **not** affected: country and ASN blocks,
domain blocks, access-policy blocks and P2P blocks are re-created by the traffic
that triggers them, as they always were.

Not fixed here. `SetSystemRule` returns early when a rule is already recorded as
on, so re-running it after a restart installs nothing; `SetBlocklistEnabled` is
entangled with DNS provider selection and the hosts file. Each needs a restore
written for its own semantics and tested with that feature switched on.

### Added — copying from Network scan
Right-click a device: **Copy IP address**, **Copy MAC address**, **Copy vendor**,
**Copy host name**, **Copy row**, **Copy all devices**, and **Edit note...**. `Ctrl+C`
copies the selected rows.

Rows are tab-separated, so a paste into a spreadsheet lands one field per cell;
*Copy all devices* includes a header row. Several rows can be selected and are
copied in the order the list shows them — `ListView` returns selections in click
order, so a range chosen bottom-up would otherwise paste upside down. Empty fields
are skipped when copying a single column, so a device with no vendor match does
not leave a blank line in a list of vendors.

### Added — checks `no-orphaning-rebuilds` and `device-copy`
`no-orphaning-rebuilds` asserts repair snapshots, rebuilds and removes in that
order; that repair and engage restore Blocked rules and never block GunWall itself;
that disengage deletes individually, under the lock, and sweeps; that the sweep
subtracts the tracked set and yields to a re-engage; and that the per-launch service
re-apply removes what it replaces. Eleven defects reintroduced, eleven caught.

`device-copy` asserts the menu and keyboard hook, list order, the empty-text guard,
and that the note editor — reached from the menu with a null mouse argument — still
never reads it. Five defects reintroduced, five caught.

Recorded as trap 2.39.

### Fixed — eleven defects found by audit before this build was tested
The first implementation passed every check written for it. A line-by-line audit
then found these, all fixed, each now pinned by an assertion:

- **Every check deleted the installer the previous check downloaded.** An empty
  path was recorded for a release already on disk, and changing the recorded path
  deletes the old file — so with a daily interval the same ~55 MB installer was
  fetched again every day.
- **A failed check erased what was known.** Offline, or rate-limited by GitHub,
  it cleared the pending update and deleted the verified installer. A failed check
  now records the failure and changes nothing else. *Update now* did the same, and
  now reports that it could not verify and runs nothing.
- **Painting the card switched off startup event suppression.** `OnLoaded`
  suppresses change handlers while it copies the profile into the settings
  controls; the card's refresh ended by forcing that flag to false, so ten handlers
  fired during every launch. It now restores the previous value.
- **After installing an update, the new version offered to install itself.** The
  profile survives upgrades, so the pending record did too: yellow tray, *Update
  now* offering what was already running — permanently, with checking off. Startup
  now clears any pending version that is not newer than the running build, and
  sweeps leftover installers from the updates folder.
- **Update now left GunWall running for the installer to kill.** It now exits
  cleanly, the same hand-off the dashboard updater uses.
- **Nothing stopped two checks or downloads running together.** The hourly loop,
  *Check now*, *Update now* and the download toggle are now serialised.
- **The installer was hashed, closed, then launched by path.** That leaves a gap in
  which the file could be replaced before an elevated run. It is now hashed and
  launched through one handle that denies writers.
- **A failed check pushed the next one a whole interval away.** On Monthly, one
  bad hour meant a month without a check. The timestamp now advances only on
  success; a failure is retried on the next hourly tick.
- **Switching the download option on did nothing** until the next scheduled check,
  up to a month away. It now fetches a release that is already waiting.
- **Check now downloaded over metered connections.** Only *Update now* does — it is
  the one control that means "download".
- **The two update paths disagreed.** A release found by the dashboard's *Check for
  updates* now turns the tray yellow and appears on the card.
- **The tray tooltip embedded an unbounded version string** from a hand-typed
  GitHub tag. It is now shortened and length-capped.

### Changed — the dashboard updater no longer asks about the firewall mid-install
It called `ExitFromTray`, which — with protection on — asks whether to turn the
firewall off, and put that question on screen alongside the installer's own
prompt. During an upgrade there is one right answer: keep filtering, because the
new version picks the filters up at startup. Both update paths now exit with
protection kept on, asking nothing.

### Added — check `suppression-flag`
Finds every method called inside `OnLoaded`'s suppression block and fails if any of
them forces `_suppressModeEvent` to false. Applies to anything added later, not
only the updates card.

### Note — three faults in this build's own checks
Found by falsification, each a pattern this project has recorded before:

- the failed-check assertion tested that nothing came *before* the failure branch,
  and passed with the defect placed *inside* it
- the handle assertion looked for `FileShare.Read`, which `FileShare.ReadWrite`
  contains — the neighbourhood match
- the elevated-launch scan read comment-and-string-stripped text, in which
  `Verb = "runas"` becomes `Verb = ""`, so it found no launches and could never
  fail — trap 2.30. It now also fails if it finds **none**, so it cannot go inert
  unnoticed

Fifteen defects were reintroduced individually across both checks and each
confirmed failing.

### Added — the tray icon shows a waiting update
The dot gains a third state, yellow, when a release is available.

**Red always wins.** Yellow means "there is a newer version"; red means "you are
not protected right now". An update notice must never be the reason someone stops
seeing that the firewall is off, so yellow only appears while protection is
actually active. The tooltip names both states. A check asserts the order rather
than merely the presence of the branches — the first version of that assertion
passed with the priority reversed.

### Added — checks `update-checking` and `version-not-lowered`
`update-checking` asserts both settings default to off, the interval is clamped,
the schedule honours it, metered connections skip the download, the installer is
re-verified before it runs, only one code path can run it, and protection
outranks the update notice in the tray. Eight defects were reintroduced
individually and the check confirmed failing on each.

`version-not-lowered` compares the build version against the newest changelog
entry and fails unless `TEST-BUILD-DO-NOT-RELEASE` is present — and fails the
other way if the marker outlives the lowered version. Both directions were
falsified.

---

## [0.99.146] — 2026-09-20

### Fixed — filtering was not restored after a restart
**GunWall could read *Protected* while enforcing nothing.** Introduced by 0.99.143
and hidden until now.

Filters stopped being persistent in 0.99.143 so that an orphaned
block-everything filter could never brick a machine — a restart always clears it.
That was the right call and only half the work. Nothing put the filtering back
after the restart that cleared it.

Nothing deliberate, at least. The **tamper watchdog** did it by accident, because
filters missing from the kernel look exactly like filters someone removed. It
fired **1,172 times in seven days** doing so, which read as a defect in the
watchdog and was in fact the only thing holding the product together.

`TamperWatchEnabled` is a preference in Settings. Switched off for a day, the
restore stopped with it:

```
2026-09-19 18:07:35  Filter integrity watch disabled
2026-09-19 19:05:20  Reconcile input: live=4  walked=348  ruleFilterIdsInStore=336
2026-09-20 11:55:30  watch=False, expected=360, missing=187  (187 of 360 MISSING)
```

`live=4` is the self-permit, created seconds earlier by that launch. Every other
filter was gone, the window read Protected, and 187 were still absent eighteen
hours later.

`RestoreFilteringIfLost()` now runs at startup, after the orphan reconcile and
before the dead-rule prune. It checks what is actually in the kernel, and
reinstalls from the saved rules when filters are missing. It does nothing when
protection was off, and nothing when the filters are intact.

It is **not** gated on `TamperWatchEnabled`, and a check enforces that.
Restoring your own filtering after a restart is not tamper detection, and it was
being treated as optional. `RepairFiltering` already did the work correctly and
leaves `KnownApps` alone, so approved applications are not re-prompted.

### Added — check `startup-restores-filtering`
Asserts the restore exists, verifies the kernel before acting, respects
`StrictMode`, reinstalls, runs from startup after the reconcile, and is not
guarded by the tamper preference at either end. Six defects were reintroduced
individually and the check confirmed failing on each.

Recorded as trap 2.38.

---

## [0.99.145] — 2026-09-13

### Fixed — changing a monitor's refresh rate raised an error dialog
Switching from 240 Hz to 144 Hz inside a fullscreen game produced:

> **An unexpected error occurred:** UCEERR_RENDERTHREADFAILURE (0x88980406)

A refresh-rate change is a display-mode change. WPF answers the resulting window
message through `HwndTarget.UpdateWindowPos`, pushes the new geometry to the
compositor with `DUCE.Channel.SyncFlush`, and the compositor is no longer there.

Nothing about filtering is involved — the filters are in the kernel and kept
enforcing throughout. This is the window's ability to draw, and the reader can do
nothing about it. The dialog appeared over a fullscreen game, which is the same
harm trap 2.24 was written about.

It is now counted as a benign fault and raises no dialog. Matched on three
conditions like its predecessor: the exception type, the HRESULT, and a
`System.Windows.Media` frame — present in every captured stack
(`DUCE.Channel.SyncFlush` and `MediaContext.CompleteRender` both live under it)
while the outer frames vary, exactly as they did for the DWM fault.

**Unlike the DWM fault, this one can leave a window that will not redraw**, so
suppression alone would not be honest. A line naming the remedy is written to the
diagnostics log: close GunWall from the tray and reopen it, which rebuilds the
render target. Filtering is unaffected while it is down. A check asserts that line
is present.

*Observed three times in one session: twice from the mode change and once during
shutdown at `MediaContext.Dispose`. Only the dispatcher handler shows a dialog;
the AppDomain handler already logged without one.*

### Changed — check `dwm-fault`
Extended to cover the render-thread classifier: type, HRESULT by value, the WPF
rendering frame, that the handler calls it before the dialog, that the fault is
counted, and that the remedy is logged. Six defects were reintroduced individually
and the check confirmed failing on each.

Recorded as trap 2.37.

---

## [0.99.144] — 2026-09-12

### Fixed — *Remove all GunWall filtering* now finishes the job
The button swept the sublayer once. One pass is not enough, and 0.99.143's
command-line purge proved it on hardware:

```
pass 1: 200 filter(s) found.   -> all removed
pass 2: 4 filter(s) found.     -> 2829840-2829843, removed
passes=2  removed=204  failed=0
Sublayer removed. The machine is back to Windows defaults.
Verified: zero filters remain in GunWall's sublayer.
```

The four filters in pass 2 were invisible to pass 1 and perfectly visible to
pass 2, because `FindAllSublayerFilterIds` parses `netsh wfp show filters` and
that output returns a different partial set on each call. Those four were the
condition-less block-all filters that left a machine with no network whenever
protection was turned off.

The loop now lives in `FirewallManager.PurgeSublayer`, shared by the button and
by `--purge-sublayer`. The command line having a stronger sweep than the button is
exactly the gap that caused this, so there is one implementation and a check that
both use it.

### Changed — the reset reports what it actually did
The old message said *"Some filters in GunWall's sublayer were not created by this
installation … They are inactive without rules behind them."* That was wrong.
Four of them were an unconditional `FWP_ACTION_BLOCK`, and they were the reason
the machine had no network.

It now reports the real outcome — passes, filters removed, how many would not
delete, how many remain — and when the sublayer cannot be removed it says to
restart, which from 0.99.143 is a guaranteed way back because filters are no
longer persistent.

### Added — `FirewallManager.PurgeSublayer` and `LastPurge`
`PurgeSublayer` re-enumerates between passes, stops when a pass removes nothing
rather than spinning, and is bounded at twelve passes. `LastPurge` carries the
result so the interface can report it instead of guessing.

### Changed — checks `reset-path` and `filters-not-permanent`
`reset-path` now requires the reset to call `PurgeSublayer()` rather than merely
mentioning `FindAllSublayerFilterIds`. `filters-not-permanent` follows the loop to
its new home and asserts the command line calls the shared method.

The second of those first tested `"PurgeSublayer(" not in body` — satisfied by
`RunPurgeSublayer()`'s own name, so it could never fail. Caught by falsification;
it now matches the call. That is the neighbourhood match again.

Four defects were reintroduced individually and the checks confirmed failing on
each.

---

## [0.99.143] — 2026-09-12

### Fixed — a forgotten filter could leave a machine with no network, permanently
Three properties combined into a failure with no way out:

- filters were added with `FWPM_FILTER_FLAG_PERSISTENT`, so a reboot did not
  clear them
- the condition-less default-deny block also carried
  `FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT`, so nothing on the system could override
  a filter that matches **everything**
- if its id was not in the profile, GunWall could not delete it either

All three held. Four `GunWall Block Default` filters sat in the sublayer with ids
`2834208`–`2834211` against a tracked set of `3021691`–`3021698`. With protection
**on**, the app permits at weight `0x0B` outrank the block at `0x08` and traffic
flows; with protection **off** the permits are removed and those four are all that
remains. Every connection blocked, unoverridable, surviving reboots.

Removal could not be the safety net, because removal needs the ids.
`FindAllSublayerFilterIds` parses `netsh wfp show filters`, and that output listed
**4** filters at a moment the kernel confirmed **144 of 144** present — and
returned a different partial set on consecutive runs. An enumeration that sees 3%
of its own filters cannot be the only thing between a user and a dead network.

**Filters are no longer persistent.** A reboot now clears everything GunWall
installed, whether or not GunWall can still name it. `ROADMAP.md` requires exactly
that recovery path before boot-time filtering exists; the flag was shipping
boot-time filtering without it.

**The block-all no longer claims the action right.** Veto is kept on conditioned
blocks — a block the user asked for should not be overridable by another product's
permit — and refused on the filter that matches everything. It never needed it:
GunWall's own permits outrank it by weight inside the sublayer, and a block in any
sublayer already beats permits elsewhere. Veto only widened the blast radius.

All twelve filter-creation sites now read one named constant, `FilterFlags`, so
persistence cannot come back at a single site.

### Changed — `--purge-sublayer` re-enumerates
One pass was not enough: two consecutive purges saw ~190 filters and then 4
completely different ones, every delete returning success both times. It now
sweeps, re-enumerates and sweeps again until a pass finds nothing or stops making
progress, bounded at twelve passes.

### Changed — README
The project status said *"Filters are persistent. Closing GunWall, a crash or a
reboot does not stop them enforcing — that is what a firewall must do."* That is
no longer true and the trade is now stated plainly, including that nothing is
enforced between a restart and GunWall starting.

### Added — check `filters-not-permanent`
Asserts `FilterFlags` is zero, that no site sets persistence directly, that the
block-all does not carry veto, that conditioned blocks **do**, and that the purge
re-enumerates with a no-progress exit. Seven defects were reintroduced
individually and the check confirmed failing on each.

Recorded as trap 2.36.

### Still open
Enumeration is the remaining defect. `FwpmFilterEnum0` is the correct fix and
`CHANGELOG.md` above records why it was avoided — `FWPM_FILTER0` has a union and
nested blobs whose layout must be right first time on a machine this code cannot
run on, which is trap 2.5. That blocker is now removable: the layout can be read
from `microsoft/win32metadata` rather than authored from memory, as the
`INetworkCostManager` GUIDs were. It is deliberately not in this release, and
`reset-path` still forbids declaring it until then.

---

## [0.99.142] — 2026-09-12

### Added — `--purge-sublayer`, a recovery command for a machine left filtering
Removes **every** filter in GunWall's sublayer, tracked or not, and prints the
result of each delete individually.

`--unblock` already removes tracked filters and orphans found by enumeration, but
`RemoveFilters` throws on the first real failure — so a sweep of several orphans
reports one exception and says nothing about the rest. On 2026-09-12 that produced:

```
Reset: 4 orphaned filter(s) found in the sublayer that this installation
       had no id for - removing.
Reset: sublayer still in use after clearing orphans.
```

Four filters named `GunWall Block Default` — no conditions, so matching all
traffic, `FWP_ACTION_BLOCK`, weight 8, flagged `PERSISTENT` and
`CLEAR_ACTION_RIGHT` — remained in the kernel with ids the profile no longer knew
(`2834208`–`2834211`, against a tracked set of `3021691`–`3021698`).

With protection **on** the app permits at weight `0x0B` outrank them, so traffic
flows. With protection **off** the permits are removed and those four are all that
is left: every connection blocked, with veto so nothing else can override it, and
persistent so a reboot does not clear it.

No record existed of what any individual delete returned, which was the one fact
needed. This command captures it:

```
GunWall.exe --purge-sublayer
```

`WfpEngine.TryDeleteFilter` and `TryDeleteSublayer` return their result codes
rather than throwing, so one failure no longer hides the others. Every code is
written to the console and the diagnostics log.

### Note — unresolved
The reason the deletes reported success while the filters remained is not yet
established. Enumeration is confirmed correct — replaying
`FindAllSublayerFilterIds`' logic against the captured dump returns exactly those
four ids. The persistent-store interaction is the open question.

Three design changes are proposed and **not** made, because the second changes the
security model and is the maintainer's decision:

- register a WFP provider GUID and stamp every filter with it, so removal is
  complete by construction rather than dependent on remembered ids
- drop `PERSISTENT` from the baseline block, so a reboot always clears an orphan.
  `ROADMAP.md` lists boot-time filters as unbuilt and gated on Safe Mode
  recovery; the flag ships that behaviour today without the recovery path
- drop `CLEAR_ACTION_RIGHT` from the block-all only, keeping it on per-app blocks
  where the user asked for the block

---

## [0.99.141] — 2026-09-11

### Fixed — GunWall reported itself as blocked while it was working
The Applications list showed **GunWall** with status `Blocked` and a **Block**
button beside it, on a machine where its own connections were being permitted.

`EffectiveStatus` returns Blocked for any path that has no Allow rule while strict
mode is on. GunWall is permitted by `EnsureSelfConnectivity` through
`SelfFilterIds` — not by an entry in `Rules` — so the default-deny branch answered
for it.

Nothing was actually denied. But a firewall that misreports its own state is worse
than one that misreports an application's, because that display is what the reader
uses to judge everything else. It sent a real report chasing a self-block that was
not happening.

### Fixed — GunWall could be told to block itself
`BlockApp` would have installed block filters for the same path the self-permit
permits. Which of them wins is a question about WFP filter weights rather than
about what the user meant, and the consequence is a firewall that cannot fetch its
own updates, verify a hash or refresh a blocklist — with no way to undo it from
inside an application that is now offline.

It now refuses and logs why, pointing at *Settings → Remove all GunWall filtering*
for anyone who genuinely wants enforcement stopped.

### Added — check `own-executable`
Asserts the identity test exists, that `EffectiveStatus` consults it **before** the
strict-mode default-deny, that `BlockApp` refuses before installing anything, and
that the refusal is logged. Five defects were reintroduced individually and the
check confirmed failing on each.

Recorded as trap 2.35.

### Verified on hardware — 0.99.139 and 0.99.140
- The self-permit is restored when protection is re-engaged:
  `Protection ON` at 19:58:54 is followed by `Self-permit re-asserted` in the same
  second, after an OFF that removed 276 filters.
- The profile survives across sessions and days. Seven consecutive reads show it
  growing — 14,353 bytes and 27 rules through to 32,991 bytes and 66 rules — with
  `StrictMode=True` preserved and the selected theme retained.
- Every reconcile since reads `walked == live` exactly and reports all accounted
  for. Nothing removed.
- The metered skip works:
  `Database refresh (GeoIP): skipped - this connection is metered.`
- A GeoIP download interrupted mid-transfer left the existing database intact.

---

## [0.99.140] — 2026-09-10

### Fixed — every launch destroyed the profile before reading it
This is the cause of the rules, the theme and the protection state resetting on
restart. It has been present since 0.99.134.

`MainWindow.xaml` carried this:

```xml
<ComboBoxItem Content="Daily" Tag="24" IsSelected="True" />
```

WPF raises `SelectionChanged` for a preselected item during
`InitializeComponent()` — in the constructor, before `OnLoaded` reads the store.
`DbInterval_Changed` calls `SetDbRefreshHours`, every setter ends in a save, and
`_data` was still a default `StoreData`.

So each launch wrote an empty profile over the real one and then read the empty
one back. Rules gone, theme back to dark, protection off, every application asking
for approval again. The exit dialog was never involved; answering "No" was
correct and made no difference.

The instrumentation added in 0.99.137 identified it in a single run:

```
Profile read from C:\ProgramData\GunWall\rules.json | exists=True size=1997
  modifiedUtc=2026-09-09 22:04:17Z | rules=0 ruleFilterIds=0 self=0 StrictMode=False
```

A file that exists, holds 2 KB, and was modified in the same second it was read is
neither a corrupt profile nor a wrong path. It is a profile this process
overwrote moments earlier.

Two fixes:

- **Every save now goes through `SaveStore()`**, which refuses and logs while the
  profile has not been read. Ninety-eight call sites redirected; exactly one
  direct write remains, inside the guard.
- **Three XAML controls no longer preset their state** while carrying a change
  handler that can save: `DbIntervalCombo`'s item, `DnsObserveCheck` and
  `DnsCloakCheck`. All three are set from the store after it loads.

The XAML fix alone would have fixed one control. The guard makes the class
incapable of the mistake, which matters because there are ninety-odd setters and
any of them can be reached from a designer-raised event.

### Added — check `no-save-before-load`
Asserts the guard exists, tests `_settingsLoaded`, logs unconditionally, that no
setter bypasses it, and that no control presets state into a handler that can
save.

The first draft matched only presets and handlers on the **same** element — which
misses this exact defect, because `IsSelected` is on the `ComboBoxItem` while
`SelectionChanged` is on the parent `ComboBox`. Restoring the original XAML did
not fail the check. Both shapes are now tested, and the check only flags handlers
that actually reach a setter, so `IntervalCombo` — which only marks settings dirty
— is correctly ignored.

Six defects were reintroduced individually and the check confirmed failing on
each. Recorded as trap 2.34.

---

## [0.99.139] — 2026-09-09

### Fixed — GunWall could be blocked by its own baseline
Turning protection **off** sweeps every tracked filter id, `SelfFilterIds`
included, and `ClearAllFilterIds` then forgets they existed. That is correct —
off means nothing is enforced.

Turning it back **on** rebuilt the baseline, the permits for allowed rules and the
core Windows apps, and stopped. GunWall's own permit was never re-created. After a
single off/on cycle, GunWall was denied by its own baseline until the next
restart, when the window's Loaded handler ran `EnsureSelfConnectivity` again.

It surfaced as the first-run database download failing on a clean install: the
firewall correctly denied an unapproved application, and the unapproved
application was GunWall.

Update checks and VirusTotal lookups were failing the same way for the same
window. Both are best-effort by design, so a denied connection is indistinguishable
from an offline machine and neither had anything to report.

`SetStrictMode(true)` now restores the permit. `EnsureSelfConnectivity` is
idempotent, so it costs nothing when the permit is already present.

### Changed — the first-run offer says what it is about to do
The dialog now states that GunWall will permit its own executable to reach the
network, and that nothing else is permitted. The permit is asserted **after** the
user answers Yes and before the first request — on a clean install this offer is
the first thing that touches the network.

Permitting an executable is the user's decision. A firewall making that decision
silently for itself is the one exception nobody agreed to, so it is now asked for
rather than assumed.

### Added — check `self-permit-survives`
Asserts the permit is restored when protection engages, that the first-run
download asserts it before its first request, that it happens **after** the
dialog rather than before, and that the dialog discloses it. Four defects were
reintroduced individually and the check confirmed failing on each.

Recorded as trap 2.33.

---

## [0.99.138] — 2026-09-09

### Fixed — 0.99.137 did not compile
`PruneDeadRules` declared `List<AppRule>`. The element type of `StoreData.Rules`
is `FirewallRule`; `AppRule` does not exist. Introduced in 0.99.136 and shipped
twice before the build machine reported CS0246.

The verification before packaging was `"AppRule" in source`, which returned true
because `AppRuleCount` and `GetAppRules()` exist. A substring is not a symbol.
This is the same neighbourhood match that has now accounted for more defects here
than any other single cause, and the second build broken this way in three
releases after `Stream` without `using System.IO;`.

### Added — check `type-names`
Collects every type declared in the tree — including `record struct`, which the
first draft of the scan missed — and asserts that every type used in a
construction or generic position resolves to one of those or to an explicit list
of framework types already in use.

The framework list is closed on purpose. Adding a genuinely new one is a
deliberate line in the check; the failure being prevented is a name nobody
verified.

Four defects were reintroduced individually — the original `List<AppRule>`, a
`new` on a missing type, a misspelled generic argument and an unknown
`IEnumerable<>` argument — and the check confirmed failing on each.

*The NU1900 warnings in the same build are NuGet being unreachable from the build
machine and are unrelated.*

---

## [0.99.137] — 2026-09-09

### Added — the profile read and the reconcile input are now recorded
Three separate diagnoses of "the rules disappeared on restart" have been made
without knowing whether the profile was read, **which file** was read, or what was
in it. Every one of them was a guess, and two were wrong.

Two lines are now written at startup:

```
Profile read from <path> | exists=? size=? modifiedUtc=? |
  rules=? ruleFilterIds=? strict=? self=? StrictMode=?

Reconcile input: live=? walked=? rules=? ruleFilterIdsInStore=?
  self=? strict=?
```

The first says which file was opened and what came out of it. `RuleStore.Load()`
returns defaults silently when the file does not exist, so a build resolving a
different profile folder — a portable copy beside its executable, for instance —
was indistinguishable from a corrupt profile and from a broken walk.

The second separates two failures that have looked identical in every report so
far: `walked` far below `ruleFilterIdsInStore` means the reflective walk is at
fault, while both being zero means the store itself is empty.

`RuleStore.FilePath` is exposed for the first line.

*Diagnostic only. No behaviour changes.*

---

## [0.99.136] — 2026-09-09

### Fixed — the startup reconcile raced the self-permit and lost the rules
This is the cause of the rules disappearing on restart. It is a data race, which
is why it came and went: the same machine logged `all accounted for` twice and
`4 tracked` three times over two days on builds that differed in nothing relevant.

`MainWindow.OnLoaded` starts the reconcile on a background thread:

```csharp
_ = Task.Run(() => { _firewall.ReconcileOrphanFilters(); ... });
_firewall.EnsureSelfConnectivity();   // UI thread, at the same moment
```

`ReconcileOrphanFilters` walks the entire store reflectively to learn which
filters this installation owns. `EnsureSelfConnectivity` clears and replaces
`SelfFilterIds` on the other thread. The walk enumerated a collection that was
being mutated and threw *"collection was modified"* — and `CollectFilterIds`
caught it per property with a bare `catch { }`.

So an entire subtree of rules was abandoned mid-walk, silently. The reconcile
received four tracked ids instead of a hundred, concluded the rest were orphans,
and deleted them. The rules were then rebuilt from nothing and every application
asked for approval again.

Three fixes:

- A single lock now guards the store. The reflective walk, the self-permit
  rewrite and the dead-rule prune all take it.
- `CollectFilterIds` no longer swallows. A property holding no filter ids does not
  throw; one being mutated on another thread does, and the difference matters. It
  now logs which property failed and raises, so a partial walk cannot be mistaken
  for a complete one.
- The reconcile's outer handler already logs and removes nothing on any exception,
  so a failed walk now aborts safely rather than deleting.

`PruneDeadRules` was gated for the same reason: it enumerates and mutates rules on
the startup thread while the UI thread can be adding approvals from a prompt.

*The 0.99.135 guard did its job — that build logged "nothing tracked beyond
GunWall's own 4 self-permit filter(s) - declining to act" and removed nothing. It
prevented the damage without addressing the cause. This is the cause.*

### Added — check `store-race`
Asserts the lock exists, that the walk, the self-permit and the prune all take it,
and that the walk propagates a failure rather than returning a partial set. Five
defects were reintroduced individually and the check confirmed failing on each.

Recorded as trap 2.31.

---

## [0.99.135] — 2026-09-08

### Fixed — the startup reconcile could delete a working filter set
On a machine running 0.99.134, the startup reconcile read **4 tracked** filters
against **320 live**, removed 316 of them, and left the machine with 22
application rules where it had had 73, with protection off.

```
17:36  0.99.133 -> 292 filter(s) in the sublayer, all accounted for   (73 apps)
18:25  0.99.133 -> 304 filter(s) in the sublayer, all accounted for   (73 apps)
21:34  0.99.134 -> 320 in the sublayer, 4 tracked - removing 316      (22 apps)
```

A guard for exactly this has existed since 0.99.92, when an earlier reconcile ran
against an empty store and disarmed a protected machine:

```csharp
if (tracked.Count == 0)   // knowing nothing is not knowing everything is an orphan
```

**It could not fire.** `EnsureSelfConnectivity()` writes four self-permit filter
ids to the store *before* the reconcile runs, so a store that has lost everything
still presents as `4 tracked`, never `0`. The guard has been unreachable since the
self-permit was moved ahead of it, and nothing noticed because the condition it
protects against is rare.

The test is now whether anything is tracked **beyond GunWall's own self-permit
ids**. Those are not knowledge about the machine; they were created two hundred
milliseconds earlier by this process.

### Fixed — a profile that cannot be read now says so
`RuleStore.Load()` caught every exception and returned defaults with no log line.
The next `Save()` then overwrote a file that may have been recoverable, and the
only symptom was a machine that had forgotten every rule.

It now records what failed and why, and copies the original to
`rules.json.unreadable-<timestamp>` before returning defaults, so the data can be
recovered. The message states plainly that GunWall has started with no rules and
that protection will be off.

*This does not establish why the profile read as empty on 2026-09-08 — nothing was
logged at the time, which is the defect being fixed. It ensures the next occurrence
is diagnosable rather than silent, and the reconcile fix above means it can no
longer cost anyone their filters either way.*

### Changed — checks `reset-path` and `silent-failure`
`reset-path` asserted the literal `tracked.Count == 0`, so it certified a guard
that could not fire. It now asserts the self-permit ids are excluded. Four
mutations, including restoring the exact original condition.

`silent-failure` gained three assertions covering `RuleStore.Load`: the exception
is captured, the failure is logged as a live statement, and the unreadable profile
is preserved. A first draft tested only for the identifier `DiagnosticLog` and
passed on `if (false) DiagnosticLog.Log(...)`.

Seven defects were reintroduced individually and the checks confirmed failing on
each.

---

## [0.99.134] — 2026-09-07

### Added — automatic database refresh
**Settings → ADDITIONAL DATA** now holds both optional databases in one place,
alongside the buttons that remain on Traffic and Network scan.

- **GeoIP database** and **Vendor database**, each with when it was last updated
  and a **Download now** button
- **Keep these up to date automatically** — **off by default**
- **Check every** 6 hours, 12 hours or Daily
- The outcome of the last refresh for each database, including failures

Turning the switch on fetches anything missing immediately. Waiting up to a day to
act on a switch that was just pressed reads as the switch not working.

### Added — metered connections are skipped
The **schedule** does not refresh over a metered link. A refresh the user pressed
always runs — they can see what they asked for and may spend their own data.

Detection goes through `INetworkCostManager`. The CLSID, the interface IID and the
`NLM_CONNECTION_COST` flags were read from `netlistmgr.h` in
`microsoft/win32metadata`, not recalled. `GetCost` is the first method after
`IUnknown`, which is why declaring only that one is safe.

It **fails open**: where the cost cannot be determined, the refresh proceeds.
Failing closed would stop refreshing forever on any machine where that API
misbehaves, which is far harder to notice than one unwanted download.

### Added — a first-run offer, asked once
On a genuinely fresh install with neither database present, GunWall offers to
download them. Never after an upgrade: the installer writes an upgrade marker when
it finds an existing installation, and the application consumes and deletes it.

Completion is recorded **before** the question is shown, so being closed
mid-prompt does not cause it to be asked again.

### Note — this feature was not in 0.99.132 or 0.99.133
It was present in the working copy but absent from both packages, and the
discrepancy is not accounted for. It has never been in a build anyone has run, so
it should be treated as new code on its first install.

### Changed — check `db-refresh` strengthened
The existing check passed with metered detection failing closed, with the mask
narrowed so roaming and over-limit connections read as unmetered, and with the
CLSID altered by a digit — a wrong GUID does not fail loudly; the meter simply
reads as unknown and metered links stop being skipped.

It now asserts the GUIDs against `netlistmgr.h`, that `IsMetered` fails open, and
that each cost flag is both declared with the right value and used in the mask.
Twelve defects were reintroduced individually and the check confirmed failing on
each.

---

## [0.99.133] — 2026-09-06

### Fixed — 0.99.132 did not compile
`AtomicFile.cs` used `Stream` without `using System.IO;`, and the build failed
with CS0246. `ImplicitUsings` is enabled but does not supply `System.IO` in this
project — every other file that touches IO declares it — and the new file was
written on the assumption that it did, rather than on the convention visible in
every neighbouring file.

The whole tree was searched for the same defect. Only `AtomicFile.cs` was
affected; a second candidate was `(string Name, string Path)` in
`ProcessService.cs`, a tuple element name rather than `System.IO.Path`.

### Added — check `usings-declared`
For a set of common BCL types, asserts the declaring file also declares the
namespace. Matching is narrow — static access, construction, generic argument or
array — so tuple element names are not mistaken for type uses, and a
fully-qualified use needs no `using`.

This cannot prove a program compiles, but it proves the thing that broke here.

### Fixed — several checks were reading mangled source
Checks removed comments and string literals with two regex passes. Neither order
works. Comments first treats the `//` inside
`"https://standards-oui.ieee.org/..."` as a comment, eats the closing quote, and
mis-pairs every literal after it — **half of `OuiService.cs` was deleted before
matching**, silently. Strings first has the mirror problem, where a quote inside a
comment opens a literal that never closes.

Replaced with `strip_cs`, a single pass that tracks which construct is open and
handles verbatim, interpolated and character literals. It preserves line
structure, and preserves interpolation holes because `$"{File.Exists(p)}"` is a
real use of a real type.

Seven checks used the old approach and now use `strip_cs`.

### Fixed — a check that could never match
`font-pack-uri` stripped line comments before searching for
`new FontFamily("pack://`. That cut `pack://application:,,,` down to `pack:`, so
the pattern could not match any input. It now strips comments while **keeping**
string literals, because the text it searches for lives inside one.

Sixth check in this project shown to be incapable of failing.

### Note — two faults in the new stripper, both caught before release
Preserving interpolation holes leaked format specifiers: `$"0x{code:X8}"`
presented `X8` as a symbol, and `local-call` reported an undeclared function in
`WfpEngine.cs`. The expression now ends at the first `,` or `:` outside
parentheses, which is where C# ends it.

Adjacent holes then concatenated: `$"0x{ErrorCode:X8}{(ErrorCode == 0 ? a : b)}"`
produced `ErrorCode(ErrorCode`, read as a call. A space did not fix it — `Foo (x)`
is a legal call — so holes are terminated with a semicolon. Nested literals inside
a hole are skipped rather than copied.

Both were reported by the suite on its own source. Recorded as trap 2.30.

---

## [0.99.132] — 2026-09-06

### Fixed — a failed database download could destroy a working database
Both the GeoIP and MAC vendor downloads wrote straight to the live file. GeoIP
opened its destination with `File.Create`, which **truncates before the first byte
arrives** — so a connection dropped partway left a partial country table where a
working one had been, and it loaded without complaint.

Downloads now write a temporary sibling, validate it, and move it over the
destination only on success. The existing file is untouched on every failure path,
and the partial file is removed rather than left to accumulate.

### Fixed — the GeoIP download was not pinned
`GeoIpService` fetched its URL with no host check and followed redirects without
examining who answered. The updater and the IEEE registry download have both done
this since they were written; the GeoIP path never did, and that file is read back
as authority for which country an address belongs to.

Pinned to `iptoasn.com`, checked before the request and again on whatever answered.

### Added — downloads are validated before they are trusted
A captive portal answering `200` with an HTML login page is a successful download
by every measure except the one that matters. Both downloads now reject a file
that is implausibly small or whose first line is not in the expected format, and
the existing database is kept.

### Fixed — a partial vendor refresh replaced a complete one
The three IEEE registries share a single file, so writing whatever was reachable
silently discarded the two that were not — a refresh reaching only MA-L turned a
full vendor table into a third of one and reported success. A partial result now
never replaces a complete file. On a first download, where there is nothing to
protect, a partial result is still written with the missing registries named.

### Changed — both downloads are async and cancellable
`GeoIpService.DownloadDatabaseAsync` / `DownloadDatabaseV6Async` added, with the
synchronous names kept as wrappers so existing callers are unchanged.
`OuiService.DownloadAsync` takes a `CancellationToken`. This is the shape the
scheduled refresh needs.

*Groundwork. Nothing about when these run has changed — they still only happen
when asked. The write has to be safe before it can be put on a timer, which is why
this ships ahead of the refresh itself.*

### Added — check `db-download-safety`
Asserts neither service opens the destination for writing, that both replace
through `AtomicFile`, that `AtomicFile` writes a temp sibling, validates, moves
with overwrite and deletes the partial file on failure, that GeoIP compares the
host both before the request and after redirects, that both validate content, and
that a partial vendor result cannot replace a complete file.

Eleven defects were reintroduced individually and the check confirmed failing on
each. One of those runs found a fault in the check itself: the host-pinning
assertion counted occurrences of `DatabaseHost`, which still appeared in both
error messages and the redirect test after the pre-request comparison was gutted,
so the check passed. It now asserts the two comparisons. That is the recurring
neighbourhood match, trap 2.27.

Recorded as trap 2.29.

---

## [0.99.131] — 2026-09-06

### Fixed — uninstalling with GunWall open left the kernel filtered
The uninstaller removed GunWall's filters, and the still-running GunWall put them
back. The uninstall then completed, leaving filters enforcing in the Windows
kernel with nothing installed that could remove them.

Observed directly:

```
18:25:38.378  Reset: complete - sublayer removed; rules and settings kept.
18:25:38.378  === Emergency unblock finished (complete=True) ===
18:25:47.620  FILTER TAMPERING DETECTED: 24 of 32 filters are missing
              from the kernel. Re-applying.
18:25:47.669  Filtering re-applied after tampering: 28 filter(s) installed.
```

Tamper protection did exactly what it exists to do. A running GunWall watches its
own filters and restores them when they vanish, and it has no way to distinguish a
deliberate teardown from an attack — so it treated the uninstaller as an attack.

`InitializeUninstall` invoked `--unblock` without closing the running instance
first. `PrepareToInstall` has closed the app since the installer gained an upgrade
path; the uninstall path never did. Two runs on the same machine an hour apart
differed only in whether GunWall happened to be open:

| GunWall at uninstall | Result |
|---|---|
| running | 24 removed, 28 re-applied, machine left filtered |
| closed | 4 removed, clean |

Most people uninstalling a firewall have it open — that is how they reached the
decision.

Fixed in both layers, because either alone has a hole:

- **Installer** — `InitializeUninstall` now closes GunWall before invoking
  `--unblock`, matching the install path.
- **Application** — `--unblock` ends every other GunWall process before the engine
  is touched, excluding its own by process id and waiting for exit. `taskkill` can
  fail or be denied, and the command is also run by hand — which is exactly when a
  machine is already broken.

A lock held for the duration of the call would not have worked. The conflict
occurs nine seconds *after* `--unblock` returns, and any such lock is long
released by then. The other instance has to be gone before the kernel is touched.

Tamper protection itself is unchanged. "The sublayer is gone, so stand down" would
have been the shorter fix and it is wrong: removing the sublayer is precisely what
a real attacker would do.

*Pre-existing, not introduced by 0.99.130 — the watchdog held its expected filter
set in memory and would have behaved identically before the store split. It became
visible because 0.99.130 made the uninstall path worth testing end to end.*

### Added — check `unblock-stops-app`
Asserts both layers: the installer closes GunWall before `--unblock`, and
`--unblock` stops other instances before removing filters — enumerating them,
excluding its own process id, actually terminating, and waiting for exit. Ordering
is asserted in both files with comments stripped first, which is trap 2.27.

Eight defects were reintroduced individually and the check confirmed failing on
each. Recorded as trap 2.28.

### Verified on hardware — 0.99.130
An uninstall with GunWall closed preserved the profile as intended: 19 application
rules kept, `ThemeDark` kept, and the folder left in place. `StrictMode`,
`LockdownEngaged` and `DnsRedirectActive` were all reset to false, and every
tracked filter-id collection was emptied — including the per-rule arrays, 0 of 76
remaining. The reflective `ForgetFilterIds` walk works.

---

## [0.99.130] — 2026-09-06

### Fixed — uninstalling destroyed the profile before asking whether to keep it
`RemoveAllFiltering()` ended by discarding the store. The uninstaller reaches that
method through `GunWall.exe --unblock` in `InitializeUninstall()`, which runs
**before** the prompt offering to keep the saved profile.

Answering **No** to *"Also delete GunWall's saved rules and settings?"* therefore
preserved a file that had been emptied minutes earlier. An uninstall followed by a
reinstall lost every application rule, every custom rule and the VirusTotal API
key, while reporting that it had kept them.

The two operations answer different questions. Removing filtering undoes what
GunWall did to the machine — kernel filters, the sublayer, hosts-file entries,
adapter DNS. Clearing the store discards what the user decided. They are now
separate methods:

- `RemoveAllFiltering()` reverts the machine, forgets the filter ids it just
  deleted, and marks protection off. Rules, preferences and credentials are
  untouched.
- `ClearStore()` discards rules and settings, keeping what the user owns.

`--unblock` calls the first only. The in-app **Remove all GunWall filtering**
button calls both, because its confirmation says both.

The ordering guarantee from 0.99.79 is unchanged and slightly stronger: an
exception during the kernel work previously skipped a clear later in the same
method; it now prevents a separate call from running at all.

`ForgetFilterIds` mirrors the existing reflective `CollectFilterIds` walk rather
than listing the six known id collections, so a collection added later cannot be
swept by one and missed by the other. That is trap 2.19.

### Changed — one list defines what belongs to the user
`ResetSettingsToDefaults` carried its own keep-list and `ClearStore` would have
needed a second copy. Both now read `UserOwnedSettings`, naming
`VirusTotalApiKey` and `CustomBlocklistPath`. Two copies of one rule is how the
two paths drift, and the drift is silent — a credential survives one reset and is
destroyed by the other, with nothing to say so.

### Added — check `unblock-preserves-store`
Asserts the split holds in both directions: `RemoveAllFiltering` neither discards
the store nor calls `ClearStore`, and does forget the ids it deleted;
`--unblock` removes filters and does not clear; the reset button does both;
`ClearStore` iterates the shared list.

Nine defects were reintroduced individually and the check confirmed failing on
each. Two of those runs found faults in the check itself:

- The guard on `--unblock` excluded comment lines, and the comment above the call
  reads *"ClearStore() is deliberately NOT called here"* — so the exclusion
  matched that text and disabled the guard permanently. Comments are now stripped
  before the test.
- The `ClearStore` assertion tested for the identifier `UserOwnedSettings`, which
  also appears in that method's log line, so gutting the loop left the substring
  intact. It now asserts the iteration.

Both are the recurring failure of matching the neighbourhood rather than the
thing. Recorded as trap 2.27.

### Changed — existing checks updated for the split
`reset-path` asserted the store clear happened inside `RemoveAllFiltering`; it now
asserts the ordering across the two calls at the button. `secret-handling`
asserted a literal `"VirusTotalApiKey"` inside the reset; it now asserts the
shared list names the credential **and** that the reset reads the list — either
alone would pass with a list nobody consults, or a consumer of an empty list.

---

## [0.99.129] — 2026-09-06

### Fixed — the interface theme was not restored on launch
Selecting the light theme persisted correctly and was then ignored. Every launch
painted the dark theme, whatever had been chosen.

The save path was never at fault. `ThemeDark` was written to the profile on every
toggle and the value on disk was correct throughout. The defect was in the read.

`FirewallManager` exposes each persisted setting as a property over a `_data`
field that holds a **default-constructed** `StoreData` until the store is read.
`MainWindow.OnLoaded` read `ThemeDark` thirty lines above the `Initialize()` call
that performs that read, so it received the default — `true`, dark — with no
error, no log entry and no null to indicate that the value was not the user's.

Settings are now loaded through `FirewallManager.EnsureSettingsLoaded()`, which is
idempotent and may be called by anything that needs a setting, without knowing
whether `Initialize()` has run. `Initialize()` loads through the same method.

The load was not deferred and `Initialize()` was not moved earlier. The theme must
be applied before the window paints, and `Initialize()` opens the WFP engine and
loads a GeoIP table first; painting dark and flipping to light several seconds
later would be a worse defect than the one being corrected. The additional cost is
one file read.

Affected every route to a fresh process: closing and reopening, restarting
Windows, and installing an update.

**This is the third occurrence of this ordering defect in this handler.** 0.99.93
and 0.99.94 placed the reconcile-readiness flag above the same `Initialize()` call,
and the fix there was to move ownership inside the object rather than require
callers to remember an order. The theme read was left outside that boundary and
was not searched for at the time.

### Fixed — the diagnostics export could destroy the VirusTotal API key
Exporting a diagnostics bundle could overwrite the stored API key with the string
`(redacted)`, permanently and without any indication.

`SanitizedConfigJson()` redacted the credential by assigning `"(redacted)"` to
`_data.VirusTotalApiKey`, serialising, and restoring the real value in a
`finally`. Correct on one thread. The export does not run on one thread: it is
started with `Task.Run` from the settings screen and takes seconds, because it
shells out to `netsh` and `ipconfig` with an eight-second timeout each. The UI
thread stays live throughout.

`StoreData` has ninety-plus `_store.Save(_data)` call sites, and `RuleStore.Save`
serialises the object it is handed — the same object the export was holding in its
redacted state. Approving one application at a connection prompt during an export
was sufficient to write the placeholder to `rules.json` as the real key.

Redaction now happens in the **produced document**. Nothing shared is mutated, so
there is no window to lose.

The property-name lookup is also fail-closed: if the redaction target is absent
from the serialised document, no settings are written to the bundle at all.
Assigning to a key that does not exist would *add* it, emitting the real
credential alongside a redacted decoy — so a rename must break the export rather
than leak.

*No evidence this occurred in practice; the window requires a save during an
export. The API key is the one value in the profile that cannot be regenerated
from within GunWall, and the trigger was exporting a bundle to report an
unrelated problem.*

### Added — check `secret-handling`
Covers all five paths that touch the credential: installer upgrade, uninstall,
one-click update, settings reset, and the diagnostics export. Asserts the export
does not assign to the live secret, still redacts, and fails closed on the
property name; that the reset keep-list still names the credential; that the
installer's `[Files]` section never writes into the profile folder; and that the
uninstaller's profile prompt defaults to No.

Six defects were reintroduced individually and the check confirmed failing on
each. Recorded as trap 2.26.

### Added — check `settings-before-load`
Asserts that `EnsureSettingsLoaded` exists and is idempotent, that `Initialize()`
loads through it, and that the **first** reference to `_firewall` inside
`OnLoaded` is that call. The last condition is the load-bearing one: it holds for
any setting added later, not only the theme.

Seven defects were reintroduced individually, including a setting that does not
exist in the handler today, and the check confirmed failing on each.

Recorded as trap 2.25.

---

## [0.99.128] — 2026-09-06

### Fixed — unhandled COM fault raised by exclusive-fullscreen composition handoff
An application taking the display in exclusive fullscreen produced an
`An unexpected error occurred` dialog:

```
{Desktop composition is disabled} The operation could not be completed
because desktop composition is disabled. (0x80263001)
```

Cause: exclusive fullscreen causes DWM to hand off composition, and Windows
broadcasts `WM_DWMCOMPOSITIONCHANGED` to every top-level window. WPF's
`WindowChrome` — used by `ui:FluentWindow` — answers by calling
`DwmExtendFrameIntoClientArea` against a composition that no longer exists and
receives `DWM_E_COMPOSITIONDISABLED`. The call affects the window border only; no
rule, filter or kernel state is involved.

`OnDispatcherUnhandledException` classified one framework defect as benign and
routed everything else to a dialog, so this fault took the dialog path.

The dialog was not observable in practice. The connection prompt is
`Topmost="True"`; this is an unowned `MessageBox` and is not, so it rendered
beneath the prompt and remained behind the foreground application. The only
surfaced symptom was a second loss of focus from the foreground application,
indistinguishable from the connection prompt that preceded it.

The fault is now counted as a benign fault alongside the WPF automation-peer
defect and raises no dialog. Classification requires **three** conditions: the
exception type, the HRESULT, and a `WindowChromeWorker` stack frame. The message
text is explicitly not used — Windows localises it, and the numeric code does not
translate.

The stack frame is matched on `WindowChromeWorker` rather than the outer frame,
which varies: captures arrived via both `HwndSubclass.DispatcherCallbackOperation`
and `HwndWrapper.WndProc`. `WM_DWMCOMPOSITIONCHANGED` is a broadcast, so the
answering window is not fixed.

Reproduces only under exclusive fullscreen. Titles running borderless windowed on
the same hardware do not trigger it, which is what identified the display mode as
the trigger rather than any GunWall code path.

### Added — check `dwm-fault`
Asserts all three classification conditions, forbids a message-text match, and
asserts that the classifier is called, precedes **both** the error log and the
dialog, counts the fault, and marks it handled.

Its first revision asserted ordering against `MessageBox.Show` alone. Under
falsification, `DiagnosticLog.LogException` was moved above the classifier and the
check still passed — a state in which the fault is recorded as a real error *and*
counted as benign, leaving the diagnostics error total unchanged. Recorded as
trap 2.24; the pattern is trap 2.10. Eight defects were reintroduced individually
and the check confirmed failing on each.

### Changed — publisher identity
The publisher is now **Ox1d3x3** on every surface Windows reads it from.

Previously the assembly declared `<Company>GunWall</Company>` — the product name
in the publisher field — while the installer declared `ox1d3x3` in lower case, and
`setup.exe` carried no copyright at all. Three surfaces, three answers.

- `GunWall.csproj` — `<Company>`, `<Authors>` and a new `<Copyright>`, which is
  what File Properties reads
- `GunWall.iss` — `AppPublisher` corrected to `Ox1d3x3`, `AppCopyright` added;
  these drive Add/Remove Programs
- `GunWall.iss` — `VersionInfoCompany`, `VersionInfoCopyright`,
  `VersionInfoProductName` and `VersionInfoDescription` now stated explicitly
  rather than left to Inno's derivation, which is skipped with a compile-time
  warning when the source directive holds an unresolvable constant. A warning in
  a build log is not a control.

Directive names were verified against `Compiler.SetupCompiler.pas` in
`jrsoftware/issrc` rather than recalled.

This changes what the binaries *declare*. It does not change what Windows
*attests* — GunWall remains unsigned, so SmartScreen and the UAC prompt continue
to report an unknown publisher. Published SHA-256 checksums remain the
verification path.

### Added — check `publisher`
Asserts the identity in the assembly, the installer and the setup version
resource, and that the version-resource directives reference the defines rather
than repeating the value. Eight defects were reintroduced individually and the
check confirmed failing on each.

### Documentation
- `docs/HANDOVER.md` renamed to `docs/ENGINEERING.md` and rewritten in a neutral
  technical voice. Content is unchanged apart from the additions above.
- Collaboration-specific phrasing removed from the changelog, the check suite
  docstrings and the source comments. Passages describing a particular operator or
  workflow now describe the constraint itself.

---

## [0.99.127] — 2026-08-24

### Fixed — the Traffic totals disagreed with each other
A destination the GeoIP data could not place was counted in the overall total and
then **discarded** before it reached the country tables:

```csharp
if (!string.IsNullOrEmpty(country))
{
    AddTo(_countryIps, country, remoteIp);
    ...
}
```

So the header could honestly read *"81 distinct destinations across 3 countries"*
while twenty of those eighty-one belonged to no country at all — and nothing said
so. The two figures simply disagreed, and a reader had no way to tell a gap in the
data from a fault in the counting.

Worse in the case that matters most: with no GeoIP data downloaded, the line read
*"across 0 countries"* and gave no hint that a download would fix it.

Those destinations are now counted and reported:

> 81 distinct destinations since startup, across 3 countries and 11 apps.
> **20 could not be matched to a country — those addresses are not in the GeoIP data.**

and when the data is absent, the sentence ends *"download the GeoIP data on the
Connections tab"* instead.

They are deliberately **not** shown as a row in the country table: they have no
flag, no name and no coordinate, so a row would be a blank-flagged entry beside
real countries, and folding them in would inflate *"across N countries"* with
something that is not one.

### Changed — twice as many connection arcs
The map draws up to two hundred country dots but only ever ten arcs, so on a busy
machine it showed a destination while omitting the line explaining where it came
from. Now twenty.

Not raised further on purpose: arcs are the one element on that map that becomes
clutter rather than detail, and it is the same surface whose left edge needed
fixing twice.

### Note on the plan
This was proposed as "the map only draws the top ten countries". Reading the code
first showed that was wrong — the map draws two hundred, the table twenty-five,
and only the arcs were capped at ten. The real defect was the discarded
destinations, which nothing on screen accounted for.

### Added
- `unresolved-countries`: they must be counted, exposed, reported in the header,
  and kept out of both `CountryCount` and `TopCountries`. Shown to fail on all
  three.
---

## [0.99.126] — 2026-08-23

0.99.125 confirmed: 53,691 MAC vendor prefixes across all three registries,
460/460 filters, zero errors.

### Fixed — dead rules accumulated forever
The same log carried six rules pointing at programs that no longer exist, holding
**twenty-four kernel filters** between them: Edge WebView at two superseded
versions, Office ClickToRun, the Windows package manager, a Kaspersky cache file,
and a build of GunWall itself from an earlier source folder.

Every one is an application that updates into a new versioned folder, so the list
grows with each update and never shrinks.

The prune removed only rules holding **no** filters — a proxy for "safe to
remove", and a poor one, because it left precisely the rules that were still doing
something with kernel filters attached.

### The question it asks now
"Does the file exist" has two meanings worth separating. An application that
updated into a new folder is gone for good; one on a USB stick you unplugged, or a
share not currently reachable, is merely absent. **Removing a rule for the second
destroys a decision the user made, and they would have no idea why.**

The volume tells them apart. A rule is pruned only when its executable is missing
**and** its path sits on a fixed local disk that is currently mounted. Removable
drives, unmounted volumes and UNC paths are all left alone — UNC refused outright
rather than probed, since reaching a dead share blocks for the SMB timeout and
this runs during startup.

Verified against all six real cases and against a detached removable drive and a
network share.

**The filters go with the rule.** Removing a rule while leaving its filters in the
kernel would manufacture exactly the orphans the startup reconcile exists to clean
up.

### Changed
- `reset-path` no longer asserts the old zero-filters condition, which this
  release deliberately removes. It now requires the volume check, the fixed-disk
  and mounted tests, and filter cleanup. Shown to fail on each.

### Note
That check first tested for the string `VolumeSaysGone` anywhere in the method — a
comment above the call satisfied it while the guard itself was deleted.
Nineteenth time this session a check matched the neighbourhood rather than the
thing. It now matches the call.
---

## [0.99.125] — 2026-08-23

### Fixed — 0.99.124 did not compile
Three errors: `GetDeviceNote` and `SetDeviceNote` declared twice in
`FirewallManager`, and `DeviceNotes` twice in `StoreData`. An interrupted session
left a first copy of each behind and a second was written over it.

The duplicate copies were removed, along with `NormalizeMac`, which nothing else
used once they were gone.

### Why this shipped
A duplicate `DeviceNote_Edit` was found in `MainWindow.xaml.cs` before release,
removed, and the package was declared verified. **The search that found it was run
against one file** — and nothing about the cause was specific to that file. Two
more files carried the same defect and were never looked at.

A defect found by accident is evidence about the whole tree, not about the file it
surfaced in. Recorded as trap 2.23.

### Added
- `duplicate-member`: no type may declare the same signature twice, across every
  file. Matched on name **and** parameter list, so genuine overloads are not
  flagged — `DnsMessage.TryReadName` legitimately exists twice with different
  parameters, and a check reporting that is one people learn to ignore. Shown to
  fail on both of this build's defects.

Also swept for the neighbouring compile-error classes and found none: duplicate
type declarations, duplicate `x:Name` values, and XAML handlers with no method.
`EVENT_RECORD`, `FWP_BYTE_BLOB`, `FWP_VALUE0` and `Result` each appear twice but
are nested in different types, which is legal — and the reported build confirms it.
---

## [0.99.124] — 2026-08-23

### Added — name the devices on your network
**Double-click any row on the network scan** to label it: *My homelab*, *Door
CCTV*, *Kitchen speaker*. The name appears in a **YOUR NOTE** column and is
remembered across scans and restarts.

### Keyed on the MAC address, not the IP
The obvious design stores the note against the address it was written at, and it
is wrong. A router hands out a different lease, and *"My homelab"* moves onto
whatever took that address — **a label that is wrong is worse than one that is
missing, because it gets believed.**

The MAC is the device; the IP is only where it happens to be today. There is also
no case this cannot key: the scanner reads the ARP table, which skips any entry
without a valid MAC, so every row it produces has one.

### The caution appears only where it applies
A device that randomises its MAC chose that address itself and may choose another,
which would orphan its note. GunWall already knows which devices those are from
the U/L bit, so the warning is raised **in the naming dialog, for those devices
only** — not as a banner over the whole table.

A blanket caution on every device would be noise, and noise is what teaches people
to dismiss the warnings that matter. The text says what to do about it: turn off
private or randomised Wi-Fi addressing on that device if the name should stick.

### Added
- `device-notes`: notes must be keyed through `MacKey` — an IP passed by a caller
  would otherwise work silently — and the randomised caution must be conditional.
  Shown to fail on both.
---

## [0.99.123] — 2026-08-23

### Added — who made each device on the network
**Network scan → Vendor database** downloads IEEE's public MAC registry, and the
scan gains a **VENDOR** column. About 4 MB, fetched only when asked, stored beside
the GeoIP tables and never bundled — so no IEEE listing is redistributed inside an
MIT repository, and the data stays current rather than ageing with the binary.

### The part that had to be got right
IEEE publishes **three** registries and they do not share a prefix length: MA-L is
24 bits, MA-M is 28, MA-S is 36.

For an MA-M or MA-S range **the first 24 bits belong to IEEE, not to the vendor.**
A three-byte lookup — the obvious implementation — therefore reports a confidently
wrong manufacturer for roughly nine thousand blocks. Wrong is worse than blank
here: someone reading a device list cannot tell a plausible wrong answer from a
right one.

Matching is longest-prefix-first: 36 bits, then 28, then 24. Verified against a
real 25,103-row registry file and a synthetic case covering all three registries.

Two more things the obvious implementation gets wrong:

- **A randomised MAC has no vendor.** The U/L bit means the device chose its own
  address and nobody registered it, so any match is coincidence. Those return
  blank — and the NOTE column already reads *"Randomised MAC"*, so the gap is
  explained rather than mysterious.
- **Organisation names contain quoted commas** — `"Shenzhen ViewAt Technology
  Co.,Ltd."` — so the file is parsed as real CSV. Splitting on commas would
  truncate a vendor to something that still looks entirely plausible.

Each registry is fetched independently and a failure on one does not lose the
others; MA-L alone covers most consumer hardware. The download host is pinned and
re-checked after redirects, as the updater's is: this file is read back as
authority on what hardware is on someone's network.

### Added
- `mac-vendor`: longest prefix must win, randomised addresses must be excluded,
  the registry must be parsed as CSV, and the host must be re-checked after
  redirects. Shown to fail on all four.
---

## [0.99.122] — 2026-08-23

### Fixed — the graph shook where the trace left the chart
Reported with a screen recording, which is what made it findable: the trace scrolls
right to left, arrives smoothly, and jitters as it exits.

Measuring the recording showed the scroll itself was steady at 2px per frame, so
the motion was not the fault. The mapping was:

```
x = (i - n + 2) * stepX + w      →  x₀ = stepX,  xₙ₋₁ = w + stepX
```

**One step of overhang on the right, none on the left.** New traffic therefore
entered from off-screen and arrived smoothly, while the left end of the trace
started one step *inside* the plot, travelled to zero during each slide, and
snapped back on redraw. A spline endpoint also carries its own curvature, so that
end did not merely move — it flexed, once per sample, at exactly the point data
leaves the chart.

Now `stepX = w / (n - 3)` with `x = (i - 1) * stepX`, giving a step of overhang at
**each** end. Verified arithmetically that both edges stay covered for the whole
slide. The canvas has always been `ClipToBounds`, so the overhang costs nothing.

The hover lookup inverts that mapping and was updated with it — left alone it
would have named the wrong sample under the cursor, and named a plausible one,
which is worse than an error.

### Added — the version in the sidebar
Under **Engage lockdown**, where someone already looks to check state. It was only
at the bottom of Settings, which is a long way to answer *"which build am I on"* —
the first question of every bug report.

Read from `UpdateService.CurrentVersion`, the constant the update check already
compares against and the check suite already keeps in step with the other three
files. A literal would have been a fifth place to forget.

### Added
- `graph-scroll`: the trace must overhang both edges, and the three places that
  must agree on the spacing — geometry, scroll distance, hover lookup — must
  actually agree. Shown to fail on each.
---

## [0.99.121] — 2026-08-23

### Fixed — the text box hid what was typed into it
0.99.120 diagnosed the ComboBoxes correctly and **fixed only the ComboBoxes.** The
TextBox beside them kept `Height = 28`, and its template has the same shape:
`Height` bound straight to the border, text laid out inside
`Margin="{TemplateBinding Padding}"`. So a domain typed into it was squeezed out
of view — the field looked empty while holding a value.

Finding the cause and then applying it to three of the four controls that share it
is a worse failure than not finding it, because the remaining one looks like a
different bug.

The fixed height is gone from the text box and from the **Add rule** button, which
would otherwise have sat short beside neighbours that now size themselves.

### Fixed — the empty band under the dropdown text
The controls were inheriting the theme's own padding, `10,8,10,8`, which is sized
for touch and leaves a visible gap under a single line of text at this size. All
four now set `10,6,10,6` with content centred vertically: enough to breathe,
without looking half-empty.

### Added
- `access-rules` now covers **every input in the dialog** rather than the three
  ComboBoxes — the text box and the button included. Shown to fail on each in
  turn, starting with the text box height that this release exists to fix.
---

## [0.99.120] — 2026-08-22

### Fixed — the dropdowns, for the actual reason this time
Two releases tried to fix this by widening the controls. Both failed, because
**width was never the constraint.**

WPF UI's ComboBox template — fetched and read for this attempt rather than reasoned
about again — lays content out in a `*` column with
`Margin="{TemplateBinding Padding}"`, and its default padding is `10,8,10,8`.
GunWall forced `Height = 28` on these three, which left **twelve pixels of vertical
room for text**. The content grid clipped what would not fit, at any width.

No dimension is pinned now. `MinWidth` keeps a sensible shape when the list is
short; the control is otherwise as large as its own template needs it to be.

### On the two failed attempts
The first computed a required width from a ComboBox chrome constant of 49px, taken
from a *different control on a different screenshot* in 0.99.77 and reused here
without re-measuring. The second removed the fixed width, which was correct and
insufficient.

Throughout, the check reported success — it asserted a fixed width exceeded a
number that was itself a guess. It now forbids pinning either dimension, which is
a property this file can establish rather than a figure it cannot verify.

The template is not in this repository, and both failed attempts treated that as a
reason to reason about it instead. It took seconds to fetch. Recorded as trap 2.22.

### Added
- `access-rules` extended: neither `Width` nor `Height` may be pinned on these
  controls. Shown to fail on the height that caused this and on the width that did
  not.
---

## [0.99.119] — 2026-08-22

### Fixed properly — the dropdowns were still clipped
0.99.118 widened them and the text stayed cut off. The width was never the
constraint.

**The measurement was wrong.** That fix computed a required width from a
ComboBox chrome constant of 49px — taken from a *different control on a different
screenshot* in an earlier release, and reused here without re-measuring. GunWall's
ComboBoxes are rendered by WPF-UI's template, whose chrome is larger, so the
controls grew and clipped exactly as before. The check passed throughout, because
it asserted the fixed width exceeded a number that was itself a guess.

**Only WPF knows how much chrome its template uses.** So nothing here specifies a
width any more: the three access-rules dropdowns and the interface-font picker use
`MinWidth` and are sized to their content. That is correct at any font, any
theme and any DPI, none of which a constant can be.

`FontChoice` was the same defect, visible in an earlier Settings screenshot —
*"JetBrainsMono Nerd Font (bund"* clipped at 280px.

### Changed — the check now asserts a property instead of a number
It required a fixed width to exceed a computed minimum. It now requires **no fixed
width at all** on these controls, which is something this file can actually
establish. A number derived from an unverifiable constant is a guess wearing a
check's clothes, and it passed on broken output for a whole release.

### Not changed, and worth a look
Twelve other ComboBoxes still specify a fixed `Width`. Several were widened in
0.99.77 using the same suspect constant. They are left alone because changing a
control's width can disturb a layout that cannot be rendered here, and a blind
sweep would risk breaking screens that currently look right. If any of them shows
clipped text, it is the same defect and the same fix applies.
---

## [0.99.118] — 2026-08-22

Per-application domain blocking confirmed on hardware: Brave blocked from a site
while every other browser reached it normally, 414/414 filters present, zero
errors. Two defects in the access-rules dialog, both visible in one screenshot.

### Fixed — the dialog could not fit its own text
The action ComboBox was 84px while **"Block" needs 86** at 12.5px in a 0.600em
face plus 49px of ComboBox chrome. The control that decides what a rule *does* was
clipping its own longest entry. "Continent" needed 116px in a 110px control.

Now 100 and 130, with 14px of slack each — measured with the same metrics the
header-fit check uses, not estimated. The value box was a fixed 140px and now has
a 220px minimum: it holds domains and pasted URLs, which are routinely longer than
that, so a person could not see what they had typed while typing it.

### Fixed — a pasted URL became a rule that matched nothing
The screenshot showed two rules for one site: `www.ox1de.xyz` and
`https://www.ox1de.xyz/`. The second was stored exactly as typed.

A domain rule matches the **name an address resolved from**, so a value carrying a
scheme and a trailing slash matches nothing, ever. It sat in the list looking
identical to the rule that worked — and someone reasonably concludes the feature
is unreliable rather than that one of their two rules is inert.

Domain values now go through the blocklist box's existing normaliser, which
already strips scheme, credentials, path, query, port and the adblock `*.`
wildcard. Reused rather than reimplemented: two implementations of one rule is how
they drift. A value that reduces to nothing is refused with the reason, rather
than stored.

**Duplicates are now refused too.** Adding the same rule twice is always a mistake,
and two identical rows are indistinguishable in the list.

### Added
- `access-rules`: both ComboBoxes must fit their longest entry, domain values must
  be normalised, and duplicates must be refused. Shown to fail on the shipped
  width and on removing either guard.
---

## [0.99.117] — 2026-08-21

0.99.116's one-click update confirmed on hardware: `Update: launched installer for
0.99.116.0 (verified=True)`, **388 filters before and 388 after**, protection back
on by itself, zero errors. The checksum path — the half that matters most on an
unsigned binary — is proven.

### Added — exempt an application from blocklists
**App properties → Blocklists → "Do not apply DNS blocklists to this app."** For
the browser used for development work, or anything that legitimately needs a
domain a curated list blocks.

### What it does and does not cover, because the difference is not a detail
Blocklists enforce on three surfaces, and **only one can know which application is
asking**:

| Surface | Knows the app | Exempt |
|---|---|---|
| Kernel address blocks | Yes — the connection carries its executable | **Yes** |
| The DNS resolver's NXDOMAIN | No | No |
| Hosts-file categories | No | No |

The resolver sees a UDP packet from `127.0.0.1`. Attributing that socket to a
process yields **`svchost.exe`** — the DNS Client service — for every application
on the machine, which is exactly why per-application domain blocking works at the
connection layer instead.

So an exempt application still receives NXDOMAIN for a blocked name. What it no
longer gets is the address block that severs the connection, which is the half
that actually breaks things. The dialog says so rather than implying more.

### Two things that would have made it fail quietly
- **The guard sits before any filter is built**, not after. Checking afterwards
  would leave the exempt application blocked for the moment in between, and churn
  the kernel for a decision already made.
- **Enabling the exemption removes filters already installed for that
  application.** Those filters are persistent: setting the exemption without
  clearing them would leave the app exactly as blocked as before, the setting
  would appear to do nothing, and the reasonable conclusion would be that the
  feature is broken.

### Deliberately not extended
The **global fallback** block — used when the process cannot be identified — does
not honour exemptions. It fires precisely when GunWall does not know who is
asking, so it cannot know whether an exemption applies; extending it there would
mean guessing, and guessing wrong means one exemption silently widening to every
application on the machine.

### Added
- The Applications list carries a **BLOCKLISTS** column showing *Exempt*, blank
  otherwise. An exemption nobody can see is one they set once and forget, and this
  one quietly weakens a protection they asked for.
- `blocklist-bypass`: the guard must precede filter creation, and enabling must
  clear existing filters matched on the app-scoped key so one exemption cannot
  clear another's. Shown to fail on both.
---

## [0.99.116] — 2026-08-16

### Added — one-click update
**Settings → Check for updates** now downloads the release installer and runs it,
rather than opening a browser and leaving the rest to the reader. GunWall closes
while the installer works; rules and settings are kept, as they live outside the
application folder.

This matters more for an unsigned beta than any feature would. Every release
previously asked someone to notice a notification, find the right file among
several, dismiss SmartScreen again, and run it — so most would not, and the user
base would spread across a dozen builds until every bug report began with a
question nobody could answer.

**GunWall never replaces its own executable.** It downloads, verifies, and hands
the file to the installer, which closes this process before writing anything. That
is the one arrangement that cannot half-succeed.

### The two properties that make this safe to ship
The updater downloads code and runs it **elevated**, so it is worth being explicit
about what guards that.

- **The download host is pinned to this project.** The URL arrives inside a JSON
  response; if that response were ever tampered with — a compromised account, a
  proxy, a poisoned DNS answer — following the URL it named would hand
  administrator rights to whatever it pointed at. TLS makes that unlikely rather
  than impossible, and unlikely is not the standard for something that installs a
  firewall. The host is checked against a list before the request, **and again on
  whatever actually answered**, since HttpClient follows redirects.

- **The checksum is verified, or its absence is stated.** A file whose SHA-256
  disagrees with the release is **deleted rather than offered**. A file whose
  checksum could not be established is offered with that said plainly, and the
  dialog defaults to *No*. On an unsigned binary the published checksum is the only
  integrity story there is, and quietly skipping it would be the wrong kind of
  convenience. The hash is read from GitHub's asset digest where present, and
  otherwise from the release notes, matched against the file's own name so the
  portable build's checksum cannot be picked up by mistake.

### Fixed before release — an audit of the updater found three
Asked for a deep audit before the feature was tested, which found more than the
testing would have.

- **The download would have failed on every connection.** It shared the version
  check's `HttpClient`, whose 12-second timeout is right for a small JSON request
  and fatal for a 190 MB file — `HttpClient.Timeout` covers the whole operation,
  not just the response headers. Fifteen seconds at 100 Mbit/s, five minutes on a
  slow line, and the failure would have been reported as a network problem rather
  than as the deadline it was. Now a separate client with a thirty-minute budget.

- **A crafted release tag could write outside the temp directory.** The version
  string went straight into a file path, so a tag such as `../../Users/Public/x`
  escaped — and this code then offers to run what it wrote, **elevated**. Pinning
  the download host while trusting a tag from the same response was an
  inconsistent threat model. The version is now reduced to characters that can
  appear in one, and the resolved path is confirmed to sit inside temp.

- **The destination was predictable.** The file is verified and then launched, and
  between those moments it sits on disk where another process running as the same
  user could replace it. Each download now lands in a freshly created directory
  with an unguessable name, which also means an interrupted download can never be
  mistaken for a fresh one.

Also added a `User-Agent` to the download request. The version check sets one
because the GitHub API rejects requests without it; the asset host is more
tolerant today, and relying on that is the kind of assumption this project avoids.

### Added
- `update-download`: the host must be pinned and re-checked after redirects, the
  installer must be hashed, a failing file must be deleted, and the caller must
  distinguish verified from unverifiable, the download must not share the short
  timeout, and the path must be built from a sanitised version in an unpredictable
  directory. Shown to fail on each.

  One of those assertions first tested whether `safeVersion` appeared anywhere in
  the method, which a leftover reference satisfied while the path itself used the
  raw tag again. It now examines the path construction.
---

## [0.99.115] — 2026-08-16

### Fixed — the IPv4-only assumptions left behind by the IPv6 work
Three stale guards. Two were found by reading a screenshot of the Security screen;
the third by then sweeping every `AddressFamily.InterNetwork` test in the project
rather than stopping at the two that happened to be photographed.

- **Country and ASN blocking ignored every IPv6 connection.** `ApplyEntityBlocks`
  gated on `AddressFamily.InterNetwork` because, when it was written, the GeoIP
  table was IPv4-only and the engine could not express a v6 address block. Both
  were fixed; this guard was not, so the rules silently did nothing on v6 while
  the interface claimed they were enforced. The "IPv4 only" note in that panel was
  accurate and is now removed because the limitation is gone.

- **The GeoIP status lines reported one number.** "Using local database (532,892
  ranges)" silently meant IPv4 only — the same half-truth the diagnostics line
  carried before 0.99.113. Both now show the IPv4 and IPv6 counts separately.

- **"Block direct connections" let IPv6 through entirely.** The scope blocks
  addresses that were never resolved via DNS, which is how peer-to-peer and
  direct connections are identified — and it accepted IPv4 only, behind its own
  hand-rolled private-range test. An application under that scope could reach any
  IPv6 address it liked, unresolved and unblocked, while the interface reported
  the scope as enforced.

  Both halves of the chain already handled v6: the observation table records v6
  answers, and per-application address blocks have installed v6 filters since
  0.99.101. Only the guard was stopping it. It now delegates to
  `IsPublicUnicast`, which covers both families and is what the rest of the
  enforcement path uses — a second private-range test was how this one drifted.

**Verification status.** The GeoIP count lines and the absence of regressions were
confirmed on hardware. The two IPv6 enforcement fixes — country/ASN rules and the
direct-connection scope — were **not**: the test machine has IPv6 disabled, so it
can establish that nothing broke but not that the v6 paths now work. They are
correct by inspection and by the shared code they now route through, and they
remain unverified in practice until someone with routable IPv6 exercises them.

**The sweep also confirmed what is correctly IPv4-only**, so it is on record:
ARP-based network scanning, the custom-rule validator (the rule engine takes v4
literals, so accepting v6 would let users write rules that cannot apply), and the
GeoIP v4 packer, which must reject v6 precisely so the caller falls through to the
v6 table.

### Added
- `address-family`: the enforcement paths must handle both families or route
  through `IsPublicUnicast`, and no hand-rolled IPv4 private-range test may remain
  in an enforcement path. None of these three defects produced an error, so
  nothing could have caught them — shown to fail on the reverted guard and on a
  reinstated private-range test.

- **Screenshots in the README** — a dashboard hero shot served as a dark/light
  pair through `<picture>`, and a four-panel gallery covering Traffic, Security,
  Activity and Settings. `docs/screenshots/README.md` records what each capture
  shows and how to retake them.

---

## [0.99.114] — 2026-08-16

### Added — screen shortcuts in the tray menu
Right-clicking the tray icon now offers **Applications**, **Connections**,
**Activity**, **Security** and **Settings** alongside the existing entries. Each
opens the window directly on that screen, rather than opening it wherever it was
left and requiring a second click in the sidebar.

Five of the thirteen screens, chosen as the ones reached in a hurry — something has
been blocked, or something looks wrong. Listing all thirteen would make the menu
long enough to have to read rather than aim at. Flat rather than nested under a
"Go to" submenu, since the entire point is fewer clicks and a submenu adds one back.

**It drives the sidebar button rather than setting panel visibility directly.**
`Nav_Checked` sets fourteen visibilities and maintains three pieces of state
alongside them; a second implementation would need updating whenever a screen is
added and would be the one nobody remembers. Matched on the button's `Tag`, which
is what `Nav_Checked` actually reads, rather than on the `Nav` + tag naming
convention that merely happens to agree with it today.

### Added
- `tray-menu`: every shortcut must name a screen that exists, and the navigation
  must go through the sidebar rather than around it. A tag matching nothing
  produces no error and no crash — just a menu entry that silently does nothing —
  and since one label deliberately differs from its tag (**Applications** opens the
  screen tagged `Firewall`), it cannot be checked by eye. Shown to fail on a
  mistyped tag and on a bypassed sidebar.
---

## [0.99.113] — 2026-08-16

Documentation. No code changed.

### Documentation

- **A full user guide, `docs/DOCUMENTATION.md`** — nineteen chapters in three parts. *Getting started*: what to expect before installing, both installation routes, a first-ten-minutes walkthrough, and the rule-evaluation model. *Daily use*: the connection prompt read field by field, then every screen in turn. *Reference*: every setting, a step-by-step for "something is blocked and should not be", all three recovery routes with independent verification, uninstalling, and a FAQ.

  Screens, controls and settings were read from the source rather than recalled, and limitations are stated where a reader meets them rather than buried: CDN-hosted domains cannot be blocked reliably, per-application byte counts are estimated unless precise metering is enabled, and the operating-system guess in the network scanner is a guess.

- **README rewritten as a landing page**, 467 lines down to 235, with the square poster as its banner. It opens with the problem rather than the implementation, groups features by what a person wants — control, visibility, privacy, trust — and adds a *What GunWall will never do* section, because for a firewall the promises matter as much as the features.

  Everything answering *how* rather than *what* moved into the guide. Build instructions moved to `CONTRIBUTING.md`, where someone compiling from source will look for them.

- **Roadmap rewritten as a plan.** It had accumulated the reasoning behind individual fixes, which belongs in this file. Each entry now says what works and what remains.

- `docs/RELEASE-NOTES.md` and `branding/png/banner-square.png` added.

- **Banner artwork across every document**, with the statistics on it corrected
  against the source: the hero banner had claimed four WFP filter layers where the
  engine uses sixteen, and the social preview had claimed 41,000 blocked domains
  where the shipped preset carries 99,557. Both understated the product, and a
  number on a banner that disagrees with the application is a number nobody should
  trust.

- **Banner artwork across every document.** A hero banner heads the README and a
  slim banner heads each of the other ten, each shipping as a dark and a light
  variant and served through a `<picture>` element so the correct one appears
  according to the reader's theme. `branding/README.md` documents the set and the
  markup.

- **`TESTING.md` rewritten in a neutral voice.** It had been written as one person addressing another — and carried a per-build checklist that goes stale the moment a release ships. It now describes what the check suite can and cannot establish, and keeps one short section for build-specific checks that says so plainly when there are none.

- **Collaboration-specific references removed** from the engineering documents. Passages describing a particular machine and toolchain now describe the constraint itself, which is what future readers need.

- Every link, cross-file anchor and image path across all eleven markdown files verified — anchors resolved against the target file's actual headings rather than assumed.

---

## [0.99.112] — 2026-08-16

### Three files were still being written beside the executable
Found from a report that the uninstaller left files behind. It had, and the leftovers were the symptom rather than the fault.

Moving the profile to `%ProgramData%\GunWall` in 0.99.104 updated two places that decided where data lives and missed three call sites that had made the same decision independently:

| File | What it holds |
|---|---|
| `usage-history.json` | the user's per-application traffic history |
| `dns-blocklist-preset.txt` | a 99,000-domain blocklist they chose to download |
| `GunWallData\dns-observer.starting` | the DNS observer's crash marker |

Left in the application folder these were **destroyed by every upgrade that replaced the executable** and **left behind by every uninstall**, because the installer never installed them and could not know they existed. The leftover files were the visible half; the lost history was the half nobody would notice.

- All three now live in the data folder, and **existing copies are migrated on first run** — copied, never over a newer file, so a rollback still finds its data.
- **`ProfilePaths` is now the single place that decides**, and `RuleStore` and `DiagnosticLog` ask it rather than repeating the logic. Three implementations of one rule is a rule with two exceptions waiting to be found.

### Added
- `profile-path` now **fails on any use of `AppContext.BaseDirectory` outside `ProfilePaths`**, which is what would have caught this at the time. Shown to fail on a reintroduced stray write.
- The same check no longer asserts *where* `RuleStore` puts things but *that* it asks `ProfilePaths` — the previous version tested an implementation and broke the moment the logic was correctly moved somewhere shared.

### Note — the first version of ProfilePaths did not compile
Two mistakes in one small file, reported as seven build errors.

It declared a method named `File`, which **shadows `System.IO.File` inside its own
class** — so every `File.Exists` in that file resolved to the method. The compiler
says *"File.Exists is a method, which is not valid in the given context"*, which is
accurate and thoroughly unhelpful. Renamed to `FileIn`.

It also omitted `using System.IO;`, which every other file in that folder declares
explicitly. Neither error can occur on a machine that cannot compile WPF, so both
were caught by the Windows build rather than here.

`profile-path` now rejects a member whose name shadows a BCL type **when the same
file also uses that type**. The first version of that check omitted the second
condition and reported twelve conflicts, none of them defects — `IValueConverter`
requires a method called `Convert`. A check that fires on correct code is how a
check earns the right to be ignored.


---

## [0.99.111] — 2026-08-16

### The uninstaller is now findable
Inno Setup names its uninstaller `unins000.exe` and leaves it in the application
folder — neither obvious nor guessable, and easy to conclude is missing.

For most applications that does not matter, because Add/Remove Programs is the
expected route. For this one it does: **the uninstaller is the only thing that
removes GunWall's kernel filters before the files go.** Anyone who cannot find it
may delete the folder instead, which is exactly the outcome the installer exists to
prevent.

- **A Start Menu entry**, *Uninstall GunWall*, alongside the application shortcut.
- **`UninstallDisplayName` and `UninstallDisplayIcon`**, so the Add/Remove Programs
  entry is named and has an icon rather than appearing as a bare path.
- **`Uninstallable`, `CreateUninstallRegKey` and `UninstallFilesDir` stated
  explicitly.** All three are Inno defaults, written out because the uninstaller
  carries this installer's whole safety guarantee, and a default that changed
  quietly would take that guarantee with it.

The uninstaller was always written to the application folder; it is simply named
`unins000.exe` rather than `uninstall.exe`, which reads like a temporary file and
sorts to the bottom of a directory listing. The Start Menu entry is the fix for
that — renaming Inno's uninstaller is not supported and not worth working around.
---

## [0.99.110] — 2026-08-16

Documentation, for the first published release. No code changed.

### Added
- **`docs/RELEASE-NOTES.md`** — what the release contains, in plain terms: what GunWall does, the four verified ways to stop it filtering, what to know before installing, and the known limitations stated rather than implied.

### Changed
- **README rewritten for users rather than for the people building it.** Build instructions moved to `CONTRIBUTING.md`, where someone compiling from source will look for them. The self-hosted GeoIP walkthrough reduced to a pointer, since it is an operator task and not a product feature. Project status now describes what GunWall is rather than apologising for what it is not.
- **Roadmap rewritten as a plan.** It had accumulated the reasoning behind individual fixes — which release changed what, and which incident prompted it. That belongs in the changelog. Each entry now says what works, what remains, and nothing about how it came to be that way.
- The download tagline claimed "no installer", which stopped being true one release ago.
---

## [0.99.109] — 2026-08-16

Two installer defects, reported from a real install that completed successfully and produced an application that would not start.

### Fixed — the installer shipped one file out of eight
It copied `GunWall.exe` and nothing else. **A .NET single-file WPF publish is not actually a single file:** the native libraries stay beside it — `D3DCompiler_47_cor3.dll`, `PenImc_cor3.dll`, `PresentationNative_cor3.dll`, `vcruntime140_cor3.dll`, `wpfgfx_cor3.dll` — along with an `Assets` folder. Without them the process cannot start at all.

The installer completed happily, wrote its uninstall entry, and left a broken application. Now wildcarded over the whole publish output, `.pdb` and `.xml` excluded — wildcarded rather than listed, because a list of five DLL names is a list to forget the sixth of.

### Fixed — the uninstaller never checked whether the teardown worked
This is the worse of the two.

`[UninstallRun]` runs a command and **ignores its result**. So if `--unblock` had failed — a corrupt binary, missing dependencies, elevation refused — the uninstall would have continued and deleted the only thing capable of undoing the damage, leaving a machine filtering in the kernel with nothing installed to stop it.

That is precisely the failure the installer exists to prevent, and it was implemented in a way that could not detect it. **Ironically it would have failed on this very build**: the broken install could not start, so its teardown could not have run, and nothing would have said so.

Replaced with `InitializeUninstall`, which reads the exit code — 0 clean, 1 filters remained, anything else a failure to run — and on failure **stops and asks**, spelling out that the filters will keep enforcing after GunWall is gone.

### Changed
- `PublishDir` now defaults to the standard local publish folder, so pressing Compile in the Inno Setup IDE works with no arguments. Anyone else passes `/DPublishDir`, and the existing compile-time guard names the problem if they forget.
---

## [0.99.108] — 2026-08-16

### The installer script no longer assumes the repository layout
It read the published executable from a path hard-coded to the repo's own
`bin\x64\Release\...\publish\win-x64`. Anyone using the Visual Studio publish
dialog picks their own folder, so for them it simply would not compile — which is
everyone except whoever wrote it.

`PublishDir` and `OutDir` are now preprocessor parameters with the repo path as the
default:

```
iscc /DPublishDir="C:\Users\You\Downloads\1.Gunwall-Installer\x64" tools\installer\GunWall.iss
```

It also **fails at compile time with a readable message** if `GunWall.exe` is not
in that folder, rather than building an installer around a missing file.

### Note — Inno Setup version
The header said 6. **7.1.0 was released on 12 August 2026**, four days before this
build, and was not in the author's knowledge. Corrected to 7.x, with a note that
6.3 or later also compiles it, since `ArchitecturesAllowed=x64compatible` is the
only version-sensitive directive in the file.
---

## [0.99.107] — 2026-08-16

0.99.106 confirmed: `GeoIP: 532,785 IPv4 ranges, 181,347 IPv6 ranges loaded`, the gateway identified as **Router (gateway)** rather than guessed at, a NetBIOS name recovered where reverse DNS had none, and randomised MACs named.

### Added — an installer, for one reason
`tools/installer/GunWall.iss`, built with **Inno Setup 7.x** (6.3 or later also compiles it), which is free and open-source. Convenience is **not** the reason it exists.

GunWall's filters live in the Windows kernel and are marked persistent, so they keep enforcing after the application is closed, crashed or deleted. **Deleting the folder leaves a machine filtering traffic with nothing installed to manage or explain it** — the worst failure this project has, and one a portable build cannot fix on its own.

The uninstaller runs `GunWall.exe --unblock` **before removing a single file**: every filter torn down, the sublayer cleared, the hosts file and adapter DNS restored. Everything else — shortcuts, Add/Remove Programs, upgrade in place — is incidental.

It also:
- **Never touches the profile on upgrade.** It lives in ProgramData precisely so replacing the application does not disturb it, and the installer honours that.
- **Asks before deleting the profile on uninstall**, defaulting to keeping it, so a reinstall restores the user's rules. Deleting it silently would be indefensible; keeping it silently would leave data on a machine someone believes is clean.
- **Offers run-at-startup checked**, because filters persist while nothing can prompt — a new program is then correctly denied and simply fails, with nothing on screen explaining why. Running at startup is what keeps the deny-with-a-prompt contract intact across a reboot.

**A bug caught before it shipped:** the first draft gated the running-instance check on `CheckForMutexes('GunWallSingleInstance')`, a mutex GunWall does not create. It would have returned false every time, and the installer would have tried to overwrite a running executable — failing at the file copy, after the uninstall entry was already written. Checked against the source rather than assumed, and replaced with a process-name test.

### Added — the update check finds the installer
It reported the releases page, which is a correct answer and a poor one: it asks someone to work out which of several files they want, and the wrong choice is a firewall that does not upgrade cleanly. It now resolves the release's `-setup.exe` asset, falling back to the page when a release carries none.

### Fixed
- **Diagnostics reported only the IPv4 range count.** A single `ranges=532,785` that silently means "IPv4 only" is the kind of half-truth this log exists to eliminate. Now `rangesV4=` and `rangesV6=`.

### Docs
- The README stops hedging. GunWall is described as usable as your firewall, with the recovery paths verified against the kernel rather than against its own reporting, and the remaining beta caveats stated as what they are: one architectural item, no signing by choice, and a small number of test machines.
---

## [0.99.106] — 2026-08-16

### Network scan
The reported scan showed nine devices, **one hostname**, and the router labelled *"Linux / macOS / Android"* — technically right, since OpenWrt is Linux, and useless.

- **Gateways are now identified from the routing table** and shown as **Router (gateway)**. The machine already holds this fact; a fact beats an inference wherever one is available. The TTL guess is overridden for those rows.
- **NetBIOS name lookup** when reverse DNS returns nothing. A PTR record only exists if the router bothered to publish one — on a home network it usually did not — whereas Windows machines, NAS boxes and printers all answer a node status query about themselves. The query is 50 bytes built by hand and **every length in the reply is bounds-checked before it is read**, because a reply is unauthenticated data from an unknown device on the local network.
- **Randomised MACs are named as such.** Bit 1 of the first octet is the locally-administered flag, so this is computed from the address rather than looked up. Every modern phone randomises its MAC per network, which is why vendor lookups return nothing for them — and *"Randomised MAC"* explains that, where a blank cell reads as a failure rather than as a privacy feature working correctly.

Vendor-from-OUI is deliberately **not** included. It needs a real lookup table, and writing thirty OUI prefixes from memory is precisely the kind of recalled data this project does not ship. It stays on the roadmap as needing a downloadable file.

### IPv6 GeoIP
The GeoIP table was IPv4-only, so **every IPv6 destination resolved to nothing** — the map, the country tables and the Connections `LOCATION` column all under-reported by however much of a machine's traffic happens to be v6.

A parallel 128-bit table now loads from the same CC0 iptoasn dataset. `UInt128` rather than a pair of `ulong`s: it compares correctly without hand-written carry logic, and a 128-bit comparison split across two words is the kind of arithmetic that is wrong once and then wrong forever in a table nobody re-reads. Verified against real Cloudflare and Google prefixes.

The v6 download fails **softly**: if it cannot be fetched the v4 table is kept and the log says so. Losing v6 coverage means some destinations show no country; losing v4 as well would mean almost none do.

**A bug caught while wiring it:** the v6 lookup was placed behind `if (!Loaded)` — a v4 flag — so a machine holding only the v6 table would have resolved nothing while reporting a loaded database. The v6 path is now independent.
---

## [0.99.105] — 2026-08-16

0.99.104 confirmed on hardware: 208/208 filters, zero errors, every rule pointing at a real file.

### Added — Reset settings to defaults
Under *Settings → Reset firewall*, beside *Remove all GunWall filtering*, because the two were easy to confuse and only one of them is destructive to the ruleset. The wording carries that difference rather than the button label alone: **rules, custom rules and blocklists are kept, and filtering is not touched.**

Implemented **by field kind, not by listing setters**. A hand-written list of thirty-odd preferences is a thing to forget, and the one forgotten is the one the user was trying to reset. Collections hold rules, filter ids, known apps and saved adapter DNS, so they are preserved wholesale; scalars are preferences and return to a fresh `StoreData`'s values. 35 preferences reset.

Six scalars are **state, not preference**, and are named explicitly: `StrictMode` and `LockdownEngaged` — resetting those would silently switch protection off from a button captioned "reset settings" — plus `DnsRedirectActive`, the VirusTotal key, the chosen blocklist path and the live gaming session.

**The first draft of that list was wrong**, and a simulation against the real `StoreData` caught it: it guarded `CustomListPath`, which does not exist, while the real `CustomBlocklistPath` sat in the reset set and would have taken the user's chosen list file with it. A keep-list entry that matches no property protects nothing and does so silently, so the code now logs any entry that names nothing.

### Added — likely OS in the network scan
The scan pings every address to force an ARP exchange, and **the reply was being thrown away**. It carries the sender's remaining TTL, which is the one identifying signal in that exchange that costs nothing to collect.

Common stacks start at 64, 128 or 255 and each hop subtracts one, so rounding up recovers the original: **Linux / macOS / Android**, **Windows**, or **Router / embedded**. On a LAN the hop count is zero or one, which makes it reliable enough to show.

It is a guess and is labelled *LIKELY OS*. TTL can be changed by policy, a hardened host may lie, and 64 covers four operating systems — so the label names the family it can actually distinguish rather than inventing precision. Anything unrecognised shows **blank**, not a nearest match: a confident wrong answer about what is on someone's network is worse than an empty cell.

### Note — an honest limitation in the reset
Theme, interface scale and font are re-applied immediately. The remaining settings controls are populated once during startup and there is no routine to repopulate them, so the dialog says plainly that a restart is needed for those checkboxes to show their new values — the settings themselves are already saved. A reset whose own settings page disagrees with it would be worse than one that asks for a restart.

### Roadmap
- **Richer network scan** — remaining: vendor from the MAC OUI, open-port fingerprinting for a more specific OS answer, and NetBIOS/mDNS names for devices with no reverse-DNS record.
---

## [0.99.104] — 2026-08-15

### Updates no longer destroy the user's configuration
The profile was stored in the application's own folder. That reads as "portable" and behaves as **"deleted on every update"**: publishing a new build over the same directory, or unzipping a new version beside the old one, loses every allow and block decision ever made. On a firewall that means every application is asked about again from scratch — and anything that does not prompt is silently denied.

- **Default is now `%ProgramData%\GunWall`**, which survives replacing the executable. ProgramData rather than LocalAppData because GunWall always runs elevated and its rules apply to the whole machine, not to whoever launched it.
- **Portable mode is now deliberate**: create `portable.txt` next to `GunWall.exe` and the profile lives beside it again. Opt-in, because the cost of getting this wrong by accident is the user's entire configuration.
- **Existing profiles are migrated once**, on first run. Guarded on the destination being empty, so it cannot overwrite decisions made since — and it **copies rather than moves**, so rolling back to an older build still finds its data where it left it.
- `DiagnosticLog`'s own fallback path follows the same rule, or the earliest startup lines would be written to a folder the diagnostics bundle never reads.

### Connection arcs are opaque
The arc alpha ran `0x46..0x96` by traffic share, so the quietest arcs sat at **1.45:1** against the newly-lightened land — barely above the contrast the map itself was just fixed for, and faintest for exactly the connections someone is most likely hunting for. **Faint does not read as "less traffic", it reads as "not there".**

Volume is already carried by the destination dot, whose radius grows with share. Encoding the same fact twice bought nothing and cost legibility, so the arc is a constant readable line and the dot remains the single volume signal. Thickness still varies slightly, which is a hint rather than the whole message.

### Added
- `profile-path`: the profile must default to a shared location, portable must be opt-in via a marker, the legacy profile must be migrated, the migration must not overwrite a newer profile or move rather than copy, and the log path must agree. Shown to fail on all five.

### Roadmap
- **Complete IP and country coverage** added, with the three causes found: the bundled GeoIP table is IPv4-only so every v6 destination resolves to nothing; the map draws only the top ten countries; and addresses outside the 532k ranges render blank rather than as "unknown".

  Also recorded there: switching a VPN's exit country will not change the map, and that is correct — it plots where traffic is going **to**, not the tunnel it travels through.
---

## [0.99.103] — 2026-08-15

0.99.102's regression test passed on hardware: packet log verdicts read correctly on ordinary traffic, 144/144 filters, zero errors.

### The connection map was not faint, it was invisible
Reported as "almost blends with the theme". Measured against the card it sits on:

| | Land | Card | Contrast |
|---|---|---|---|
| Dark | `#171A1E` | `#101215` | **1.07:1** |
| Light | `#F4F5F7` | `#FAFBFC` | **1.05:1** |

A surface at 1.05:1 is not a subtle shape. It is one flat colour with a shape drawn on it in the same colour.

- **Dark:** land `#2A303A` (1.41:1), coastline `#454F5C` (1.60:1 against the land)
- **Light:** land `#D2D9E2` (1.37:1), coastline `#9FA9B7` (1.67:1)

**And the coastline was never drawing at all.** `StrokeThickness="0.4"` inside a 1000×500 Grid in a Viewbox capped at 320px is scaled to roughly 0.64x — a quarter of a pixel. The stroke was chosen at design size and never checked against the size it renders at. Now 1.5, which lands just under a pixel.

Both thresholds are deliberately modest. This is a backdrop with live markers and arcs drawn over it; a map that competes with its own data is its own kind of failure.

### Added
- `map-contrast`, which **computes** the ratios from the palettes rather than comparing against fixed values, so changing a card background is caught as readily as changing the map. It also multiplies the stroke by the Viewbox scale and rejects anything that lands under a pixel.

  Shown to fail on five defects: each theme's original land colour, a coastline collapsed toward the land, the sub-pixel stroke, and — the one worth having — a **background** change that swallows a perfectly good map.

### Note
Both of the author's first colour choices were rejected by this check after it was written: light land at 1.26:1 and a 1.1px stroke landing at 0.70px. The values shipped are the ones that passed, not the ones that looked right in a hex editor.
---

## [0.99.102] — 2026-08-14

### The packet log now records what happened, not what GunWall would have decided
Its verdict came entirely from `ExplainVerdict` — GunWall's own rule evaluation. So a connection **Windows Firewall, an antivirus or a VPN client had just discarded appeared as `Allowed`**, because GunWall's rules would have allowed it.

That is the screen three separate investigations here depended on. *"Watch the packet log and press Update"* could never have distinguished "GunWall is blocking this" from "something else is" — the exact question that cost days on Kaspersky, on the DNS return path, and on the GitHub push.

The kernel's real verdict was already arriving on every event and being thrown away:

```csharp
ConnectionEvent?.Invoke(new Event(..., /*dropped*/ false, /*direction*/ 0));
```

It is now read, and where the two disagree the **disagreement is reported**:

- Kernel dropped it, GunWall would not have → **"Blocked by something else - not GunWall"**
- GunWall holds a blocking rule, kernel let it through → the reason gains *"kernel allowed it - filter may be missing"*, which means a filter is absent or outranked

### Done without new interop
The original comment here was right to refuse to marshal `FWPM_NET_EVENT1`: its union layout varies by OS version and a wrong offset dereferences garbage. That refusal stands.

Only the `type` integer is read — 4 bytes at the offset immediately after the header, a layout this file already depends on being correct, since the same header yields valid app paths, addresses and ports on hardware daily. **No pointer is followed**, so the worst case is a wrong number rather than an access violation. The offset was checked arithmetically (88 bytes on x64), and a value outside the enum range is refused rather than believed — claiming a drop that did not happen is worse than missing one.

This also replaces the planned discard-layer work, which would have needed two new layer GUIDs. Same diagnostic outcome, no new kernel surface. The remaining half — attributing a drop to the specific filter that caused it — does need the union, and is left open rather than rushed.

### Added
- `kernel-verdict`: the verdict must be read, the union must **not** be marshalled, no pointer may be dereferenced, the range bound must exist, and the disagreement must reach the log. Shown to fail on all four — including on the dangerous shortcut of marshalling the union.
---

## [0.99.101] — 2026-08-13

### Domain blocks are now scoped to the application that asked
Every problem this project chased for a fortnight came from one decision: a **name**-based block enforced **globally** at the address layer. It took Kaspersky's updates and GitHub Desktop offline, forced the 0.99.87 retreat that gave away real enforcement, needed the 0.99.99 veto to partly recover it, and still could not win against a CDN.

A connection carries the executable that made it. So a blocked name is now enforced as *"**this application** may not reach that address"* rather than *"nobody may reach that address"*.

Scoped to one process, the filter carries **no collateral at all**. A tracker a browser fetched cannot affect an antivirus, because the filter names the browser. That dissolves the class rather than mitigating it:

| Case | Before | Now |
|---|---|---|
| msedge → scorecardresearch on an Akamai edge | declined, tracker not blocked | **msedge blocked**, nothing else affected |
| brave → cloudflareinsights on a Cloudflare edge | declined, tracker not blocked | **brave blocked**, nothing else affected |
| Process unknown, address serves one name | global block | global block, unchanged |
| Process unknown, address shared | declined | declined, unchanged |

**The enforcement 0.99.87 gave away is fully back for every case where the process is known** — which is the common case — and the sharing veto now only guards the global fallback, reached only when the process cannot be identified.

Both address families, reusing the per-app range filters already proven on hardware. Keyed by (app, address), so a second application reaching the same blocked name gets its own filter instead of being silently covered by the first one's.

### Also fixed
- **The teardown learned the new key prefix.** `ClearDomainReactiveBlocks` removed only `domainblock|` entries; without `appdomainblock|` it would have left one filter per (app, address) pair behind on every blocklist edit — the exact way 843 orphans accumulated, arriving by a new route.

### Added
- `allow-level` extended: the app-scoped block must exist, must be attempted **before** the global one, and the teardown must remove it. Shown to fail on each — including on the ordering being reversed, which is the whole point of the change.

### Note — two scope errors in one check edit
The new assertions borrowed `mw` and `fm3` from other checks' local scope and died with `NameError`. The runner surfaced that as a crash rather than a failure, which is at least loud — **a check that cannot run is not a check that passes** — but it is twice in one edit, and the sixteenth and seventeenth time this session a check has not done what it claimed.
---

## [0.99.100] — 2026-08-13

### Domain blocking was IPv4-only and said otherwise
Reported as "my website is on the blocklist and loads normally." The log said it had been blocked:

```
18:52:20.817  Blocked domain enforced: www.ox1de.xyz -> 172.67.171.67
18:52:42.082  Blocked domain enforced: www.ox1de.xyz -> 104.21.29.21
```

Both true, both IPv4, and the site is on Cloudflare with AAAA records on a machine with working IPv6. **The browser connected over IPv6, which was never blocked and never even considered.**

Three separate places dropped it, and all three had to be fixed for any of it to work:

- `AddGlobalRemoteIpBlock` returned an empty list for any IPv6 address — while the caller logged `Blocked domain enforced` regardless.
- `IsPublicUnicast` returned false for every IPv6 address, so the enforcement loop skipped v6 connections before the engine was ever asked.
- `DnsObservations` tracked names per address for IPv4 only, so the sharing veto saw "nothing known" for a v6 address — and **nothing known reads as not shared**, which would have let a v6 CDN edge be blocked outright.

Same failure class as the IPv4-only port rules fixed in 0.99.80, and the worse half of the pair: a rule that does not apply is visible, a rule that applies to one address family is not.

The IPv6 filter is derived from the existing per-app v6 range block by removing one condition, rather than written fresh — that layout is already proven on hardware and nothing about the `FWP_V6_ADDR_MASK` marshalling is new or recalled.

`IsPublicUnicast`'s v6 branch rejects multicast, the unspecified address and IPv4-mapped forms; `Classify` already rejected loopback, `fe80::/10` and `fc00::/7`. Verified against all seven cases.

### A limitation worth stating plainly
Even with v6 covered, blocking a CDN-hosted domain by address is a losing race — Cloudflare rotates addresses, and GunWall can only block what it has observed. `www.ox1de.xyz` produced two different IPv4 addresses within two seconds. Address-layer blocking suits trackers on stable hosts; it will never reliably stop a large site behind a CDN. The roadmap item on preferring the application layer is the real answer.

Also: pressing **Apply blocklist** tears down every domain-derived filter (`Blocklist changed: removed N`), so each edit restarts the observation from nothing.

### Added
- `allow-level` extended: the engine must handle `InterNetworkV6`, `IsPublicUnicast` must classify it, and a per-address v6 name set must exist. Shown to fail on all three.

### Note — fourteenth check to not test what it claimed
The v6 name-set assertion searched for the bare string `_v6Names`, which still matched after the field was renamed to `_v6NamesX`. It now tests the declaration.
---

## [0.99.99] — 2026-08-13

Both remaining user-facing gaps.

### Recovered the enforcement 0.99.87 gave away
That release stopped a real disaster — one tracker name kernel-blocking a Cloudflare edge took Kaspersky's updates and GitHub Desktop offline for days — by refusing to block **any** address seen serving more than one name. It also spared a host serving two tracker names, which is precisely what a blocklist exists to stop.

The question was never "is this address shared" but **"is it shared with anything the user wants to keep."** Every name seen on the address is now tested against the blocklist, and the address is blocked only when they are all blocked. One name the user has not asked to block vetoes it, because that name is the collateral.

Two guards on top:
- **Saturation.** The per-address name set is capped, so a busy CDN edge stops recording once full. At that point "every name here is blocked" is unprovable rather than true, and an incomplete answer must not read as a positive one — the same mistake as reading an unloaded store as an empty one.
- **No blocklist test available** vetoes too. An unanswerable question is never "not blocked".

Simulated against the real incident: a dedicated tracker host is blocked again, a host serving two blocked trackers is blocked, and both the Akamai and Cloudflare edges still decline — naming `ksn.kaspersky.com` and `github.com` as what they would have cut off.

### Made it visible
A withheld block was a log line. Now it raises an Alert saying which service would have been cut off and that the domain is still blocked at the DNS layer. **Someone who blocks a domain and then watches traffic to it continue is owed the reason** — especially when the reason is a decision GunWall made on their behalf.

### Added the allow level
`@@example.com` in the blocklist box permits a name even when a category or preset blocks it. Borrowed from the syntax every adblock list already uses, so the existing text box gains a second level without a second control and without anyone learning a new convention.

This is the third level the roadmap asked for. A curated preset is 99,557 entries and was all-or-nothing: one entry breaking one site meant turning the whole category off. Allows are tested **before** blocks — a decision the user made deliberately and later should not be overruled by a list — and both levels share one matcher, so `@@example.com` covers `ads.example.com` exactly as a block would.

### Added — checks
- `silent-failure` extended: the shared-address rule must have a veto, a saturation guard, and handling for a missing test. Shown to fail on each, and on removing the sharing test entirely.
- `allow-level`: allows must be parsed, tested first, and share the block's matcher. Shown to fail on all three.

### Note — thirteenth check to not test what it claimed
`allow-level` first compared where `_allow` and `_block` were *mentioned*, and found `var set = _block;` at the top of the method — the variable capture, not the test — so it reported the block being checked first on correct code. It now compares where each is tested.
---

## [0.99.98] — 2026-08-13

### Confirmed — the DNS observer survives a recovery run
```
18:22:29.067  App starting (OnStartup).
18:22:29.074  === Emergency unblock requested from the command line ===
18:22:29.205  === Emergency unblock finished (complete=True) ===
18:22:58.706  DNS observer: watching Microsoft-Windows-DNS-Client
```

The launch after the unblock starts DNS watching cleanly. On 0.99.96 it refused and told the user to go and toggle a setting. The unblock also names itself now, so it is no longer mistakable for someone pressing the reset button.

A `netsh` dump taken from the machine afterwards: **9,513 filters present, 4 in GunWall's sublayer** — the self-permit filters reinstalled when GunWall was reopened, and nothing else. The store confirms it: 0 rules, StrictMode false, SelfFilterIds 4.

### Fixed
- **`DNS observer could not start ()`** — a failure with an empty reason, logged during every recovery run. `Start()` returns false there by design; declining is not failing, and a blank parenthesis is not a cause. The caller no longer logs it under the recovery flag.

  0.99.97's comment claimed this path was silent. It was not — the observer was silent and the caller was not, which is the same class of mistake as a comment describing what an API would do if it were kind.

- **The verification instructions were wrong**, and produced exactly the confusion they were meant to prevent. Both the printed output and the README said to expect zero matches for GunWall's sublayer GUID. That is true **before** reopening GunWall; reopening reinstalls four self-permit filters, so a check afterwards finds four and looks like a failure.

  Both now say to check before reopening, and that four after a restart is also correct.
---

## [0.99.97] — 2026-08-13

### Confirmed — the emergency unblock works
Console output and log agree, including the console printing, which was the one part that could not be tested from the development side:

```
18:12:15.715  App starting (OnStartup).
18:12:15.756  Reset: removing 28 tracked filter(s) before the sublayer.
18:12:15.840  Reset: complete - sublayer removed and store cleared.
```

**125 milliseconds**, no window, no session started, store afterwards holds zero rules. The reported test — two apps allowed, Edge left unapproved, force-killed, all connectivity gone, `--unblock`, connectivity restored — is exactly the path this exists for, and it worked end to end.

The startup reconcile also passed three separate force-kill/reopen cycles in the same session: `112 filter(s) ... all accounted for`, `32 filter(s) ... all accounted for`. Nothing orphaned, zero errors.

### Fixed — the recovery run broke the DNS observer
Twenty-three seconds after the unblock:

> `DNS observer NOT started: the previous attempt did not complete... Toggle 'Watch system DNS lookups' off and on to try again.`

The observer sets a marker before touching anything native and clears it once its session is up, so that a crash mid-start is not repeated forever. `--unblock` tripped that guard on every run: the observer began starting at 18:12:15.999, **after** the unblock had finished its work, and the process exited before it completed. From the guard's point of view that is a crash.

So the recovery tool left DNS watching disabled on the next real launch, and told the user to go and toggle a setting. **A recovery tool must not leave the thing it recovered in a worse state than it found it.**

The recovery run now flags itself before anything is constructed, and the observer declines to start under that flag — silently, because nothing is started so nothing needs cleaning up, and because the person reading that output has an offline machine and does not need a second message.

- The unblock also names itself in the log now. Previously its lines were identical to a button press, distinguishable only by the **absence** of a session-started line, which is not something anyone should have to notice.

### Added
- `recovery`: asserts the run flags itself, that the flag is set before construction rather than after, that the observer honours it, and that the run is identifiable in the log. Shown to fail on the shipped bug and on setting the flag too late.
---

## [0.99.96] — 2026-08-12

### Verified — the startup reconcile runs
0.99.95's fix confirmed across two exports covering a force-kill and reopen:

```
18:21:25  Startup reconcile: 4 filter(s) in the sublayer, all accounted for.
18:21:25  Startup reconcile: removed 6 rule(s) whose program no longer exists ...
18:22:17  Startup reconcile: 36 filter(s) in the sublayer, all accounted for.
          Rule targets: every rule points at a file that exists.
          Filter integrity: 36/36 present, missing=0  →  later 100/100, missing=0
```

`0 tracked - declining to act` is gone. The store is loaded when the reconcile reads it, the six stale rules pruned and stayed pruned, and a force-kill left nothing orphaned. Zero errors in both exports.

### Added — `GunWall.exe --unblock`
The force-kill test also produced this, reported plainly: *"my whole internet was gone including VPN."*

That is fail-closed working. It is also the state this project has no answer for: with GunWall not running, nothing can prompt, so a program without a rule fails and says nothing. Reopening GunWall fixes it — **but only if GunWall can still be opened.** If the window will not start, or the folder was deleted, or the person does not know GunWall is the cause, there was no way out at all.

```
GunWall.exe --unblock
```

Tears down every filter, restores the hosts file and adapter DNS, prints what it did, and exits without a window. Aliases `--panic` and `--reset`. It runs **before any UI is constructed**, so a fault in the interface cannot prevent recovery — which is the entire reason it exists. Exit codes: 0 clean, 1 something remained, 2 could not run.

Documented at the top of the README rather than buried in the roadmap, because the person who needs it will be reading on another machine.

### Note
`local-call` flagged `Shutdown` as undeclared — `Application.Shutdown`, inherited, and exactly the false positive documented in that check when it was written. Allow-listed under the existing "inherited instance members" category rather than by adding a bare name, and re-verified afterwards that it still catches a genuine deletion.
---

## [0.99.95] — 2026-08-12

### Fixed — the startup reconcile had never once run
Reported as *"seems to work as intended"*, and the log said otherwise:

```
Startup reconcile: 28 filter(s) in the sublayer but 0 tracked - declining to act.
```

0.99.93 moved the reconcile into `OnLoaded` and set `MarkReconcileReady()` at the top of it, under a comment asserting *"the store is loaded and posture applied by the time Loaded fires."* **That comment was false.** `Initialize()` — which runs `_data = _store.Load()` — is called thirty lines further down the same method.

So the reconcile fired against an empty store on every launch, saw zero tracked filters, and refused to act. Nothing was destroyed, because 0.99.93's second guard caught it — that guard is the only reason 28 live filters survived, and on 0.99.92 the same condition deleted 116. But the feature never ran, for two releases, while printing a reassuring sentence each time.

Two consequences in the reported run: 28 filters are genuinely orphaned in the sublayer, and the six dead rules pruned in 0.99.94 came back, because `PruneDeadRules` shares the gate.

**Readiness is now owned by `Initialize()` itself**, set immediately after the store loads. `MarkReconcileReady()` is gone — nothing outside the manager can claim readiness, because nothing outside it can know. The call site moved below `Initialize()`.

### Added
- `reset-path` now asserts **positionally** that the reconcile appears after `Initialize()` in the startup path, that no external setter exists, and that `Initialize()` sets the flag. The first two fail on the 0.99.93 layout exactly.
- Recorded as trap 2.21.

### Note — twelfth check this session to not test what it claimed
The `Initialize()` assertion was written through a heredoc that over-escaped its regex into a literal backslash. It matched nothing, so it skipped silently and reported success on a tree with the flag removed. It now fails explicitly if the method cannot be located, which is the only version of this that cannot repeat.

### Two checks existed and neither caught this
`reset-path` already asserted the reconcile existed and was called at startup. Both were true. Nothing asserted the **order**, and order was the entire defect — the same shape as trap 2.12, where alignment inside a container was mistaken for a claim on space.
---

## [0.99.94] — 2026-08-11

### The crash test passes
Force-killed from Task Manager with two apps allowed, then reopened:

```
Startup reconcile: 108 filter(s) in the sublayer, all accounted for.
Filter integrity: watch=True, expected=112, missing=0 (112/112 filters present)
Errors this session: 0 distinct, 0 total
```

A `netsh` dump taken between the kill and the reopen shows **exactly 108** filters in GunWall's sublayer — the same number the reconcile then accounted for. Windows' view and GunWall's view agree to the filter. `missing=0` is the line that read `missing=112` one release ago.

### Added
- **Rules whose program no longer exists are dropped at startup.** That machine carried six at once — Edge WebView, GitHub Desktop 3.5.12, OneDrive, OneDrive.Sync.Service, Kaspersky 21.25 and FileCoAuth — all left behind by applications updating into versioned folders. They accumulate forever, they read as working rules in the list, and applying one throws `FwpmGetAppIdFromFileName0` / `ERROR_FILE_NOT_FOUND` at whoever pressed the button. That is the dialog reported two releases ago.

  **Only rules holding no filters are removed.** One that still holds filters is enforcing something and is left to be looked at, which also spares a path that is merely unreachable for a moment — a removable drive, a network share. The cost of a wrong removal is an application being asked about again; the cost of leaving one is a line in a log. The conservative half of the test is the important half.

  Simulated against all six real cases plus a live rule, a pseudo-process and a detached-drive path: six pruned, three kept.

### Added — checks
- `reset-path` asserts the no-filters condition on the prune. Shown to fail without it.
---

## [0.99.93] — 2026-08-11

### Fixed — 0.99.92's startup reconcile disarmed a protected machine
The crash test worked, and it found a regression introduced one release earlier.

```
Startup reconcile: 116 filter(s) in the sublayer, 0 tracked - removing 116 orphan(s)
Filter integrity: expected=120, missing=112 (112 of 120 filters MISSING)
```

The kernel held 116 filters correctly — persistent, as designed, surviving the kill. The reconcile ran **from the window's field initialisers, before the store had loaded**, read `0 tracked`, concluded every live filter was an orphan, and deleted the lot.

This exact risk was identified while the code was being written and dismissed in a comment as *"correct behaviour too"* if the store were lost. It is not. **An empty answer from a component that is not ready is not an answer**, and a firewall that disarms itself because it briefly could not read its own notes is worse than one that leaves an orphan behind.

Two guards, because either alone would have prevented it and neither alone is enough:

- **Readiness.** The reconcile now runs from `Loaded`, after the store is read and posture applied, and refuses outright until told it is ready. Ordering was the whole bug.
- **Zero tracked.** Nothing tracked against something live means this component cannot tell the two apart. It says so and touches nothing. The reset path is unaffected — there the user has explicitly asked for everything to go.

Simulated against the real numbers: the 116/0 case now declines, and the genuine 847/4 case still removes 843.

### Added
- `reset-path` asserts both guards. Shown to fail with either removed.
- Recorded as trap 2.20.
---

## [0.99.92] — 2026-08-11

### Confirmed by Windows, not by GunWall
A `netsh wfp show filters` dump from the repaired machine: **9,435 filters present, zero in GunWall's sublayer, zero mentions of GunWall.** The reset genuinely returned the machine to Windows defaults, and that is Windows saying so.

The same dump verified the XML parser written for 0.99.91, which until now had only been checked against documentation. Real output confirms `<item>` entries carrying `filterId`, `subLayerKey` and `filterKey` — and that custom sublayers render as a **braced** GUID while well-known ones render as symbolic names like `FWPM_SUBLAYER_MPSSVC_WF`. The parser's `.Trim('{','}')` handles the braces; the symbolic form never matches a custom GUID, which is correct. Verified against 9,435 real records rather than assumed.

### Added — orphans can no longer accumulate
0.99.91 made orphaned filters **recoverable**. That is not the same as impossible, and the difference is what cost this project a week.

GunWall now reconciles the kernel against its own store **at every startup**: every filter in its sublayer that the store cannot name is removed. The sublayer belongs to GunWall alone, so anything in it without an id is by definition something GunWall installed and lost track of.

The scale this prevents, from the machine that found it: **843 orphans against 4 tracked filters.** Every reset before 0.99.81 discarded the ids first and then failed to delete the sublayer, orphaning the entire filter set — and being PERSISTENT they survived every reboot and every protection toggle. They blocked an antivirus's updates and a git client for days while every diagnostics bundle truthfully reported zero errors, because GunWall was reporting on the four it knew about.

An orphan now survives at most until the next launch. Runs off the UI thread.

### Added
- `reset-path` asserts the reconcile exists **and** is called at startup — a method nobody calls is the state that let 843 accumulate.

### Note
That check first tested for the bare method name, which still matched after the method was renamed to `ReconcileOrphanFiltersX`, because the old name is a substring of the new one. Tenth time this session a check matched the neighbourhood instead of the thing. It now looks for the declaration.
---

## [0.99.91] — 2026-08-11

### Remove all filtering now returns the machine to Windows defaults
The remaining gap was orphaned filters: ones GunWall installed and later lost the id for — a crash between installing and saving, or a store cleared before its filters were deleted. They are PERSISTENT, so they keep filtering forever, survive reboots, and cannot be named by anything. That is what `FWP_E_IN_USE` on the sublayer delete has been reporting all along.

This had been described as a limitation rather than fixed, twice. The stated blocker was that reaching them needs `FwpmFilterEnum0`, which means marshalling `FWPM_FILTER0` — a struct with a union and nested blobs whose layout would have to be right first time on a machine this code cannot run on. Trap 2.5 was exactly that mistake with a callback offset and it killed a process silently.

**That blocker was avoidable.** `netsh wfp show filters file=<path>` ships with Windows, writes documented XML, and every filter in it carries its `subLayerKey` and its `filterId`. GunWall runs elevated, so it can ask Windows for the list, match GunWall's own sublayer GUID, and delete each by id with `FwpmFilterDeleteById0` — which was already bound. **No new interop, no struct layout, nothing new at the kernel boundary.** Parsing XML is something this project can verify; guessing a struct offset is not.

The reset now: removes every tracked filter, attempts the sublayer, and if that still reports in-use, asks Windows for whatever is left in the sublayer, removes that too, and retries. The log says which happened.

### Added
- `reset-path` asserts the sweep is wired in, **and** that `FwpmFilterEnum0` has not been declared — so the safe route cannot quietly be replaced by the unsafe one later.

### Note
The check's first version tested for the string `FwpmFilterEnum0` anywhere, and failed on the comment explaining why that route was avoided. Ninth time this session a check matched the neighbourhood instead of the thing. It now looks for a P/Invoke declaration.
---

## [0.99.90] — 2026-08-11

### Fixed — turning the firewall off now actually turns it off
This is the reported bug, and it was exactly as described: *"it is locking but leaving everything locked."*

`SetStrictMode(false)` removed the zero-trust baseline, then removed filters for rules matching `Where(r => r.Status == AppStatus.Allowed)`.

**That predicate skipped precisely the rules whose filters deny traffic.** Every explicitly blocked application kept its block filters. And nine further collections were never touched at all — lockdown, blocklists, blocklist WFP filters, domain-derived address blocks, entity reactive filters, system rules, blocked services, scope filters, and the per-rule lists on blocked entries.

So "off" removed the permits and kept the denials, on a kernel that holds them persistently after the app closes. An off switch that leaves a machine locked by software that is no longer running is worse than no off switch, because the user has been told the problem is over.

Protection-off now sweeps every filter collection the same way the reset does — reflectively over the store, so it cannot forget one and picks up any added later. **The rules themselves are kept**: the user asked to stop enforcing, not to lose their decisions, and re-engaging reinstalls from them.

### Added
- `reset-path` asserts the teardown is a sweep and that the `Allowed`-only predicate has not come back. Shown to fail on the code that shipped.
- Recorded as trap 2.19.

### Confirmed as correct, not a bug
Persistence is deliberate and stays. Every filter carries `FWPM_FILTER_FLAG_PERSISTENT`, so a crash, a close or a reboot with the firewall left on keeps enforcing. That is what a kernel firewall must do. The two intended exits — the posture switch and Remove all filtering — are what must work, and one of them did not.

### Still open — orphaned filters
The reset removes every filter it has an id for. Filters whose ids were lost — a crash between installing and saving, or a store cleared before its filters were deleted — stay in the sublayer permanently, which is why the sublayer delete reports `FWP_E_IN_USE`. Clearing those needs `FwpmFilterEnum0`, and `FWPM_FILTER0` has to be verified against win32metadata before it is marshalled. **That struct layout will not be authored from memory** — trap 2.5 is exactly that mistake and it killed a process silently.
---

## [0.99.89] — 2026-08-11

0.99.88's two fixes worked: the WFP failure is now logged (`Errors this session: 1 distinct, 1 total`, with the stack) and `Rule targets:` reports. The dialog you saw is the new message doing its job — it was just aimed at the wrong cause.

### Fixed
- **The prompt can outlive the program it is about.** `update` is GitHub Desktop's Squirrel updater: it copies itself into a temporary folder, connects, and deletes the copy when it finishes. Answering the prompt after that asks the kernel to build a rule for a file that has gone — `ERROR_FILE_NOT_FOUND`.

  The path is now checked **before** the WFP call rather than after it throws, and the message says what happened: the program has already closed, nothing was blocked that would not have been blocked anyway.

- **`Rule targets:` reported `System` as an orphan.** `System` and `Idle` are kernel identities with no file behind them, and rules for them are valid — WFP accepts them. A check reporting a fault in something working correctly.

### Fixed — the reset now removes everything GunWall changed
A button captioned *"removes every filter GunWall has created… run this before uninstalling"* was leaving two system changes in place:

- **The hosts file.** Blocklist categories are written there as `0.0.0.0` entries. Left behind after an uninstall, the machine keeps blocking those domains with nothing installed to explain it or undo it.
- **Adapter DNS servers**, if the DNS redirect was ever used. Left behind, the PC keeps pointing at a resolver that is no longer running — a machine with no working DNS at all.

Both were recorded and reversible. Neither was being reversed. The reset now clears the hosts block, restores every saved adapter, and flushes the DNS cache, logging each.

### Added
- `reset-path` asserts the reset clears the hosts file and restores adapter DNS. Shown to fail on both.

### Note
The hosts check first tested for `HostsFileService` anywhere in the reset — which `FlushDns` satisfied while the clearing call was gone. Seventh time this session a check matched the neighbourhood instead of the thing.

### Still open — Kaspersky
Not explained. `avp.exe` 21.26 allowed with four filters, strict mode on, no blocklists, no system rules, no domain blocks, 104/104 filters present. Nothing in the export accounts for it, and the packet log is the only place that names a blocked connection's process and reason.
---

## [0.99.88] — 2026-08-10

### Correcting 0.99.87's diagnosis
The shared-address defect was real and worth fixing, but it is **not** what is still breaking Kaspersky. The bundle shows `domainblock` entries: **0**. Those blocks were already gone and the machine is still broken, so 0.99.87's account was incomplete and stated with more confidence than the evidence carried.

### What the bundle actually shows
Two rules pointing at executables that no longer exist:

| Rule | Path | Filters |
|---|---|---|
| `avp` | `Kaspersky Lab\Kaspersky 21.25\avp.exe` | **0** |
| `GitHubDesktop` | `GitHubDesktop\app-3.5.12\GitHubDesktop.exe` | **0** |

Both applications updated into new versioned folders — 21.26 and app-3.6.3, which have working rules with four filters each. The old entries stayed behind, list as **Allowed**, hold **no filters**, and throw `FwpmGetAppIdFromFileName0` with `0x00000002` (`ERROR_FILE_NOT_FOUND`) the moment anything tries to apply them. That is the error dialog.

### Fixed
- **An error dialog that the diagnostics denied.** `Allow_Click` showed the WFP failure and never logged it, so the bundle read `Errors this session: 0 distinct, 0 total` while the user was looking at an error. An error worth interrupting someone for is worth recording.

- **The message named an API instead of a problem.** `FwpmGetAppIdFromFileName0 failed with code 0x00000002` now reads as what it means: the file this rule points at no longer exists, the application probably updated into a new folder, remove the old entry and allow the current one.

- **Orphaned rules are now reported in every bundle.** `Rule targets:` lists any rule whose executable is missing, with its path and filter count. Two of these sat in a bundle looking exactly like working rules — allowed, present, and inert.

### Still open
Kaspersky's update failing is **not yet explained**. `avp.exe` 21.26 is allowed with four filters installed, strict mode is on, no blocklists are enabled, no system rules, no domain blocks, 136/136 filters present, zero errors. Whatever is blocking it is not visible in this bundle, and the packet log is the next place to look — it names the process and the reason per connection, which nothing in the export currently does.
---

## [0.99.87] — 2026-08-10

**GunWall was the cause.** Kaspersky losing its update service and GitHub Desktop losing sign-in are the same defect.

### The defect
With "Watch system DNS lookups" on, a domain on the blocklist has its resolved address blocked in the kernel — `AddDomainReactiveBlock` → a **global /32 block, for every application, above every application rule**, persisted.

That is correct for an address belonging to the blocked site. On a CDN edge it is catastrophic, because the address answers for thousands of unrelated names. The 12-hour log shows exactly this happening:

| Blocked name | Address | Whose edge |
|---|---|---|
| `analytics.tiktok.com` | 23.211.125.229 | Akamai |
| `sb.scorecardresearch.com` | 13.35.147.107 | AWS CloudFront |
| `static.cloudflareinsights.com` | 104.16.80.73 | Cloudflare |
| `mail-ads.google.com` | 192.178.187.19 | Google |
| `c.bing.com` | 150.171.27.10 | Microsoft |

Kaspersky Security Network and its database updates run on Akamai and CloudFront. GitHub Desktop's sign-in and `objects.githubusercontent.com` sit behind CDN fronts. Both were collateral.

**And allowing the applications could never have helped** — the block is on the destination, so it outranks the application rules the user reaches for. That is why GitHub Desktop stayed broken after being set to Allow.

### Fixed
- **A shared address is no longer blanket-blocked.** GunWall already observed every DNS answer and was discarding what it needed: the map kept one name per address, last writer wins. It now tracks the distinct names each address has served, and `AddDomainReactiveBlock` refuses when an address has answered for more than one — logging the refusal and naming the other names seen there.

  The blocklist still works. Lookups sent to GunWall's resolver still return NXDOMAIN for blocked names. Only the kernel-level address block, the part with collateral, is now withheld where the address is not the site's own.

### Added
- `silent-failure` extended: the sharing test must exist on both sides — the observation store must be able to report it, and the block path must consult it. Shown to fail on the behaviour that shipped.
- Recorded as trap 2.18: enforcing a name-based decision at the address layer.

### Note
This one was not found by a check or by a log line saying "error". Every session reported 0 errors, 0 exceptions, filters intact. **The firewall was working exactly as designed and the design was wrong.** The only trace was six `Blocked domain enforced` lines that looked like the feature succeeding.
---

## [0.99.86] — 2026-08-10

### Confirmed
- **The self-check works.** It fired on its own, twice, without anyone pressing anything, and reported the failure both times. That is the fault that had been invisible across four sessions.
- **Stale state is gone:** `selfCheck=[not run], listening=[stopped]` after stopping. Neither field claims a working resolver any more.
- **The encrypted upstream is healthy:** `ok=2, failures=0, last success 09:37:25Z`. So the resolver resolves correctly and *still* cannot deliver the answer. The two faults were genuinely separate.

### The gap this build closes
The isolation test — the one experiment that separates "GunWall drops this" from "something else does" — was not run, and **the bundle could not have shown it either way, because enforcement posture was recorded nowhere.**

Three sessions of DNS logs, and none of them said whether the firewall was blocking at the time. Every path test result in them is uninterpretable for that reason. That is a worse defect than the bug being chased.

- **Posture is now a line in every export**: protection on or off, lockdown, snooze.
- **Protection transitions are logged** as they happen, so a test done in the middle of a session can be placed against them.
- **The resolver's self-check states the posture inline**, so that single line still means something read months later in a bundle with no memory of what was switched on.

### Added
- `silent-failure` extended: diagnostics must record posture, and `SetStrictMode` must log its transitions. Shown to fail on both.

### Note — this build's check caught its own author
The first version of the posture line put quotes inside an interpolation hole — `$"protection={(x ? "ON (a)" : "OFF")}"` — and `local-call` reported `ON` and `OFF` as undeclared methods. A **false positive**, from the string-stripping pairing quotes left to right.

Left unfixed, and documented in the check instead. Matching C# interpolation properly needs a parser, and the alternative — allow-listing whichever words leak out — is how a check quietly stops failing. Hoisting the branch into a local is clearer code anyway, so the false positive is a nudge rather than an obstacle. Better a check that is honest about its edges than one filed down until it never complains.

### What is still unknown
**Who drops the reply.** GunWall installs no filter matching port 53 — verified against the engine and the manager — so it is unlikely to be the direct cause, but "unlikely" is not "ruled out". The next bundle can settle it in one line.
---

## [0.99.85] — 2026-08-10

**12-hour soak on 0.99.84: 45,921 sample ticks, 0 sample errors, 0 detect errors, 0 exceptions, no benign faults, 239/239 filters present, 22,372 DNS events with 0 parse failures.** The first long run of this project and nothing drifted.

The 0.99.84 wording fix is confirmed in the field: `not attempted this session` printed correctly for a session where Secure DNS was off.

### The finding the soak buried
One line, 12 hours before the summary block:

> `127.0.0.1:53 FAIL resolver RECEIVED this query and SENT a reply, but the reply never arrived - the return path is being dropped`

A **different** failure from the one chased in 0.99.83. Then, the resolver sent nothing because the encrypted upstream was dead. Here it forwards in plaintext, receives the query, sends the reply — `receivedV4=1, receivedV6=1, repliesSent=2, sendFailures=0` — and the reply never reaches the caller.

Note what still worked in the same test: *"DNS-shaped reply from a high port OK"*. A reply from a high port arrives; a reply from **:53** does not. Something is dropping loopback traffic sourced from port 53 specifically. Anything pointed at this resolver would time out on every lookup.

### Added
- **The resolver now checks itself on start.** A moment after binding it runs one real round trip through its own `:53` listener and records whether it answers. Reported as `selfCheck=[...]` in every diagnostics bundle, and a failure is logged as a warning naming the next step.

  **Binding proves nothing.** Across four sessions this resolver bound successfully every time and answered nobody — once because the upstream was dead, once because its replies were dropped — and both were found only because someone remembered to press *Test DNS path* by hand. In between, diagnostics reported a healthy-looking listener. A component that can be broken and still look started should say which it is without being asked.

  Deliberately probes the real `:53` path rather than a raw loopback socket, because a reply from a high port arriving does not prove a reply from `:53` will — which is exactly the distinction that caught this.

### Fixed
- `Stop()` clears the self-check result as well as the listener status, or a stopped resolver would keep reporting that it answers.

### Added — checks
- `silent-failure` extended: the self-check must exist, must be started by `Start()` rather than only by a button, must reach diagnostics, and must be cleared on stop. Shown to fail on each.

### Still unknown
**Who** drops the reply. GunWall's own filters, Kaspersky, or PIA are all candidates and the bundle cannot yet distinguish them. The isolation step is in TESTING.md §6 and takes a minute.
---

## [0.99.84] — 2026-08-09

Clean session on 0.99.83 — 0 errors, 150/150 filters, 22/22 layers, no benign faults, VirusTotal live. Two contradictions in that same log, both inside the diagnostics this thread is about.

### Fixed
- **`dnsRunning=False` and `listening=[127.0.0.1:53 and [::1]:53]` appeared in one export, one line apart.** `ListenerStatus` was assigned when the listener bound and never on stop, so it kept describing a listener that had gone.

  A field describing a live state has to be cleared when that state ends. **A stale value is worse than a missing one, because it is believed** — and this is the third time this week a reading has cost more than it was worth by being confidently wrong: the tracking helper's caveat, the reset comment, and now this.

- **"never succeeded" was printed after zero attempts.** With `ok=0, failures=0` nothing had been tried, which is a different fact from having tried and failed — and the reader looking at that line is asking exactly which one. Now `not attempted this session`, `attempted, never succeeded`, or `last success HH:mm:ssZ`.

### Added
- `silent-failure` extended: `Stop()` must clear `ListenerStatus`. Shown to fail on the version that shipped.

### Note — the DoH failure reporting is still unproven
0.99.83 added per-cause tallies and error text for encrypted lookups, and this session never exercised them: `receivedV4=0, receivedV6=0`, no query reached the resolver, so no DoH attempt was made. The line reads correctly for that state, but correct-when-idle is not evidence. **It has still never been run against a real failure**, and the earlier bundles' `failures=2` remains unexplained.
---

## [0.99.83] — 2026-08-09

Two diagnostics bundles were submitted for "the DNS resolver takes GunWall offline". They contained the symptom and not one word of the cause. This release is mostly about that second fact.

### The finding
`Secure DNS: ok=0, failures=2, plaintextFallback=False` — **zero successful encrypted lookups, ever**, against both `1.1.1.2` and `1.1.1.1`. With fail-closed and no plaintext fallback, a query the resolver cannot answer is dropped rather than answered, which is why `DNS path test` read *"resolver received this query but sent no reply"* and why `repliesSent=0, sendFailures=0` — nothing was ever sent, so nothing could fail to send.

The resolver is behaving as configured. The upstream is not working, and **the bundle does not say why**, which is the actual defect.

### Fixed
- **Every DoH failure discarded its own cause.** `catch { return null; }` swallowed exceptions; `if (!resp.IsSuccessStatusCode) return null;` swallowed the HTTP status; a short body returned silently. Four distinct failure modes collapsed into one integer.

  Now recorded per cause — transport, http, timeout, malformed — with the last error text (innermost exception message, or the actual HTTP status), the first-attempt error when a retry was involved, and the time of the last success. Reported as its own diagnostics line, because a reader who sees `failures>0` has exactly one next question.

- **A query dropped by fail-closed was invisible.** Returning null meant no reply was sent, so `repliesSent` did not move and `sendFailures` did not move — reading exactly as though no query had arrived. Counted now, and stated plainly: *"received and deliberately left unanswered — anything pointed at this resolver saw a DNS timeout, not an error."*

- **A third silent path, found by the check rather than by reading.** `if (http == null) return null;` — if the HTTP client was never built, DoH cannot run at all and nothing said so. That produces `failures=N, cause: none`, the exact shape of report that started this.

### Added
- `silent-failure`: no return from the DoH path may discard its reason, and the reason must reach diagnostics. Shown to fail on the bare catch, the silent HTTP status, the uninitialised client, and on removing the diagnostics line.

### Note — the check's first version had the same blind spot as the code
It anchored its search on `\n\s*return null;`, so a return written mid-line — `if (!resp.IsSuccessStatusCode) return null;`, one of the two paths that actually shipped silent — was never examined. It passed. Sixth time this session a check has needed the real defect run through it before it was worth anything.

The 300-character proximity window is a heuristic and is documented as one in the check: it asks whether a reason was recorded *nearby*, not whether this exact path records one.

### Still unanswered
**Why** the DoH request fails is not yet known — the counters that would say so did not exist until this build. The next bundle should name it: a TLS failure, a refused connection, a timeout, or an HTTP status. Candidates worth holding in mind are GunWall's own outbound to the resolver IP on 443, and PIA, which owns the default route and publishes `1.1.1.1` as its own DNS on its adapter.
---

## [0.99.82] — 2026-08-09

### Verified on hardware
0.99.80's two kernel changes, from the session log rather than from a screenshot:

- `System rule ON: block_smb -> 4 filter(s) installed` — **four, where it was two.** The IPv6 gap is closed: v4 and v6, connect and accept.
- `System rule ON: svc_6to4 -> 2 filter(s) installed` — the raw IP protocol number reaches the kernel. Protocol 41 was previously inexpressible.
- 22/22 kernel layers accepted.

0.99.81's reset fix also confirmed: `Reset: removing 124 tracked filter(s) before the sublayer`, then the honest warning instead of a raw WFP code, then the store cleared. Run twice, worked twice.

### Fixed
- **"An unexpected error occurred: The given key was not present in the dictionary" is no longer shown.** It is a **WPF framework defect, not GunWall code** — the stack has no GunWall frame in it at all.

  `MS.Internal.WeakDictionary` backs `ItemPeersStorage`, which is how `ItemsControlAutomationPeer` remembers the automation peer for each item in a list. Replace the items while UI Automation is walking them and the lookup throws. Open against the framework as dotnet/wpf **#2152** and **#7542**.

  GunWall reaches it more often than most applications because it rebuilds its tables every second. It is now counted as a benign fault — the same treatment already given to sockets aborted by GunWall cutting the network — and appears in the diagnostics summary rather than in a dialog. Nothing was actionable in that dialog, and an "unexpected error" box for a known framework bug teaches people to dismiss dialogs that sometimes matter.

  **The suppression is deliberately narrow:** the exception type *and* a WPF-internal stack frame. A `KeyNotFoundException` from GunWall's own code has neither and still raises the dialog.

### Added
- `fault-suppression`: asserts the classifier checks the type, requires a WPF-internal frame, still counts what it suppresses, and leaves the dialog path intact. Shown to fail on a widened classifier and on a suppression that stops counting.

  Written because this fix is one edit from being harmful. Suppressing `KeyNotFoundException` outright would hide GunWall's own dictionary bugs behind a counter, permanently.

### Note — the error code and the exception were both looked up
`0x8032000A` was verified as `FWP_E_IN_USE` against Microsoft's WFP error-code table rather than inferred from the three neighbouring codes already in the repository. The automation-peer crash was matched against the open dotnet/wpf issues rather than diagnosed from the shape of the stack. Both were guessable. Guessing right and guessing are the same act.

---

## [0.99.81] — 2026-08-09

### Fixed
- **Reset firewall failed with a raw WFP error and left the machine armed.** Reported on 0.99.79: `FwpmSubLayerDeleteByKey0 failed with code 0x8032000A`.

  `0x8032000A` is `FWP_E_IN_USE` — *the object is referenced by other objects, so it cannot be deleted*. WFP does not cascade: the sublayer delete refuses while any filter still references it. The code went straight to that call, and its comment claimed it removed "every filter inside it", which is the one thing the call will not do.

  **The consequence was worse than the dialog.** The exception fired *before* `_data = new StoreData()`, so the reset aborted with the kernel filters AND the saved rules intact — from a button captioned "Run this before uninstalling". Anyone who saw that error, clicked OK and uninstalled would have been left with a machine still filtering traffic and nothing installed to manage it.

  Now: every tracked filter is deleted first, then the sublayer is attempted, then the store is cleared. `FWP_E_IN_USE` is a reported outcome rather than an exception, because by that point everything known has already gone and what remains is an orphan from a crash or an older copy. The dialog says which of the two happened instead of always claiming success.

- **The filter ids are gathered by walking the store, not by listing the collections.** There are ten of them — lockdown, strict, self, blocklist, system rules, scopes, blocklist WFP filters, entity reactive, blocked services, plus the per-rule lists on two rule types. A reset that forgets one leaves filters behind and fails in exactly the same way, and a hand-written list is a thing to forget. A walk cannot, and it picks up any collection added later without this method being touched.

### Added
- `reset-path`: asserts filters are deleted before the sublayer, that the store is cleared after the kernel work, and that `FWP_E_IN_USE` is handled. It also asserts the **precondition of the walk** — that every `ulong` in the persisted model is a filter id. If a non-filter `ulong` is ever added to the store, the sweep would hand it to `FwpmFilterDeleteById0` as though it were a filter, so that is checked rather than trusted to a comment. Shown to fail on all three.

### Note — the error code was verified, not recalled
`0x8032000A` was looked up rather than remembered, per the working agreement on WFP constants. Three neighbouring codes were already defined in the repository and consecutive, which made the inference easy and would have been enough to be wrong quietly. Recorded as trap 2.17: a comment on an interop call must state what the call does, not what the caller wanted.

---

## [0.99.80] — 2026-08-09

Back to the roadmap: **quick rule toggles**, the one remaining ☐ item in kernel hardening that did not need a privilege split first. Building it surfaced two defects in the filter path.

### Added
- **Four new entries in the system-rule library.** `Windows Update` (Delivery Optimization TCP 7680, WSUS 8530/8531), `Windows Update peer discovery` (UDP 7680), `Teredo` (UDP 3544) and `6to4 / ISATAP` (IP protocol 41).

  These are `allow` presets, so they sit at weight `0x0B` — above per-app rules and the zero-trust baseline. That is what the allow category is for and also what it costs: the permit applies to every process, not just the one that needed it. The Windows Update description says so outright, and points at allowing the svchost service instead, because a permit the reader does not understand is worse than no permit.

### Fixed
- **The engine could not express a protocol other than TCP or UDP, and failed open when asked.** The mapping fell through to `null` for anything unrecognised — and a null protocol means *no protocol condition*, so the filter matches every protocol on its ports. A preset asking for `41` would not have errored; it would have quietly become a permit for everything.

  Raw IP protocol numbers are now accepted, which is what 6to4 and ISATAP need — they ride directly on IPv4 as protocol 41 with no port of their own.

- **Every port/protocol system rule was IPv4-only.** `AddServiceRule` and `AddPortBlock` added v4 layers and no v6, while every other rule path in the same file — per-app filters, the special presets, custom rules — added both.

  So `Block file sharing (SMB, port 445)` did not block SMB over IPv6. Nor did `Block NetBIOS`, `Block Telnet`, or `Block inbound Remote Desktop`. **A block that covers half the stack is worse than no block, because it is believed.** All now cover both families; expect the filter count to rise accordingly.

### Added — checks
- `preset-protocol`: no preset may name a protocol the engine cannot express, and no rule path may add a v4 layer without its v6 counterpart. Shown to fail on the reverted engine mapping, an invented protocol name, and each of the three v6 removals.

### Note — the fifth check this session to pass on its own defect
The v6 half compared the *set* of layer names within a method. Removing one of two `CONNECT_V6` adds from `AddServiceRule` left another in the fallback branch, the sets stayed equal, and it passed.

Its own docstring warned that counting file-wide would be too coarse "as soon as any method mentioned v6" — and I then made exactly that mistake one scope down. Counting fixed it, but equality then flagged two correct methods, because a v6-only rule like `Block IPv6` legitimately has no v4 pair; only an *unpaired v4* is a defect. And counting per method still hid a third case, since `AddSystemRule` is a switch of independent rules whose v6 surplus absorbed a v6 deletion elsewhere. It now splits on case labels and counts each rule separately.

Four versions of one check. Every one of them looked right, and each was found only by running it against the real defect — which is now five for five this session.

---

## [0.99.79] — 2026-08-09

0.99.78 verified: all six dropdowns read in full, `Never (recommended)` included. Diagnostics clean — 0 errors, 144/144 filters, 22/22 kernel layers accepted, ETW metering now live so Traffic reports measured rather than estimated bytes.

### Fixed
- **The DNS query log's empty state described a mechanism that does not fill it.** It read *"Lookups appear here once GunWall observes them."*

  GunWall was observing: 1,181 DNS events, 472 answers, 204 names known. The log stayed empty anyway, because it lists queries **sent to the resolver on 127.0.0.1**, and the passive ETW observer is a different path entirely. Two mechanisms, one of them named in a message about the other.

  That text was read against a working observer and an empty log, and reported as a bug. There was no bug — the empty state was describing the wrong half of the feature. It now names the resolver path explicitly and says what to change to route lookups through it.

### Notes — two reports from this session, neither a defect

**DNS query log empty.** `receivedV4=0, receivedV6=0` — the resolver is listening on `127.0.0.1:53` and `[::1]:53` and has received nothing. `network.txt` shows why: the Ethernet adapter's DNS is `fdd7:fc08:57bb::1` and PIA's is `1.1.1.1`. Nothing on the machine points at 127.0.0.1, and the resolver never redirects traffic to itself by design. Working correctly; the message describing it was not.

**GitHub push still failing.** Not GunWall, on this evidence. All four git binaries carry Status=Allowed with four kernel filters each installed (`git-remote-https` holds 2387828–31). No custom rules, no IP blocklist, no system rules, and none of the six `Blocked domain enforced` entries mentions GitHub. The stale `app-3.5.12` GitHubDesktop entry has no filters and points at a path that no longer exists after the 3.6.3 update — inert, not a block.

**A consequence worth knowing about, though.** `Blocked domain enforced: static.cloudflareinsights.com -> 104.16.79.73` is a *shared* Cloudflare address. With "Watch system DNS lookups" on and a 99,557-domain preset loaded, blocking a tracker that resolves to a shared CDN IP kernel-blocks that IP for every other service behind it. GitHub's own range (140.82.x) is not shared, so it does not explain this failure — but it is a real collateral risk of enforcing domain blocks at the IP layer, and it will eventually bite something.

---

## [0.99.78] — 2026-08-09

0.99.77 verified. The countdown ran for the first time — `Blocks in 12s`, clear of the Block button, five builds after it was fixed. `DESTINATIONS` and `COUNTRIES` render in full. Diagnostics: 0 errors, 148/148 filters present.

### Fixed
- **Six fixed-width ComboBoxes were narrower than their own longest item**, cutting text mid-glyph with no ellipsis. Found from `Last 5 minut` on the Traffic screen — the *t* sliced in half.

  | Control | Was | Now | Could not show |
  |---|---|---|---|
  | `PopupTimeoutCombo` | 120 | 210 | `Never (recommended)` |
  | `UiZoomCombo` | 150 | 200 | `Extra large (125%)` |
  | `GeoSourceCombo` | 230 | 255 | `Local database (download)` |
  | `UsageWindowCombo` | 140 | 170 | `Last 5 minutes` |
  | `MaxLogEntriesCombo` | 130 | 155 | `1000 entries` |
  | `EntityTypeCombo` | 120 | 130 | `Continent` |

  `PopupTimeoutCombo` is the sharpest of these: **it could not display its own default value.** Four of the six are in Settings, so they were on screen every time anyone changed anything.

  Third instance this week of the same shape — after `LOCATIO` and `DESTINATION`. A control clipped by its own boundary is cut by the layout, not trimmed by its `TextBlock`, so `TextTrimming` never fires and nothing signals that anything is missing.

### Added
- `header-fit` extended to ComboBoxes: any with an explicit `Width` and literal items must fit its longest, with 8px spare. Shown to fail on both widths that shipped.

  **The two numbers behind it are not equally solid, and the check says so.** Per-character cost is derived — `TableFontSize` out of the shared dictionary, glyph advance out of the TTF. The chrome allowance, 49px, is *measured from a screenshot*, because the ComboBox template belongs to WPF-UI and is not in this repository to read. That is called out in the check rather than blended in with the derived figure: if the control library changes, it is the number that goes stale silently.

  My first regex pass over the ComboBoxes reported a DoH selector whose longest item was "Block" — the non-greedy body match was running past closing tags into the next control. Redone against a real XML parse, which found six rather than five and got the names right.

### Note — the GitHub push failure is GunWall working
Not a defect. `git-remote-https.exe` and `update.exe` were both auto-blocked when their prompts timed out at 15s with the default set to Block. `git-remote-https` is the process git actually uses to reach github.com over HTTPS, so the push failed at the network layer with a connect error and no indication of the cause. Also blocked in the same window: `avp` (Kaspersky), `GWCtlSrv`, `LockApp`, `OneDrive.Sync.Service`, `System`, `GitHubDesktop` (3.6.3).

The 3.5.12 and 3.6.3 GitHub Desktop entries are separate paths, so the pair is legitimate rather than a duplicate-rule bug.

---

## [0.99.77] — 2026-08-09

0.99.76 verified on hardware: Traffic renders its two sections, Connections shows `LOCATION` in full with the inspector open, diagnostics report zero errors across 458 sample ticks and 136/136 filters present. One new defect found in the same screenshots.

### Fixed
- **`DESTINATIONS` in the Traffic apps table was cut mid-glyph.** 110px column against a header needing 108. The final S rendered as a sliver.

  Same failure as `LOCATIO`: a header clipped by the column boundary rather than trimmed by its own `TextBlock`, so `TextTrimming` never engages and there is no ellipsis to warn anyone. Widened to 124. `COUNTRIES` beside it had 3.9px of slack and went to 100.

### Added
- **A `header-fit` check** — every fixed-width column must be wider than its own header, with 6px to spare.

  **The first version of this scan reported nothing wrong on a visibly clipping header.** It used 0.600em per character, the raw font advance. Headers carry `Tracking.Em="0.10"` on top of that, so the real cost is 0.700em — twelve characters of it is 8px more than the guess, which is the entire margin.

  Every number is now read: font size, tracking and padding out of the `GridViewColumnHeader` style, the glyph advance out of the TTF. Shown to fail both on the width that shipped and on a changed tracking value, the second confirming the metric is genuinely read rather than baked in.

  This is the fourth check this session to pass on the defect it was written for. The pattern holds: **a check's first green result is not evidence.** What makes it evidence is running it against the real defect.

### Notes — three things that look like defects and are not
- **The VirusTotal column is empty** because no API key is set (`VirusTotalApiKey` is blank in the config). Working as configured.
- **The metering banner** reads correctly: `EtwMeterEnabled=False`, so per-app byte counts are derived. The banner says exactly that.
- **The countdown still cannot be tested**: `PopupTimeoutSeconds` is 0, which is "Never". The countdown never runs at that setting, which is why five builds have now shipped without it being exercised once.

---

## [0.99.76] — 2026-08-09

### Fixed
- **`CS0103`: `CollapseConnInspector` did not exist.** 0.99.75 deleted it and left two call sites. Restored.

  How it happened is the part worth keeping. The edit replaced a block between two anchors and asserted `old.count("private void") == 2` first. The count was right — and the two were `CollapseConnInspector` and `ConnList_SizeChanged`. The replacement restored only the second.

  **The assertion checked a quantity, not an identity.** Two methods of the right shape is not the same as the two that were meant, so a correct-looking guard passed on a wrong edit. Recorded as trap 2.15.

### Added
- **A `local-call` check** — every bare PascalCase call must resolve to a declaration somewhere in the project. The first check here that looks at C# calling C# rather than XAML.

  Shown to fail on three shapes: the deletion that shipped, a rename with callers left behind, and a rename in another file. Clean baseline: 819 declarations, every call resolves.

- The `element-ref` note has been corrected. It said the gap was covered by the Roslyn pass, which is true and useless — the Roslyn pass is the compiler on the build machine, the far side of the loop this suite runs in front of. Recorded as trap 2.16.

### Note — this check also passed on the bug it was written for, twice
The first version's declaration pattern allowed the return type to be whitespace, so `) CollapseConnInspector(` parsed as a declaration with a blank return type. **Every call site registered itself as its own definition.** It reported "981 declarations, every bare call resolves" on a tree with the method deleted.

Caught only by running it against the real defect. That is the third check this session to pass without testing anything — after `hint-width` measuring a 19-character fragment, and both 0.99.73 checks printing `ok` beside their own `FAIL`.

The pattern is consistent enough to name: **a new check's first result is not evidence.** What makes it evidence is the falsification run, and it has earned its place in the working agreements rather than being one of them by convention.

The second version then missed four real methods with tuple return types — `(ulong h1, ulong h2) Hash(` — because parentheses could not be allowed in the return type without matching call sites again. A separate, tighter pattern handles those.

---

## [0.99.75] — 2026-08-09

Both defects found by reading screenshots sent with "no error found". One of them was mine, from two releases ago.

### Fixed
- **The `LOCATION` header read `LOCATIO`, cut mid-glyph, whenever the inspector was open.** A regression from 0.99.73.

  That release derived the last column's width but floored it at 150px. With the inspector open there are only about 47 logical pixels left, the floor forced 150 regardless, and the column total went past the table's viewport.

  **A floor on the column being grown cannot create room.** It only decides which end the overflow leaves from. And an overflowing column is cut by the scroll area rather than by its own `TextBlock`, which still believes it has all the width it asked for — so `TextTrimming` never engages. That is the difference between a value ending in `...` and a header reading `LOCATIO`.

  The floor has moved to where it can be paid for. `LOCATION` still wants 150, but that want is now satisfied by taking slack from the columns that have it — `PROCESS`, `LOCAL`, `REMOTE`, proportionally to how much each has — while `PID` and `PROTO` never move, being already sized to their content. The last column itself is only ever given what is genuinely left.

  Measured against the two states in the screenshots: inspector closed, `LOCATION` 399px; inspector open, `PROCESS` 164 / `LOCAL` 149 / `REMOTE` 164 / `LOCATION` 150. Total equals the table exactly in both.

- **And past the floors, everything scales rather than overflowing.** At the 1000px minimum window with the inspector open, the floors themselves sum to more than the table — 522 into 319. Floors that cannot be satisfied are overflow with extra steps, so they are treated as preferences: below that point every column including `LOCATION` is scaled to fit exactly. Narrow columns that trim beat a total wider than the table, every time.

- **`TOP COUNTRIES` and `MOST ACTIVE APPS` rendered as two labels over empty space.** The Traffic panel was a plain `Grid` whose fourth row was star-sized, positioned after a fixed 500px map and before two large `Auto` cards. The star row therefore received whatever was left of the viewport — on a normal window nothing, on a slightly taller one about 35px: enough to draw both section labels and not enough for either list beneath them.

  The panel is a `ScrollViewer` now, as `PanelRules`, `PanelSettings`, `PanelSecurity`, `PanelPackets` and `PanelConnections` already were. The row is `Auto` and says so, and the two lists have a height, so they draw their contents or their empty state rather than nothing.

  This also stops the panel clipping its last card off the bottom edge on shorter windows, which it had been doing silently.

### Added
- Three assertions in `last-column`, one of which tests for the **absence** of the pattern that caused this: a `Math.Max(ConnLocationWant, ...)` floor on the growing column. Also that a shrink pass exists at all, and that the past-the-floors case is handled. Each shown to fail on the real defect.
- A `Debug.Assert` in the handler that the column total never exceeds the table.

### Confirmed on hardware
- Chart axis labels sit below the baseline with the trace clear of them — measured: baseline y=707, labels y=710–724.
- The Connections inspector opens and closes on selection without flicker, and `LOCATION` fills the width when it is closed.

---

## [0.99.74] — 2026-08-09

### Changed
- **The Connections inspector collapses again when nothing is selected**, and opens on selection. Reverted as a product decision; 0.99.73 had made it permanent.

  The reason it was made permanent no longer applies. The empty band it was hiding was never really the panel's fault — it was a fixed last column in a resizable table, and 0.99.73 fixed that separately. With `LOCATION` deriving its width, the table stays full whether the panel is there or not. The panel is free to come and go.

- **The transient deselection is now distinguished from a real one.** This was the actual difficulty, and the reason 0.99.72 never closed the panel at all: `RebuildConnList` clears and refills the list every sample, so the selection drops roughly once a second. Closing on that would strobe.

  `RebuildConnList` now raises `_connRebuilding` in a `try`/`finally` for the duration of the refill. `ConnSelected` ignores a null selection while it is raised; the rebuild decides once, after the refill has settled. A row that does not come back — socket closed, or filtered out — is a real deselection and closes the panel.

  `finally` rather than a plain assignment: an exception mid-refill would otherwise leave the guard raised, and the inspector could never close again for the rest of the session.

### Removed
- **`InspPlaceholder`**, and the code touching it. A panel that collapses when nothing is selected has no state in which a placeholder can be seen. It was unreachable markup in 0.99.73 — the same defect it was restored to fix, reintroduced by the fix. Deleted rather than left looking like a feature.

### Added
- Three assertions folded into `last-column`: the `_connRebuilding` guard exists, `RebuildConnList` raises it inside `try`/`finally`, and `ConnSelected` consults it before closing. Each shown to fail on the real defect first.

  Only the guard is checked, because it is the half that is easy to lose. An edit that drops it produces a panel flickering once a second — obvious on screen, invisible to every other check in the suite.

### Docs
- `TESTING.md` restructured into a standing checklist that does not change between builds, plus a short per-build section that does. Sections 5 and 6.

---

## [0.99.73] — 2026-08-08

Three defects found by reading the 0.99.72 screenshots rather than by anyone reporting them. Two share a shape with the bug 0.99.72 fixed.

### Fixed
- **The chart's time labels were inside the plot, with the trace drawn through them.** The series and the baseline were drawn to the full canvas height and the labels placed at `h - 15`. On a 230px canvas the baseline sits at 229 and the label box occupies 215–228, so every dip toward zero crossed the digits — clearest at `-45s`.

  An offset inside the area something else draws into is not a reserved band; it is an overlap written as arithmetic. **Same shape as the connection prompt's actions row in 0.99.72**: alignment within a shared area is not a claim on space.

  A 22px band is now reserved at the bottom. The plot height, the baseline, the cursor line and the label position all derive from one constant, and the raw canvas height no longer reaches the drawing calls.

- **The Connections inspector could never show its placeholder.** `InspPlaceholder` was `Collapsed` in markup, and the only line in the project that touched it — in `ConnSelected` — collapsed it again. Its text had been unreachable since it was written.

  The panel was also collapsed until a row was selected, for a stated reason that was sound about the wrong problem: the list rebuilds by Clear + re-add every sample, so re-collapsing on deselection would have flickered. True, but the conclusion should have been *never collapse it*, not *start collapsed*. The panel is permanent now and only its contents swap.

- **Which is what made half the Connections table empty.** With the inspector collapsed the table ran the full content width while its columns summed to far less: 492px of ruled empty space on a 1573px window, while `LOCATION` truncated to `AS2…` on every row and never showed the ASN it exists to show. Selecting a row then shrank the table by 350px and reflowed every column under the pointer.

- **The last column is now derived rather than declared.** A `GridView` column is a fixed width and nothing stretches, so a table wider than its columns shows empty space and one narrower clips — silently, since these tables have no horizontal scrollbar. With the window resizable from 1000px and an interface scale on top, no single number is right at both ends. `LOCATION` takes whatever the other five leave, floored at 150px.

  It is the right column to absorb it: country, then ASN, then operator name is unbounded content, so it is the only one whose truncation costs the reader something they wanted.

### Added
- **A `graph-axis` check.** Asserts the plot height derives from the band, that the raw canvas height reaches neither `DrawBaseline` nor `AddSmoothSeries`, that the labels are positioned relative to the plot, and that the band is tall enough to hold a 9.5px line. Testing for the **absence** of the old pattern matters as much as the presence of the new one — a band that exists but is bypassed looks identical to no band.

- **A `last-column` check.** Asserts the hook exists, the handler exists, that it compares before assigning (setting `Width` re-raises `SizeChanged`, and without a guard the layout pass never settles), and that a minimum is applied.

  Between them, shown to fail on seven defects and clear on restore: labels back at `h - 15`, series to the full canvas, baseline to the full canvas, a band too small for its label, the hook removed, the re-entrancy guard removed, the minimum removed.

### Note — the same reporting bug, in the checks written to catch the last one
Both new checks appended their `ok` line unconditionally, so a failure printed `ok graph-axis: 22px band` directly beside `FAIL [graph-axis]`. That is the exact defect called out in the 0.99.72 notes and fixed there in `hint-width` — written again, the same week, in the checks added to catch the bug that entry was about. Gated in all three now.

### Note — an arithmetic correction
0.99.72's analysis said wiring the inspector would leave the columns "nearly filling" the table. That was wrong: it ignored the 90% interface scale, and the real remainder was ~175px, not ~50. The derived last column closes it at any width, which is what should have been proposed in the first place rather than a wider fixed number.

---

## [0.99.72] — 2026-08-08

### Fixed
- **The connection prompt's countdown hint ran underneath the Block button.** Reported from a build as overlapping text, and it was: "Closing blocks the app" ends 16px inside the button's rectangle.

  The actions row was a single-cell `Grid` holding three children aligned left, left and right. That **positions** them; it reserves nothing for any of them. The hint was bounded instead by `MaxWidth="210"` — a number chosen against the buttons as they measured when it was written — and with 40px of left margin it could reach 250px into a row where the buttons begin at 176.

  The row is 368px (430 window, less 14px margin, 1px border and 16px padding on each side). The chevron takes 30 and the buttons take 192, so 146 is genuinely free. Nothing was enforcing that.

  It is now three real columns — `Auto` / `*` / `Auto` — so the hint receives exactly what the other two leave over and ellipsises inside its own cell. The overlap is structurally impossible rather than arithmetically avoided.

  This is **trap 2.8 with the direction reversed**: not a column sized for the string that happens to be visible, but a string assuming space that belonged to something else. Recorded as 2.12.

- **The countdown string was too long for the space that exists, which the column fix alone would not have solved.** JetBrainsMono is a flat 0.600em per glyph, so at 11.5px every character is 6.9px and the budget is 18 characters. `"Blocks automatically in 18s"` is 27 — it would have ellipsised to `"Blocks automatically i…"`, losing the seconds, which is the only part of that sentence with a deadline attached.

  Now `"Blocks in 18s"` / `"Allows in 18s"`, and `"Closing blocks"` when no timer is running. The word "automatically" was carrying none of the meaning.

  The screenshot showed the mild case. The countdown case is worse and had not been seen yet.

- **The hint was blank for its first second, and opened one short.** `_secondsLeft--` ran before anything wrote the text, so nothing appeared until the first tick and a 20s timeout first displayed "19s". Stated now before the timer starts.

### Added
- **A `hint-width` check**, because trap 2.11 is exactly this shape: a limit written in a comment that nothing runs. It derives the budget from the same metrics the layout uses — window width, card margin, border and padding, chevron width, button `MinWidth` and gap, the hint's own margins and font size — and reads the glyph advance **out of the TTF** rather than recalling 0.6em, since trap 2.5 was a font metric taken on trust. It then measures every string the hint can hold, including a three-digit countdown.

  It also asserts the structure: three column definitions, the hint in column 1, that column `*`, no hand-picked `MaxWidth`, and `TextTrimming` set. Short strings are not the fix on their own — they were short once before, in a single-cell Grid, and grew.

  Shown to fail on seven separate defects before being trusted: the real 27-character string, the single-cell Grid, a reinstated `MaxWidth`, a widened button shifting the budget under the declared constant, the wrong column index, a fixed width in place of the star, and `TextTrimming` removed. Each restored and confirmed passing.

### Notes — three things this check got wrong before it was right
`[^"]*` to read the interpolated format string stopped at the quotes around `"Allow"`, so it measured a 19-character fragment, and the fragment was under budget. **It passed by not reading the value.** That is 2.10 again, in a check written specifically because of 2.10.

It also appended `ok … star column` unconditionally, so a broken column printed that line directly beside its own `FAIL`. A check contradicting itself in the same output is unreadable at the one moment it matters.

And two of the falsification injections were refused by their own uniqueness assertions rather than silently patching the wrong element — `TextTrimming="CharacterEllipsis"` at 31 spaces of indent is a substring of the same text at 39, and `<ColumnDefinition Width="*" />` appears four times in that file. The assertion is why those became visible instead of becoming a passing test of nothing.

### Changed
- `DetailsLabel` removed — a collapsed, empty `TextBlock` referenced nowhere in the project.
- The comment beside `HeaderText` described the state strip retired in 0.99.71, one release after it stopped existing. `HeaderText` is the subtitle under the question.

---

## [0.99.71] — 2026-08-08

### Fixed
- **0.99.70 did not compile: `CS0102`, two elements named `HeaderText`.** The restructure added a subtitle under the question while the state strip still had a kicker of that name.

  The duplicate name was really a **duplicate job**. The strip carried three things — a role dot, an uppercase kicker, and the countdown — and the restructure gave the first two to the subject tile and the subtitle. Only the countdown was still unique to it. So the strip is retired rather than renamed, and the countdown moved to the actions row, where the consequence it describes sits beside the buttons that avoid it.

  Same shape as retiring the footer: the fix was not to rename the collision but to notice that two things were saying one thing.

### Added
- **A `duplicate-name` check.** WPF generates one field per `x:Name`, so a duplicate is a compile error — caught, but only at build time on the far side of a build, which is the slowest feedback loop in this project. It costs nothing to catch here.

  It excludes `ControlTemplate` bodies, because each template is its own namescope: `Controls.xaml` has five borders called `Bd` and always has. The first version flagged them, which would have been a check that fails on correct code — the same defect as one that passes on broken code, wearing a more convincing face.

  Verified both ways: reintroduce the real duplicate and it fails, restore and it passes, with the legitimate template names quiet throughout.

---

## [0.99.70] — 2026-08-08

### Changed
- **The connection prompt is restructured** — a subject tile beside the question, and a leading glyph on every fact.

  The format is borrowed, the look is not. Two things in it earn their place: the tile anchors the dialog to a subject, so it reads as *this application is asking* rather than as a bare sentence; and an app icon and a country flag are **recognised before they are read**, which on a prompt answered in two seconds is most of the decision. GunWall already had both — `IconService` for the executable, `CountryFlagConverter` for the destination — they had simply never been given to the one screen where speed matters most.

  The tile takes the **role** colour, so a blocked-app prompt arrives visibly different from a first-connection one before a word is read. The flag's tooltip names the country, because the flag is recognised and the name is what someone reaches for when it is not — that answers it without spending a row.

  GeoIP here is deliberately best-effort: instant when the local database is loaded, empty for a LAN or IPv6 address, and a missing flag simply leaves the row reading as it did before. A prompt must never wait on a lookup to appear.

### Fixed
- The Windows services buttons, carried from the previous entry, plus a dead `_geoCountry` field written during this change and caught before it shipped — assigned twice, read never.

### Note — the check caught me
`binding-override` failed on new code in the same release: the subject tile assigns `Background` and `Stroke` that the markup binds with `DynamicResource`. That is trap 2.4 in `docs/ENGINEERING.md`, recorded two releases earlier and repeated in the same week.

It is a legitimate state-painted element, so it joins the allow-list — but with the condition recorded rather than assumed: the prompt window is constructed per prompt and always resolves at the current theme, and a theme switch with a prompt open would still freeze it. That is the honest scope of the exemption.

---

## [0.99.69] — 2026-08-08

### Fixed
- **The Windows services action buttons were clipping** — "Block servi", "Block hos". Both columns were sized for a label neither of them always shows: the text is dynamic, and "Unblock service" needs 147px against a 130px column while "Unblock host" needs 124px against 110px. "Block host" fit by two pixels, which is not fitting.

  Widened from the **longest** string each cell can hold rather than the one visible when the column was written. That is the same mistake as sizing headers before uppercasing them, in a different place.

### Added
- **`docs/ENGINEERING.md`** (added this release as `docs/HANDOVER.md`; renamed in 0.99.128) — the trap list, the working agreements, the deliberate deviations, and what is deliberately not built.

  It existed before only inside an archive regenerated by hand, which is the same failure as the check suite that used to live in `/tmp`: a document surviving only while someone remembers to carry it forward will eventually be reconstructed from memory, and memory is what it exists to replace. It is in the repository now and linked from the README.

  Ten traps are recorded, each cross-referenced to the check that catches it — including the four found in this migration that had no name before: a code assignment destroying a markup binding, a `StaticResource` across dictionaries merged in the wrong order, font name ID 16 splitting a family, and a pack URI constructed where no base URI exists.

- **A rule in `CONTRIBUTING.md`: a check must be shown to fail before it is trusted.** Reintroduce the defect, watch it fail, remove it, watch it pass. Three checks have shipped that could not fail — one whose exclusion rule matched everything, one that skipped misses silently, and one whose own string handling was wrong. A check never demonstrated against its own defect is a guess that counts as coverage.

### Confirmed on hardware
The loading skeleton renders during a network scan — bars of varying width with a caption, and the page holding its height. That was the last of the table lifecycle states awaiting a look.

---

## [0.99.68] — 2026-08-08

### Fixed
- **`DIRECTION` was still clipping, because the monospace guard added in 0.99.66 ran too late to matter.**

  Tracking applies twice: once when the style setter lands the attached property, and once on `Loaded`. The first pass happens while the element is still being built, **before it joins the visual tree** — so `FontFamily` has not inherited yet and still reads as the system default, which is proportional. The guard measures, sees a proportional face, and spaces the text.

  The second pass, on `Loaded`, measures correctly, sees monospace, and returns early — leaving the first pass's spacing exactly where it was. The guard reported itself working while the damage had already been done and was never undone.

  Two changes: nothing is applied before `Loaded`, and a skip now **restores** the plain text rather than merely declining to add more. The original string is kept so repeated passes cannot compound either.

  The arithmetic, for the record: `DIRECTION` in the bundled face at 10.5px is 56.7px, which fits its 100px column with 20px of padding to spare. With two hair spaces per gap it became 157.5px — clipping by 78.

### Note
The Rules column was left at 100px on purpose. Widening it would have hidden whether the fix worked; if the header still clips, the guard still is not taking effect and that is worth knowing rather than papering over.

---

## [0.99.67] — 2026-08-08

The command palette — the last outstanding item of the design migration.

### Added
- **A 620px centred command palette over a scrim**, replacing the 300px dropdown that hung under the top bar field. The dropdown could list destinations and nothing else, so the actions people actually want at speed — turn the firewall on, engage lockdown — had no home in it.

  Three groups: **Actions**, **Go to**, and **Applications**. Ctrl+K opens it, the top bar field opens it on click, typing filters across all three, arrows move, Enter activates, Escape or a click on the scrim closes.

  Applications are matched on **name and path**, because "where did that come from" is as often a path question as a name one. Selecting one navigates to Applications with the filter already set.

- A `Scrim` token in both palettes. Light is not the dark value at a different alpha: the backdrop sits over white there, so it needs to be lighter to read as a dim rather than a blackout.

### Notes on two decisions
Grouping is done through a `ListCollectionView` rather than by building header rows into a flat list, because WPF skips group headers during keyboard navigation and a hand-built list would have stopped on them.

The palette closes **before** running the action. Several of these open a dialog or change the posture, and a palette still sitting over the result would have to be dismissed to see what happened.

The scrim spans both grid columns so it covers the sidebar. A palette that dimmed the content but left the nav lit would read as a dialog belonging to one panel rather than to the application.

### Still open, and not design work
- **Negative letter-spacing** at display sizes. Moot while the interface font is monospace — the tracking mechanism correctly skips monospaced faces, and a monospace face has no tight display sizes to loosen. Worth revisiting only if the default becomes proportional again.
- **Four columns blocked on data**: Rules `HITS`, Windows services `Action`, Network scan `Vendor` and `Latency`, Traffic `Share`. Each needs a feature behind it. Adding empty columns would look like conformance and mean nothing.

---

## [0.99.66] — 2026-08-08

### Changed
- **The interface scale defaults to 90% (Compact).** The design's metrics were drawn for a denser grid than WPF's defaults produce, so at 100% the whole thing reads a size too large. Existing installs keep whatever they saved.

### Fixed
- **Letter-spacing was mangling column headers under the monospace font** — `DIRECTION` rendered as `DIRECTI(`. Two compounding reasons, both a consequence of the interface font changing after the tracking was written:

  A monospace face gives **every** glyph the same advance, so the hair space the tracking inserts is a full character wide rather than the 0.045em it assumes — roughly doubling each label. And JetBrains Mono does not contain U+200A at all, so the character was also forcing a font fallback mid-string.

  Tracking now measures the face and skips monospaced ones. That is correct rather than merely safe: tracking is a proportional-type adjustment, and a monospace face is already evenly spaced. It returns automatically if a proportional font is selected.

- **The empty-state frame is dashed**, as section 10 asks. It was solid because WPF's `Border` has no dash support — it is a `Rectangle` with `StrokeDashArray` behind the content now. The distinction carries meaning: a dashed frame says *nothing is here*, a solid one says *here is a panel*.

### Note
The tracking bug is a good example of a change being correct when written and wrong later. The hair-space approximation was sound against Instrument Sans, and its limits were documented at the top of `Controls/Tracking.cs` — but "only works with proportional fonts" was written as a caveat rather than enforced, and three releases later the default font became monospace. The check now lives in the code rather than the comment.

---

## [0.99.65] — 2026-08-08

### Fixed
- **0.99.64 threw on every screen containing a table.** The empty state referenced an icon geometry with `StaticResource`, and `Icons.xaml` is merged **after** `Controls.xaml` in `App.xaml`. `StaticResource` resolves at parse time against the current dictionary and those merged before it, so the reference had nothing to resolve against and threw `StaticResourceHolder` while the template was instantiating.

  The failure mode is worth naming, because it is why this got past me: a forward reference across dictionaries does **not** degrade to a missing icon. It throws during template instantiation, which surfaces as an unhandled error dialog on every panel holding a `ListView` — a symptom pointing nowhere near the cause. `Controls.xaml` parses fine in isolation and the XML is valid; only the merge order makes it wrong.

  Now `DynamicResource`, which removes the ordering dependency rather than trading it for a different one. Reordering the dictionaries would also have worked and would have left the next cross-reference to fail the same way.

### Added
- **A `merge-order` check**: no `StaticResource` may reference a key defined in a dictionary merged later. It reads the merge order from `App.xaml` rather than assuming one.

  It was verified by reintroducing the actual bug and confirming it fails, then removing it and confirming it clears. A check written after a defect and never shown to catch that defect is a guess, and this project has shipped enough of those.

---

## [0.99.64] — 2026-08-08

Table lifecycle states — the last structural piece of the design migration.

### Added
- **All four states from section 10**: loading, empty, no-results and error, on all twelve tables.

  The states sit **beside** the scroll region rather than over it, because section 10 is explicit that the column header and its rule always render — a state that covered the header would make the table look like it had gone away. The content region keeps a 260px minimum so the page does not jump as a table changes state.

- **A state machine rather than a trigger, and that distinction is the point.** "No rows" is three different situations wearing one appearance: nothing has loaded yet, the load failed, or there genuinely is nothing — and a fourth once a filter exists, where rows are there and the query is hiding them.

  `HasItems` cannot tell those apart, and guessing wrong is not cosmetic. Showing *"No alerts. That is the good outcome."* over a table still reading the kernel buffer tells someone their machine is quiet when nobody has looked yet. On a firewall that is the wrong answer to give confidently. So the phase is stated by whoever owns the data, and empty-versus-no-results is derived from whether a query is set.

- **The empty state is now the design's**, replacing the plain centred line shipped in 0.99.49 and described at the time as though it were finished: dashed frame, mark at 35%, a title and a body. Each table says what *it* means by nothing — and on several of them, nothing is the good outcome, so it is stated calmly rather than as a problem.

- **Network scan carries the loading and error states**, because it is the only table with a real lifecycle: it takes seconds and it can fail. Everything else populates in one pass and stays on `Ready` — claiming a loading state that lasts a frame would add a flicker and describe nothing.

  Its error copy follows the section 10 rule that the body states **what is still true** before what is broken: *"Your firewall rules are unaffected and still enforcing — this is the local network scan only."* Someone reading a failure on a firewall needs to know whether they are exposed before they need to know which call threw. The mono line is a code and a timestamp to paste, never a raw exception.

### Note
The first attempt at the template edit corrupted `Controls.xaml`: a string index was reused after the string it indexed into had been reassigned, so the replacement landed before the document root. Restored from the last verified package and redone against literal anchors with uniqueness assertions — the discipline the rest of this project's edits already follow, omitted here for speed.

---

## [0.99.63] — 2026-08-08

### Fixed
- **The bundled fonts never loaded, and the font files were never the problem.** The cause was one line of C#:

  ```
  new FontFamily("pack://application:,,,/Fonts/#JetBrainsMono Nerd Font")
  ```

  A pack URI resolves only against a **base URI**. XAML supplies one from the file it is parsed in, which is why the resource declared in `Controls.xaml` worked for dozens of releases. The single-argument `FontFamily(string)` constructor has no base, so it produces a family matching nothing — and WPF falls back to the system UI font silently, with no exception and no log line.

  0.99.59 introduced the font picker, which built its families in code. Applying one at startup **overwrote the working XAML resource with a non-resolving copy**, so every bundled face stopped loading from that release onward. Installed fonts kept working because they resolve by plain name from the system collection and need no base URI — which is exactly what made this look like "the bundled files are wrong".

  Bundled faces are now declared once in XAML and **copied** by code, never rebuilt.

### Added
- **A `font-packuri` check**: no `FontFamily` may be constructed from a pack URI in C#. The first version of it flagged the comment explaining the rule, because that comment contains the pattern it forbids; it strips comments now.

### Note — three releases spent on the wrong thing
0.99.61 renamed font files. 0.99.62 replaced them with untouched upstream ones and added a check that the name tables agree. Both were reasonable responses to the evidence, and both were treating a symptom: the fonts were fine the whole time.

The tell was in the report from the start — *"working fine selecting any other my windows installed font"*. Bundled failing while installed worked isolates the difference to how the family is **constructed**, not to the files. It was read as evidence about the files three times before it was read as evidence about the code.

---

## [0.99.62] — 2026-08-07

### Fixed
- **The bundled font was not loading at all, and 0.99.61 caused it.** The whole interface silently fell back to the system UI font — which is why the bundled default looked nothing like the same font installed on the machine.

  The cause was the renaming performed in 0.99.61. WPF resolves a family by name **ID 16** (typographic family) when present, falling back to ID 1. Upstream already sets ID 16 to `JetBrainsMono Nerd Font` on **every** weight, so all four were one family and no renaming was needed. That rename set ID 16 on two of the four, which split them: Regular and Bold kept the upstream name, Medium and SemiBold got the new one. The reference then matched a family containing only weights 500 and 600, a 400 request found nothing, and WPF fell back.

  The files were renamed to solve a problem upstream had already solved; ID 1 was checked to confirm the rename had worked and ID 16 was never examined. Two of the four disagreed, and nothing errored, logged or failed — the text just stopped being monospaced.

- The bundled face is now `JetBrainsMono Nerd Font`, **exactly as upstream ships it**. No file has been modified: not the outlines, not the name table.

### Added
- **A `font-family` check.** Every bundled weight of a family must agree on the name WPF will resolve. Disagreement means two families, a partial weight set, and a silent fallback — which is a failure with no symptom other than "it looks wrong", and therefore exactly the kind this project keeps writing checks for.

### Note
The rule this leaves, and the reason it is now in a check rather than a comment: **read name ID 16 before renaming a font, and prefer not renaming at all.** Upstream font naming is usually already correct for the case it was built for.

---

## [0.99.61] — 2026-08-07

### Changed
- **JetBrainsMono NFM is the bundled default**, in four weights, replacing the stock JetBrains Mono added one release earlier. NFM *is* JetBrains Mono with the Nerd Fonts icon set patched in — identical metrics, same drawing — so shipping both would have meant roughly 11MB of near-duplicate outlines to gain nothing. The stock files were removed and **machine values now take the same family**, which is what the mono role always wanted.
- Two things were checked before bundling rather than assumed: the licence is **SIL OFL 1.1**, and `fsType` is **0**, which permits installable embedding. Neither is true of every font offered as free.
- The same family-splitting trap appeared again and was fixed again: upstream ships Medium and SemiBold as their own families — *"JetBrainsMono NFM Medium"*, *"...SemiBold"* — each with subfamily "Regular". A `FontWeight` request against *"JetBrainsMono NFM"* would miss both and return Regular with no error. All four renamed into one family.

### Fixed
- The font setting's own description still read *"Instrument Sans ships with GunWall and is the default"* — untrue since the previous release changed the default without updating the sentence describing it. A settings page that misstates its own default is worse than one with no description.

### Note on size
The bundled fonts go from about 1MB to about 9.5MB. That is the cost of 12,503 glyphs per weight, and for a portable single-file application it is worth stating plainly rather than letting it be discovered: the binary grows by roughly that much. It is a deliberate trade, and reversible — dropping to Regular and Bold would halve it at the cost of the weight hierarchy the interface uses to separate a label from its value.

`third-party-licenses/JetBrainsMono-OFL.txt` is now `JetBrainsMonoNFM-OFL.txt` and states what actually ships, including that two files were renamed and no outline altered.

---

## [0.99.60] — 2026-08-07

### Changed
- **JetBrains Mono is the default interface font**, bundled, in four weights. Instrument Sans stays embedded and selectable; installed faces including `JetBrainsMono NF` remain available in the picker. The bundled build is the default deliberately — defaulting to a font the application does not ship means every machine that lacks it silently gets something else.
- **SemiBold and Bold were added to the bundled JetBrains Mono**, and both were renamed into one family first. Upstream ships SemiBold as its own family called *"JetBrains Mono SemiBold"* with subfamily *"Regular"*, so a `FontWeight="SemiBold"` request against *"JetBrains Mono"* finds nothing and returns Regular with no error — the variable-font trap in a different costume. Both families now carry 400/500/600/700.

### Added
- **Letter-spacing, positive only.** WPF has no character-spacing property, so it is an attached property that rebuilds short labels as a run per character with hair spaces between. Applied to section labels (0.11em) and column headers (0.10em), where uppercase text at 10–11px most needs it.

  Three costs, all documented at the top of `Controls/Tracking.cs` rather than discovered later: it cannot express **negative** tracking, so the design's −0.03em at display sizes is not attempted; wrapping and trimming now break between inserted runs, so it must not be used on anything that wraps; and copied text carries the spacing characters. All three are acceptable for short static uppercase labels and for nothing else, which is exactly where it is used.

- **The Connections inspector is collapsed until a row is selected.** It was a 340px card holding one line of instruction, permanently, on the screen with the widest table in the application — spending a third of the width to say it had nothing to show. It is not re-collapsed on deselection: the list rebuilds by clear-and-re-add every sample, so a panel that vanished twice a second would be worse than one that stays.

### Note
The Neuromax font supplied for this release is **not** bundled. Its `info.txt` reads "Freeware, Non-Commercial", and this repository is MIT, which grants commercial use — shipping it would hand every downstream user a licence conflict they never agreed to. It can be installed locally and selected from the picker like any other installed face.

---

## [0.99.59] — 2026-08-07

### Added
- **The interface font is now a setting.** Instrument Sans remains the bundled default; any other face is read from the fonts **installed on the machine**. Applies immediately — `UiFont` binds with `DynamicResource` everywhere, the same late-binding rule the palettes follow.

  Installed rather than bundled is a licence constraint rather than a preference, and it is worth stating why: this repository is MIT, which grants commercial use. It therefore cannot redistribute a face whose own terms forbid commercial use, because every downstream user would inherit a conflict. Reading a font the user already has installed places no obligation on the repository at all.

  Two things the picker reports rather than hiding: a saved font that is no longer installed says so instead of silently reverting, and a face carrying a single weight warns that headings and column headers cannot render heavier than body text.
- **The connection map marks this device with a monitor glyph rather than a dot.** The destinations are dots; this is not a destination, it is the machine, and giving it the same shape in another colour asks the eye to remember a legend. It carries a halo in the page background so it stays legible over a landmass, an arc, or a destination dot beneath it, and its tooltip names the country traffic appears to originate from.

  With a VPN running, that marker sitting over a different country is the confirmation the tunnel is carrying traffic — and it staying put is the warning that it is not.

---

## [0.99.58] — 2026-08-07

### Fixed
- **The connection map's home marker was invisible, and the colour fix in 0.99.57 could not have shown it.** It was added to the canvas *before* the destination dots, so any destination in the same country drew straight over it — and with a VPN active the apparent location generally **is** a destination, so the marker for "you" was hidden exactly in the case where knowing where the machine appears to be is the point. Destinations scale up to 18px against the home marker's 9px, so it was covered completely rather than partially. Drawn last now.

  Worth separating the two things: nothing about the colour was wrong. The dot was underneath another one, and had been since the map was written. Repainting something that is not visible produces exactly the same screenshot, which is why this only surfaced on a second look at the same page.

### Verified on hardware
- The apps usage timeline is neutral in both themes — the last blue is gone.
- Status pills read as tints on dark, where the hard-coded light-theme values would have shown.
- Chart fills flat on both series, at matching stroke weight.

---

## [0.99.57] — 2026-08-07

Fifteen raw colours in the drawing and conversion code, found because one of them
was visible in a screenshot.

### Fixed
- **The apps usage timeline was blue** — `#0A84FF`, under a gradient from 40% alpha. That is not merely "a colour the design does not use": it is the **System category colour** from `CategoryPalette`, which section 2 calls user data and forbids reusing in the interface. It was editable in Settings, so a user changing their System swatch would have retinted a chart. Neutral ink over a flat `fill-up` now, matching the throughput chart — brand is deliberately not used here, because brand is already spent on the drag-selection pulled across that same strip, and data must not be the colour of selection.
- **The connection map** used `#0A84FF` for the home marker and `#23C05C` for destinations. Home is neutral ink — it is "you", not a state — and destinations take the accent. A destination is not "allowed"; it is somewhere traffic went, and green here was decoration. Arcs were `#E0524D`, a red belonging to neither palette.
- **The Applications status pills were hard-coded light-theme values.** `#2E9E54` ink on `#E7F6EC` fill — near-white tints that cannot be right in both themes, on the pills stating whether an application may reach the network. These pills were described as the correct treatment two releases earlier, while being compared against the packet log; they were the better of two wrong things.
- **`AppPropertiesWindow` carried the identical four signature literals corrected in `AlertWindow` in 0.99.44.** One window was fixed and the second copy was never searched for.
- The prompt's confirmation dot, and the category-colour fallback, were also literals.

### Added
- **`colour-home` now scans C# as well as markup.** The XAML-only version passed for fifteen releases while these sat in the drawing code. Markup was never the only place a colour could be written — it was just the only place the check was looking, and a check that only inspects the place you already thought about is not much of a check.

### Note
Every one of these was found by following a single blue smudge in a screenshot of the Traffic page. The lesson is not that the fix was hard; it is that "no colour outside the palettes" had been reported as passing for months while fifteen counter-examples sat in files the check never opened.

---

## [0.99.56] — 2026-08-07

### Fixed
- **The throughput chart now uses the area-fill tokens it was given four months of releases ago.** `fill-up` and `fill-down` were added to both palettes in 0.99.42 and read by nothing since. The chart was instead building a three-stop gradient from 59% alpha down to zero, derived from the stroke colour, **on the download series only**.

  Three problems in one. A gradient starting near 60% opacity is a second graphic competing with the trace it exists to support — section 9 asks for a flat tint, brand at 10% below download and text colour at 7% below upload, because the fill gives the line a body rather than making a point of its own. Deriving the fill from the stroke also cannot be right across themes: the light fills are not the dark ones at a different alpha, which is exactly why they are palette entries. And filling only one of two series made the chart read as one important measurement and one afterthought, when upload and download are the same kind of number.
- Both series are stroke 1.3, as specified. They were 2.2 and 1.6 — a weight difference that said one line mattered more.

### Verified on hardware
- Packet log verdict pills as tints carrying coloured text, matching Applications.
- Focus ring landing on nav items with no rectangle around Top talkers or the traffic breakdowns.

### Still open
Skeleton and error states, and the letter-spacing decision. Section 10 has now been read properly and is more specific than assumed — the loading state wants 8 skeleton rows with per-column varied widths, a 13px spinner and a caption, the empty state a dashed frame with the brand mark at 35%, and "no results" a distinct frameless treatment quoting the query. The empty state currently shipped is a plain centred line, so it is closer to a placeholder than to the specification.

---

## [0.99.55] — 2026-08-07

### Fixed
- **The packet log's verdict pills were solid capsules with white text.** Section 7 defines a status pill as a *tint* of its verdict colour carrying that colour as ink — `ok-bg` behind `ok`, at radius 6. This one bound `ActionBrush`, which is the **text** colour, as its **background**, then put white on top.

  On a log where most rows say the same thing, that produces a wall of saturated green with the occasional saturated red — and the red stops standing out precisely because the green is shouting just as loudly. A verdict column exists so the exceptions catch your eye.

  `ActionFill` has been on the model the whole time, correctly paired with `ActionBrush`, and the dashboard's decisions list was already using it. Only this one pill was inverted, which is why the two looked different on the same screen.
- **The new focus ring was drawing around whole sections that are not interactive** — a brand-coloured rectangle around all of Top talkers. 0.99.54 suppressed the ring on `ListView` containers, but Top talkers and the four traffic breakdowns are `ItemsControl`, so the suppression never applied to them and the app-wide system focus visual added in that same release did. Six display-only lists are now out of the focus path entirely. `EntityRuleList` stays focusable, since its rows are reorderable, but no longer rings the whole container.

### Verified on hardware
- Focus ring on the nav rail, landing on the item rather than the rail.
- Ellipsis holding on `LOCATION`, `PATH` and `PUBLISHER`.
- Thin scrollbars with no stepper arrows.

---

## [0.99.54] — 2026-08-07

### Fixed
- **The focus ring only covered buttons, so everything else still showed the Win32 dotted rectangle** — visible as a box drawn around the whole Top talkers list. Two separate problems behind that:

  A ring around an entire table is the wrong idea regardless of how it is drawn. "This list has focus" is never the question; the question is which **row**, and the row answers it itself. The container now suppresses the visual and the row carries it.

  For everything else, the first attempt set `FocusVisualStyle` on the window root — which does nothing, because that property is registered on `FrameworkElement` **without** `Inherits`. A comment asserting that it cascades was written before the claim was checked. It covers 103 checkboxes, combo boxes and text fields through `SystemParameters.FocusVisualStyleKey` instead, which is the supported hook: WPF looks that key up for any element that has not specified its own, so one entry replaces the default everywhere. Per-style setters stay where they exist — they document intent and they win.

### Verified on hardware
- Ellipsis on the flag columns, after the `StackPanel` → `Grid` change: `Switzerland · AS200107...` rather than `AS200107 K`.
- Thin thumb-only scrollbars, no stepper arrows.
- The focus ring appears on **Tab** and not on click, which was the behaviour the `FocusVisualStyle` hook was chosen for.

---

## [0.99.53] — 2026-08-07

### Fixed
- **The ellipsis fix from two releases ago did not work on the flag columns, and was reported as complete.** `Location` and `Country` put their text inside a horizontal `StackPanel`, which measures children with **infinite width** — so the `TextTrimming="CharacterEllipsis"` that was already sitting on that `TextBlock` was honoured by the layout system as "no overflow, nothing to trim", while the cell boundary clipped the glyphs anyway. `AS200107 K` still read as an operator name rather than a truncated one.

  Both are `Grid` now, `Auto` for the flag and `*` for the text, so the constraint actually exists. Worth being precise about the failure: the property was present and correct, and asserting that it was present was never evidence that it did anything.

### Added
- **Scrollbars are thin, thumb-only, with no track and no stepper arrows.** The library default is a Fluent scrollbar with buttons at both ends and a filled track — the loudest chrome in a window whose whole visual argument is hairlines, attached to the thing you are least interested in looking at. The thumb uses `line2` at rest and `t3` under the pointer, the same two values as the table hairlines, so it reads as part of the frame.
- **A 2px `brand` focus ring**, replacing WPF's dotted Win32 rectangle, which in this design reads as a rendering fault. `FocusVisualStyle` is the right hook precisely because WPF applies it for **keyboard** focus and not for a mouse click — a ring on the button you just clicked tells you what you already know, and that is what makes people switch focus indicators off. 2px is the reserved measure, matching a selected row and the nav marker.

---

## [0.99.52] — 2026-08-06

### Changed
- **Page padding is the design's 30 top / 36 sides / 44 bottom**, replacing a uniform 24 on every screen. The asymmetry is the point: the extra at the bottom stops the last row of a long table sitting flush against the window edge.
- **The dashboard chart no longer grows to fill the window.** It sat in a star-sized row, so on a tall display it stretched to around 700px — and a throughput trace does not get more readable by getting taller, it just flattens against a larger empty field. Pinned to a 230px plot area, roughly the 310px card the design draws, and the remaining height goes to Top talkers and Recent decisions, which *do* get more useful with more room.

### Documentation
- **Version numbers now mark releases, not changes.** The roadmaps were annotated version by version — "*(v0.85.0, v0.98.0)*", "Shipped through v0.32", "Phase 1 … Phase 5" — which turned a list of open work into a promise about sequencing. This project reorders freely, so that promise was never true. Both roadmaps are now grouped by **what the work touches and how risky it is**, with no version numbers in either.

  The README badge states the stage rather than the number, so a bump no longer edits that file. Four files carry the version and must agree; `CHANGELOG.md` is the only other place a version belongs. The rule is written down in `CONTRIBUTING.md` rather than left as a habit.

  **This entry did not bump the version.** It is the first application of the rule: the change is documentation only, the binary is byte-identical to the one already built for testing, and inventing a number for it would have been exactly the noise the rule exists to stop.

### Added
- **`docs/TESTING.md`** — what to check on each build and what to send back.

  This is written down for the same reason the checks moved into `tools/checks/`: the code is authored somewhere that cannot compile WPF or render a pixel of it, so every pre-release check is a proxy and the Windows build is the only place the software actually exists. The screenshots are not a courtesy, they are the test suite — and asking for them ad hoc, differently each time, has meant the wrong thing got checked more than once.

  It includes a table of what can be verified here versus what only the build can show, stated plainly so that "this should work" is read as exactly that.

---

## [0.99.51] — 2026-08-06

### Fixed
- **Text cells trim with an ellipsis in all twelve tables.** 0.99.50 fixed this on two columns — Publisher and Path — and moved on. Fourteen more could clip, and Connections' `LOCATION` was still cutting mid-word: `AS200107 K` reads as an operator name rather than a truncated one. That is the failure this project keeps naming: the fix was correct and its scope was decided by which two examples happened to be in the screenshot.

  Declared once per table rather than per column, because most of these are `DisplayMemberBinding` — which produces a bare `TextBlock` with no template to hang a setter on. `ListView.Resources` is the correct scope specifically because resource lookup walks the **logical** tree, and a generated row's logical parent is the `ListView`; the same style inside the `ControlTemplate` would never be found.

  It reaches column headers too, which is wanted: a header too narrow for its own word now shows `PRO...` rather than silently reading as `PROT`.

### Note — the HITS column is not here, deliberately
The design's Rules table has five columns and this build has four; `HITS` is the missing one. It is not a layout gap. `FirewallRule` has no hit counter, and nothing in the WFP layer counts rule matches today — so the column would need hit counting built behind it first. Adding an empty column to match a screenshot would look like conformance and mean nothing. It belongs on the roadmap as a feature, not in a theme release.

---

## [0.99.50] — 2026-08-06

Column sizing. Three defects, one of them introduced by the release before it.

### Fixed
- **`PROTO` was rendering as `PROT`.** Uppercasing the headers in 0.99.49 made every one of them wider, and this was the column with no slack: 20px of header padding left 36px for a word that needs about 40. `DIRECTION` in the packet log was in the same position. Both widened, and a check now measures every header against its own column so this cannot recur silently. Making text wider is an obvious consequence of uppercasing it, and it was not considered.
- **Long values were cut mid-character with no ellipsis.** Publisher read "Kaspersky Labs GmbH — inval" and paths stopped mid-folder. A hard cut reads as the value *ending* there; an ellipsis says it continues. Both columns now trim properly and carry the full value as a tooltip.
- **The Connections table was losing its last column entirely at ordinary window widths.** Seven fixed-width columns plus a 340px inspector overflowed anything under about 1730px, and `HorizontalScrollBarVisibility="Disabled"` means overflow is silent clipping rather than a scrollbar.

### Changed
- **`STATE` is gone from the Connections table.** The design gives that table six columns and carries state in the inspector — which this build already did, so the column was repeating what the panel beside it says, and it was the column being pushed off the edge. Redundant *and* the thing actually breaking. The remaining six were rebalanced from 1094px to 898px so the table fits alongside the inspector at normal widths.

### Note
The first attempt at this asserted and wrote nothing, because `PROTO` also exists in the packet log and the "exactly one occurrence" guard caught an edit that would have hit the wrong table. That guard has now paid for itself twice.

The version check also had a bug of its own: `"0.99.50.0".rstrip(".0")` strips a *set* of characters rather than a suffix, yielding `0.99.5`, so it reported the four files disagreeing when they did not. Latent since the check was written and invisible until the first version ending in zero — which is exactly the kind of defect a check is meant to catch rather than be.

---

## [0.99.49] — 2026-08-06

### Added
- **Empty states on all twelve tables.** A table with nothing in it rendered as a header rule over blank space, which reads as "still loading" or "something broke" — and on several of these screens an empty table is the *normal, good* condition. No rules is what a fresh install looks like. No alerts is what a quiet day looks like. The message comes from each table's `Tag`, so one template serves all twelve, and it is driven by `HasItems` rather than a count kept in code, which cannot drift out of step with what is on screen.
- **Placeholders on the four filter fields.** They were bare rectangles: a border, no label, no placeholder, no clue what typing into one would do. WPF has no placeholder property, so the template carries one, hidden by a trigger on the first keystroke. One of the four was not even using the shared style.

### Changed
- **Column headers are uppercase**, as the design has them. The source uses CSS `text-transform`, which WPF has no equivalent for, so the fifty-one strings themselves changed. They still lack the design's 0.10em tracking — WPF has no character spacing, and that remains the open typography question.

### Note — two mistakes worth recording
Both were caught before packaging, but only because of what they would have done:

- The empty-state template replaced the `ListView` template without the `GridViewScrollViewerStyleKey` style. When a `ListView` has a `GridView`, the column header row is drawn by a `GridViewHeaderRowPresenter` that lives inside *that* ScrollViewer template. Without it, every table would have rendered its rows perfectly and had **no headers at all** — which looks like a layout bug, and would have been hunted for in the layout.
- The script that applied the empty messages used `if not m: continue`, so three tables whose names had been recorded incorrectly were skipped in silence while success was reported for the nine that matched. Rewritten to assert. A helper that quietly does less than asked is the same defect this project keeps finding in the product.

The placeholder also shipped, briefly, defaulting to visible with only a "show when empty" trigger — so it would have sat under the typed text forever, since nothing would ever have hidden it again.

### Still outstanding
Skeleton and error states are not in. They need to distinguish loading, failed and genuinely empty, which is a state machine rather than a trigger — and guessing wrong shows "nothing here" over a table that simply has not finished loading.

---

## [0.99.48] — 2026-08-06

The table system. Ten screens share three styles, so this is one change with a
wide blast radius rather than ten changes.

### Changed
- **Table rows are hairline-separated, square, and quiet.** They were rounded cards with a pixel of air between them, hover from a control-library brush, and a selection tint that was *the same value as nav hover*.

  That last part is the one that mattered. Hover is where the pointer happens to be; selection is a decision. When both are the same value you cannot tell — in a screenshot or at a glance — which row you chose, and on a firewall the selected row is the one whose rule you are about to change. Hover is now `row-hover`, deliberately half the strength of `hover`, and selection is `brand-bg` with a 2px `brand` bar on the leading edge. Two pixels is a reserved measure in this design — focus ring, nav marker, radio ring, selected row — which is what makes it read as *this one* rather than as decoration.

  The separator and the selection bar both live in `BorderThickness`, so a selected row does not change height. A row that grows on selection shifts every row beneath it, and on a live table that is also inserting rows that reads as the list jumping.
- **Column headers are 10.5/600 in `t3` on a `line2` rule, and no longer light up on hover.** The hover state promised sorting, and most of these columns do not sort — an affordance that does nothing is worse than none. `t3` is right here precisely *because* the design forbids `t3` for anything needed to make a decision: a header names the data, it is not the data.
- **Eleven tables came out of their card containers.** Tables sit on the background, separated by hairlines; cards are reserved for boundaries that are load-bearing — the chart, the posture module, the prompt. Thirty legitimate cards remain.
- Table cells take the design's 12.5px size, which the token for it had been declared for and never applied to anything.
- The posture module's state names are sentence case, matching the hero. The dashboard was showing "Monitoring only" and "Monitoring Only" simultaneously, six inches apart, for the same state.

### Removed
- `SurfaceSelected` and `SurfacePressed` from both palettes. Neither is a design token — there is no "selected surface" in section 2, selection is `brand-bg` — and both were invented aliases that the old row style was the only consumer of.

---

## [0.99.47] — 2026-08-06

### Added
- **The Lucide icon system.** Twenty geometries in `Themes/Icons.xaml`, and all thirteen sidebar icons now draw from it instead of Segoe Fluent Icons. Section 12 asks for this specifically and says not to substitute — the two families have different optical weight and a different corner language, and side by side the difference is immediate.

  Every path was taken from the rendered design source rather than recalled, for the same reason a WFP GUID is never recalled from memory: geometry that is almost right produces a picture that looks almost right, and nothing fails loudly enough to notice.

  The conversion was not one mechanical substitution. The set uses `circle`, `ellipse`, `rect` with a corner radius, `line`, `polyline` and `path`, and each maps differently: a circle needs two 180° arcs because a single arc cannot close one (start and end coincide and the sweep is undefined), and a polyline must stay **open** — closing the tick geometry would draw a triangle. All of them are stroked with `Fill="{x:Null}"`; an unfilled Lucide glyph left to fill renders as a solid blob.

  On sizing: the icons are authored on a 24-unit canvas and drawn at 17, and the `Viewbox` scales the stroke down with the shape. That is correct and worth stating because it reads as a bug — SVG does exactly the same thing, since `stroke-width` is in user units. Scaling the stroke is what matches the design; holding it constant would not.

- Six geometries that existed as inline strings — the throughput arrows, the posture padlock, the prompt chevrons — now reference the dictionary. The same shape written in two places is the same shape until someone edits one of them.

### Fixed
- **The red line under the search field.** Setting `BorderThickness="0"` did not remove it because that line is not the TextBox's border: the control library's template draws its own focus underline as a separate element in the accent colour, and `BorderThickness` does not reach it. So the field showed a brand-red bar across the bottom, inside a box that already had a border of its own — and unlike a focus ring, it was there whether focused or not.

  Replaced rather than fought: a text field is a host for text, and everything else is drawn by the `Border` wrapping it. `PART_ContentHost` is the one name the `TextBox` contract requires; omit it and editing silently stops working while the control still renders. Scoped to this one field, because focus treatment across the app is a later decision and one search box is not the place to make it.
- The search glyph was a hand-written approximation of the design's. It is the design's now.

---

## [0.99.46] — 2026-08-06

Duplication removal, mostly. Three controls were offering the same decision in
three places, and a screen where you have to check the same state twice is a
screen you stop trusting.

### Changed
- **The posture module is one row shorter and says the same thing.** It carried a role dot with the state name, an ON/OFF pill, and a separate field below holding the word "Firewall" and the switch. All three answered one question. The switch position *is* the pill, and the state name is what the pill was abbreviating — so state and control now share a line, and the sentence explaining the state sits under them.
- **The dashboard hero no longer turns the firewall on and off.** It was a second control for something the posture module already owns, three feet away, with its own label — and 0.99.45's label change made the two disagree in wording while agreeing in function, which is worse than either. What survives is Resume, shown only while snoozed, because a snooze is the one state with no other way out: the switch reads as already on and lockdown is not engaged. It is hidden in every other state rather than relabelled, so the button means one thing.
- **The theme control is the 30×30 icon button the design asked for.** The 52×28 sliding pill read as a setting with two equal states, which is what a switch means — but a theme is not on-or-off, and the pill was the widest object in a bar built around quiet readouts. The moon is drawn as a disc with a second disc punched out of it, so the crescent is geometry and takes the theme ink like everything else.

### Fixed
- **The search results were a solid brand-red block.** `ListBoxItem` had no style, so it took the control library's selection brush, which derives from our accent — the loudest thing the palette can produce, spent on showing which row the keyboard is on. Section 6 gives the answer: `brand-bg` fill with a 2px `brand` inset on the leading edge. The tint carries the state, the bar carries the position.
- **A red underline across the search field.** The library's TextBox template paints its own focus line in the accent, under a field that already has a border. A second border in the loudest available colour is not a focus ring.

### Note
`UpdateHero` built a four-way string for the button that is now Resume-only. The variable was left in place with a comment claiming the tray menu read it — it does not, and the claim was not checked before it was written. Assigned in four branches and read nowhere is `CS0219`, so it is gone. A variable kept "in case" is how dead state survives a refactor.

---

## [0.99.45] — 2026-08-06

### Changed
- **The firewall switch label states the status rather than the action**: "Firewall on" / "Firewall off". Section 11 asks for the action, and that is right for a standalone button — but this label sits beside a switch, and a switch already shows the action by which way it is thrown. "Turn firewall off" beside a switch in the on position gives two readings of one control that appear to contradict, and the reading people take is the label. Deliberate deviation, recorded.
- **The connection prompt is compact again**, 430 wide: the question, the app with its signature pill, where it is going, and two buttons. Port, reverse DNS, time and full path are behind a chevron.

  0.99.44 went the other way — the design's 580px dialog with every fact laid out — reasoning that a security question answered from a summary is answered badly. The reasoning was sound and the result was still wrong. A modal that large, arriving unannounced over whatever you were doing, does not get read more carefully; it gets dismissed faster. The detail is one press away rather than absent, which is the balance the original had.
- The chevron is a real 30×30 button whose padding is stated on its own style. The version that clipped to a dot was 34 wide against a shared style carrying thirty pixels of padding — the same trap, avoided this time by not inheriting the padding at all. It drives `Path` geometry rather than a glyph, so the flip swaps `Data`; setting `Text` on either a `Path` or a `SymbolIcon` compiles and quietly does nothing.

### Added
- **The top bar search works.** Typing filters the thirteen destinations, arrow keys move, Enter navigates, Escape clears. **Ctrl+K** focuses it, which is what the chip beside it has been advertising.

  What shipped in 0.99.43 was a styled `Border` with a tooltip explaining that search was not ready — dead chrome shaped like a control, with a keyboard shortcut printed on it that did nothing. That is the failure this project keeps naming in other people's code: a thing that looks like it works and silently does not. Actions and app/address search are still 0.99.48; navigation is what exists now, and it exists rather than being promised.

---

## [0.99.44] — 2026-08-06

### Fixed
- **The posture state name was invisible in the dark theme, and 0.99.43 caused it.** `PostureName` carried `Foreground="{DynamicResource TextPrimary}"` in markup, and `UpdateStatusBanner` *also* assigned it from `FindResource`. A locally set value does not merely bypass a DynamicResource for that assignment — it destroys the binding permanently. On a machine whose saved theme was light, the assignment resolved to near-black ink and stayed near-black forever, so switching to dark left the state name unreadable against its own card. What remained legible in that module was "Turn firewall off", which reads exactly like a firewall that *is* off. The assignment is gone; the markup binding was always sufficient.

  This deserves naming plainly: 0.99.42 added a check for precisely this freeze, and 0.99.43 then shipped it in code-behind form. The check reads XAML. This was a line of C#, so it passed.
- **Four raw colour literals in the connection prompt.** The signature verdict built brushes with `new SolidColorBrush` from `#3FB868`, `#E0A53F`, `#E25C5C` and `#7A828C` — none of them a palette value in either theme, and none following a theme change. Same family as the footer dot in 0.99.42, found because the rewrite went through the file.

### Added
- **A `binding-override` check**: code must not assign a brush property that markup already bound. It found seven, two of them in the hero and predating this migration entirely. Properties that vary with *state* rather than theme are allow-listed, and the allow-list is backed by a second assertion — that `ApplyTheme` calls the painters — because without that repaint every allow-listed element freezes at whatever theme was in force when it last ran.
- `ApplyTheme` now re-runs `UpdateStatusBanner` and `SyncLockdownButton` after swapping the palette. Role colours have to be assigned in code because they depend on state, so they are re-resolved on every swap instead of being made static.

### Changed
- **The connection prompt is rebuilt to the design's dialog.** 580 wide, radius 14, `panel2` on a `line2` hairline, a state strip carrying the kind of moment and the countdown in mono, the question at 22px, and the facts in a two-column ledger of hairline-separated rows. Machine values are JetBrains Mono and prose is Instrument Sans throughout, which is what stops a full executable path reading as a wall of text.

  It stays a separate always-on-top window rather than the design's in-window modal. That is a functional decision: GunWall lives in the tray, so a prompt has to be answerable when the main window is hidden. An overlay inside an invisible window is a prompt nobody can answer, and the fail-closed timeout would then block traffic the person was never asked about.
- **The Details toggle is gone, along with everything it hid.** It existed because a 386px window could not show address, port, path and time at once. At 580 they fit, so they are simply shown — a security question answered from a summary is a question answered badly. The button it was wired to had been clipping to a bare dot since it was written.
- Prompt actions are `PromptSecondary` and `PromptPrimary`: 36 high, radius 7, differing by weight only. Neither is green or red. A green Allow beside a red Block turns a security decision into a reflex, and the reflex people learn is to press the coloured one.

### Removed
- The `PromptButton` style. Its `Padding="15,0"` was the reason a 34px button had four pixels for a twelve-pixel glyph.

---

## [0.99.43] — 2026-08-06

Second of eight design-migration releases. The chrome: sidebar posture module,
rebuilt top bar, and the footer retired.

### Changed
- **The sidebar's protection card is now the posture module the design specifies**, docked to the bottom of the rail: role dot, state, ON/OFF pill, the sentence explaining what the state means, the firewall control, and lockdown. What it replaced was a shield glyph with a single word under it and the real sentence hidden in a tooltip — a shape dictated by a 92-pixel rail. The rail has been 238 pixels since 0.99.33. The card outlived the constraint that shaped it by ten releases, and its own comment was still explaining the reasoning: *"the rail is 92 pixels wide, so a card with an icon and two lines of text beside it could only ever clip."* Nothing had clipped in a long time; nobody had reread the comment.
- **The top bar is rebuilt to section 1**: 54 high, search box with its shortcut chip on the left, then engine state with a role dot, a hairline divider, and the two throughput readouts. Its bottom rule is `line` rather than `line2` — chrome dividers are the quieter of the two hairlines.
- **The firewall switch and lockdown button moved out of the top bar into the posture module.** They are controls that change the posture, so they belong with the posture they change; the top bar now answers what the machine is doing, which is a different question.
- The firewall control's label states what pressing it *does* rather than what state the machine is in, per section 11. The state is already on the line above it.
- The engine line and its dot are now set together. They were independent and could disagree, and a dot saying one thing beside text saying another is worse than either alone.
- The theme control stays as the animated switch rather than the design's 30×30 icon button, by explicit decision. Recorded as a deliberate deviation rather than an oversight.

### Removed
- **The persistent footer.** Once the posture module and top bar landed, three of its five readouts were duplicates: protection state appeared in both of those, the rates in the top bar, and the alert count was already the nav badge. Its two genuinely unique readouts were rehomed rather than dropped — session totals are tooltips on the top bar rates, and metering mode is now a banner on Traffic. The empty `Auto` grid row went with it: an empty row is not visually harmless, it is a row that anything given `Grid.Row="1"` lands in silently.

### Added
- **A degraded-state banner on Traffic** (section 10: `warn-bg` on a 1px `warn` hairline, 8px radius, above the header) shown only while metering is estimated rather than ETW-measured. It states a caveat about how to read the figures below it, so it lives on the screen with the figures and only while the caveat applies. A permanent label on every screen could express neither.

### Fixed
- **The connection prompt's details button has been rendering as a bare dot.** `PromptButton` carries `Padding="15,0"` — thirty pixels — and the button was `Width="34"`, leaving four pixels for a twelve-pixel chevron. It clipped to a sliver, beside Allow and Block, on the one window in this application where a misclick has consequences. Widened to 66. Behind it, a collapsed label had its two strings inverted; corrected while it was open, though nothing could ever have shown it.
- The prompt header read "App Is Blocked". Section 11 is sentence case throughout, and the title case read oddly regardless.
- **The ALLOWED statistic was green.** The design gives it `t1`: blocked-in-brand is the one sanctioned decorative use of the accent, and allowed is deliberately not its mirror. Green is a state colour and a running total is not a state. Verified against the design source rather than the rendered screenshot.

### Note
The metering banner was added as a new first row on Traffic, which left the panel's four existing children pointing at the wrong rows — two of them overlapping on the same one. Caught by counting row indices against children before packaging rather than by looking at it afterwards, which on a collapsed panel would not have shown anything.

---

## [0.99.42] — 2026-08-06

First of eight releases migrating the interface to the new design system.
This one paints nothing new. It removes every colour that predates the design
and gives colour a single home, because each of the seven stages after it lands
on top of these tokens — fixing them afterwards would mean repainting whatever
had already been built.

### Fixed
- **The light-theme chart fix from 0.99.41 was still broken, in the elements that release did not look at.** Moving the series into the palettes was right. But six consumers referenced them with `StaticResource`, and `ApplyTheme` *replaces* the palette dictionary rather than editing it — so a static reference resolves once against whatever `App.xaml` merged, which is always the dark palette, and never moves again. The upload tick stayed near-white on a white card: the exact bug 0.99.41 was written to fix, surviving three feet away. All six bind late now. Worth stating plainly: the check that passed confirmed the palette had changed, which says nothing about what is still reading from somewhere else. That is the same shape as the chart that stayed blue in 0.99.39, and it is now a check rather than a lesson.
- **Eleven pre-design colours were still live in the shared dictionary.** A blue accent chain (`#3A86E0` with its hover, pressed, second and gradient forms), two verdict literals, and a four-colour data series — fourteen call sites between them. They survived the palette rewrite in 0.99.32 for a simple reason: that release changed the *palettes*, and these were never in the palettes. Blue appears nowhere in this design; section 2 is explicit that red is the only decoratively used hue.
- **The protection indicator was painted from three raw RGB literals — and not arbitrary ones.** They were `#FF453A`, `#30D158` and `#FF9F0A`: the *category* colours for invalid, valid and unsigned signatures. Section 2 names those specifically and says not to reuse them in the interface, and being user-editable they could have drifted to anything. Built with `new SolidColorBrush` in code, they never followed a theme change either.
- **"Monitoring Only" was painted in the blocked colour, and lockdown in the allowed one.** Five conditions were being collapsed into one boolean, so a state that blocks *nothing* wore the colour of the state that blocks *everything*, and the most restrictive state in the application read as green. The role is a three-state idea — lockdown is brand, protected is ok, anything else is warn — and `UpdateHero` has carried that mapping correctly since 0.99.35. The sidebar was contradicting it a few inches away on the same screen.
- **The light theme's row-hover value was the dark theme's**, white at 3% on a white ground. Nothing reads it yet, so nothing showed it; the table system in 0.99.45 would have. The parity check passed it because parity compares key *names* — both palettes defined the key, and only one of them defined it correctly.
- The Applications signature legend drew from a generic chart series while the dots it explains drew from `CategoryPalette`, so the legend and the table could disagree the moment anyone edited a colour. Both read the palette now. The Settings swatches deliberately still read the *typed* value and the legend the *applied* one — a half-finished hex should not repaint a legend on another page.
- The Traffic breakdown's share bar was a rounded blue bar with no track; the dashboard's was already correct. They were the same component drawn two different ways. Traffic now takes the dashboard's treatment, including the 60%-of-largest rule, so the accent marks the outlier rather than decorating every row.
- The Applications sparkline was blue; section 9 makes it `t3`. It is a shape hint, not a value.

### Added
- **The four design tokens no palette carried**: `brand-hi`, `fill-up`, `fill-down` and `skeleton`. `brand-hi` is worth noting — it *darkens* in the light theme where it lightens in dark, so a derived "hover = brighten" would invert it wrongly. It has exactly one sanctioned use, link hover, and exactly one consumer.
- **Tabular figures, which the specification calls mandatory and which appeared nowhere.** All four Instrument Sans faces carry the `tnum` feature, so the request resolves rather than silently doing nothing — verified against the font binaries rather than assumed. Set once per window root, since `Typography` attached properties inherit; the two secondary windows are separate trees and need it stated separately.
- **`tools/checks/` — the checks now live in the repository.** They have been written into `/tmp` and lost to a container reset before, taking with them the tests that caught the WFP struct offsets and the wrong layer GUIDs. A check that does not survive the session gets rewritten from memory, which is how it quietly stops testing what it was written for. Two are new: one for late binding against a swapped dictionary, one forbidding colour outside the palettes. Each exists because of a specific defect a passing check failed to catch.
- The dead-key check now carries an explicit allow-list of design tokens no stage has wired up yet, each naming the release that will consume it. Without it the check cannot tell "stale, delete it" from "not built yet", and a check that cries wolf is a check that gets ignored.

### Removed
- The `NavButton` style, which styled the Fluent rail replaced in 0.99.33 and has been referenced by nothing since. It is what the blue accent chain was still being kept alive for — a dead style holding a dead colour, each justifying the other.
- `BodyStrongFontSize`, a duplicate of `BodyFontSize`; both were 13.
- A `glow` brush assigned on every status update and never read, and the boolean the role logic replaced.

### Note
An element-reference check was written for this release and removed before it shipped. Its "looks locally declared" exclusion was wide enough to exclude everything, so it reported success by finding nothing at all — in a 6,200 line file, which should have been the tell. That is the 0.99.36 failure one level up: not a check scoped to the wrong names, but a check that could not fail. Doing it properly needs a parser rather than a regex, and the Roslyn pass already answers it, since a missing element is `CS0103`. The gap is marked in the file rather than papered over.


### Fixed
- **The upload line was invisible in the light theme.** Section 9 draws upload in the *text* colour, which inverts between themes — near-white on dark, near-black on light. The series had been placed in the shared dictionary, so it stayed near-white in both and vanished against a white card. Both series now live in the palettes, where a value that must invert belongs.
- **The connection state column clipped "Established"** at 100 pixels. Widened to fit the longest value it can hold rather than the shortest.
- The packet log page called itself "Packets Log" while the sidebar called it "Packet log" — the same page under two names. It uses the sidebar's.

---

## [0.99.40] — 2026-08-04

### Fixed
- **A resource lookup was placed in a static helper.** `FindResource` is an instance member of `FrameworkElement`, so it cannot be called from one. All twenty-one lookups now go through `Application.Current`, which reaches the same application-scoped dictionaries from anywhere — none of them was ever looking for an element-local resource, so nothing is lost and the rest can no longer break the same way if they move. A check for the pattern in static context runs alongside the others.

---

## [0.99.39] — 2026-08-04

### Fixed
- **The traffic chart was still blue and pink after being told not to be.** The previous release changed the series *resources*, which had no effect: the graph builds its brushes from colour literals in the redraw path, so the palette never reached it. That is why a change that verified clean still looked wrong on screen — the check confirmed the resource had changed, not that anything read it. The series, the baseline rule and the axis labels now resolve from the theme, and download is drawn first so it sits beneath upload as section 9 requires.
- **The update message overlapped the statistics labels.** It had been pinned to a row edge, and each time it was moved it simply collided with whatever that row held next — first the chart card, now the labels. It sits directly beneath the actions it reports on, which is the only place it has no neighbour to fight.

---

## [0.99.38] — 2026-08-04

### Fixed
- **The alert badge sat to the left of the bell.** It was the dock panel's first child with no dock set, so it took the default and docked left, appearing before the icon rather than at the end of the row. It docks right now.
- **The update message floated over the chart card.** It was pinned to the bottom of the statistics row with a negative margin; it belongs in the hero's own row, which is where it now sits.
- **The traffic chart used blue and pink**, a pair that predates the design and made the chart the only place in the interface using hues that mean nothing. Section 9 is explicit: upload is drawn in the text colour, download in the brand, and download draws underneath so the brand area reads as the larger mass. Red is the only decorative hue in this design, and the chart was the last thing disagreeing with that.

---

## [0.99.37] — 2026-08-04

### Fixed
- **The download, upload and connection cards were drawing on top of the statistics row.** Both occupied row 1 of the dashboard grid, so they overlapped rather than stacked. The design has no separate rate cards at all: those figures belong in the chart's header, because they are the chart's values — as cards above it they repeated what the graph already showed and cost a whole row to do it. They sit in the header now, each with the 8 × 2 colour tick the design uses in place of a legend box.
- **The primary action rendered as pale salmon.** It drew from the control library's accent chain, which derives a lighter, desaturated variant for dark themes — correct for chrome, wrong for a filled button. It is painted from GunWall's own brand token with white on it, which is what the design specifies, rather than hoping a derivation lands there.
- Removed a variable that was assigned five times and read never — it fed the status banner the hero replaced. The compiler had been saying so.

---

## [0.99.36] — 2026-08-04

### Fixed
- **The dashboard rebuild removed sixteen named elements the code still used**, which is twenty-eight compile errors. The replacement matched a larger block than intended and took the statistics row and status lines with the banner it was meant to replace.
  - The six figures are restored in the design's own arrangement — a divided row directly beneath the hero, separated by hairlines rather than sitting in a card, because they are a readout and not an object.
  - The shield graphic is *not* restored. The hero replaced what it did, so the code that painted it was removed rather than given elements to paint; keeping both would have meant two things claiming to state the posture.
- **The verification that missed this has been replaced.** It compared the code's references against a list of name prefixes — `Hero*`, `Nav*`, `Meta*` — so it could only find the classes of element already thought of, and sixteen names outside that list passed unnoticed. It now derives the set from the XAML itself and looks for any identifier the code accesses as an element, with no prefix assumptions.

---

## [0.99.35] — 2026-08-04

### Changed
- **The dashboard leads with posture rather than a title.** It had a generic "Dashboard" heading above a card restating the same thing in smaller type — two rows spent saying it twice. The page now opens with a kicker naming where the rules live, the state at 46px, one sentence of consequence, the actions that state is missing, and a meta column answering the questions a posture claim invites.
- **Every part of the hero is driven from real state.** The kicker, sentence and primary action differ across five conditions — no engine, lockdown, snoozed, protected, monitoring — because a hero reading "Protected" while the engine is idle would be worse than no hero at all.

### Added
- **A ruleset fingerprint**, and a real one: a SHA-256 over the things that actually change what the firewall does — mode, per-app verdicts, custom and system rules, blocked services — shown head-and-tail. Two machines showing the same fingerprint are enforcing the same policy, and one that changes when you changed nothing is worth investigating.
- **Uptime measured from when protection began**, not from process start. Those diverge the moment anyone toggles, and the honest number is the one answering "how long have I actually been covered?".
- **Top talkers and recent decisions**, side by side beneath the chart, from data the application already had: `TopAppBytes` and the packet log. The share bar turns red only when a row passes 60% of the largest, so it marks the outlier in whatever is actually happening — on a quiet machine nothing is red, on a busy one only the genuinely dominant application is. A fixed threshold would either shout constantly or never.

### Fixed
- The packet log's verdict colours were built from hardcoded literals predating the palette, so they did not follow a theme change and had drifted from the verdict colours used everywhere else. They resolve from the theme now.

---

## [0.99.34] — 2026-08-03

### Changed
- **Instrument Sans replaces Inter Tight**, in the four weights the design uses, alongside JetBrains Mono in two. Inter Tight was chosen from the earlier HTML export; the handoff names Instrument Sans and says plainly that Segoe UI is not a substitute. All six faces are static instances, because WPF renders a variable font's default instance only — a SemiBold request against a variable file returns Regular with no error to notice.
- **No system fallback**, on the spec's instruction. The reasoning is worth recording: a silent fall back to Segoe is worse than a visible failure, because the design's negative tracking at display sizes is set for these faces and Segoe at the same values looks wrong rather than merely different. A missing face should be obvious, not quietly absorbed.
- **Corner radii follow the design, not Fluent.** Controls are 7 and panels 12, where the Fluent default is 4 and 8. The spec calls this out by name, and it is one of three things it corrects that this project had already got wrong once.
- Component metrics from section 5: buttons 36 high with 18 or 15 of horizontal padding at 13/600 and 13/500, inputs 36, panel padding 22, body 13 and table cells 12.5.

---

## [0.99.33] — 2026-08-03

### Changed
- **The sidebar is rebuilt to the handoff: 238 pixels, grouped, horizontal rows.** It had been a 92-pixel strip of icon tiles, taken from an earlier reading of the design; the spec is explicit that the rail is wide, that rows read icon-then-label, and that they sit under three headings — MONITOR, ENFORCE and SYSTEM. The thirteen pages map onto those groups exactly, and the fuller names the design uses fit at this width: "Packet log", "DNS resolver", "Windows services", "Network scan".
- **The selection marker is a 2 × 16 rectangle in the gutter**, at −12, outside the row's padding box. The spec calls this out specifically: it is not a left border on the row, and drawing it as one would place it inside the rounded corner and clip. It grows from nothing over 150ms, with the hover tint at 120ms — both the spec's values.
- **The alert count is a badge rather than text.** It was being appended to the label as "Alerts (3)", which made the row's width change as the number did; in a narrow rail that pushed the label into an ellipsis. It is a fixed pill on the right now, capped at "99+".
- The sidebar header follows section 1: 20/20/18 padding, 24px mark, 14.5/600 wordmark, and the "ZERO TRUST EDGE" kicker.

---

## [0.99.32] — 2026-08-03

### Changed
- **Both palettes rewritten from the design handoff** (`docs/design/handoff/SPEC.md` section 2), which now lives in the repository alongside 32 rendered screens and a state gallery.
  - **The accent is red.** `#FF3B21` in dark, `#D92C11` in light. It is the only decoratively used hue: green and amber are *state* and never decoration, so a screen with nothing allowed, blocked or warning is red-and-ink only. Red doing double duty as the primary action *and* the blocked verdict is the design's decision rather than an oversight — in a firewall, the destructive action and the blocked outcome are the same idea.
  - **The window ground is `#0A0B0D`**, and the sidebar and content share it. Separation comes from hairlines (`#17191D`), not from stacked surfaces — the opposite of what the previous palette assumed. Panels are used only where a boundary is load-bearing.
  - The two themes are written out **separately, on the design's explicit instruction**: light is not an inversion, because the accent darkens and the status hues darken hard — the saturated dark-mode green and amber fail on white.
  - White is the foreground on the accent in **both** themes. Fluent pairs a light accent with black text in dark mode, so the library's derived value is wrong here and is replaced rather than worked around.

### Note
This supersedes much of the Fluent visual work. The library still supplies control behaviour — the window, Mica, the switch, the chrome — but the design is its own system and says so: 7px control radius rather than Fluent's 4, Lucide icon geometry rather than Segoe Fluent Icons, and no derivation of light from dark. Three of those are mistakes this project already made once and the spec names explicitly.

---

## [0.99.31] — 2026-08-03

### Added
- **The design's typefaces, embedded.** Inter Tight carries the interface and JetBrains Mono the data. Neither ships with Windows, so referencing them by name would have fallen back to Segoe UI on every machine except a designer's — they are resources in the assembly, with a system fallback after the comma so a failure to load degrades to Segoe rather than to whatever WPF picks when it cannot resolve a family at all.
  - Shipped as **static weight instances** rather than the variable files. WPF's variable-font support renders the default instance only: a SemiBold request against a variable file comes back Regular, with no error to notice. The 500 and 600 weights were instanced from the variable source and renamed into a single family so `FontWeight` resolves within it.
  - Both are OFL; the licences are in `third-party-licenses/`.
- **Monospace for machine data.** Addresses, MAC addresses and endpoints now render in JetBrains Mono with tabular figures across five columns. Every digit takes the same width, so a column of addresses lines up and a number that changes does not make the row jump. Names and descriptions stay in the interface face — monospace for prose would be an affectation, but for an IP address it is the difference between reading a column and scanning one.

---

## [0.99.30] — 2026-08-02

### Changed
- **The palette now comes from the console design, and it is a structural change rather than a recolour.** The interface previously drew the rail, the window and the content area from one value, so the whole window read as a single flat sheet no matter what else was adjusted. There are five distinct surface levels now — rail `#131417`, window `#16171A`, content `#1A1B1F`, card `#202227`, elevated `#24272D` — because depth in a dark interface comes from separating surfaces, not from adding shadows. The content column previously had no surface of its own at all; it showed whatever was behind it.
- The light theme was rebuilt on the same five-level structure inverted, so switching changes the brightness without changing how depth is expressed.
- **The accent is `#3B9DFF`**, a brighter blue than before, paired with a near-black foreground. That pairing is what makes it work: measured 6.71:1 against its own text and 6.11:1 against the content surface. Fluent already pairs a light accent with black text in dark mode, so the design and the library agree rather than fighting.
- Verdict and status colours were taken from the same specification, so allow, block and warning sit correctly on the new surfaces instead of being tuned for the old ones.

---

## [0.99.29] — 2026-08-02

### Changed
- **The theme switch carries its icon inside the knob, and animates.** A bare switch flanked by two static icons only says that two options exist; it does not say which one you are in. The moon and sun now ride inside the knob and cross over as it travels, so the control shows its current state rather than its available states. The library's `ToggleSwitch` has no slot for an icon, so this is a purpose-built template — but it follows the same motion convention as everything else: the knob travels in 167ms on a decelerating curve, and the icons swap in 80ms so the change lands *before* the knob settles rather than after, which would read as lag.

### Removed
- Three orphaned prompt-button colours. They were the muted fills of the hand-built prompt buttons; those derive from the library's template now and take its brushes, leaving the colours unreferenced — exactly the kind of leftover that gets copied later by someone assuming it is live. Every remaining literal colour in the styles is semantic: the verdict colours and the chart series, which must mean the same thing in both themes.

---

## [0.99.28] — 2026-08-02

### Fixed
- **The light theme rendered as light surfaces under white text.** The palette pointed each of its thirteen surface and text tokens at the control library's colour through a `DynamicResource`. That is tidier on paper and does not survive a theme change: switching replaces this project's dictionary while the library replaces its own at the same moment, so the two arrived out of step and the window was left half-converted. The values are copied concretely now — identical appearance, and nothing left to desynchronise. If the library's palette moves upstream, the thirteen keys to re-copy are named in the file.
- **The theme switch lost its sun and moon.** Adopting the library's `ToggleSwitch` dropped the icons the previous hand-built control carried, leaving a bare switch that said nothing about what it switched. The moon and sun sit either side of it again, so the control states its own subject rather than relying on the reader remembering which way is which.

---

## [0.99.27] — 2026-08-02

### Changed
- **The brand mark is now the wall.** Sixteen stones in four courses, three of which are not ordinary: one missing, one stopped in red, one drawn as an outline — a barrier, a block, and something under watch. It replaces the shield that preceded it, which said "security" in general where this says what GunWall actually does.
- The full brand kit lives in `branding/` — SVG source, PNG marks, lockups and app icons — so derived sizes come from artwork in the repository rather than being regenerated by guesswork.
- **The mark is applied everywhere it appears:** the application icon is rebuilt at nine sizes from the 1024-pixel master (downsampled from it rather than upscaled from something small), the window, taskbar, tray and title bar all resolve from that, and the navigation rail draws the same wall as geometry so it scales and takes the theme.
- The README opens with the horizontal lockup, with a reversed variant served to dark mode, and gains a short brand section. The previous logo file is deleted rather than left behind.

### Note
The red stone deliberately does **not** use the interface accent. In GunWall red means blocked, so the mark says the same thing the application does; making it the interaction colour would have taught two meanings for one colour, which is the confusion this palette was untangled to avoid.

---

## [0.99.26] — 2026-08-02

### Changed
- **A new application mark.** A shield with a wall course cut through its face — the two ideas the name joins, in one silhouette. It is drawn at eight times scale and downsampled into nine sizes from 16 to 256, because an icon is judged in a taskbar at 16 pixels far more often than in a folder at 256, and a thin outline that looks elegant large disappears small. The shapes are deliberately heavy for that reason.
- **The mark is now used everywhere it should be.** The window icon and taskbar come from the executable, the tray icon extracts from it, the title bar loads it through a pack URI (so it is embedded as a resource, not only stamped on the executable), and the navigation rail draws the same geometry as vector paths so it scales and takes the theme accent. The title bar previously used a stock `ShieldTask24` glyph — a symbol that happens to mean "security" rather than the mark people recognise.
- **The last legacy icon glyph is gone.** The sidebar's protection shield was a Segoe MDL2 character; it is a `SymbolIcon`. No Segoe MDL2 or Fluent-font character references remain in either window — only em-dashes, which are text.
- **Cards respond to the pointer.** The border brightens on hover. Deliberately a plain trigger rather than an animation: animating it would have to target the border brush's opacity, and that brush is a *shared* application resource — moving it would brighten every card in the window at once, and would throw outright if the brush is frozen. A `Border` style cannot introduce an overlay layer to fade instead, the way the navigation template does, so an instant state change is the honest answer rather than a broken smooth one.

---

## [0.99.25] — 2026-08-02

### Fixed
- **Cancelling the enable-protection dialog left the switch showing "on".** A `ToggleSwitch` has already moved by the time its Click event is raised, so returning without acting left the interface reporting protection that was not enabled — the one state it must never lie about. Cancelling now restores the switch from what the firewall actually reports.
- **Text was clipped in thirteen dropdowns, and the earlier diagnosis was wrong.** "Any" reading as "Anv" and "Country" losing its tail were **descenders cut off vertically**, not the horizontal clipping assumed twice before: every one carried a fixed height of 30 or 32 pixels, and the library's dropdown needs at least 33 — eight pixels of padding above and below roughly seventeen of text. The fixed heights are gone so each sizes to its content, and eleven text boxes beside them were converted to a minimum height so rows stay aligned.
- The Packets Log navigation label was truncated in a 56-pixel tile. It reads "Packets", which loses nothing — it is the only log page in the application.

---

## [0.99.24] — 2026-08-02

### Changed
- **The enable-protection confirmation is a Fluent dialog.** It was a Win32 message box — the most jarring thing left in the application, and it appeared at the single most important moment. Its wording was rewritten too: it now says what will happen rather than warning about it, and offers the Apps page as an alternative to answering prompts one at a time.
- **The prompt's badge is one mark instead of two.** A pin outline with a green "NEW" pill hung off its corner had the two shapes competing for the same space, and at that size the pill read as a stray dot rather than a label. It is a single tinted circle with the shield inside. The word itself is gone: the title already says this is first network access, so the badge was repeating it somewhere too small to read.

### Fixed
- **The rule dropdowns still clipped.** Widening them by guesswork was not enough, so the library's own measurements were read instead: its `ComboBox` spends about 49 pixels on chrome before any text — 10 and 10 of padding, 8 and 10 of chevron margin, and an 11-pixel chevron. The widths budget for that now rather than for the text alone.

---

## [0.99.23] — 2026-08-02

### Fixed
- **The protection pulse did not compile.** It used `KeyTime`, which lives in `System.Windows.Media.Animation` — a namespace this file does not import. It is now a single reversing animation instead of a key-frame sequence: fewer moving parts, and nothing outside the namespaces already in use. Worth recording why the offline check missed it: `CS0103` inside a `.xaml.cs` file is filtered, because WPF's generated field declarations produce that error when compiling away from Windows — which also hides genuinely unresolved names in exactly that file. A check for bare WPF type names without a covering `using` now runs alongside it.

---

## [0.99.22] — 2026-08-02

### Fixed
- **Four navigation tabs were off-screen.** The rail adopted the library's 60-pixel tile, which is sized for a rail of about six items; thirteen of them need 806 pixels and pushed Dashboard, Apps, Networks and Traffic above the visible area behind a scrollbar. The tile is 48 pixels now and all thirteen fit. Navigation you cannot see is worse than a tile that is not exactly to specification.
- **The connection prompt was almost invisible.** Aliasing the surfaces pointed `BgCard` at the library's card fill, which is a *translucent overlay* — correct in the main window, where it tints the Mica behind it, and useless in a transparent-background prompt where there is nothing behind it to tint. It uses the library's opaque surface now, at 96% opacity.
- **The accent stayed pale regardless of the seed.** The library takes the seed and, for a dark theme, uses a variant brightened by 17 and desaturated by 45 as the fill — so the lightening happens *after* the choice, and no seed avoids it. That is right for chrome on a dark surface but wrong for a filled button. Filled buttons are restored to the chosen accent, which is also the one measured for contrast; the lightened variant stays where the library intends it, on text and indicators.

### Added
- **The protection indicator pulses when the firewall is switched on.** Enabling protection is the most consequential action in this window and it happened with no acknowledgement at all. Only on the way on: celebrating the *removal* of protection would be the wrong signal, and motion that fires in both directions stops meaning anything.

---

## [0.99.21] — 2026-08-02

### Fixed
- **The build broke, and two toggles would have silently stopped working.** Migrating the switches changed their type but not what consumed them: a list was still declared as `List<CheckBox>`, which is the reported compile error, and *both* click handlers still matched `sender is not CheckBox`. That second one is the worse defect — it compiles perfectly, never matches, and makes every click do nothing at all. The list is typed to `ToggleButton` and both handlers match on it.

### Changed
- **GunWall's surface colours are now aliases of the library's.** This was the real reason the interface kept reading as its old self: its own surface and text tokens were referenced **115 times** across the window and control styles, against **18** references to the library's. The library was styling the controls while GunWall painted everything around them, so the two could never agree. Those thirteen tokens are now brushes whose colour points at the library's equivalent, which moves all 115 call sites without editing any of them.
  - The pointers are `DynamicResource`, not `StaticResource`, and that distinction matters: `ApplyTheme` loads the palette file standalone when switching themes, and a static alias would resolve against that lone dictionary — where the library's colours are not in scope — instead of the application. Late binding is what lets the alias survive the swap.
  - What stays GunWall's own is what carries meaning rather than surface: the allow/block/warn verdict colours and the chart series. "Allowed" has to mean the same thing in both themes, and no control library has an opinion about that.

---

## [0.99.20] — 2026-08-02

### Changed
- **Every switch in the application is now the library's own.** The four remaining hand-templated toggles — the theme switch and the ones built in code for blocklists and system rules — are `ToggleSwitch` controls. It derives from `ToggleButton`, so `IsChecked`, `Click` and `Tag` carried over untouched, and the knob animation and focus states come with it. A hand-drawn imitation of a control the library already provides has no upside; it can only drift away from the thing it imitates.

### Removed
- Six dead styles: `SlideToggle` and `ThemeSwitch` (superseded above), `SideNavIcon` (left behind when the rail moved to Fluent icons), and `TabButton`/`TabIcon`/`TabLabel` from a tab strip this window no longer has. The style dictionary is down from seventeen to eleven, none unused. Dead styles are not harmless — they get maintained, copied and reasoned about as though they were live, and this set was found by a check for definitions nothing references rather than by reading.

---

## [0.99.19] — 2026-08-01

### Added
- **The navigation rail animates its states**, on the library's own timings — and those are deliberately asymmetric: 167 milliseconds in, 80 out. Arriving gently and leaving quickly is what makes a surface feel responsive; an equal fade in both directions reads as hesitation. Hover and selection are separate layers so each can fade independently, and the selection indicator grows from nothing to its full height rather than appearing, exactly as the library does it. Opacity and height are animated rather than colours, which is both cheaper and smoother than interpolating brushes.
- **The connection prompt uses Fluent icons.** Its six glyphs were Segoe MDL2 characters set as text; they are `SymbolIcon` elements now, and no legacy icon-font reference remains in that window. The details chevron changes by setting `Symbol` rather than `Text` — a `SymbolIcon` ignores `Text`, so the previous approach would have compiled and quietly done nothing.

---

## [0.99.18] — 2026-08-01

### Fixed
- **White text on the accent button, properly this time.** The previous release retuned the seed colour, which could not have worked: Fluent *lightens* the accent for a dark theme so it stands off a dark surface, then pairs it with **black** text — `TextOnAccentFillColorPrimary` is `#000000` in dark and `#FFFFFF` in light. The button hardcoded white, so the foreground was simply the wrong half of the pair and no amount of adjusting the background would fix it. Both halves now come from the library and stay in step in either theme.
- **Dropdowns clipped their own contents** — "Any" and "Outbound" were cut off. Their widths were measured against the old dropdown template; the library's has a wider chevron well and different padding. They size to their content now, and two further dropdowns that would have clipped next were widened at the same time.

### Changed
- **The panel entrance matches the library's FadeInWithSlide.** It was translating 12 pixels with a cubic ease, against the library's 30 pixels with a deceleration ratio of 0.7 — which is why the motion felt unlike the rest of the surface. A deceleration ratio front-loads the movement so content arrives and settles; an easing function distributes it evenly and reads as a slower slide.
- Removed a `PanelTransition` style that was defined and never applied to anything — a quiet way for an interface to look animated while standing still. The entrance runs in code, because it has to fire on every navigation rather than once when an element loads.

### Performance
- The sampling loop was reviewed rather than assumed: the expensive list rebuilds are already gated on their panel being visible, and the 250 ms graph timer exits immediately when the dashboard is not shown. No change was needed, and none was made for its own sake.

---

## [0.99.17] — 2026-08-01

### Fixed
- **Services and Scan were blank.** Merging the two rules pages wrapped their content in a scroller, and both of those panels sat *between* the custom rules and the system rule library in the file — so they were swallowed into the wrapper and only rendered when Rules was selected. They are top-level panels again, with the library correctly nested inside the Rules page. The structure is now checked by walking the parsed element tree rather than by reading the markup, since this is precisely the kind of error that looks right in a diff.
- **The Alerts navigation item kept the old horizontal layout.** Its label carries a name for the unread count, which the conversion pattern did not allow for, so it alone was left with the icon beside the text. A previous check reported all thirteen as converted; that check was wrong, and it now verifies the absence of the old layout rather than the presence of the new one.
- **The protection card in the rail was clipped**, showing "M" and "W:". A card with an icon and two lines of text beside it cannot fit 92 pixels. It now reads as a shield above a single word, with the full state on hover.
- **White text on the accent was unreadable.** The accent measured 2.7:1 against white — the minimum for body text is 4.5 — which is the blending being reported. The seed is now #3A86E0, measuring 4.4:1 against white *and* 4.4:1 against the dark surface, so it carries white lettering and still stands off the background. The library derives its variants from that seed.

---

## [0.99.16] — 2026-08-01

### Changed
- **The navigation rail was rebuilt on the library's LeftFluent specification** — the one its own gallery uses. Items are now 60 by 60 tiles with a 24-pixel icon above an 11-pixel label, and the selected item is signalled twice, by a filled background *and* an accent-coloured icon, which is how the library makes selection read instantly. The previous attempt used the *standard* NavigationViewItem metrics — a 36-pixel row with the icon beside the label. Both are real parts of the library; matching the wrong one is why it did not resemble the screenshots it was meant to.
- **The rail narrowed from 218 to 92 pixels**, returning about 126 pixels to the content and letting the window material show across more of the window.
- **Custom rules and the system rule library share one Rules page**, custom first. They answer the same question — what have I told the firewall to do — and separating them made the answer take two places. A defect was fixed on the way: the library was built only when its old tab opened, so on the merged page it would have stayed permanently empty. The dashboard's system-rule figure also still pointed at the removed navigation item and would have thrown when clicked.
- **Connections is now Networks; Network is now Scan.**
- **The panel transition matches the library's FadeInWithSlide exactly**: translate from 30 with a deceleration ratio of 0.7, rather than 20 with a cubic ease. A deceleration ratio front-loads the movement, so content arrives and settles; an easing function distributes it differently and reads as a slower slide.

---

## [0.99.15] — 2026-08-01

### Changed
- **The navigation rail was rebuilt to the library's own NavigationViewItem specification** — geometry read from `NavigationLeftFluent.xaml` rather than estimated: a 4-pixel corner radius, a 2-pixel top margin, and a 3 by 24 pixel selection indicator offset into the pane gutter. It uses the library's own state brushes, so the rail is drawn from exactly the same values its real control would use.
- **All fourteen navigation glyphs are now Fluent system icons** (`ui:SymbolIcon`) rather than Segoe MDL2 characters. Every symbol was checked against the library's `SymbolRegular` enum before being used, since a wrong name compiles happily and renders nothing.

### Note on `ui:NavigationView`
The control itself was examined and deliberately not adopted. It throws unless every item names a `TargetPageType`: it navigates a `Frame` between `Page` classes, whereas this window keeps all fourteen panels inline and switches their visibility. Adopting it would mean splitting the window into fourteen pages and re-plumbing the one-second sampling loop that reaches into their elements directly — a rewrite of the application shell, not a styling change. The rail now matches its appearance exactly, which was the goal, and the swap remains available later without the look changing.

---

## [0.99.14] — 2026-08-01

### Changed
- **The main window is now a Fluent window with an application-drawn title bar.** With the system caption suppressed, the window material runs all the way to the top edge instead of stopping beneath a strip of system chrome — which is the single most visible difference between a Fluent window and a stock one. Rounded corners are requested, and the title bar carries the shield mark so the identity reads in the taskbar preview and the Alt-Tab card.
- The DWM dark-caption call is kept but re-scoped: the window no longer has a system caption, so it now only hints how the surrounding frame is composited. Its comment says so rather than leaving a future reader to work out why it is still there.

### Notes
- Close-to-tray is unaffected: the title bar's close button raises the same `Closing` event the existing handler already intercepts.
- The layout is re-nested one level (title bar row above the previous root grid) rather than rebuilt, so every named element and event handler is unchanged — verified rather than assumed.
### Fixed
- **Mica could never have appeared.** The window set `Background="{DynamicResource BgPrimary}"` as a local value. The library clears the background to transparent before applying a backdrop, but it does so through `SetCurrentValue`, which a locally set value outranks — so the request for Mica was made and silently discarded. Their own source states the rule outright: backdrop effects are not applied when the window has an opaque background. The runtime background is gone; a design-time one remains so the Visual Studio designer still shows a surface, which is how the library's own gallery handles it.

---

## [0.99.13] — 2026-08-01

### Changed
- **The control library now derives its own palette instead of having one imposed on it.** The previous attempt restated a dozen of its colour keys by hand. That was the wrong shape and it is why the result looked flat: the library *computes* its accent palette from a single seed — lighter variants for a dark theme, darker ones for a light theme — and writes around fourteen resources from it. Fixing a handful by hand left the rest at their defaults, so half the accent system was GunWall's and half was not, and the light theme was never derived at all. It is now given the seed colour and the theme and derives the whole set consistently. The two bridge dictionaries are deleted.
- **Mica is requested for the window.** It is the translucent material Windows 11 uses; the library checks whether the system can provide it and falls back on its own where it cannot.
- **GunWall's surfaces were re-based on the library's neutral (#202020 dark, #F3F3F3 light).** The navy chosen earlier cannot survive alongside it: the library's cards and controls are *translucent overlays* that tint whatever sits behind them, which is what lets a window material show through. A competing solid colour underneath would either cancel that or clash with it. This is not a retreat from having a palette — GunWall's identity lives in the accent and the status colours, and those stay.

---

## [0.99.12] — 2026-08-01

### Fixed
- **The panel transition style would not compile (MC3088).** Its `Style.Triggers` block sat between two `Setter` elements; XAML requires property elements before or after an element's content, never interleaved. Setters now come first and the trigger block last. Worth noting why the pre-release check missed it: the file is perfectly well-formed *XML*, so parsing it proved nothing about whether it is valid *XAML*. The verification now checks that ordering rule directly, across every style in the project.

---

## [0.99.11] — 2026-08-01

### Changed
- **Verified the integration against WPF UI's actual source** rather than inferring it. The findings mattered: the library auto-applies its styles to plain framework controls (`<Style BasedOn="{StaticResource DefaultButtonStyle}" TargetType="{x:Type Button}" />` with no key), so every ordinary Button, ScrollBar, ScrollViewer and ToolTip is already Fluent. Its ListView styles, however, target *its own* ListView type rather than the framework one, so this project's list styles are correctly retained instead of being redundant.
- The lists now draw from the library's own tokens — `ControlCornerRadius`, `ListViewItemBackgroundPointerOver` — so a row and the controls beside it come from one set of values and cannot drift apart. Every token depended on was confirmed present in the library source before being used.

---

## [0.99.9] — 2026-08-01

### Added
- **WPF UI (lepoco/wpfui, MIT) now supplies the Fluent control set.** Its dictionaries are merged ahead of GunWall's own, so anything this project defines still wins where it needs to. Its licence is reproduced in `third-party-licenses/`, as the MIT terms require.

### Changed
- **The dependency policy is narrower and more honest than it was.** GunWall claimed zero packages; it now has one, for the interface. The claim that was doing the actual work has been kept and stated precisely: **no third-party code runs in the filtering path.** The WFP engine, rule evaluator, DNS resolver and rule store still depend on nothing beyond the .NET base class library and Win32, so the part of this program that decides whether traffic lives or dies remains readable end to end. A control library draws buttons and has no access to any of that. Four documents claimed the old policy and all four have been updated rather than left to age.
- Styles for ComboBox, ComboBoxItem, PasswordBox, TextBox, ContextMenu, MenuItem and Separator were removed from this project so WPF UI's versions apply. Because GunWall's dictionaries merge last, leaving them in place would have silently cancelled the upgrade for exactly the controls it most improves. What stays is what carries a decision a library cannot know: the type ramp, the list metrics the fixed-width columns depend on, and every keyed style.

### Fixed
- **The two palettes would not have matched.** WPF UI ships its own dark theme built on neutral greys (#202020, #1C1C1C); GunWall's is navy. Left alone, every control the library styles — text boxes, dropdowns, menus — would have sat as a grey island on a navy panel, which reads as two applications sharing a window. A bridge dictionary restates WPF UI's own colour tokens in GunWall's palette, merged between their theme and their controls so their templates resolve our values. Their translucent control fills are deliberately left alone: an overlay tints to whatever is beneath it, so those already pick up our surfaces.
- **Switching to the light theme would have left the library dark.** The palette swap only replaced GunWall's dictionary; the bridge is now swapped with it, and both bridges are checked to define an identical set of keys.
- **Theme switching assumed the palette was the first merged dictionary** and replaced index 0 outright. That held only while GunWall's palette happened to be merged first; adding any dictionary ahead of it would have made switching themes overwrite that library instead. The palette is now located by name, so merge order is free to change.

---

## [0.99.8] — 2026-08-01

### Changed
- **List rows had the same defect as the navigation rail:** hover and selection were painted with the same colour, so a row you were pointing at looked identical to one you had chosen. They are separate surfaces now.
- **One set of control metrics.** Text boxes, dropdowns, list rows and column headers each carried their own height, corner radius and font size — four controls, four opinions. They now share a 32-pixel minimum height, a 4-pixel radius and the type ramp.
- **The dashboard figures are evenly distributed** rather than left-packed with hand-set 28-pixel gaps. Six numbers separated by arbitrary margins read as a jumble; the same six on a shared rhythm read as a summary.

---

## [0.99.7] — 2026-08-01

### Changed
- **Green was doing two unrelated jobs.** It marked the primary action *and* it meant "allowed" — the same colour on a button you should press and on a verdict you should notice, which is a large part of why the interface read as noisy. Interaction now uses a blue accent, as Fluent does; green and red are reserved for what a firewall actually decides.
- **A named type ramp replaces nine unrelated font sizes.** There were sizes of 11, 11.5, 12, 12.5, 13, 14, 16, 18 and 24 in the styles with no relationship between them, which is what makes text look placed rather than set. Body deliberately stays at 13 rather than Fluent's 14, because the lists have fixed column widths and widening the text without re-measuring every column would truncate names.
- **The navigation rail was rebuilt on Fluent NavigationView proportions.** Hover and selected were painted with the same colour, so pointing at an item looked identical to having chosen it — the one thing a navigation list must make obvious. They are separate surfaces now, the selected label is weighted, and the indicator is a short centred pill rather than a full-height bar.

---

## [0.99.6] — 2026-08-01

### Fixed
- **The connection prompt appeared too high on the screen.** Its position subtracted a hardcoded 380 pixels for the window height — a guess written when the window was that tall. After the prompt was rebuilt at roughly half that, it floated well above the corner it belonged in. The height is now measured rather than assumed, which means the placement happens once the window has actually been laid out, and again whenever it resizes so that opening Details grows it upward from the corner instead of walking it down off the screen. The shadow margin is accounted for, so the visible card sits the intended distance from the edge rather than the invisible window bounds.
- The prompt now appears on the display the pointer is on rather than always the primary one, with the placement scaled for the current DPI and clamped inside the work area.
- The blocked-app title was too long for the title line and truncated mid-word. It is shorter now, with the explanation moved to the subtitle where there is room for it.

### Changed
- **Cards are defined by their edge instead of a glow.** Every card carried a 22-pixel drop shadow, which softens the very boundary a card exists to draw — and costs a blur pass per card on a window that shows a dozen. They are flat now, with the one-pixel stroke doing the work, as Fluent does it; shadow is reserved for things that genuinely float above the page.
- Card radius came down from 14 to 8, completing the single radius scale started in 0.99.5.

---

## [0.99.5] — 2026-08-01

### Changed
- **Buttons were rebuilt to Fluent geometry.** They carried a 10-pixel corner radius on a 32-pixel body, which makes every button read as a pill — the single thing most responsible for the interface looking generic. Radius is now 4, height is fixed at 32, and padding is consistent, matching what Windows 11 itself uses.
- **One corner-radius scale across the whole application:** 4 for controls, 8 for cards and flyouts, 12 for large surfaces. Values of 9, 10, 11 and 15 had accumulated in different places, which is what makes an interface look assembled rather than designed.
- **Enabling and disabling the firewall is a switch.** It was a button that renamed itself between "Enable Firewall" and "Disable Firewall", which asks the reader to work out the current state from a verb. A switch shows the state instead of describing it, and it is labelled ON/OFF so it reads from across the room.

---

## [0.99.4] — 2026-08-01

### Changed
- **The connection prompt was rebuilt.** It had grown into a tall rounded card with a bright green primary button and five always-visible detail rows — the shape a dialog takes when nobody decides what it is for. It now asks one question in the space it needs: a ringed badge, a title, and two lines saying which application and where it is going, with the address, port, path and time behind **Details**.
- **The two action buttons are deliberately identical in colour.** A green Allow beside a red Block turns a decision into a reflex, and the reflex people learn is to click the coloured one — which in a security prompt is the wrong lesson to teach. The labels carry the meaning, the icons separate them at a glance, and dismissing the window still blocks.
- The corner radius, shadow and type scale were all pulled in. A window that interrupts someone unbidden should take as little room and attention as it can while still being answerable.
- The signature verdict moved into a chip beside the application name — one word, with the full finding on hover. The endpoint line now shows the hostname in place of the address as soon as one resolves, with the port appended, since a name is something a person can recognise or distrust and an address is not.

---

## [0.99.3] — 2026-08-01

### Changed
- **The dark theme is now a lifted navy rather than a near-black.** The previous pass went too far toward black: a monitoring tool is read for long stretches, and a raised, distinctly blue base is easier to sit with while giving the status colours somewhere to sit without glowing. The map is deliberately inverted — its landmasses are lighter than the page — so geography reads as the subject rather than the background. The light theme was retuned to match, so switching changes the brightness and not the personality.
- **The approval prompt opens compact.** It interrupts whatever the person was doing, so it now asks one short question — which application, connecting where — with **Details** revealing the address, host, port, path and time beneath it. Opening the details stops any countdown, on the reasoning that someone reading them is deciding rather than ignoring the prompt.
- The Windows notification for first network activity now names the destination rather than saying only that something is connecting, which was not enough to judge anything by.

---

## [0.99.2] — 2026-08-01

### Changed
- **Visual refresh, and a palette that can actually be changed.** The neutral ramp now carries a faint cool cast rather than being pure grey — a small shift, but it is the difference between a dark interface that reads as a decision and one that reads as a default. Both themes were rebuilt around the same structure so switching changes the brightness, not the personality.
- **The palette grew from 12 tokens to 28, matched across both themes.** Interaction states (hover, pressed, selected, focus ring), a third level of text emphasis, warning and information pills, chart and map surfaces, and four named data-series colours all have names now. Thirty colour values had been written directly into the window and controls, where no theme could reach them; fourteen are now tokens and the rest were already theme-invariant accents. The only literal colour left in the window is inside a sentence explaining hex codes to the user.
- Every referenced token is verified to resolve, and both themes are checked to define the same set, so a control can no longer end up with no brush at runtime.

---

## [0.99.1] — 2026-07-31

### Fixed
- **The 0.99.0 source did not compile.** The tamper-detection code referred to an `EngineStarted` property that had never been written — the codebase expresses the same thing as `EngineHandle != IntPtr.Zero`. The property now exists and both call sites resolve. The reason this escaped the pre-release check is worth recording: the offline compile filtered `CS0103` (unknown name) everywhere, because WPF's generated field declarations produce that error for `MainWindow.xaml.cs` when compiling away from Windows. Outside XAML code-behind there are no generated fields, so `CS0103` there is always genuine. The check now scopes that suppression to `.xaml.cs` files only.

---

## [0.99.0] — 2026-07-30

### Added
- **Tamper detection and self-healing for the firewall's filters.** Every 30 seconds GunWall asks the kernel whether each filter it installed is still there, and re-applies any that are not — raising an alert naming how many were removed. A manual check is available in Settings → Diagnostics, which also proves the recovery path by adding and deleting a throwaway filter, so the escape hatch every other safeguard depends on is demonstrated rather than assumed.
- Filter-integrity figures in the diagnostics export.

### Note on scope
The roadmap proposed protecting these objects with an access-control list. That was examined and deliberately not built: GunWall runs elevated as the user rather than as the system, so any descriptor restrictive enough to stop another administrator process would equally lock GunWall out of its own filters, with no way back. Genuine prevention needs the privilege split tracked for 1.0. What ships here is the part that can be done honestly — removal is no longer silent or lasting. A run of engine errors is deliberately never treated as tampering, so the watch cannot cry wolf and cannot trigger a needless rebuild.

---

## [0.98.0] — 2026-07-30

### Added
- **Per-service rules.** A rule written against an executable applies to everything inside it, and dozens of Windows services share a handful of `svchost.exe` processes — so blocking svchost to stop telemetry also stopped Windows Update, DHCP and time synchronisation. Services can now be blocked individually, by their own identity, from the Services page. Others in the same process are unaffected.
  - Enforcement uses the `ALE_USER_ID` condition against a security descriptor naming the service's own SID, on outbound and inbound layers for both address families.
  - The SID is derived from the service name exactly as Windows derives it — uppercase, UTF-16, SHA-1, read as five little-endian values — so it needs no privileges and no system call. It is checked in tests against Microsoft's published value for `TrustedInstaller`, because a wrong SID yields a filter that silently matches nothing rather than an error.
  - Rules are stored by service name, so they survive the service moving between host processes, and are re-asserted when the engine is rebuilt.
  - A rule that installs no filters is reported rather than recorded, so the interface never claims a block that does not exist.
- The Services page shows which services are blocked, and blocked-service names appear in the diagnostics export.

This completes what per-service attribution began in 0.85.0: that release made it possible to see which service was talking, this one makes it possible to do something about one without affecting the rest.

---

## [0.97.1] — 2026-07-29

### Fixed
- **Blocklist enforcement could install a machine-wide block on a loopback or private address.** Every hosts file opens by mapping `localhost` and friends to 127.0.0.1, and those lines were being accepted as blocklist entries; the enforcement then dutifully blocked the address they resolved to. Only the infrastructure loopback permit, which outranks it, prevented the machine being cut off from itself — that was luck, not design. Two independent guards now each stop this on their own: loopback plumbing (`localhost`, `broadcasthost`, the `ip6-*` names) is rejected as a blocklist entry, and enforcement will only ever target a public unicast address. Multicast and broadcast are excluded too, since a global block on the mDNS group would break local network discovery.

### Changed
- The blocklist description now states the real limitation: connection-layer blocking depends on Windows performing the lookup, so a browser using its own encrypted DNS is not covered until that setting is turned off in the browser.

---

## [0.97.0] — 2026-07-29

### Fixed
- **The DNS blocklist blocked nothing.** It only ever applied to lookups GunWall itself answered, so once the machine stopped sending its DNS here — deliberately, in 0.95.0 — the list became inert while the interface went on implying it worked. Adding a domain appeared to succeed and had no effect.

### Added
- **Blocklist enforcement at the connection layer.** The passive DNS watch knows which addresses each name resolved to, so a connection to an address belonging to a blocked domain is now blocked in the kernel and the existing session torn down. This is stronger than refusing the lookup: it holds for applications that bring their own resolver and never ask Windows at all, and it cannot be evaded by choosing a different DNS server. Filters are stored per domain, so removing a domain from the list removes everything it accumulated.
- A global remote-address block filter in the WFP engine, at the user-block weight, for enforcement that is not tied to a single application.

### Changed
- "Block direct connections" no longer requires GunWall's resolver to be running — it reads the same shared observations as domain rules.
- The blocklist description now states how blocking is actually applied, rather than implying that entries take effect on their own.

---

## [0.96.1] — 2026-07-29

### Fixed
- **The application terminated shortly after launch.** Two mistakes in the new DNS observer's native structure declarations, both from describing a layout by hand instead of reusing the one already proven in the byte meter:
  - `EVENT_TRACE_LOGFILEW` was declared sequentially with a guessed 208-byte gap for its two embedded structures. Those are 88 and 280 bytes, which places `EventRecordCallback` at offset 424; the hand-written version put it near 264. `OpenTrace` therefore read an arbitrary value as the callback address and `ProcessTrace` called into it, ending the process outright — with no managed exception and nothing in the log beyond a second startup line.
  - `EVENT_RECORD` had `ProviderId` and `EventId` transposed, so even once the session ran, no event would ever have matched and nothing would have been recorded.
  Both structures now use the explicit offsets shared with the byte meter, which is hardware-proven at over 110,000 events.
- **A crash-loop guard.** A fault inside an ETW callback ends the process immediately, so an application that dies during startup can otherwise never be recovered from its own interface. A marker is now written before the session is touched and cleared once it has run without incident; a launch that finds the marker still present skips the observer and says so, rather than repeating the crash. Turning the setting off and on again is a genuine retry.

### Added
- Offset assertions for both native structures, derived from the documented field layouts and checked against what the code declares — so this class of mistake fails a test rather than a machine.

---

## [0.96.0] — 2026-07-27

### Added
- **Passive observation of the system's DNS lookups**, restoring what removing DNS redirection took away. Domain rules and the "block direct connections" scope both need to know which name produced an address; until now the only source was GunWall's own resolver, so both were blind unless something was pointed at it. GunWall now subscribes to the events the Windows DNS client already emits and reads the results. It claims nothing, rewrites nothing and answers nothing — so unlike redirection it cannot come into conflict with security software or a VPN over ownership of port 53, and it sees every lookup the machine makes rather than only those routed through GunWall.
- A shared name-to-address memory that both the resolver and the observer write to, so the rule engine reads one source regardless of where a lookup was answered. IPv4-mapped IPv6 answers resolve to the same host, and aliases are deliberately never recorded as destinations.
- A **Names known** counter in the DNS panel and a **DNS watch** line in App Health, both stating plainly when domain rules have no data to match on. Observer event, answer and parse-failure counts appear in the diagnostics export.

### Changed
- Domain rules and direct-connection detection no longer require GunWall's resolver to be running.

---

## [0.95.1] — 2026-07-27

### Fixed
- **The removal migration could itself strand an adapter.** Restoring only the adapters recorded in the saved list left behind any that the old redirect had touched without recording — one that came up after the capture, or the case where a crash-leftover state was deliberately saved as nothing. Those would have kept pointing at the loopback resolver with no interface left to change them. The migration now also sweeps every adapter and returns any still aimed at 127.0.0.1 or ::1 to automatic.
- Corrected the claim that GunWall no longer changes this PC's DNS at all: *Security → Filtering DNS* still assigns a public resolver when asked. It never claims port 53 locally, so it carries none of the conflict that caused the removal.

---

## [0.95.0] — 2026-07-27

### Removed
- **"Route this PC's DNS through GunWall"**, along with the Gaming Session bypass that existed to suspend it. Redirecting the machine's DNS means claiming port 53, which puts GunWall in direct competition with other software that also claims it — security suites' DNS protection and VPN clients' leak protection in particular. Testing on hardware showed the failure precisely: plain UDP and DNS-shaped UDP both crossed loopback normally, while replies from the resolver on port 53 were discarded before delivery, with the resolver reporting every query answered. The result is a machine that appears to lose its internet connection, from a cause outside the firewall's control and impossible to fix in software. A feature that fails that way, on an unpredictable subset of machines, is not worth its cost.
- GunWall no longer points this PC's DNS at itself. The code that redirected adapters to the loopback resolver has been removed outright. *Security → Filtering DNS* is unaffected and still sets a public resolver (Cloudflare, Quad9, AdGuard) on request — that is an explicit choice of upstream provider and never claims port 53 locally, so it carries none of the conflict described above.

### Changed
- **Upgrading is safe even if routing was switched on.** On first launch the saved routing state is detected, the adapters are restored to the servers they used before, and the state is cleared. Restoring the saved list alone is not enough: the old redirect applied to whichever adapters were active when it ran, so one that appeared later could be redirected without ever being recorded, and a crash-leftover state was deliberately saved as nothing at all. The migration therefore also sweeps every adapter and returns any still aimed at the loopback resolver to automatic — so removing the feature cannot strand a machine with DNS pointing somewhere it can no longer manage. The sweep runs only during this one-time migration, never on every launch, because setting DNS to 127.0.0.1 by hand is now a legitimate way to use the resolver and must not be undone. A shutdown-time restore is retained as a further line of defence.
- The resolver keeps everything that did not depend on system routing: blocklists, DNS-over-HTTPS, CNAME-cloaking defence, the query log, and the name-to-address history that domain rules and the "block direct connections" scope rely on. Point an application — or this PC's DNS, deliberately and by hand — at 127.0.0.1 to use it.
- With nothing on the machine depending on GunWall for name resolution, fail-closed now means exactly that: a failed encrypted lookup fails rather than quietly falling back to plaintext.

---

## [0.94.0] — 2026-07-26

### Added
- **DNS-shaped loopback probe**, completing the diagnosis of the DNS-routing outage. Testing on real hardware established that plain UDP crosses loopback normally while the resolver's replies — sent successfully, with no send failures — are destroyed before delivery. Nothing in GunWall treats those two cases differently, so the difference is imposed from outside the application. The path test now also sends a genuine DNS message between two ordinary sockets, so the results triangulate the cause: whether loopback UDP is broken generally, whether DNS messages are dropped regardless of port, or whether port 53 specifically has been taken over. The verdict names the likely causes — security software with DNS protection, or a VPN client's DNS leak protection — and gives an ordered way to confirm which, including re-testing on port 5353.

---

## [0.93.0] — 2026-07-26

### Fixed
- **Blocklist entries that could never match, accepted silently.** A pasted URL such as `https://www.example.com/` was stored verbatim, and since DNS blocking matches host names, it could never match anything — the entry looked applied and did nothing. Lines are now reduced to the host name they mean: schemes, paths, queries, credentials, ports, `*.` wildcards and leading dots are all stripped, and hosts-file lines are understood. Anything genuinely unusable — a bare IP address, invalid characters, several words on one line — is now reported rather than quietly turned into a fragment.
- Applying the blocklist now clears the resolver's cache and flushes the Windows DNS cache. Without that, a name resolved before the rule existed kept being answered from cache, so a correct new block appeared not to work.

### Added
- Applying a blocklist reports what each line became: entries that were read as a domain name, entries that were ignored and why, and a reminder that blocking a name covers its subdomains but not its parent.

### Added
- **Raw loopback probe in the DNS path test.** Before testing the resolver, GunWall now sends a plain UDP datagram between two sockets inside its own process, with the resolver not involved at all. This separates two very different situations that previously looked identical: a fault in the resolver, versus loopback UDP delivery being broken on the machine by another network filter driver — in which case no local DNS server of any kind can work, and it is not something GunWall can fix in software.
- The resolver probe now samples its own receive and reply counters around the query, so a timeout reports whether the query was dropped on the way in or the reply was dropped on the way back.

### Fixed
- `FWP_CONDITION_FLAG_IS_APPCONTAINER_LOOPBACK` was `0x00000400`; the correct value is `0x00400000` (verified against `fwptypes.h` and Microsoft's win32metadata). This affected stealth mode's ICMP suppression, which used the flag to exempt loopback traffic.

---

## [0.92.0] — 2026-07-26

### Added
- **Diagnosis tooling for the DNS routing problem.** Three previous attempts at this fault were based on plausible theories that the logs could neither confirm nor rule out, because the resolver reported success for work whose outcome it never checked. This release adds the missing observability rather than another guess.
  - **Test DNS path** (DNS panel) sends a real DNS query to GunWall's own resolver over loopback — exactly as Windows does — on both IPv4 and IPv6, and reports the response code, answer count, round-trip time, and whether the reply's transaction ID matches. This distinguishes the two possibilities the counters cannot: a resolver that answers correctly but whose replies never reach the client, versus one the client never reaches at all.
  - The resolver now confirms **which loopback endpoints it actually bound**, rather than only logging failures, and counts queries received per address family, replies sent, and reply-send failures. A reply that fails to send was previously invisible: the query was recorded as answered while the client saw nothing and retried.
  - The diagnostics bundle now captures the DNS configuration **Windows is really using** — per-adapter servers for both address families, plus the **Name Resolution Policy Table**. NRPT rules override per-adapter DNS, so a VPN or mesh client with rules there wins over GunWall's redirection; `ipconfig` alone does not show them.

---

## [0.91.0] — 2026-07-26

### Fixed
- **Cached failures breaking name resolution — the real cause of the routing outage.** The response code of an upstream reply was never checked anywhere. Two consequences compounded: a `SERVFAIL` or `REFUSED` arrives as a perfectly valid HTTP 200 over DNS-over-HTTPS, so it was counted as a successful lookup (which is why diagnostics reported zero DoH failures during an outage); and it was then written to the cache, where the TTL fallback for an answer-less response is a full 60 seconds. Every subsequent lookup for that name was served the cached failure, and because clients retry hard on failure, they kept hitting the same poisoned entry — one transient upstream hiccup became a sustained outage for that name, while GunWall reported that it had answered every query. Switching adapters over to the resolver is exactly when such a hiccup occurs, which is why the problem appeared the moment routing was enabled and disappeared when it was turned off.
  - Upstream responses are now validated: only `NOERROR` and `NXDOMAIN` count as answers. Failure codes are treated as failures, so the retry and plaintext-fallback paths engage as intended.
  - Only genuine answers are cached. `NXDOMAIN` is cached briefly (30 s) rather than for the full TTL, since a stale "does not exist" is indistinguishable from a broken connection.
  - The cache is flushed when DNS routing is switched on or off, and on any resolver configuration change, so nothing captured mid-change can be served.
  - Diagnostics report an `upstreamRefused` count, making DNS-level failures visible instead of being hidden inside the success counter.

---

## [0.90.0] — 2026-07-25

### Fixed
- **Internet still dropping when routing this PC's DNS through GunWall — the real cause.** The resolver bound only IPv4 loopback (127.0.0.1) and routing set only the IPv4 DNS server, but Windows resolves over IPv6 as well and prefers it. With a VPN active, the machine kept an IPv6 DNS server (often the tunnel's) and sent lookups there, bypassing GunWall entirely; when that path was slow or unreachable, names "could not be found" even though GunWall's resolver was healthy and caching correctly. The resolver now also listens on IPv6 loopback (::1), routing points IPv6 DNS at ::1 too, and restore returns both families to automatic. This is the fix for the reported outage; the v0.89 connection-pool work stands, but the true problem was the IPv6 bypass.

---

## [0.89.0] — 2026-07-25

### Fixed
- **Internet dropping when this PC's DNS is routed through GunWall.** Two problems compounded. First, the DoH client used a single shared connection with a global 5-second timeout, so against a slower endpoint one slow request's timeout could abort the shared connection and break the next several in flight — seen as bursts of failures (one endpoint measured 208 aborted lookups against 82 successes, while a faster endpoint had zero). The client now uses a pooled, kept-warm `SocketsHttpHandler` with no global timeout; each query is bounded by its own token and retried once on the warm connection. Second, and more seriously, when a lookup did fail while the machine's own DNS pointed at GunWall, the OS got no answer and the machine appeared to lose internet. GunWall now keeps a plaintext path of last resort **whenever system DNS is routed through it**, so routed resolution can never black-hole — while still honouring fail-closed when GunWall is only an opt-in resolver for other clients.

---

## [0.88.0] — 2026-07-24

### Added
- **Domain rules in the access-rule engine.** A per-app rule can now target a domain — `block doubleclick.net`, or `allow github.com` above a block-all — completing the entity set alongside country, continent, ASN, IP, range and scope. Matching covers subdomains by default (`example.com` matches `cdn.example.com`) and is label-aware, so `evilexample.com` never matches `example.com`. An explicit `*.` prefix is accepted and behaves identically.
- The resolver now records which name produced each resolved address, which is what allows a rule about a *name* to be enforced against a connection that only carries an *address*. Domain rules therefore require GunWall's resolver to be running, and the block alert names the domain that matched.

---

## [0.87.0] — 2026-07-24

### Fixed
- **GeoIP silence.** With the local database never downloaded, every country and ASN lookup returned nothing — so the Countries breakdown was empty and country, continent and ASN rules could never match — with no indication anywhere that this was the cause. An empty Countries column read as "no foreign traffic" when it actually meant "no data". The state is now reported in three places: the App Health card, the diagnostics export, and an inline note on the Countries column itself.

---

## [0.86.0] — 2026-07-24

### Changed
- **The approval prompt now fails closed.** It no longer auto-decides by default — it waits for the user — and if the prompt is dismissed or closed by accident, the app is **blocked** rather than silently allowed. Previously the default was to auto-*allow* after 20 seconds, and closing the window decided nothing. A firewall that grants access to something you walked away from is not doing its job. The settings still allow a timeout, but the safe options are listed first and a missing setting falls back to block.
- **Service labels adapt to the column width.** Long Windows service display names were truncating mid-word; the label now fits as many names as will show and appends a count, with the full list in the tooltip.

---

## [0.85.0] — 2026-07-24

### Added
- **Per-service attribution.** Connections opened by service hosts now name the actual Windows service — `svchost (Windows Update, BITS)` rather than an indistinguishable row of `svchost` entries — with the full hosted-service list in a tooltip. The Apps list shows a service badge on host executables. Resolved through `EnumServicesStatusEx`, cached for 20 seconds, with the struct layout and constants verified against the Windows SDK headers and Microsoft's win32metadata.
- Service attribution counters in the diagnostics export.

---

## [0.84.0] — 2026-07-24

### Fixed
- **Error-log flooding.** Faults caused by GunWall itself cutting the network — lockdown, a new rule, the resolver stopping, an adapter dropping — abort in-flight sockets and pooled HTTPS connections. These are expected consequences, not defects, and a single lockdown could previously write 118 near-identical exception blocks to the log, crowding real errors out of the 300-entry error buffer. They are now classified and counted rather than logged individually. The classifier inspects every exception in an aggregate and treats anything unexpected as a real error.
- **Duplicate error entries.** The error buffer now deduplicates by context + type + message, collapsing repeats into one entry with a count and last-seen time. The log file records the full stack trace once, then milestone lines only (2nd, 10th, 100th repeat).

### Added
- Error counts (`N distinct, M total`) and benign-fault tallies in both the error-log viewer and the diagnostics export.

---

## [0.83.0] — 2026-07-24

### Fixed
- **Three incorrect Windows Filtering Platform GUIDs**, found by the new self-test and verified against the Windows SDK headers and Microsoft's win32metadata:
  - `FWPM_LAYER_OUTBOUND_ICMP_ERROR_V4` — did not exist, so stealth mode's IPv4 ICMP-error suppression silently never installed.
  - `FWPM_CONDITION_IP_REMOTE_PORT` — invalid, so any filter carrying a remote-port condition failed to install.
  - `FWPM_CONDITION_ICMP_TYPE` — pointed at an unrelated real condition (`ALE_SIO_FIREWALL_SYSTEM_PORT`); the SDK defines it as an alias of `IP_LOCAL_PORT`.

### Added
- Condition-field probing in the kernel self-test, covering the class of bug a layer probe structurally cannot catch.

---

## [0.82.0] — 2026-07-24

### Added
- **Kernel layer self-test** (Settings → Diagnostics → *Verify kernel layers*). Probes every WFP layer GunWall uses and reports which this build of Windows accepts, with the error code for any rejection. The probe is a permit filter at weight 0, non-persistent, deleted immediately, so it cannot block traffic, outrank any existing filter, or survive a crash.
- Lockdown and system-rule application are now logged with filter counts, including a warning when a rule installs zero filters.

---

## [0.81.0] — 2026-07-24

### Added
- **Notification exclusions.** Alerts are categorised (security, protection changes, network, rules and profiles) and each category can be silenced independently.
- **Error-log viewer** (Settings → Diagnostics) showing this session's captured errors, with copy, clear, and refresh.
- **Tray single-click** to restore (opt-in; double-click always works).
- **Fit columns to content** in the Apps and Connections context menus.
- **UI size** setting (90% – 125%).

---

## [0.80.0] — 2026-07-24

### Added
- **Block routed (transit) traffic** system rule, closing a real gap: traffic merely routed through the machine — via a bridged VM, mesh VPN peer, or Internet Connection Sharing — never reaches the ALE layers and was previously unfiltered.
- **Block server / listening sockets** per-app scope, denying an application the server role outright across bind (TCP and UDP), listen, and accept.
- Lockdown now covers the forwarding layers, so "block everything" includes transit traffic.
- New WFP layers wired: `IPFORWARD` and `ALE_RESOURCE_ASSIGNMENT`, v4 and v6.

### Fixed
- Optional filters skipped by the kernel were reported only to the debugger and were therefore invisible in release builds. They now reach the diagnostics log, deduplicated.

---

## [0.79.0] — 2026-07-23

### Added
- **CNAME-cloaking defence.** Trackers evade domain blocklists by having a clean first-party name alias to a blocked one. The resolver now follows each answer's CNAME chain and denies the lookup if any hop is blocked. Cloaked answers are never cached.
- Full DNS name reader with compression-pointer support, loop guards, and bounds checking.
- *Cloaked* counter and log verdict in the DNS panel.

---

## [0.78.0] — 2026-07-23

### Added
- **Secure DNS (DNS-over-HTTPS, RFC 8484).** Queries can be forwarded encrypted over HTTPS. Built-in endpoints are IP-addressed, so enabling DoH needs no plaintext lookup to bootstrap itself.
- Fail-closed by default: if the encrypted resolver is unreachable, lookups fail rather than silently downgrading. Plaintext fallback is opt-in and stays with the same provider.

---

## [0.77.0] — 2026-07-22

### Added
- **Per-app entity rule engine.** Each application can carry an ordered, first-match-wins access policy. Rules match on country, continent, ASN, IP, CIDR range, network scope, or any, each set to allow or block, with a configurable default action. Includes an editor with reordering, enable/disable, and presets.

---

## [0.76.0] — 2026-07-22

### Added
- **Block Internet (allow LAN only)** per-app scope, enforced by 46 IPv4 CIDR filters covering exactly the public address space plus `2000::/3` for IPv6.
- **Block P2P / direct connections** per-app scope: connections to public addresses the application never resolved by name are blocked reactively and the session torn down. Requires GunWall's resolver to be running.

---

## [0.75.0] — 2026-07-22

### Added
- Animated connection arcs on the world map, from the local region to the busiest destinations.
- Per-app activity sparklines in the Apps list.

---

## [0.74.0] — 2026-07-22

### Added
- **Traffic breakdown** card splitting the session four ways: applications, remote hosts (with reverse-DNS names), traffic type, and countries, each with per-row bars.
- Port and protocol classifier covering HTTPS, QUIC, DNS, mail, VPN protocols, RDP, SMB, BitTorrent, discovery protocols, and more.

---

## [0.73.0] — 2026-07-22

### Added
- **Apps Usage Timeline.** Drag across the timeline to select any period and see which applications were active in it, busiest first, updating live during the drag.

---

## [0.72.0] — 2026-07-21

### Added
- Persistent footer status bar with live rates, session totals, protection state, metering mode, and unread alerts.
- Graph hover readout with cursor line and time-axis labels.

---

## [0.70.0] — 2026-07-21

### Added
- **Precise per-app metering** via an ETW kernel-network session, attributing bandwidth to processes from the kernel itself. Off by default; the estimation engine remains an automatic fallback, and a watchdog degrades to it if the session stops producing events.

---

## Earlier releases

Versions 0.9 through 0.69 established the foundations: Zero-Trust default-deny
with persistent approval, event-driven kernel detection with crash-loop
recovery, the packets log, custom rules, stealth mode, directional and timed
rules, the system-rule library, profiles, versioned backups, Windows Firewall
import, themes, VirusTotal lookups, blocklists, filtering DNS, Authenticode
signature verification, diagnostics export, network scopes, GeoIP with country
and ASN awareness, the built-in DNS resolver, domain heuristics, verdict
reasons, the captive-portal helper, and the notification centre.

See [`ROADMAP.md`](ROADMAP.md) for what is planned next.
