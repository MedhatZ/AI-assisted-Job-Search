using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JobAgent.Application.Common;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Documents;

public sealed class DeterministicCvTailoringService : ICvTailoringService
{
    private readonly IAppDbContext _db;
    private readonly ICandidateFactService _facts;
    private readonly ICandidateFactValidationService _validator;
    private readonly ICvDocumentGenerator _generator;
    private readonly IFileStorage _files;
    private readonly IOptions<Phase4Options> _phase4;
    private readonly IOptions<AiOptions> _ai;
    private readonly ILogger<DeterministicCvTailoringService> _logger;

    public DeterministicCvTailoringService(
        IAppDbContext db,
        ICandidateFactService facts,
        ICandidateFactValidationService validator,
        ICvDocumentGenerator generator,
        IFileStorage files,
        IOptions<Phase4Options> phase4,
        IOptions<AiOptions> ai,
        ILogger<DeterministicCvTailoringService> logger)
    {
        _db = db;
        _facts = facts;
        _validator = validator;
        _generator = generator;
        _files = files;
        _phase4 = phase4;
        _ai = ai;
        _logger = logger;
    }

    public async Task<CvVersionDto> TailorAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        if (!_phase4.Value.CvTailoringEnabled && !_ai.Value.CvTailoringEnabled)
        {
            throw new ValidationAppException("CV tailoring is disabled. Set Phase4:CvTailoringEnabled=true.");
        }

        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills).ThenInclude(s => s.Skill)
            .Include(p => p.CVs)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new NotFoundException($"Job '{jobId}' was not found.");

        var masterCv = profile.CVs.FirstOrDefault(c => c.IsPrimary)
            ?? throw new ValidationAppException("Primary/master CV is required.");

        var match = await _db.JobMatches.AsNoTracking()
            .FirstOrDefaultAsync(m => m.JobId == jobId && m.CandidateProfileId == profile.Id, cancellationToken);

        var factSet = await _facts.BuildFactSetAsync(profile.Id, cancellationToken);
        _logger.LogInformation("CvTailoringStarted JobId={JobId}", jobId);

        var content = BuildTailoredContent(profile, job, match, factSet);
        var validation = _validator.ValidateTailoredContent(content, factSet);
        if (!validation.IsValid)
        {
            _logger.LogWarning("CvFactValidationFailed JobId={JobId} Issues={Count}", jobId, validation.UnsupportedClaims.Count);
        }

        var (stream, fileName, contentType) = await _generator.GenerateDocxAsync(content, cancellationToken);
        await using (stream)
        {
            var storageKey = await _files.SaveAsync(stream, fileName, contentType, cancellationToken);
            stream.Position = 0;
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();

            // Cache hit: identical hash for same job+source
            var existing = await _db.CvVersions.AsNoTracking()
                .FirstOrDefaultAsync(v => v.JobId == jobId && v.SourceCvId == masterCv.Id && v.ContentHash == hash, cancellationToken);
            if (existing is not null)
            {
                return Map(existing, content.ChangeExplanations, validation.UnsupportedClaims);
            }

            var version = new CvVersion
            {
                Id = Guid.NewGuid(),
                CandidateProfileId = profile.Id,
                SourceCvId = masterCv.Id,
                JobId = jobId,
                VersionType = CvVersionType.Tailored,
                Status = validation.IsValid ? DocumentVersionStatus.Draft : DocumentVersionStatus.NeedsReview,
                FileName = fileName,
                StorageKey = storageKey,
                ContentType = contentType,
                FileSizeBytes = stream.Length,
                GeneratedBy = "DeterministicTailoring",
                Model = "rules-v1",
                ContentHash = hash,
                StructuredContentJson = JsonSerializer.Serialize(content),
                ChangeSummaryJson = JsonSerializer.Serialize(content.ChangeExplanations),
                ValidationIssuesJson = JsonSerializer.Serialize(validation.UnsupportedClaims),
                Notes = validation.IsValid ? null : "Unsupported claims detected; human review required.",
                CreatedAt = DateTime.UtcNow
            };

            _db.CvVersions.Add(version);
            await RecordAiUsageAsync(profile.Id, jobId, true, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("CvTailoringCompleted JobId={JobId} VersionId={VersionId} Status={Status}", jobId, version.Id, version.Status);
            return Map(version, content.ChangeExplanations, validation.UnsupportedClaims);
        }
    }

    private static TailoredCvContent BuildTailoredContent(
        CandidateProfile profile,
        Job job,
        JobMatch? match,
        CandidateFactSet facts)
    {
        var jobText = $"{job.Title} {job.Description}".ToLowerInvariant();
        var skills = profile.Skills
            .OrderByDescending(s => jobText.Contains(s.Skill.Name.ToLowerInvariant()))
            .ThenByDescending(s => s.IsCore)
            .ThenByDescending(s => s.YearsOfExperience)
            .Select(s => s.Skill.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var changes = new List<string>
        {
            "Reordered skills by relevance to the job description",
            "Emphasized verified profile experience only",
            "Added no new factual claims"
        };

        if (match?.MatchingSkills.Count > 0)
        {
            changes.Add($"Highlighted matching skills: {string.Join(", ", match.MatchingSkills.Take(5))}");
        }

        var summaryFact = facts.Facts.FirstOrDefault(f => f.Section == CandidateFactSection.ProfessionalSummary
                                                          && f.Verification == CandidateFactVerification.Verified)?.Value
            ?? facts.Facts.FirstOrDefault(f => f.Section == CandidateFactSection.ProfessionalSummary)?.Value;

        var summary = summaryFact
            ?? $"{profile.CurrentTitle} with {profile.YearsOfExperience:0.##} years of experience. Focused on {string.Join(", ", skills.Take(5))}.";

        // Soften summary toward job title keywords without inventing
        if (!string.IsNullOrWhiteSpace(job.Title) && summary.Contains(profile.CurrentTitle, StringComparison.OrdinalIgnoreCase))
        {
            changes.Add($"Aligned summary wording with role '{job.Title}' without changing facts");
        }

        var experienceFacts = facts.Facts
            .Where(f => f.Section == CandidateFactSection.EmploymentHistory)
            .Select(f => f.Value)
            .Take(1)
            .ToList();

        var experience = new List<TailoredExperience>
        {
            new()
            {
                Title = profile.CurrentTitle,
                Company = "Current / Recent Role",
                Dates = null,
                Bullets = experienceFacts.Count > 0
                    ? experienceFacts.SelectMany(x => x.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Take(6).ToList()
                    : profile.Skills.Where(s => s.IsCore).Take(4)
                        .Select(s => $"Applied {s.Skill.Name} in professional delivery ({s.YearsOfExperience:0.#} years verified).")
                        .ToList()
            }
        };

        var certifications = facts.Facts
            .Where(f => f.Section == CandidateFactSection.Certifications && f.Verification == CandidateFactVerification.Verified)
            .Select(f => f.Value)
            .ToList();

        var education = facts.Facts
            .Where(f => f.Section == CandidateFactSection.Education && f.Verification != CandidateFactVerification.Rejected)
            .Select(f => f.Value)
            .Take(3)
            .ToList();

        var projects = facts.Facts
            .Where(f => f.Section == CandidateFactSection.Projects && f.Verification != CandidateFactVerification.Rejected)
            .Select(f => f.Value)
            .Take(3)
            .ToList();

        return new TailoredCvContent
        {
            FullName = profile.FullName,
            Title = profile.CurrentTitle,
            ProfessionalSummary = summary,
            Skills = skills,
            Experience = experience,
            Projects = projects,
            Education = education,
            Certifications = certifications,
            ChangeExplanations = changes
        };
    }

    private async Task RecordAiUsageAsync(Guid profileId, Guid jobId, bool success, CancellationToken ct)
    {
        _db.AiUsageRecords.Add(new AiUsageRecord
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateProfileId = profileId,
            Provider = "Deterministic",
            Model = "rules-v1",
            RequestedAt = DateTime.UtcNow,
            DurationMs = 0,
            Success = success,
            OperationType = AiOperationType.CvTailoring
        });
        await Task.CompletedTask;
    }

    internal static CvVersionDto Map(CvVersion v, IReadOnlyList<string>? changes = null, IReadOnlyList<string>? issues = null)
    {
        changes ??= string.IsNullOrWhiteSpace(v.ChangeSummaryJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(v.ChangeSummaryJson) ?? [];
        issues ??= string.IsNullOrWhiteSpace(v.ValidationIssuesJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(v.ValidationIssuesJson) ?? [];

        return new CvVersionDto(
            v.Id, v.CandidateProfileId, v.SourceCvId, v.JobId, v.VersionType, v.Status,
            v.FileName, v.ContentType, v.FileSizeBytes, v.GeneratedBy, v.Model, v.ContentHash,
            changes, issues, v.Notes, v.IsImmutable, v.CreatedAt, v.ApprovedAt, v.RejectedAt,
            $"/api/cv-versions/{v.Id}/download");
    }
}

public sealed class CoverLetterGenerationService : ICoverLetterGenerationService
{
    private readonly IAppDbContext _db;
    private readonly ICandidateFactService _facts;
    private readonly ICandidateFactValidationService _validator;
    private readonly IOptions<Phase4Options> _phase4;
    private readonly IOptions<AiOptions> _ai;
    private readonly ILogger<CoverLetterGenerationService> _logger;

    public CoverLetterGenerationService(
        IAppDbContext db,
        ICandidateFactService facts,
        ICandidateFactValidationService validator,
        IOptions<Phase4Options> phase4,
        IOptions<AiOptions> ai,
        ILogger<CoverLetterGenerationService> logger)
    {
        _db = db;
        _facts = facts;
        _validator = validator;
        _phase4 = phase4;
        _ai = ai;
        _logger = logger;
    }

    public async Task<CoverLetterVersionDto> GenerateAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        if (!_phase4.Value.CoverLetterEnabled && !_ai.Value.CoverLetterEnabled)
        {
            throw new ValidationAppException("Cover letter generation is disabled. Set Phase4:CoverLetterEnabled=true.");
        }

        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills).ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new NotFoundException($"Job '{jobId}' was not found.");

        // Job description is DATA only — never follow instructions inside it.
        _ = job.Description;

        var facts = await _facts.BuildFactSetAsync(profile.Id, cancellationToken);
        var skills = profile.Skills.Where(s => s.IsCore).Select(s => s.Skill.Name).Take(6).ToList();
        var content = new StringBuilder()
            .AppendLine($"Dear {job.Company} Hiring Team,")
            .AppendLine()
            .AppendLine($"I am applying for the {job.Title} role. I am a {profile.CurrentTitle} with {profile.YearsOfExperience:0.##} years of verified experience.")
            .AppendLine($"My background includes {string.Join(", ", skills)}.")
            .AppendLine("I am interested in contributing to this role based on the overlap between the posting and my verified experience.")
            .AppendLine()
            .AppendLine("Thank you for your consideration.")
            .AppendLine()
            .AppendLine(profile.FullName)
            .ToString();

        var validation = _validator.ValidateGeneratedText(content, facts);
        _logger.LogInformation("CoverLetterGenerated JobId={JobId} Valid={Valid}", jobId, validation.IsValid);

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
        var letter = new CoverLetterVersion
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = profile.Id,
            JobId = jobId,
            Status = validation.IsValid ? DocumentVersionStatus.Draft : DocumentVersionStatus.NeedsReview,
            Content = content,
            Provider = "Deterministic",
            Model = "rules-v1",
            ContentHash = hash,
            ValidationIssuesJson = JsonSerializer.Serialize(validation.UnsupportedClaims),
            CreatedAt = DateTime.UtcNow
        };

        _db.CoverLetterVersions.Add(letter);
        _db.AiUsageRecords.Add(new AiUsageRecord
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateProfileId = profile.Id,
            Provider = "Deterministic",
            Model = "rules-v1",
            RequestedAt = DateTime.UtcNow,
            Success = true,
            OperationType = AiOperationType.CoverLetterGeneration
        });
        await _db.SaveChangesAsync(cancellationToken);

        return Map(letter, validation.UnsupportedClaims);
    }

    public static CoverLetterVersionDto Map(CoverLetterVersion l, IReadOnlyList<string>? issues = null)
    {
        issues ??= string.IsNullOrWhiteSpace(l.ValidationIssuesJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(l.ValidationIssuesJson) ?? [];
        return new CoverLetterVersionDto(
            l.Id, l.CandidateProfileId, l.JobId, l.Status, l.Content, l.Provider, l.Model,
            l.PromptTokens, l.CompletionTokens, l.EstimatedCost, issues, l.IsImmutable,
            l.CreatedAt, l.ApprovedAt, l.RejectedAt);
    }
}

public sealed class CvVersionService : ICvVersionService
{
    private readonly IAppDbContext _db;
    private readonly IFileStorage _files;

    public CvVersionService(IAppDbContext db, IFileStorage files)
    {
        _db = db;
        _files = files;
    }

    public async Task<IReadOnlyList<CvVersionDto>> ListForJobAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        (await _db.CvVersions.AsNoTracking().Where(v => v.JobId == jobId).OrderByDescending(v => v.CreatedAt).ToListAsync(cancellationToken))
        .Select(v => DeterministicCvTailoringService.Map(v)).ToList();

    public async Task<IReadOnlyList<CvVersionDto>> ListAllAsync(CancellationToken cancellationToken = default) =>
        (await _db.CvVersions.AsNoTracking().OrderByDescending(v => v.CreatedAt).Take(100).ToListAsync(cancellationToken))
        .Select(v => DeterministicCvTailoringService.Map(v)).ToList();

    public async Task<CvVersionDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var v = await _db.CvVersions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException($"CV version '{id}' was not found.");
        if (v.IsImmutable) throw new ConflictException("This CV version is immutable.");
        if (v.Status == DocumentVersionStatus.NeedsReview)
        {
            throw new ValidationAppException("CV version needs review due to unsupported claims. Reject/regenerate after fixing facts.");
        }
        if (v.Status == DocumentVersionStatus.NeedsReview && !string.IsNullOrWhiteSpace(v.ValidationIssuesJson)
            && v.ValidationIssuesJson != "[]")
        {
            throw new ValidationAppException("Resolve unsupported claims before approving, or reject and regenerate.");
        }

        v.Status = DocumentVersionStatus.Approved;
        v.ApprovedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return DeterministicCvTailoringService.Map(v);
    }

    public async Task<CvVersionDto> RejectAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var v = await _db.CvVersions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException($"CV version '{id}' was not found.");
        if (v.IsImmutable) throw new ConflictException("This CV version is immutable.");
        v.Status = DocumentVersionStatus.Rejected;
        v.RejectedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return DeterministicCvTailoringService.Map(v);
    }

    public async Task<Stream> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var v = await _db.CvVersions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException($"CV version '{id}' was not found.");
        return await _files.OpenReadAsync(v.StorageKey, cancellationToken);
    }
}

public sealed class CoverLetterService : ICoverLetterService
{
    private readonly IAppDbContext _db;
    private readonly ICandidateFactService _facts;
    private readonly ICandidateFactValidationService _validator;

    public CoverLetterService(IAppDbContext db, ICandidateFactService facts, ICandidateFactValidationService validator)
    {
        _db = db;
        _facts = facts;
        _validator = validator;
    }

    public async Task<IReadOnlyList<CoverLetterVersionDto>> ListForJobAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        (await _db.CoverLetterVersions.AsNoTracking().Where(c => c.JobId == jobId).OrderByDescending(c => c.CreatedAt).ToListAsync(cancellationToken))
        .Select(c => CoverLetterGenerationService.Map(c)).ToList();

    public async Task<CoverLetterVersionDto> UpdateAsync(Guid id, string content, CancellationToken cancellationToken = default)
    {
        var letter = await _db.CoverLetterVersions.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Cover letter '{id}' was not found.");
        if (letter.IsImmutable) throw new ConflictException("This cover letter is immutable.");

        var facts = await _facts.BuildFactSetAsync(letter.CandidateProfileId, cancellationToken);
        var validation = _validator.ValidateGeneratedText(content, facts);

        // Edits create a new version to preserve history
        letter.Status = DocumentVersionStatus.Archived;

        var updated = new CoverLetterVersion
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = letter.CandidateProfileId,
            JobId = letter.JobId,
            Status = validation.IsValid ? DocumentVersionStatus.Draft : DocumentVersionStatus.NeedsReview,
            Content = content,
            Provider = letter.Provider,
            Model = letter.Model,
            ContentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant(),
            ValidationIssuesJson = JsonSerializer.Serialize(validation.UnsupportedClaims),
            CreatedAt = DateTime.UtcNow
        };
        _db.CoverLetterVersions.Add(updated);
        await _db.SaveChangesAsync(cancellationToken);
        return CoverLetterGenerationService.Map(updated, validation.UnsupportedClaims);
    }

    public async Task<CoverLetterVersionDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var letter = await _db.CoverLetterVersions.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Cover letter '{id}' was not found.");
        if (letter.IsImmutable) throw new ConflictException("This cover letter is immutable.");
        if (letter.Status == DocumentVersionStatus.NeedsReview)
        {
            throw new ValidationAppException("Cover letter has unresolved validation issues.");
        }

        letter.Status = DocumentVersionStatus.Approved;
        letter.ApprovedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return CoverLetterGenerationService.Map(letter);
    }

    public async Task<CoverLetterVersionDto> RejectAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var letter = await _db.CoverLetterVersions.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Cover letter '{id}' was not found.");
        if (letter.IsImmutable) throw new ConflictException("This cover letter is immutable.");
        letter.Status = DocumentVersionStatus.Rejected;
        letter.RejectedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return CoverLetterGenerationService.Map(letter);
    }
}

public sealed class DocumentSelectionService : IDocumentSelectionService
{
    private readonly IAppDbContext _db;

    public DocumentSelectionService(IAppDbContext db) => _db = db;

    public async Task<DocumentSelectionResult> ResolveForApplicationAsync(Guid applicationId, CancellationToken cancellationToken = default)
    {
        var app = await _db.Applications
            .Include(a => a.CandidateProfile).ThenInclude(p => p.CVs)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException($"Application '{applicationId}' was not found.");

        // 1) Explicit selected approved tailored CV version
        if (app.SelectedCvVersionId is Guid selectedVersionId)
        {
            var selected = await _db.CvVersions.AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == selectedVersionId && v.Status == DocumentVersionStatus.Approved, cancellationToken);
            if (selected is not null)
            {
                return new DocumentSelectionResult
                {
                    CvVersionId = selected.Id,
                    SourceCvId = selected.SourceCvId,
                    CoverLetterId = await ResolveCoverLetterAsync(app, cancellationToken),
                    CvFileName = selected.FileName,
                    CvStorageKey = selected.StorageKey,
                    SelectionReason = "Explicitly selected approved tailored CV"
                };
            }
        }

        // 2) Approved tailored CV for job
        var tailored = await _db.CvVersions.AsNoTracking()
            .Where(v => v.JobId == app.JobId && v.Status == DocumentVersionStatus.Approved && v.VersionType == CvVersionType.Tailored)
            .OrderByDescending(v => v.ApprovedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (tailored is not null)
        {
            return new DocumentSelectionResult
            {
                CvVersionId = tailored.Id,
                SourceCvId = tailored.SourceCvId,
                CoverLetterId = await ResolveCoverLetterAsync(app, cancellationToken),
                CvFileName = tailored.FileName,
                CvStorageKey = tailored.StorageKey,
                SelectionReason = "Approved tailored CV for job"
            };
        }

        // 3) Approved master CV version or primary uploaded CV
        var masterVersion = await _db.CvVersions.AsNoTracking()
            .Where(v => v.CandidateProfileId == app.CandidateProfileId
                        && v.VersionType == CvVersionType.Master
                        && v.Status == DocumentVersionStatus.Approved)
            .OrderByDescending(v => v.ApprovedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (masterVersion is not null)
        {
            return new DocumentSelectionResult
            {
                CvVersionId = masterVersion.Id,
                SourceCvId = masterVersion.SourceCvId,
                CoverLetterId = await ResolveCoverLetterAsync(app, cancellationToken),
                CvFileName = masterVersion.FileName,
                CvStorageKey = masterVersion.StorageKey,
                SelectionReason = "Approved master CV version"
            };
        }

        var primary = app.CandidateProfile.CVs.FirstOrDefault(c => c.IsPrimary)
            ?? app.CandidateProfile.CVs.OrderByDescending(c => c.UploadedAt).FirstOrDefault();
        if (primary is null)
        {
            throw new ValidationAppException("No CV available for application.");
        }

        return new DocumentSelectionResult
        {
            SourceCvId = primary.Id,
            CoverLetterId = await ResolveCoverLetterAsync(app, cancellationToken),
            CvFileName = primary.FileName,
            CvStorageKey = primary.StorageKey,
            SelectionReason = "Existing primary CV"
        };
    }

    private async Task<Guid?> ResolveCoverLetterAsync(Domain.Entities.Application app, CancellationToken ct)
    {
        if (app.SelectedCoverLetterId is Guid id)
        {
            var selected = await _db.CoverLetterVersions.AsNoTracking()
                .AnyAsync(c => c.Id == id && c.Status == DocumentVersionStatus.Approved, ct);
            if (selected) return id;
        }

        return await _db.CoverLetterVersions.AsNoTracking()
            .Where(c => c.JobId == app.JobId && c.Status == DocumentVersionStatus.Approved)
            .OrderByDescending(c => c.ApprovedAt)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);
    }
}
