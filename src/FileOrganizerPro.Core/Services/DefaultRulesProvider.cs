using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class DefaultRulesProvider
{
    public static List<CategoryRule> CreateDefaultRules()
    {
        return
        [
            new CategoryRule
            {
                Id = "cat-images",
                CategoryName = "Images",
                DestinationFolderName = "Images",
                BadgeKey = "Images",
                IsEnabled = true,
                Extensions =
                [
                    ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp",
                    ".svg", ".heic", ".heif", ".ico", ".tiff", ".tif", ".raw", ".cr2", ".nef"
                ]
            },
            new CategoryRule
            {
                Id = "cat-videos",
                CategoryName = "Videos",
                DestinationFolderName = "Videos",
                BadgeKey = "Videos",
                IsEnabled = true,
                Extensions =
                [
                    ".mp4", ".mkv", ".mov", ".avi", ".wmv",
                    ".webm", ".flv", ".m4v", ".mpeg", ".mpg", ".3gp"
                ]
            },
            new CategoryRule
            {
                Id = "cat-documents",
                CategoryName = "Documents",
                DestinationFolderName = "Documents",
                BadgeKey = "Documents",
                IsEnabled = true,
                Extensions =
                [
                    ".pdf", ".doc", ".docx", ".txt", ".rtf", ".odt",
                    ".xls", ".xlsx", ".csv", ".ppt", ".pptx", ".md", ".epub", ".ods", ".odp"
                ]
            },
            new CategoryRule
            {
                Id = "cat-music",
                CategoryName = "Music",
                DestinationFolderName = "Music",
                BadgeKey = "Music",
                IsEnabled = true,
                Extensions =
                [
                    ".mp3", ".wav", ".flac", ".aac", ".ogg",
                    ".m4a", ".wma", ".opus", ".aiff", ".alac"
                ]
            },
            new CategoryRule
            {
                Id = "cat-archives",
                CategoryName = "Archives",
                DestinationFolderName = "Archives",
                BadgeKey = "Archives",
                IsEnabled = true,
                Extensions =
                [
                    ".zip", ".rar", ".7z", ".tar", ".gz",
                    ".bz2", ".xz", ".tgz", ".cab", ".iso"
                ]
            },
            new CategoryRule
            {
                Id = "cat-code",
                CategoryName = "Code",
                DestinationFolderName = "Code",
                BadgeKey = "Code",
                IsEnabled = true,
                Extensions =
                [
                    ".cs", ".js", ".ts", ".tsx", ".jsx", ".py", ".java",
                    ".cpp", ".c", ".h", ".hpp", ".html", ".htm", ".css", ".scss",
                    ".json", ".xml", ".yaml", ".yml", ".sql", ".ps1", ".sh", ".go", ".rs", ".php", ".rb"
                ]
            },
            new CategoryRule
            {
                Id = "cat-installers",
                CategoryName = "Installers",
                DestinationFolderName = "Installers",
                BadgeKey = "Installers",
                IsEnabled = true,
                Extensions =
                [
                    ".exe", ".msi", ".msix", ".appx", ".bat", ".cmd", ".msp"
                ]
            },
            new CategoryRule
            {
                Id = "cat-other",
                CategoryName = "Other",
                DestinationFolderName = "Other",
                BadgeKey = "Other",
                IsEnabled = true,
                IsFallbackOther = true,
                Extensions = []
            }
        ];
    }
}
