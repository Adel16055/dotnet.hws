using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AuthService.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Services;

public sealed class TokenService(IConfiguration configuration)
{
    public TokenResponse Create(Guid userId)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(30);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        var token = new JwtSecurityToken(
            issuer: "homework-auth",
            audience: "homework-users",
            claims: [new Claim("sub", userId.ToString()), new Claim("jti", Guid.NewGuid().ToString())],
            notBefore: now,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expiresAt);
    }
}
