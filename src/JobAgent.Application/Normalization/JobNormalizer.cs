using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Normalization;

public sealed class JobNormalizer : IJobNormalizer
{
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex TrackingParamsRegex = new(
        @"([?&])(utm_[^=&]+|fbclid|gclid|ref|source)=[^&]*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Job Normalize(JobSourceResult sourceResult)
    {
        var title = Truncate(NormalizeText(sourceResult.Title), 200);
        var company = Truncate(NormalizeText(sourceResult.Company), 200);
        var description = sourceResult.Description?.Trim() ?? string.Empty;
        var normalizedUrl = NormalizeUrl(sourceResult.ApplicationUrl);
        var contentHash = ComputeContentHash(title, company, description);

        return new Job
        {
            Id = Guid.NewGuid(),
            ExternalId = Truncate(sourceResult.ExternalId.Trim(), 200),
            Source = Truncate(sourceResult.Source.Trim(), 100),
            Title = title,
            Company = company,
            Location = string.IsNullOrWhiteSpace(sourceResult.Location)
                ? null
                : Truncate(NormalizeText(sourceResult.Location), 200),
            WorkMode = sourceResult.WorkMode,
            Description = description,
            ApplicationUrl = string.IsNullOrWhiteSpace(sourceResult.ApplicationUrl)
                ? null
                : sourceResult.ApplicationUrl.Trim(),
            SalaryMin = sourceResult.SalaryMin,
            SalaryMax = sourceResult.SalaryMax,
            Currency = string.IsNullOrWhiteSpace(sourceResult.Currency)
                ? null
                : sourceResult.Currency.Trim().ToUpperInvariant(),
            PostedAt = sourceResult.PostedAt,
            DiscoveredAt = DateTime.UtcNow,
            NormalizedUrl = normalizedUrl,
            ContentHash = contentHash,
            FirstSeenAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            AvailabilityStatus = JobAvailabilityStatus.Open
        };
    }

    public static string NormalizeText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return WhitespaceRegex.Replace(value.Trim(), " ");
    }

    public static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;
        return value[..maxLength];
    }

    public static string? NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return url.Trim().ToLowerInvariant();
        }

        var builder = new UriBuilder(uri)
        {
            Scheme = uri.Scheme.ToLowerInvariant(),
            Host = uri.Host.ToLowerInvariant(),
            Port = uri.IsDefaultPort ? -1 : uri.Port,
            Fragment = string.Empty
        };

        var query = TrackingParamsRegex.Replace(builder.Query, string.Empty);
        query = query.TrimStart('?').TrimStart('&');
        builder.Query = query;

        var path = builder.Path.TrimEnd('/');
        builder.Path = string.IsNullOrEmpty(path) ? "/" : path;

        return builder.Uri.ToString().TrimEnd('/');
    }

    public static string ComputeContentHash(string title, string company, string description)
    {
        var payload = $"{title.ToLowerInvariant()}|{company.ToLowerInvariant()}|{description.ToLowerInvariant()}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static WorkMode ParseWorkMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return WorkMode.Unknown;
        }

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized.Contains("remote") || normalized.Contains("work from home") || normalized.Contains("wfh"))
        {
            return WorkMode.Remote;
        }

        if (normalized.Contains("hybrid"))
        {
            return WorkMode.Hybrid;
        }

        if (normalized.Contains("on-site") || normalized.Contains("onsite") || normalized.Contains("on site") || normalized.Contains("office"))
        {
            return WorkMode.OnSite;
        }

        return WorkMode.Unknown;
    }
}
