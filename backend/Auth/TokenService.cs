using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Auth;

public class TokenService(IConfiguration config)
{
    public string Create(User user, SchoolMembership? membership = null)
    {
        var hours = int.TryParse(config["Jwt:ExpiresHours"], out var parsed) ? parsed : 8;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.IsPlatformAdmin ? "PlatformAdmin" : membership?.Role.ToString() ?? ""),
            new("platform_admin", user.IsPlatformAdmin ? "true" : "false"),
            new("auth_version", user.AuthVersion.ToString())
        };
        if (membership is not null) claims.Add(new Claim("school_id", membership.SchoolId.ToString()));

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(hours),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
