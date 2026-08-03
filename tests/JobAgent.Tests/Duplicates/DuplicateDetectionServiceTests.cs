using FluentAssertions;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Tests.Duplicates;

public class DuplicateDetectionServiceTests
{
    [Fact]
    public async Task FindDuplicateAsync_DetectsBySourceAndExternalId()
    {
        await using var db = CreateDb();
        db.Jobs.Add(CreateJob("ext-1", "Mock", "Title A", "Co", "hash1", "https://a.example/1"));
        await db.SaveChangesAsync();

        var sut = new DuplicateDetectionService(db);
        var candidate = CreateJob("ext-1", "Mock", "Different Title", "Other", "hash2", "https://b.example/2");

        var duplicate = await sut.FindDuplicateAsync(candidate);
        duplicate.Should().NotBeNull();
        duplicate!.ExternalId.Should().Be("ext-1");
    }

    [Fact]
    public async Task FindDuplicateAsync_DetectsByNormalizedUrl()
    {
        await using var db = CreateDb();
        db.Jobs.Add(CreateJob("ext-1", "Mock", "Title A", "Co", "hash1", "https://a.example/job"));
        await db.SaveChangesAsync();

        var sut = new DuplicateDetectionService(db);
        var candidate = CreateJob("ext-2", "Mock", "Title B", "Co2", "hash2", "https://a.example/job");

        var duplicate = await sut.FindDuplicateAsync(candidate);
        duplicate.Should().NotBeNull();
    }

    [Fact]
    public async Task FindDuplicateAsync_DetectsByContentHash()
    {
        await using var db = CreateDb();
        db.Jobs.Add(CreateJob("ext-1", "Mock", "Title A", "Co", "same-hash", null));
        await db.SaveChangesAsync();

        var sut = new DuplicateDetectionService(db);
        var candidate = CreateJob("ext-9", "Other", "Title Z", "CoZ", "same-hash", null);

        var duplicate = await sut.FindDuplicateAsync(candidate);
        duplicate.Should().NotBeNull();
    }

    [Fact]
    public async Task FindDuplicateAsync_DetectsByTitleAndCompany()
    {
        await using var db = CreateDb();
        db.Jobs.Add(CreateJob("ext-1", "Mock", "Senior Developer", "Northwind", "hash-a", null));
        await db.SaveChangesAsync();

        var sut = new DuplicateDetectionService(db);
        var candidate = CreateJob("ext-2", "Other", "Senior Developer", "Northwind", "hash-b", null);

        var duplicate = await sut.FindDuplicateAsync(candidate);
        duplicate.Should().NotBeNull();
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static Job CreateJob(string externalId, string source, string title, string company, string hash, string? url) =>
        new()
        {
            Id = Guid.NewGuid(),
            ExternalId = externalId,
            Source = source,
            Title = title,
            Company = company,
            Description = "desc",
            WorkMode = WorkMode.Remote,
            ContentHash = hash,
            NormalizedUrl = url,
            ApplicationUrl = url,
            DiscoveredAt = DateTime.UtcNow
        };
}
