namespace JobAgent.Domain.Enums;

public enum ApplicationReviewStatus
{
    Pending = 0,
    Resolved = 1,
    Skipped = 2,
    Cancelled = 3
}

public enum ApplicationReviewReason
{
    UnknownQuestion = 0,
    LowConfidence = 1,
    MissingRequiredField = 2,
    UnsupportedField = 3,
    Captcha = 4,
    LoginRequired = 5,
    ProviderUnsupported = 6,
    UnexpectedPage = 7,
    SubmissionUncertain = 8,
    Other = 9
}

public enum AutomationRunStatus
{
    Running = 0,
    ReadyForSubmit = 1,
    NeedsReview = 2,
    Succeeded = 3,
    Failed = 4,
    Cancelled = 5,
    AlreadyApplied = 6
}

public enum AutomationStepResult
{
    Success = 0,
    Skipped = 1,
    Failed = 2,
    NeedsReview = 3
}
