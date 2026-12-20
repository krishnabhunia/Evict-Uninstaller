# Changelog

## 4.10.0 — 2026-12-20

<!-- Evict automatic release; base: win-v4.9.0 -->

- Claude : Feature: remove the data folders, settings and registry entries an uninstall leaves behind (#67) — 4.10.0
- Automatic leftover removal now removes "Safe" and "Likely" items, as Settings already said. Before, it removed only "Safe" items, so data folders and registry keys found by name were left. "Review" items always stay and are listed in the log.
- The leftover search also covers `.name` folders in the user profile (listed as "Review"), `Program Files\Common Files`, PATH entries that point into the program folder, and event-log sources the program registered.
- When the last program of a vendor is removed, the empty vendor folder and the empty vendor registry key are removed too.
- When some leftovers could not be removed, the dialog also offers "Delete permanently – anything still in use is removed at the next restart". Items waiting for the restart are shown as such, not as failed.
- After a Store app is removed, Evict searches for its leftover data folders and settings keys and opens the leftover list when it finds any.
- Closing the uninstall window at the leftover list now writes the run to History and the log (nothing is removed, as before).
- Settings: automatic removal on, Recycle Bin on, Evict running as administrator. With that setting only "Safe" items were removed.
- 20 Dec: two batch runs over 24 NVIDIA components ended at the leftover list; the window was closed, 0 items removed, no History row.
- The log holds no case of the Recycle Bin refusing an uninstall leftover, so the restart option is built from the code review, not from a logged failure.
- Registry Cleaner: 12 Windows-protected `Classes\CLSID` keys that it cannot delete (log of 28 Oct). A separate tool, not changed here.
- Other accounts' registry for a Store app removed for all users (their hives are not loaded).

## 4.9.0 — 2026-12-20

<!-- Evict automatic release; base: win-v4.8.1 -->

- Claude : Feature: short lines between the column titles show where a column can be dragged (LS2 B, #65) — 4.9.0
- The headers of Programs, Store apps, Browser extensions and the two Updates lists have a short line between the column titles, so you can see where one column ends and drag it there.
- The lines are in the header only; the rows have no vertical lines.
- A line stands only where a drag works: there is none after the checkbox column and none after the last column.
- With the mouse on a line, the line turns orange and thicker and the pointer becomes the resize pointer.
- About 10 px around a line take the mouse, on both sides of it; before, only a hidden strip of 6 px at the end of each title did.
- The other lists (Startup, Windows updates, System cleanup, Registry cleaner, Excluded updates, the Info tables, leftover review) get no lines: they were not in the approved design, and their columns are not covered by the drag fix of #64.
- The two ideas on the "To decide" frame of the canvas are not built: a "Reset all column widths" entry on a right-click of a title, and remembering the widths after the page is closed. A double-click on a column edge already fits the column to its content (a WPF behaviour, unchanged).
- In Browser extensions the mouse takes the 6 px before a line, not both sides (it is a different kind of list in WPF).
- The Mac app is not changed.
- The two grips: the line, its orange state, the wider strip — `windows/src/Evict.App/Styles/Controls.xaml` → `Header.Grip.Right`, `Header.Grip.Left`
- Headers that use them — `Styles/DataGrid.xaml` → `DataGrid.ColumnHeader` (adds `PART_LeftHeaderGripper`); `Styles/Controls.xaml` → `GridViewHeader`
- Switch per list — `Controls/HeaderGrip.cs` (`HeaderGrip.Lines`, inherited), set in `DataGrid.Compact`, `ListView.Striped` and on the two Updates lists
- Line colour — `Themes/Light.xaml`, `Themes/Dark.xaml` → `Brush.Header.Grip`

## 4.8.1 — 2026-12-20

<!-- Evict automatic release; base: win-v4.8.0 -->

- Claude : Fix: list columns can be dragged wider with the mouse again (LS1 A, #63) — 4.8.1
- You can drag a column edge with the mouse again in Programs, Store apps and the two Updates lists, to make that column wider or narrower.
- A drag changes only the column you drag: the columns after it move along and no other column is squeezed.
- The last column gives up its spare width first, and when the columns become wider than the list, the list scrolls sideways.
- After you drag a column, the list keeps your widths while the page stays open, also when the window is resized.
- Without a drag everything looks as in 4.8.0: the same column widths at the left, and the same shrinking on a narrow window.
- Column widths in the four lists — Star widths with a `MaxWidth`
- Wide text column (Name, App, Program …) — Star width with a limit
- Last column (Uninstall, Status, Took) — Star width
- After a drag — The limit was lifted for that column
- Updates, History — Its own width code in the view
- Browser extensions: its columns could already be dragged (it is a different kind of list).
- Column widths are not saved when the page is closed; a page opens with the default widths.
- The Mac app is not changed.

## 4.8.0 — 2026-12-20

<!-- Evict automatic release; base: win-v4.7.1 -->

- Claude : Feature: lists keep their columns together at the left and shade every second row (LS1 A, #61) — 4.8.0
- In Programs the Size, Installed, Last used and Uninstall columns now follow the program name instead of sitting at the right edge of the list. The Name column stops at 360 px.
- In Store apps the columns follow the app name, which stops at 340 px, and Status takes the spare width.
- In Updates, the Available and History lists keep each column as wide as its values need, so the columns sit together at the left; Status takes the spare width.
- Every second row is shaded in Programs, Store apps, Browser extensions and the two Updates lists, in the light and the dark theme, so a row is easier to follow.
- A row under the mouse has a slightly stronger shade on these lists, because the old one was almost the same as the row shade. Selected and ticked rows keep their colours.
- A long name ends with "…" and shows in full on hover, and you can drag a column edge to make that column as wide as you like.
- On a narrow window, or with the details panel open, the columns shrink as before, down to the same minimum widths.
- The other lists (Startup, Windows updates, System cleanup, Registry cleaner, Excluded updates, the Info tables, leftover review) keep their columns and plain rows. They were not in the approved design.
- Browser extensions keeps its columns: they already sat at the left.
- The Mac app is not changed.

## 4.7.1 — 2026-12-20

<!-- Evict automatic release; base: win-v4.7.0 -->

- Claude : Fix: a click on the selected program opens its details again, and a filtered-out program closes them for good (AL2 B, #59) — 4.7.1
- A click on the program that is already selected now opens its details. Before, after closing the panel with × or after a right-click, the same program had to be double-clicked or another program selected first.
- When the selected program leaves the list through a filter, a search or a refresh, the details panel stays closed until a program is clicked. Before, a right-click on another program could open the panel, although a right-click should open only the menu.
- A row's checkbox and its Uninstall button still do not open the panel.

## 4.7.0 — 2026-12-19

<!-- Evict automatic release; base: win-v4.6.0 -->

- ChatGPT-Evict-Windows-Themes (#55)
- Switch between light and dark in the sidebar, Settings and dialogs. Open Evict windows update immediately, and the splash screen uses the saved theme.
- Improve contrast for navigation, tables, menus, form controls, keyboard focus, selections and disabled states. Use the current theme for confirmation and error prompts, the tray menu and supported Windows 11 title bars.
- Keep the compact Apps layout from #58 and the existing Updates list, output and update behavior. This revision is limited to the Windows theme redesign.

## 4.6.0 — 2026-12-19

<!-- Evict automatic release; base: win-v4.5.0 -->

- Claude : Feature: Apps window gives the lists more room — one-line heading, no stat cards, details panel on click (AL2 B, #57) — 4.6.0
- The Apps pages show more of the list: about 13 programs instead of 9 in a maximized window at the default text size. Text sizes are unchanged.
- Programs no longer has the four stat cards. The same counts are on the All, Recently installed, Large and Problems chips.
- The title and subtitle share one line, and the search box and buttons sit on the same line as the Programs, Store apps and Browser extensions tabs.
- Rows on Programs and Store apps are 44 px high instead of 48 px, and the list header is 34 px instead of 40 px.
- The details panel on Programs opens only after you click a program, so the list has the full width until then. A right-click opens only the menu, and ticking a checkbox or pressing Uninstall on a row does not open the panel.
- The details panel has a close button, and its Uninstall, Force Uninstall and Remove entry buttons stay at the bottom while the details scroll.
- The Uninstall button on each row shows the whole word; it was cut to "Uninstal".
- Every other page keeps its heading and its 48 px rows. The Updates page already has its own layout from 4.5.0.
- Browser extension rows were already about 41 px high, so that list keeps its rows.
- The Mac app is not changed.

## 4.5.0 — 2026-12-19

<!-- Evict automatic release; base: win-v4.4.0 -->

- ChatGPT-Evict-Updates-Window-Redesign (#53)
- The Windows Updates page gives the program list most of the window. Available, History and Excluded have compact counts and the action bar stays visible during updates.
- Press F8 or choose Expand list to hide the sidebar and heading. Use Restore view or F8 to return. Choose adaptive, compact or comfortable rows in View options.
- Search programs with Ctrl+F, filter by source or status, sort the columns and open row details. Update and exclude actions use only visible checked programs. Clear removes all checkmarks.
- The Excluded tab brings manual and automatic exclusions together. Restore individual entries or the complete list. Update output opens on demand. Seven-day history retains retry, details, CSV export and recovery controls.

## 4.4.0 — 2026-12-19

<!-- Evict automatic release; base: win-v4.3.2 -->

- ChatGPT-Evict-Auto-Exclude-Failed-Updates (#51)
- Evict for Windows now adds programs with a confirmed failed update to **Updates → Excluded software** after the batch finishes. This is on by default and can be turned off in the same window.
- The **Reason** column distinguishes manual entries from failed updates. Choose **Restore selected** or **Restore all** to see updates again, including later versions from that source.
- The updater retains failure history and shows the number automatically excluded. Cancelled attempts, interrupted or timed-out installations, restarts, failed scans and Evict’s own updates do not trigger an exclusion.
- Software Health now respects the same exclusions on its next scan. If settings cannot be saved, the previous list stays in place and Evict displays a warning.

## 4.3.2 — 2026-12-15

<!-- Evict automatic release; base: win-v4.3.1 -->

- Claude : CI: one pipeline - the Mac workflow becomes jobs of Evict Build & Release (#47)
- Windows and Mac builds now run in one pipeline: one run for each push and pull request.
- A Mac release is proven by its own Mac build jobs, so a later Windows failure in the same run cannot block it.
- Nothing changes inside the apps; this version proves the new pipeline end to end.

## 4.3.1 — 2026-12-15

<!-- Evict automatic release; base: win-v4.3.0 -->

- ChatGPT-Evict-Repository-Case-Fix (#49)
- Accept ASCII A–Z letter-case differences in the GitHub owner/repository identity across release workflows, Windows/macOS bundle validation, version planning and both apps' update checks.
- Keep the URL scheme, host, route, tag and filename exact; retain source, repository-ID, checksum and release-provenance validation.
- Preserve the historical release's pinned text and immutable assets.
- Add regression coverage for mixed-case names and for unrelated identities or changed URL components.
- Log this work and #48 in `claude/pr-index.md`, preserving existing rows on every update.

## 4.3.0 — 2026-11-16

<!-- Evict automatic release; base: win-v4.2.0 -->

- ChatGPT-Evict-Multi-Source-Software-Updater
- Only offer updates when the **first three numeric version components** increase. Examples: `25.0.5.0` → `25.0.5.0.3` is **not** an update; `25.0.5` → `25.0.6` is.
- Query installed **WinGet** (including Microsoft Store `msstore`), **Chocolatey** and **Scoop** in parallel. Validate package output, show each source, and execute through its owning manager.
- Preserve exclusions, selection, history and retry. Show partial-source failures rather than reporting a clean check when a provider failed; update Software Health consistently.
- Add provider and version-policy unit tests; update the Windows UI, readme, and feature catalogue.

## 4.2.0 — 2026-11-16

<!-- Evict automatic release; base: win-v4.1.2 -->

- ChatGPT-Evict-macOS-Windows-Feature-Parity
- Add the native dashboard, grouped navigation, full release version, contextual update button, embedded What's New notes, startup splash with real progress, Command-K search and menu-bar actions.
- Extend application discovery with recent, large, rarely-used and source filters, Select All/None and reviewed batch removal; require the exact application and its helper processes to quit gracefully before uninstalling.
- Add a Homebrew cask Software Updater with verified package identity, installed-versus-provider version evidence, explicit selected upgrades, persistent exclusions and post-install verification.
- Persist seven-day software-update history with before/target/after versions, command errors, interrupted-state recovery, details, CSV export and stop-after-current queue control.
- Add Evict Version Manager for native mac-v releases, exact version selection, stable/beta channels, optional older builds, pin/skip preferences and detailed implementation notes.
- Verify Evict update archives, checksums, universal architectures, bundle identity, exact version and code signature; prepare verified recovery copies and record installation only after matching relaunch evidence.
- Add explicit Apply/Cancel scheduling through an owned per-user LaunchAgent, verify registration before saving preferences, roll back failed changes and run authorized read-only background inventory scans.
- Add reviewed cache/log cleanup with protected-path, symlink and identity checks; move selected files to Trash and report actual moved bytes.
- Add browser profile/extension/permission inspection, bounded before/after install-monitor snapshots with persistent recovery and JSON export, and observed native security status.
- Add verified Enable/Disable/Remove controls for user LaunchAgents with confirmations and reversible registration changes; protect Apple/system jobs and Evict's scheduled scan.
- Migrate existing settings using backward-compatible decoding, serialize atomic persistence, surface failures and preserve corrupted preferences until explicit reset.
- Isolate native macOS releases from Windows version changes, generate three-digit Mac betas with implementation notes, validate universal app/ZIP/DMG packages and require a native launch test before publication.
- Keep the existing Windows download layout by reusing a provenance-verified Mac installer on Ubuntu instead of rebuilding macOS or publishing an unrelated Mac release.
- Claude : Feature: short beta names and Info window (BT1 A, IN1, #41) — 4.2.0
- PR test builds are now named `x.y.z-betaNNN` (for example `4.2.0-beta007`) with the tag `win-vx.y.z-betaNNN`; stable releases are unchanged.
- The beta number is reserved in CI by `scripts/beta_reservation.py`: it reuses the tag that already points at the PR source (a re-run keeps its number), otherwise creates the next number from 001 to 999 and stops at 1000 with a request to bump the version.
- The beta prerelease is published on that reserved tag; the build adds only the managed version files on top of the reviewed PR source, and the publish, freeze and post-publication checks verify that.
- New Info window: the ⓘ button beside the version (tooltip "Info (F1)"), F1 and Settings → About → Info open "Evict · Info" with This build, What's implemented, What's new and Under the hood, plus Copy build info.
- The main window shows a small "Beta" chip beside the version on test builds, and the "What's new" link after an update opens the Info window.
- This build lists version, channel, pull request, commit, build time, GitHub tag, download name and install type; CI passes these as build metadata, and a local build says "Local build".
- The Mac app gets the same Info window beside its version, in the Evict menu (F1) and in Settings, using its own `mac-v` version line.
- New `docs/FEATURES.md` feature table (40 rows, Windows and Mac columns) embedded in both apps and checked by `scripts/features_check.py`; a PR planned as a minor or major release must update it.
- Updater tests prove `4.2.0-beta001` ranks above an old long beta of the same version, `beta009` below `beta010`, and every beta below its stable release.
- Reservation — `scripts/beta_reservation.py`, `scripts/tests/test_beta_reservation.py`, `reserve-beta` job in `.github/workflows/windows.yml`
- Planner — `scripts/versioning.py` (`--beta-number`, `beta_reserved`, `pr_bump`)
- Feature list — `docs/FEATURES.md`, `scripts/features_check.py`, `scripts/tests/test_features_check.py`
- Windows — `Evict.Core/Services/BuildInfo.cs`, `InfoContent.cs`, `Evict.App/Views/InfoWindow.xaml`, `ViewModels/InfoViewModel.cs`, `MainWindow.xaml`, `Directory.Build.props` (AssemblyMetadata)
- Mac — `EvictKit/InfoContent.swift`, `EvictApp/InfoView.swift`, `RootView.swift`, `SettingsView.swift`, `EvictApp.swift`, `Scripts/make-app.sh`, `.github/workflows/macos.yml`

## 4.1.2 — 2026-11-05

<!-- Evict automatic release; base: win-v4.1.1 -->

- ChatGPT-Evict-Three-Digit-Beta-Whats-New
- Generate permanent `win-vX.Y.Z-beta001`–`beta999` tags from published releases within serialized beta CI; preserve stable tags and reject serial exhaustion.
- Populate release notes from exact feature-level PR descriptions, rather than PR titles alone. Require detail in the publish workflow.
- Add **What's New** for installed Evict in Windows Settings and a full per-version implementation-detail window in Version History. Keep exact platform, beta/stable status, publication date and current/selected version visible.
- Update every release-freeze, install-archive, artifact, promotion, and published-release validation to understand the three-digit beta format; add tests.
- Python suite: **186 tests passed** locally; workflow YAML validated.
- GitHub Actions [Evict Build & Release](https://github.com/krishnabhunia/evict-uninstaller/actions/runs/42003628693): **success**, including frozen-source validation, .NET tests, native installer/package checks, publication and post-publication verification.
- Windows manual visual review remains available for reviewer; no merge into `main`.
- GitHub API commits are marked Unverified (unsigned).

## 4.1.1 — 2026-11-03

<!-- Evict automatic release; base: win-v4.1.0 -->

- ChatGPT-Evict-Version-Manager

## 4.1.0 — 2026-10-29

<!-- Evict automatic release; base: win-v4.0.1 -->

- claude-splash-screen: start-up splash while Evict loads (SP1)

## 4.0.1 — 2026-10-28

<!-- Evict automatic release; base: win-v4.0.0 -->

- ChatGPT-Evict Branding, Icon and Scheduled Scan Fixes

## 4.0.0 — 2026-10-27

<!-- Evict automatic release; base: win-v3.0.0 -->

- chatgpt-evict-windows-ui-redesign

## 3.0.0 — 2026-10-27

<!-- Evict automatic release; base: win-v2.1.2 -->

- claude-ui-ux-redesign: new Evict look and navigation (RD1)

## 2.1.2 — 2026-10-26

<!-- Evict automatic release; base: win-v2.1.1 -->

- ghcopilot-Evict-UI-UX-Redesign

## 2.1.1 — 2026-10-26

<!-- Evict automatic release; base: win-v2.1.0 -->

- cgpt-fix(updater): complete update history design and recovery

## 2.1.0 — 2026-10-20

<!-- Evict automatic release; base: win-v2.0.0 -->

- feat(updater): keep a 7-day update history in the Software Updater

## 2.0.0 — 2026-10-10

<!-- Evict automatic release; base: win-v1.14.0 -->

- fix(macos): prove the app opens and get past Gatekeeper on first launch
- feat(macos)!: selectable Applications table with shaded rows and movable columns

## 1.14.0 — 2026-10-09

<!-- Evict automatic release; base: win-v1.13.0 -->

- chore(release): test v1.14.0 beta → stable updates

## 1.13.0 — 2026-10-09

<!-- Evict automatic release; base: win-v1.12.3 -->

- fix(updates): explain blocked connections and show startup results in Settings
- feat(updater): add saved exclusions and a versioned update button

## 1.12.3 — 2026-10-09

<!-- Evict automatic release; base: win-v1.12.2 -->

- fix(ui): keep the version at the top and add top-right updates

## 1.12.2 — 2026-10-08

<!-- Evict automatic release; base: win-v1.12.1 -->

- fix(ci): one Windows and macOS workflow with versioned installation ZIP

## 1.12.1 — 2026-10-08

<!-- Evict automatic release; base: win-v1.12.0 -->

- fix(ci): keep one installation download and clean build artifacts

## 1.12.0 — 2026-10-08

<!-- Evict automatic release; base: win-v1.11.0 -->

- feat(updates): test beta restart updates and native packages

## 1.11.0 — 2026-10-07

<!-- Evict automatic release; base: win-v1.9.0 -->

- feat(updates): publish 1.10.0 for stable update verification

## 1.10.0 — 2026-10-07

- Publish an explicitly requested stable release from an unmerged test PR to verify the installed update flow.
- Verify installer and checksum selection, stable and beta channel behavior, corruption handling and cancelled downloads.
- Keep source, installer, runtime and release versions consistent; account for published stable test releases when calculating the next version.

## 1.9.0 — 2026-10-07

<!-- Evict automatic release; base: win-v1.8.0 -->

- Request running Evict to exit through its local pipe without extracting a temporary helper; stop silent installation if the process cannot close and write a setup log automatically.
- Upgrade GitHub Actions to supported Node.js 24 versions.
- Automatically calculate major, minor and patch release versions from PR and commit metadata; synchronize the source version, installer and changelog in GitHub Actions.
- Calculate PR betas from the same next stable version; retry failed publication without replacing published release files.

- Add an optional beta update channel, full beta version labels, release notes and explicit beta confirmation; stable updates remain the default.
- Publish tested Windows PR builds as GitHub prereleases with verified installer and portable assets, without merging the PR into main.

- Harden leftover ownership, protected paths and junction handling; keep external browser-extension projects and other installed versions safe.
- Make recycling, Undo, registry-view restoration and update checks fail safely, with truthful cleanup and history results.
- Correct force-removal prompts, installation-monitor review, health refresh, package-removal scope, updater errors and filtered selections.
- Restore update-service state after cancellation; preserve hibernation recovery records; isolate scheduled scans per user and improve antivirus and Windows Update diagnostics.
- Stop local packaging immediately when tests or publishing fail. Stable source versions stay unchanged; PR packages carry their own beta version.

- Every Windows release also comes as **`Evict-x.y.z.zip`** with exactly two folders: **installer** (`Evict-Setup-x.y.z.exe`,
  installs Evict) and **portable** (`Evict.exe`, runs from anywhere). The separate files stay on the release as before,
  so updates inside Evict work as they did. 1.8.0 gets its zip too.
- Windows release zip with only installer/ and portable/
- Merge pull request #10 from krishnabhunia/fix/audit-safety-and-reliability
- feat(release): automate semantic versions and fix installer shutdown

## 1.8.0 — close running programs, fallback and rollback when an uninstall fails (29 Sep 2026)

- **A running program is closed before it is uninstalled.** Its processes (install folder, main executable) are found;
  Evict asks it to close like clicking × (so it can offer to save your work), then force-closes only if needed.
  *Settings → Uninstalling → When the program is still running*: **Ask** (default: close / I closed it – check again /
  uninstall anyway / skip), **Close automatically**, or **Leave running**. The first wizard page warns when a selected
  program is running.
- **When the uninstaller fails, Evict asks what to do** instead of carrying on: *Try again*, *another way* (the
  uninstaller with its own window after a silent attempt, Windows Installer by product code, or the silent command),
  *Force uninstall* (remove its files, folders and registry entries – always reviewed first), or *Skip* (nothing is
  removed). In a batch, a skipped program asks whether to continue with the rest or stop.
- **Fixed: a failed or cancelled uninstall was still followed by the leftover scan**, which listed the still-installed
  program's own folder and entry as leftovers – with *Remove leftovers automatically* it could delete a program whose
  uninstall you had just cancelled. Leftovers are now only scanned after a successful uninstall or a chosen force
  uninstall; "exit code 0 but still installed" (a cancelled NSIS / Inno uninstaller) counts as a failure.
- Windows Installer busy with another installation (1618): retried automatically three times, 15 s apart.
- No restore point could be created: asks whether to continue without one or change nothing.
- **Rollback:** leftover items that could not be removed → *Retry* (closes the program's processes first), *Undo*, or
  keep. *Undo leftover removal* puts files and folders back from the Recycle Bin to their original place and registry
  entries back from their backup; *Open System Restore* (when a restore point was created) undoes what the program's own
  uninstaller changed. Force Uninstall has the same retry / undo.

## 1.7.0 — start as administrator (29 Sep 2026)

- **Evict starts as administrator by default.** New *Settings → Administrator rights → Start Evict as administrator*
  (on): Windows asks for permission when the window opens and Evict relaunches itself elevated, keeping its arguments
  (so *Uninstall with Evict* from Explorer still opens the right program). Declining the prompt keeps Evict running with
  your own rights. Standard (non-administrator) accounts are never prompted, because the prompt would run Evict under a
  different account. Starts hidden in the notification area (sign-in, scheduled scan) ask only when you open the window,
  and not while an installation is being recorded. `--no-elevate` skips the prompt once.
- A copy without administrator rights now reaches an Evict running as administrator: Explorer's *Uninstall with Evict*
  and a second start hand over to it instead of opening a second window.
- Setup and the uninstaller can close an Evict that runs as administrator (new `--exit` option), which they could not
  force-close before.

## 1.6.0 — Software Health: 14 categories and Fix selected (29 Sep 2026)

First public release since 1.3.3 – versions 1.3.4, 1.4.0 and 1.5.0 were built and tested but never published, so their
changes (listed below and under their own headings) all arrive with 1.6.0.

- Build output folders are now **`Portable`** (the stand-alone `Evict.exe`) and **`Installed`** (`Evict-Setup-x.y.z.exe`),
  in local builds and in the CI download; the files attached to a GitHub Release keep their names.

- **Installation files**: setup packages in Downloads and on the Desktop; ticked when the program is already installed or
  the file is older than 30 days; removed files go to the Recycle Bin. Also a System Cleanup category.
- **Software redundant files**: caches, logs, crash reports and temp folders that installed programs keep in AppData,
  LocalLow and (as administrator) ProgramData. A "Logs" folder that holds anything other than log files is listed for
  review only. Also a System Cleanup category.
- **Programs with uninstall issues** (was "Broken uninstall entries"): also programs whose uninstaller is missing, that
  have no uninstall command, or whose earlier uninstall failed. The Programs tab is now *Uninstall issues*.
- **Disturbing notifications**: every notification sender plus Windows' tip and suggestion prompts, with on/off switches;
  security and update senders stay on, promotional / bundled senders are recommended off.
- **Software permissions**: camera, microphone, location, contacts and more per app, with last use; Store apps switch one
  by one, desktop programs through Windows' single per-permission switch.
- **Software hibernation**: put third-party background services and scheduled tasks (mostly updaters) to sleep and wake
  them again; security, driver, VPN, audio, backup and sync components are never touched.
- **Malicious software & extensions**: Microsoft Defender protection, definitions and threats (quick scan on request),
  extensions from outside the web stores or forced by a policy, and unsigned startup programs in user folders.
- **Fix selected**: tick categories on the Software Health page and fix them in one go; each tile shows
  "N selected to fix, total M". Permissions and hibernation are opt-in.
- Setup detects a running Evict (installed or portable, in the notification area, or started as administrator) through
  its single-instance lock, offers to close it and waits until it has exited; silent installs and self-updates close it
  without asking (a self-update first gives the old version 10 s to exit on its own). The uninstaller asks the same.
- The version number is shown in the title bar next to the name (and in the window / taskbar title); before, it was only
  a small line at the bottom of the sidebar that scrolled out of view at larger text sizes.

## 1.4.0 (not published) — registry cleaning + clean self-removal (29 Sep 2026)

- **Registry Cleaner** (Tools): a separate module that finds registry entries pointing to programs, files and folders that
  no longer exist – broken uninstall entries, App Paths, Run / RunOnce, "Open with" applications, SharedDLLs, MuiCache,
  empty software keys (ticked); settings keys of removed programs and file-type commands (review); COM / ActiveX objects,
  type libraries and Windows Installer folder records (advanced); history lists such as recent documents, Run / search /
  typed-path / Open-Save history and UserAssist (privacy). Only entries whose target is provably gone from a fixed drive
  are listed – files on USB sticks or network drives never count, and System32 / SysWOW64 are both checked.
- **Registry backups everywhere**: before *any* registry key or value is deleted (wizard, Force Uninstall, Residual
  Cleaner, Install Monitor, Registry Cleaner) it is exported to a regedit-compatible `.reg` file; an entry that cannot be
  backed up is not deleted. Backups can be restored or deleted in the Registry Cleaner.
- **Uninstall wizard – separate Registry step**: leftover files & folders and leftover registry entries are reviewed on
  two pages; the summary offers **Undo registry changes**.
- **Install Monitor – "Clean registry…"**: removes only the registry keys a recorded installation created that still
  exist (for failed installs, or programs removed another way); warns if the program still looks installed.
- **Removing Evict itself leaves nothing behind**: the uninstaller now runs `Evict.exe --self-cleanup ask` – it always
  removes Evict's registry keys (HKCU and HKLM), autostart value, scheduled scan, context-menu entries registered from
  Settings, Send-to shortcut, `Evict.old.exe` files and the ~25 MB of native libraries .NET unpacks to `%TEMP%\.net\Evict`
  per version; a checklist offers settings/log, history + registry backups, the System Cleanup installer-package backup in
  `ProgramData\Evict` (which was never removed before), `*.evict-backup` browser files (never removed before) and Windows'
  own records of Evict.exe. Silent uninstalls remove only the integration. Portable copies: *Settings → Remove Evict from
  this PC…*.

## 1.3.4 (not published) — one repository for Windows and macOS (29 Sep 2026)

- The project moved to **github.com/krishnabhunia/evict-uninstaller** (renamed from `evict`; the old address redirects),
  with the Windows app in `windows/` and the macOS app in `macos/`.
- Update check: reads releases from the new repository and never offers a macOS release (`mac-v*` tags) as a Windows
  update. Windows releases are now tagged `win-vX.Y.Z`.
- Installer: support/update links point to the new repository (the installer's AppId is unchanged, so 1.3.4 upgrades
  existing installations in place).

## 1.3.3 — deeper registry cleanup, verified (17 Sep 2026)

- **Registry leftovers after an uninstall – wider search.** Besides SOFTWARE\<Program>, SOFTWARE\<Publisher>\<Program>,
  App Paths, Run keys and compatibility records, the Powerful Scan now also finds:
  program keys under *any* vendor key (SOFTWARE\<vendor>\<Program>), duplicate/orphaned Programs & Features entries,
  COM classes (CLSID) served from the program folder, file types / ProgIDs of the program, Explorer right-click
  commands and context-menu handlers, "Open with" entries on file extensions, Shared DLL records, Windows Firewall rules
  for the program's executables, and (as administrator) the program key of other signed-in users.
- **Every registry deletion is verified**: after deleting, Evict checks the key/value is really gone. The wizard's
  summary shows "Registry: N of M keys/values removed and verified gone" and names the items that need administrator
  rights (HKLM) instead of a raw "access denied".
- Missing spaces fixed in several "N item(s) …" texts (wizard, Force Uninstall, File Shredder, Install Monitor, Settings).

## 1.3.2 — second Windows QA pass (17 Sep 2026)

- **Install Monitor: detected installations were recorded empty** (e.g. "TwoButtonApp – 0 folders, 0 files"). In *Ask* mode
  recording only started after the click, when the installer had already finished, and the file watchers only started
  after the slow registry snapshot. Recording now starts the moment an installer is detected (the banner/notification
  offers "don't record" instead) and the file watchers start first.
- Residual Cleaner: broken entries of runtimes, redistributables, drivers and OEM tools (e.g. Microsoft Visual C++
  Redistributable, HP services) are marked **Review** and not pre-selected.
- System Cleanup: categories that need administrator rights are not pre-selected when Evict runs without them.
- Browser Extensions: profiles with the same name (e.g. two "Krishna" profiles) are listed separately instead of merged
  into one group with duplicate rows.
- Missing spaces in "Found … item(s)" / "of removable data" texts; disabled buttons are visible in the Light theme.

## 1.3.1 — hot-fix after first Windows QA (17 Sep 2026)

- **Fixed: every Tools dialog crashed on open** (System Cleanup, Startup Apps, File Shredder, Residual Cleaner, Windows
  Updates, Force Uninstall, uninstall wizard…) with "Something went wrong". Cause: the shared dialog style set
  `WindowStartupLocation`, which is not a dependency property. It is now set in code; the XAML check guards against it.
- Software Updater shows readable failure reasons ("installer hash does not match (0x8A150011)", "installer failed with
  1603"…) instead of raw negative exit codes.
- Text-size drop-down now follows Ctrl + / Ctrl − / Ctrl 0.
- Software Health score re-weighted: many flagged extensions/bloatware no longer drag the score to ~0.
- System Cleanup card description no longer cut off.
- Installer detection no longer reports installs started by the Software Updater, nor self-updaters of programs that are
  already installed (Program Files, AppData\Local\Programs).

## 1.3.0 — Build 4 (16 Sep 2026)

- **Text size 80–300 %** (default now **120 %**; existing settings that still had the old 100 % default are raised once).
  Ctrl + / − step 10 % up to 150 %, then 25 %; Ctrl 0 returns to 120 %. At large sizes the window scrolls instead of squeezing pages.
- **Notification-area (tray) icon** with menu: open, Health scan, widget, record an installation, detection on/off, exit.
  Settings: show icon, close to tray, minimize to tray, **start with Windows** (`Evict.exe --tray`).
- **Installer detection + automatic Install Monitor**: while Evict (or its tray icon) runs, new installer processes are
  recognised (setup/install file names, Inno Setup / NSIS temp stubs, `msiexec /i`, installer descriptions, Downloads folder);
  a notification offers to record the installation – or recording starts automatically (setting Off / Ask / Automatic).
  Recording waits for the installer's whole process tree and msiexec, then saves an Install Monitor log and notifies.
- **Scheduled Software Health scan**: daily or weekly through Task Scheduler (`Evict.exe --scheduled-scan`, per user, no
  admin); result arrives as a notification; missed runs (PC off) are caught up at the next start.
- **System Cleanup tool**: orphaned Windows Installer packages/patches (`C:\Windows\Installer`, cross-checked against every
  product's `LocalPackage`; moved to `ProgramData\Evict\InstallerCacheBackup` rather than deleted), data folders of removed
  Store apps, Windows Update download cache (services stopped/started), Delivery Optimization cache, Windows/user Temp
  (older than 24 h), Windows Error Reporting files, crash dumps, Windows.old (measured; opens Storage settings).
- **Software Updater runs updates in parallel** (1–6 at a time, default 3; overall progress bar). Windows Installer
  packages can only install one at a time, so "another installation is in progress" results are retried automatically.
- Installer: optional "Start Evict with Windows" task; uninstall removes the scheduled task and autostart entry.
- Documentation no longer references other products or companies.

## 1.2.0 — Build 3 (16 Sep 2026)

- **Installer**: `Evict-Setup-1.2.0.exe` built with Inno Setup on every CI run — per-user by default (no UAC) or
  all-users; optional desktop icon, Explorer context menu and *Send to* entry; Start-menu shortcuts for the app,
  the Easy Uninstall widget and a Software Health scan; clean uninstall (offers to delete `%LocalAppData%\Evict`)
- **Update check**: at start-up (setting) and via *Settings → Updates → Check now*, against GitHub Releases;
  blue banner + dialog with release notes; downloads the matching file, verifies its SHA-256, then either runs the
  new installer silently (installed copies) or swaps `Evict.exe` in place and restarts (portable copies);
  "Skip this version"; `--updated` shows a one-time "Evict was updated" notice
- **Code signing (optional)**: CI signs `Evict.exe` and the installer when the `SIGN_PFX_BASE64` /
  `SIGN_PFX_PASSWORD` secrets exist (see README → *Code signing*)
- Context-menu setting recognises an entry registered for all users by Setup
- Text size range is 90–140 %

## 1.1.0 — Build 2 (16 Sep 2026)

- Software Health dashboard (new home page) with one-click fixes
- Easy Uninstall floating widget (drag a target onto any window)
- Explorer right-click "Uninstall with Evict" + command line (`--uninstall-file`, `--uninstall`, `--scan`)
- Startup Apps manager
- Residual cleaner: leftovers of programs that were already uninstalled
- Known-bundleware database on top of the timing heuristic
- Text size / zoom setting
- Dark-theme polish: ComboBox, ScrollBar, TabControl, menus, RadioButton
- GitHub Actions CI: build, test, publish, release on tags

## 1.0.0 — Build 1 (16 Sep 2026)

- Programs list with All / Recently Installed / Large / Infrequently Used / Bundleware / Broken Entries tabs
- Uninstall wizard: restore point → uninstaller (interactive or silent) → Powerful Scan → review → clean → summary
- Batch uninstall, Force Uninstall
- Windows Apps (Appx) with bloatware flags and de-provisioning
- Browser Extensions (Chrome, Edge, Brave, Vivaldi, Opera, Firefox)
- Software Updater (winget)
- Install Monitor with "Uninstall using this log"
- Tools: File Shredder, Windows Updates, Restore Point
- History with CSV export, Settings with Light/Dark theme
