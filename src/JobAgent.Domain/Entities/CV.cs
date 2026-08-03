namespace JobAgent.Domain.Entities;

public class CV
{
    public Guid Id { get; set; }
    public Guid CandidateProfileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime UploadedAt { get; set; }

    public CandidateProfile CandidateProfile { get; set; } = null!;
}
