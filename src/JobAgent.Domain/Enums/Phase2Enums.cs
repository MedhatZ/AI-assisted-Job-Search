namespace JobAgent.Domain.Enums;

public enum AiAnalysisStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Skipped = 3
}

public enum DiscoveryRunStatus
{
    Running = 0,
    Completed = 1,
    Failed = 2,
    CompletedWithErrors = 3
}

public enum DiscoveryTrigger
{
    Manual = 0,
    Scheduled = 1
}

public enum AnswerCategory
{
    Personal = 0,
    Experience = 1,
    Technical = 2,
    Salary = 3,
    Availability = 4,
    WorkAuthorization = 5,
    Education = 6,
    Management = 7,
    Other = 8
}
