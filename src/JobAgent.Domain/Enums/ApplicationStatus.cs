namespace JobAgent.Domain.Enums;

public enum ApplicationStatus
{
    Discovered = 0,
    Analyzed = 1,
    Qualified = 2,
    NeedsReview = 3,
    Applying = 4,
    Applied = 5,
    Failed = 6,
    Skipped = 7,
    Rejected = 8,
    Interview = 9,
    Offer = 10,
    ReadyForSubmit = 11
}
