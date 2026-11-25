using Homework.Contracts;
using Homework.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Homework.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UserService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] UserFilter filter) => Ok(await service.GetAllAsync(filter));

    [HttpPost]
    public async Task<IActionResult> Create(SaveUserRequest request)
    {
        UserResponse user;
        try
        {
            user = await service.CreateAsync(request);
        }
        catch (DuplicateLoginException ex) { return Conflict(new { message = ex.Message }); }
        return StatusCode(201, user);
    }

    [Authorize]
    [HttpPut("{login}")]
    public async Task<IActionResult> Edit(string login, SaveUserRequest request)
    {
        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        UserResponse? user;
        try
        {
            user = await service.EditAsync(login, request, userId);
        }
        catch (DuplicateLoginException ex) { return Conflict(new { message = ex.Message }); }
        catch (UserAccessException) { return Forbid(); }
        return user is null ? NotFound() : Ok(user);
    }

    [Authorize]
    [HttpDelete("{login}")]
    public async Task<IActionResult> Delete(string login)
    {
        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        bool deleted;
        try
        {
            deleted = await service.DeleteAsync(login, userId);
        }
        catch (UserAccessException) { return Forbid(); }
        return deleted ? NoContent() : NotFound();
    }
}
