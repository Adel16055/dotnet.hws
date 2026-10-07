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
app.MapControllers();
app.Run();
