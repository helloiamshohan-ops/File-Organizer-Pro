using System.Globalization;
using System.Text;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class CsvReportExporter
{
    private static readonly char[] FormulaTriggerChars = ['=', '+', '-', '@', '\t', '\r'];

    public static async Task ExportOperationReportAsync(
        OperationJournalEntry entry,
        string destinationCsvPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationCsvPath);

        var content = FormatOperationReportCsv(entry);
        var fullPath = PathSafetyGuard.NormalizeFilePath(destinationCsvPath);
        var directory = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        await File.WriteAllTextAsync(fullPath, content, utf8WithBom, cancellationToken).ConfigureAwait(false);
    }

    public static string FormatOperationReportCsv(OperationJournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var sb = new StringBuilder();
        sb.AppendLine("OperationId,ExecutedAtUtc,FileName,Category,OperationMode,Outcome,SizeBytes,SourcePath,DestinationPath,StatusMessage,ErrorCode,RecoveryGuidance,Reversible");

        foreach (var record in entry.Records)
        {
            sb.Append(EscapeCsvField(entry.OperationId)).Append(',');
            sb.Append(EscapeCsvField(record.ExecutedAtUtc.ToString("O", CultureInfo.InvariantCulture))).Append(',');
            sb.Append(EscapeCsvField(record.FileName, neutralizeFormulas: true)).Append(',');
            sb.Append(EscapeCsvField(record.CategoryName, neutralizeFormulas: true)).Append(',');
            sb.Append(EscapeCsvField(record.OperationMode.ToString())).Append(',');
            sb.Append(EscapeCsvField(record.Outcome.ToString())).Append(',');
            sb.Append(record.SizeBytes.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(EscapeCsvField(record.SourcePath, neutralizeFormulas: true)).Append(',');
            sb.Append(EscapeCsvField(record.DestinationPath, neutralizeFormulas: true)).Append(',');
            sb.Append(EscapeCsvField(record.StatusMessage, neutralizeFormulas: true)).Append(',');
            sb.Append(EscapeCsvField(record.ErrorCode ?? string.Empty)).Append(',');
            sb.Append(EscapeCsvField(record.RecoveryGuidance ?? string.Empty, neutralizeFormulas: true)).Append(',');
            sb.AppendLine(record.IsReversible ? "Yes" : "No");
        }

        return sb.ToString();
    }

    public static string EscapeCsvField(string? value, bool neutralizeFormulas = false)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = value;
        if (neutralizeFormulas && sanitized.Length > 0 && FormulaTriggerChars.Contains(sanitized[0]))
        {
            sanitized = "'" + sanitized;
        }

        var mustQuote = sanitized.Contains(',') ||
                        sanitized.Contains('"') ||
                        sanitized.Contains('\r') ||
                        sanitized.Contains('\n');

        if (!mustQuote)
        {
            return sanitized;
        }

        return $"\"{sanitized.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
