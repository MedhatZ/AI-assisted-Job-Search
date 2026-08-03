namespace JobAgent.Domain.Enums;

/// <summary>
/// Whether a discovered job is a relevant candidate opportunity for the active profile.
/// Distinct from <see cref="MatchDecision"/> (Apply/Review/Skip) which applies only to relevant jobs.
/// </summary>
public enum JobCandidateRelevance
{
    Pending = 0,
    Relevant = 1,
    Irrelevant = 2
}
