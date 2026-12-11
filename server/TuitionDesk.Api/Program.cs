using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TuitionDesk.Api.Data;
using TuitionDesk.Api.Endpoints;
using TuitionDesk.Api.Hubs;
using TuitionDesk.Api.Models;
using TuitionDesk.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(cfg.GetConnectionString("Db")));

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSignalR().AddJsonProtocol(o =>
    o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!)),
    };
    // SignalR from the browser sends the token in the query string.
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            var token = ctx.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs/sync"))
                ctx.Token = token;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization(o => o.AddPolicy("Admin", p => p.RequireRole(nameof(UserRole.Admin))));

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(cfg.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

builder.Services.AddHttpClient<WhatsAppClient>(c =>
{
    c.BaseAddress = new Uri(cfg["WhatsApp:ServiceUrl"] ?? "http://localhost:3001");
    c.DefaultRequestHeaders.Add("X-Secret", cfg["WhatsApp:Secret"] ?? "");
    c.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddScoped<Sync>();
builder.Services.AddScoped<MessageDispatcher>();
builder.Services.AddScoped<ReplyHandler>();
builder.Services.AddSingleton<FeeGenerator>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<FeeGenerator>());
builder.Services.AddHostedService<ReminderScheduler>();

var app = builder.Build();

await Seed(app);

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapHub<SyncHub>("/hubs/sync");
app.MapHub<DeviceHub>("/hubs/device");
Endpoints.MapAll(app);

app.Run();

static async Task Seed(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var cfg = scope.ServiceProvider.GetRequiredService<IConfiguration>();

    // First version: create the schema directly. Switch to EF migrations once the model settles.
    await db.Database.EnsureCreatedAsync();

    if (!await db.Users.AnyAsync())
    {
        foreach (var u in cfg.GetSection("SeedUsers").GetChildren())
        {
            db.Users.Add(new User
            {
                Name = u["Name"]!,
                Phone = Clock.NormalizePhone(u["Phone"]),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(u["Password"]!),
                Role = Enum.Parse<UserRole>(u["Role"] ?? "Member"),
                Language = u["Language"] ?? "hi"
            });
        }
    }

    if (!await db.PausePhrases.AnyAsync())
        db.PausePhrases.AddRange(ReplyHandler.DefaultPhrases.Select(p => new PausePhrase { Phrase = p }));

    await db.SaveChangesAsync();
}
