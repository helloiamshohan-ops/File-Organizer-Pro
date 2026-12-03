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
}
