using System.Text.Json;
using System.Text.Json.Serialization;
using CompanyScorecard.Application;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Infrastructure;
using CompanyScorecard.Persistence;
using CompanyScorecard.Persistence.Seeding;
using CompanyScorecard.WebAPI.Configuration;
using CompanyScorecard.WebAPI.Endpoints;
using CompanyScorecard.WebAPI.ExceptionHandling;
using CompanyScorecard.WebAPI.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using CoreLogger = NArchitecture.Core.CrossCuttingConcerns.Logging.Abstraction.ILogger;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    // Secrets live in the gitignored .env; real environment variables win.
    DotEnvFile.LoadFromAncestors(builder.Environment.ContentRootPath);
    builder.Configuration.AddEnvironmentVariables();
}

var settings = ScorecardSettings.FromConfiguration(builder.Configuration, builder.Environment);

builder.Services
    .AddApplicationServices()
    .AddPersistenceServices(settings.ConnectionString)
    .AddInfrastructureServices();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddSingleton(new JwtTokenSettings(settings.JwtSigningKey));
builder.Services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
builder.Services.AddSingleton<IPasswordCredentialHasher, IdentityPasswordCredentialHasher>();
builder.Services.AddSingleton<CoreLogger, CoreLoggerAdapter>();
builder.Services.AddSingleton<SignInAddressLimiter>();
builder.Services.AddSingleton<SignInRateLimitFilter>();

// Spec 0017, plan R5: the client address is the socket address; X-Forwarded-For is honored only from a proxy listed in
// Network:TrustedProxies (empty by default — set at deployment). The framework's default trust of loopback is removed, and the
// middleware runs only when a proxy is listed: with both lists empty it would trust every sender.
var trustedProxies = builder.Configuration.GetSection("Network:TrustedProxies").Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    options.ForwardLimit = 1;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
    foreach (var proxy in trustedProxies)
    {
        options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    }
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtTokenSettings, TimeProvider>((options, tokenSettings, timeProvider) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new()
        {
            ValidIssuer = JwtTokenSettings.Issuer,
            ValidAudience = JwtTokenSettings.Audience,
            IssuerSigningKey = tokenSettings.SigningKey,
            ValidAlgorithms = [JwtTokenSettings.Algorithm],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,

            // 15-minute lifetime judged by TimeProvider (docs/conventions.md: "now" only from TimeProvider).
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = timeProvider.GetUtcNow().UtcDateTime;
                return expires is { } expiry && now < expiry && (notBefore is not { } start || start <= now);
            },
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = context =>
            {
                context.HandleResponse();
                return ProblemResponses.WriteSessionEndedAsync(context.Response);
            },
        };
    });

// Every endpoint needs a valid token unless it opts out (only sign-in does).
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Quote enums are SCREAMING_SNAKE on the wire (WON, REVISED_SENT, ...), registered before the general
// converter, which serializes the other enums (Role) as their English names.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<QuoteStatus>(JsonNamingPolicy.SnakeCaseUpper));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<LostReason>(JsonNamingPolicy.SnakeCaseUpper));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<CloseOutcome>(JsonNamingPolicy.SnakeCaseUpper));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<JobStatus>(JsonNamingPolicy.SnakeCaseUpper));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<PlanItemType>(JsonNamingPolicy.SnakeCaseUpper));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<PlanItemState>(JsonNamingPolicy.SnakeCaseUpper));
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Malformed JSON or an unbindable query value throws BadHttpRequestException in every environment
// (the default is Development only), so ScorecardExceptionMiddleware answers with ProblemDetails.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

var app = builder.Build();

// Build the singleton password hasher (and with it the dummy credential, CB-5) at startup in every environment,
// so the first sign-in after a process start does not pay for the dummy hash.
_ = app.Services.GetRequiredService<IPasswordCredentialHasher>();

if (app.Environment.IsDevelopment())
{
    await app.Services.InitializeDevelopmentDatabaseAsync(app.Configuration);
}

// Spec 0017, requirement 14: one start-up line in every environment with the count of credentials not in the current format.
await CredentialCensus.LogAsync(app.Services, app.Logger);

if (trustedProxies.Length > 0)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<ScorecardExceptionMiddleware>();

// A 4xx/5xx the framework sets without a body or an exception (415, 405, unknown route 404) gets the
// same plain ProblemDetails; responses that already have a body are left as they are.
app.UseStatusCodePages(context => ProblemResponses.WriteStatusCodeAsync(context.HttpContext.Response));
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapCustomerEndpoints();
app.MapQuoteEndpoints();
app.MapJobEndpoints();
app.MapExpenseEndpoints();
app.MapExpenseCategoryEndpoints();
app.MapScorecardEndpoints();
app.MapOrganizationEndpoints();
app.MapTargetEndpoints();
app.MapUserEndpoints();

await app.RunAsync();

public partial class Program;
