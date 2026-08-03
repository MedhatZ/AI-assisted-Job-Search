using System.Text.RegularExpressions;
using JobAgent.Application.Answers;
using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Services;

public sealed class AnswerBankService : IAnswerBankService
{
    private readonly IAppDbContext _db;
    private readonly IApplicationAnswerMatcher _matcher;

    public AnswerBankService(IAppDbContext db, IApplicationAnswerMatcher matcher)
    {
        _db = db;
        _matcher = matcher;
    }

    public async Task<IReadOnlyList<ApplicationAnswerDto>> ListAsync(
        string? search,
        AnswerCategory? category,
        CancellationToken cancellationToken = default)
    {
        var query = _db.ApplicationAnswers.AsNoTracking().AsQueryable();
        if (category.HasValue)
        {
            query = query.Where(a => a.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                a.Question.ToLower().Contains(term) ||
                a.Answer.ToLower().Contains(term) ||
                a.NormalizedQuestion.Contains(term));
        }

        return await query
            .OrderByDescending(a => a.IsVerified)
            .ThenBy(a => a.Category)
            .ThenBy(a => a.Question)
            .Select(a => new ApplicationAnswerDto(a.Id, a.Question, a.Answer, a.Category, a.IsVerified, a.CreatedAt, a.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<ApplicationAnswerDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var a = await _db.ApplicationAnswers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return a is null
            ? null
            : new ApplicationAnswerDto(a.Id, a.Question, a.Answer, a.Category, a.IsVerified, a.CreatedAt, a.UpdatedAt);
    }

    public async Task<ApplicationAnswerDto> CreateAsync(
        UpsertApplicationAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var entity = new ApplicationAnswer
        {
            Id = Guid.NewGuid(),
            Question = request.Question.Trim(),
            NormalizedQuestion = QuestionNormalizer.Normalize(request.Question),
            Answer = request.Answer.Trim(),
            Category = request.Category,
            IsVerified = request.IsVerified,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.ApplicationAnswers.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return new ApplicationAnswerDto(entity.Id, entity.Question, entity.Answer, entity.Category, entity.IsVerified, entity.CreatedAt, entity.UpdatedAt);
    }

    public async Task<ApplicationAnswerDto> UpdateAsync(
        Guid id,
        UpsertApplicationAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await _db.ApplicationAnswers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Answer '{id}' was not found.");

        entity.Question = request.Question.Trim();
        entity.NormalizedQuestion = QuestionNormalizer.Normalize(request.Question);
        entity.Answer = request.Answer.Trim();
        entity.Category = request.Category;
        entity.IsVerified = request.IsVerified;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return new ApplicationAnswerDto(entity.Id, entity.Question, entity.Answer, entity.Category, entity.IsVerified, entity.CreatedAt, entity.UpdatedAt);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.ApplicationAnswers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Answer '{id}' was not found.");
        _db.ApplicationAnswers.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<MatchAnswerResponse> MatchAsync(MatchAnswerRequest request, CancellationToken cancellationToken = default)
    {
        var match = await _matcher.MatchAsync(request.Question, cancellationToken);
        return new MatchAnswerResponse(
            match.AnswerId,
            match.Question,
            match.Answer,
            match.Category,
            match.Confidence,
            match.NeedsReview,
            match.Status);
    }
}

public static class QuestionNormalizer
{
    private static readonly Regex Possessive = new(@"[''`]", RegexOptions.Compiled);
    private static readonly Regex NonAlpha = new(@"[^a-z0-9\s]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "is", "are", "was", "were", "what", "whats", "your", "you", "do", "did",
        "have", "has", "how", "when", "can", "to", "of", "for", "in", "on", "at", "be", "my", "me",
        "looking", "are"
    };

    public static string Normalize(string question)
    {
        var cleaned = Possessive.Replace(question.Trim().ToLowerInvariant(), string.Empty);
        cleaned = NonAlpha.Replace(cleaned, " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        return cleaned;
    }

    public static HashSet<string> Tokens(string question)
    {
        return Normalize(question)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length > 1 && !StopWords.Contains(t))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}

public sealed class FuzzyApplicationAnswerMatcher : IApplicationAnswerMatcher
{
    private readonly IAppDbContext _db;
    private readonly AnswerMatchingOptions _options;

    private static readonly Dictionary<string, string[]> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["salary"] = ["compensation", "pay", "wage", "expected", "expectation", "earn", "earning"],
        ["notice"] = ["availability", "start", "join", "notice", "period", "soon", "available"],
        ["team"] = ["led", "lead", "leadership", "managed", "management", "supervise"],
        ["remote"] = ["wfh", "workfromhome", "hybrid", "onsite", "location"],
        ["authorization"] = ["visa", "permit", "work", "eligible", "eligibility"]
    };

    public FuzzyApplicationAnswerMatcher(IAppDbContext db, IOptions<AnswerMatchingOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<AnswerMatchResult> MatchAsync(string question, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return NeedsReviewResult(0);
        }

        var answers = await _db.ApplicationAnswers.AsNoTracking().ToListAsync(cancellationToken);
        if (answers.Count == 0)
        {
            return NeedsReviewResult(0);
        }

        var queryTokens = QuestionNormalizer.Tokens(question);
        var queryNorm = QuestionNormalizer.Normalize(question);

        ApplicationAnswer? best = null;
        double bestScore = 0;

        foreach (var answer in answers)
        {
            var score = Score(queryNorm, queryTokens, answer);
            if (score > bestScore)
            {
                bestScore = score;
                best = answer;
            }
        }

        if (best is null || bestScore < _options.MinimumConfidence)
        {
            return NeedsReviewResult(bestScore);
        }

        return new AnswerMatchResult
        {
            AnswerId = best.Id,
            Question = best.Question,
            Answer = best.Answer,
            Category = best.Category,
            Confidence = Math.Round(bestScore, 3),
            NeedsReview = false,
            Status = "Matched"
        };
    }

    private static double Score(string queryNorm, HashSet<string> queryTokens, ApplicationAnswer answer)
    {
        if (queryNorm == answer.NormalizedQuestion)
        {
            return 1.0;
        }

        if (queryNorm.Contains(answer.NormalizedQuestion) || answer.NormalizedQuestion.Contains(queryNorm))
        {
            return 0.9;
        }

        var answerTokens = QuestionNormalizer.Tokens(answer.Question);
        if (queryTokens.Count == 0 || answerTokens.Count == 0)
        {
            return 0;
        }

        var overlap = queryTokens.Intersect(answerTokens, StringComparer.OrdinalIgnoreCase).Count();
        var union = queryTokens.Union(answerTokens, StringComparer.OrdinalIgnoreCase).Count();
        var jaccard = union == 0 ? 0 : (double)overlap / union;

        var synonymBonus = 0.0;
        foreach (var (key, values) in Synonyms)
        {
            var group = new HashSet<string>(values, StringComparer.OrdinalIgnoreCase) { key };
            var qHas = queryTokens.Any(group.Contains);
            var aHas = answerTokens.Any(group.Contains);
            if (qHas && aHas)
            {
                synonymBonus += 0.6;
            }
        }

        return Math.Clamp(Math.Max(jaccard, synonymBonus) + Math.Min(jaccard, synonymBonus) * 0.2, 0, 1);
    }

    private static AnswerMatchResult NeedsReviewResult(double confidence) =>
        new()
        {
            Confidence = Math.Round(confidence, 3),
            NeedsReview = true,
            Status = "NeedsReview"
        };
}
