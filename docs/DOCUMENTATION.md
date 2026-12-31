<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../branding/png/banner-slim-dark.png">
  <img src="../branding/png/banner-slim-light.png" alt="GunWall" width="100%">
</picture>

</div>

<div align="center">

# GunWall — User Guide

**Complete documentation for installing, configuring and running GunWall.**

For an overview of what GunWall is, see the [README](../README.md).

</div>

---

## Contents

**Getting started**
1. [Before you install](#1-before-you-install)
2. [Installing](#2-installing)
3. [Your first ten minutes](#3-your-first-ten-minutes)
4. [How GunWall decides](#4-how-gunwall-decides)

**Daily use**
5. [The connection prompt](#5-the-connection-prompt)
6. [Applications](#6-applications)
7. [Rules](#7-rules)
8. [Security and blocklists](#8-security-and-blocklists)
9. [The DNS resolver](#9-the-dns-resolver)
10. [Watching traffic](#10-watching-traffic)
11. [Windows services](#11-windows-services)
12. [Network scanner](#12-network-scanner)

**Reference**
13. [Settings](#13-settings)
14. [Profiles, lockdown and snooze](#14-profiles-lockdown-and-snooze)
15. [When something is blocked and should not be](#15-when-something-is-blocked-and-should-not-be)
16. [Recovery](#16-recovery)
17. [Uninstalling](#17-uninstalling)
18. [Reporting a problem](#18-reporting-a-problem)
19. [Frequently asked questions](#19-frequently-asked-questions)

---

# Getting started

## 1. Before you install

**What you need**

- Windows 10 (version 2004 or later) or Windows 11, 64-bit
- Administrator rights to install it. The installed GunWall then opens without a UAC
  prompt: its background service runs the firewall. The portable copy asks for
  administrator approval each time it opens.

**What to expect**

GunWall is a **default-deny** firewall. Once protection is on, every application
must be approved before it reaches the network. For the first ten minutes you will
be answering prompts. That is the product working, not a fault.

**Two things worth understanding first**

*Filters are persistent.* GunWall's rules live in the Windows kernel, not in the
application. Closing GunWall, a crash, or a reboot does not stop them enforcing.
That is what a firewall must do — but it also means you cannot undo GunWall by
closing it. [Chapter 16](#16-recovery) covers every way to stop it.

*A closed GunWall cannot ask you anything.* Filters keep working, but with the
application shut there is no prompt, so a new program is denied and simply fails
with no explanation. If that matters to you, leave **Run GunWall when Windows
starts** enabled.

---

## 2. Installing

### With the installer (recommended)

1. Download `GunWall-<version>-setup.exe` from
   [Releases](https://github.com/ox1d3x3/gunwall/releases/latest).
2. Windows SmartScreen will warn you, because GunWall is not code-signed. Choose
   **More info → Run anyway**, or verify the checksum first (below).
3. Follow the installer. Leave **Start GunWall when Windows starts** ticked unless
   you have a reason not to.

**First launch.** A fresh install opens with a welcome screen. It offers the two
optional databases (see [Additional data](#additional-data)) - **Download now**
fetches them and waits until both are loaded; **Not now** skips them. **Get
started** then takes you into the app. It is shown once, and not after an upgrade.
GunWall starts in **Monitoring only**: nothing is blocked until you turn
protection on.

**After an update.** The first launch of a newer version shows **Update complete**
with the old and new version numbers. **See what's new** opens the changelog on
GitHub; **Continue** goes into the app. Your rules and settings are kept, and the
previous profile is saved as `rules.pre-<version>.json` (see
[Where your data lives](#where-your-data-lives)).

The installer's real advantage is its **uninstaller**, which removes GunWall's
kernel filters before deleting anything. See [Chapter 17](#17-uninstalling).

### Portable

1. Download `GunWall.exe` from the same release.
2. Open it and choose **Yes** when Windows asks for administrator approval.

To let it start with Windows, make a folder inside `C:\Program Files` first, copy `GunWall.exe`
into it and open that copy. Copy it, do not move it: a moved file still belongs to you, and
other programs can change it. In any other folder *Run GunWall when Windows starts* is off,
because that start has administrator rights and does not ask: a program that replaced the file
would get them.

Nothing is written outside your data folder. **But read
[Chapter 17](#17-uninstalling) before you ever delete the folder** — the filters
outlive it.

### Verifying your download

Each release publishes the SHA-256 of every file:

```
certutil -hashfile GunWall.exe SHA256
```

If it matches, the file is the one the release describes. The `.sig` file beside the installer
is for GunWall itself, which checks it before every update; you do not need it.

### Where your data lives

`C:\ProgramData\GunWall` — rules, settings, logs and cached lookup data.
**Settings → Diagnostics → Open data folder** opens it.

| File or folder | What it is |
|---|---|
| `rules.json` | Your rules and settings |
| `rules.pre-<version>.json` | The profile exactly as the previous version left it, saved when a new version first starts. The newest three are kept |
| `backups\` | Backups from **Settings → Backups** |
| `profiles\` | Named rule profiles |
| `updates\` | A downloaded update waiting for **Update now** |
| `<name>.not-trusted-<date>` | A file or folder GunWall found here that no administrator had made, see below |

Only Windows and administrators can change this folder; other programs can read it. If another
program made the folder or put files in it before GunWall closed it, GunWall renames them and does
not use them; if it cannot take over the folder, it keeps the whole folder as
`C:\ProgramData\GunWall.not-trusted-<date>`. The same happens to a `rules.json` you copy there
yourself without administrator rights, for example after reinstalling Windows. If it is yours, use
it with **Settings → Import profile**, which shows what it changes first.

Your VirusTotal key is the only encrypted value in the profile; everything else is
plain JSON.

**Your own look and feel** — theme, zoom, font, icon size, tray and notification
habits, confirmations, category colours and muted alert categories — is kept per
Windows user in `%AppData%\GunWall\ui.json`, so two people on one PC each keep
their own. None of it decides what may connect. Importing a profile or restoring a
backup changes rules and settings, not these. (Portable copies keep `ui.json` in
their data folder.)

**Usage history and what is remembered about program files** (publisher and hash, only
to show them at once after a start) are in `%LocalAppData%\GunWall`, also per Windows
user.

It is deliberately **outside** the application folder so that updating GunWall
never disturbs it. To keep everything together on a USB stick instead, create an
empty file called `portable.txt` beside `GunWall.exe`.

---

## 3. Your first ten minutes

1. **Start GunWall.** It opens on the **Overview** page with protection off. Nothing is
   being blocked yet. What you block now is saved and takes effect when protection is on.

2. **Watch for a minute or two.** Open **Connections** and **Applications** and
   look at what your machine already talks to. This is worth doing before you turn
   anything on — it is usually more than people expect.

3. **Turn protection on** using the switch in the bottom-left panel. GunWall
   installs its baseline and begins denying anything without a rule.

4. **Answer the prompts.** Approve programs you recognise. The ones you do not
   recognise are the point of the exercise — [Chapter 5](#5-the-connection-prompt)
   explains what the prompt is telling you.

5. **Do not rush to allow everything.** If something you were not using asks for
   the network, blocking it costs you nothing; you can allow it later from
   **Applications**.

> **Tip.** Core Windows networking — DNS, DHCP and the service host that runs them
> — is permitted automatically. You will not be asked whether your machine may
> resolve names.

> **Explanations.** A small **ⓘ** icon beside a page title, a section heading or an
> option means there is more to read. Rest the pointer on it and the explanation
> appears; it stays open while the pointer is there.

---

## 4. How GunWall decides

GunWall's filters are weighted, and for each connection the strongest matching
filter decides:

| Strength | Layer | Example |
|---|---|---|
| 1 | Core networking | Loopback, DHCP, DNS and local network infrastructure - always permitted, so the machine stays reachable |
| 2 | Lockdown | Everything else blocked |
| 3 | Block rules | "Block this app", blocked services, custom block rules |
| 4 | Allow rules | Approved applications, system-rule allows, custom allow rules |
| 5 | Zero-trust baseline | With protection on, anything left over is denied |

Two consequences worth knowing:

- **A block beats an allow.** If an application is allowed but a custom rule blocks
  the address it wants, the connection is blocked.
- **Custom rules have no order of their own.** Among them, too, a block always
  beats an allow - there is nothing to rearrange.

GunWall runs as an independent filtering layer and **does not modify your Windows
Firewall rules**. Both apply; either can block.

---

# Daily use

## 5. The connection prompt

When a program with no rule tries to connect, GunWall shows a small window in the
corner of the monitor in use. Its size follows Windows' display scale and GunWall's own
**UI size**.

**What it tells you**

| Field | Meaning |
|---|---|
| Program name and path | Who is asking. Check the path — a familiar name in an unfamiliar folder is worth a second look. |
| Signature | A **Signed**, **Unsigned** or **Invalid** chip from the code signature; hover it for the publisher. **Unsigned** is not automatically bad, but it is worth noticing. |
| Destination | Address and port, with the country's flag where known (hover it for the name). |

**Your options**

- **Allow** — a permanent rule; the program is never asked about again
- **Block** — a permanent rule denying it
- **Allow for ▾** — allows the program now and asks again later: after **1 hour**,
  **until it closes** (a few seconds after its last copy exits), or **until the next
  restart** (for installers and other one-off programs). The Applications page marks
  these with a star; hover the status to see when it ends, or right-click and choose
  **Allow** to keep it for good
- **Chevron (⌄)** — expands full detail: the address's location and network, port,
  reverse DNS, exact time, full path

When other programs are waiting, the prompt says how many. Clicks in the first half
second are ignored, so a double-click cannot answer the next program's question.

**Undo.** After you answer, a small notice in the corner offers **Undo** for 5
seconds, or as long as the pointer is on it; a line along its bottom shows the time left. It puts the program back exactly as it was - for a program you had never
decided on, that means it is asked about again the next time it connects.

**A blocked program in a new folder stays blocked.** Some programs run from a new
temporary folder every time. If a program has the same file name and the same
SHA-256 as one you blocked, GunWall blocks it without asking. An allowed program in
a new place still asks.

**If you do nothing,** the prompt stays open by default. You can change that under
*Settings → Popup stays open for* — but be careful: with a timeout set, anything
you do not answer in time gets a **permanent** rule.

**If the program closes first,** the prompt says *This program has closed* and goes
after 10 seconds, or at once when the program's file is gone too. It stays while the
pointer is on it, while its details or the **Allow for** menu are open, and when the
program starts again. A time limit stops as soon as the program has closed. No rule is
saved: the program stays blocked and is asked about again the next time it connects.
The **Alerts** page keeps a line for it, with **Allow** while its file still exists. A
program whose location Windows hides, as with some security software, is followed by
name; when GunWall cannot tell whether it closed, the prompt stays.

**Closing the prompt without answering** (Alt+F4, or exiting GunWall while it is
open) leaves the program blocked. No rule is saved, so it is asked again the next
time it connects - or, if you exited, when GunWall's window opens again.

**Several at once, after a fresh start.** The first time protection is on after a
fresh install or **Remove all GunWall filtering**, every running program asks at
once. Three or more waiting programs are then listed in one window, each with
**Allow** and **Block**, plus **Allow all remaining** and **Block all remaining**.
Anything left undecided stays blocked. It happens once; after that, and after
ordinary upgrades, each program asks with its own popup. Turn it off with
*Settings → After a fresh install or reset, show waiting apps in one window*.

**Windows' own core processes** (System, smss, csrss, wininit, winlogon, services,
lsass, lsaiso, spoolsv — from the System32 folder only) are allowed without
asking, because blocking them breaks Windows. `svchost` still asks. Turn this off
with *Settings → Allow core Windows processes without asking* for the strictest
zero trust.

---

## 6. Applications

Every program GunWall has seen, with its status, connection count and live
activity.

**What you can do**

- **Allow** or **Block** any application with the button on its row, or select
  several rows (Ctrl+click, Shift+click) and right-click → **Allow** or **Block**
- **Allow for** (right-click) — 1 hour, until it closes, or until the next restart
- **Filter** by name using the search box, and by status with the chips above the
  table: **All**, **Allowed**, **Blocked**, **Temporary** and **No rule** (seen but
  never decided), each with its count
- **Sort** by any column: click its header; again to reverse; a third time for the
  usual order, blocked programs first. Every table in GunWall sorts this way
- **Undo** — every Allow, Block and Remove from list offers Undo in the corner for
  5 seconds; the tray menu offers it for the most recent one
- **Show all running apps** to include programs that have not yet used the network
- **Allow ▾ → Programs...** to approve one or more programs before they ever ask -
  a game launcher and its games, for example, so no popup appears mid-game
- **Allow ▾ → Every program in a folder...** to allow a whole folder, such as a
  Steam or Epic Games library: every program in it, and in the folders inside it,
  connects without asking - including programs added later. A program you blocked
  stays blocked. Right-click a program → **Allow every program in its folder...**
  starts in that program's folder. Folders that collect files from anywhere are
  refused: a whole drive, Windows, Program Files or ProgramData themselves, your
  user folder, Desktop, Downloads, Documents, AppData itself and Temp folders. A
  folder you made inside Downloads, Desktop or Documents can be allowed - keep only
  programs you trust in it, because anything placed there connects. The
  folders allowed now are listed at the bottom of the same menu; choosing one stops
  allowing it, and the programs it allowed are asked about again
- **Block an app** to add one by browsing to its executable
- **Remove from list (ask again)**, on the right-click menu or with the Delete key,
  for every selected row: GunWall forgets the rule and everything kept for the
  program, and asks about it the next time it connects
- **Clean up** to forget entries with no rule (they ask again when they next
  connect), or to clear timed blocks whose time has run out
- **Right-click a row → Properties…** for full details: publisher, hash,
  signature status, package type and a notes field of your own. **Open file
  location** and **Copy path** sit under the path; **Allow**, **Block** and
  **Close** along the bottom
- **Allow** and **Block** change the row at once; the rule is applied straight
  after

### Hours

Right-click a program → **Hours…** to give it the internet only at some times:

- **Only at these times** or **Not at these times**, with days and a time from and to. Up to
  ten lines, so weekends can differ from weekdays
- A line that ends before it starts runs into the next day: *Fr 22:00 to 02:00* ends on
  Saturday. The same time twice is a whole day
- **Always** removes the hours

Outside its hours the program is blocked, as strongly as with **Block**, and its open
connections are stopped. No popup appears for it. Its own rule is not changed: inside its
hours it is allowed, blocked or asked about as before. The row says **Blocked**, hovering over
the status says until when, and its button opens the hours. The filter chip **Hours** lists
every program that has some.

Five minutes before its hours end a notice appears, if the program is running and allowed.

- Hours apply only while protection is on
- They follow a program that installs each version in a new folder
- They are part of profiles and backups. **Remove from list** deletes them
- The installed version keeps them while the window is closed. The portable version does so
  only while GunWall is open; after that the state stays as it was
- With **Protect settings** on, changing or removing hours asks for approval, the first hours
  of a program do not. The hours then keep the time zone the PC had when Protect settings was
  turned on, because every Windows user may change the time zone. To use a new one, turn
  Protect settings off and on again
- Hours cut the internet of a program. They do not close it, and single websites in a browser
  cannot have hours of their own

**The coloured dot** beside each name shows signature status — signed, unsigned,
Windows system, or invalid signature. Colours are configurable under
*Settings → Appearance - Category colors*. Icon size is under *Settings →
Preferences → App icon size*.

> **When a program updates**, it often moves to a new versioned folder and its old
> rule stops matching. For a **Microsoft Store** app (marked with a **Store**
> badge), GunWall finds the updated package and moves the rule to it, so your
> decision is kept. For other programs, the stale entry is removed at startup and
> the log says so; the program asks again the next time it connects.

---

## 7. Rules

Three sections: **Custom Rules**, the **IP blocklist** and **System Rules**.

### Custom rules

Your own rules. Each matches on any combination of:

- **Action** — allow or block
- **Direction** — outbound or inbound
- **Protocol** — TCP, UDP, or any
- **Remote address** — an IPv4 address or subnet (e.g. `192.168.1.0/24`), or blank for all
- **Port** (on the other side) and **local port** (on this PC), 1 to 65535. For an inbound rule use
  the **local port**: it is the one others connect to, such as 3389 for Remote Desktop
- **When** — always, or only at some days and times (see [Hours](#hours)). The rule exists only
  at these times: *Waiting until 16:00*, then *Active until 21:30*

Leave a field blank to match everything. A block always beats an allow (see
[How GunWall decides](#4-how-gunwall-decides)).

### System rules

A curated library of common firewall policies. With protection on, each applies immediately:

- **Stealth mode** — makes the machine quieter to port scans
- **Block all inbound connections** — outbound still works
- **Block file sharing (SMB)**, **NetBIOS**, **Telnet** — in both directions: this PC cannot open
  folders on other devices, and they cannot open folders shared by this PC
- **Block inbound Remote Desktop** — nobody can connect to this PC with it; connecting from this PC
  to another still works
- **Allow common services** — Windows Update delivery, IPv6 transition protocols
- **Secure baseline** — applies a sensible set in one click

The kernel-coverage line beneath tells you how many filters are actually installed,
which is a useful sanity check.

### IP blocklist

Paste IPv4 addresses or subnets, one per line, to block them outright for every
application, in both directions. Other lines are not added; they stay in the box so that you
can correct them.

---

## 8. Security and blocklists

### Home and public networks

At home a TV or a second PC may reach this PC. In a cafe or a hotel, everyone on the same
network can try the same. With this on, a network is **public** until you mark it as **home**.
Off by default; turn it on with the button on its card on the **Security** page.

**On a public network**

- Nobody on it can connect to this PC, whatever is allowed.
- Windows file sharing from this PC is off: network drives and shared folders on that network do
  not open, even if **System** is allowed. So is asking around for devices and names
  (LLMNR, mDNS, SSDP, WS-Discovery). A stranger could answer those questions.
- Everything else works as always: websites, the sign-in page of a hotel, a VPN, printing by
  address. Remote Desktop into this PC, casting to a TV and hosting a game do not work there.

**At home** your usual rules apply and nothing else.

**A new network** is closed at once. After about ten seconds a notice asks, once; press
**It's home** there, on the **Alerts** page or on the card. No answer means public. When you turn
this on at home, your home is new as well, so mark it. If you control this PC through Remote
Desktop, turn it on at the PC itself: it closes that connection too.

**A refused network drive** brings up one more notice, *Network drive blocked*, with the same
button. It comes once per network, and again after you press **Make it public**. Press
**It's home** only on a network you trust. It does not come while no GunWall window is running (in the
tray is enough), for a server on the internet, while two networks are connected, or when a drive is
opened by a name Windows can no longer find, because the search for names is off as well.

**How a home is recognised:** by the hardware address of its router together with the number
Windows gives the network. The name does not count, because anyone can copy it.

- A new router at home is asked about once more.
- A network whose router has no hardware address, such as a mobile data card, stays public and
  cannot be marked as home.
- VPN connections and the internal networks of virtual machines are left alone. Some VPNs act as
  a network card with a router of its own: GunWall asks about those like any other network.
- With the background service this follows the network while the window is closed. Without it, as
  in the portable copy, the state stays as it was when GunWall closed: do not take a PC that was
  at home to another network that way.
- A home is closed for a few seconds after a restart, after sleep and after it was unplugged, until
  it is recognised.
- While protection is off or paused nothing is closed, and the card says so.
- Someone who has been on your home network can copy its router's address and its name.
- It does not hide from the owner of the network which sites you visit. That needs a VPN.

With **Protect settings** on, turning this off and marking a network as home ask for an
administrator. **Reset settings to defaults**, and importing a profile or restoring a backup made
while this was off, switch it off. The networks are kept with the rules on this PC. They are left out of an exported
profile, and the diagnostics export has only their number.

### Threat and telemetry blocklists

Toggle categories on or off:

- **Windows telemetry and tracking** — diagnostic and telemetry domains
- **Windows Update servers** — leave off unless you deliberately want updates stopped

Telemetry and update categories use the Windows hosts file, falling back to
firewall rules automatically if security software locks that file.

**Show domains** beside each category lists every domain in it, with a tick. Ticked
domains are blocked while the category is on; untick one to keep it working —
for example, a domain a program you use needs. Type in the box at the top to
filter the list, then press **Save**. Your choices are kept when the lists are
updated from online, and the category's description shows how many are unticked.

### Custom blocklist file

Point GunWall at your own list of domains. Hosts-style lines (`0.0.0.0 domain`),
plain domains and pasted URLs are all understood; anything that is not a plain
domain name is skipped. GunWall reads the file when you choose it and keeps its own
copy (`custom-blocklist.txt` in the data folder); if you edit your file, GunWall
reads it again the next time it starts. Up to 1,000,000 domains.

The list is blocked by name. GunWall first adds the domains to Windows' hosts
file. When that file cannot be written - security software often protects it - it
uses Windows' own DNS policy instead: lookups for exactly the listed names are sent
nowhere, so they fail, and no other name is affected. The card shows which is in
effect: **blocking (Windows' hosts file)**, **blocking (Windows' DNS policy)**, or
**NOT blocking** with the reason.

Two limits of the DNS policy route: it takes up to 2,000 names, and a browser set to
use its own secure DNS (DNS over HTTPS) does not ask Windows, so it is not covered -
turn that setting off in the browser for the list to apply there. **Remove all
GunWall filtering** and the uninstaller remove the policy rules.

### How domain blocking actually works

Two mechanisms, and it is worth knowing which is doing what:

1. **Through GunWall's resolver.** A blocked name returns NXDOMAIN to anything
   using GunWall for DNS.
2. **In the kernel**, when *Watch system DNS lookups* is on. GunWall observes the
   answers Windows receives and blocks the resolved address **for the application
   that asked for it**.

The second is scoped to one application deliberately. A tracker your browser
fetched cannot disconnect your antivirus, even when both sit behind the same
content-delivery network.

> **Limitation, stated plainly.** Blocking a domain hosted on a large CDN is
> unreliable. GunWall blocks addresses it has observed; large providers rotate
> faster than that. Domain blocking works well against trackers on stable hosts. It
> will not reliably stop a major website.

### GeoIP data source

Where country and network-owner (ASN) information comes from:

- **Local database (download)** — the IPv4 and IPv6 tables from *Settings →
  Additional data*. Works offline.
- **Self-hosted API server** — your own
  [iptoasn-webservice](https://github.com/jedisct1/iptoasn-webservice) instance;
  nothing to download. Press **Test**, then **Save**.

Lookups are cached, so each address is looked up once.

### Country and ASN blocking

Block one application — **Choose app…** — or **All apps** from reaching a whole
**Country** (`RU`), **Continent** (`EU`) or network operator (**ASN**, `AS13335`),
then **Add rule**. It needs a GeoIP data source (above).

Matching is reactive: GunWall blocks an address the moment it sees a connection to
it, so it is most effective against repeated or sustained traffic. **Clear active
blocks** removes the addresses blocked so far; the rules stay.

### Filtering DNS

Points Windows at a filtering DNS service for a second blocking layer with no lists
to maintain — **AdGuard** blocks ads and trackers, **Quad9** blocks malware and
phishing. **Apply DNS** sets it on all active adapters except a VPN's, which keeps its own DNS;
every change is logged.

---

## 9. The DNS resolver

GunWall includes a local DNS resolver. It is **optional** — nothing uses it unless
you point something at it.

### Turning it on

1. **DNS resolver → Start resolver.** It listens on `127.0.0.1:53`.
2. A few seconds later it checks itself and reports whether it can actually answer.
3. To use it, set an adapter's DNS server to `127.0.0.1`.

If nothing points at it, the query log stays empty. That is correct, not a fault.

### Encrypted DNS

Choose a provider under **Secure DNS**. Lookups then travel over HTTPS.

- **Fall back to plaintext if encryption fails** — off by default. Left off, a
  failed encrypted lookup **fails**, rather than quietly going out unencrypted.
- **Block CNAME-cloaked trackers** — follows each answer's alias chain and refuses
  the lookup if any hop is on a blocklist.

### The blocklist box

One domain per line. Subdomains are included automatically — `example.com` also
covers `ads.example.com`.

**Prefix a line with `@@` to allow it instead.** `@@ssl.gstatic.com` keeps that name
working even when a downloaded preset blocks it, so one bad entry in a
hundred-thousand-domain list does not mean abandoning the whole category.

**Prefix a line with `!!` to block it everywhere.** Normally, when GunWall cannot tell
which program asked for a blocked domain, it blocks the server's address only if
everything else seen on that address is blocked too — a shared server (a CDN) also
serves sites you have not blocked, and blocking its address would cut those off.
`!!example.com` overrides that: the address is blocked anyway, those other sites stop
working on this PC, and the **Alerts** page names them. Use it only for a domain you
want gone at any cost. An `@@` allow still wins over `!!`.

Press **Apply blocklist** after editing. Note that this clears and rebuilds the
kernel-level domain blocks, so give it a moment to re-establish.

---

## 10. Watching traffic

**Overview** — protection state, uptime, live throughput, a 60-second graph, top
talkers, and recent allow/block decisions. **Apps seen** counts every application
with a live connection plus every application you have a rule for; it, **Blocked**
and **Allowed** are not affected by the search or options on the Applications page.
**Security check**, top right, is the result of the card of that name; click it to open it.

**Security check** (first card on the **Security** page) — what protects this PC and is off,
each with a button that turns it on:

| Line | To look at when |
|---|---|
| Protection | GunWall only monitors, or is paused |
| Filters in Windows | some of GunWall's filters are missing from Windows. Counted when the page opens, while protection is on |
| Background service | it is installed, but off or stopped |
| Popup time limit | a popup allows the program when its time is up |
| Tamper watch | it is off |
| Windows Firewall | it is off while GunWall does not protect either. While GunWall protects, that is optional |
| Updates | a newer version is waiting |
| Protect settings | never: it is optional |
| Public networks | never: it is optional |

An amber dot is something to look at. A grey one is optional, or says *Not known* when it
could not be read; neither is counted as something to look at. **Show** lists what is fine. The buttons only make
protection stricter, and nothing changes until you press one.

**Activity** — a running history of what GunWall did and why.

**Packet log** — every connection event from the kernel, with the reason for each
verdict. **Allowed** and **Blocked** are what Windows reported. When something was blocked
without a rule for the program, the reason says so rather than claiming GunWall allowed it.
**Direction** is *Out* or *In*, and — when it cannot be told, as for most UDP on a fixed port.
Allowed connections within this PC (loopback) are not listed.

**History** — what each program connected to over the last days, and whether it was
blocked. It is off until you press **Start recording**; from then on connections are
recorded also while GunWall's window is closed.

- One row is one program and one site (or address) with one result, over the chosen range:
  **Today**, **7 days**, **30 days** or **90 days**. **TIMES** counts the connections. The
  latest 500 rows are shown; search to narrow them down.
- Search matches the program, site, address, country and network. Select a row for the port,
  direction, network, first and last time, reason and file.
- **Keep for** 7, 30 or 90 days; older days are deleted. At most 100 MB is kept, the oldest
  day going first, and 25 MB a day. The page says when something was left out.
- **Clear history** deletes everything, also what the upload alerts learned. **Stop recording**
  keeps what is there.
- It is stored in `C:\ProgramData\GunWall\history`, which only Windows and administrators can
  open, and never goes into a diagnostics export, a profile or a backup. Anyone who can open
  GunWall at this PC's screen can read it, including what other Windows users' programs did;
  with **Protect settings** on, that needs an administrator's approval.
- A program with its own encrypted DNS shows addresses instead of names, and when several
  sites share one address the name can be the wrong one of them.
- Connections within this PC, multicast and broadcast are not recorded. Recording needs
  **kernel event detection** (Settings, on by default). Without the background service it
  records only while GunWall runs.

**Connections** — live sockets with process, protocol, local and remote addresses,
country and network operator. Select a row for a detail panel showing the rule that
applied. Where an address has no country, the Location column says why — *This PC
(loopback)*, *Local network*, *Multicast*, *Not routed*, *Not in GeoIP data*, or *No
GeoIP data* when the database has not been downloaded. A socket waiting for
connections, with no remote yet (TCP or UDP), reads *Listening*.

**Traffic** — a live world map, top countries, most active applications,
per-application data usage over a chosen window, and a breakdown by host, traffic
type and country.

The map shows where your traffic is going as it happens:

- A line runs from this PC to each country it is exchanging data with now (the
  busiest twenty), drawing itself out when a country first appears. Streaks travel
  along it: red for downloads arriving, green for uploads leaving. More streaks,
  moving faster, mean more traffic. This PC's country glows as downloads arrive,
  and a destination blinks green as an upload reaches it.
- Countries are shaded in five steps by how much data went to and from them since
  GunWall started (by number of destinations until any data has been counted). The
  green country is where Windows' region setting places this PC.
- Hover a country for its download and upload rates, the connections open to it now,
  its destinations and data this session, and the networks those connections reach.
- Rates are shared out between each program's connections, so they show where traffic
  goes rather than measure each country exactly. Without precise metering they are
  estimates and carry a **≈**.
- The map moves only while the Traffic page is on screen. With **Animation effects**
  off in Windows (Settings → Accessibility → Visual effects) it is drawn still, with a
  dot where each line lands.

> **Per-application byte counts are estimated by default**, attributed by share of
> active connections. For measured figures, enable *precise per-app data metering*
> in Settings. The banner at the top of Traffic always tells you which is in use.

---

## 11. Windows services

Windows services run inside shared host processes, so blocking `svchost.exe` would
block dozens of unrelated things. This screen lets you allow or block **individual
services** by their service identity instead.

Useful when you want a specific Windows component off the network without
disturbing the rest.

---

## 12. Network scanner

**Network scan → Scan network** sweeps your local subnet and lists every device it
finds. A device appears as soon as it is found, on the radar and in the list; its name follows when it
has been looked up. The radar closes when the scan is over.

| Column | Where it comes from |
|---|---|
| IP address | ARP table after a sweep |
| Name | The name the device announces about itself over mDNS (Bonjour) — e.g. *Living Room TV*. Hover it for the model and what the device announces |
| MAC address | ARP table |
| Host | Reverse DNS, falling back to NetBIOS, then the device's own `.local` name (mDNS) |
| Vendor | The manufacturer registered for the MAC address — needs the IEEE database from **Settings → Additional data** |
| Likely OS | Inferred from the ping reply's TTL |
| Flags | *Blocked*, *New* (no earlier scan has found it; for a day), and the gateway role or a randomised MAC |
| Your note | A label of your own, kept against the device's MAC address |

**Names need the device to announce one.** Chromecasts, Google and Apple TVs,
AirPlay speakers, HomeKit devices, printers, NAS boxes, Macs and
iPhones usually do. Many Windows PCs, cheap IoT plugs and devices on a guest
network do not, and some routers block mDNS between Wi-Fi and Ethernet — those
rows stay blank, which means nothing was announced rather than that something
failed. GunWall only asks; it never announces anything itself.

**Double-click a device**, or select it and press **Enter**, for its details: every address, maker, model,
your note, and the programs on this PC that are connected to it now. While the panel is open it shows the
device you select. **Esc** closes it.

**First seen** and **Last seen** are the times of the scans that found it. The very first scan marks nothing as
*New*. A device that changes its hardware address is new again. The list, at most 1,000 devices, is in
`%AppData%\GunWall\devices.json` for each Windows user, or beside the profile in a portable copy. It is not part
of an exported profile, a backup or a Diagnostics export; to clear it, close GunWall and delete the file.

**Web page** appears for a router, printer or NAS that has one, with **Open** for your browser. To find out,
GunWall connects once to ports 80 and 443 of the device whose details you open, never to a blocked one.

**Block this device** cuts this PC off from the device, in both directions and for every program. It works at
once; **Allow this device** in the same place lifts it, and your other rules decide again.

- The device keeps its Wi-Fi and its internet. Only the router can take those away.
- The block belongs to the device's hardware address. When the device gets another address, that one is
  blocked within seconds of the device using it, and an address that another device has now is let go.
- A device that changes its hardware address is a new device to GunWall. Phones do this by default, usually
  once per network; the panel says when a device uses such an address.
- Devices behind a Wi-Fi repeater can share one hardware address. Blocking one blocks all of them; the panel
  says how many there are.
- The router, and a device this PC uses for DNS or gets its address from, cannot be blocked: the internet
  would stop. If a blocked device becomes one of these, for example a phone that is now your hotspot, its
  block is paused for that time and GunWall says so.
- Blocked devices are at the top of the list, also before a scan and while they are switched off.
- Protection off or paused means that device blocks are off as well. With **Protect settings** on, allowing a
  device again needs approval.

**Right-click a device** to copy its name, IP, MAC, vendor or host name, the whole row,
or every device as tab-separated text. **Ctrl+C** copies the selected rows.

**Likely OS is a guess and is labelled as one.** It distinguishes families —
Windows, Linux/macOS/Android, router/embedded — and shows nothing rather than
guessing when it cannot tell. Your gateway is identified from the routing table, so
that one is a fact rather than an inference.

**Randomised MAC** means the device chose its own hardware address, which every
modern phone does by default. It is privacy working, not a fault.

---

# Reference

## 13. Settings

**Settings** is the last item in the left-hand sidebar. It is one long page of
cards, each headed with a name in capitals — scroll to find the card named below.
Hover the **ⓘ** beside a card's heading or an option for what it does. Most
options are staged: press **Apply** to save them.

### Firewall mode

**Alert mode (recommended)** is protection off: nothing is blocked, and GunWall notifies you
of new applications. **Strict mode** blocks everything except the applications you allow - the same state as the
protection switch in the bottom-left panel. Core Windows networking and loopback
stay allowed either way. **Alert on new apps** (Connection alerts) controls the
notifications.

### Preferences

| Setting | Notes |
|---|---|
| Start minimized to tray | GunWall starts hidden |
| Watch for tampering with the firewall's filters | Detects and restores filters removed by other software |
| **Tell me when a program uploads far more than usual** | Off by default. See *Upload alerts* below |
| **Tell me when a list blocks a site** | Off by default. See *Site blocked* below |
| Open GunWall with a single tray click | Double-click always works regardless |
| UI size | 50% to 150%; 100% by default (more compact than before 0.99.219, when 100% was larger). Also **Ctrl + mouse wheel**, **Ctrl + plus / minus**, and **Ctrl + 0** for the default, anywhere in the app |
| App icon size | Small, Medium (default) or Large icons in the Applications list |
| **Run GunWall when Windows starts** | **Recommended** — without it, nothing can prompt after a reboot. A portable copy needs to be in a folder inside `C:\Program Files` for it: see [Portable](#portable) |
| **Keep protection running when GunWall is closed (background service)** | On by default in the installed version (since 0.99.205); untick it to turn it off, and later installs keep it off. A Windows service runs protection whenever the window is not open — after you exit, after sign-out, and from boot, before anyone signs in. It enforces everything the window does: your rules, direct-connection and blocked-domain blocks, access rules and the tamper watch. Programs needing a decision wait for the window and stay blocked meanwhile in Zero Trust. Below it, **This window uses the background service** (on by default since 0.99.224) keeps the firewall in the service while the window is open too, so protection never changes hands when you open or close GunWall; the window asks the service for everything. Untick it to have the window run the firewall itself (from the next start); GunWall then asks for administrator approval each time it opens. If the service is stopped, a banner at the top of the window says so, with **Start it** (one administrator approval). Needs the installed version with the background service on |
| **Protect settings** | Off by default. GunWall opens without administrator rights; with this on, any change that makes protection looser — allowing an app, turning protection off, pausing, removing a rule or a block, importing a profile — first asks Windows for administrator approval, once, and then allows such changes for 5 minutes or until you close GunWall (**Lock now** ends it sooner). Reading the connection history asks as well. Changes that make protection stricter never ask. Turning it off asks too. Applies while the window uses the background service |
| Send firewall events to the Windows Event Log | For central log collection |
| Play a sound on notification popups | |
| Show a tray notification when a new app is detected | |
| Always confirm before exiting GunWall | Asks even when protection is off |
| Keep apps with no rule and no connections in the list | Otherwise they are tidied away |
| Keep window always on top | |
| Keep a SHA-256 hash with each rule | A blocked program stays blocked when the same file is copied or moved to another folder. An update to an allowed program is not reported |
| Experimental options | Precise per-app data metering (ETW), and kernel event detection |

**Site blocked** — a notice when a page or a program does not work because one of GunWall's own
lists blocks its site: the blocklists on the Security page, or your custom list. It names the site
and the list. **Allow site** lets it through for the whole PC, and **Undo** in the next notice
blocks it again.

- Once per site per day, and at most one a minute in the corner; the rest are on the Alerts page.
  *Windows telemetry & tracking* is on Alerts only, because Windows asks for those sites all day.
  The DNS blocklist keeps its own *Blocked domain reached* on Alerts, with the same button.
- Allowing makes protection looser: with **Protect settings** on, Windows asks first.
- An allowed site stays allowed when the list is updated. To block it again later: for a built-in
  list tick it under **Show domains**; for the custom list press **Clear** and choose the file
  again; for the DNS blocklist remove its `@@` line.
- It needs **Watch system DNS lookups** on the DNS resolver page. A list that GunWall had to block
  by address, because the hosts file could not be changed, also needs kernel event detection.
- What it does not see: a browser that uses its own secure DNS does not ask Windows. A site that
  something other than GunWall blocks is not reported.
- The names are not saved, and not in the log or a diagnostics export. The DNS blocklist is the
  exception: the log names the sites it blocks. Nothing is reported while GunWall's window is not
  running.

**Upload alerts** — a notice when a program sends more than the limit (100 MB, 500 MB or 1 GB)
to the internet within one hour, and more than three times its busiest hour of the last 30
days. **Show** opens the program on the Applications page, where you can block it.

- The first 7 days are quiet: GunWall learns what each program normally sends. The line below
  the setting says until when.
- A large upload becomes part of what is normal, so a daily backup is reported once. There is
  at most one notice per program in 24 hours.
- It also counts while the window is closed, when the background service runs protection. You
  see the notice when you open GunWall, unless Windows restarted in between.
- Copies inside your home network do not count. It never blocks anything by itself.
- What it does not see: uploads below the limit, and slow ones spread over many hours. A VPN
  program counts as sending everything, and `svchost` as one program for many Windows services.
  An upload that a restart of Windows cuts in two counts as two smaller ones. A home with
  several IPv6 networks, or public IPv4 addresses inside, counts as internet.
- The setting is part of the profile: importing one, or restoring a backup, made while the alerts
  were off switches them off and deletes what they learned.
- One number per program and day is kept in `C:\ProgramData\GunWall\history` for 30 days. Only
  Windows and administrators can open that folder, and it never goes into a diagnostics export, a
  profile or a backup. Switching the alerts off or **Clear history** deletes it.
- With **Protect settings** on, switching them off or raising the limit asks for approval.

Also in **Preferences**:

- **Alert categories** — which categories reach the Alerts page: security,
  protection changes, network, and rules/profiles
- **Popup stays open for** — *Never* by default, so a prompt waits for you.
  **With a timeout set, anything unanswered gets a permanent rule.** **then** sets
  what happens on timeout: Block or Allow. The timeout stops when the program closes
- **Silence popups while a fullscreen app or game is running** — held back and
  shown afterwards
- **After a fresh install or reset, show waiting apps in one window** — on by
  default; the first burst is decided in one list, once
  ([Chapter 5](#5-the-connection-prompt))
- **Allow core Windows processes without asking** — on by default; off for the
  strictest zero trust ([Chapter 5](#5-the-connection-prompt))
- **Log packets to a CSV file**, rotated at a size you choose; **Keep at most N
  live rows** in the on-screen logs; **Confirm before clearing** the Activity and
  Packet logs
- **Open log folder**, **View error log**
- **Verify kernel layers** — confirms every WFP layer GunWall uses is available
- **Check filter integrity** — confirms every filter it believes it installed is
  actually present

### Diagnostics

- **Export diagnostics (.zip)** — the bundle to attach to a bug report
- **Open data folder**

**App health** shows GunWall's own counters live, the same ones the export records.
**Connectivity check** detects a hotel or airport login page (captive portal);
**Portal mode** pauses filtering for 5 minutes so you can sign in, then resumes.
**Refresh interval** sets how often connections and the graph update - slower uses
less CPU. **Windows Firewall** shows its state per profile and turns it on or off; Windows
asks for an administrator's approval first.

### Appearance

Interface font, and the colours used for signature categories. The theme is
switched with the sun/moon button at the top right of the window.

### Updates

- **Check now** — looks for a newer release
- **Check for updates automatically** — Daily, Weekly or Monthly. **Off by default**
- **Download updates when one is found** — skipped on metered connections
- **Update now** — appears only when a release is waiting. The download is
  verified again before it runs, and nothing installs without this press

Every release carries a signature file, `GunWall-<version>-setup.exe.sig`, made with a key
that is not on GitHub. GunWall has the matching public keys built in and offers a release only
when the signature is valid for that version; the installer must then match the checksum
inside it. If GunWall says a version **is not signed yet**, try again later. If it says the
signature **is not valid**, do not install that release by hand either.

While protection is on, a waiting update shows as a yellow dot on the tray icon.

### Additional data

Two optional databases, each downloaded only when you press **Download now**: the
GeoIP table (country and network owner per connection) and the IEEE registry
(device manufacturers in Network scan). **Keep these up to date automatically** is
off by default.

### VirusTotal

Paste your API key and press **Save key**. It is stored encrypted with Windows DPAPI
and can be read only on this PC; the box stays empty afterwards, and the line below
it says whether a key is saved. To remove the key, save with the box empty. A
profile copied from another PC shows its key as saved but unreadable — enter it
again.

### Profile, profiles and backups

- **Profile (rules backup)** — **Export profile** and **Import profile** write or
  read every rule and setting as one file. What belongs to this PC, such as a waiting
  update or its DNS servers, is not taken from the file. The new rules are in force at
  once, also when a saved profile is loaded or a backup restored
- **Before anything changes** — Import, Load and Restore open a window that lists what would change:
  protection, programs, rules, blocklists and other settings. A warning sign marks a change that can
  let through what is stopped now. A setting GunWall cannot judge by itself, such as another DNS
  server, is marked too. **Cancel**, Enter and Esc leave everything as it is. The VirusTotal key is
  listed only as added, replaced or removed. There is no undo: use **Back up now** first
- **Profiles** — save every rule **and setting** under a name (e.g. Home, Work,
  Travel) and switch between them
- **Rule profiles** — save only your per-app allow/block decisions under a name
  (e.g. Gaming, Work); applications not in the profile are left as they are
- **Backups** — **Back up now**, **Restore**, and an option to back up on each launch

### Reset

- **Remove all GunWall filtering** — removes every filter and clears your rules,
  blocklists and app decisions, which also turns protection off. Your settings,
  notes, colours, saved profiles, VirusTotal key and custom blocklist path are kept
- **Reset settings to defaults** — preferences only; history recording stops, and the upload alerts are
  switched off, which deletes what they learned. **Your rules, blocklists and recorded history are kept**,
  and so are a running snooze, the DNS provider in use, the start with Windows and the active rule profile

---

## 14. Profiles, lockdown and snooze

**Profiles** save all your rules and settings under a name and switch between them
— for example a permissive profile at home and a strict one on public networks.
**Rule profiles** do the same for per-app allow/block decisions only.

**Turning protection off and on** (the switch in the bottom-left panel) keeps every
approval and block — they are rules. What is reset is the list of applications
GunWall noticed but you never decided on; they ask again the next time they connect.

**While protection is off** none of your blocks and rules are in force. You can still make
them: they are saved, and take effect when you turn protection on. Two things do not depend
on this switch: **lockdown**, and names blocked through Windows' hosts file or GunWall's DNS
resolver (**Security** and **DNS resolver**), which stay blocked until you turn those lists off.

**Engage lockdown** (bottom-left) cuts all traffic immediately. Use it if you
suspect something is wrong. Press it again to release. The same action is in the
tray icon's right-click menu: it reads **Engage lockdown**, or **Release lockdown**
(in red, with an open padlock) while lockdown is on, and the tray tooltip says
*lockdown, all traffic blocked*. The top line of the tray menu shows the current
state, the same as the sidebar.

Lockdown and a snooze are separate: a snooze pauses your rules, but it does not
lift lockdown. With both on, everything is still blocked, and GunWall shows
*Locked down*.

**Snooze 15 min** (Overview) pauses enforcement for a set period, then restores it
automatically. Useful for installing something that needs broad access, without
leaving protection off and forgetting. The pause is saved: if you close GunWall or
restart during it, protection still comes back when it was due (at the next start
if nothing was running then). Switching protection on or off yourself, or **Turn
off and exit**, cancels the pause instead.

**The tray menu** also lists your three most recent decisions - choosing one
opens it in Applications - and **Undo** for the latest one. Decisions GunWall made
by itself (a program in an allowed folder, a temporary allow that ended) are marked
*Auto*.

**While you were away.** When GunWall comes back from the tray after ten minutes or
more, a notice sums up what happened meanwhile: which programs were blocked from
connecting and how often, what GunWall decided by itself, and how many popups
asked. It stays on the Alerts page.

**Exiting.** Closing the window keeps GunWall running in the tray. To exit, use
**Exit** in the tray menu. If protection or lockdown is on, GunWall asks first:
**Turn off and exit** removes enforcement before closing, **Keep on and exit**
leaves your rules enforcing with no window to change them (they stay until the next
restart), and **Cancel** keeps GunWall open.

---

## 15. When something is blocked and should not be

Work through these in order.

**1. Is it GunWall?**

Open **Packet log**, clear the filter box, and reproduce the problem while
watching. If a row appears marked **Blocked**, the REASON column tells you why.

If the reason starts with **Hours**, the program is outside its hours: right-click it in
**Applications** → **Hours…**.

If the reason starts with **Public network**, this network is not marked as home: **Security** →
**HOME AND PUBLIC NETWORKS** → **Make it home**. If it starts with **System rule**, turn that rule
off under **Rules** → **System Rules**.

If the reason says **"Blocked by something else"**, no rule for that program stopped it.
Check GunWall's country, network, blocklist and network-scope blocks first. If none of
them fits, Windows Firewall, your antivirus or a VPN client stopped it, and changing
GunWall's rules will not help.

If **nothing appears at all**, GunWall never saw the traffic and is not involved.

**2. Allow the application**

**Applications**, find it, press **Allow**. If it is not listed, tick **Show all
running apps**, or use **Block an app** to browse to the executable and then allow
it.

**3. Check custom rules**

A block rule beats an allow. **Rules** — look for anything matching the address or
port involved.

**4. Check blocklists**

If the program reaches a domain, **Security** and the **DNS resolver** blocklist
may be blocking it. Add `@@thedomain.com` to the blocklist box to allow it
specifically without turning off the whole category.

**5. Test with protection off**

Turn protection off with the switch, and try again. If it works, GunWall was the
cause and the packet log will show where. If it still fails, GunWall is not
involved — there are no filters left to block anything. The exceptions are lockdown and blocked
names: check the blocklists on **Security** and **DNS resolver** as in step 4.

---

## 16. Recovery

Three routes, in increasing order of thoroughness. All three are verifiable.

### Turn protection off

The switch in the bottom-left. Removes every filter GunWall installed, except lockdown's:
if the panel says *Locked down*, press **Release lockdown** as well. **Your rules are kept** —
switching back on restores them.

### Remove all GunWall filtering

*Settings → Reset firewall*. Removes every filter, clears GunWall's entries from
the hosts file, restores any adapter DNS it changed, and clears saved rules.

Use this before uninstalling a portable copy.

### Emergency unblock

If GunWall will not start at all, from a command prompt in its folder (Windows
asks for administrator approval if the prompt is not already elevated):

```
GunWall.exe --unblock
```

It removes all filtering, restores the hosts file and adapter DNS, prints what it
did, and exits without opening a window. It runs before any interface is built, so
a broken window cannot prevent recovery. If the background service is on, it is
stopped first and set not to start with Windows, so it cannot put the filters
back; turn it on again in Settings when you are ready.

### Confirming the machine is clean

Do not take GunWall's word for it:

```
netsh wfp show filters file=%TEMP%\gw.xml
```

Open that file and search for `8f1d2b40-7c3e-4a51-9d6f-2a8c5e1b9f00`, GunWall's
sublayer. **Zero matches means the machine is back to Windows defaults** — reported
by Windows, not by GunWall.

If you check *after* restarting GunWall you will see four matches. Those are the
filters permitting GunWall's own executable, and are expected.

---

## 17. Uninstalling

### If you used the installer

**Start Menu → GunWall → Uninstall GunWall**, or Settings → Apps.

The uninstaller **removes all kernel filtering first**, checks that it succeeded,
and stops and warns you if it did not. It then asks whether to delete your saved
rules — answer **No** to keep them for a future reinstall. The connection history is
deleted either way.

### If you are running portable

**Run *Settings → Remove all GunWall filtering* before deleting anything.**

GunWall's filters live in the Windows kernel and survive deleting the folder.
Deleting it first leaves a machine filtering traffic with nothing installed to
manage or explain it.

If that has already happened, run `GunWall.exe --unblock` from any copy of the
executable.

### Removing your data

`C:\ProgramData\GunWall` holds rules and settings. It is left in place unless you
ask for it to be deleted, so reinstalling restores your configuration. Your UI
preferences (`%AppData%\GunWall\ui.json`) and usage history (`%LocalAppData%\GunWall`)
are left too; delete those folders to start from the defaults.

---

## 18. Reporting a problem

1. **Settings → Diagnostics → Export diagnostics (.zip)**. It contains the session log, your
   settings with secrets removed, active rules and network configuration. **No
   browsing history and no personal data.**
2. **Describe what you saw, not what you think caused it.** A description of the
   symptom is more useful than a diagnosis.
3. **Attach a full-window screenshot** for anything visual. A crop hides what an
   element is being measured against.

[github.com/ox1d3x3/gunwall/issues](https://github.com/ox1d3x3/gunwall/issues)

If something is badly broken and you need the machine working immediately, run
`GunWall.exe --unblock` first — it does not destroy the log.

---

## 19. Frequently asked questions

**Does GunWall replace Windows Firewall?**
No. It runs as an independent layer alongside it and does not modify your Windows
Firewall rules. Both apply, and either can block a connection.

**Why does Windows warn me when I run it?**
GunWall is not code-signed. A certificate is a recurring cost this free project
does not pass on. Updates made from inside GunWall are checked against the project's own
signing key. For a first download, verify the published SHA-256 instead — it proves the file matches
source you can read.

**I closed GunWall. Why is the internet still blocked?**
Because the filters are in the kernel, not in the application. That is correct
behaviour for a firewall. Restart GunWall, or see [Chapter 16](#16-recovery).

**I closed GunWall and now a new program cannot connect, with no prompt.**
Also expected: filters keep enforcing, but nothing can ask you. Start GunWall and
you will be prompted. With **Keep protection running when GunWall is closed** on,
the background service notes the program and GunWall asks about it as soon as you
open the window.

**A new program connected (or failed to) and GunWall never asked me.**
Check **Settings → Preferences → Experimental: kernel event detection** is ticked
(it takes effect a few seconds after **Apply**). Without it GunWall can only notice programs whose connections appear in Windows'
connection list, and a new program blocked on its first attempt may never appear
there. GunWall switches it off by itself only after crashing twice in a row soon
after starting it, and then says so on the **Alerts** page.

**Why does my VPN's country not show on the map?**
The map plots the destinations traffic is going **to**, not the tunnel it travels
through. Changing your VPN exit does not change where the websites are. The green
country marking this PC comes from Windows' region setting, not from your address,
so a VPN does not move it either.

**Why do some connections show no country?**
The lookup table does not cover every address. Download the GeoIP data from the
Connections screen if you have not.

**Can I use GunWall on a 32-bit machine?**
No. GunWall is 64-bit only. Windows 11 has no 32-bit edition.

**Does GunWall send anything anywhere?**
No telemetry, no accounts, no ads. It contacts the network only when you ask it to:
checking for updates, downloading GeoIP data or a blocklist, resolving DNS, or
querying VirusTotal if you supply a key.

**What happens if I start GunWall a second time?**
Only one copy runs. Starting it again brings the running window forward.

**Does upgrading keep my rules?**
Yes. Before a new version first writes to your profile, it saves a copy as
`rules.pre-<old version>.json` in the data folder. To go back, close GunWall from the
tray, copy that file over `rules.json`, and start GunWall again.

**Does an older version keep my settings?**
From 0.99.282 on, yes: settings an older version does not have are kept for when you update again. A version
before 0.99.282 switches them off, so check **Home and public networks** and the notices in Settings afterwards.

**Why does my network drive stop when GunWall is on?**
Most often because **Home and public networks** is on and your network is still public. Open **Security** →
**HOME AND PUBLIC NETWORKS** and press **Make it home** beside your network, then open the drive again. The
notice *Network drive blocked* has the same answer: **It's home**. If the
network says *Home* or the feature is off, check that **Block file sharing (SMB)** and **Block
NetBIOS** are off under **Rules** → **System Rules** and that **System** is allowed under **Applications**.

**What does "Another program is holding GunWall's profile" mean?**
`rules.json` is locked, usually by a backup or a virus scan. Your rules are safe. If GunWall was filtering before, the filters stay in
force; after a restart of Windows, filtering begins when the file is let go. Choose **Try again** after a
moment, or restart the PC. The background service tries again by itself.

**Where is my VirusTotal key kept?**
In the profile, encrypted with Windows DPAPI so that only this computer can read
it. A profile exported or attached to a bug report carries nothing usable. Copied
to another computer, the key reads as saved but unreadable, and must be entered
again there. Settings shows that a key is saved; it never shows the key.

---

<div align="center"><sub>Guard your network. Bismillah.</sub></div>
