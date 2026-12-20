# File Organizer Pro

**File Organizer Pro** is a free, public, open-source 64-bit Windows desktop application that helps everyday Windows users safely preview, organize, report on, and undo file organization operations.

Created by **Shohan Khan** • Licensed under the [MIT License](LICENSE).

---

## Who It Is For

Messy folders like `Downloads` or `Desktop` quickly fill up with hundreds of loose photos, PDFs, spreadsheets, songs, installers, and ZIP archives. Sorting them by hand is tedious, while running raw scripts can feel risky when you cannot see what will change beforehand.

**File Organizer Pro** is built for everyday Windows users who want a calm, transparent, step-by-step desktop tool:
1. **Choose a folder** (or drag and drop one into the window)
2. **Preview** every planned file move or copy safely without changing anything on disk
3. **Review** a plain-language summary of what will happen
4. **Organize** with live progress and safe cancellation
5. **View the report**, export to CSV, or **Undo** your most recent move if you change your mind

---

## Key Features

- **Safe Preview-Only Default:** Selecting or scanning a folder never modifies, moves, or deletes files. Changes only happen after you review the plan and explicitly start organizing.
- **Configurable Category & Extension Rules:** Out-of-the-box rules sort files into **12 file families**: **Images**, **Videos**, **Documents**, **Music**, **Archives**, **Code**, **Installers**, **Design & Creative**, **Fonts**, **Email & Contacts**, **Virtual Machines**, and **Other** (fallback for unknown, extensionless, and dotfiles). Edit extensions, rename destination folders, toggle categories, or add custom categories in **Settings & Rules**. Unknown and extensionless files are never silently deleted—they route to **Other** and are organized only when you explicitly choose to organize unmatched files.
- **Optional Subfolder Scanning:** Recursive subfolder scanning is **off by default**. When turned on, existing destination category folders (such as `Images` or `Documents`) are automatically skipped so previously organized files are never rescanned or nested repeatedly.
- **Rich Filtering, Search & Sorting:** Filter the preview list by search text, action status, category, file extension, file size, and modified date, and sort by any column.
- **Move & Copy Modes:** Choose whether to move files into category folders or create organized copies while keeping originals untouched.
- **Safe Name-Conflict Policies:**
  - **Rename incoming file (default):** Automatically saves conflicting files as `filename (1).ext`, `filename (2).ext`, etc.—never overwriting existing files.
  - **Skip conflicting file:** Leaves conflicting files untouched.
  - **Replace existing file:** Requires a separate, explicit overwrite confirmation checkbox explaining that replaced files cannot be undone.
- **Persistent Operation Journal & Safe Undo:** Records operations locally in a crash-safe journal so you can safely reverse your most recent reversible move operation—with honest item-by-item reporting for partial undo outcomes.
- **Optional Exact Duplicate Detection (SHA-256):** Computes SHA-256 checksums to highlight byte-for-byte duplicate groups in Preview. **Detection only—never deletes duplicates automatically.**
- **Exportable CSV Reports:** Export per-file operation reports (protected against spreadsheet formula injection) to open in Excel or any spreadsheet viewer.
- **Modern Responsive Windows Interface:** Premium Light and Dark themes, keyboard navigation (`Ctrl+O` to choose folder, `F5` to refresh preview, `Ctrl+1`–`Ctrl+6` to switch sections), visible focus rings, screen-reader labels, a compact icon sidebar in small windows, and a full dashboard with insight rail in fullscreen/ultrawide windows.
- **Windows Installer, Tray & Startup:** Install per-user without administrator rights, optionally start with Windows, close to the system tray, and control automation from the tray menu. Only one copy runs at a time.
- **Scheduled Auto-Organize:** Select one or multiple folders and an interval. In auto-organize mode File Organizer Pro periodically moves files into category folders, never overwrites existing files, leaves recently modified files alone, supports quiet hours, records every run in the journal, and can notify you from the tray.
- **Power Tools Workspace:** Bulk rename with preview and Undo, large-file finder, exact SHA-256 duplicate finder, empty-folder cleanup, integrity hashes, profiles, batch preview, watch queue, and activity timeline — all reachable from the main window.
- **100% Free, Offline & Private:** Zero paid tiers, subscriptions, trials, ads, accounts, telemetry, or network calls.

---

## Version 3.1.0 — Responsive Premium UI, Installer, Tray & Automation

- **Truly responsive fullscreen layout:** The dashboard stretches across the window instead of stopping at a fixed content width. Wide and ultrawide windows gain an insight rail with automation status, statistics, recent activity, and pinned profiles; compact windows switch to an icon-only sidebar.
- **Premium visual refresh:** Gradient hero, glass status panel, larger rounded cards, clearer stepper pills, modern tabs, stronger typography, and refined Light/Dark themes.
- **Installable Windows app:** Release builds include `FileOrganizerPro-Setup-vX.Y.Z-win-x64.exe` (per-user Inno Setup installer) plus a portable ZIP. The installer can create Start Menu/desktop shortcuts and optionally register Windows startup.
- **System tray residency:** Closing the window can minimize to the tray. Double-click to reopen; right-click to organize now, pause/resume automation, or exit.
- **Start with Windows:** Optional per-user startup registration launches the app minimized in the tray.
- **Multi-folder scheduled auto-organize:** Add Downloads, Desktop, Documents, the current folder, any picked folder, or drag several folders onto the window. Choose the interval, quiet hours, conflict policy (Rename or Skip only), subfolder handling, and minimum file age.
- **Power Tools are now first-class UI:** Bulk Rename, Large Files, Duplicates, Empty Folders, Integrity, Profiles & Batch, Watch Queue, and Activity Timeline are available from the sidebar.
- **Cleaner About page:** The About page now focuses only on the software and its developer, Shohan Khan.

## Version 2.0.0 — New Capabilities

### Pillar 1 — Advanced Rule Builder & Conflict Detection

- **Priority-ordered rules:** Every rule has an explicit priority number. Lower numbers run first, so specific rules (e.g. "vacation photos") override general ones (e.g. "all images").
- **Extended conditions:** Match files by extension, filename wildcard pattern (`*`, `?`), size range (minimum and maximum bytes), modified date (within N days or older than N days), and source subfolder name pattern.
- **Per-file rule explanation:** Preview shows exactly which rule matched each file and why, with the rule name, priority, and matched conditions.
- **Conflict detection:** The app detects shadowed rules (a higher-priority rule already matches everything a lower rule would match), contradictory size ranges (minimum greater than maximum), contradictory date ranges, missing conditions, and unsafe folder names. Each finding includes plain-language fix guidance.
- **Backward-compatible:** All V1 category rules are automatically migrated into prioritized advanced rules during first launch.

### Pillar 2 — Organization Profiles & Batch Jobs

- **Named, saved profiles:** Save a complete organization setup (source folder, destination root, rules, filters, move/copy mode, collision policy) as a named profile. Pin your favorite profiles to the dashboard.
- **Multi-folder batch preview:** Select multiple folders and preview all planned operations in one combined view, with per-folder results and actionable file counts.
- **Hard safety gate:** Batch start is blocked if *any* selected folder has unresolved safety errors, overlaps, or missing explicit replace confirmation.
- **Validated profile export/import:** Profiles export to `.fopprofile.json` (2 MB cap). Import rejects executable/script content, oversized files, and unsafe paths. Imported profiles never enable auto-organize—you must explicitly opt in.

### Pillar 3 — Watch Folders & In-App Scheduler

- **Review queue by default:** Watching a folder places newly detected files into a review queue. Nothing is moved, copied, replaced, or deleted automatically.
- **Explicit auto-organize opt-in:** Per-watch-folder auto-organization must be explicitly enabled. When enabled, only non-overwriting operations (Rename/Skip) are allowed—never Replace.
- **Visible active status:** A global banner shows how many folders are being watched, how many files are queued, and whether watching is paused. Pause and resume controls are always available.
- **In-app scheduler (no hidden OS tasks):** Instead of registering hidden Windows Task Scheduler tasks, File Organizer Pro runs an in-app timer with quiet hours and safe startup behavior. You can see when the next check runs, the last run time, and run checks manually at any time.
- **No hidden background behavior:** All watch and schedule activity is visible in the Activity timeline. Nothing runs in secret.

### Pillar 4 — File Utilities Workspace

- **Bulk rename with live preview:** See before/after names for every file before executing. Collision detection warns if two files would end up with the same name. Invalid characters and overlong names are flagged.
- **Large-file finder:** List files above a size threshold, sortable by size, with an "open containing folder" action.
- **SHA-256 duplicate finder:** Groups byte-identical files by hash, shows reclaimable space, and requires explicit user action before any changes.
- **Empty-folder cleanup:** Lists only genuinely empty folders. Requires explicit confirmation. Prefers the Windows Recycle Bin. Never permanently deletes files without the Recycle Bin option.
- **SHA-256 file integrity:** Compute and verify file integrity hashes. Export results to CSV or `.sha256` manifest files.

### Pillar 5 — Dynamic Dashboard & Activity Timeline

- **Real activity timeline:** Scans, completed jobs, failures, undo operations, and utility actions are logged with true counts, timestamps, and search/filter support.
- **Direct result links:** Click through from any activity entry to its source folder or related CSV report.
- **Pinned profiles & folders:** Quick-access shortcuts on the Home screen for your most-used organization setups.
- **Responsive async execution:** All long-running work runs off the UI thread with live progress and safe cancellation.

### UI Quality & Accessibility

- **Light and Dark themes:** Cohesive theme evolution with system-aware defaults and instant switching.
- **Progressive disclosure:** Advanced options (rule conditions, batch settings, watch configuration) are hidden by default and revealed when needed.
- **Plain non-developer copy:** Every message uses everyday language. No developer jargon, no placeholder screens, no fake buttons.
- **Full keyboard & screen-reader support:** All functions are reachable via keyboard, with visible focus rings and screen-reader labels throughout.
- **Multi-size layout verification:** All views are tested at common window sizes for correct layout and readability.

### Testing

- **Comprehensive xUnit test suite** covering V1→V2→V3 migrations, rule engine and conflicts, profile import/export security, batch safety gates, watch queues and scheduler, bulk rename + undo, duplicate detection, large files, empty-folder cleanup, and integrity hashes.
- **All tests run in isolated temp directories**—no user data is ever touched during testing.
- **CI pipeline** (`restore`, `format`, `build`, `test`) runs on every push and pull request.

---

## Version 3.0.0 — New Capabilities (Final Major Release)

### Broad File Support — 12 File Families

V3 expands default organization from 8 to 12 file families, covering creative, font, email, and virtual-machine file types that everyday users commonly accumulate:

| Family | Examples |
| :--- | :--- |
| **Design & Creative** | `.psd .ai .indd .xd .fig .sketch .blend .dwg .dxf .stl .fbx .obj .usdz .gltf .glb` |
| **Fonts** | `.ttf .otf .woff .woff2 .eot .sfnt .dfont .ttc .otc .pfa .pfb` |
| **Email & Contacts** | `.eml .msg .vcf .vcard .ics .ical .ost .pst` |
| **Virtual Machines** | `.vhd .vhdx .vmdk .vdi .ova .ovf .qcow2 .img` |
| **Installers (expanded)** | `.exe .msi .msix .appx .bat .cmd .msp .apk .dmg .deb .rpm .pkg` |

Existing families (Images, Videos, Documents, Music, Archives, Code) were also expanded with additional extensions (`.avif`, `.dng`, `.ogv`, `.ts`, `.tex`, `.log`, `.kt`, `.swift`, `.zst`, `.br`, and more).

### V2 → V3 Data Migration

- Existing V2 `settings.json` (`schemaVersion: 2`) is automatically migrated to V3 (`schemaVersion: 3`) on first launch.
- Missing V3 default file-family categories are added to your existing category rules while preserving your custom categories and extensions.
- Organization profiles are regenerated with V3 defaults including the new categories.
- Your operation journal is preserved and migrated to the V3 schema.
- No user settings, profiles, or journal history is lost during migration.

---

- **Comprehensive xUnit test suite** covering V1→V2 migrations, rule engine and conflicts, profile import/export security, batch safety gates, watch queues and scheduler, bulk rename + undo, duplicate detection, large files, empty-folder cleanup, and integrity hashes.
- **All tests run in isolated temp directories**—no user data is ever touched during testing.
- **CI pipeline** (`restore`, `format`, `build`, `test`) runs on every push and pull request.

---

## Screenshots

> **Screenshots Placeholder:** Real application screenshots captured on Windows 10/11 can be added under `docs/screenshots/` and linked below (for example: `home-light.png`, `preview-table.png`, `review-confirm.png`, `settings-rules-dark.png`). Fabricated mockups are intentionally omitted.

- `docs/screenshots/home-light.png` — *Home dashboard & drag-and-drop folder selection (to be added from a Windows capture)*
- `docs/screenshots/preview-table.png` — *Preview table with category badges, filters, and planned destinations (to be added from a Windows capture)*
- `docs/screenshots/review-confirm.png` — *Pre-execution Review & Confirmation screen (to be added from a Windows capture)*
- `docs/screenshots/results-undo.png` — *Results summary, CSV export, and Safe Undo controls (to be added from a Windows capture)*

---

## Windows System Requirements

- **Operating System:** Windows 10 (64-bit) or Windows 11 (64-bit)
- **Architecture:** `x64` (64-bit)
- **Internet Connection:** Not required—works completely offline after extraction.
- **.NET Runtime:**
  - **Release ZIP download:** Self-contained—no separate .NET installation required.
  - **Building from source:** [.NET 10 SDK (LTS)](https://dotnet.microsoft.com/)

---

## Download & Installation (Release Builds)

1. Open the repository's **Releases** page on GitHub.
2. Download **`FileOrganizerPro-Setup-vX.Y.Z-win-x64.exe`**.
3. Run the installer. It installs for your Windows user account, so administrator rights are not required.
4. Choose whether to create a desktop shortcut and whether File Organizer Pro should start with Windows in the system tray.
5. Launch File Organizer Pro from the Start menu, desktop, or system tray.

A portable self-contained ZIP is also provided for users who prefer not to install. Extract it to a regular folder and run `FileOrganizerPro.exe`.

Windows may ask you to confirm before running a newly downloaded installer. Only run software from sources you trust, or inspect the source code in this repository and build the app locally yourself.

---

## Beginner-Friendly Usage Guide

1. **Choose a Folder:** Click **Choose Folder to Preview** on the Home screen (or drag and drop a folder from File Explorer onto the window).
2. **Inspect the Preview:** Look through the **Preview Files** table. Check the **Category** badge and **Planned Destination** column to see where each file would go. Notice the top badge: **PREVIEW MODE — NO FILES CHANGED**.
3. **Adjust Options if Needed:**
   - Switch between **Move files** and **Copy files**.
   - Choose what happens when a filename already exists (**Rename**, **Skip**, or **Replace**).
   - Optionally enable **Include subfolders** or **Detect exact duplicates (SHA-256)**, then click **Refresh Preview**.
4. **Review & Confirm:** Click **Review Plan & Continue →**. Read the five-point summary (source folder, destination folders, operation mode, file count, and conflict handling). When ready, click **Move File(s) Now** (or **Copy File(s) Now**).
5. **View Results, Export CSV, or Undo:** When complete, review the **Results & Undo** screen. Click **Export CSV Report** to save a spreadsheet record, **Open Folder** to view your sorted folders in File Explorer, or **Undo Most Recent Operation** if you moved files and want them returned to their original places.

---

## Safety, Collision Handling & Undo Explained

### Safety Guarantees
- **Preview never changes files:** Scanning and filtering are strictly read-only.
- **Never deletes files automatically:** Neither organizing, duplicate detection, nor Undo automatically deletes user files.
- **Strict folder scope:** File Organizer Pro never scans outside your selected folder, blocks accidental selection of system roots (such as `C:\` or `C:\Windows`), and skips symbolic links and folder junctions so linked files outside your folder are never touched.
- **Self-protection:** Internal settings, local logs, and the operation journal stored in `%LocalAppData%\FileOrganizerPro` are protected from ever being scanned or moved as user content.
- **Crash-safe journal:** The operation journal writes atomically before and during execution. An interrupted run is never falsely reported as completed.

### Collision Choices
- **Rename incoming file (Default):** Safe and non-destructive. If `Documents\invoice.pdf` already exists, the incoming file becomes `Documents\invoice (1).pdf`.
- **Skip conflicting file:** Leaves the incoming file in its original spot if a file with that name already exists at the destination.
- **Replace existing file:** Disabled unless you explicitly select it *and* check a separate confirmation box on the Review screen acknowledging that overwritten destination files cannot be recovered via Undo.

### When Undo Is Offered (and Partial Undo)
- **Supported:** Reversible **Move** operations (including renamed moves) can be undone safely for the most recent operation, returning files to their exact original paths and removing newly created category folders only if they are completely empty.
- **Not offered when unreliable:** Undo is intentionally disabled for **Copy** runs (your original files were never moved, and the app never deletes copied files automatically) and for runs that only **Replaced** existing files (overwritten data cannot be restored).
- **Partial Undo transparency:** If some moved files were later edited/moved outside the app, or if a new file now occupies an original path, File Organizer Pro restores everything that is safe, refuses to overwrite the new file, and clearly reports the partial Undo details.

---

## Build & Run from Source

### Prerequisites
- Windows 10/11 (64-bit)
- .NET 10 SDK (`10.0.x` LTS)

### Commands

```powershell
# Clone the repository
git clone https://github.com/helloiamshohan-ops/File-Organizer-Pro.git
cd File-Organizer-Pro

# Restore packages
dotnet restore FileOrganizerPro.sln

# Verify formatting
dotnet format FileOrganizerPro.sln --verify-no-changes

# Build the solution
dotnet build FileOrganizerPro.sln --configuration Release

# Run the automated unit, integration, and UI test suite
dotnet test FileOrganizerPro.sln --configuration Release --verbosity normal

# Launch the desktop application
dotnet run --project src/FileOrganizerPro.App/FileOrganizerPro.App.csproj

# Build the Windows installer (requires Inno Setup 6)
.\scripts\build-installer.ps1 -Version 3.1.0

# Publish a self-contained 64-bit Windows build locally
dotnet publish src/FileOrganizerPro.App/FileOrganizerPro.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  --output publish/win-x64
```

---

## Creating a GitHub Release (For Repository Maintainer)

Automated releases are configured in [`.github/workflows/release.yml`](.github/workflows/release.yml). Pushing any version tag matching `v*` (such as `v1.0.0`) automatically restores dependencies, checks formatting, builds, runs the full test suite, publishes an unsigned self-contained `win-x64` package, zips it, and publishes a GitHub Release. If any build or test check fails, no release is published.

Run these exact commands from an up-to-date `main` branch when ready to publish a release:

```powershell
git checkout main
git pull origin main
git tag -a v1.0.0 -m "Release v1.0.0"
git push origin v1.0.0
```

---

## Privacy Statement

- **No telemetry or analytics:** File Organizer Pro contains zero tracking SDKs, crash uploaders, or usage metrics.
- **No network calls:** The application makes zero internet connections.
- **No accounts:** Everything works locally out of the box.
- **Local storage only:** Preferences (`settings.json`), the operation journal (`journal.json`), and local diagnostic logs (`Logs\`) are stored solely on your PC under `%LocalAppData%\FileOrganizerPro`—and file contents are never logged.

---

## Troubleshooting

| Symptom | Cause & Recovery Steps |
| :--- | :--- |
| **Windows SmartScreen warning on launch** | Release builds are unsigned open-source binaries. Verify you downloaded the ZIP from the official GitHub Releases page (or build from source with `dotnet publish`). |
| **"This file is currently open or locked by another program"** | Close programs holding the file open (such as Microsoft Word, Excel, a PDF viewer, media player, or active cloud sync), then click **Refresh Preview** and run again for remaining files. |
| **"Permission was denied when accessing this item"** | Check whether the file is marked **Read-Only** in Properties, belongs to another Windows user account, or is restricted by Windows Controlled Folder Access. Choose personal folders inside your own user profile. |
| **"There is not enough free space on the drive"** | Free up disk space on the target drive—especially when using **Copy** mode, which duplicates file storage—or switch to **Move** mode on the same drive. |
| **Only part of a run succeeded** | Open **Results & Undo**, set the filter to **Failed only**, and follow the per-file **Recovery Guidance** column. Already-organized files stay safely in their category folders. |
| **Undo button is disabled** | Undo applies to the most recent reversible **Move** run. It is disabled if no run has occurred yet, if the last run was already undone, if **Copy** mode was used, or if all processed files used **Replace**. |

---

## License

This project is free and open-source software licensed under the [MIT License](LICENSE).  
Copyright (c) 2026 Shohan Khan.
