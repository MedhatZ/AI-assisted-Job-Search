using JobAgent.Application.Matching;
using JobAgent.Application.Phase5;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JobAgent.Infrastructure.Persistence.Seed;

public static class DatabaseSeeder
{
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }

    public static async Task SeedDataAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        if (await db.Skills.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Database already seeded.");
            return;
        }

        logger.LogInformation("Seeding development data...");

        var skills = new[]
        {
            "ASP.NET Core", "C#", "SQL Server", "React", "REST APIs", "Entity Framework Core",
            "PostgreSQL", "Docker", "TypeScript", "Azure", "AWS", "Redis"
        }.Select(name => new Skill
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = TechnologyNormalizer.Normalize(name)
        }).ToList();

        db.Skills.AddRange(skills);

        var profile = new CandidateProfile
        {
            Id = Guid.NewGuid(),
            FullName = "Alex Developer",
            CurrentTitle = "Senior .NET Developer",
            YearsOfExperience = 8,
            PreferredWorkMode = WorkMode.Hybrid,
            PreferredLocations = ["Berlin", "Remote", "Germany", "Europe"],
            MinimumSalary = 70000,
            Currency = "EUR",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.CandidateProfiles.Add(profile);

        var core = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ASP.NET Core", "C#", "SQL Server", "React", "REST APIs"
        };

        foreach (var skill in skills)
        {
            db.CandidateSkills.Add(new CandidateSkill
            {
                CandidateProfileId = profile.Id,
                SkillId = skill.Id,
                YearsOfExperience = core.Contains(skill.Name) ? 6 : 3,
                ProficiencyLevel = core.Contains(skill.Name) ? ProficiencyLevel.Expert : ProficiencyLevel.Advanced,
                IsCore = core.Contains(skill.Name)
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seed data created.");
    }

    public static async Task EnsureDotNetSearchProfilesAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        var definitions = new (string Name, int Priority, string[] Titles, string[] Required, string[] Preferred, string[] Excluded)[]
        {
            (
                "Senior .NET",
                100,
                [
                    "Senior .NET Developer", "Senior .NET Engineer", "Senior C# Developer", "Senior C# Engineer",
                    "Senior Backend Developer", "Senior Backend Engineer", "ASP.NET Core Developer"
                ],
                [ "C#", "ASP.NET Core", ".NET" ],
                [ "SQL Server", "Entity Framework Core", "REST APIs", "Azure" ],
                [ "PHP", "Laravel", "Ruby on Rails", "iOS", "Android", "Salesforce" ]
            ),
            (
                "Lead .NET",
                90,
                [
                    "Lead .NET Developer", "Lead .NET Engineer", ".NET Team Lead", "Technical Lead .NET",
                    "Tech Lead .NET", "Engineering Lead .NET"
                ],
                [ "C#", ".NET", "ASP.NET Core" ],
                [ "Azure", "SQL Server", "Microservices" ],
                [ "PHP", "Laravel", "Ruby", "DevOps only" ]
            ),
            (
                "Full Stack .NET",
                80,
                [
                    "Senior Full Stack Developer", "Senior Full Stack Engineer", "Full Stack .NET Developer",
                    ".NET React Developer", "ASP.NET React Developer"
                ],
                [ "C#", "ASP.NET Core", "React" ],
                [ "TypeScript", "SQL Server", "Azure" ],
                [ "PHP", "Laravel", "WordPress" ]
            ),
            (
                "Architect / Principal .NET",
                70,
                [
                    "Software Architect", "Solution Architect", ".NET Architect", "Principal Engineer",
                    "Staff Engineer", "Principal .NET Engineer", "Staff .NET Engineer"
                ],
                [ "C#", ".NET" ],
                [ "ASP.NET Core", "Azure", "Microservices", "SQL Server" ],
                [ "PHP", "Laravel", "Ruby on Rails", "iOS only", "Android only" ]
            )
        };

        var created = 0;
        foreach (var def in definitions)
        {
            if (await db.JobSearchProfiles.AnyAsync(p => p.Name == def.Name, cancellationToken))
                continue;

            var now = DateTime.UtcNow;
            db.JobSearchProfiles.Add(new JobSearchProfile
            {
                Id = Guid.NewGuid(),
                Name = def.Name,
                Enabled = true,
                Priority = def.Priority,
                TitlesJson = System.Text.Json.JsonSerializer.Serialize(def.Titles),
                RequiredSkillsJson = System.Text.Json.JsonSerializer.Serialize(def.Required),
                PreferredSkillsJson = System.Text.Json.JsonSerializer.Serialize(def.Preferred),
                ExcludedKeywordsJson = System.Text.Json.JsonSerializer.Serialize(def.Excluded),
                LocationsJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Remote", "Europe", "Germany" }),
                WorkModesJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Remote", "Hybrid" }),
                SourcesJson = System.Text.Json.JsonSerializer.Serialize(SearchableSourceNames
                    .Concat(new[] { "Greenhouse", "Remotive", "Lever", "Ashby" })
                    .ToArray()),
                Seniority = def.Name.Contains("Lead") || def.Name.Contains("Architect") ? "Lead" : "Senior",
                CreatedAt = now,
                UpdatedAt = now
            });
            created++;
        }

        // Disable legacy broad profiles that lack required primary-stack skills (they flood discovery).
        var legacy = await db.JobSearchProfiles
            .Where(p => p.Enabled &&
                        (p.Name == "Senior .NET Remote" ||
                         p.RequiredSkillsJson == "[]" ||
                         p.RequiredSkillsJson == null))
            .ToListAsync(cancellationToken);
        foreach (var profile in legacy)
        {
            // Keep the four focused profiles above enabled.
            if (definitions.Any(d => d.Name == profile.Name))
                continue;
            profile.Enabled = false;
            profile.UpdatedAt = DateTime.UtcNow;
        }

        // Existing profiles were created before searchable sources existed; their source allowlist
        // would otherwise exclude Jobicy and Arbeitsagentur entirely.
        var backfilled = 0;
        var enabledProfiles = await db.JobSearchProfiles.Where(p => p.Enabled).ToListAsync(cancellationToken);
        foreach (var profile in enabledProfiles)
        {
            var configured = JsonList.Parse(profile.SourcesJson).ToList();
            if (configured.Count == 0)
                continue;

            var missing = SearchableSourceNames
                .Where(s => !configured.Contains(s, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (missing.Count == 0)
                continue;

            configured.InsertRange(0, missing);
            profile.SourcesJson = System.Text.Json.JsonSerializer.Serialize(configured);
            profile.UpdatedAt = DateTime.UtcNow;
            backfilled++;
        }

        if (created > 0 || legacy.Count > 0 || backfilled > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Ensured {Created} focused .NET search profiles; disabled {Disabled} broad legacy profiles; added searchable sources to {Backfilled} profiles.",
                created, legacy.Count(p => !p.Enabled), backfilled);
        }
    }

    private static readonly string[] SearchableSourceNames = ["Jobicy", "Arbeitsagentur"];
}
