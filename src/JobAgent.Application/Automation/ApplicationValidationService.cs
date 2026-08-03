using JobAgent.Application.Common;
using JobAgent.Application.Interfaces;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Automation;

public sealed class ApplicationValidationService : IApplicationValidationService
{
    private readonly IAppDbContext _db;

    public ApplicationValidationService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<ApplicationValidationResult> ValidateBeforeRunAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        var app = await _db.Applications
            .Include(a => a.Job)
            .Include(a => a.CandidateProfile)
                .ThenInclude(p => p.CVs)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException($"Application '{applicationId}' was not found.");

        if (app.Status == ApplicationStatus.Applied)
        {
            errors.Add("Application was already submitted (Applied).");
        }

        if (await HasSuccessfulRunAsync(applicationId, cancellationToken))
        {
            errors.Add("A successful automation submission already exists for this application.");
        }

        if (string.IsNullOrWhiteSpace(app.Job.ApplicationUrl))
        {
            errors.Add("Job application URL is missing.");
        }
        else if (!Uri.TryCreate(app.Job.ApplicationUrl, UriKind.Absolute, out _))
        {
            errors.Add("Job application URL is invalid.");
        }

        var match = await _db.JobMatches
            .AsNoTracking()
            .Where(m => m.JobId == app.JobId && m.CandidateProfileId == app.CandidateProfileId)
            .OrderByDescending(m => m.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (match is not null && match.IsBlocked && !match.IsManualOverride)
        {
            errors.Add($"Hard blocker prevents application: {match.BlockReason}");
        }

        if (match is not null && match.Decision == MatchDecision.Skip && !match.IsManualOverride)
        {
            errors.Add("Job decision is Skip.");
        }

        var primaryCv = app.CandidateProfile.CVs.FirstOrDefault(c => c.IsPrimary)
            ?? app.CandidateProfile.CVs.OrderByDescending(c => c.UploadedAt).FirstOrDefault();
        if (primaryCv is null)
        {
            errors.Add("Primary CV is missing.");
        }

        var pendingReviews = await _db.ApplicationReviewItems
            .CountAsync(r => r.ApplicationId == applicationId && r.Status == ApplicationReviewStatus.Pending, cancellationToken);
        if (pendingReviews > 0)
        {
            warnings.Add($"{pendingReviews} pending review item(s) exist; resolve them before submit.");
        }

        return new ApplicationValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors,
            Warnings = warnings
        };
    }

    public async Task<ApplicationValidationResult> ValidateBeforeSubmitAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        var runValidation = await ValidateBeforeRunAsync(applicationId, cancellationToken);
        var errors = runValidation.Errors.ToList();
        var warnings = runValidation.Warnings.ToList();

        var app = await _db.Applications
            .AsNoTracking()
            .FirstAsync(a => a.Id == applicationId, cancellationToken);

        if (app.Status is not ApplicationStatus.ReadyForSubmit and not ApplicationStatus.Applying)
        {
            errors.Add($"Application status '{app.Status}' is not ready for submit.");
        }

        var pending = await _db.ApplicationReviewItems
            .CountAsync(r => r.ApplicationId == applicationId && r.Status == ApplicationReviewStatus.Pending, cancellationToken);
        if (pending > 0)
        {
            errors.Add("Unresolved review items remain.");
        }

        if (string.IsNullOrWhiteSpace(app.Provider))
        {
            warnings.Add("Provider was not recorded on the application.");
        }

        return new ApplicationValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors.Distinct().ToList(),
            Warnings = warnings.Distinct().ToList()
        };
    }

    private Task<bool> HasSuccessfulRunAsync(Guid applicationId, CancellationToken cancellationToken) =>
        _db.ApplicationAutomationRuns.AnyAsync(
            r => r.ApplicationId == applicationId && r.Status == AutomationRunStatus.Succeeded && !r.DryRun,
            cancellationToken);
}
