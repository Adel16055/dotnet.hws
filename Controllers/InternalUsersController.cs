using System.Security.Cryptography;
using System.Text;
using Homework.Contracts;
using Homework.Services;
using Microsoft.AspNetCore.Mvc;

namespace Homework.Controllers;

[ApiController]
[Route("internal/users")]
public sealed class InternalUsersController(UserService service, IConfiguration configuration) : ControllerBase
{
    [HttpPost("verify")]
    public async Task<IActionResult> Verify(LoginRequest request)
    {
        var suppliedKey = Request.Headers["X-Internal-Key"].ToString();
        var expectedKey = configuration["InternalApiKey"]!;
        if (!CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(suppliedKey), Encoding.UTF8.GetBytes(expectedKey)))
            return StatusCode(403);
        var user = await service.AuthorizeAsync(request);
        return user is null ? Unauthorized() : Ok(new { user.Id });
    }
}
