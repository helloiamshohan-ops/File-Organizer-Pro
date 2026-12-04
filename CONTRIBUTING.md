# Contributing to File Organizer Pro

Thank you for your interest in improving **File Organizer Pro**!

## Guiding Principles

1. **Safety First:** Preview mode is always read-only. Never delete user files automatically, never overwrite files without separate explicit confirmation, and never follow symbolic links outside the selected folder scope.
2. **Everyday Usability:** Keep copy plain, calm, and clear for non-technical Windows users. Avoid implementation jargon in UI labels and error messages.
3. **100% Offline & Private:** Do not introduce telemetry, analytics, crash uploaders, account sign-ins, ads, or outbound network calls.
4. **Minimal Dependencies:** Keep dependencies minimal, reputable, and actively maintained.

## Development Setup

### Prerequisites
- 64-bit Windows 10 or Windows 11
- [.NET 10 SDK (LTS)](https://dotnet.microsoft.com/)

### Build, Format, and Test
Run all checks from the repository root before opening a pull request:

```powershell
dotnet restore FileOrganizerPro.sln
dotnet format FileOrganizerPro.sln --verify-no-changes
dotnet build FileOrganizerPro.sln --configuration Release
dotnet test FileOrganizerPro.sln --configuration Release --verbosity normal
```

## Testing Guidelines
- Every filesystem test **must** use isolated temporary directories (see `TempWorkspace` in `tests/FileOrganizerPro.Tests/TestHelpers/TempWorkspace.cs`) and clean up after itself.
- Never run automated tests against real user folders (`Downloads`, `Desktop`, `Documents`, etc.).
- Cover success cases, collision handling (`Rename`, `Skip`, `Replace`), partial failures (such as locked files), and safe Undo behavior.

## V2 Contribution Areas

When contributing to V2 features, follow these additional guidelines:

- **Rule Builder:** Never allow ReDoS-vulnerable regex. All wildcard patterns compile with `RegexOptions.NonBacktracking`. Conflict detection must include fix instructions for every diagnostic.
- **Profiles:** Import must reject executable/script content, cap file size at 2 MB, and force `AutoOrganizeInWatchMode = false`. Never trust profile contents as instructions.
- **Watch Folders:** Files detected by watchers must go to a review queue by default. Auto-organize is opt-in per profile and limited to non-overwriting operations.
- **Scheduler:** In-app only. Do not register hidden Windows Task Scheduler tasks. Document why hidden OS registration is avoided.
- **File Utilities:** Empty-folder cleanup must prefer the Windows Recycle Bin and never permanently delete files without explicit confirmation. Duplicate detection is read-only until user action.
- **UI:** No placeholder screens, fake buttons, fabricated screenshots, meaningless charts, or developer terminology in user-facing copy.

## License

By contributing to this repository, you agree that your contributions will be licensed under the [MIT License](LICENSE).
