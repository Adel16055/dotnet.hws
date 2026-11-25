using Homework.Contracts;
using Homework.Data;
using Homework.Models;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Homework.Services;

public sealed class DuplicateLoginException() : Exception("Пользователь с таким логином уже существует.");

public sealed class UserAccessException() : Exception("Нет доступа к пользователю.");

public sealed class UserService(UserRepository repository, IPasswordHasher<User> hasher, ILogger<UserService> logger)
{
    public async Task<UserResponse> CreateAsync(SaveUserRequest request)
    {
        var now = UtcNow();
        var user = new User { Login = request.Login, Name = request.Name.Trim(), CreatedDate = now, UpdatedDate = now };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        try
        {
            await repository.InsertAsync(user);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            logger.LogWarning("Логин уже занят при сохранении пользователя.");
            throw new DuplicateLoginException();
        }
        logger.LogInformation("Пользователь {UserId} создан.", user.Id);
        return ToResponse(user);
    }

    public async Task<UserResponse?> AuthorizeAsync(LoginRequest request)
    {
        var user = await repository.FindAsync(request.Login);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
            == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Неудачная попытка входа: неверный логин или пароль.");
            return null;
        }
        logger.LogInformation("Пользователь {UserId} вошёл в систему.", user.Id);
        return ToResponse(user);
    }

    public async Task<UserResponse?> EditAsync(string login, SaveUserRequest request, Guid userId)
    {
        var user = await repository.FindAsync(login);
        if (user is null)
        {
            logger.LogWarning("Редактирование невозможно: пользователь не найден.");
            return null;
        }
        if (user.Id != userId)
        {
            logger.LogWarning("Пользователь {UserId} попытался изменить чужую запись.", userId);
            throw new UserAccessException();
        }
        user.Login = request.Login;
        user.Name = request.Name.Trim();
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        user.UpdatedDate = UtcNow();
        bool updated;
        try
        {
            updated = await repository.UpdateAsync(user);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            logger.LogWarning("Логин уже занят при сохранении пользователя.");
            throw new DuplicateLoginException();
        }
        if (!updated)
        {
            logger.LogWarning("Пользователь {UserId} удалён до завершения редактирования.", user.Id);
            return null;
        }
        logger.LogInformation("Пользователь {UserId} изменён.", user.Id);
        return ToResponse(user);
    }

    public async Task<bool> DeleteAsync(string login, Guid userId)
    {
        var user = await repository.FindAsync(login);
        if (user is null)
        {
            logger.LogWarning("Удаление невозможно: пользователь не найден.");
            return false;
        }
        if (user.Id != userId)
        {
            logger.LogWarning("Пользователь {UserId} попытался удалить чужую запись.", userId);
            throw new UserAccessException();
        }
        var deleted = await repository.DeleteAsync(user.Id);
        if (deleted)
            logger.LogInformation("Пользователь удалён.");
        else
            logger.LogWarning("Удаление невозможно: пользователь не найден.");
        return deleted;
    }

    public async Task<IEnumerable<UserResponse>> GetAllAsync(UserFilter filter)
    {
        var users = await repository.GetAllAsync(filter);
        logger.LogInformation("Получен список пользователей. Количество: {Count}.", users.Count);
        return users.Select(ToResponse);
    }

    private static DateTime UtcNow()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
    }

    private static UserResponse ToResponse(User user) =>
        new(user.Id, user.Login, user.Name, user.CreatedDate, user.UpdatedDate);
}
