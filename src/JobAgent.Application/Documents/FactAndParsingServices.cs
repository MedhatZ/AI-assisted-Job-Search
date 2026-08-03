using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JobAgent.Application.Common;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Documents;

public sealed class CandidateFactValidationService : ICandidateFactValidationService
{
    private static readonly string[] ClaimMarkers =
    [
        "certified", "certification", "aws", "azure", "gcp", "kubernetes", "phd", "mba",
        "managed a team", "led a team of", "years of experience", "published", "patent"
    ];

    public FactValidationResult ValidateGeneratedText(string generatedText, CandidateFactSet facts)
    {
        var known = facts.GetKnownClaims()
            .Concat(facts.GetUsableClaims())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var knownBlob = string.Join('\n', known).ToLowerInvariant();
        var text = generatedText ?? string.Empty;
        var unsupported = new List<string>();

        // Strong hallucination patterns that must appear in verified facts to be allowed.
        string[] hardClaims =
        [
            "aws certification", "aws certified", "azure certification", "kubernetes certification",
            "has aws", "gcp certification", "phd", "mba", "patent", "published"
        ];
        foreach (var hard in hardClaims)
        {
            if (text.Contains(hard, StringComparison.OrdinalIgnoreCase)
                && !knownBlob.Contains(hard, StringComparison.OrdinalIgnoreCase)
                && !known.Any(k => k.Contains(hard, StringComparison.OrdinalIgnoreCase)
                                   || hard.Contains(k, StringComparison.OrdinalIgnoreCase) && k.Length >= 8))
            {
                unsupported.Add($"Unsupported claim: '{hard}'");
            }
        }

        foreach (var marker in ClaimMarkers)
        {
            if (!text.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (knownBlob.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var sentence = ExtractSentenceContaining(text, marker) ?? marker;
            if (!IsSupportedByFacts(sentence, known))
            {
                unsupported.Add(sentence.Trim());
            }
        }

        foreach (Match m in Regex.Matches(text, @"(?im)^\s*[-•*]?\s*(.+certif[^\n\r]+)"))
        {
            var claim = m.Groups[1].Value.Trim();
            if (!IsSupportedByFacts(claim, known))
            {
                unsupported.Add(claim);
            }
        }

        return new FactValidationResult
        {
            IsValid = unsupported.Count == 0,
            UnsupportedClaims = unsupported.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Warnings = []
        };
    }

    public FactValidationResult ValidateTailoredContent(TailoredCvContent content, CandidateFactSet facts)
    {
        var sb = new StringBuilder();
        sb.AppendLine(content.ProfessionalSummary);
        foreach (var s in content.Skills) sb.AppendLine(s);
        foreach (var e in content.Experience)
        {
            sb.AppendLine(e.Title);
            sb.AppendLine(e.Company);
            foreach (var b in e.Bullets) sb.AppendLine(b);
        }
        foreach (var p in content.Projects) sb.AppendLine(p);
        foreach (var c in content.Certifications) sb.AppendLine(c);
        return ValidateGeneratedText(sb.ToString(), facts);
    }

    private static string? ExtractSentenceContaining(string text, string marker)
    {
        var parts = Regex.Split(text, @"(?<=[\.!\?])\s+");
        return parts.FirstOrDefault(p => p.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSupportedByFacts(string claim, IReadOnlyList<string> known)
    {
        var claimNorm = claim.Trim().ToLowerInvariant();
        foreach (var fact in known)
        {
            var factNorm = fact.Trim().ToLowerInvariant();
            if (factNorm.Length >= 8 && (claimNorm.Contains(factNorm, StringComparison.Ordinal) || factNorm.Contains(claimNorm, StringComparison.Ordinal)))
            {
                return true;
            }

            var tokens = Regex.Split(claimNorm, @"[^a-z0-9\+\#\.]+")
                .Where(t => t.Length > 2)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var factTokens = Regex.Split(factNorm, @"[^a-z0-9\+\#\.]+")
                .Where(t => t.Length > 2)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (tokens.Count == 0 || factTokens.Count == 0)
            {
                continue;
            }

            var overlap = tokens.Intersect(factTokens, StringComparer.OrdinalIgnoreCase).Count();
            var required = Math.Max(2, Math.Min(4, tokens.Count));
            if (overlap >= required)
            {
                return true;
            }
        }

        return false;
    }
}

public sealed class CandidateFactService : ICandidateFactService
{
    private readonly IAppDbContext _db;

    public CandidateFactService(IAppDbContext db) => _db = db;

    public async Task<CandidateFactSet> BuildFactSetAsync(Guid candidateProfileId, CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills).ThenInclude(s => s.Skill)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == candidateProfileId, cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var facts = new List<CandidateFactItem>
        {
            new(null, CandidateFactSection.Identity, "Full Name", profile.FullName, CandidateFactProvenance.Profile, CandidateFactVerification.Verified),
            new(null, CandidateFactSection.Identity, "Current Title", profile.CurrentTitle, CandidateFactProvenance.Profile, CandidateFactVerification.Verified),
            new(null, CandidateFactSection.Identity, "Years of Experience", profile.YearsOfExperience.ToString("0.##"), CandidateFactProvenance.Profile, CandidateFactVerification.Verified)
        };

        foreach (var skill in profile.Skills)
        {
            facts.Add(new CandidateFactItem(
                null,
                CandidateFactSection.Skills,
                skill.IsCore ? "Core Skill" : "Skill",
                $"{skill.Skill.Name} ({skill.YearsOfExperience}y, {skill.ProficiencyLevel})",
                CandidateFactProvenance.Profile,
                CandidateFactVerification.Verified));
            facts.Add(new CandidateFactItem(
                null,
                CandidateFactSection.Technologies,
                "Technology",
                skill.Skill.Name,
                CandidateFactProvenance.Profile,
                CandidateFactVerification.Verified));
        }

        var answers = await _db.ApplicationAnswers.AsNoTracking()
            .Where(a => a.IsVerified)
            .ToListAsync(cancellationToken);
        foreach (var a in answers)
        {
            facts.Add(new CandidateFactItem(
                null,
                CandidateFactSection.Achievements,
                a.Question,
                a.Answer,
                CandidateFactProvenance.VerifiedAnswer,
                CandidateFactVerification.Verified));
        }

        var stored = await _db.CandidateFacts.AsNoTracking()
            .Where(f => f.CandidateProfileId == candidateProfileId
                        && f.Verification != CandidateFactVerification.Rejected)
            .ToListAsync(cancellationToken);
        foreach (var f in stored)
        {
            facts.Add(new CandidateFactItem(f.Id, f.Section, f.Label, f.Value, f.Provenance, f.Verification));
        }

        return new CandidateFactSet { CandidateProfileId = candidateProfileId, Facts = facts };
    }

    public async Task<IReadOnlyList<CandidateFactDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var profileId = await _db.CandidateProfiles.AsNoTracking()
            .OrderBy(p => p.CreatedAt).Select(p => p.Id).FirstOrDefaultAsync(cancellationToken);
        if (profileId == Guid.Empty) return [];

        return await _db.CandidateFacts.AsNoTracking()
            .Where(f => f.CandidateProfileId == profileId)
            .OrderBy(f => f.Section).ThenBy(f => f.Label)
            .Select(f => new CandidateFactDto(f.Id, f.Section, f.Label, f.Value, f.Provenance, f.Verification, f.Notes, f.CreatedAt, f.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<CandidateFactDto> UpdateVerificationAsync(
        Guid id,
        CandidateFactVerification verification,
        CancellationToken cancellationToken = default)
    {
        var fact = await _db.CandidateFacts.FirstOrDefaultAsync(f => f.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Fact '{id}' was not found.");
        fact.Verification = verification;
        fact.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return new CandidateFactDto(fact.Id, fact.Section, fact.Label, fact.Value, fact.Provenance, fact.Verification, fact.Notes, fact.CreatedAt, fact.UpdatedAt);
    }
}

public sealed class CvParsingService : ICvParsingService
{
    private readonly IAppDbContext _db;
    private readonly IFileStorage _files;
    private readonly ICvTextExtractor _extractor;
    private readonly IOptions<AiOptions> _ai;
    private readonly ILogger<CvParsingService> _logger;

    public CvParsingService(
        IAppDbContext db,
        IFileStorage files,
        ICvTextExtractor extractor,
        IOptions<AiOptions> ai,
        ILogger<CvParsingService> logger)
    {
        _db = db;
        _files = files;
        _extractor = extractor;
        _ai = ai;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CandidateFactDto>> ParseMasterCvAsync(Guid cvId, CancellationToken cancellationToken = default)
    {
        var cv = await _db.CVs.FirstOrDefaultAsync(c => c.Id == cvId, cancellationToken)
            ?? throw new NotFoundException($"CV '{cvId}' was not found.");

        _logger.LogInformation("CvParsingStarted CvId={CvId}", cvId);
        await using var stream = await _files.OpenReadAsync(cv.StorageKey, cancellationToken);
        var text = await _extractor.ExtractTextAsync(stream, cv.FileName, cv.ContentType, cancellationToken);

        var extracted = DeterministicExtract(text);
        var now = DateTime.UtcNow;

        // Replace previous extracted facts for this CV
        var old = await _db.CandidateFacts
            .Where(f => f.SourceCvId == cvId && f.Provenance == CandidateFactProvenance.MasterCv)
            .ToListAsync(cancellationToken);
        _db.CandidateFacts.RemoveRange(old);

        var created = new List<CandidateFact>();
        foreach (var (section, label, value) in extracted)
        {
            var fact = new CandidateFact
            {
                Id = Guid.NewGuid(),
                CandidateProfileId = cv.CandidateProfileId,
                SourceCvId = cvId,
                Section = section,
                Label = label,
                Value = value,
                Provenance = CandidateFactProvenance.MasterCv,
                Verification = CandidateFactVerification.NeedsReview,
                CreatedAt = now,
                UpdatedAt = now
            };
            created.Add(fact);
            _db.CandidateFacts.Add(fact);
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("CvParsingCompleted CvId={CvId} Facts={Count}", cvId, created.Count);

        return created.Select(f => new CandidateFactDto(
            f.Id, f.Section, f.Label, f.Value, f.Provenance, f.Verification, f.Notes, f.CreatedAt, f.UpdatedAt)).ToList();
    }

    private static List<(CandidateFactSection Section, string Label, string Value)> DeterministicExtract(string text)
    {
        var results = new List<(CandidateFactSection, string, string)>();
        if (string.IsNullOrWhiteSpace(text)) return results;

        var skillsSection = ExtractSection(text, "skills", "experience", "education", "projects", "certifications");
        if (!string.IsNullOrWhiteSpace(skillsSection))
        {
            foreach (var skill in SplitList(skillsSection))
            {
                results.Add((CandidateFactSection.Skills, "Skill", skill));
                results.Add((CandidateFactSection.Technologies, "Technology", skill));
            }
        }

        var summary = ExtractSection(text, "summary", "skills", "experience", "profile");
        if (!string.IsNullOrWhiteSpace(summary))
        {
            results.Add((CandidateFactSection.ProfessionalSummary, "Professional Summary", Truncate(summary, 1000)));
        }

        var experience = ExtractSection(text, "experience", "education", "projects", "skills");
        if (!string.IsNullOrWhiteSpace(experience))
        {
            results.Add((CandidateFactSection.EmploymentHistory, "Employment History", Truncate(experience, 4000)));
        }

        var education = ExtractSection(text, "education", "skills", "experience", "certifications");
        if (!string.IsNullOrWhiteSpace(education))
        {
            results.Add((CandidateFactSection.Education, "Education", Truncate(education, 1500)));
        }

        var certifications = ExtractSection(text, "certifications", "skills", "education", "projects");
        if (!string.IsNullOrWhiteSpace(certifications))
        {
            foreach (var c in SplitList(certifications))
            {
                results.Add((CandidateFactSection.Certifications, "Certification", c));
            }
        }

        var projects = ExtractSection(text, "projects", "education", "skills", "experience");
        if (!string.IsNullOrWhiteSpace(projects))
        {
            results.Add((CandidateFactSection.Projects, "Projects", Truncate(projects, 2000)));
        }

        return results;
    }

    private static string? ExtractSection(string text, string heading, params string[] nextHeadings)
    {
        var pattern = $@"(?is)(?:^|\n)\s*{Regex.Escape(heading)}\s*[:\n]+(.*?)(?=(?:^|\n)\s*(?:{string.Join('|', nextHeadings.Select(Regex.Escape))})\b|$)";
        var m = Regex.Match(text, pattern);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static IEnumerable<string> SplitList(string section) =>
        Regex.Split(section, @"[,;\n•\-\|]+")
            .Select(s => s.Trim())
            .Where(s => s.Length is >= 2 and <= 80)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(40);

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
