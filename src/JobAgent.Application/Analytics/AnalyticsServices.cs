using JobAgent.Application.Common;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Application.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Analytics;

public sealed record FunnelAnalyticsDto(
    int Discovered,
    int Qualified,
    int Applied,
    int Interview,
    int Offer,
    int Accepted,
    double? QualifiedToApplied,
    double? AppliedToInterview,
    double? InterviewToOffer,
    double? AppliedToOffer);

public sealed record RateBucketDto(
    string Key,
    int Applications,
    int Interviews,
    int Offers,
    double? InterviewRate,
    double? OfferRate,
    bool SampleMeaningful);

public sealed record StrategyRecommendationDto(
    string Message,
    string Metric,
    int SampleSize,
    double? ObservedValue,
    string Caution);

public sealed record InterviewProbabilityDto(
    double ProbabilityPercent,
    IReadOnlyList<string> Factors,
    string Label);

public interface IAnalyticsService
{
    Task<FunnelAnalyticsDto> GetFunnelAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RateBucketDto>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RateBucketDto>> GetSourcesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RateBucketDto>> GetCvsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RateBucketDto>> GetScoresAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RateBucketDto>> GetSkillsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StrategyRecommendationDto>> GetStrategyAsync(CancellationToken cancellationToken = default);
}

public interface IApplicationOutcomeService
{
    Task<IReadOnlyList<ApplicationEventDto>> ListEventsAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<ApplicationEventDto> AddEventAsync(Guid applicationId, AddApplicationEventRequest request, CancellationToken cancellationToken = default);
    Task<InterviewProbabilityDto> EstimateInterviewProbabilityAsync(Guid applicationId, CancellationToken cancellationToken = default);
}

public sealed record ApplicationEventDto(
    Guid Id,
    Guid ApplicationId,
    ApplicationEventType EventType,
    DateTime OccurredAt,
    string Source,
    string? Notes,
    DateTime CreatedAt);

public sealed record AddApplicationEventRequest(
    ApplicationEventType EventType,
    DateTime? OccurredAt,
    string? Notes);

public sealed class AnalyticsService : IAnalyticsService
{
    private readonly IAppDbContext _db;
    private readonly IOptions<Phase4Options> _options;

    public AnalyticsService(IAppDbContext db, IOptions<Phase4Options> options)
    {
        _db = db;
        _options = options;
    }

    public async Task<FunnelAnalyticsDto> GetFunnelAsync(CancellationToken cancellationToken = default)
    {
        var discovered = await _db.Jobs.CountAsync(cancellationToken);
        var qualified = await _db.Applications.CountAsync(
            a => a.Status == ApplicationStatus.Qualified
                 || a.Status == ApplicationStatus.ReadyForSubmit
                 || a.Status == ApplicationStatus.Applying
                 || a.Status == ApplicationStatus.NeedsReview
                 || a.Status == ApplicationStatus.Applied
                 || a.Outcome >= ApplicationOutcome.Applied, cancellationToken);
        var applied = await _db.Applications.CountAsync(
            a => a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied, cancellationToken);
        var interview = await _db.Applications.CountAsync(
            a => a.Outcome == ApplicationOutcome.Interview
                 || a.Outcome == ApplicationOutcome.TechnicalInterview
                 || a.Outcome == ApplicationOutcome.FinalInterview
                 || a.Outcome == ApplicationOutcome.Offer
                 || a.Outcome == ApplicationOutcome.Accepted
                 || a.Outcome == ApplicationOutcome.Declined, cancellationToken);
        var offer = await _db.Applications.CountAsync(
            a => a.Outcome == ApplicationOutcome.Offer
                 || a.Outcome == ApplicationOutcome.Accepted
                 || a.Outcome == ApplicationOutcome.Declined, cancellationToken);
        var accepted = await _db.Applications.CountAsync(a => a.Outcome == ApplicationOutcome.Accepted, cancellationToken);

        return new FunnelAnalyticsDto(
            discovered, qualified, applied, interview, offer, accepted,
            Rate(qualified, applied), Rate(applied, interview), Rate(interview, offer), Rate(applied, offer));
    }

    public async Task<IReadOnlyList<RateBucketDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var apps = await _db.Applications.AsNoTracking()
            .Where(a => a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied)
            .Select(a => new { Category = a.RoleCategory ?? "Other", a.Outcome })
            .ToListAsync(cancellationToken);
        return Bucket(apps.Select(a => (a.Category, a.Outcome)));
    }

    public async Task<IReadOnlyList<RateBucketDto>> GetSourcesAsync(CancellationToken cancellationToken = default)
    {
        var apps = await _db.Applications.AsNoTracking()
            .Include(a => a.Job)
            .Where(a => a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied)
            .Select(a => new { a.Job.Source, a.Outcome })
            .ToListAsync(cancellationToken);
        return Bucket(apps.Select(a => (a.Source, a.Outcome)));
    }

    public async Task<IReadOnlyList<RateBucketDto>> GetCvsAsync(CancellationToken cancellationToken = default)
    {
        var apps = await _db.Applications.AsNoTracking()
            .Where(a => a.SelectedCvVersionId != null && (a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied))
            .Select(a => new { Key = a.SelectedCvVersionId!.Value.ToString(), a.Outcome })
            .ToListAsync(cancellationToken);
        return Bucket(apps.Select(a => (a.Key, a.Outcome)));
    }

    public async Task<IReadOnlyList<RateBucketDto>> GetScoresAsync(CancellationToken cancellationToken = default)
    {
        var rows = await (
            from a in _db.Applications.AsNoTracking()
            join m in _db.JobMatches.AsNoTracking() on new { a.JobId, a.CandidateProfileId } equals new { m.JobId, m.CandidateProfileId }
            where a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied
            select new { m.Score, a.Outcome }).ToListAsync(cancellationToken);

        string BucketKey(int score) => score switch
        {
            >= 90 => "90–100",
            >= 80 => "80–89",
            >= 70 => "70–79",
            _ => "Below 70"
        };

        return Bucket(rows.Select(r => (BucketKey(r.Score), r.Outcome)));
    }

    public async Task<IReadOnlyList<RateBucketDto>> GetSkillsAsync(CancellationToken cancellationToken = default)
    {
        var apps = await _db.Applications.AsNoTracking()
            .Include(a => a.Job)
            .Where(a => a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied)
            .Select(a => new { a.Job.Description, a.Job.Title, a.Outcome })
            .ToListAsync(cancellationToken);

        var skills = await _db.Skills.AsNoTracking().Select(s => s.Name).ToListAsync(cancellationToken);
        var pairs = new List<(string Key, ApplicationOutcome Outcome)>();
        foreach (var app in apps)
        {
            var blob = $"{app.Title} {app.Description}";
            foreach (var skill in skills)
            {
                if (blob.Contains(skill, StringComparison.OrdinalIgnoreCase))
                {
                    pairs.Add((skill, app.Outcome));
                }
            }
        }

        return Bucket(pairs);
    }

    public async Task<IReadOnlyList<StrategyRecommendationDto>> GetStrategyAsync(CancellationToken cancellationToken = default)
    {
        var min = Math.Max(1, _options.Value.AnalyticsMinimumSampleSize);
        var roles = (await GetRolesAsync(cancellationToken)).Where(r => r.SampleMeaningful).OrderByDescending(r => r.InterviewRate).ToList();
        var scores = (await GetScoresAsync(cancellationToken)).Where(r => r.SampleMeaningful).OrderByDescending(r => r.InterviewRate).ToList();
        var cvs = (await GetCvsAsync(cancellationToken)).Where(r => r.SampleMeaningful).OrderByDescending(r => r.InterviewRate).ToList();

        var recs = new List<StrategyRecommendationDto>();
        if (roles.Count >= 2)
        {
            recs.Add(new StrategyRecommendationDto(
                $"{roles[0].Key} roles currently have a higher observed interview rate than other role categories.",
                "InterviewRateByRole",
                roles[0].Applications,
                roles[0].InterviewRate,
                "Observed association only; not causal."));
        }

        if (scores.Count > 0)
        {
            recs.Add(new StrategyRecommendationDto(
                $"Score bucket {scores[0].Key} has the highest observed interview rate among calibrated buckets.",
                "InterviewRateByScore",
                scores[0].Applications,
                scores[0].InterviewRate,
                "Do not auto-adjust matching weights from this alone."));
        }

        if (cvs.Count > 0)
        {
            recs.Add(new StrategyRecommendationDto(
                $"CV version {cvs[0].Key[..Math.Min(8, cvs[0].Key.Length)]}… has a higher observed interview rate based on {cvs[0].Applications} applications.",
                "InterviewRateByCv",
                cvs[0].Applications,
                cvs[0].InterviewRate,
                "Association only; sample size shown."));
        }

        if (recs.Count == 0)
        {
            recs.Add(new StrategyRecommendationDto(
                "Insufficient outcome samples for strong recommendations yet.",
                "SampleSize",
                0,
                null,
                $"Need at least {min} applications per bucket."));
        }

        return recs;
    }

    private IReadOnlyList<RateBucketDto> Bucket(IEnumerable<(string Key, ApplicationOutcome Outcome)> rows)
    {
        var min = Math.Max(1, _options.Value.AnalyticsMinimumSampleSize);
        return rows.GroupBy(r => r.Key)
            .Select(g =>
            {
                var apps = g.Count();
                var interviews = g.Count(x => IsInterviewOrLater(x.Outcome));
                var offers = g.Count(x => IsOfferOrLater(x.Outcome));
                return new RateBucketDto(
                    g.Key,
                    apps,
                    interviews,
                    offers,
                    Rate(apps, interviews),
                    Rate(apps, offers),
                    apps >= min);
            })
            .OrderByDescending(b => b.InterviewRate ?? 0)
            .ThenByDescending(b => b.Applications)
            .ToList();
    }

    private static bool IsInterviewOrLater(ApplicationOutcome o) =>
        o is ApplicationOutcome.Interview or ApplicationOutcome.TechnicalInterview or ApplicationOutcome.FinalInterview
            or ApplicationOutcome.Offer or ApplicationOutcome.Accepted or ApplicationOutcome.Declined;

    private static bool IsOfferOrLater(ApplicationOutcome o) =>
        o is ApplicationOutcome.Offer or ApplicationOutcome.Accepted or ApplicationOutcome.Declined;

    private static double? Rate(int from, int to) => from <= 0 ? null : Math.Round(100.0 * to / from, 1);
}

public sealed class ApplicationOutcomeService : IApplicationOutcomeService
{
    private readonly IAppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private readonly IOptions<Phase4Options> _options;
    private readonly ILogger<ApplicationOutcomeService> _logger;

    public ApplicationOutcomeService(
        IAppDbContext db,
        IAnalyticsService analytics,
        IOptions<Phase4Options> options,
        ILogger<ApplicationOutcomeService> logger)
    {
        _db = db;
        _analytics = analytics;
        _options = options;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ApplicationEventDto>> ListEventsAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
        await _db.ApplicationEvents.AsNoTracking()
            .Where(e => e.ApplicationId == applicationId)
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => new ApplicationEventDto(e.Id, e.ApplicationId, e.EventType, e.OccurredAt, e.Source, e.Notes, e.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<ApplicationEventDto> AddEventAsync(
        Guid applicationId,
        AddApplicationEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException($"Application '{applicationId}' was not found.");

        ValidateTransition(app.Outcome, request.EventType);

        var occurred = request.OccurredAt?.ToUniversalTime() ?? DateTime.UtcNow;
        var evt = new ApplicationEvent
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            EventType = request.EventType,
            OccurredAt = occurred,
            Source = "Manual",
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };
        _db.ApplicationEvents.Add(evt);

        app.Outcome = MapOutcome(request.EventType);
        app.Status = MapStatus(request.EventType, app.Status);
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("ApplicationOutcomeRecorded ApplicationId={ApplicationId} Event={Event}", applicationId, request.EventType);

        return new ApplicationEventDto(evt.Id, evt.ApplicationId, evt.EventType, evt.OccurredAt, evt.Source, evt.Notes, evt.CreatedAt);
    }

    public async Task<InterviewProbabilityDto> EstimateInterviewProbabilityAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Value.InterviewProbabilityEnabled)
        {
            return new InterviewProbabilityDto(0, ["Interview probability disabled"], "Estimate disabled");
        }

        var app = await _db.Applications.AsNoTracking()
            .Include(a => a.Job)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException($"Application '{applicationId}' was not found.");

        var match = await _db.JobMatches.AsNoTracking()
            .FirstOrDefaultAsync(m => m.JobId == app.JobId && m.CandidateProfileId == app.CandidateProfileId, cancellationToken);

        var factors = new List<string>();
        double score = 8;
        if (match is not null)
        {
            score += Math.Clamp(match.Score / 5.0, 0, 20);
            if (match.Score >= 85) factors.Add("Strong match score");
            else if (match.Score >= 70) factors.Add("Moderate match score");
            else factors.Add("Below typical apply threshold");
        }

        var roles = await _analytics.GetRolesAsync(cancellationToken);
        var role = roles.FirstOrDefault(r => r.Key == (app.RoleCategory ?? RoleCategoryNormalizer.Categorize(app.Job.Title)) && r.SampleMeaningful);
        if (role?.InterviewRate is double rr)
        {
            score += rr * 0.25;
            factors.Add($"Role '{role.Key}' historical interview rate {rr}% (n={role.Applications})");
        }

        var sources = await _analytics.GetSourcesAsync(cancellationToken);
        var source = sources.FirstOrDefault(s => s.Key == app.Job.Source && s.SampleMeaningful);
        if (source?.InterviewRate is double sr)
        {
            score += sr * 0.15;
            factors.Add($"Source '{source.Key}' historical interview rate {sr}% (n={source.Applications})");
        }

        if (app.Job.DiscoveredAt >= DateTime.UtcNow.AddDays(-14))
        {
            score += 3;
            factors.Add("Recent posting");
        }

        if (app.SelectedCvVersionId is not null)
        {
            var cvs = await _analytics.GetCvsAsync(cancellationToken);
            var cv = cvs.FirstOrDefault(c => c.Key == app.SelectedCvVersionId.Value.ToString() && c.SampleMeaningful);
            if (cv?.InterviewRate is double cr)
            {
                score += cr * 0.2;
                factors.Add($"CV variant above/near average historical performance (n={cv.Applications})");
            }
        }

        var probability = Math.Clamp(Math.Round(score, 1), 1, 75);
        if (factors.Count == 0) factors.Add("Limited historical data; heuristic defaults applied");
        return new InterviewProbabilityDto(probability, factors, "Estimate");
    }

    private static void ValidateTransition(ApplicationOutcome current, ApplicationEventType evt)
    {
        // Allow flexible manual corrections but block nonsense from Pending without apply for offer accept
        if (evt is ApplicationEventType.OfferAccepted or ApplicationEventType.OfferDeclined
            && current is not (ApplicationOutcome.Offer or ApplicationOutcome.Accepted or ApplicationOutcome.Declined))
        {
            throw new ValidationAppException("Offer accept/decline requires an Offer outcome first.");
        }
    }

    private static ApplicationOutcome MapOutcome(ApplicationEventType evt) => evt switch
    {
        ApplicationEventType.Submitted => ApplicationOutcome.Applied,
        ApplicationEventType.Rejected => ApplicationOutcome.Rejected,
        ApplicationEventType.InterviewInvited or ApplicationEventType.InterviewCompleted => ApplicationOutcome.Interview,
        ApplicationEventType.TechnicalInterview => ApplicationOutcome.TechnicalInterview,
        ApplicationEventType.FinalInterview => ApplicationOutcome.FinalInterview,
        ApplicationEventType.OfferReceived => ApplicationOutcome.Offer,
        ApplicationEventType.OfferAccepted => ApplicationOutcome.Accepted,
        ApplicationEventType.OfferDeclined => ApplicationOutcome.Declined,
        ApplicationEventType.Withdrawn => ApplicationOutcome.Withdrawn,
        ApplicationEventType.NoResponseMarked => ApplicationOutcome.NoResponse,
        _ => ApplicationOutcome.Pending
    };

    private static ApplicationStatus MapStatus(ApplicationEventType evt, ApplicationStatus current) => evt switch
    {
        ApplicationEventType.Submitted => ApplicationStatus.Applied,
        ApplicationEventType.Rejected => ApplicationStatus.Rejected,
        ApplicationEventType.InterviewInvited or ApplicationEventType.InterviewCompleted
            or ApplicationEventType.TechnicalInterview or ApplicationEventType.FinalInterview => ApplicationStatus.Interview,
        ApplicationEventType.OfferReceived or ApplicationEventType.OfferAccepted or ApplicationEventType.OfferDeclined => ApplicationStatus.Offer,
        ApplicationEventType.Withdrawn => ApplicationStatus.Skipped,
        _ => current
    };
}
