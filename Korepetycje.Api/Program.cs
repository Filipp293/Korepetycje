using System.Threading.RateLimiting;
using Korepetycje.Api.Data;
using Korepetycje.Api.Services;
using Korepetycje.Api.Settings;
using Microsoft.AspNetCore.RateLimiting;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Ustawienia i połączenie z MongoDB
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDbSettings"));

builder.Services.AddSingleton<MongoDbContext>();

// Rejestracja pamięci podręcznej dla lockoutu logowania
builder.Services.AddMemoryCache();

// Konfiguracja Rate Limitera na IP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("LoginIpPolicy", httpContext =>
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

// Rejestracja serwisów aplikacji
builder.Services.AddScoped<IAuthService, MongoAuthService>();
builder.Services.AddScoped<IEmailService, MockEmailService>();

// Kontrolery i autoryzacja
builder.Services.AddControllers();
builder.Services.AddAuthorization();

// Dokumentacja OpenAPI (Scalar)
builder.Services.AddOpenApi();

// Polityka CORS dla Blazora
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseCors("AllowFrontend");
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();