# Personal Mode — Readiness Checklist

Complete these steps before enabling daily dry-run automation.

## Required

1. **Primary CV** — Upload a resume in **CV** and mark it as primary.
2. **Search profile** — Create at least one enabled search profile with .NET-related titles (e.g. `.NET Developer`, `C# Developer`).
3. **Profile locations** — Set **Profile** locations to include Germany, Remote, and Berlin (or your target cities).
4. **Skills** — Ensure core skills are listed (e.g. C#, ASP.NET Core, Git, REST APIs).
5. **Rematch existing jobs** — After scoring or explanation fixes, run **Rematch** or **Analyze** on older jobs so match explanations reflect current logic.

## Recommended

6. **Answer Bank** — Add answers to common application questions (hidden in Personal Mode UI but still used by automation).
7. **Review decisions** — Mark promising jobs as **Review** or **Apply** so they appear in the daily top-N list.

## Safe automation settings

Personal dry-run uses these defaults in `appsettings.json`:

- `JobDiscovery.Enabled=true` with daily cron (`0 7 * * *`)
- `ApplicationAutomation.Enabled=true`, `DryRunByDefault=true`
- `AutoSubmitEnabled=false`, `ExternalSubmissionEnabled=false`
- `ApplicationQueue.Enabled=true` (queue processes dry-runs only)
- `Phase5.DailyAgentEnabled=false` (enterprise daily agent stays off)

## Daily workflow

1. Morning: discovery runs automatically (or press **Find Jobs** / **Run daily** on Home).
2. Open **Home** — see top jobs and dry-run status.
3. Review screenshots in **Applications** or **Review**.
4. For `ReadyForSubmit`: open the application and submit manually when ready.
5. For Arbeitsagentur jobs with `NeedsReview`: open the job link and apply manually with your CV.

## Arbeitsagentur note

Jobs from Arbeitsagentur often link to arbeitsagentur.de detail pages, not directly to Greenhouse/Lever. Full form automation works best on supported ATS boards. Arbeitsagentur postings usually end in `NeedsReview` — plan for manual submission.
