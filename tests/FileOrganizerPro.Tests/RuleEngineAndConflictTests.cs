using FileOrganizerPro.Tests.TestHelpers;
using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class RuleEngineAndConflictTests
{
    [Fact]
    public void Evaluate_MatchesExtensionRule_ReturnsMatchWithExplanation()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Images",
                Priority = 10,
                IsEnabled = true,
                Extensions = [".jpg", ".png"],
                CategoryName = "Images",
                DestinationFolderName = "Images",
                BadgeKey = "Images"
            }
        };

        var context = new FileRuleEvaluationContext(
            "photo.jpg", ".jpg", 1024, DateTime.UtcNow, string.Empty, DateTime.UtcNow);

        // Act
        var match = RuleEngine.Evaluate(context, rules, organizeUnmatchedToOther: true);

        // Assert
        Assert.NotNull(match);
        Assert.Equal("Images", match.CategoryName);
        Assert.Equal("Images", match.DestinationFolderName);
        Assert.False(match.IsFallbackRule);
        Assert.Contains("extension", match.Explanation, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Evaluate_PriorityOrder_HigherPriorityRuleWins()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "General Images",
                Priority = 10,
                IsEnabled = true,
                Extensions = [".jpg"],
                CategoryName = "Images",
                DestinationFolderName = "Images"
            },
            new()
            {
                Id = "r2",
                Name = "Vacation Photos",
                Priority = 5,
                IsEnabled = true,
                Extensions = [".jpg"],
                FileNamePattern = "vacation*",
                CategoryName = "Vacation",
                DestinationFolderName = "Vacation"
            }
        };

        var context = new FileRuleEvaluationContext(
            "vacation.jpg", ".jpg", 1024, DateTime.UtcNow, string.Empty, DateTime.UtcNow);

        // Act
        var match = RuleEngine.Evaluate(context, rules, organizeUnmatchedToOther: true);

        // Assert
        Assert.NotNull(match);
        Assert.Equal("Vacation", match.CategoryName); // Higher priority (lower number) wins
    }

    [Fact]
    public void Evaluate_SizeRangeRule_MatchesWithinRange()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Large Files",
                Priority = 10,
                IsEnabled = true,
                MinSizeBytes = 10_000_000, // 10 MB
                MaxSizeBytes = 100_000_000, // 100 MB
                CategoryName = "Large",
                DestinationFolderName = "Large Files"
            }
        };

        // Match within range
        var contextInRange = new FileRuleEvaluationContext(
            "big.dat", ".dat", 50_000_000, DateTime.UtcNow, string.Empty, DateTime.UtcNow);
        var matchInRange = RuleEngine.Evaluate(contextInRange, rules, false);
        Assert.NotNull(matchInRange);

        // Below range
        var contextBelow = new FileRuleEvaluationContext(
            "small.dat", ".dat", 1000, DateTime.UtcNow, string.Empty, DateTime.UtcNow);
        var matchBelow = RuleEngine.Evaluate(contextBelow, rules, false);
        Assert.Null(matchBelow);

        // Above range
        var contextAbove = new FileRuleEvaluationContext(
            "huge.dat", ".dat", 200_000_000, DateTime.UtcNow, string.Empty, DateTime.UtcNow);
        var matchAbove = RuleEngine.Evaluate(contextAbove, rules, false);
        Assert.Null(matchAbove);
    }

    [Fact]
    public void Evaluate_ModifiedDateRule_MatchesRecentFiles()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Recent Files",
                Priority = 10,
                IsEnabled = true,
                ModifiedWithinDays = 7,
                CategoryName = "Recent",
                DestinationFolderName = "Recent Files"
            }
        };

        var recentContext = new FileRuleEvaluationContext(
            "new.txt", ".txt", 100, DateTime.UtcNow.AddDays(-1), string.Empty, DateTime.UtcNow);
        var recentMatch = RuleEngine.Evaluate(recentContext, rules, false);
        Assert.NotNull(recentMatch);

        var oldContext = new FileRuleEvaluationContext(
            "old.txt", ".txt", 100, DateTime.UtcNow.AddDays(-30), string.Empty, DateTime.UtcNow);
        var oldMatch = RuleEngine.Evaluate(oldContext, rules, false);
        Assert.Null(oldMatch);
    }

    [Fact]
    public void Evaluate_SourceFolderPattern_MatchesFolderName()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Downloads Files",
                Priority = 10,
                IsEnabled = true,
                SourceFolderPattern = "*Downloads*",
                CategoryName = "Downloads",
                DestinationFolderName = "Downloads"
            }
        };

        var match = RuleEngine.Evaluate(
            new FileRuleEvaluationContext("file.txt", ".txt", 100, DateTime.UtcNow, "C:\\Users\\Test\\Downloads", DateTime.UtcNow),
            rules, false);
        Assert.NotNull(match);

        var noMatch = RuleEngine.Evaluate(
            new FileRuleEvaluationContext("file.txt", ".txt", 100, DateTime.UtcNow, "C:\\Users\\Test\\Documents", DateTime.UtcNow),
            rules, false);
        Assert.Null(noMatch);
    }

    [Fact]
    public void Evaluate_FallbackRule_WhenNoOtherRuleMatches()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Fallback Other",
                Priority = 9999,
                IsEnabled = true,
                IsFallbackRule = true,
                CategoryName = "Other",
                DestinationFolderName = "Other",
                BadgeKey = "Other"
            }
        };

        var context = new FileRuleEvaluationContext(
            "unknown.xyz", ".xyz", 100, DateTime.UtcNow, string.Empty, DateTime.UtcNow);

        // Act
        var match = RuleEngine.Evaluate(context, rules, organizeUnmatchedToOther: true);

        // Assert
        Assert.NotNull(match);
        Assert.True(match.IsFallbackRule);
        Assert.Equal("Other", match.CategoryName);
    }

    [Fact]
    public void Evaluate_WhenUnmatchedToOtherDisabled_ReturnsNull()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Images",
                Priority = 10,
                IsEnabled = true,
                Extensions = [".jpg"],
                CategoryName = "Images",
                DestinationFolderName = "Images"
            }
        };

        var context = new FileRuleEvaluationContext(
            "unknown.xyz", ".xyz", 100, DateTime.UtcNow, string.Empty, DateTime.UtcNow);

        // Act
        var match = RuleEngine.Evaluate(context, rules, organizeUnmatchedToOther: false);

        // Assert
        Assert.Null(match);
    }

    [Fact]
    public void Analyze_DetectsShadowedRule_ReturnsWarning()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "All JPGs",
                Priority = 10,
                IsEnabled = true,
                Extensions = [".jpg"],
                CategoryName = "Images",
                DestinationFolderName = "Images"
            },
            new()
            {
                Id = "r2",
                Name = "Vacation JPGs",
                Priority = 20,
                IsEnabled = true,
                Extensions = [".jpg"],
                FileNamePattern = "vacation*",
                CategoryName = "Vacation",
                DestinationFolderName = "Vacation"
            }
        };

        // Act
        var warnings = RuleConflictAnalyzer.Analyze(rules);

        // Assert
        Assert.Contains(warnings, w =>
            w.RuleId == "r2" && w.Severity == RuleConflictSeverity.Warning &&
            w.Issue.Contains("unreachable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Analyze_DetectsContradictorySizeRange_ReturnsError()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Impossible Size",
                Priority = 10,
                IsEnabled = true,
                MinSizeBytes = 100_000_000, // 100 MB
                MaxSizeBytes = 10_000_000, // 10 MB (less than min)
                CategoryName = "Large",
                DestinationFolderName = "Large"
            }
        };

        // Act
        var warnings = RuleConflictAnalyzer.Analyze(rules);

        // Assert
        Assert.Contains(warnings, w =>
            w.RuleId == "r1" && w.Severity == RuleConflictSeverity.Error &&
            w.Issue.Contains("unreachable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Analyze_DetectsContradictoryDateRange_ReturnsError()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Impossible Date",
                Priority = 10,
                IsEnabled = true,
                ModifiedWithinDays = 7,
                OlderThanDays = 30,
                CategoryName = "Recent",
                DestinationFolderName = "Recent"
            }
        };

        // Act
        var warnings = RuleConflictAnalyzer.Analyze(rules);

        // Assert
        Assert.Contains(warnings, w =>
            w.RuleId == "r1" && w.Severity == RuleConflictSeverity.Error &&
            w.Issue.Contains("unreachable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Analyze_EmptyRules_ReturnsError()
    {
        // Act
        var warnings = RuleConflictAnalyzer.Analyze(new List<AdvancedOrganizationRule>());

        // Assert
        Assert.Contains(warnings, w => w.Severity == RuleConflictSeverity.Error);
    }

    [Fact]
    public void Analyze_RuleWithNoConditions_ReturnsError()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Empty Rule",
                Priority = 10,
                IsEnabled = true,
                CategoryName = "Test",
                DestinationFolderName = "Test"
            }
        };

        // Act
        var warnings = RuleConflictAnalyzer.Analyze(rules);

        // Assert
        Assert.Contains(warnings, w =>
            w.RuleId == "r1" && w.Severity == RuleConflictSeverity.Error &&
            w.Issue.Contains("no matching conditions", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Analyze_DuplicatePriority_RulesCanCoexist()
    {
        // Arrange
        var rules = new List<AdvancedOrganizationRule>
        {
            new()
            {
                Id = "r1",
                Name = "Rule A",
                Priority = 10,
                IsEnabled = true,
                Extensions = [".jpg"],
                CategoryName = "Images",
                DestinationFolderName = "Images"
            },
            new()
            {
                Id = "r2",
                Name = "Rule B",
                Priority = 10,
                IsEnabled = true,
                Extensions = [".png"],
                CategoryName = "Images",
                DestinationFolderName = "Images"
            }
        };

        // Act
        var warnings = RuleConflictAnalyzer.Analyze(rules);

        // Assert - Same priority with different extensions should not produce shadow warnings
        Assert.DoesNotContain(warnings, w =>
            w.Severity == RuleConflictSeverity.Warning && w.Issue.Contains("unreachable"));
    }

    [Fact]
    public void FromCategoryRule_PreservesLegacyData()
    {
        // Arrange
        var legacy = new CategoryRule
        {
            Id = "legacy-1",
            CategoryName = "Documents",
            DestinationFolderName = "Documents",
            IsEnabled = true,
            IsFallbackOther = true,
            Extensions = [".pdf", ".doc"]
        };

        // Act
        var advanced = AdvancedOrganizationRule.FromCategoryRule(legacy, 50);

        // Assert
        Assert.Equal("legacy-1", advanced.Id);
        Assert.Equal("Documents", advanced.CategoryName);
        Assert.Equal("Documents", advanced.DestinationFolderName);
        Assert.True(advanced.IsFallbackRule);
        Assert.Equal(2, advanced.Extensions.Count);
    }

    [Fact]
    public void ToCategoryRule_RoundTripPreservesData()
    {
        // Arrange
        var advanced = new AdvancedOrganizationRule
        {
            Id = "rt-1",
            Name = "RoundTrip",
            Priority = 42,
            IsEnabled = true,
            IsFallbackRule = false,
            Extensions = [".xyz"],
            CategoryName = "Custom",
            DestinationFolderName = "CustomFolder",
            BadgeKey = "Custom"
        };

        // Act
        var category = advanced.ToCategoryRule();

        // Assert
        Assert.Equal("rt-1", category.Id);
        Assert.Equal("Custom", category.CategoryName);
        Assert.Equal("CustomFolder", category.DestinationFolderName);
        Assert.False(category.IsFallbackOther);
        Assert.Single(category.Extensions);
    }
}
