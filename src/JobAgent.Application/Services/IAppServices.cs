using JobAgent.Application.DTOs;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Services;

public interface IProfileService
{
    Task<CandidateProfileDto?> GetAsync(CancellationToken cancellationToken = default);
    Task<CandidateProfileDto> UpsertAsync(UpsertCandidateProfileRequest request, CancellationToken cancellationToken = default);
    Task<CandidateProfileDto> SetSkillsAsync(SetCandidateSkillsRequest request, CancellationToken cancellationToken = default);
}

public interface ISkillService
{
    Task<IReadOnlyList<SkillDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<SkillDto> CreateAsync(CreateSkillRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface ICvService
{
    Task<IReadOnlyList<CvDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<CvDto> UploadAsync(Stream content, string fileName, string contentType, long length, CancellationToken cancellationToken = default);
    Task SetPrimaryAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IJobService
{
    Task<PagedResult<JobListItemDto>> ListAsync(JobQuery query, CancellationToken cancellationToken = default);
    Task<JobDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<JobMatchDto> RematchAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<JobDetailDto> UpdateDecisionAsync(Guid jobId, UpdateJobDecisionRequest request, CancellationToken cancellationToken = default);
    Task<int> DeleteBySourceAsync(string source, CancellationToken cancellationToken = default);
    Task<int> RecalculateDecisionsAsync(CancellationToken cancellationToken = default);
}

public interface IJobDiscoveryService
{
    Task<DiscoverJobsSummaryDto> DiscoverAsync(CancellationToken cancellationToken = default);
    Task<DiscoverJobsSummaryDto> DiscoverAsync(DiscoveryTrigger triggeredBy, CancellationToken cancellationToken = default);
    Task<DiscoverJobsSummaryDto> DiscoverAsync(JobAgent.Application.JobSources.JobSearchCriteria criteria, DiscoveryTrigger triggeredBy, CancellationToken cancellationToken = default);
    Task<JobAiAnalysisDto> AnalyzeJobAsync(Guid jobId, CancellationToken cancellationToken = default);
}

public interface IDashboardService
{
    Task<DashboardMetricsDto> GetMetricsAsync(CancellationToken cancellationToken = default);
}

public interface IApplicationService
{
    Task<IReadOnlyList<ApplicationDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ApplicationDto> UpdateStatusAsync(Guid id, UpdateApplicationStatusRequest request, CancellationToken cancellationToken = default);
}

public interface IAnswerBankService
{
    Task<IReadOnlyList<ApplicationAnswerDto>> ListAsync(string? search, AnswerCategory? category, CancellationToken cancellationToken = default);
    Task<ApplicationAnswerDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApplicationAnswerDto> CreateAsync(UpsertApplicationAnswerRequest request, CancellationToken cancellationToken = default);
    Task<ApplicationAnswerDto> UpdateAsync(Guid id, UpsertApplicationAnswerRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MatchAnswerResponse> MatchAsync(MatchAnswerRequest request, CancellationToken cancellationToken = default);
}

public interface IDiscoveryHistoryService
{
    Task<IReadOnlyList<DiscoveryRunDto>> ListAsync(int take = 20, CancellationToken cancellationToken = default);
    Task<DiscoveryRunDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IAiUsageService
{
    Task<AiUsageSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
}

public interface ISettingsService
{
    Task<RuntimeSettingsDto> GetAsync(CancellationToken cancellationToken = default);
}
