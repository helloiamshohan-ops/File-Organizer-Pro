using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class OperationJournalService
{
    private const int MaxRetainedEntries = 50;
    private const int MaxRetainedActivities = 250;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _appDataDirectory;
    private readonly string _journalFilePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public OperationJournalService(string? appDataDirectory = null)
    {
        _appDataDirectory = PathSafetyGuard.NormalizeDirectoryPath(
            appDataDirectory ?? PathSafetyGuard.GetDefaultAppDataDirectory());
        _journalFilePath = Path.Combine(_appDataDirectory, "journal.json");
    }

    public string JournalFilePath => _journalFilePath;

    public async Task<OperationJournalDocument> LoadDocumentAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var doc = await ReadInternalAsync(cancellationToken).ConfigureAwait(false);
            var changed = DataMigrationService.MigrateJournalDocumentInPlace(doc);

            foreach (var entry in doc.Entries.Where(e => e.CompletionState == RunCompletionState.InProgress))
            {
                entry.CompletedAtUtc ??= DateTime.UtcNow;
                entry.CompletionState = entry.SucceededCount > 0
                    ? RunCompletionState.PartiallyCompleted
                    : RunCompletionState.Failed;
                entry.SummaryMessage = entry.SucceededCount > 0
                    ? $"Interrupted unexpectedly after processing {entry.SucceededCount} file(s). Completed changes were preserved."
                    : "Interrupted unexpectedly before any files were changed.";
                changed = true;
            }

            if (changed)
            {
                await WriteInternalAsync(doc, cancellationToken).ConfigureAwait(false);
            }

            return doc;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OperationJournalEntry?> GetLatestEntryAsync(CancellationToken cancellationToken = default)
    {
        var doc = await LoadDocumentAsync(cancellationToken).ConfigureAwait(false);
        return doc.Entries
            .OrderByDescending(e => e.StartedAtUtc)
            .FirstOrDefault();
    }

    public async Task<OperationJournalEntry?> GetEntryByIdAsync(string operationId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operationId))
        {
            return null;
        }

        var doc = await LoadDocumentAsync(cancellationToken).ConfigureAwait(false);
        return doc.Entries.FirstOrDefault(e => string.Equals(e.OperationId, operationId, StringComparison.Ordinal));
    }

    public async Task<IReadOnlyList<ActivityLogEvent>> GetActivityEventsAsync(CancellationToken cancellationToken = default)
    {
        var doc = await LoadDocumentAsync(cancellationToken).ConfigureAwait(false);
        return doc.ActivityEvents
            .OrderByDescending(a => a.TimestampUtc)
            .ToList();
    }

    public async Task RecordActivityAsync(ActivityLogEvent activityEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(activityEvent);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var doc = await ReadInternalAsync(cancellationToken).ConfigureAwait(false);
            DataMigrationService.MigrateJournalDocumentInPlace(doc);

            doc.ActivityEvents.Insert(0, activityEvent);
            if (doc.ActivityEvents.Count > MaxRetainedActivities)
            {
                doc.ActivityEvents = doc.ActivityEvents
                    .OrderByDescending(a => a.TimestampUtc)
                    .Take(MaxRetainedActivities)
                    .ToList();
            }

            await WriteInternalAsync(doc, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveOrUpdateEntryAsync(
        OperationJournalEntry entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var doc = await ReadInternalAsync(cancellationToken).ConfigureAwait(false);
            DataMigrationService.MigrateJournalDocumentInPlace(doc);

            var existingIndex = doc.Entries.FindIndex(
                e => string.Equals(e.OperationId, entry.OperationId, StringComparison.Ordinal));

            if (existingIndex >= 0)
            {
                doc.Entries[existingIndex] = entry;
            }
            else
            {
                doc.Entries.Insert(0, entry);
            }

            if (doc.Entries.Count > MaxRetainedEntries)
            {
                doc.Entries = doc.Entries
                    .OrderByDescending(e => e.StartedAtUtc)
                    .Take(MaxRetainedEntries)
                    .ToList();
            }

            await WriteInternalAsync(doc, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<OperationJournalDocument> ReadInternalAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_journalFilePath))
        {
            return new OperationJournalDocument();
        }

        try
        {
            await using var stream = new FileStream(
                _journalFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);

            var doc = await JsonSerializer.DeserializeAsync<OperationJournalDocument>(
                stream,
                JsonOptions,
                cancellationToken).ConfigureAwait(false);

            return doc ?? new OperationJournalDocument();
        }
        catch (JsonException)
        {
            var backupCorrupt = $"{_journalFilePath}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}";
            try
            {
                File.Copy(_journalFilePath, backupCorrupt, overwrite: true);
            }
            catch
            {
                // Ignore backup failure; start fresh journal safely.
            }

            return new OperationJournalDocument();
        }
    }

    private async Task WriteInternalAsync(OperationJournalDocument document, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_appDataDirectory);
        var tempPath = Path.Combine(_appDataDirectory, $"journal.json.{Guid.NewGuid():N}.tmp");

        try
        {
            var json = JsonSerializer.Serialize(document, JsonOptions);
            var bytes = Encoding.UTF8.GetBytes(json);

            await using (var stream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 16_384,
                FileOptions.WriteThrough | FileOptions.Asynchronous))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, _journalFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort cleanup of temp swap file.
                }
            }
        }
    }
}
