namespace JobAgent.Domain.Enums;

public enum CvVersionType
{
    Master = 0,
    Tailored = 1
}

public enum DocumentVersionStatus
{
    Draft = 0,
    NeedsReview = 1,
    Approved = 2,
    Rejected = 3,
    Archived = 4
}

public enum CandidateFactProvenance
{
    Profile = 0,
    MasterCv = 1,
    VerifiedAnswer = 2,
    ManualEntry = 3
}

public enum CandidateFactVerification
{
    Verified = 0,
    Extracted = 1,
    NeedsReview = 2,
    Rejected = 3
}

public enum CandidateFactSection
{
    Identity = 0,
    ProfessionalSummary = 1,
    Skills = 2,
    EmploymentHistory = 3,
    Projects = 4,
    Education = 5,
    Certifications = 6,
    Leadership = 7,
    Achievements = 8,
    Technologies = 9
}

public enum ApplicationQueueStatus
{
    Pending = 0,
    Processing = 1,
    NeedsReview = 2,
    ReadyForSubmit = 3,
    Completed = 4,
    Failed = 5,
    Cancelled = 6
}

public enum ApplicationOutcome
{
    Pending = 0,
    Applied = 1,
    Rejected = 2,
    Interview = 3,
    TechnicalInterview = 4,
    FinalInterview = 5,
    Offer = 6,
    Accepted = 7,
    Declined = 8,
    Withdrawn = 9,
    NoResponse = 10
}

public enum ApplicationEventType
{
    ApplicationCreated = 0,
    DryRunCompleted = 1,
    Submitted = 2,
    Rejected = 3,
    InterviewInvited = 4,
    InterviewCompleted = 5,
    TechnicalInterview = 6,
    FinalInterview = 7,
    OfferReceived = 8,
    OfferAccepted = 9,
    OfferDeclined = 10,
    Withdrawn = 11,
    Queued = 12,
    CvSelected = 13,
    CoverLetterSelected = 14,
    NoResponseMarked = 15
}

public enum AiOperationType
{
    JobAnalysis = 0,
    CvParsing = 1,
    CvTailoring = 2,
    CoverLetterGeneration = 3,
    StrategyExplanation = 4,
    ResponseClassification = 5
}
