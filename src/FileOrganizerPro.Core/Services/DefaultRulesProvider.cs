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
                    ".svg", ".heic", ".heif", ".ico", ".tiff", ".tif", ".raw", ".cr2", ".nef",
                    ".avif", ".jfif", ".jpe", ".exr", ".hdr", ".ppm", ".pgm", ".pbm", ".dng"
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
                    ".webm", ".flv", ".m4v", ".mpeg", ".mpg", ".3gp", ".3g2",
                    ".ogv", ".ts", ".m2ts", ".mts", ".divx", ".f4v"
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
                    ".xls", ".xlsx", ".csv", ".ppt", ".pptx", ".md", ".epub", ".ods", ".odp",
                    ".dotx", ".potx", ".xltx", ".xps", ".tex", ".log", ".pages", ".numbers", ".key"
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
                    ".m4a", ".wma", ".opus", ".aiff", ".alac", ".mid", ".midi", ".kar"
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
                    ".bz2", ".xz", ".tgz", ".cab", ".iso", ".z", ".arc",
                    ".arj", ".lzh", ".lzma", ".br", ".zst", ".dz"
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
                    ".json", ".xml", ".yaml", ".yml", ".sql", ".ps1", ".sh", ".go", ".rs", ".php", ".rb",
                    ".kt", ".swift", ".r", ".m", ".pl", ".lua", ".vim", ".toml", ".ini", ".cfg", ".dockerfile", ".mdx"
                ]
            },
            new CategoryRule
            {
                Id = "cat-design",
                CategoryName = "Design & Creative",
                DestinationFolderName = "Design & Creative",
                BadgeKey = "Design",
                IsEnabled = true,
                Extensions =
                [
                    ".psd", ".psb", ".ai", ".indd", ".xd", ".fig", ".sketch", ".ora", ".kra",
                    ".ae", ".aep", ".prproj", ".blend", ".3ds", ".c4d",
                    ".dwg", ".dxf", ".stl", ".fbx", ".obj", ".usdz", ".gltf", ".glb", ".dae",
                    ".spp", ".sbs", ".sbsar"
                ]
            },
            new CategoryRule
            {
                Id = "cat-fonts",
                CategoryName = "Fonts",
                DestinationFolderName = "Fonts",
                BadgeKey = "Fonts",
                IsEnabled = true,
                Extensions =
                [
                    ".ttf", ".otf", ".woff", ".woff2", ".eot", ".sfnt",
                    ".dfont", ".ttc", ".otc", ".pfa", ".pfb"
                ]
            },
            new CategoryRule
            {
                Id = "cat-email",
                CategoryName = "Email & Contacts",
                DestinationFolderName = "Email & Contacts",
                BadgeKey = "Email",
                IsEnabled = true,
                Extensions =
                [
                    ".eml", ".msg", ".vcf", ".vcard", ".ics", ".ical", ".ost", ".pst"
                ]
            },
            new CategoryRule
            {
                Id = "cat-virtual-machines",
                CategoryName = "Virtual Machines",
                DestinationFolderName = "Virtual Machines",
                BadgeKey = "VirtualMachines",
                IsEnabled = true,
                Extensions =
                [
                    ".vhd", ".vhdx", ".vmdk", ".vdi", ".ova", ".ovf",
                    ".qcow2", ".dmg", ".img"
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
                    ".exe", ".msi", ".msix", ".appx", ".bat", ".cmd", ".msp",
                    ".apk", ".dmg", ".deb", ".rpm", ".pkg"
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

    public static List<AdvancedOrganizationRule> CreateDefaultAdvancedRules()
    {
        var categoryRules = CreateDefaultRules();
        var result = new List<AdvancedOrganizationRule>(categoryRules.Count);
        var priority = 10;

        foreach (var cat in categoryRules)
        {
            result.Add(AdvancedOrganizationRule.FromCategoryRule(cat, priority));
            priority += 10;
        }

        return result;
    }

    public static List<OrganizationProfile> CreateDefaultProfiles()
    {
        return
        [
            new OrganizationProfile
            {
                Id = "profile-everyday-cleanup",
                Name = "Everyday Folder Cleanup",
                Description = "Sorts loose files into Images, Videos, Documents, Music, Archives, Code, Design & Creative, Fonts, Email & Contacts, Virtual Machines, Installers, and Other using safe Rename on conflicts.",
                IsPinned = true,
                OperationMode = OperationMode.Move,
                CollisionPolicy = CollisionPolicy.Rename,
                IncludeSubfolders = false,
                DetectDuplicates = false,
                OrganizeUnmatchedToOther = true,
                SkipHiddenAndSystemFiles = true,
                Rules = CreateDefaultAdvancedRules()
            },
            new OrganizationProfile
            {
                Id = "profile-media-copy",
                Name = "Media Archive (Copy Only)",
                Description = "Copies photos, videos, and music into organized category folders while leaving originals untouched.",
                IsPinned = false,
                OperationMode = OperationMode.Copy,
                CollisionPolicy = CollisionPolicy.Rename,
                IncludeSubfolders = true,
                DetectDuplicates = true,
                OrganizeUnmatchedToOther = false,
                SkipHiddenAndSystemFiles = true,
                Rules = CreateDefaultAdvancedRules()
                    .Where(r => r.CategoryName is "Images" or "Videos" or "Music")
                    .ToList()
            }
        ];
    }
}
