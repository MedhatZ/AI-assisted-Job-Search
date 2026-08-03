using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Services;

public sealed class ApplicationService : IApplicationService
{
    private readonly IAppDbContext _db;

    public ApplicationService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ApplicationDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Applications
            .AsNoTracking()
            .OrderByDescending(a => a.UpdatedAt)
            .Select(a => new ApplicationDto(
                a.Id,
                a.JobId,
                a.Status,
                a.CreatedAt,
                a.UpdatedAt,
                a.Provider,
                a.SelectedCvId,
                a.ReadyForSubmitAt,
                a.AppliedAt,
                a.FailureCode,
                a.FailureMessage))
            .ToListAsync(cancellationToken);
    }

    public async Task<ApplicationDto> UpdateStatusAsync(
        Guid id,
        UpdateApplicationStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Application '{id}' was not found.");

        app.Status = request.Status;
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return new ApplicationDto(
            app.Id,
            app.JobId,
            app.Status,
            app.CreatedAt,
            app.UpdatedAt,
            app.Provider,
            app.SelectedCvId,
            app.ReadyForSubmitAt,
            app.AppliedAt,
            app.FailureCode,
            app.FailureMessage);
    }
}
