using FluentAssertions;
using JobAgent.Application.Answers;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Answers;

public class AnswerMatchingTests
{
    [Fact]
    public void QuestionNormalizer_NormalizesText()
    {
        QuestionNormalizer.Normalize("What's your expected salary??")
            .Should().Be("whats your expected salary");
    }

    [Fact]
    public async Task Matcher_FindsSalarySynonym()
    {
        await using var db = CreateDb();
        db.ApplicationAnswers.Add(new ApplicationAnswer
        {
            Id = Guid.NewGuid(),
            Question = "What's your expected salary?",
            NormalizedQuestion = QuestionNormalizer.Normalize("What's your expected salary?"),
            Answer = "$2,600 per month",
            Category = AnswerCategory.Salary,
            IsVerified = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var sut = new FuzzyApplicationAnswerMatcher(db, Options.Create(new AnswerMatchingOptions { MinimumConfidence = 0.55 }));
        var result = await sut.MatchAsync("What compensation are you looking for?");

        result.NeedsReview.Should().BeFalse();
        result.Status.Should().Be("Matched");
        result.Answer.Should().Be("$2,600 per month");
        result.Confidence.Should().BeGreaterThanOrEqualTo(0.55);
    }

    [Fact]
    public async Task Matcher_UnknownQuestion_NeedsReview()
    {
        await using var db = CreateDb();
        db.ApplicationAnswers.Add(new ApplicationAnswer
        {
            Id = Guid.NewGuid(),
            Question = "What's your notice period?",
            NormalizedQuestion = QuestionNormalizer.Normalize("What's your notice period?"),
            Answer = "30 days",
            Category = AnswerCategory.Availability,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var sut = new FuzzyApplicationAnswerMatcher(db, Options.Create(new AnswerMatchingOptions { MinimumConfidence = 0.55 }));
        var result = await sut.MatchAsync("Do you play tennis professionally?");

        result.NeedsReview.Should().BeTrue();
        result.Status.Should().Be("NeedsReview");
        result.AnswerId.Should().BeNull();
    }

    [Fact]
    public async Task Matcher_NoticePeriodSynonym_MatchesJoinQuestion()
    {
        await using var db = CreateDb();
        db.ApplicationAnswers.Add(new ApplicationAnswer
        {
            Id = Guid.NewGuid(),
            Question = "What's your notice period?",
            NormalizedQuestion = QuestionNormalizer.Normalize("What's your notice period?"),
            Answer = "30 days",
            Category = AnswerCategory.Availability,
            IsVerified = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var sut = new FuzzyApplicationAnswerMatcher(db, Options.Create(new AnswerMatchingOptions { MinimumConfidence = 0.55 }));
        var result = await sut.MatchAsync("How soon can you join?");

        result.NeedsReview.Should().BeFalse();
        result.Answer.Should().Be("30 days");
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }
}
