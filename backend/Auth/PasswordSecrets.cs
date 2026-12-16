using System.Security.Cryptography;
using System.Text;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Auth;

public sealed class PasswordSecrets(IConfiguration configuration)
{
    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string NewCode() => RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");

    public PasswordChallenge CreateInvitation(int userId, int schoolId, string token) => new()
    {
        UserId = userId,
        SchoolId = schoolId,
        InviteHash = Protect("invite", token),
        InviteExpiresAt = DateTime.UtcNow.AddHours(24),
        RequestId = Guid.NewGuid(),
        Version = Guid.NewGuid()
    };

    public string Protect(string purpose, string secret)
    {
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!);
        return Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"schoolpro/password/{purpose}/{secret}")));
    }

    public bool Verify(string purpose, string secret, string? stored) => stored is not null &&
        CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Protect(purpose, secret)), Convert.FromHexString(stored));
}
