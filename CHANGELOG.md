# Changelog

All notable changes to SrvDesk are documented here.

## [Unreleased]

## [1.0.194] - 2026-12-01

### Fixed

- User folder locations dialog: Apply / Restore buttons were clipped; enlarged the window so they stay visible
- Move installed programs: copy with ACLs, verify the junction, and roll back if the junction fails (avoids breaking shortcuts when the move only half-succeeds)

## [1.0.193] - 2026-11-29

### Changed

- Common software list loads in batches, so switching categories no longer freezes the window
- Interface polish: header resource meter, DNS settings, health overview, system info, and my plans pages

## [1.0.192] - 2026-11-29

### Fixed

- File Explorer page: the "Locations" entries added in 1.0.191 were placed on an unused page and did not appear; they now show on the main File Explorer page as links in the section header (Documents / Pictures / Downloads, default install location)

## [1.0.191] - 2026-11-29

### Added

- File Explorer page: new "Locations" section at the top with shortcuts to Documents/Pictures/Downloads location and the default software install location

## [1.0.190] - 2026-11-29

### Fixed

- Default install path dialog: bottom action buttons were clipped on smaller windows; increased the window height and let the rows size to content

## [1.0.189] - 2026-11-29

### Added

- Tools → Default install path → Move installed: copy Program Files folders off C: and leave NTFS junctions at the old paths

## [1.0.188] - 2026-11-29

### Fixed

- Check for updates: if GitHub API is blocked or rate-limited, fall back to the releases HTML/Atom page instead of failing with a generic send error

## [1.0.187] - 2026-11-29

### Added

- Tools: User folder locations — pick a drive letter for Documents / Pictures / Downloads, or restore profile defaults
- Tools: Default install path lists every fixed drive (including C:) so the Windows installer default can be changed off C:

## [1.0.186] - 2026-11-15

### Changed

- Delivery hardening: light Obfuscar (rename + SuppressIldasm) + [BLA](https://github.com/qybaihe/bla) Counter-REA PE shield (`stealth`)
- GitHub Releases cleaned; only the latest hardened build is published

## [1.0.185] - 2026-11-15

### Added

- Tools: default install path — move Program Files defaults off the system drive, or restore system defaults

## [1.0.184] - 2026-11-15

### Added

- Explorer: restore Documents / Pictures / Downloads / Music / Videos to default `%USERPROFILE%` locations (User Shell Folders)

## [1.0.183] - 2026-11-12

### Changed

- Stronger delivery obfuscation against managed decompilers / REA (Unicode names, string encryption, SuppressIldasm, no PDB/mapping)

## [1.0.181] - 2026-11-11

### Fixed

- PowerShell 7 install: prefer official MSI (not winget MSIX); ignore broken WindowsApps stub; winget fallback uses `--installer-type wix`

## [1.0.180] - 2026-10-14

### Added

- Common software: LDPlayer (雷电模拟器 9)

### Fixed

- Common software install: avoid clearing status cache before each install (batch was re-scanning registry every time)
- Common software install: don’t let background winget source update race with installs; kill hung winget on timeout
- Common software install: prefer direct offline URLs before winget; skip winget-pkgs re-query after winget failure; shorten silent-arg retries

## [1.0.179] - 2026-10-14

### Added

- Common software: HBuilderX (official zip / portable install)
- Common software: filter by All / Installed / Not installed / Updatable

## [1.0.178] - 2026-10-12

### Changed

- Show OS version (e.g. Windows Server 2022 · 21H2) in the window title; bottom bar no longer repeats it when idle

## [1.0.177] - 2026-10-12

### Fixed

- Bottom status: don’t repeat My Plans mismatch tip when already on that page; shorter tip elsewhere
- Bottom resource line: show CPU usage (not “remaining”); shorter format; reserve width so it isn’t truncated

## [1.0.176] - 2026-10-12

### Changed

- User-facing copy: drop jargon (drift / dry-run / JSON / UAC slogans); shorten page subtitles and tips

## [1.0.175] - 2026-10-12

### Fixed

- My plans: persist favorites across restart (stable JSON field names + Obfuscar skip; recover orphan/legacy obfuscated plan files)
- My plans: “方案” label no longer overlaps the plan dropdown

## [1.0.173] - 2026-10-12

### Added

- **My plans（我的方案）**: bookmark optimize items across modules into named plans; one-click apply / restore; multi-plan; JSON import/export; drift detect with re-apply
- Row ★ favorite next to each setting; sidebar / toolbar entry; reopen jumps to My plans when bookmarks exist

## [1.0.167] - 2026-09-25

### Added

- After common-software install, create Desktop / Start Menu shortcuts for all users and the interactive login user

### Fixed

- Huorong silent install (resolve download redirect; do not only open homepage)
- Security Center disable access-denied handling; Edge uninstall UI freezes

## [1.0.164] - 2026-09-25

### Changed

- UI base font 15px → 16px (Segoe UI hierarchy)

## [1.0.163] - 2026-09-25

### Changed

- UI base font 14px → 15px (Segoe UI hierarchy); control heights slightly taller
- Service optimize: Search / Remote Registry / Bluetooth / Windows Update → strongly recommended off

## [1.0.66] - 2026-09-12

### Added

- Side nav pages: Account & sign-in (local user / computer name / Autologon), Context menu
- Public README rewrite (zh default + en) with disclaimer summary

### Changed

- Moved Autologon / account-computer / context-menu tools into left embedded tabs

## [1.0.41] - 2026-09-11

### Added

- Common software: UniGetUI (Devolutions.UniGetUI)

### Fixed

- Config script panel forced hidden at startup when dock default is Closed
- Optimization advisor blank gap after Apply to system (scroll reset)

## [1.0.36] - 2026-09-11

### Changed

- Raised many toggles to Strongly recommended (list + advisor): IE ESC, This PC, RDP/GPU/FPS, taskbar clock & tray icons, shortcut/context-menu items, Disable System Restore, account-policy items
- Config script dock: add Closed; default off for new installs (merged former “show at startup”)

## [1.0.33] - 2026-09-11

### Added

- Command-bar shortcut for Optimization advisor (next to Common software)

### Changed

- Recommend tiers: Strongly recommended / Recommended / Advanced / Not recommended; advisor OS-aware filter
- First-run AV false-positive tip + VirusTotal link; cleaner update-notes formatting

## [1.0.32] - 2026-09-11

### Changed

- Optimization advisor: only Strong/Must unset items; silent apply (no change-plan/restore prompts); removed group “Set recommended”; shorter header

## [1.0.31] - 2026-09-09

### Added

- Tools → Shutdown timer (Shutdown Agent–style layout, SrvDesk theme): countdown or clock time; shutdown / restart / log off / suspend / hibernate / lock; force terminate; tray blink near execution

### Changed

- Shutdown timer menu icon: self-drawn power + countdown arc

## [1.0.30] - 2026-09-09

### Fixed

- Flat buttons/combos no longer clip Chinese text (custom config toolbar, main command bar, script panel, common software rows, etc.)
- Config-script dialog layout: tabs not overlapped by editor; window is freely resizable

### Changed

- Config-script entry icon: document + pencil
- Help/detail panel reserves footer tip space so text is not clipped

## [1.0.29] - 2026-09-09

### Changed

- Service Optimize LTSC hints: richer notes from Win10 LTSC 2021 service remarks (privacy, Bluetooth, update orchestrator, SgrmBroker, Search, vendor drivers, etc.)

### Added

- Common software: Inkscape

## [1.0.28] - 2026-09-08

### Added

- Service Optimize: live Win32 services list, advice tags, collapsible categories, recommend stars, start-type backup/restore snapshots (auto before batch changes)
- File menu → Exit

### Fixed

- Header no longer shows workgroup; IP/CPU/memory meter stays fully visible
- Common software toolbar labels/buttons no longer clipped on the right
- Embedded pages (Service Optimize, etc.) no longer leave an empty top command bar
- Service list column order and wider wrapping display names

## [1.0.26] - 2026-09-08

### Fixed

- Winget install on Server 2019/2022 follows asheroto/winget-install: provision with License1.xml, fix PATH/ACL, then portable fallback
- Desktop / Server 2025 prefer Repair-WinGetPackageManager; clearer install errors and longer dialog text

## [1.0.25] - 2026-09-07

### Fixed

- Setting list title no longer overlaps the scope subtitle
- Single-row toolbars no longer show a leftover vertical scrollbar; preset combo shows full titles such as「Server 桌面（推荐）」
- Common software left nav matches the main window sidebar (width, row height, selected/hover)

## [1.0.24] - 2026-09-07

### Added

- Common software: resolve the latest official Windows installer (GitHub Releases, download pages, vendor JSON APIs) and silent-install when winget is missing or fails
- HikConnect and Tianyi Cloud Drive use their official APIs so SPA download pages still get a fresh package

### Fixed

- Short ASCII detect patterns (e.g. `pi`) no longer match unrelated apps
- 7-Zip latest-package scoring prefers `7-zip.org` over third-party GitHub mirrors

## [1.0.23] - 2026-09-07

### Added

- Apply-time System Restore prompt; Zyper / Sophia / WinUtil-aligned tweaks; Folder Options (group/sort/drive letter)
- Automated four-round test suite (`docs/test-cases.md`, `scripts/full-test.ps1`)

### Fixed

- Profile export/import dropped int/string fields (folder view, taskbar search, autologon user)
- Run-dialog history no longer overwrites `Start_TrackProgs` (app-launch tracking)

## [1.0.1] - 2026-08-28

### Added

- Initial public release: **Windows server优化助手 SrvDesk**
- Instant settings pages: Explorer, power & services, startup, DNS
- Batch optimization groups with search and contextual help panel
- Four presets: Server Desktop, Security, Remote Work, Minimal
- JSON profile import/export and CLI (`--apply-preset`, `--load-profile`, `--export-profile`)
- Tools: hosts editor, group policy, Windows features, context menu tweaks, cleanup, quick tools
- Operation log at `%LocalAppData%\SrvDesk\apply.log`

### Fixed

- Startup crash when loading embedded page before form handle is created

### Changed

- Product rebrand from Win一键优化 to SrvDesk (`SrvDesk.exe`)
