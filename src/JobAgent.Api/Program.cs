using Hangfire;
using Hangfire.Dashboard;
using JobAgent.Application;
using JobAgent.Application.Options;
using JobAgent.Api.Middleware;
using JobAgent.Infrastructure;
using JobAgent.Infrastructure.BackgroundJobs;
using JobAgent.Infrastructure.Persistence.Seed;
using JobAgent.Application.Security;
using JobAgent.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using System.Text.Json.Serialization;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using Microsoft.AspNetCore.HttpOverrides;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
var security = builder.Configuration.GetSection(SecurityOptions.SectionName).Get<SecurityOptions>() ?? new();
if (!builder.Environment.IsDevelopment() &&
    (string.IsNullOrWhiteSpace(security.JwtSigningKey) || string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection"))))
    throw new InvalidOperationException("Production requires a database connection string and Security:JwtSigningKey.");
var signingKey = string.IsNullOrWhiteSpace(security.JwtSigningKey) && builder.Environment.IsDevelopment()
    ? "development-only-signing-key-change-before-production-123456" : security.JwtSigningKey;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = security.JwtIssuer, ValidateAudience = true, ValidAudience = security.JwtAudience,
        ValidateLifetime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
    };
});
builder.Services.AddAuthorization(options =>
{
    if (!builder.Environment.IsDevelopment() || security.RequireAuthInDevelopment)
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    foreach (var permission in AppPermissions.All)
        options.AddPolicy(permission, policy => policy.RequireAssertion(context =>
            context.User.FindAll(System.Security.Claims.ClaimTypes.Role).Any(r => AppPermissions.ForRole(r.Value).Contains(permission))));
});
if ((builder.Configuration.GetSection(OpenTelemetryOptions.SectionName).Get<OpenTelemetryOptions>() ?? new()).Enabled)
    builder.Services.AddOpenTelemetry()
        .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation())
        .WithMetrics(metrics => metrics.AddRuntimeInstrumentation());
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("auth", o => { o.PermitLimit = 10; o.Window = TimeSpan.FromMinutes(1); });
    foreach (var policy in new[] { "ai", "discovery", "automation", "mailbox", "upload", "settings" })
        options.AddFixedWindowLimiter(policy, o => { o.PermitLimit = 30; o.Window = TimeSpan.FromMinutes(1); });
});
builder.Services.AddHealthChecks().AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "JobAgent API", Version = "v1" });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
            ?? ["http://localhost:5173"];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-XSS-Protection"] = "0";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'self'";
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var hangfireOptions = app.Configuration.GetSection(HangfireOptions.SectionName).Get<HangfireOptions>() ?? new();
if (hangfireOptions.DashboardEnabled && app.Environment.IsDevelopment())
{
    app.UseHangfireDashboard(hangfireOptions.DashboardPath, new DashboardOptions
    {
        Authorization = [new LocalRequestsOnlyAuthorizationFilter()]
    });
}

app.MapControllers();
app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapHealthChecks("/health/ready").AllowAnonymous();
app.MapGet("/api/version", (IConfiguration config) =>
{
    var assembly = Assembly.GetExecutingAssembly();
    var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? config["Release:Version"] ?? assembly.GetName().Version?.ToString() ?? "unknown";
    return Results.Ok(new { version, commit = Environment.GetEnvironmentVariable("GIT_COMMIT"), buildDate = assembly.GetCustomAttribute<AssemblyMetadataAttribute>()?.Value });
}).AllowAnonymous();

var databaseOptions = app.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new();
if (databaseOptions.AutoMigrate)
    await DatabaseSeeder.MigrateAsync(app.Services);
if (app.Environment.IsDevelopment())
{
    await DatabaseSeeder.SeedDataAsync(app.Services);
    await DatabaseSeeder.EnsureDotNetSearchProfilesAsync(app.Services);
}
using (var bootstrapScope = app.Services.CreateScope())
{
    var roleManager = bootstrapScope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole>>();
    foreach (var role in AppRoles.All)
        if (!await roleManager.RoleExistsAsync(role)) await roleManager.CreateAsync(new Microsoft.AspNetCore.Identity.IdentityRole(role));
    await bootstrapScope.ServiceProvider.GetRequiredService<IAuthService>().BootstrapOwnerIfNeededAsync();
}

var discoveryOptions = app.Configuration.GetSection(JobDiscoveryOptions.SectionName).Get<JobDiscoveryOptions>() ?? new();
var queueOptions = app.Configuration.GetSection(ApplicationQueueOptions.SectionName).Get<ApplicationQueueOptions>() ?? new();
var phase5Options = app.Configuration.GetSection(Phase5Options.SectionName).Get<Phase5Options>() ?? new();
var personalModeOptions = app.Configuration.GetSection(PersonalModeOptions.SectionName).Get<PersonalModeOptions>() ?? new();
var mailboxOptions = app.Configuration.GetSection(MailboxOptions.SectionName).Get<MailboxOptions>() ?? new();
using (var scope = app.Services.CreateScope())
{
    var recurringJobs = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
    if (discoveryOptions.Enabled)
    {
        recurringJobs.AddOrUpdate<JobDiscoveryBackgroundJob>(
            "job-discovery",
            job => job.ExecuteAsync(CancellationToken.None),
            discoveryOptions.Cron);
    }
    else
    {
        recurringJobs.RemoveIfExists("job-discovery");
    }

    if (queueOptions.Enabled)
    {
        recurringJobs.AddOrUpdate<ApplicationQueueProcessorJob>(
            "application-queue",
            job => job.ExecuteAsync(CancellationToken.None),
            queueOptions.Cron);
    }
    else
    {
        recurringJobs.RemoveIfExists("application-queue");
    }

    if (phase5Options.DailyAgentEnabled)
    {
        recurringJobs.AddOrUpdate<DailyJobAgentBackgroundJob>(
            "daily-job-agent",
            job => job.ExecuteAsync(CancellationToken.None),
            phase5Options.DailyAgentCron);
        recurringJobs.AddOrUpdate<TargetCompanyDiscoveryJob>(
            "target-company-discovery",
            job => job.ExecuteAsync(CancellationToken.None),
            phase5Options.TargetCompanyDiscoveryCron);
        recurringJobs.AddOrUpdate<AvailabilityVerificationJob>(
            "availability-verification",
            job => job.ExecuteAsync(CancellationToken.None),
            phase5Options.AvailabilityVerificationCron);
    }
    else
    {
        recurringJobs.RemoveIfExists("daily-job-agent");
        recurringJobs.RemoveIfExists("target-company-discovery");
        recurringJobs.RemoveIfExists("availability-verification");
    }

    if (personalModeOptions.Enabled && personalModeOptions.DailyRunEnabled)
    {
        recurringJobs.AddOrUpdate<PersonalDailyBackgroundJob>(
            "personal-daily-run",
            job => job.ExecuteAsync(CancellationToken.None),
            personalModeOptions.DailyRunCron);
    }
    else
    {
        recurringJobs.RemoveIfExists("personal-daily-run");
    }

    recurringJobs.AddOrUpdate<RematchProcessorJob>("rematch-processor", job => job.ExecuteAsync(CancellationToken.None), "*/5 * * * *");
    recurringJobs.AddOrUpdate<RetentionCleanupJob>("retention-cleanup", job => job.ExecuteAsync(CancellationToken.None), "0 3 * * *");
    if (mailboxOptions.Enabled)
        recurringJobs.AddOrUpdate<MailboxSyncJob>("mailbox-sync", job => job.ExecuteAsync(CancellationToken.None), mailboxOptions.SyncCron);
    else
        recurringJobs.RemoveIfExists("mailbox-sync");

    var backupOptions = app.Configuration.GetSection(BackupOptions.SectionName).Get<BackupOptions>() ?? new();
    if (backupOptions.Enabled)
        recurringJobs.AddOrUpdate<BackupJob>("database-backup", job => job.ExecuteAsync(CancellationToken.None), backupOptions.Cron);
    else
        recurringJobs.RemoveIfExists("database-backup");
}

app.Run();

public partial class Program;
