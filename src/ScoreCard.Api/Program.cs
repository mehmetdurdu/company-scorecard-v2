using System.Text.Json.Serialization;
using Mediator;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ScoreCard.Api.Endpoints;
using ScoreCard.Api.Http;
using ScoreCard.Api.Seed;
using ScoreCard.Application;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Behaviors;
using ScoreCard.Infrastructure;
using ScoreCard.Infrastructure.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddMediator((MediatorOptions o) =>
{
    o.ServiceLifetime = ServiceLifetime.Scoped;
    o.Assemblies = [typeof(ScoreCard.Application.AssemblyMarker)];
    // docs/architecture.md pipeline order: validation → RBAC → tenant (telemetry, cache: later slices)
    o.PipelineBehaviors = [typeof(ValidationBehavior<,>), typeof(AuthorizationBehavior<,>), typeof(TenantBehavior<,>)];
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<AuthOptions>, TimeProvider>((jwt, auth, clock) =>
    {
        jwt.MapInboundClaims = false;
        jwt.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var sid = context.Principal?.FindFirst(ScoreCardClaims.Session)?.Value;
                var tokens = context.HttpContext.RequestServices.GetRequiredService<TokenService>();
                if (!Guid.TryParse(sid, out var family) || !await tokens.IsSessionActiveAsync(family, context.HttpContext.RequestAborted))
                {
                    context.Fail("session ended");
                }
            },
        };
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = auth.Value.Issuer,
            ValidAudience = auth.Value.Audience,
            IssuerSigningKey = TokenService.SigningKey(auth.Value),
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ScoreCardClaims.Name,
            RoleClaimType = ScoreCardClaims.Role,
            // plan R5: token lifetime is judged by the app's TimeProvider, so tests control the clock
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = clock.GetUtcNow().UtcDateTime;
                return (notBefore is null || notBefore <= now) && expires is not null && now < expires;
            },
        };
    });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.Converters.Add(new MoneyJsonConverter());
});

var app = builder.Build();

if (args.Length > 0 && args[0] == "seed")
{
    return await SeedCommand.RunAsync(app);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurityHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapOrganizationEndpoints();
app.MapScorecardEndpoints();
app.MapQuoteEndpoints();
app.MapCustomerEndpoints();
app.MapUserEndpoints();
app.MapJobEndpoints();
app.MapTargetEndpoints();
app.MapExpenseEndpoints();

await app.RunAsync();
return 0;
