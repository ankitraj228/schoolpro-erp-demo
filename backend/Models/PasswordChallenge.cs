namespace SchoolPro.Api.Models;

public sealed class PasswordChallenge
{
    public int UserId { get; set; }
    public int SchoolId { get; set; }
    public Guid RequestId { get; set; }
    public Guid Version { get; set; }
    public string? InviteHash { get; set; }
    public DateTime? InviteExpiresAt { get; set; }
    public string? SecretHash { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastSentAt { get; set; }
    public int Attempts { get; set; }
    public bool Verified { get; set; }
}
