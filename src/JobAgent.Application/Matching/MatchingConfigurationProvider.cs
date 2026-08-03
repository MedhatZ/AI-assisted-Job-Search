using System.Text.Json;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Matching;

public interface IMatchingConfigurationProvider
{
    Task<MatchingOptions> GetActiveAsync(CancellationToken cancellationToken = default);
    MatchingOptions PeekActiveOrFallback();
    Guid? ActiveVersionId { get; }
    void Invalidate();
}

public sealed class MatchingConfigurationProvider : IMatchingConfigurationProvider
{
    private const string CacheKey = "matching-config-active";
    private readonly IAppDbContext _db;
    private readonly IOptions<MatchingOptions> _fallback;
    private readonly IMemoryCache _cache;
    private readonly ILogger<MatchingConfigurationProvider> _logger;
    private Guid? _activeVersionId;

    public MatchingConfigurationProvider(
        IAppDbContext db,
        IOptions<MatchingOptions> fallback,
        IMemoryCache cache,
        ILogger<MatchingConfigurationProvider> logger)
    {
        _db = db;
        _fallback = fallback;
        _cache = cache;
        _logger = logger;
    }

    public Guid? ActiveVersionId => _activeVersionId;

    public void Invalidate() => _cache.Remove(CacheKey);

    public MatchingOptions PeekActiveOrFallback() =>
        _cache.TryGetValue(CacheKey, out MatchingOptions? cached) && cached is not null
            ? cached
            : Clone(_fallback.Value);

    public async Task<MatchingOptions> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(CacheKey, out MatchingOptions? cached) && cached is not null)
        {
            return cached;
        }

        var active = await _db.MatchingConfigurationVersions.AsNoTracking()
            .Where(v => v.IsActive)
            .OrderByDescending(v => v.Version)
            .FirstOrDefaultAsync(cancellationToken);

        MatchingOptions options;
        if (active is null)
        {
            options = Clone(_fallback.Value);
            _activeVersionId = null;
        }
        else
        {
            options = FromJson(active.ConfigurationJson, _fallback.Value);
            _activeVersionId = active.Id;
            _logger.LogInformation("MatchingConfigLoaded Version={Version} Id={Id}", active.Version, active.Id);
        }

        _cache.Set(CacheKey, options, TimeSpan.FromMinutes(10));
        return options;
    }

    public static MatchingOptions FromJson(string json, MatchingOptions fallback)
    {
        var options = Clone(fallback);
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            var root = doc.RootElement;
            if (TryGetInt(root, "ApplyThreshold", out var apply)) options.ApplyThreshold = apply;
            if (TryGetInt(root, "ReviewThreshold", out var review)) options.ReviewThreshold = review;
            if (TryGetDouble(root, "DeterministicWeight", out var dw)) options.DeterministicWeight = dw;
            if (TryGetDouble(root, "AiWeight", out var aw)) options.AiWeight = aw;
            if (TryGetDouble(root, "CoreSkillsWeight", out var c)) options.CoreSkillsWeight = c;
            if (TryGetDouble(root, "ExperienceWeight", out var e)) options.ExperienceWeight = e;
            if (TryGetDouble(root, "TitleWeight", out var t)) options.TitleWeight = t;
            if (TryGetDouble(root, "AdditionalSkillsWeight", out var a)) options.AdditionalSkillsWeight = a;
            if (TryGetDouble(root, "LocationWorkModeWeight", out var l)) options.LocationWorkModeWeight = l;
            if (TryGetDouble(root, "SalaryWeight", out var s)) options.SalaryWeight = s;
            if (TryGetDouble(root, "DomainWeight", out var d)) options.DomainWeight = d;
        }
        catch
        {
            // keep fallback
        }

        return options;
    }

    public static MatchingOptions Clone(MatchingOptions source) => new()
    {
        ApplyThreshold = source.ApplyThreshold,
        ReviewThreshold = source.ReviewThreshold,
        CoreSkillsWeight = source.CoreSkillsWeight,
        ExperienceWeight = source.ExperienceWeight,
        TitleWeight = source.TitleWeight,
        AdditionalSkillsWeight = source.AdditionalSkillsWeight,
        LocationWorkModeWeight = source.LocationWorkModeWeight,
        SalaryWeight = source.SalaryWeight,
        DomainWeight = source.DomainWeight,
        DeterministicWeight = source.DeterministicWeight,
        AiWeight = source.AiWeight
    };

    private static bool TryGetInt(JsonElement root, string name, out int value)
    {
        value = 0;
        if (!root.TryGetProperty(name, out var p)) return false;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out value)) return true;
        return p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out value);
    }

    private static bool TryGetDouble(JsonElement root, string name, out double value)
    {
        value = 0;
        if (!root.TryGetProperty(name, out var p)) return false;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetDouble(out value)) return true;
        return p.ValueKind == JsonValueKind.String && double.TryParse(p.GetString(), out value);
    }
}
