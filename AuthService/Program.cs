using AuthService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Задайте Jwt__Key.");
if (System.Text.Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Ключ JWT должен содержать минимум 32 байта.");
var internalKey = builder.Configuration["InternalApiKey"]
    ?? throw new InvalidOperationException("Задайте InternalApiKey.");
if (string.IsNullOrWhiteSpace(internalKey))
    throw new InvalidOperationException("InternalApiKey не должен быть пустым.");
builder.Services.AddHttpClient<UsersClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["UsersApiUrl"]
        ?? throw new InvalidOperationException("Задайте UsersApiUrl."));
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.Add("X-Internal-Key", internalKey);
});
builder.Services.AddSingleton<TokenService>();
var app = builder.Build();
app.UseExceptionHandler();
app.MapControllers();
app.Run();
