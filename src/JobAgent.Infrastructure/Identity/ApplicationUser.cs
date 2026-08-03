using Microsoft.AspNetCore.Identity;

namespace JobAgent.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public bool IsDisabled { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
