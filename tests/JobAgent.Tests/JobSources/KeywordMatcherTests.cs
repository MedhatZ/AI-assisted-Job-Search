using FluentAssertions;
using JobAgent.Application.Common;
using Xunit;

namespace JobAgent.Tests.JobSources;

public class KeywordMatcherTests
{
    [Theory]
    [InlineData("iOS Developer")]
    [InlineData("Senior iOS Engineer (m/f/d)")]
    [InlineData("We build for ios and android")]
    [InlineData("Experience with IOS.")]
    public void IosKeyword_MatchesRealIosMentions(string text) =>
        KeywordMatcher.ContainsKeyword(text, "iOS").Should().BeTrue();

    [Theory]
    [InlineData("previous experience")]
    [InlineData("ambitious engineer")]
    [InlineData("obvious solution")]
    [InlineData("various serious curious studios")]
    [InlineData("We are looking for an ambitious, curious developer with previous experience")]
    public void IosKeyword_DoesNotMatchSubstrings(string text) =>
        KeywordMatcher.ContainsKeyword(text, "iOS").Should().BeFalse();

    [Fact]
    public void CSharpKeyword_MatchesDespiteTrailingHash()
    {
        KeywordMatcher.ContainsKeyword("Strong C# background", "C#").Should().BeTrue();
        KeywordMatcher.ContainsKeyword("Strong C background", "C#").Should().BeFalse();
    }

    [Fact]
    public void DotNetKeyword_MatchesInsideAspNet()
    {
        // The leading '.' is not a word character, so ".NET" must still match "ASP.NET Core".
        KeywordMatcher.ContainsKeyword("ASP.NET Core developer", ".NET").Should().BeTrue();
        KeywordMatcher.ContainsKeyword("dotnetwork engineer", ".NET").Should().BeFalse();
    }

    [Fact]
    public void MultiWordKeyword_RespectsBoundaries()
    {
        KeywordMatcher.ContainsKeyword("Ruby on Rails shop", "Ruby on Rails").Should().BeTrue();
        KeywordMatcher.ContainsKeyword("Ruby on Railsystem", "Ruby on Rails").Should().BeFalse();
    }

    [Fact]
    public void PhpKeyword_DoesNotMatchInsideOtherWords()
    {
        KeywordMatcher.ContainsKeyword("PHP developer", "php").Should().BeTrue();
        KeywordMatcher.ContainsKeyword("phpstorm-like tooling", "php").Should().BeFalse();
    }

    [Fact]
    public void FindFirstKeyword_ReturnsTheMatchedTerm()
    {
        var keywords = new[] { "PHP", "iOS", "Laravel" };
        KeywordMatcher.FindFirstKeyword("Senior Laravel Developer", keywords).Should().Be("Laravel");
        KeywordMatcher.FindFirstKeyword("Ambitious previous obvious", keywords).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankInputs_NeverMatch(string? value)
    {
        KeywordMatcher.ContainsKeyword(value, "iOS").Should().BeFalse();
        KeywordMatcher.ContainsKeyword("iOS Developer", value).Should().BeFalse();
    }
}
