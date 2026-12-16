using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Msmo.Api.Middleware;
using Msmo.Modules.Bookings;
using Msmo.Modules.Chat;
using Msmo.Modules.Dictionary;
using Msmo.Modules.Doctors;
using Msmo.Modules.Identity;
using Msmo.Modules.Notifications;
using Msmo.Modules.Translation;
using Msmo.Shared;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var railwayPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(railwayPort))
{
    builder.WebHost.UseUrls($"http://+:{railwayPort}");
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.SetIsOriginAllowed(_ => true)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: true));
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Masmo (مسموع) API";
        document.Info.Version = "v1";
        document.Info.Description =
            "Arabic Sign-Language & Speech Therapy Platform Backend (.NET 11 Modular Monolith).\n" +
            "- Auth: Email-only + 6-digit 10-minute OTP via Brevo (no SMS/phone auth).\n" +
            "- Roles: Patient | Doctor.\n" +
            "- Bookings: CashAtClinic with PostgreSQL double-booking prevention.\n" +
            "- Real-Time Chat: SignalR /hubs/chat (?access_token=<jwt>).";

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Enter your JWT access token obtained from /api/auth/login or /api/auth/otp/verify."
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
        return Task.CompletedTask;
    });
});
builder.Services.AddSignalR();

builder.Services.AddMsmoShared(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddDoctorsModule(builder.Configuration);
builder.Services.AddBookingsModule(builder.Configuration);
builder.Services.AddChatModule(builder.Configuration);
builder.Services.AddDictionaryModule(builder.Configuration);
builder.Services.AddTranslationModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);

var jwtSection = builder.Configuration.GetSection("Jwt");
var signingKey = jwtSection["SigningKey"];
if (!builder.Environment.IsDevelopment() &&
    (string.IsNullOrWhiteSpace(signingKey) ||
     signingKey.StartsWith("CHANGE_ME", StringComparison.Ordinal) ||
     signingKey.Length < 32))
{
    throw new InvalidOperationException(
        "Jwt:SigningKey must be configured with a secure 32+ character secret outside Development.");
}
signingKey ??= "DEV_ONLY_FALLBACK_KEY_32_CHARS_MINIMUM_LENGTH";
var issuer = jwtSection["Issuer"] ?? "Masmo.Api";
var audience = jwtSection["Audience"] ?? "Masmo.Clients";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

var otpLimit = builder.Configuration.GetValue<int?>("RateLimiting:OtpPermitLimit") ?? 10;
var otpWindow = builder.Configuration.GetValue<int?>("RateLimiting:OtpWindowMinutes") ?? 15;
var aiLimit = builder.Configuration.GetValue<int?>("RateLimiting:AiPermitLimit") ?? 30;
var aiWindow = builder.Configuration.GetValue<int?>("RateLimiting:AiWindowMinutes") ?? 1;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("otp", opt =>
    {
        opt.PermitLimit = otpLimit;
        opt.Window = TimeSpan.FromMinutes(otpWindow);
        opt.QueueLimit = 0;
    });

    options.AddFixedWindowLimiter("ai", opt =>
    {
        opt.PermitLimit = aiLimit;
        opt.Window = TimeSpan.FromMinutes(aiWindow);
        opt.QueueLimit = 2;
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseForwardedHeaders();
app.UseCors();

var openApiEnabled = app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Enabled");
if (openApiEnabled)
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("Masmo (مسموع) API")
            .WithTheme(ScalarTheme.DeepSpace)
            .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
    });
    app.MapGet("/", () => Results.Redirect("/scalar/v1"))
        .ExcludeFromDescription()
        .AllowAnonymous();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "Masmo.Api" }))
    .WithTags("Health")
    .AllowAnonymous();

app.MapIdentityEndpoints();
app.MapDoctorsEndpoints();
app.MapBookingsEndpoints();
app.MapChatEndpoints();
app.MapDictionaryEndpoints();
app.MapTranslationEndpoints();
app.MapNotificationsEndpoints();

var isInMemory = string.Equals(
    app.Configuration["Database:Provider"],
    "InMemory",
    StringComparison.OrdinalIgnoreCase);
var migrateOnStartup = app.Configuration.GetValue<bool>("Database:MigrateOnStartup");

if (isInMemory || migrateOnStartup)
{
    await app.Services.EnsureIdentityDatabaseAsync(isInMemory);
    await app.Services.EnsureDoctorsDatabaseAsync(isInMemory);
    await app.Services.EnsureBookingsDatabaseAsync(isInMemory);
    await app.Services.EnsureChatDatabaseAsync(isInMemory);
    await app.Services.EnsureDictionaryDatabaseAsync(isInMemory);
    await app.Services.EnsureTranslationDatabaseAsync(isInMemory);
    await app.Services.EnsureNotificationsDatabaseAsync(isInMemory);
}

app.Run();

public partial class Program;
