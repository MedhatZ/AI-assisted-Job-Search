namespace JobAgent.Domain.Enums;

public enum JobAvailabilityStatus
{
    Unknown = 0,
    Open = 1,
    Closed = 2,
    Expired = 3
}

public enum DailyActionType
{
    HighPriorityJob = 0,
    ReviewJob = 1,
    GenerateCv = 2,
    ApproveCv = 3,
    ApproveCoverLetter = 4,
    ResolveQuestion = 5,
    ReadyForSubmit = 6,
    FollowUp = 7,
    OutcomeUnknown = 8,
    Other = 9
}

public enum DailyActionStatus
{
    Pending = 0,
    Completed = 1,
    Dismissed = 2
}

public enum DailyAgentRunStatus
{
    Running = 0,
    Succeeded = 1,
    Partial = 2,
    Failed = 3
}

public enum MatchingSuggestionStatus
{
    Proposed = 0,
    Approved = 1,
    Rejected = 2,
    Applied = 3
}

public enum ApplicationResponseStatus
{
    Detected = 0,
    NeedsReview = 1,
    Confirmed = 2,
    Ignored = 3
}

public enum ResponseClassification
{
    Acknowledgement = 0,
    Rejected = 1,
    InterviewRequest = 2,
    Assessment = 3,
    TechnicalInterview = 4,
    FinalInterview = 5,
    Offer = 6,
    Other = 7,
    Unknown = 8
}

public enum NotificationType
{
    HighPriorityJob = 0,
    ReviewRequired = 1,
    CvReady = 2,
    CoverLetterReady = 3,
    ReadyForSubmit = 4,
    InterviewDetected = 5,
    OfferDetected = 6,
    QueueFailure = 7,
    Other = 8
}
