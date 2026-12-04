using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class ClassificationAndRulesTests
{
    [Theory]
    [InlineData("vacation.JPG", "Images", "Images")]
    [InlineData("clip.mp4", "Videos", "Videos")]
    [InlineData("invoice.PDF", "Documents", "Documents")]
    [InlineData("song.flac", "Music", "Music")]
    [InlineData("backup.7z", "Archives", "Archives")]
    [InlineData("Program.cs", "Code", "Code")]
    [InlineData("setup.msi", "Installers", "Installers")]
    [InlineData("mystery.xyz", "Other", "Other")]
    public void Classify_DefaultRules_MapsExpectedCategoryAndDestination(
        string fileName,
        string expectedCategory,
        string expectedFolder)
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var match = FileClassifier.Classify(fileName, rules, organizeUnmatchedToOther: true);

        Assert.NotNull(match);
        Assert.Equal(expectedCategory, match.CategoryName);
        Assert.Equal(expectedFolder, match.DestinationFolderName);
    }

    [Fact]
    public void Classify_WhenUnmatchedOtherDisabled_ReturnsNullForUnknownExtensions()
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var match = FileClassifier.Classify("notes.unknownext", rules, organizeUnmatchedToOther: false);

        Assert.Null(match);
    }

    [Fact]
    public void ParseExtensions_NormalizesDotsCaseAndDuplicates()
    {
        var parsed = CategoryRule.ParseExtensions("JPG, .png; *.WebP  .jpg ");

        Assert.Equal([".jpg", ".png", ".webp"], parsed);
    }

    [Fact]
    public void RuleValidator_CustomDestinationFolderAndExtensions_SucceedsWhenValid()
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var images = rules.First(r => r.CategoryName == "Images");
        images.DestinationFolderName = "My Photos 2026";
        images.Extensions = CategoryRule.ParseExtensions(".jpg, .png, .avif");

        var validation = RuleValidator.ValidateRules(rules);

        Assert.True(validation.IsValid);
        Assert.Empty(validation.Errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("LPT1")]
    [InlineData("..")]
    [InlineData("Images/Subfolder")]
    [InlineData("Docs\\Nested")]
    [InlineData("Photos:2026")]
    [InlineData("TrailingDot.")]
    [InlineData("TrailingSpace ")]
    public void RuleValidator_RejectsUnsafeWindowsFolderNames(string invalidFolderName)
    {
        var error = RuleValidator.ValidateFolderName(invalidFolderName);

        Assert.NotNull(error);
    }

    [Fact]
    public void RuleValidator_RejectsDuplicateExtensionAcrossEnabledCategories()
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        rules.Add(new CategoryRule
        {
            CategoryName = "Ebooks",
            DestinationFolderName = "Ebooks",
            IsEnabled = true,
            Extensions = [".pdf"]
        });

        var result = RuleValidator.ValidateRules(rules);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains(".pdf", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("artwork.psd", "Design & Creative", "Design & Creative")]
    [InlineData("brand.ai", "Design & Creative", "Design & Creative")]
    [InlineData("layout.indd", "Design & Creative", "Design & Creative")]
    [InlineData("scene.blend", "Design & Creative", "Design & Creative")]
    [InlineData("model.fbx", "Design & Creative", "Design & Creative")]
    [InlineData("drawing.dwg", "Design & Creative", "Design & Creative")]
    [InlineData("mesh.stl", "Design & Creative", "Design & Creative")]
    [InlineData("font.ttf", "Fonts", "Fonts")]
    [InlineData("icon.woff2", "Fonts", "Fonts")]
    [InlineData("letter.otf", "Fonts", "Fonts")]
    [InlineData("message.eml", "Email & Contacts", "Email & Contacts")]
    [InlineData("contact.vcf", "Email & Contacts", "Email & Contacts")]
    [InlineData("event.ics", "Email & Contacts", "Email & Contacts")]
    [InlineData("windows.vhdx", "Virtual Machines", "Virtual Machines")]
    [InlineData("disk.vmdk", "Virtual Machines", "Virtual Machines")]
    [InlineData("apk-installer.apk", "Installers", "Installers")]
    [InlineData("mac-image.dmg", "Installers", "Installers")]
    [InlineData("deb-package.deb", "Installers", "Installers")]
    [InlineData("rpm-package.rpm", "Installers", "Installers")]
    [InlineData("mac-pkg.pkg", "Installers", "Installers")]
    public void Classify_NewV3FileFamilies_MapsExpectedCategoryAndDestination(
        string fileName,
        string expectedCategory,
        string expectedFolder)
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var match = FileClassifier.Classify(fileName, rules, organizeUnmatchedToOther: true);

        Assert.NotNull(match);
        Assert.Equal(expectedCategory, match.CategoryName);
        Assert.Equal(expectedFolder, match.DestinationFolderName);
    }

    [Theory]
    [InlineData("README", "Other", "Other")]
    [InlineData("Makefile", "Other", "Other")]
    [InlineData("LICENSE", "Other", "Other")]
    [InlineData(".gitignore", "Other", "Other")]
    [InlineData(".env", "Other", "Other")]
    [InlineData("noextension", "Other", "Other")]
    public void Classify_ExtensionlessAndHiddenFiles_RouteToOther(
        string fileName,
        string expectedCategory,
        string expectedFolder)
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var match = FileClassifier.Classify(fileName, rules, organizeUnmatchedToOther: true);

        Assert.NotNull(match);
        Assert.Equal(expectedCategory, match.CategoryName);
        Assert.Equal(expectedFolder, match.DestinationFolderName);
    }

    [Theory]
    [InlineData("PHOTO.JPG", "Images", "Images")]
    [InlineData("Clip.MP4", "Videos", "Videos")]
    [InlineData("INVOICE.PDF", "Documents", "Documents")]
    [InlineData("SONG.FLAC", "Music", "Music")]
    [InlineData("ARTWORK.PSD", "Design & Creative", "Design & Creative")]
    [InlineData("FONT.TTF", "Fonts", "Fonts")]
    [InlineData("MESSAGE.EML", "Email & Contacts", "Email & Contacts")]
    [InlineData("DISK.VHDX", "Virtual Machines", "Virtual Machines")]
    public void Classify_Extensions_AreCaseInsensitive(
        string fileName,
        string expectedCategory,
        string expectedFolder)
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var match = FileClassifier.Classify(fileName, rules, organizeUnmatchedToOther: true);

        Assert.NotNull(match);
        Assert.Equal(expectedCategory, match.CategoryName);
        Assert.Equal(expectedFolder, match.DestinationFolderName);
    }

    [Fact]
    public void Classify_UnknownExtension_WithOtherDisabled_ReturnsNull()
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var match = FileClassifier.Classify("mystery.xyzzy", rules, organizeUnmatchedToOther: false);

        Assert.Null(match);
    }

    [Fact]
    public void DefaultRules_HaveNoDuplicateExtensionsAcrossCategories()
    {
        var rules = DefaultRulesProvider.CreateDefaultRules();
        var validation = RuleValidator.ValidateRules(rules);

        Assert.True(validation.IsValid);
        Assert.Empty(validation.Errors);
    }

    [Fact]
    public void DefaultProfiles_UseV3DefaultRules()
    {
        var profiles = DefaultRulesProvider.CreateDefaultProfiles();

        var everyday = profiles.First(p => p.Id == "profile-everyday-cleanup");
        Assert.Contains("Design & Creative", everyday.Rules.Select(r => r.CategoryName));
        Assert.Contains("Fonts", everyday.Rules.Select(r => r.CategoryName));
        Assert.Contains("Email & Contacts", everyday.Rules.Select(r => r.CategoryName));
        Assert.Contains("Virtual Machines", everyday.Rules.Select(r => r.CategoryName));

        var media = profiles.First(p => p.Id == "profile-media-copy");
        Assert.All(media.Rules, r => Assert.Contains(r.CategoryName, new[] { "Images", "Videos", "Music" }));
    }
}
