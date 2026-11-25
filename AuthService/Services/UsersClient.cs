using System.Net;
using AuthService.Contracts;

namespace AuthService.Services;

public sealed class UsersClient(HttpClient client)
{
    public async Task<VerifiedUser?> VerifyAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("internal/users/verify", request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<VerifiedUser>(cancellationToken)
            ?? throw new HttpRequestException("Пустой ответ сервиса пользователей.");
    }
}
