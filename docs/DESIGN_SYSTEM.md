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
