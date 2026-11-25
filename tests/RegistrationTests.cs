using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Homework.Tests;

public sealed class RegistrationTests : IAsyncLifetime
{
    private static readonly HttpClient Users = new() { BaseAddress = new Uri("http://localhost:5080") };
    private static readonly HttpClient Auth = new() { BaseAddress = new Uri("http://localhost:5081") };
    private const string Password = "TestPassword123!";
    private readonly string login = $"test_{Guid.NewGuid():N}";
    private JsonElement user;
    private string token = "";
    private bool deleted;

    public async Task InitializeAsync()
    {
        using var response = await Users.PostAsJsonAsync("/api/users", new { login, name = "Test", password = Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        user = await response.Content.ReadFromJsonAsync<JsonElement>();
        token = await GetToken(login);
    }

    public async Task DisposeAsync()
    {
        if (deleted || user.ValueKind == JsonValueKind.Undefined)
            return;
        if (token.Length == 0)
            token = await GetToken(login);
        using var response = await ChangeUser(HttpMethod.Delete, login, token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public void RegistrationDoesNotExposePassword()
    {
        Assert.Equal(login, user.GetProperty("login").GetString());
        Assert.False(user.TryGetProperty("password", out _));
        Assert.False(user.TryGetProperty("passwordHash", out _));
    }

    [Fact]
    public async Task DuplicateLoginReturnsConflict()
    {
        using var response = await Users.PostAsJsonAsync("/api/users",
            new { login = login.ToUpperInvariant(), name = "Test", password = Password });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ShortPasswordReturnsBadRequest()
    {
        using var response = await Users.PostAsJsonAsync("/api/users",
            new { login = login + "_invalid", name = "Test", password = "123" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WrongPasswordReturnsUnauthorized()
    {
        using var response = await Auth.PostAsJsonAsync("/api/auth/login", new { login, password = "wrong" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task ChangesRequireValidToken(string? invalidToken)
    {
        using var edit = await ChangeUser(HttpMethod.Put, login, invalidToken);
        using var delete = await ChangeUser(HttpMethod.Delete, login, invalidToken);
        Assert.Equal(HttpStatusCode.Unauthorized, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    [Fact]
    public async Task CannotChangeAnotherUser()
    {
        var otherLogin = login + "_other";
        using var registration = await Users.PostAsJsonAsync("/api/users",
            new { login = otherLogin, name = "Other", password = Password });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var otherToken = await GetToken(otherLogin);
        try
        {
            using var edit = await ChangeUser(HttpMethod.Put, otherLogin, token);
            using var delete = await ChangeUser(HttpMethod.Delete, otherLogin, token);
            Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        }
        finally
        {
            using var cleanup = await ChangeUser(HttpMethod.Delete, otherLogin, otherToken);
            Assert.Equal(HttpStatusCode.NoContent, cleanup.StatusCode);
        }
    }

    [Fact]
    public async Task OwnerCanEditAndDelete()
    {
        using var edit = await ChangeUser(HttpMethod.Put, login, token);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var users = await Users.GetFromJsonAsync<JsonElement[]>("/api/users");
        var saved = Assert.Single(users!, item => item.GetProperty("login").GetString() == login);
        Assert.Equal("Updated", saved.GetProperty("name").GetString());

        using var delete = await ChangeUser(HttpMethod.Delete, login, token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        deleted = true;
        using var response = await Auth.PostAsJsonAsync("/api/auth/login", new { login, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("created")]
    [InlineData("updated")]
    public async Task DateFilterIncludesMatchingUser(string field)
    {
        var date = Uri.EscapeDataString(user.GetProperty(field + "Date").GetString()!);
        var matches = await Users.GetFromJsonAsync<JsonElement[]>($"/api/users?{field}From={date}&{field}To={date}");
        Assert.Contains(matches!, item => item.GetProperty("login").GetString() == login);
        var old = await Users.GetFromJsonAsync<JsonElement[]>($"/api/users?{field}To=2000-01-01T00:00:00Z");
        Assert.DoesNotContain(old!, item => item.GetProperty("login").GetString() == login);
        using var invalid = await Users.GetAsync($"/api/users?{field}From=2030-01-01&{field}To=2020-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task InternalEndpointRequiresServiceKey()
    {
        using var response = await Users.PostAsJsonAsync("/internal/users/verify", new { login, password = Password });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<string> GetToken(string username)
    {
        using var response = await Auth.PostAsJsonAsync("/api/auth/login", new { login = username, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return result.GetProperty("accessToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> ChangeUser(HttpMethod method, string username, string? accessToken)
    {
        using var request = new HttpRequestMessage(method, "/api/users/" + username);
        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (method == HttpMethod.Put)
            request.Content = JsonContent.Create(new { login = username, name = "Updated", password = Password });
        return await Users.SendAsync(request);
    }
}
