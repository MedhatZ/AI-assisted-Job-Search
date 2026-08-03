using FluentAssertions;
using JobAgent.Application.Matching;

namespace JobAgent.Tests.Matching;

public class TechnologyNormalizerTests
{
    [Theory]
    [InlineData("ASP.NET Core", "aspnetcore")]
    [InlineData(".NET Core", "dotnet")]
    [InlineData("dotnet", "dotnet")]
    [InlineData("C#", "csharp")]
    [InlineData("SQL Server", "sqlserver")]
    [InlineData("React.js", "react")]
    public void Normalize_MapsAliases(string input, string expected)
    {
        TechnologyNormalizer.Normalize(input).Should().Be(expected);
    }

    [Fact]
    public void TextContainsSkill_DetectsDotNetAliases()
    {
        var text = "Experience with ASP.NET Core and Entity Framework Core is required.";
        TechnologyNormalizer.TextContainsSkill(text, ".NET Core").Should().BeTrue();
        TechnologyNormalizer.TextContainsSkill(text, "aspnet").Should().BeTrue();
        TechnologyNormalizer.TextContainsSkill(text, "EF Core").Should().BeTrue();
    }
}
