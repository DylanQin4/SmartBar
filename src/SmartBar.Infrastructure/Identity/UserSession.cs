namespace SmartBar.Infrastructure.Identity;

public class UserSession
{
    public Guid Id { get; init; }
    public string TokenHash { get; init; } = string.Empty;
    public Guid UserId { get; init; }
    public bool IsExclusiveCashier { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime LastSeenAt { get; set; }
    public DateTime ExpiresAt { get; init; }
    public DateTime? EndedAt { get; set; }
}
