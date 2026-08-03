using JobAgent.Application.Ai;
using JobAgent.Domain.Enums;

namespace JobAgent.Infrastructure.Ai;

/// <summary>No-op analyzer used when AI is disabled.</summary>
public sealed class DisabledJobAiAnalyzer : IJobAiAnalyzer
{
    public Task<JobAiAnalysisResult> AnalyzeAsync(
        CandidateProfileContext candidate,
        JobContext job,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new JobAiAnalysisResult
        {
            Status = AiAnalysisStatus.Skipped,
            Summary = "AI analysis is disabled.",
            FitScore = 0,
            Recommendation = MatchDecision.Skip,
            Confidence = 0,
            Provider = "None",
            Model = "disabled"
        });
    }
}
