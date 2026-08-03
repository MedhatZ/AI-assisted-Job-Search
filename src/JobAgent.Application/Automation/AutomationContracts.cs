using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Automation;

public sealed record MappedApplicationField(
    string Key,
    string Label,
    string? Value,
    bool Required,
    bool IsKnown);

public sealed record VerifiedAnswerSnapshot(
    Guid? AnswerId,
    string Question,
    string NormalizedQuestion,
    string Answer,
    AnswerCategory Category,
    double Confidence);

public sealed record ManualOverrideSnapshot(
    string Question,
    string Answer);

public sealed class ApplicationContext
{
    public required Guid ApplicationId { get; init; }
    public required Job Job { get; init; }
    public required CandidateProfile CandidateProfile { get; init; }
    public required CV PrimaryCv { get; init; }
    public required string CvLocalPath { get; init; }
    public required IReadOnlyList<VerifiedAnswerSnapshot> VerifiedAnswers { get; init; }
    public required IReadOnlyList<ManualOverrideSnapshot> ExistingManualOverrides { get; init; }
    public required IReadOnlyDictionary<string, string> MappedFields { get; init; }
    public required bool DryRun { get; init; }
    public required bool AutoSubmitAllowed { get; init; }
    public required string ApplicationUrl { get; init; }
    public string? ProviderName { get; init; }
}

public sealed record ApplicationAutomationRequest(
    ApplicationContext Context,
    string? ProviderHint = null,
    bool AllowSubmit = false);

public enum ApplicationAutomationOutcome
{
    ReadyForSubmit,
    NeedsReview,
    Applied,
    Failed,
    AlreadyApplied,
    NeedsManualAction,
    Cancelled
}

public sealed record ApplicationAutomationStepResult(
    string Action,
    string? FieldName,
    AutomationStepResult Result,
    string? Message,
    long DurationMs);

public sealed class ApplicationAutomationResult
{
    public ApplicationAutomationOutcome Outcome { get; init; }
    public string Provider { get; init; } = string.Empty;
    public string? FailureCode { get; init; }
    public string? FailureMessage { get; init; }
    public string? FinalUrl { get; init; }
    public string? ScreenshotStorageKey { get; init; }
    public IReadOnlyList<ApplicationAutomationStepResult> Steps { get; init; } = [];
    public IReadOnlyList<PendingReviewIssue> ReviewIssues { get; init; } = [];
    public IReadOnlyDictionary<string, string> FilledFields { get; init; } = new Dictionary<string, string>();
    public string? ExternalConfirmationReference { get; init; }
}

public sealed record PendingReviewIssue(
    string QuestionText,
    string NormalizedQuestion,
    string? FieldType,
    string? SuggestedAnswer,
    double? MatchConfidence,
    ApplicationReviewReason Reason);

public sealed class ApplicationProviderResult
{
    public ApplicationAutomationOutcome Outcome { get; init; }
    public string? FailureCode { get; init; }
    public string? FailureMessage { get; init; }
    public string? FinalUrl { get; init; }
    public byte[]? ScreenshotBytes { get; init; }
    public IReadOnlyList<ApplicationAutomationStepResult> Steps { get; init; } = [];
    public IReadOnlyList<PendingReviewIssue> ReviewIssues { get; init; } = [];
    public IReadOnlyDictionary<string, string> FilledFields { get; init; } = new Dictionary<string, string>();
    public string? ExternalConfirmationReference { get; init; }
    public bool ReachedSubmitStep { get; init; }
}

public interface IBrowserPage
{
    Task GotoAsync(string url, CancellationToken cancellationToken = default);
    Task<string> UrlAsync();
    Task<string> TitleAsync();
    Task<string> ContentAsync();
    Task FillAsync(string selector, string value, CancellationToken cancellationToken = default);
    Task SelectOptionAsync(string selector, string value, CancellationToken cancellationToken = default);
    Task CheckAsync(string selector, CancellationToken cancellationToken = default);
    Task ClickAsync(string selector, CancellationToken cancellationToken = default);
    Task SetInputFilesAsync(string selector, string filePath, CancellationToken cancellationToken = default);
    Task WaitForSelectorAsync(string selector, CancellationToken cancellationToken = default);
    Task<bool> IsVisibleAsync(string selector);
    Task<int> CountAsync(string selector);
    Task<string?> GetAttributeAsync(string selector, string name);
    Task<string?> InnerTextAsync(string selector);
    Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DetectedFormField>> DetectFieldsAsync(CancellationToken cancellationToken = default);
}

public sealed record DetectedFormField(
    string Selector,
    string? Name,
    string? Label,
    string? Type,
    string? Role,
    bool Required,
    bool IsFileUpload);

public interface IApplicationAutomationEngine
{
    Task<ApplicationAutomationResult> ExecuteAsync(
        ApplicationAutomationRequest request,
        CancellationToken cancellationToken = default);
}

public interface IApplicationProvider
{
    string Name { get; }
    bool SupportsAutoSubmit { get; }
    bool CanHandle(Uri applicationUrl);
    Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default);
}

public interface IApplicationProviderResolver
{
    IApplicationProvider Resolve(Uri applicationUrl);
    IReadOnlyList<ApplicationProviderInfo> ListProviders();
}

public sealed record ApplicationProviderInfo(
    string Name,
    bool Enabled,
    bool AutoSubmitAllowed,
    IReadOnlyList<string> UrlHints);

public interface IApplicationFieldMapper
{
    Task<IReadOnlyDictionary<string, MappedApplicationField>> MapAsync(
        CandidateProfile profile,
        IReadOnlyList<VerifiedAnswerSnapshot> verifiedAnswers,
        CancellationToken cancellationToken = default);
}

public sealed class ApplicationValidationResult
{
    public bool IsValid { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public interface IApplicationValidationService
{
    Task<ApplicationValidationResult> ValidateBeforeSubmitAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    Task<ApplicationValidationResult> ValidateBeforeRunAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);
}
