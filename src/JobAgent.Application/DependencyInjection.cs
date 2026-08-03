using FluentValidation;
using JobAgent.Application.Answers;
using JobAgent.Application.Analytics;
using JobAgent.Application.Automation;
using JobAgent.Application.Documents;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Matching;
using JobAgent.Application.Normalization;
using JobAgent.Application.Queue;
using JobAgent.Application.Services;
using JobAgent.Application.Phase5;
using JobAgent.Application.Personal;
using JobAgent.Application.JobSources;
using JobAgent.Application.Validators;
using Microsoft.Extensions.DependencyInjection;

namespace JobAgent.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<UpsertCandidateProfileRequestValidator>();
        services.AddScoped<IJobMatchingService, JobMatchingService>();
        services.AddSingleton<IJobRelevanceEvaluator, JobRelevanceEvaluator>();
        services.AddScoped<IJobRelevanceService, JobRelevanceService>();
        services.AddScoped<IHybridMatchingService, HybridMatchingService>();
        services.AddScoped<IJobMatchHybridService, JobMatchHybridService>();
        services.AddScoped<IJobMatchAiHybridRepairService, JobMatchAiHybridRepairService>();
        services.AddScoped<IJobNormalizer, JobNormalizer>();
        services.AddScoped<IDuplicateDetectionService, DuplicateDetectionService>();
        services.AddScoped<IApplicationAnswerMatcher, FuzzyApplicationAnswerMatcher>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ISkillService, SkillService>();
        services.AddScoped<ICvService, CvService>();
        services.AddScoped<IJobService, JobService>();
        services.AddScoped<IJobDiscoveryService, JobDiscoveryService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IApplicationService, ApplicationService>();
        services.AddScoped<IAnswerBankService, AnswerBankService>();
        services.AddScoped<IDiscoveryHistoryService, DiscoveryHistoryService>();
        services.AddScoped<IAiUsageService, AiUsageService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IApplicationFieldMapper, ApplicationFieldMapper>();
        services.AddScoped<IApplicationValidationService, ApplicationValidationService>();
        services.AddScoped<IJobApplicationService, JobApplicationService>();
        services.AddScoped<IReviewQueueService, ReviewQueueService>();
        services.AddSingleton<ISubmissionGate, SubmissionGate>();
        services.AddSingleton<ApplicationConcurrencyGate>();

        services.AddScoped<ICandidateFactValidationService, CandidateFactValidationService>();
        services.AddScoped<ICandidateFactService, CandidateFactService>();
        services.AddScoped<ICvParsingService, CvParsingService>();
        services.AddScoped<DeterministicCvTailoringService>();
        services.AddScoped<ICvTailoringService, OpenAiAwareCvTailoringService>();
        services.AddScoped<CoverLetterGenerationService>();
        services.AddScoped<ICoverLetterGenerationService, OpenAiAwareCoverLetterGenerationService>();
        services.AddScoped<ICvVersionService, CvVersionService>();
        services.AddScoped<ICoverLetterService, CoverLetterService>();
        services.AddScoped<IDocumentSelectionService, DocumentSelectionService>();
        services.AddScoped<IApplicationQueueService, ApplicationQueueService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IApplicationOutcomeService, ApplicationOutcomeService>();
        services.AddScoped<IProfileDiscoveryRunner, ProfileDiscoveryRunner>();
        services.AddScoped<IJobSearchProfileService, JobSearchProfileService>();
        services.AddScoped<ITargetCompanyService, TargetCompanyService>();
        services.AddScoped<IJobPriorityService, JobPriorityService>();
        services.AddScoped<IDailyJobAgentService, DailyJobAgentService>();
        services.AddScoped<IPersonalDailyRunService, PersonalDailyRunService>();
        services.AddScoped<IDailyActionService, DailyActionService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IApplicationFollowUpService, ApplicationFollowUpService>();
        services.AddScoped<IMatchingOptimizationService, MatchingOptimizationService>();
        services.AddScoped<IApplicationResponseService, ApplicationResponseService>();
        services.AddSingleton<IApplicationResponseClassifier, DeterministicApplicationResponseClassifier>();
        services.AddSingleton<IApplicationResponseSource, ManualImportResponseSource>();
        services.AddSingleton<IDocumentQualityService, DocumentQualityService>();
        services.AddScoped<IAiResultCache, AiResultCache>();
        services.AddScoped<IJobSourceHealthService, JobSourceHealthService>();
        services.AddScoped<IAtsBoardCatalog, AtsBoardCatalog>();
        services.AddSingleton<ISearchQueryPlanner, SearchQueryPlanner>();
        services.AddSingleton<IAiTextCompletion, DisabledAiTextCompletion>();
        return services;
    }
}
