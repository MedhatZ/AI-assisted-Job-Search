using JobAgent.Domain.Enums;

namespace JobAgent.Application.Documents;

public sealed record CandidateFactDto(
    Guid Id,
    CandidateFactSection Section,
    string Label,
    string Value,
    CandidateFactProvenance Provenance,
    CandidateFactVerification Verification,
    string? Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed class CandidateFactSet
{
    public Guid CandidateProfileId { get; init; }
    public IReadOnlyList<CandidateFactItem> Facts { get; init; } = [];

    public IReadOnlyList<string> GetUsableClaims() =>
        Facts
            .Where(f => f.Verification == CandidateFactVerification.Verified)
            .Select(f => f.Value.Trim())
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public IReadOnlyList<string> GetKnownClaims() =>
        Facts
            .Where(f => f.Verification is CandidateFactVerification.Verified or CandidateFactVerification.Extracted)
            .Select(f => f.Value.Trim())
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}

public sealed record CandidateFactItem(
    Guid? Id,
    CandidateFactSection Section,
    string Label,
    string Value,
    CandidateFactProvenance Provenance,
    CandidateFactVerification Verification);

public sealed class TailoredCvContent
{
    public string FullName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProfessionalSummary { get; set; } = string.Empty;
    public List<string> Skills { get; set; } = [];
    public List<TailoredExperience> Experience { get; set; } = [];
    public List<string> Projects { get; set; } = [];
    public List<string> Education { get; set; } = [];
    public List<string> Certifications { get; set; } = [];
    public List<string> ChangeExplanations { get; set; } = [];
}

public sealed class TailoredExperience
{
    public string Title { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string? Dates { get; set; }
    public List<string> Bullets { get; set; } = [];
}

public sealed class FactValidationResult
{
    public bool IsValid { get; init; }
    public IReadOnlyList<string> UnsupportedClaims { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public interface ICvTextExtractor
{
    Task<string> ExtractTextAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default);
}

public interface ICvParsingService
{
    Task<IReadOnlyList<CandidateFactDto>> ParseMasterCvAsync(Guid cvId, CancellationToken cancellationToken = default);
}

public interface ICandidateFactService
{
    Task<CandidateFactSet> BuildFactSetAsync(Guid candidateProfileId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CandidateFactDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<CandidateFactDto> UpdateVerificationAsync(Guid id, CandidateFactVerification verification, CancellationToken cancellationToken = default);
}

public interface ICandidateFactValidationService
{
    FactValidationResult ValidateGeneratedText(string generatedText, CandidateFactSet facts);
    FactValidationResult ValidateTailoredContent(TailoredCvContent content, CandidateFactSet facts);
}

public interface ICvDocumentGenerator
{
    Task<(Stream Stream, string FileName, string ContentType)> GenerateDocxAsync(
        TailoredCvContent content,
        CancellationToken cancellationToken = default);
}

public interface ICvTailoringService
{
    Task<CvVersionDto> TailorAsync(Guid jobId, CancellationToken cancellationToken = default);
}

public interface ICoverLetterGenerationService
{
    Task<CoverLetterVersionDto> GenerateAsync(Guid jobId, CancellationToken cancellationToken = default);
}

public interface IDocumentSelectionService
{
    Task<DocumentSelectionResult> ResolveForApplicationAsync(Guid applicationId, CancellationToken cancellationToken = default);
}

public sealed class DocumentSelectionResult
{
    public Guid? CvVersionId { get; init; }
    public Guid? SourceCvId { get; init; }
    public Guid? CoverLetterId { get; init; }
    public string? CvFileName { get; init; }
    public string? CvStorageKey { get; init; }
    public string SelectionReason { get; init; } = string.Empty;
}

public sealed record CvVersionDto(
    Guid Id,
    Guid CandidateProfileId,
    Guid SourceCvId,
    Guid? JobId,
    CvVersionType VersionType,
    DocumentVersionStatus Status,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string? GeneratedBy,
    string? Model,
    string ContentHash,
    IReadOnlyList<string> ChangeExplanations,
    IReadOnlyList<string> ValidationIssues,
    string? Notes,
    bool IsImmutable,
    DateTime CreatedAt,
    DateTime? ApprovedAt,
    DateTime? RejectedAt,
    string? DownloadUrl);

public sealed record CoverLetterVersionDto(
    Guid Id,
    Guid CandidateProfileId,
    Guid JobId,
    DocumentVersionStatus Status,
    string Content,
    string? Provider,
    string? Model,
    int? PromptTokens,
    int? CompletionTokens,
    decimal? EstimatedCost,
    IReadOnlyList<string> ValidationIssues,
    bool IsImmutable,
    DateTime CreatedAt,
    DateTime? ApprovedAt,
    DateTime? RejectedAt);

public interface ICvVersionService
{
    Task<IReadOnlyList<CvVersionDto>> ListForJobAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CvVersionDto>> ListAllAsync(CancellationToken cancellationToken = default);
    Task<CvVersionDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CvVersionDto> RejectAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Stream> OpenAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface ICoverLetterService
{
    Task<IReadOnlyList<CoverLetterVersionDto>> ListForJobAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<CoverLetterVersionDto> UpdateAsync(Guid id, string content, CancellationToken cancellationToken = default);
    Task<CoverLetterVersionDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CoverLetterVersionDto> RejectAsync(Guid id, CancellationToken cancellationToken = default);
}
