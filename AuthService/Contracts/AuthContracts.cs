using System.ComponentModel.DataAnnotations;

namespace AuthService.Contracts;

public sealed class LoginRequest
{
    [Required, StringLength(50)]
    public string Login { get; set; } = "";
    [Required, StringLength(128)]
    public string Password { get; set; } = "";
}

public sealed record VerifiedUser(Guid Id);
public sealed record TokenResponse(string AccessToken, string TokenType, DateTime ExpiresAt);
