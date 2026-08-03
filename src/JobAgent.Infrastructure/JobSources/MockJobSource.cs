using JobAgent.Application.JobSources;
using JobAgent.Domain.Enums;

namespace JobAgent.Infrastructure.JobSources;

public sealed class MockJobSource : IJobSource
{
    public string Name => "Mock";

    public Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Mock source returns the full curated catalog so Phase 1 can be exercised end-to-end.
        // Real providers should honor criteria filters.
        var jobs = CreateJobs().Take(criteria.MaxResults).ToList();
        return Task.FromResult<IReadOnlyCollection<JobSourceResult>>(jobs);
    }

    private static List<JobSourceResult> CreateJobs()
    {
        var now = DateTime.UtcNow;
        return
        [
            Job("mock-001", "Senior .NET Developer", "Northwind Digital", "Berlin, Germany", WorkMode.Hybrid,
                """
                We are looking for a Senior .NET Developer with strong ASP.NET Core, C#, Entity Framework Core,
                SQL Server and REST APIs experience. React knowledge is a plus. Familiarity with Docker and Azure is valued.
                """,
                "https://careers.northwind.example/jobs/senior-dotnet?utm_source=mock", 85000, 110000, "EUR", now.AddDays(-2)),

            Job("mock-002", "Full Stack Engineer (.NET + React)", "Contoso Labs", "Remote - Europe", WorkMode.Remote,
                """
                Build modern SaaS products using ASP.NET Core, C#, React, TypeScript, PostgreSQL and REST APIs.
                Experience with microservices, Redis and CI/CD is desirable. AWS experience is nice to have.
                """,
                "https://jobs.contoso.example/apply/fullstack-dotnet-react", 90000, 120000, "EUR", now.AddDays(-1)),

            Job("mock-003", "Backend Engineer - C#", "Fabrikam Systems", "Munich, Germany", WorkMode.OnSite,
                """
                On-site Backend Engineer role focusing on C#, .NET Core, Web API, SQL Server and RabbitMQ.
                Clean Architecture and Domain Driven Design experience preferred.
                """,
                "https://fabrikam.example/careers/backend-csharp", 70000, 95000, "EUR", now.AddDays(-5)),

            Job("mock-004", "Lead Software Architect (.NET)", "Adventure Works", "Amsterdam, Netherlands", WorkMode.Hybrid,
                """
                Lead Software Architect for enterprise platforms. Deep expertise in ASP.NET Core, C#, microservices,
                Azure, Docker, Kubernetes, and SOLID principles. Mentorship and architecture reviews are key.
                """,
                "https://adventureworks.example/jobs/lead-architect", 120000, 150000, "EUR", now.AddDays(-3)),

            Job("mock-005", "Junior Frontend Developer", "Pixel Forge", "Remote", WorkMode.Remote,
                """
                Junior Frontend Developer with React, JavaScript and CSS. Opportunity to grow into TypeScript and Next.js.
                """,
                "https://pixelforge.example/jobs/junior-frontend", 35000, 45000, "EUR", now.AddDays(-4)),

            Job("mock-006", "DevOps Engineer", "CloudNest", "London, UK", WorkMode.Hybrid,
                """
                DevOps Engineer skilled in Docker, Kubernetes, CI/CD, AWS and Terraform. Some scripting experience required.
                """,
                "https://cloudnest.example/careers/devops", 80000, 105000, "GBP", now.AddDays(-6)),

            Job("mock-007", "ASP.NET Core API Developer", "Blue Harbor Software", "Remote - Worldwide", WorkMode.Remote,
                """
                ASP.NET Core API Developer needed. Strong skills in C#, Entity Framework Core, REST APIs, SQL Server,
                authentication/authorization and unit testing with xUnit.
                """,
                "https://blueharbor.example/jobs/api-developer", 75000, 100000, "USD", now.AddDays(-1)),

            Job("mock-008", "Software Engineer II", "Orbit Finance", "Frankfurt, Germany", WorkMode.Hybrid,
                """
                Fintech Software Engineer II using .NET, C#, PostgreSQL, GraphQL and React. Experience with Kafka is a plus.
                """,
                "https://orbitfinance.example/careers/software-engineer-ii", 78000, 98000, "EUR", now.AddDays(-7)),

            Job("mock-009", "Principal Engineer - Platform", "Summit Tech", "Dublin, Ireland", WorkMode.Remote,
                """
                Principal Engineer for platform team. Requires ASP.NET Core, C#, microservices, Redis, Docker,
                Kubernetes and strong system design. Blazor or SignalR experience is beneficial.
                """,
                "https://summittech.example/jobs/principal-platform", 130000, 160000, "EUR", now.AddDays(-2)),

            Job("mock-010", "Mid-level .NET Developer", "Helix Analytics", "Cairo, Egypt", WorkMode.Hybrid,
                """
                Mid-level .NET Developer with ASP.NET Core, C#, SQL Server, LINQ and REST APIs.
                React and TypeScript are bonus skills.
                """,
                "https://helix.example/jobs/mid-dotnet", 40000, 60000, "USD", now.AddDays(-3)),

            Job("mock-011", "Senior Backend Developer", "Nova Retail", "Warsaw, Poland", WorkMode.Remote,
                """
                Senior Backend Developer. Stack: .NET Core, C#, EF Core, PostgreSQL, RabbitMQ, Docker.
                Experience building high-throughput REST APIs is required.
                """,
                "https://novaretail.example/careers/senior-backend", 70000, 90000, "EUR", now.AddDays(-8)),

            Job("mock-012", "React Native Mobile Engineer", "AppVista", "Remote", WorkMode.Remote,
                """
                React Native Mobile Engineer. Looking for React Native, TypeScript and mobile release experience.
                """,
                "https://appvista.example/jobs/react-native", 65000, 85000, "USD", now.AddDays(-4)),

            Job("mock-013", "Senior Full Stack Developer", "Lumen Health", "Vienna, Austria", WorkMode.Hybrid,
                """
                Senior Full Stack Developer: ASP.NET Core, C#, React, TypeScript, SQL Server, Azure and REST APIs.
                Healthcare domain experience is helpful but not required.
                """,
                "https://lumenhealth.example/jobs/senior-fullstack", 88000, 115000, "EUR", now.AddDays(-1)),

            Job("mock-014", "Software Developer - Intern", "StartLoop", "Berlin, Germany", WorkMode.OnSite,
                """
                Internship for Software Developer. Basics of C# or JavaScript. Mentored environment.
                """,
                "https://startloop.example/interns/software", 18000, 24000, "EUR", now.AddDays(-9)),

            Job("mock-015", "C# Engineer - Integrations", "PayBridge", "Remote - EMEA", WorkMode.Remote,
                """
                C# Engineer focusing on payment integrations. ASP.NET Core, Web API, SQL Server, Redis and message queues.
                """,
                "https://paybridge.example/jobs/csharp-integrations", 82000, 108000, "EUR", now.AddDays(-2)),

            // Intentional near-duplicate of mock-001 for duplicate detection testing when re-imported with different external id
            Job("mock-016", "Senior .NET Developer", "Northwind Digital", "Berlin, Germany", WorkMode.Hybrid,
                """
                We are looking for a Senior .NET Developer with strong ASP.NET Core, C#, Entity Framework Core,
                SQL Server and REST APIs experience. React knowledge is a plus. Familiarity with Docker and Azure is valued.
                """,
                "https://careers.northwind.example/jobs/senior-dotnet?utm_campaign=repost", 85000, 110000, "EUR", now.AddDays(-2)),

            Job("mock-017", "Staff Software Engineer", "Atlas Cloud", "Stockholm, Sweden", WorkMode.Remote,
                """
                Staff Software Engineer. Deep .NET, ASP.NET Core, distributed systems, PostgreSQL, Kafka and Kubernetes.
                """,
                "https://atlascloud.example/jobs/staff-swe", 125000, 155000, "EUR", now.AddDays(-5)),

            Job("mock-018", "QA Automation Engineer", "QualityFirst", "Remote", WorkMode.Remote,
                """
                QA Automation Engineer with Playwright, Selenium and API testing. Some C# or TypeScript preferred.
                """,
                "https://qualityfirst.example/jobs/qa-automation", 55000, 75000, "EUR", now.AddDays(-6)),

            Job("mock-019", ".NET Developer (Low Salary Sample)", "BudgetSoft", "Remote", WorkMode.Remote,
                """
                .NET Developer using ASP.NET Core, C# and SQL Server. Great learning opportunity.
                """,
                "https://budgetsoft.example/jobs/dotnet", 20000, 28000, "EUR", now.AddDays(-3)),

            Job("mock-020", "Software Engineer - Platform APIs", "EdgeGrid", "Zurich, Switzerland", WorkMode.Hybrid,
                """
                Software Engineer for Platform APIs. Required: C#, ASP.NET Core, REST APIs, PostgreSQL, Docker.
                Nice to have: React, GraphQL, AWS.
                """,
                "https://edgegrid.example/careers/platform-apis", 110000, 140000, "CHF", now.AddDays(-1))
        ];
    }

    private static JobSourceResult Job(
        string externalId,
        string title,
        string company,
        string location,
        WorkMode workMode,
        string description,
        string url,
        decimal salaryMin,
        decimal salaryMax,
        string currency,
        DateTime postedAt) =>
        new()
        {
            ExternalId = externalId,
            Source = "Mock",
            Title = title,
            Company = company,
            Location = location,
            WorkMode = workMode,
            Description = description.Trim(),
            ApplicationUrl = url,
            SalaryMin = salaryMin,
            SalaryMax = salaryMax,
            Currency = currency,
            PostedAt = postedAt
        };
}
