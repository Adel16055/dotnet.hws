using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Homework.Data;
using Homework.Handlers;
using Homework.Models;
using Homework.Services;
using Microsoft.AspNetCore.Identity;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<ExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(NpgsqlDataSource.Create(
    builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Задайте ConnectionStrings__Postgres")));
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Задайте Jwt__Key.");
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Ключ JWT должен содержать минимум 32 байта.");
if (string.IsNullOrWhiteSpace(builder.Configuration["InternalApiKey"]))
    throw new InvalidOperationException("Задайте InternalApiKey.");
var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);
authentication.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = "homework-auth",
        ValidateAudience = true,
        ValidAudience = "homework-users",
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.Zero
    };
});
var keycloakIssuer = builder.Configuration["Keycloak:Issuer"];
if (!string.IsNullOrWhiteSpace(keycloakIssuer))
{
    authentication.AddJwtBearer("Keycloak", options =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = !builder.Configuration.GetValue<bool>("Keycloak:AllowHttp");
        options.MetadataAddress = builder.Configuration["Keycloak:MetadataAddress"]
            ?? $"{keycloakIssuer}/.well-known/openid-configuration";
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = keycloakIssuer,
            ValidateAudience = true,
            ValidAudience = "homework-users",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                if (context.Principal?.Identity is not System.Security.Claims.ClaimsIdentity identity
                    || identity.FindFirst("sub") is not { } subject
                    || string.IsNullOrWhiteSpace(subject.Value)
                    || identity.FindFirst("typ")?.Value != "Bearer")
                {
                    context.Fail("Invalid Keycloak access token.");
                    return;
                }
                identity.RemoveClaim(subject);
                var repository = context.HttpContext.RequestServices.GetRequiredService<UserRepository>();
                var userId = await repository.FindKeycloakUserAsync(subject.Value);
                var claims = new System.Security.Claims.ClaimsIdentity();
                claims.AddClaim(new("homework:keycloak-subject", subject.Value));
                if (userId is Guid id)
                    claims.AddClaim(new("sub", id.ToString()));
                foreach (var claim in identity.FindAll("homework:keycloak-subject").ToArray())
                    identity.RemoveClaim(claim);
                context.Principal.AddIdentity(claims);
            }
        };
    });
}
builder.Services.AddAuthorization(options =>
{
    var schemes = string.IsNullOrWhiteSpace(keycloakIssuer)
        ? new[] { JwtBearerDefaults.AuthenticationScheme }
        : new[] { JwtBearerDefaults.AuthenticationScheme, "Keycloak" };
    options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(schemes)
        .RequireAuthenticatedUser()
        .RequireAssertion(context => Guid.TryParse(context.User.FindFirst("sub")?.Value, out _))
        .Build();
});
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var repository = scope.ServiceProvider.GetRequiredService<UserRepository>();
    try
    {
        await repository.InitializeAsync();
    }
    catch (Exception exception)
    {
        app.Logger.LogError(exception, "Не удалось подготовить базу данных.");
        throw;
    }
}
app.Logger.LogInformation("База данных готова.");
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
