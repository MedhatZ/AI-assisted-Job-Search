using JobAgent.Application.Interfaces;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Services;

public sealed class DuplicateDetectionService : IDuplicateDetectionService
{
    private readonly IAppDbContext _db;

    public DuplicateDetectionService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Job?> FindDuplicateAsync(Job candidate, CancellationToken cancellationToken = default)
    {
        var byExternal = await _db.Jobs.FirstOrDefaultAsync(
            j => j.Source == candidate.Source && j.ExternalId == candidate.ExternalId,
            cancellationToken);
        if (byExternal is not null)
        {
            return byExternal;
        }

        var byOccurrence = await _db.JobSourceOccurrences
            .AsNoTracking()
            .Where(o => o.Source == candidate.Source && o.ExternalId == candidate.ExternalId)
            .Select(o => o.JobId)
            .FirstOrDefaultAsync(cancellationToken);
        if (byOccurrence != Guid.Empty)
        {
            return await _db.Jobs.FirstOrDefaultAsync(j => j.Id == byOccurrence, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(candidate.NormalizedUrl))
        {
            var byUrl = await _db.Jobs.FirstOrDefaultAsync(
                j => j.NormalizedUrl == candidate.NormalizedUrl,
                cancellationToken);
            if (byUrl is not null)
            {
                return byUrl;
            }
        }

        var byHash = await _db.Jobs.FirstOrDefaultAsync(
            j => j.ContentHash == candidate.ContentHash,
            cancellationToken);
        if (byHash is not null)
        {
            return byHash;
        }

        var title = candidate.Title.ToLower();
        var company = candidate.Company.ToLower();
        var candidates = await _db.Jobs
            .Where(j => j.Title.ToLower() == title && j.Company.ToLower() == company)
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(candidate.Location))
        {
            var byLocation = candidates.FirstOrDefault(j =>
                string.Equals(j.Location ?? string.Empty, candidate.Location, StringComparison.OrdinalIgnoreCase));
            if (byLocation is not null)
            {
                return byLocation;
            }
        }

        if (candidate.PostedAt is DateTime posted)
        {
            var near = candidates.FirstOrDefault(j =>
                j.PostedAt is DateTime p && Math.Abs((p - posted).TotalDays) <= 14);
            if (near is not null)
            {
                return near;
            }
        }

        return candidates[0];
    }
}
