using JobAgent.Application.Automation;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.Automation;

public sealed class GreenhouseApplicationProvider : ApplicationProviderBase
{
    public GreenhouseApplicationProvider(
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ILogger<GreenhouseApplicationProvider> logger)
        : base(options, providerOptions, logger)
    {
    }

    public override string Name => "Greenhouse";
    public override bool SupportsAutoSubmit => true;

    public override bool CanHandle(Uri applicationUrl)
    {
        if (!ProviderOptions.Value.Greenhouse.Enabled)
        {
            return false;
        }

        var host = applicationUrl.Host.ToLowerInvariant();
        return host.Contains("greenhouse.io", StringComparison.Ordinal)
               || host.Contains("boards.greenhouse", StringComparison.Ordinal)
               || applicationUrl.AbsoluteUri.Contains("greenhouse", StringComparison.OrdinalIgnoreCase);
    }

    public override Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default) =>
        FillCommonAsync(context, page, allowSubmit: context.AutoSubmitAllowed, cancellationToken);
}

public sealed class LeverApplicationProvider : ApplicationProviderBase
{
    public LeverApplicationProvider(
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ILogger<LeverApplicationProvider> logger)
        : base(options, providerOptions, logger)
    {
    }

    public override string Name => "Lever";
    public override bool SupportsAutoSubmit => true;

    public override bool CanHandle(Uri applicationUrl)
    {
        if (!ProviderOptions.Value.Lever.Enabled)
        {
            return false;
        }

        var host = applicationUrl.Host.ToLowerInvariant();
        return host.Contains("lever.co", StringComparison.Ordinal)
               || applicationUrl.AbsoluteUri.Contains("jobs.lever.co", StringComparison.OrdinalIgnoreCase);
    }

    public override async Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default)
    {
        // Lever cover letters are not auto-generated; only fill if mapped/verified.
        return await FillCommonAsync(context, page, allowSubmit: context.AutoSubmitAllowed, cancellationToken);
    }
}

public sealed class GenericApplicationProvider : ApplicationProviderBase
{
    public GenericApplicationProvider(
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ILogger<GenericApplicationProvider> logger)
        : base(options, providerOptions, logger)
    {
    }

    public override string Name => "Generic";
    public override bool SupportsAutoSubmit => ProviderOptions.Value.Generic.AutoSubmitAllowed;

    public override bool CanHandle(Uri applicationUrl) => ProviderOptions.Value.Generic.Enabled;

    public override async Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default)
    {
        var allowSubmit = context.AutoSubmitAllowed;
        var result = await FillCommonAsync(context, page, allowSubmit, cancellationToken);
        if (result.Outcome == ApplicationAutomationOutcome.ReadyForSubmit && context.DryRun)
        {
            return new ApplicationProviderResult
            {
                Outcome = ApplicationAutomationOutcome.ReadyForSubmit,
                FailureCode = result.FailureCode,
                FailureMessage = result.FailureMessage ?? "Dry-run complete — review the screenshot before submitting.",
                FinalUrl = result.FinalUrl,
                ScreenshotBytes = result.ScreenshotBytes,
                Steps = result.Steps,
                ReviewIssues = result.ReviewIssues,
                FilledFields = result.FilledFields,
                ReachedSubmitStep = result.ReachedSubmitStep
            };
        }

        return result;
    }
}

public sealed class AshbyApplicationProvider : ApplicationProviderBase
{
    public AshbyApplicationProvider(
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ILogger<AshbyApplicationProvider> logger)
        : base(options, providerOptions, logger)
    {
    }

    public override string Name => "Ashby";
    public override bool SupportsAutoSubmit => true;

    public override bool CanHandle(Uri applicationUrl)
    {
        if (!ProviderOptions.Value.Ashby.Enabled)
        {
            return false;
        }

        var host = applicationUrl.Host.ToLowerInvariant();
        var url = applicationUrl.AbsoluteUri.ToLowerInvariant();
        return host.Contains("ashbyhq.com", StringComparison.Ordinal)
               || host.Contains("jobs.ashby", StringComparison.Ordinal)
               || url.Contains("ashbyhq.com", StringComparison.Ordinal)
               || url.Contains("data-ashby", StringComparison.Ordinal);
    }

    public override Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default) =>
        FillCommonAsync(context, page, allowSubmit: context.AutoSubmitAllowed, cancellationToken);
}

public sealed class WorkdayApplicationProvider : ApplicationProviderBase
{
    public WorkdayApplicationProvider(
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ILogger<WorkdayApplicationProvider> logger)
        : base(options, providerOptions, logger)
    {
    }

    public override string Name => "Workday";
    public override bool SupportsAutoSubmit => false;

    public override bool CanHandle(Uri applicationUrl)
    {
        if (!ProviderOptions.Value.Workday.Enabled)
        {
            return false;
        }

        var host = applicationUrl.Host.ToLowerInvariant();
        return host.Contains("myworkdayjobs.com", StringComparison.Ordinal)
               || host.Contains("workday.com", StringComparison.Ordinal);
    }

    public override async Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default)
    {
        var steps = new List<ApplicationAutomationStepResult>();
        var (blocked, blockResult) = await DetectBlockersAsync(page, steps, cancellationToken);
        if (blocked)
        {
            return blockResult!;
        }

        var content = (await page.ContentAsync()).ToLowerInvariant();
        var hasSimpleForm = await page.CountAsync("input[type='file']") > 0
            && (await page.CountAsync("input[type='email']") > 0 || await page.CountAsync("input[name='email']") > 0)
            && !ContainsAny(content, "create account", "sign in to workday", "workday account");

        var markedSimple = await page.IsVisibleAsync("[data-testid='workday-simple-apply']")
            || await page.IsVisibleAsync("#workday-simple-apply");

        if (hasSimpleForm || markedSimple)
        {
            // Conservative: only fill known fields; still no auto-submit by default.
            return await FillCommonAsync(context, page, allowSubmit: false, cancellationToken);
        }

        steps.Add(Step("ProviderUnsupported", null, AutomationStepResult.NeedsReview, "Workday flow too complex for safe automation"));
        var shot = await SafeScreenshot(page, cancellationToken);
        return ReviewResult(
            ApplicationReviewReason.ProviderUnsupported,
            "Workday application requires manual action (complex or unsupported flow).",
            shot,
            steps);
    }
}

public sealed class ApplicationProviderResolver : IApplicationProviderResolver
{
    private readonly IReadOnlyList<IApplicationProvider> _providers;
    private readonly IOptions<ApplicationProvidersOptions> _options;

    public ApplicationProviderResolver(
        IEnumerable<IApplicationProvider> providers,
        IOptions<ApplicationProvidersOptions> options)
    {
        _providers = providers.ToList();
        _options = options;
    }

    public IApplicationProvider Resolve(Uri applicationUrl)
    {
        var specific = _providers
            .Where(p => p is not GenericApplicationProvider)
            .FirstOrDefault(p => p.CanHandle(applicationUrl));

        if (specific is not null)
        {
            return specific;
        }

        return _providers.OfType<GenericApplicationProvider>().FirstOrDefault()
               ?? _providers.First(p => p.CanHandle(applicationUrl));
    }

    public IReadOnlyList<ApplicationProviderInfo> ListProviders()
    {
        var o = _options.Value;
        return
        [
            new ApplicationProviderInfo("Greenhouse", o.Greenhouse.Enabled, o.Greenhouse.AutoSubmitAllowed,
                ["boards.greenhouse.io", "job-boards.greenhouse.io"]),
            new ApplicationProviderInfo("Lever", o.Lever.Enabled, o.Lever.AutoSubmitAllowed, ["jobs.lever.co"]),
            new ApplicationProviderInfo("Ashby", o.Ashby.Enabled, o.Ashby.AutoSubmitAllowed, ["jobs.ashbyhq.com", "ashbyhq.com"]),
            new ApplicationProviderInfo("Workday", o.Workday.Enabled, false, ["myworkdayjobs.com"]),
            new ApplicationProviderInfo("Generic", o.Generic.Enabled, false, ["*"])
        ];
    }
}
