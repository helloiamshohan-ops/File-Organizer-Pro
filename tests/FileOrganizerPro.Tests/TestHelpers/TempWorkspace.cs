using System.IO;
using System.Text;

namespace FileOrganizerPro.Tests.TestHelpers;

public sealed class TempWorkspace : IDisposable
{
    public TempWorkspace()
    {
        RootDirectory = Path.Combine(
            Path.GetTempPath(),
            "FileOrganizerProTests",
            Guid.NewGuid().ToString("N"));

        SourceDirectory = Path.Combine(RootDirectory, "UserFolder");
        AppDataDirectory = Path.Combine(RootDirectory, "IsolatedAppData");
        ExternalOutsideDirectory = Path.Combine(RootDirectory, "OutsideScope");

        Directory.CreateDirectory(SourceDirectory);
        Directory.CreateDirectory(AppDataDirectory);
        Directory.CreateDirectory(ExternalOutsideDirectory);
    }

    public string RootDirectory { get; }

    public string SourceDirectory { get; }

    public string AppDataDirectory { get; }

    public string ExternalOutsideDirectory { get; }

    public string CreateSourceFile(string relativePath, string content = "sample-content", DateTime? lastModifiedUtc = null)
    {
        var fullPath = Path.Combine(SourceDirectory, relativePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(fullPath, content, Encoding.UTF8);

        if (lastModifiedUtc.HasValue)
        {
            File.SetLastWriteTimeUtc(fullPath, lastModifiedUtc.Value);
        }

        return fullPath;
    }

    public string CreateSourceBinaryFile(string relativePath, int sizeBytes)
    {
        var fullPath = Path.Combine(SourceDirectory, relativePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var bytes = new byte[sizeBytes];
        Random.Shared.NextBytes(bytes);
        File.WriteAllBytes(fullPath, bytes);
        return fullPath;
    }

    public void Dispose()
    {
        try
        {
            if (!Directory.Exists(RootDirectory))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(RootDirectory, "*", SearchOption.AllDirectories))
            {
                try
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                catch
                {
                    // Best-effort attribute reset.
                }
            }

            Directory.Delete(RootDirectory, recursive: true);
        }
        catch
        {
            // Best-effort temp cleanup.
        }
    }
}
