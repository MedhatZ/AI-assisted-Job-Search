using JobAgent.Application.Automation;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace JobAgent.Infrastructure.Automation;

public sealed class PlaywrightBrowserPage : IBrowserPage, IAsyncDisposable
{
    private readonly IPage _page;

    public PlaywrightBrowserPage(IPage page) => _page = page;

    public async Task GotoAsync(string url, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
    }

    public Task<string> UrlAsync() => Task.FromResult(_page.Url);
    public async Task<string> TitleAsync() => await _page.TitleAsync();
    public async Task<string> ContentAsync() => await _page.ContentAsync();

    public async Task FillAsync(string selector, string value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.FillAsync(selector, value);
    }

    public async Task SelectOptionAsync(string selector, string value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.SelectOptionAsync(selector, value);
    }

    public async Task CheckAsync(string selector, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.CheckAsync(selector);
    }

    public async Task ClickAsync(string selector, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.ClickAsync(selector);
    }

    public async Task SetInputFilesAsync(string selector, string filePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.SetInputFilesAsync(selector, filePath);
    }

    public async Task WaitForSelectorAsync(string selector, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _page.WaitForSelectorAsync(selector);
    }

    public async Task<bool> IsVisibleAsync(string selector)
    {
        try
        {
            return await _page.IsVisibleAsync(selector);
        }
        catch
        {
            return false;
        }
    }

    public async Task<int> CountAsync(string selector) => await _page.Locator(selector).CountAsync();

    public async Task<string?> GetAttributeAsync(string selector, string name) =>
        await _page.GetAttributeAsync(selector, name);

    public async Task<string?> InnerTextAsync(string selector)
    {
        try
        {
            return await _page.InnerTextAsync(selector);
        }
        catch
        {
            return null;
        }
    }

    public async Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _page.ScreenshotAsync(new PageScreenshotOptions { FullPage = true });
    }

    public async Task<IReadOnlyList<DetectedFormField>> DetectFieldsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var fields = await _page.EvalOnSelectorAllAsync<DetectedFormFieldDto[]>(
            "input, textarea, select",
            @"elements => elements.map((el, index) => {
                const id = el.id;
                let label = '';
                if (id) {
                  const lab = document.querySelector(`label[for=""${id}""]`);
                  if (lab) label = lab.textContent || '';
                }
                if (!label) {
                  const parentLabel = el.closest('label');
                  if (parentLabel) label = parentLabel.textContent || '';
                }
                const name = el.getAttribute('name') || '';
                const type = (el.getAttribute('type') || el.tagName || '').toLowerCase();
                const required = el.required || el.getAttribute('aria-required') === 'true';
                const isFile = type === 'file';
                let selector = '';
                if (name) selector = `${el.tagName.toLowerCase()}[name=""${name}""]`;
                else if (id) selector = `#${CSS.escape(id)}`;
                else selector = `${el.tagName.toLowerCase()}:nth-of-type(${index + 1})`;
                return {
                  selector,
                  name,
                  label: (label || el.getAttribute('aria-label') || el.getAttribute('placeholder') || name || '').trim().slice(0, 300),
                  type,
                  role: el.getAttribute('role'),
                  required,
                  isFileUpload: isFile
                };
            })");

        return fields.Select(f => new DetectedFormField(
            f.Selector ?? string.Empty,
            f.Name,
            f.Label,
            f.Type,
            f.Role,
            f.Required,
            f.IsFileUpload)).ToList();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private sealed class DetectedFormFieldDto
    {
        public string? Selector { get; set; }
        public string? Name { get; set; }
        public string? Label { get; set; }
        public string? Type { get; set; }
        public string? Role { get; set; }
        public bool Required { get; set; }
        public bool IsFileUpload { get; set; }
    }
}

public sealed class PlaywrightApplicationAutomationEngine : IApplicationAutomationEngine
{
    private readonly IEnumerable<IApplicationProvider> _providers;
    private readonly IApplicationProviderResolver _resolver;
    private readonly IFileStorage _files;
    private readonly IOptions<ApplicationAutomationOptions> _options;
    private readonly ILogger<PlaywrightApplicationAutomationEngine> _logger;

    public PlaywrightApplicationAutomationEngine(
        IEnumerable<IApplicationProvider> providers,
        IApplicationProviderResolver resolver,
        IFileStorage files,
        IOptions<ApplicationAutomationOptions> options,
        ILogger<PlaywrightApplicationAutomationEngine> logger)
    {
        _providers = providers;
        _resolver = resolver;
        _files = files;
        _options = options;
        _logger = logger;
    }

    public async Task<ApplicationAutomationResult> ExecuteAsync(
        ApplicationAutomationRequest request,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        if (!opts.Enabled)
        {
            // Still allow dry-run fixture/local automation when disabled only for submit?
            // Spec: Enabled: false by default — prepare/run dry still useful in tests.
            // Keep engine runnable for dry runs; submit path gated in JobApplicationService.
        }

        var uri = new Uri(request.Context.ApplicationUrl);
        var provider = !string.IsNullOrWhiteSpace(request.ProviderHint)
            ? _providers.FirstOrDefault(p => string.Equals(p.Name, request.ProviderHint, StringComparison.OrdinalIgnoreCase))
              ?? _resolver.Resolve(uri)
            : _resolver.Resolve(uri);

        _logger.LogInformation("AutomationStarted Provider={Provider} ApplicationId={ApplicationId}",
            provider.Name, request.Context.ApplicationId);

        using var playwright = await Playwright.CreateAsync();
        var browserType = opts.Browser.Equals("Firefox", StringComparison.OrdinalIgnoreCase)
            ? playwright.Firefox
            : opts.Browser.Equals("Webkit", StringComparison.OrdinalIgnoreCase)
                ? playwright.Webkit
                : playwright.Chromium;

        await using var browser = await browserType.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = opts.Headless
        });

        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            AcceptDownloads = false
        });
        context.SetDefaultNavigationTimeout(opts.NavigationTimeoutSeconds * 1000);
        context.SetDefaultTimeout(opts.ActionTimeoutSeconds * 1000);

        var page = await context.NewPageAsync();
        var browserPage = new PlaywrightBrowserPage(page);

        try
        {
            await browserPage.GotoAsync(request.Context.ApplicationUrl, cancellationToken);
            _logger.LogInformation("PageOpened ApplicationId={ApplicationId} Url={Url}",
                request.Context.ApplicationId, request.Context.ApplicationUrl);

            if (opts.ScreenshotEnabled)
            {
                // start screenshot stored after provider completes using final bytes
            }

            var providerResult = await provider.ApplyAsync(request.Context, browserPage, cancellationToken);

            string? screenshotKey = null;
            if (opts.ScreenshotEnabled && providerResult.ScreenshotBytes is { Length: > 0 })
            {
                await using var ms = new MemoryStream(providerResult.ScreenshotBytes);
                screenshotKey = await _files.SaveAsync(
                    ms,
                    $"automation-{request.Context.ApplicationId:N}.png",
                    "image/png",
                    cancellationToken);
            }
            else if (opts.ScreenshotEnabled)
            {
                try
                {
                    var bytes = await browserPage.ScreenshotAsync(cancellationToken);
                    await using var ms = new MemoryStream(bytes);
                    screenshotKey = await _files.SaveAsync(
                        ms,
                        $"automation-{request.Context.ApplicationId:N}.png",
                        "image/png",
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Screenshot capture failed");
                }
            }

            return new ApplicationAutomationResult
            {
                Outcome = providerResult.Outcome,
                Provider = provider.Name,
                FailureCode = providerResult.FailureCode,
                FailureMessage = providerResult.FailureMessage,
                FinalUrl = providerResult.FinalUrl ?? await browserPage.UrlAsync(),
                ScreenshotStorageKey = screenshotKey,
                Steps = providerResult.Steps,
                ReviewIssues = providerResult.ReviewIssues,
                FilledFields = providerResult.FilledFields,
                ExternalConfirmationReference = providerResult.ExternalConfirmationReference
            };
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            _logger.LogWarning(ex, "Transient automation failure");
            return new ApplicationAutomationResult
            {
                Outcome = ApplicationAutomationOutcome.Failed,
                Provider = provider.Name,
                FailureCode = "TransientError",
                FailureMessage = "Navigation or browser error occurred."
            };
        }
    }

    private static bool IsTransient(Exception ex) =>
        ex is TimeoutException
        || ex.Message.Contains("Timeout", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("net::", StringComparison.OrdinalIgnoreCase);
}
