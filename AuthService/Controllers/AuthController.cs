using AuthService.Contracts;
using AuthService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(UsersClient users, TokenService tokens, ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        VerifiedUser? user;
        try
        {
            user = await users.VerifyAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Ошибка обращения к сервису пользователей.");
            return StatusCode(503, new { message = "Сервис пользователей недоступен." });
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Сервис пользователей не ответил вовремя.");
            return StatusCode(503, new { message = "Сервис пользователей недоступен." });
        }
        if (user is null)
        {
            logger.LogWarning("Неудачная попытка входа.");
            return Unauthorized(new { message = "Неверный логин или пароль." });
        }
        var token = tokens.Create(user.Id);
        logger.LogInformation("Выдан токен пользователю {UserId}.", user.Id);
        return Ok(token);
    }
}
