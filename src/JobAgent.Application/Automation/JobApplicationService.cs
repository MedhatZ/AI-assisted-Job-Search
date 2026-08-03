using System.Text.Json;
using JobAgent.Application.Answers;
using JobAgent.Application.Common;
using JobAgent.Application.Documents;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Automation;

public interface IJobApplicationService
{
    Task<ApplicationDetailDto> PrepareAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<ApplicationDetailDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApplicationAutomationResultDto> RunAsync(Guid id, bool? dryRun, CancellationToken cancellationToken = default);
    Task<ApplicationAutomationResultDto> ResumeAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApplicationAutomationResultDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApplicationDetailDto> SkipAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationAutomationRunDto>> ListRunsAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationReviewItemDto>> ListReviewItemsAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<Stream> OpenArtifactAsync(Guid applicationId, string storageKey, CancellationToken cancellationToken = default);
}

public interface ISubmissionGate
{
    bool CanExternallySubmit { get; }
    string BlockReason { get; }
}

public sealed class SubmissionGate(
    IOptions<ApplicationAutomationOptions> automation,
    IOptions<ProductionTestOptions> productionTest) : ISubmissionGate
{
    public bool CanExternallySubmit =>
        automation.Value.ExternalSubmissionEnabled &&
        !productionTest.Value.Enabled &&
        automation.Value.Enabled;

    public string BlockReason => productionTest.Value.Enabled
        ? "External submission is blocked while ProductionTestMode is enabled."
        : !automation.Value.ExternalSubmissionEnabled
            ? "External submission is disabled. Set ApplicationAutomation:ExternalSubmissionEnabled=true only after approval."
            : !automation.Value.Enabled
                ? "Application automation is disabled."
                : "External submission is blocked by the submission gate.";
}

public interface IReviewQueueService
{
    Task<IReadOnlyList<ApplicationReviewItemDto>> ListPendingAsync(CancellationToken cancellationToken = default);
    Task<ApplicationReviewItemDto> ResolveAsync(Guid id, ResolveReviewItemRequest request, CancellationToken cancellationToken = default);
    Task<ApplicationReviewItemDto> SkipAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class ApplicationConcurrencyGate
{
    private readonly SemaphoreSlim _semaphore;
    private readonly ConcurrentApplicationTracker _tracker = new();

    public ApplicationConcurrencyGate(IOptions<ApplicationAutomationOptions> options)
    {
        var max = Math.Max(1, options.Value.MaxConcurrentApplications);
        _semaphore = new SemaphoreSlim(max, max);
    }

    public async Task<IDisposable> AcquireAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        if (!_tracker.TryBegin(applicationId))
        {
            throw new ConflictException("Automation is already running for this application.");
        }

        try
        {
            await _semaphore.WaitAsync(cancellationToken);
            return new Releaser(_semaphore, _tracker, applicationId);
        }
        catch
        {
            _tracker.End(applicationId);
            throw;
        }
    }

    private sealed class ConcurrentApplicationTracker
    {
        private readonly HashSet<Guid> _active = [];
        private readonly object _lock = new();

        public bool TryBegin(Guid id)
        {
            lock (_lock)
            {
                return _active.Add(id);
            }
        }

        public void End(Guid id)
        {
            lock (_lock)
            {
                _active.Remove(id);
            }
        }
    }

    private sealed class Releaser : IDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        private readonly ConcurrentApplicationTracker _tracker;
        private readonly Guid _applicationId;
        private bool _disposed;

        public Releaser(SemaphoreSlim semaphore, ConcurrentApplicationTracker tracker, Guid applicationId)
        {
            _semaphore = semaphore;
            _tracker = tracker;
            _applicationId = applicationId;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _tracker.End(_applicationId);
            _semaphore.Release();
        }
    }
}

public sealed class JobApplicationService : IJobApplicationService
{
    private readonly IAppDbContext _db;
    private readonly IFileStorage _files;
    private readonly IApplicationFieldMapper _fieldMapper;
    private readonly IApplicationValidationService _validation;
    private readonly IApplicationProviderResolver _resolver;
    private readonly IApplicationAutomationEngine _engine;
    private readonly ApplicationConcurrencyGate _gate;
    private readonly IDocumentSelectionService _documents;
    private readonly IOptions<ApplicationAutomationOptions> _options;
    private readonly IOptions<ApplicationProvidersOptions> _providerOptions;
    private readonly ISubmissionGate _submissionGate;
    private readonly ILogger<JobApplicationService> _logger;

    public JobApplicationService(
        IAppDbContext db,
        IFileStorage files,
        IApplicationFieldMapper fieldMapper,
        IApplicationValidationService validation,
        IApplicationProviderResolver resolver,
        IApplicationAutomationEngine engine,
        ApplicationConcurrencyGate gate,
        IDocumentSelectionService documents,
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ISubmissionGate submissionGate,
        ILogger<JobApplicationService> logger)
    {
        _db = db;
        _files = files;
        _fieldMapper = fieldMapper;
        _validation = validation;
        _resolver = resolver;
        _engine = engine;
        _gate = gate;
        _documents = documents;
        _options = options;
        _providerOptions = providerOptions;
        _submissionGate = submissionGate;
        _logger = logger;
    }

    public async Task<ApplicationDetailDto> PrepareAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.CVs)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new NotFoundException($"Job '{jobId}' was not found.");

        var match = await _db.JobMatches
            .FirstOrDefaultAsync(m => m.JobId == jobId && m.CandidateProfileId == profile.Id, cancellationToken);

        if (match is null)
        {
            throw new ValidationAppException("Job has not been matched yet.");
        }

        if (match.IsBlocked && !match.IsManualOverride)
        {
            throw new ValidationAppException($"Hard blocker prevents application: {match.BlockReason}");
        }

        if (match.Decision == MatchDecision.Skip && !match.IsManualOverride)
        {
            throw new ValidationAppException("Cannot prepare application for a Skip decision.");
        }

        var primaryCv = profile.CVs.FirstOrDefault(c => c.IsPrimary)
            ?? throw new ValidationAppException("Primary CV is required before preparing an application.");

        var app = await _db.Applications
            .FirstOrDefaultAsync(a => a.JobId == jobId && a.CandidateProfileId == profile.Id, cancellationToken);

        if (app is null)
        {
            app = new Domain.Entities.Application
            {
                Id = Guid.NewGuid(),
                JobId = jobId,
                CandidateProfileId = profile.Id,
                Status = match.Decision == MatchDecision.Apply ? ApplicationStatus.Qualified : ApplicationStatus.NeedsReview,
                SelectedCvId = primaryCv.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Applications.Add(app);
        }
        else
        {
            if (app.Status == ApplicationStatus.Applied)
            {
                throw new ConflictException("Application was already submitted.");
            }

            app.SelectedCvId = primaryCv.Id;
            app.UpdatedAt = DateTime.UtcNow;
            if (app.Status is ApplicationStatus.Discovered or ApplicationStatus.Analyzed or ApplicationStatus.Skipped)
            {
                app.Status = match.Decision == MatchDecision.Apply
                    ? ApplicationStatus.Qualified
                    : ApplicationStatus.NeedsReview;
            }
        }

        if (!string.IsNullOrWhiteSpace(job.ApplicationUrl) &&
            Uri.TryCreate(job.ApplicationUrl, UriKind.Absolute, out var uri))
        {
            var provider = _resolver.Resolve(uri);
            app.Provider = provider.Name;
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("ApplicationPrepared ApplicationId={ApplicationId} JobId={JobId} Provider={Provider}",
            app.Id, jobId, app.Provider);

        return await GetAsync(app.Id, cancellationToken);
    }

    public async Task<ApplicationDetailDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var app = await _db.Applications.AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.SelectedCv)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Application '{id}' was not found.");

        var match = await _db.JobMatches.AsNoTracking()
            .FirstOrDefaultAsync(m => m.JobId == app.JobId && m.CandidateProfileId == app.CandidateProfileId, cancellationToken);

        var reviews = await ListReviewItemsAsync(id, cancellationToken);
        var runs = await ListRunsAsync(id, cancellationToken);
        var validation = await _validation.ValidateBeforeSubmitAsync(id, cancellationToken);

        Dictionary<string, string>? fields = null;
        if (!string.IsNullOrWhiteSpace(app.FieldSummaryJson))
        {
            fields = JsonSerializer.Deserialize<Dictionary<string, string>>(app.FieldSummaryJson);
        }

        return MapDetail(app, match, reviews, runs, fields, validation);
    }

    public Task<ApplicationAutomationResultDto> RunAsync(Guid id, bool? dryRun, CancellationToken cancellationToken = default) =>
        ExecuteInternalAsync(id, dryRun ?? _options.Value.DryRunByDefault, allowSubmit: false, cancellationToken);

    public Task<ApplicationAutomationResultDto> ResumeAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExecuteInternalAsync(id, dryRun: true, allowSubmit: false, cancellationToken);

    public async Task<ApplicationAutomationResultDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!_submissionGate.CanExternallySubmit)
        {
            throw new ValidationAppException(_submissionGate.BlockReason);
        }

        var validation = await _validation.ValidateBeforeSubmitAsync(id, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(string.Join("; ", validation.Errors));
        }

        return await ExecuteInternalAsync(id, dryRun: false, allowSubmit: true, cancellationToken);
    }

    public async Task<ApplicationDetailDto> SkipAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Application '{id}' was not found.");

        if (app.Status == ApplicationStatus.Applied)
        {
            throw new ConflictException("Cannot skip an already submitted application.");
        }

        app.Status = ApplicationStatus.Skipped;
        app.UpdatedAt = DateTime.UtcNow;

        var pending = await _db.ApplicationReviewItems
            .Where(r => r.ApplicationId == id && r.Status == ApplicationReviewStatus.Pending)
            .ToListAsync(cancellationToken);
        foreach (var item in pending)
        {
            item.Status = ApplicationReviewStatus.Cancelled;
            item.ResolvedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationAutomationRunDto>> ListRunsAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        return await _db.ApplicationAutomationRuns.AsNoTracking()
            .Where(r => r.ApplicationId == applicationId)
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new ApplicationAutomationRunDto(
                r.Id,
                r.ApplicationId,
                r.Provider,
                r.StartedAt,
                r.CompletedAt,
                r.Status,
                r.DryRun,
                r.StepsCompleted,
                r.FailureCode,
                r.FailureMessage,
                r.FinalUrl,
                r.ScreenshotStorageKey == null ? null : $"/api/applications/{r.ApplicationId}/artifacts/{Uri.EscapeDataString(r.ScreenshotStorageKey)}",
                r.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationReviewItemDto>> ListReviewItemsAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        return await _db.ApplicationReviewItems.AsNoTracking()
            .Where(r => r.ApplicationId == applicationId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ApplicationReviewItemDto(
                r.Id,
                r.ApplicationId,
                r.JobId,
                r.QuestionText,
                r.NormalizedQuestion,
                r.FieldType,
                r.SuggestedAnswer,
                r.MatchConfidence,
                r.Reason,
                r.Status,
                r.ResolvedAnswer,
                r.ScreenshotStorageKey == null ? null : $"/api/applications/{r.ApplicationId}/artifacts/{Uri.EscapeDataString(r.ScreenshotStorageKey)}",
                r.CreatedAt,
                r.ResolvedAt,
                null,
                null))
            .ToListAsync(cancellationToken);
    }

    public async Task<Stream> OpenArtifactAsync(Guid applicationId, string storageKey, CancellationToken cancellationToken = default)
    {
        var decoded = Uri.UnescapeDataString(storageKey);
        var belongs = await _db.ApplicationAutomationRuns.AnyAsync(
                r => r.ApplicationId == applicationId && r.ScreenshotStorageKey == decoded, cancellationToken)
            || await _db.ApplicationReviewItems.AnyAsync(
                r => r.ApplicationId == applicationId && r.ScreenshotStorageKey == decoded, cancellationToken)
            || await _db.Applications.AnyAsync(
                a => a.Id == applicationId && a.LastScreenshotStorageKey == decoded, cancellationToken);

        if (!belongs)
        {
            throw new NotFoundException("Artifact was not found for this application.");
        }

        return await _files.OpenReadAsync(decoded, cancellationToken);
    }

    private async Task<ApplicationAutomationResultDto> ExecuteInternalAsync(
        Guid id,
        bool dryRun,
        bool allowSubmit,
        CancellationToken cancellationToken)
    {
        if (!_options.Value.Enabled)
        {
            throw new ValidationAppException("Application automation is disabled. Set ApplicationAutomation:Enabled=true to run.");
        }

        using var gate = await _gate.AcquireAsync(id, cancellationToken);

        var pre = await _validation.ValidateBeforeRunAsync(id, cancellationToken);
        if (!pre.IsValid)
        {
            if (pre.Errors.Any(e => e.Contains("already", StringComparison.OrdinalIgnoreCase)))
            {
                return new ApplicationAutomationResultDto(
                    id,
                    ApplicationAutomationOutcome.AlreadyApplied,
                    "None",
                    "AlreadyApplied",
                    pre.Errors.First(),
                    null,
                    null,
                    [],
                    [],
                    new Dictionary<string, string>());
            }

            throw new ValidationAppException(string.Join("; ", pre.Errors));
        }

        var app = await _db.Applications
            .Include(a => a.Job)
            .Include(a => a.CandidateProfile)
                .ThenInclude(p => p.CVs)
            .FirstAsync(a => a.Id == id, cancellationToken);

        if (app.Status == ApplicationStatus.Applied ||
            await _db.ApplicationAutomationRuns.AnyAsync(
                r => r.ApplicationId == id && r.Status == AutomationRunStatus.Succeeded && !r.DryRun,
                cancellationToken))
        {
            _logger.LogInformation("AlreadyApplied ApplicationId={ApplicationId}", id);
            return new ApplicationAutomationResultDto(
                id,
                ApplicationAutomationOutcome.AlreadyApplied,
                app.Provider ?? "None",
                "AlreadyApplied",
                "Application already submitted.",
                null,
                null,
                [],
                [],
                new Dictionary<string, string>());
        }

        var selection = await _documents.ResolveForApplicationAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(selection.CvStorageKey))
        {
            throw new ValidationAppException("No CV available for application.");
        }

        // Never use draft/rejected tailored CVs — DocumentSelectionService already enforces Approved.
        if (selection.CvVersionId is Guid versionId)
        {
            var version = await _db.CvVersions.AsNoTracking().FirstAsync(v => v.Id == versionId, cancellationToken);
            if (version.Status != DocumentVersionStatus.Approved && version.VersionType == CvVersionType.Tailored)
            {
                throw new ValidationAppException("Tailored CV must be approved before automation.");
            }

            app.SelectedCvVersionId = versionId;
        }

        if (selection.SourceCvId is Guid sourceCvId)
        {
            app.SelectedCvId = sourceCvId;
        }

        app.SelectedCoverLetterId = selection.CoverLetterId;
        app.Status = ApplicationStatus.Applying;
        app.FailureCode = null;
        app.FailureMessage = null;
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        var primaryCv = app.CandidateProfile.CVs.FirstOrDefault(c => c.Id == app.SelectedCvId)
            ?? app.CandidateProfile.CVs.FirstOrDefault(c => c.IsPrimary)
            ?? app.CandidateProfile.CVs.OrderByDescending(c => c.UploadedAt).FirstOrDefault()
            ?? throw new ValidationAppException("Primary CV is missing.");

        var verifiedAnswers = await _db.ApplicationAnswers.AsNoTracking()
            .Where(a => a.IsVerified)
            .Select(a => new VerifiedAnswerSnapshot(a.Id, a.Question, a.NormalizedQuestion, a.Answer, a.Category, 1.0))
            .ToListAsync(cancellationToken);

        var overrides = await _db.ApplicationReviewItems.AsNoTracking()
            .Where(r => r.ApplicationId == id && r.Status == ApplicationReviewStatus.Resolved && r.ResolvedAnswer != null)
            .Select(r => new ManualOverrideSnapshot(r.QuestionText, r.ResolvedAnswer!))
            .ToListAsync(cancellationToken);

        foreach (var ov in overrides)
        {
            verifiedAnswers.Add(new VerifiedAnswerSnapshot(null, ov.Question, QuestionNormalizer.Normalize(ov.Question), ov.Answer, AnswerCategory.Other, 1.0));
        }

        var mapped = await _fieldMapper.MapAsync(app.CandidateProfile, verifiedAnswers, cancellationToken);
        var mappedValues = mapped
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value.Value))
            .ToDictionary(kv => kv.Key, kv => kv.Value.Value!, StringComparer.OrdinalIgnoreCase);

        var cvPath = await MaterializeStorageKeyAsync(
            selection.CvStorageKey,
            selection.CvFileName ?? primaryCv.FileName,
            cancellationToken);
        var url = app.Job.ApplicationUrl
            ?? throw new ValidationAppException("Application URL is missing.");

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            throw new ValidationAppException("Application URL is invalid.");
        }

        var provider = _resolver.Resolve(uri);
        app.Provider = provider.Name;
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("ProviderResolved ApplicationId={ApplicationId} Provider={Provider}", id, provider.Name);

        // Explicit Submit API (allowSubmit=true) may submit when the submission gate passes.
        // Generic.AutoSubmitAllowed only gates unattended/background submit, not manual Submit clicks.
        var isGeneric = string.Equals(provider.Name, "Generic", StringComparison.OrdinalIgnoreCase);
        var providerToggle = GetProviderToggle(provider.Name);
        var autoSubmitAllowed = allowSubmit && !dryRun && (
            !isGeneric || providerToggle.AutoSubmitAllowed || allowSubmit);

        if (!allowSubmit && _options.Value.AutoSubmitEnabled && provider.SupportsAutoSubmit && GetProviderToggle(provider.Name).AutoSubmitAllowed)
        {
            // Reserved for future background auto-submit path; Run/Resume stay dry by default.
            autoSubmitAllowed = false;
        }

        var context = new ApplicationContext
        {
            ApplicationId = app.Id,
            Job = app.Job,
            CandidateProfile = app.CandidateProfile,
            PrimaryCv = primaryCv,
            CvLocalPath = cvPath,
            VerifiedAnswers = verifiedAnswers,
            ExistingManualOverrides = overrides,
            MappedFields = mappedValues,
            DryRun = dryRun || !allowSubmit,
            AutoSubmitAllowed = autoSubmitAllowed,
            ApplicationUrl = url,
            ProviderName = provider.Name
        };

        var run = new ApplicationAutomationRun
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            Provider = provider.Name,
            StartedAt = DateTime.UtcNow,
            Status = AutomationRunStatus.Running,
            DryRun = context.DryRun,
            CreatedAt = DateTime.UtcNow
        };
        _db.ApplicationAutomationRuns.Add(run);
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("AutomationStarted ApplicationId={ApplicationId} RunId={RunId} DryRun={DryRun}",
            id, run.Id, context.DryRun);

        ApplicationAutomationResult result;
        try
        {
            result = await _engine.ExecuteAsync(
                new ApplicationAutomationRequest(context, provider.Name, allowSubmit && !context.DryRun),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AutomationFailed ApplicationId={ApplicationId}", id);
            result = new ApplicationAutomationResult
            {
                Outcome = ApplicationAutomationOutcome.Failed,
                Provider = provider.Name,
                FailureCode = "UnexpectedError",
                FailureMessage = "Automation failed due to an unexpected error."
            };
        }
        finally
        {
            TryDeleteTemp(cvPath);
        }

        await PersistResultAsync(app, run, result, cancellationToken);
        return MapResult(app.Id, result);
    }

    private ProviderToggleOptions GetProviderToggle(string name) => name.ToLowerInvariant() switch
    {
        "greenhouse" => _providerOptions.Value.Greenhouse,
        "lever" => _providerOptions.Value.Lever,
        "ashby" => _providerOptions.Value.Ashby,
        "workday" => _providerOptions.Value.Workday,
        _ => _providerOptions.Value.Generic
    };

    private async Task PersistResultAsync(
        Domain.Entities.Application app,
        ApplicationAutomationRun run,
        ApplicationAutomationResult result,
        CancellationToken cancellationToken)
    {
        var order = 0;
        foreach (var step in result.Steps)
        {
            _db.ApplicationAutomationSteps.Add(new ApplicationAutomationStep
            {
                Id = Guid.NewGuid(),
                RunId = run.Id,
                Order = ++order,
                Action = step.Action,
                FieldName = step.FieldName,
                Result = step.Result,
                Message = Truncate(step.Message, 2000),
                DurationMs = step.DurationMs,
                CreatedAt = DateTime.UtcNow
            });
        }

        run.CompletedAt = DateTime.UtcNow;
        run.StepsCompleted = result.Steps.Count;
        run.FailureCode = result.FailureCode;
        run.FailureMessage = Truncate(result.FailureMessage, 2000);
        run.FinalUrl = Truncate(result.FinalUrl, 1000);
        run.ScreenshotStorageKey = result.ScreenshotStorageKey;
        run.Status = result.Outcome switch
        {
            ApplicationAutomationOutcome.ReadyForSubmit => AutomationRunStatus.ReadyForSubmit,
            ApplicationAutomationOutcome.NeedsReview or ApplicationAutomationOutcome.NeedsManualAction => AutomationRunStatus.NeedsReview,
            ApplicationAutomationOutcome.Applied => AutomationRunStatus.Succeeded,
            ApplicationAutomationOutcome.AlreadyApplied => AutomationRunStatus.AlreadyApplied,
            ApplicationAutomationOutcome.Cancelled => AutomationRunStatus.Cancelled,
            _ => AutomationRunStatus.Failed
        };

        foreach (var issue in result.ReviewIssues)
        {
            _db.ApplicationReviewItems.Add(new ApplicationReviewItem
            {
                Id = Guid.NewGuid(),
                ApplicationId = app.Id,
                JobId = app.JobId,
                QuestionText = Truncate(issue.QuestionText, 1000) ?? "Unknown",
                NormalizedQuestion = Truncate(issue.NormalizedQuestion, 1000) ?? "unknown",
                FieldType = Truncate(issue.FieldType, 100),
                SuggestedAnswer = Truncate(issue.SuggestedAnswer, 4000),
                MatchConfidence = issue.MatchConfidence,
                Reason = issue.Reason,
                Status = ApplicationReviewStatus.Pending,
                ScreenshotStorageKey = result.ScreenshotStorageKey,
                AutomationRunId = run.Id,
                CreatedAt = DateTime.UtcNow
            });
            _logger.LogInformation("ReviewCreated ApplicationId={ApplicationId} Reason={Reason}", app.Id, issue.Reason);
        }

        app.LastAutomationRunId = run.Id;
        app.Provider = result.Provider;
        app.LastScreenshotStorageKey = result.ScreenshotStorageKey;
        app.FieldSummaryJson = JsonSerializer.Serialize(result.FilledFields);
        app.UpdatedAt = DateTime.UtcNow;
        app.FailureCode = result.FailureCode;
        app.FailureMessage = Truncate(result.FailureMessage, 2000);

        switch (result.Outcome)
        {
            case ApplicationAutomationOutcome.ReadyForSubmit:
                app.Status = ApplicationStatus.ReadyForSubmit;
                app.ReadyForSubmitAt = DateTime.UtcNow;
                _logger.LogInformation("ReadyForSubmit ApplicationId={ApplicationId}", app.Id);
                break;
            case ApplicationAutomationOutcome.NeedsReview:
            case ApplicationAutomationOutcome.NeedsManualAction:
                app.Status = ApplicationStatus.NeedsReview;
                break;
            case ApplicationAutomationOutcome.Applied:
                app.Status = ApplicationStatus.Applied;
                app.AppliedAt = DateTime.UtcNow;
                app.Outcome = ApplicationOutcome.Applied;
                app.ExternalConfirmationReference = result.ExternalConfirmationReference;
                if (app.SelectedCvVersionId is Guid submittedCvVersionId)
                {
                    var submitted = await _db.CvVersions.FirstOrDefaultAsync(v => v.Id == submittedCvVersionId, cancellationToken);
                    if (submitted is not null)
                    {
                        submitted.IsImmutable = true;
                    }
                }

                if (app.SelectedCoverLetterId is Guid submittedLetterId)
                {
                    var letter = await _db.CoverLetterVersions.FirstOrDefaultAsync(c => c.Id == submittedLetterId, cancellationToken);
                    if (letter is not null)
                    {
                        letter.IsImmutable = true;
                    }
                }

                if (app.ApplicationSnapshotId is null)
                {
                    var match = await _db.JobMatches.AsNoTracking()
                        .FirstOrDefaultAsync(m => m.JobId == app.JobId && m.CandidateProfileId == app.CandidateProfileId, cancellationToken);
                    var activeConfiguration = await _db.MatchingConfigurationVersions.AsNoTracking()
                        .Where(c => c.IsActive)
                        .OrderByDescending(c => c.ActivatedAt)
                        .FirstOrDefaultAsync(cancellationToken);
                    var snapshot = new ApplicationSnapshot
                    {
                        Id = Guid.NewGuid(),
                        ApplicationId = app.Id,
                        JobTitle = app.Job.Title,
                        Company = app.Job.Company,
                        JobContentHash = app.Job.ContentHash,
                        FinalScore = match?.Score,
                        DeterministicScore = match?.DeterministicScore,
                        AiFitScore = match?.AiFitScore,
                        MatchingConfigurationVersionId = activeConfiguration?.Id,
                        CvVersionId = app.SelectedCvVersionId,
                        CoverLetterVersionId = app.SelectedCoverLetterId,
                        AnswersJson = JsonSerializer.Serialize(result.FilledFields),
                        Provider = result.Provider,
                        SubmittedAt = app.AppliedAt.Value,
                        SnapshotJson = JsonSerializer.Serialize(new
                        {
                            job = new { app.Job.Title, app.Job.Company, app.Job.ContentHash },
                            match = new { match?.Score, match?.DeterministicScore, match?.AiFitScore },
                            app.SelectedCvVersionId,
                            app.SelectedCoverLetterId,
                            result.Provider,
                            result.ExternalConfirmationReference,
                            answers = result.FilledFields
                        })
                    };
                    _db.ApplicationSnapshots.Add(snapshot);
                    app.ApplicationSnapshotId = snapshot.Id;
                    app.MatchingConfigurationVersionId = activeConfiguration?.Id;
                }

                _db.ApplicationEvents.Add(new ApplicationEvent
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = app.Id,
                    EventType = ApplicationEventType.Submitted,
                    OccurredAt = DateTime.UtcNow,
                    Source = "Automation",
                    CreatedAt = DateTime.UtcNow
                });
                _logger.LogInformation("SubmissionConfirmed ApplicationId={ApplicationId}", app.Id);
                break;
            case ApplicationAutomationOutcome.AlreadyApplied:
                app.Status = ApplicationStatus.Applied;
                break;
            default:
                app.Status = ApplicationStatus.Failed;
                _logger.LogWarning("AutomationFailed ApplicationId={ApplicationId} Code={Code}", app.Id, result.FailureCode);
                break;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> MaterializeCvAsync(CV cv, CancellationToken cancellationToken) =>
        await MaterializeStorageKeyAsync(cv.StorageKey, cv.FileName, cancellationToken);

    private async Task<string> MaterializeStorageKeyAsync(string storageKey, string fileName, CancellationToken cancellationToken)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "jobagent-cv");
        Directory.CreateDirectory(tempDir);
        var path = Path.Combine(tempDir, $"{Guid.NewGuid():N}{Path.GetExtension(fileName)}");
        await using var source = await _files.OpenReadAsync(storageKey, cancellationToken);
        await using var dest = File.Create(path);
        await source.CopyToAsync(dest, cancellationToken);
        return path;
    }

    private static void TryDeleteTemp(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // best effort
        }
    }

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];

    private static ApplicationAutomationResultDto MapResult(Guid applicationId, ApplicationAutomationResult result) =>
        new(
            applicationId,
            result.Outcome,
            result.Provider,
            result.FailureCode,
            result.FailureMessage,
            result.FinalUrl,
            result.ScreenshotStorageKey == null
                ? null
                : $"/api/applications/{applicationId}/artifacts/{Uri.EscapeDataString(result.ScreenshotStorageKey)}",
            result.Steps.Select(s => new ApplicationAutomationStepDto(s.Action, s.FieldName, s.Result, s.Message, s.DurationMs)).ToList(),
            result.ReviewIssues.Select(i => new PendingReviewIssueDto(i.QuestionText, i.Reason, i.SuggestedAnswer, i.MatchConfidence)).ToList(),
            result.FilledFields);

    private static ApplicationDetailDto MapDetail(
        Domain.Entities.Application app,
        JobMatch? match,
        IReadOnlyList<ApplicationReviewItemDto> reviews,
        IReadOnlyList<ApplicationAutomationRunDto> runs,
        IReadOnlyDictionary<string, string>? fields,
        ApplicationValidationResult validation) =>
        new(
            app.Id,
            app.JobId,
            app.Status,
            app.CreatedAt,
            app.UpdatedAt,
            app.Provider,
            app.SelectedCvId,
            app.SelectedCv?.FileName,
            app.ReadyForSubmitAt,
            app.AppliedAt,
            app.FailureCode,
            app.FailureMessage,
            app.LastScreenshotStorageKey == null
                ? null
                : $"/api/applications/{app.Id}/artifacts/{Uri.EscapeDataString(app.LastScreenshotStorageKey)}",
            app.Job.Title,
            app.Job.Company,
            app.Job.Source,
            app.Job.ApplicationUrl,
            match?.Score,
            match?.DeterministicScore,
            match?.AiFitScore,
            match?.Decision,
            fields,
            reviews,
            runs,
            validation.IsValid,
            validation.Errors,
            validation.Warnings);
}

public sealed class ReviewQueueService : IReviewQueueService
{
    private readonly IAppDbContext _db;
    private readonly IAnswerBankService _answers;

    public ReviewQueueService(IAppDbContext db, IAnswerBankService answers)
    {
        _db = db;
        _answers = answers;
    }

    public async Task<IReadOnlyList<ApplicationReviewItemDto>> ListPendingAsync(CancellationToken cancellationToken = default)
    {
        return await _db.ApplicationReviewItems.AsNoTracking()
            .Include(r => r.Job)
            .Where(r => r.Status == ApplicationReviewStatus.Pending)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ApplicationReviewItemDto(
                r.Id,
                r.ApplicationId,
                r.JobId,
                r.QuestionText,
                r.NormalizedQuestion,
                r.FieldType,
                r.SuggestedAnswer,
                r.MatchConfidence,
                r.Reason,
                r.Status,
                r.ResolvedAnswer,
                r.ScreenshotStorageKey == null ? null : $"/api/applications/{r.ApplicationId}/artifacts/{Uri.EscapeDataString(r.ScreenshotStorageKey)}",
                r.CreatedAt,
                r.ResolvedAt,
                r.Job.Title,
                r.Job.Company))
            .ToListAsync(cancellationToken);
    }

    public async Task<ApplicationReviewItemDto> ResolveAsync(
        Guid id,
        ResolveReviewItemRequest request,
        CancellationToken cancellationToken = default)
    {
        var item = await _db.ApplicationReviewItems
            .Include(r => r.Job)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Review item '{id}' was not found.");

        var answer = request.UseSuggested
            ? item.SuggestedAnswer
            : request.ResolvedAnswer;

        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new ValidationAppException("Resolved answer is required.");
        }

        item.ResolvedAnswer = answer.Trim();
        item.Status = ApplicationReviewStatus.Resolved;
        item.ResolvedAt = DateTime.UtcNow;

        if (request.SaveToAnswerBank)
        {
            await _answers.CreateAsync(new UpsertApplicationAnswerRequest(
                item.QuestionText,
                item.ResolvedAnswer,
                AnswerCategory.Other,
                IsVerified: true), cancellationToken);
        }

        var pendingLeft = await _db.ApplicationReviewItems
            .CountAsync(r => r.ApplicationId == item.ApplicationId
                && r.Id != item.Id
                && r.Status == ApplicationReviewStatus.Pending, cancellationToken);

        if (pendingLeft == 0)
        {
            var app = await _db.Applications.FirstAsync(a => a.Id == item.ApplicationId, cancellationToken);
            if (app.Status == ApplicationStatus.NeedsReview)
            {
                app.Status = ApplicationStatus.Qualified;
                app.UpdatedAt = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new ApplicationReviewItemDto(
            item.Id,
            item.ApplicationId,
            item.JobId,
            item.QuestionText,
            item.NormalizedQuestion,
            item.FieldType,
            item.SuggestedAnswer,
            item.MatchConfidence,
            item.Reason,
            item.Status,
            item.ResolvedAnswer,
            item.ScreenshotStorageKey == null ? null : $"/api/applications/{item.ApplicationId}/artifacts/{Uri.EscapeDataString(item.ScreenshotStorageKey)}",
            item.CreatedAt,
            item.ResolvedAt,
            item.Job.Title,
            item.Job.Company);
    }

    public async Task<ApplicationReviewItemDto> SkipAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _db.ApplicationReviewItems
            .Include(r => r.Job)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Review item '{id}' was not found.");

        item.Status = ApplicationReviewStatus.Skipped;
        item.ResolvedAt = DateTime.UtcNow;

        var app = await _db.Applications.FirstAsync(a => a.Id == item.ApplicationId, cancellationToken);
        app.Status = ApplicationStatus.Skipped;
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return new ApplicationReviewItemDto(
            item.Id,
            item.ApplicationId,
            item.JobId,
            item.QuestionText,
            item.NormalizedQuestion,
            item.FieldType,
            item.SuggestedAnswer,
            item.MatchConfidence,
            item.Reason,
            item.Status,
            item.ResolvedAnswer,
            item.ScreenshotStorageKey == null ? null : $"/api/applications/{item.ApplicationId}/artifacts/{Uri.EscapeDataString(item.ScreenshotStorageKey)}",
            item.CreatedAt,
            item.ResolvedAt,
            item.Job.Title,
            item.Job.Company);
    }
}
