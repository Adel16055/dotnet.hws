using Homework.Contracts;
using Homework.Data;
using Homework.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace Homework.Controllers;

[ApiController]
[Route("api/users/keycloak")]
public sealed class KeycloakController(UserService users, UserRepository repository, IConfiguration configuration) : ControllerBase
{
    [HttpPost("link")]
    public async Task<IActionResult> Link(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(configuration["Keycloak:Issuer"]))
            return NotFound();

        var authentication = await HttpContext.AuthenticateAsync("Keycloak");
        var subject = authentication.Principal?.FindFirst("homework:keycloak-subject")?.Value;
        if (!authentication.Succeeded || subject is null)
            return Unauthorized();

        var user = await users.AuthorizeAsync(request);
        if (user is null)
            return Unauthorized();

        return await repository.LinkKeycloakUserAsync(subject, user.Id)
            ? NoContent()
            : Conflict(new { message = "Этот аккаунт уже привязан." });
    }
}
