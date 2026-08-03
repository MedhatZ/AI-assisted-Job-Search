using JobAgent.Application.Ai;
using JobAgent.Application.Automation;
using JobAgent.Application.Documents;
using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Infrastructure.Ai;
using JobAgent.Infrastructure.Automation;
using JobAgent.Infrastructure.BackgroundJobs;
using JobAgent.Infrastructure.Documents;
using JobAgent.Infrastructure.JobSources;
using JobAgent.Infrastructure.Persistence;
using JobAgent.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Hangfire;
using Hangfire.PostgreSql;
using JobAgent.Application.Matching;
using JobAgent.Application.Security;
using JobAgent.Infrastructure.Identity;
using JobAgent.Infrastructure.Phase6;
using JobAgent.Application.Phase6;
using JobAgent.Application.Phase7;
using JobAgent.Infrastructure.Phase7;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;

namespace JobAgent.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MatchingOptions>(configuration.GetSection(MatchingOptions.SectionName));
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.Configure<JobDiscoveryOptions>(configuration.GetSection(JobDiscoveryOptions.SectionName));
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.Configure<JobSourcesOptions>(configuration.GetSection(JobSourcesOptions.SectionName));
        services.Configure<HangfireOptions>(configuration.GetSection(HangfireOptions.SectionName));
        services.Configure<AnswerMatchingOptions>(configuration.GetSection(AnswerMatchingOptions.SectionName));
        services.Configure<ApplicationAutomationOptions>(configuration.GetSection(ApplicationAutomationOptions.SectionName));
        services.Configure<ApplicationProvidersOptions>(configuration.GetSection(ApplicationProvidersOptions.SectionName));
        services.Configure<Phase4Options>(configuration.GetSection(Phase4Options.SectionName));
        services.Configure<Phase5Options>(configuration.GetSection(Phase5Options.SectionName));
        services.Configure<ApplicationQueueOptions>(configuration.GetSection(ApplicationQueueOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<BootstrapOptions>(configuration.GetSection(BootstrapOptions.SectionName));
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<MailboxOptions>(configuration.GetSection(MailboxOptions.SectionName));
        services.Configure<ProductionTestOptions>(configuration.GetSection(ProductionTestOptions.SectionName));
        services.Configure<BackupOptions>(configuration.GetSection(BackupOptions.SectionName));
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.SectionName));
        services.Configure<OpenTelemetryOptions>(configuration.GetSection(OpenTelemetryOptions.SectionName));
        services.Configure<PersonalModeOptions>(configuration.GetSection(PersonalModeOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        var keysPath = configuration["DataProtection:KeysPath"] ?? "dp-keys";
        Directory.CreateDirectory(keysPath);
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        services.AddHttpContextAccessor();
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequiredLength = 10;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
        }).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders().AddSignInManager();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<ISecretProtector, SecretProtector>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IRematchQueueService, RematchQueueService>();
        services.AddScoped<IRuntimeSettingsService, RuntimeSettingsService>();
        services.AddScoped<IFailedBackgroundTaskService, FailedBackgroundTaskService>();
        services.AddScoped<IRetentionCleanupService, RetentionCleanupService>();
        services.AddScoped<IOperationsService, OperationsService>();
        services.AddScoped<IOperationalAlertService, OperationalAlertService>();
        services.AddScoped<IReleaseReadinessService, ReleaseReadinessService>();
        services.AddScoped<IAuthorizedMailboxConnector, MockMailboxConnector>();
        services.AddScoped<IAuthorizedMailboxConnector, GoogleMailboxConnector>();
        services.AddScoped<IAuthorizedMailboxConnector, MicrosoftMailboxConnector>();
        services.AddScoped<IMailboxService, MailboxService>();
        services.AddHttpClient("MailboxOAuth", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
        });
        services.AddScoped<IMatchingConfigurationProvider, MatchingConfigurationProvider>();
        services.AddMemoryCache();
        services.AddScoped<IFileStorage, LocalFileStorage>();
        services.AddScoped<JobDiscoveryBackgroundJob>();
        services.AddScoped<ApplicationQueueProcessorJob>();
        services.AddScoped<DailyJobAgentBackgroundJob>();
        services.AddScoped<PersonalDailyBackgroundJob>();
        services.AddScoped<TargetCompanyDiscoveryJob>();
        services.AddScoped<AvailabilityVerificationJob>();
        services.AddScoped<MailboxSyncJob>();
        services.AddScoped<RematchProcessorJob>();
        services.AddScoped<RetentionCleanupJob>();
        services.AddScoped<BackupJob>();
        services.AddScoped<ICvTextExtractor, CvTextExtractor>();
        services.AddScoped<ICvDocumentGenerator, OpenXmlCvDocumentGenerator>();

        services.AddSingleton<IApplicationProvider, GreenhouseApplicationProvider>();
        services.AddSingleton<IApplicationProvider, LeverApplicationProvider>();
        services.AddSingleton<IApplicationProvider, AshbyApplicationProvider>();
        services.AddSingleton<IApplicationProvider, WorkdayApplicationProvider>();
        services.AddSingleton<IApplicationProvider, GenericApplicationProvider>();
        services.AddSingleton<IApplicationProviderResolver, ApplicationProviderResolver>();
        services.AddScoped<IApplicationAutomationEngine, PlaywrightApplicationAutomationEngine>();

        var sources = configuration.GetSection(JobSourcesOptions.SectionName).Get<JobSourcesOptions>() ?? new();
        if (sources.Mock.Enabled)
        {
            services.AddSingleton<IJobSource, MockJobSource>();
        }

        if (sources.Remotive.Enabled)
        {
            services.AddHttpClient<RemotiveJobSource>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobSourcesOptions>>().Value.Remotive;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 120));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
            });
            services.AddTransient<IJobSource>(sp => sp.GetRequiredService<RemotiveJobSource>());
        }

        services.AddSingleton<IJobSourceThrottle, JobSourceThrottle>();

        if (sources.Jobicy.Enabled)
        {
            services.AddHttpClient<JobicyJobSource>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobSourcesOptions>>().Value.Jobicy;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 120));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
            });
            services.AddTransient<ISearchableJobSource>(sp => sp.GetRequiredService<JobicyJobSource>());
        }

        if (sources.Arbeitsagentur.Enabled)
        {
            services.AddHttpClient<ArbeitsagenturJobSource>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobSourcesOptions>>().Value.Arbeitsagentur;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 120));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
            });
            services.AddTransient<ISearchableJobSource>(sp => sp.GetRequiredService<ArbeitsagenturJobSource>());
        }

        if (sources.Greenhouse.Enabled)
        {
            services.AddHttpClient<GreenhouseJobSource>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobSourcesOptions>>().Value.Greenhouse;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 120));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
            });
            services.AddTransient<IJobSource>(sp => sp.GetRequiredService<GreenhouseJobSource>());
        }

        if (sources.Lever.Enabled)
        {
            services.AddHttpClient<LeverJobSource>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobSourcesOptions>>().Value.Lever;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 120));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
            });
            services.AddTransient<IJobSource>(sp => sp.GetRequiredService<LeverJobSource>());
        }

        if (sources.Ashby.Enabled)
        {
            services.AddHttpClient<AshbyJobSource>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobSourcesOptions>>().Value.Ashby;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 120));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("JobAgent/2.0");
            });
            services.AddTransient<IJobSource>(sp => sp.GetRequiredService<AshbyJobSource>());
        }

        // Ensure at least Mock in Development if nothing enabled
        if (!sources.Mock.Enabled && !sources.Remotive.Enabled && !sources.Greenhouse.Enabled
            && !sources.Lever.Enabled && !sources.Ashby.Enabled
            && !sources.Jobicy.Enabled && !sources.Arbeitsagentur.Enabled)
        {
            services.AddSingleton<IJobSource, MockJobSource>();
        }

        var ai = configuration.GetSection(AiOptions.SectionName).Get<AiOptions>() ?? new();
        if (ai.Enabled && string.Equals(ai.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<IJobAiAnalyzer, OpenAiJobAiAnalyzer>((sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>().Value;
                var baseUrl = string.IsNullOrWhiteSpace(opts.BaseUrl)
                    ? "https://api.openai.com/v1/"
                    : opts.BaseUrl.TrimEnd('/') + "/";
                client.BaseAddress = new Uri(baseUrl);
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 10, 180));
                OpenAiGatewayClientConfigurer.Configure(client, baseUrl);
            });
        }
        else
        {
            services.AddSingleton<IJobAiAnalyzer, DisabledJobAiAnalyzer>();
        }

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString)));

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = 1;
        });

        return services;
    }
}
