using System.Diagnostics;
using JobAgent.Application.Answers;
using JobAgent.Application.Automation;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.Automation;

public abstract class ApplicationProviderBase : IApplicationProvider
{
    protected readonly IOptions<ApplicationAutomationOptions> Options;
    protected readonly IOptions<ApplicationProvidersOptions> ProviderOptions;
    protected readonly ILogger Logger;

    protected ApplicationProviderBase(
        IOptions<ApplicationAutomationOptions> options,
        IOptions<ApplicationProvidersOptions> providerOptions,
        ILogger logger)
    {
        Options = options;
        ProviderOptions = providerOptions;
        Logger = logger;
    }

    public abstract string Name { get; }
    public virtual bool SupportsAutoSubmit => false;
    public abstract bool CanHandle(Uri applicationUrl);

    public abstract Task<ApplicationProviderResult> ApplyAsync(
        ApplicationContext context,
        IBrowserPage page,
        CancellationToken cancellationToken = default);

    protected async Task<(bool Blocked, ApplicationProviderResult? Result)> DetectBlockersAsync(
        IBrowserPage page,
        List<ApplicationAutomationStepResult> steps,
        CancellationToken cancellationToken)
    {
        var content = (await page.ContentAsync()).ToLowerInvariant();
        var url = (await page.UrlAsync()).ToLowerInvariant();
        var title = (await page.TitleAsync()).ToLowerInvariant();

        if (ContainsAny(content, "captcha", "recaptcha", "hcaptcha", "cf-turnstile", "verify you are human"))
        {
            steps.Add(Step("DetectCaptcha", null, AutomationStepResult.NeedsReview, "CAPTCHA detected"));
            var shot = await SafeScreenshot(page, cancellationToken);
            return (true, ReviewResult(ApplicationReviewReason.Captcha, "CAPTCHA or bot challenge detected.", shot, steps));
        }

        var hasPasswordField = await page.CountAsync("input[type='password']") > 0;
        var loginSignals = ContainsAny(content, "sign in", "log in", "login", "create an account", "sign up");
        var applicationFormSignals = await page.CountAsync("input[type='file']") > 0
            || ContainsAny(content, "upload resume", "upload cv", "submit application");

        if (hasPasswordField && loginSignals && !applicationFormSignals)
        {
            steps.Add(Step("DetectLogin", null, AutomationStepResult.NeedsReview, "Login required"));
            var shot = await SafeScreenshot(page, cancellationToken);
            return (true, ReviewResult(ApplicationReviewReason.LoginRequired, "Login or account creation required.", shot, steps));
        }

        if (url.Contains("workday", StringComparison.Ordinal) || content.Contains("workday", StringComparison.Ordinal))
        {
            // Workday pages handled by dedicated provider; generic path may still hit this
        }

        _ = title;
        return (false, null);
    }

    protected async Task<ApplicationProviderResult> FillCommonAsync(
        ApplicationContext context,
        IBrowserPage page,
        bool allowSubmit,
        CancellationToken cancellationToken)
    {
        var steps = new List<ApplicationAutomationStepResult>();
        var filled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var reviews = new List<PendingReviewIssue>();
        var sw = Stopwatch.StartNew();

        var (blocked, blockResult) = await DetectBlockersAsync(page, steps, cancellationToken);
        if (blocked)
        {
            return blockResult!;
        }

        steps.Add(Step("PageOpened", null, AutomationStepResult.Success, await page.UrlAsync(), sw.ElapsedMilliseconds));
        sw.Restart();

        var fields = await page.DetectFieldsAsync(cancellationToken);
        steps.Add(Step("DetectFields", null, AutomationStepResult.Success, $"{fields.Count} fields", sw.ElapsedMilliseconds));

        foreach (var field in fields)
        {
            sw.Restart();
            if (field.IsFileUpload || string.Equals(field.Type, "file", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await page.SetInputFilesAsync(field.Selector, context.CvLocalPath, cancellationToken);
                    filled["cv"] = context.PrimaryCv.FileName;
                    steps.Add(Step("UploadCv", field.Label ?? field.Name, AutomationStepResult.Success, "CV uploaded", sw.ElapsedMilliseconds));
                    Logger.LogInformation("FieldFilled Field=CV");
                }
                catch (Exception ex)
                {
                    steps.Add(Step("UploadCv", field.Label ?? field.Name, AutomationStepResult.Failed, "CV upload failed", sw.ElapsedMilliseconds));
                    Logger.LogWarning(ex, "CV upload failed");
                }

                continue;
            }

            if (string.Equals(field.Type, "hidden", StringComparison.OrdinalIgnoreCase)
                || string.Equals(field.Type, "submit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(field.Type, "button", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var label = field.Label ?? field.Name ?? string.Empty;
            var mappedKey = MatchMappedKey(label, field.Name);
            if (mappedKey is not null && context.MappedFields.TryGetValue(mappedKey, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                try
                {
                    await FillFieldAsync(page, field, value, cancellationToken);
                    filled[mappedKey] = "[redacted]";
                    steps.Add(Step("FieldFilled", mappedKey, AutomationStepResult.Success, null, sw.ElapsedMilliseconds));
                    Logger.LogInformation("FieldMapped Field={Field}", mappedKey);
                }
                catch (Exception ex)
                {
                    steps.Add(Step("FieldFilled", mappedKey, AutomationStepResult.Failed, "Fill failed", sw.ElapsedMilliseconds));
                    Logger.LogWarning(ex, "Failed to fill {Field}", mappedKey);
                }

                continue;
            }

            var overrideAnswer = context.ExistingManualOverrides
                .FirstOrDefault(o => QuestionNormalizer.Normalize(o.Question) == QuestionNormalizer.Normalize(label));
            if (overrideAnswer is not null)
            {
                try
                {
                    await FillFieldAsync(page, field, overrideAnswer.Answer, cancellationToken);
                    filled[label] = "[redacted]";
                    steps.Add(Step("AnswerMatched", label, AutomationStepResult.Success, "Manual override", sw.ElapsedMilliseconds));
                }
                catch
                {
                    steps.Add(Step("AnswerMatched", label, AutomationStepResult.Failed, "Override fill failed", sw.ElapsedMilliseconds));
                }

                continue;
            }

            var bank = context.VerifiedAnswers
                .Select(a => new { Answer = a, Score = ScoreQuestion(label, a) })
                .OrderByDescending(x => x.Score)
                .FirstOrDefault();

            var threshold = Options.Value.AnswerConfidenceThreshold;
            if (bank is not null && bank.Score >= threshold)
            {
                try
                {
                    await FillFieldAsync(page, field, bank.Answer.Answer, cancellationToken);
                    filled[label] = "[redacted]";
                    steps.Add(Step("AnswerMatched", label, AutomationStepResult.Success, $"confidence={bank.Score:0.00}", sw.ElapsedMilliseconds));
                    Logger.LogInformation("AnswerMatched Field={Field} Confidence={Confidence}", label, bank.Score);
                }
                catch
                {
                    steps.Add(Step("AnswerMatched", label, AutomationStepResult.Failed, "Fill failed", sw.ElapsedMilliseconds));
                }

                continue;
            }

            if (field.Required || LooksLikeCustomQuestion(label))
            {
                var reason = bank is not null && bank.Score > 0
                    ? ApplicationReviewReason.LowConfidence
                    : ApplicationReviewReason.UnknownQuestion;

                reviews.Add(new PendingReviewIssue(
                    label,
                    QuestionNormalizer.Normalize(label),
                    field.Type,
                    bank?.Answer.Answer,
                    bank?.Score,
                    reason));

                steps.Add(Step("AnswerMissing", label, AutomationStepResult.NeedsReview, reason.ToString(), sw.ElapsedMilliseconds));
                Logger.LogInformation("AnswerMissing Field={Field} Reason={Reason}", label, reason);

                var shot = await SafeScreenshot(page, cancellationToken);
                return new ApplicationProviderResult
                {
                    Outcome = ApplicationAutomationOutcome.NeedsReview,
                    FailureCode = reason.ToString(),
                    FailureMessage = $"Human review required for: {label}",
                    FinalUrl = await page.UrlAsync(),
                    ScreenshotBytes = shot,
                    Steps = steps,
                    ReviewIssues = reviews,
                    FilledFields = RedactValues(filled, context.MappedFields),
                    ReachedSubmitStep = false
                };
            }
        }

        var successMarkers = await DetectSuccessAsync(page);
        if (successMarkers)
        {
            var shot = await SafeScreenshot(page, cancellationToken);
            return new ApplicationProviderResult
            {
                Outcome = ApplicationAutomationOutcome.Applied,
                FinalUrl = await page.UrlAsync(),
                ScreenshotBytes = shot,
                Steps = steps,
                FilledFields = RedactValues(filled, context.MappedFields),
                ExternalConfirmationReference = "success-page",
                ReachedSubmitStep = true
            };
        }

        // Dry run / manual approval: stop before submit
        if (context.DryRun || !allowSubmit || !context.AutoSubmitAllowed)
        {
            steps.Add(Step("ReadyForSubmit", null, AutomationStepResult.Success, "Stopped before submit (dry-run/manual approval)"));
            var shot = await SafeScreenshot(page, cancellationToken);
            Logger.LogInformation("ReadyForSubmit ApplicationId={ApplicationId}", context.ApplicationId);
            return new ApplicationProviderResult
            {
                Outcome = ApplicationAutomationOutcome.ReadyForSubmit,
                FinalUrl = await page.UrlAsync(),
                ScreenshotBytes = shot,
                Steps = steps,
                FilledFields = RedactValues(filled, context.MappedFields),
                ReachedSubmitStep = true
            };
        }

        // Attempt submit
        steps.Add(Step("SubmissionStarted", null, AutomationStepResult.Success, null));
        var submitted = await TrySubmitAsync(page, cancellationToken);
        if (!submitted)
        {
            var shot = await SafeScreenshot(page, cancellationToken);
            reviews.Add(new PendingReviewIssue(
                "Submit button not found or not clickable",
                "submit",
                "submit",
                null,
                null,
                ApplicationReviewReason.UnexpectedPage));
            return new ApplicationProviderResult
            {
                Outcome = ApplicationAutomationOutcome.NeedsReview,
                FailureCode = "SubmitNotFound",
                FailureMessage = "Could not locate submit control.",
                ScreenshotBytes = shot,
                Steps = steps,
                ReviewIssues = reviews,
                FilledFields = RedactValues(filled, context.MappedFields)
            };
        }

        await Task.Delay(500, cancellationToken);
        if (await DetectSuccessAsync(page))
        {
            var shot = await SafeScreenshot(page, cancellationToken);
            steps.Add(Step("SubmissionConfirmed", null, AutomationStepResult.Success, null));
            return new ApplicationProviderResult
            {
                Outcome = ApplicationAutomationOutcome.Applied,
                FinalUrl = await page.UrlAsync(),
                ScreenshotBytes = shot,
                Steps = steps,
                FilledFields = RedactValues(filled, context.MappedFields),
                ExternalConfirmationReference = "confirmation-detected",
                ReachedSubmitStep = true
            };
        }

        var uncertainShot = await SafeScreenshot(page, cancellationToken);
        reviews.Add(new PendingReviewIssue(
            "Submission result could not be confirmed",
            "submission uncertain",
            "submit",
            null,
            null,
            ApplicationReviewReason.SubmissionUncertain));
        steps.Add(Step("SubmissionUncertain", null, AutomationStepResult.NeedsReview, "No success signal"));
        Logger.LogWarning("SubmissionUncertain ApplicationId={ApplicationId}", context.ApplicationId);

        return new ApplicationProviderResult
        {
            Outcome = ApplicationAutomationOutcome.NeedsReview,
            FailureCode = "SubmissionUncertain",
            FailureMessage = "Submission was attempted but success could not be confirmed.",
            FinalUrl = await page.UrlAsync(),
            ScreenshotBytes = uncertainShot,
            Steps = steps,
            ReviewIssues = reviews,
            FilledFields = RedactValues(filled, context.MappedFields),
            ReachedSubmitStep = true
        };
    }

    protected virtual async Task<bool> TrySubmitAsync(IBrowserPage page, CancellationToken cancellationToken)
    {
        string[] selectors =
        [
            "button[type='submit']",
            "input[type='submit']",
            "button:has-text('Submit')",
            "button:has-text('Apply')",
            "#submit-application",
            "[data-qa='btn-submit']"
        ];

        foreach (var selector in selectors)
        {
            if (await page.IsVisibleAsync(selector))
            {
                await page.ClickAsync(selector, cancellationToken);
                return true;
            }
        }

        return false;
    }

    protected virtual async Task<bool> DetectSuccessAsync(IBrowserPage page)
    {
        var content = (await page.ContentAsync()).ToLowerInvariant();
        var url = (await page.UrlAsync()).ToLowerInvariant();
        return ContainsAny(content,
                   "thank you",
                   "thanks for applying",
                   "application submitted",
                   "application received",
                   "we have received your application",
                   "success-confirmation",
                   "data-testid=\"application-success\"")
               || url.Contains("success", StringComparison.Ordinal)
               || url.Contains("thank", StringComparison.Ordinal)
               || await page.IsVisibleAsync("[data-testid='application-success']")
               || await page.IsVisibleAsync("#application-success");
    }

    private static async Task FillFieldAsync(
        IBrowserPage page,
        DetectedFormField field,
        string value,
        CancellationToken cancellationToken)
    {
        if (string.Equals(field.Type, "checkbox", StringComparison.OrdinalIgnoreCase))
        {
            if (IsAffirmative(value))
            {
                await page.CheckAsync(field.Selector, cancellationToken);
            }

            return;
        }

        if (string.Equals(field.Type, "select", StringComparison.OrdinalIgnoreCase)
            || string.Equals(field.Type, "select-one", StringComparison.OrdinalIgnoreCase))
        {
            await page.SelectOptionAsync(field.Selector, value, cancellationToken);
            return;
        }

        await page.FillAsync(field.Selector, value, cancellationToken);
    }

    private static bool IsAffirmative(string value)
    {
        var v = value.Trim().ToLowerInvariant();
        return v is "yes" or "true" or "y" or "1";
    }

    private static string? MatchMappedKey(string label, string? name)
    {
        var text = QuestionNormalizer.Normalize($"{label} {name}");
        (string Key, string[] Tokens)[] map =
        [
            ("first_name", ["first name", "firstname", "given name"]),
            ("last_name", ["last name", "lastname", "surname"]),
            ("full_name", ["full name", "your name"]),
            ("email", ["email", "e mail"]),
            ("phone", ["phone", "mobile", "telephone"]),
            ("location", ["location", "city", "based"]),
            ("linkedin", ["linkedin"]),
            ("github", ["github"]),
            ("portfolio", ["portfolio", "website"]),
            ("current_company", ["current company", "company", "employer"]),
            ("current_title", ["current title", "job title", "title"]),
            ("years_of_experience", ["years of experience", "years experience", "yoe"]),
            ("expected_salary", ["expected salary", "salary expectation", "desired salary"]),
            ("current_salary", ["current salary"]),
            ("notice_period", ["notice period", "when can you start", "availability"]),
            ("work_authorization", ["work authorization", "authorized to work", "right to work"]),
            ("sponsorship", ["sponsorship", "visa"]),
            ("remote_preference", ["remote", "work mode"]),
            ("cover_letter", ["cover letter"])
        ];

        foreach (var (key, tokens) in map)
        {
            if (tokens.Any(t => text.Contains(QuestionNormalizer.Normalize(t))))
            {
                return key;
            }
        }

        return null;
    }

    private static double ScoreQuestion(string label, VerifiedAnswerSnapshot answer)
    {
        var a = QuestionNormalizer.Tokens(label);
        var b = QuestionNormalizer.Tokens(answer.Question);
        if (a.Count == 0 || b.Count == 0)
        {
            return 0;
        }

        var inter = a.Intersect(b, StringComparer.OrdinalIgnoreCase).Count();
        var union = a.Union(b, StringComparer.OrdinalIgnoreCase).Count();
        var jaccard = union == 0 ? 0 : (double)inter / union;
        return Math.Max(jaccard, answer.Confidence * jaccard);
    }

    private static bool LooksLikeCustomQuestion(string label)
    {
        if (string.IsNullOrWhiteSpace(label) || label.Length < 8)
        {
            return false;
        }

        return label.Contains('?', StringComparison.Ordinal)
               || label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 4;
    }

    private static IReadOnlyDictionary<string, string> RedactValues(
        Dictionary<string, string> filled,
        IReadOnlyDictionary<string, string> mapped)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in filled.Keys)
        {
            if (key is "email" or "phone" or "expected_salary" or "current_salary")
            {
                result[key] = "[redacted]";
            }
            else if (mapped.ContainsKey(key))
            {
                result[key] = mapped[key].Length > 40 ? mapped[key][..40] + "…" : mapped[key];
            }
            else
            {
                result[key] = filled[key];
            }
        }

        return result;
    }

    protected static ApplicationAutomationStepResult Step(
        string action,
        string? field,
        AutomationStepResult result,
        string? message,
        long ms = 0) =>
        new(action, field, result, message, ms);

    protected static ApplicationProviderResult ReviewResult(
        ApplicationReviewReason reason,
        string message,
        byte[]? screenshot,
        List<ApplicationAutomationStepResult> steps) =>
        new()
        {
            Outcome = ApplicationAutomationOutcome.NeedsReview,
            FailureCode = reason.ToString(),
            FailureMessage = message,
            ScreenshotBytes = screenshot,
            Steps = steps,
            ReviewIssues =
            [
                new PendingReviewIssue(message, QuestionNormalizer.Normalize(message), null, null, null, reason)
            ]
        };

    protected static async Task<byte[]?> SafeScreenshot(IBrowserPage page, CancellationToken cancellationToken)
    {
        try
        {
            return await page.ScreenshotAsync(cancellationToken);
        }
        catch
        {
            return null;
        }
    }

    protected static bool ContainsAny(string haystack, params string[] needles) =>
        needles.Any(n => haystack.Contains(n, StringComparison.OrdinalIgnoreCase));
}
