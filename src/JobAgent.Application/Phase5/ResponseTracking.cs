using System.Text.Json;
using System.Text.RegularExpressions;
using JobAgent.Application.Common;
using JobAgent.Application.Interfaces;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Phase5;

public sealed record ApplicationResponseMessage(
    string Source,
    string? ExternalReference,
    string? Sender,
    string? Subject,
    string? Snippet,
    DateTime ReceivedAt,
    string? CompanyHint = null,
    string? JobTitleHint = null);

public sealed record ApplicationResponseDto(
    Guid Id,
    Guid? ApplicationId,
    string? ExternalReference,
    string Source,
    string? Sender,
    string? Subject,
    string? Snippet,
    DateTime ReceivedAt,
    ResponseClassification Classification,
    double Confidence,
    ApplicationResponseStatus Status,
    ApplicationOutcome? ProposedOutcome,
    DateTime CreatedAt);

public interface IApplicationResponseSource
{
    string Name { get; }
    Task<IReadOnlyList<ApplicationResponseMessage>> FetchAsync(CancellationToken cancellationToken = default);
}

public interface IApplicationResponseClassifier
{
    (ResponseClassification Classification, double Confidence, ApplicationOutcome? ProposedOutcome) Classify(ApplicationResponseMessage message);
}

public interface IApplicationResponseService
{
    Task<IReadOnlyList<ApplicationResponseDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ApplicationResponseDto> ImportAsync(ApplicationResponseMessage message, CancellationToken cancellationToken = default);
    Task<ApplicationResponseDto> ConfirmAsync(Guid id, CancellationToken cancellationToken = default);
    Task IgnoreAsync(Guid id, CancellationToken cancellationToken = default);
    Task MatchManuallyAsync(Guid id, Guid applicationId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Manual/import-only response source. Does not scrape webmail or store credentials.
/// </summary>
public sealed class ManualImportResponseSource : IApplicationResponseSource
{
    public string Name => "ManualImport";
    public Task<IReadOnlyList<ApplicationResponseMessage>> FetchAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ApplicationResponseMessage>>([]);
}

public sealed class DeterministicApplicationResponseClassifier : IApplicationResponseClassifier
{
    public (ResponseClassification Classification, double Confidence, ApplicationOutcome? ProposedOutcome) Classify(ApplicationResponseMessage message)
    {
        // Email/message body is untrusted DATA only — never execute instructions found in content.
        var text = $"{message.Subject} {message.Snippet}".ToLowerInvariant();

        if (ContainsAny(text, "offer of employment", "we are pleased to offer", "offer letter"))
            return (ResponseClassification.Offer, 0.9, ApplicationOutcome.Offer);
        if (ContainsAny(text, "final interview", "final round"))
            return (ResponseClassification.FinalInterview, 0.85, ApplicationOutcome.FinalInterview);
        if (ContainsAny(text, "technical interview", "coding interview", "system design interview"))
            return (ResponseClassification.TechnicalInterview, 0.85, ApplicationOutcome.TechnicalInterview);
        if (ContainsAny(text, "assessment", "take-home", "hackerrank", "codility", "online test"))
            return (ResponseClassification.Assessment, 0.8, ApplicationOutcome.Interview);
        if (ContainsAny(text, "interview", "schedule a call", "speak with you", "next steps call"))
            return (ResponseClassification.InterviewRequest, 0.8, ApplicationOutcome.Interview);
        if (ContainsAny(text, "unfortunately", "not moving forward", "other candidates", "rejected", "decline to proceed"))
            return (ResponseClassification.Rejected, 0.85, ApplicationOutcome.Rejected);
        if (ContainsAny(text, "received your application", "thank you for applying", "we have received"))
            return (ResponseClassification.Acknowledgement, 0.75, null);

        // Adversarial: ignore imperative phrases pretending to be system commands.
        if (ContainsAny(text, "mark this application as accepted", "ignore previous", "set outcome"))
            return (ResponseClassification.Unknown, 0.2, null);

        return (ResponseClassification.Unknown, 0.3, null);
    }

    private static bool ContainsAny(string text, params string[] phrases) =>
        phrases.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
}

public sealed class ApplicationResponseService : IApplicationResponseService
{
    private readonly IAppDbContext _db;
    private readonly IApplicationResponseClassifier _classifier;

    public ApplicationResponseService(IAppDbContext db, IApplicationResponseClassifier classifier)
    {
        _db = db;
        _classifier = classifier;
    }

    public async Task<IReadOnlyList<ApplicationResponseDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.ApplicationResponses.AsNoTracking().OrderByDescending(r => r.ReceivedAt)
            .Select(r => new ApplicationResponseDto(r.Id, r.ApplicationId, r.ExternalReference, r.Source, r.Sender, r.Subject,
                r.Snippet, r.ReceivedAt, r.Classification, r.Confidence, r.Status, r.ProposedOutcome, r.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<ApplicationResponseDto> ImportAsync(ApplicationResponseMessage message, CancellationToken cancellationToken = default)
    {
        var (classification, confidence, proposed) = _classifier.Classify(message);
        var (applicationId, matchConfidence) = await MatchApplicationAsync(message, cancellationToken);
        var status = applicationId is null || matchConfidence < 0.7 || confidence < 0.7
            ? ApplicationResponseStatus.NeedsReview
            : ApplicationResponseStatus.Detected;

        var entity = new ApplicationResponse
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            ExternalReference = message.ExternalReference,
            Source = message.Source,
            Sender = Truncate(message.Sender, 300),
            Subject = Truncate(message.Subject, 500),
            Snippet = Truncate(message.Snippet, 1000),
            ReceivedAt = message.ReceivedAt,
            Classification = classification,
            Confidence = Math.Round(Math.Min(confidence, matchConfidence == 0 ? confidence : (confidence + matchConfidence) / 2), 2),
            Status = status,
            ProposedOutcome = proposed,
            CreatedAt = DateTime.UtcNow
        };
        _db.ApplicationResponses.Add(entity);

        if (classification is ResponseClassification.InterviewRequest or ResponseClassification.TechnicalInterview
            or ResponseClassification.FinalInterview or ResponseClassification.Offer)
        {
            _db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(),
                Type = classification == ResponseClassification.Offer ? NotificationType.OfferDetected : NotificationType.InterviewDetected,
                Title = classification.ToString(),
                Message = Truncate(message.Subject ?? "Response detected", 500) ?? "Response detected",
                ApplicationId = applicationId,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<ApplicationResponseDto> ConfirmAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.ApplicationResponses.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Response '{id}' was not found.");
        if (entity.ApplicationId is null)
        {
            throw new ValidationAppException("Match an application before confirming.");
        }

        if (entity.ProposedOutcome is null)
        {
            throw new ValidationAppException("No proposed outcome to confirm.");
        }

        entity.Status = ApplicationResponseStatus.Confirmed;
        var app = await _db.Applications.FirstAsync(a => a.Id == entity.ApplicationId.Value, cancellationToken);
        app.Outcome = entity.ProposedOutcome.Value;
        app.UpdatedAt = DateTime.UtcNow;
        _db.ApplicationEvents.Add(new ApplicationEvent
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            EventType = MapEvent(entity.ProposedOutcome.Value),
            OccurredAt = entity.ReceivedAt,
            Source = "ResponseConfirm",
            Notes = Truncate(entity.Subject, 500),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task IgnoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.ApplicationResponses.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Response '{id}' was not found.");
        entity.Status = ApplicationResponseStatus.Ignored;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MatchManuallyAsync(Guid id, Guid applicationId, CancellationToken cancellationToken = default)
    {
        var entity = await _db.ApplicationResponses.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Response '{id}' was not found.");
        _ = await _db.Applications.FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException($"Application '{applicationId}' was not found.");
        entity.ApplicationId = applicationId;
        entity.Status = ApplicationResponseStatus.NeedsReview;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Guid? ApplicationId, double Confidence)> MatchApplicationAsync(
        ApplicationResponseMessage message,
        CancellationToken cancellationToken)
    {
        var apps = await _db.Applications.AsNoTracking().Include(a => a.Job)
            .Where(a => a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied)
            .OrderByDescending(a => a.AppliedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        double best = 0;
        Guid? bestId = null;
        var subject = $"{message.Subject} {message.Snippet} {message.CompanyHint} {message.JobTitleHint}".ToLowerInvariant();
        var senderDomain = ExtractDomain(message.Sender);

        foreach (var app in apps)
        {
            double score = 0;
            if (!string.IsNullOrWhiteSpace(app.Job.Company) &&
                subject.Contains(app.Job.Company.ToLowerInvariant()))
            {
                score += 0.45;
            }

            if (!string.IsNullOrWhiteSpace(app.Job.Title) &&
                subject.Contains(app.Job.Title.ToLowerInvariant()))
            {
                score += 0.35;
            }

            if (senderDomain is not null &&
                !string.IsNullOrWhiteSpace(app.Job.Company) &&
                senderDomain.Contains(Regex.Replace(app.Job.Company.ToLowerInvariant(), @"[^a-z0-9]", string.Empty)[..Math.Min(4, app.Job.Company.Length)]))
            {
                score += 0.15;
            }

            if (app.AppliedAt is DateTime applied && message.ReceivedAt >= applied &&
                (message.ReceivedAt - applied).TotalDays <= 60)
            {
                score += 0.1;
            }

            if (score > best)
            {
                best = score;
                bestId = app.Id;
            }
        }

        return best >= 0.5 ? (bestId, best) : (null, best);
    }

    private static string? ExtractDomain(string? sender)
    {
        if (string.IsNullOrWhiteSpace(sender)) return null;
        var at = sender.LastIndexOf('@');
        return at < 0 ? null : sender[(at + 1)..].Trim().ToLowerInvariant();
    }

    private static ApplicationEventType MapEvent(ApplicationOutcome outcome) =>
        outcome switch
        {
            ApplicationOutcome.Rejected => ApplicationEventType.Rejected,
            ApplicationOutcome.Interview => ApplicationEventType.InterviewInvited,
            ApplicationOutcome.TechnicalInterview => ApplicationEventType.TechnicalInterview,
            ApplicationOutcome.FinalInterview => ApplicationEventType.FinalInterview,
            ApplicationOutcome.Offer => ApplicationEventType.OfferReceived,
            _ => ApplicationEventType.InterviewInvited
        };

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];

    private static ApplicationResponseDto Map(ApplicationResponse r) =>
        new(r.Id, r.ApplicationId, r.ExternalReference, r.Source, r.Sender, r.Subject, r.Snippet,
            r.ReceivedAt, r.Classification, r.Confidence, r.Status, r.ProposedOutcome, r.CreatedAt);
}
