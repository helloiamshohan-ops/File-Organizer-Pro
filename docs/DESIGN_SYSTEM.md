# File Organizer Pro — UI Design System

## Design Goals
- **Calm & Trustworthy:** Organizing personal files requires clear visual hierarchy and zero surprises.
- **Native Modern Windows:** Crisp `Segoe UI Variable Text` typography, PerMonitorV2 DPI scaling, responsive resizing (`860×580` minimum up to 4K), keyboard navigation, and consistent Light & Dark themes.
- **Unmistakable Action Boundaries:** Safe read-only Preview actions (`Cobalt #2563EB`) are visually separated from file-modifying execution actions (`Teal-Emerald #0F766E` and explicit `Crimson #DC2626` overwrite confirmations).

## Semantic Color Tokens (`Themes/LightTheme.xaml` & `Themes/DarkTheme.xaml`)

| Token | Light Theme | Dark Theme | Purpose |
| :--- | :--- | :--- | :--- |
| `WindowBackgroundBrush` | `#F4F6FA` | `#0B1120` | Primary window canvas |
| `SidebarBackgroundBrush` | `#EBF0F7` | `#0F172A` | Left navigation rail |
| `SurfaceBrush` | `#FFFFFF` | `#162033` | Cards, panels, tables |
| `SurfaceAltBrush` | `#F8FAFC` | `#1E293B` | Table headers & subtle wells |
| `TextPrimaryBrush` | `#0F172A` | `#F1F5F9` | Headings & primary copy |
| `TextSecondaryBrush` | `#334155` | `#CBD5E1` | Body & table descriptions |
| `AccentPrimaryBrush` | `#2563EB` | `#3B82F6` | Navigation, Choose Folder, Safe Preview |
| `ExecutePrimaryBrush` | `#0F766E` | `#0D9488` | Explicit file-moving/copying execution |
| `DangerPrimaryBrush` | `#DC2626` | `#EF4444` | Overwrite warnings & Stop button |

## Typography & Spacing
- **Primary Font:** `Segoe UI Variable Text, Segoe UI`
- **Monospace Font (License & Hashes):** `Cascadia Mono, Consolas`
- **Type Scale:** Page Title `22px SemiBold` • Section Title `15–16px SemiBold` • Body `13px Regular` • Badges & Column Headers `11.5–12px SemiBold`
- **Spacing Grid:** `4px / 8px` rhythm (`8, 12, 16, 20, 24, 28px`), `10px` card radius, `6px` control radius, `36px` minimum interactive target height.

## User Journey
1. **Home:** Plain-language welcome, prominent `Choose Folder to Preview`, drag-and-drop folder zone, recent folders, and quick Undo card.
2. **Preview Files:** Read-only file table with category badges, search, category/extension/size/date/status filters, column sorting, duplicate & issue notices.
3. **Review & Organize:** Five-point confirmation summary, separate explicit Replace overwrite gate when applicable, distinct Execute button, and live progress with safe stop.
4. **Results & Undo:** Honest completion status, filterable per-file outcomes with recovery guidance, CSV export, and safe Undo for the most recent reversible operation.
5. **Settings & Rules:** Live Light/Dark theme switch, default behavior toggles, and full category/extension/destination folder editor.
6. **About:** Version info, creator credit (`Created by Shohan Khan`), offline/no-telemetry statement, unsigned SmartScreen notice, and embedded MIT License.

### V2 — Advanced Rule Builder (Pillar 1)

- **Rule table with priority column:** Each rule row shows its priority number (lower = runs first), name, enabled toggle, conditions summary, category label, destination folder name, and badge key.
- **Condition chips:** Active conditions (extension list, filename pattern, size range, modified date, source folder) render as readable chips under each rule.
- **Rule match explanation column:** Preview table rows include a "Matched By" column showing which rule matched and the specific condition(s) that matched.
- **Conflict banner:** Detected conflicts (shadowed, contradictory, empty-condition) render as a colored banner above the rule table with per-rule fix guidance. Errors block saving; warnings are advisory.
- **Test Rules sandbox:** Read-only mode lets users drop sample filenames and see which rule would match and why, without touching any files.

### V2 — Organization Profiles & Batch (Pillar 2)

- **Profile cards:** Each profile shows its name, description, source folder, move/copy mode, collision policy, pin state, and rule count.
- **Profile editor:** Name, description, source folder picker, destination root override, move/copy toggle, collision policy dropdown, rule list editor, and pin toggle.
- **Batch preview table:** Per-folder rows show folder name, profile used, safety state (green/red), actionable file count, skipped count, collision count, and byte total.
- **Safety gate banner:** Blocks batch start if any folder has errors, with per-folder guidance and a "Fix folder selection" action.

### V2 — Watch Folders & Scheduler (Pillar 3)

- **Global watch banner:** Shows active watch count, queued file count, and pause state. Always visible at the top of the Watch Queue screen.
- **Watch queue list:** Each queued file shows detected time, source watch folder, file name, size, planned category, rule explanation, and status note. Review actions: "Open containing folder", "Organize now (skip/rename only)", "Dismiss from queue".
- **Auto-organize toggle:** Per-watch-folder opt-in switch with explanatory text ("Only Rename/Skip operations are allowed — never Replace") and a warning badge when enabled.
- **Scheduler panel:** Enable/disable toggle, interval minutes picker, quiet hours on/off with start/end hour pickers, last run time, next run estimate, and "Run check now" button.
- **Quiet hours indicator:** When in quiet hours, the scheduler panel shows a muted badge and the next-run estimate accounts for the quiet window.

### V2 — File Utilities (Pillar 4)

- **5-tab workspace:** Bulk Rename, Large Files, Duplicates, Empty Folders, Integrity Check.
- **Bulk Rename:** Live before/after table with rename count, conflict count, prefix/suffix/find-replace/case/numbering controls, and an "Execute Rename" button disabled when collisions exist.
- **Large Files:** Sortable size-descending table with file name, extension, path, size, and modified date. "Open containing folder" action per row.
- **Duplicates:** Grouped SHA-256 results with copy count, reclaimable bytes, primary-keep-recommended badge, and per-file actions.
- **Empty Folders:** Exact list of empty folders with relative paths, explicit confirmation dialog, Recycle Bin preference indicator, and results summary.
- **Integrity Check:** SHA-256 hash table with verify-match/mismatch/missing status, CSV export, and `.sha256` manifest export.

### V2 — Dynamic Dashboard & Activity Timeline (Pillar 5)

- **Activity timeline:** Chronological list of events (scans, organizes, batch runs, undos, utility actions) with kind label, title, summary, folder path, affected/failed counts, and direct links.
- **Search & filters:** Filter timeline by event kind, search text, and date range.
- **Pinned shortcuts:** Pinned profiles and folders render as quick-action cards on Home with one-click organize.
- **Real counts:** Dashboard tiles show true counts from the journal and activity log, never placeholder or decorative numbers.
