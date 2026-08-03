using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Phase5;
using JobAgent.Application.Phase6;
using JobAgent.Application.Security;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net.Http.Headers;
using Microsoft.Extensions.Hosting;
using JobAgent.Infrastructure.Identity;

namespace JobAgent.Infrastructure.Phase6;

internal sealed class DevelopmentHostEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Development;
    public string ApplicationName { get; set; } = "JobAgent";
    public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
    public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
}

public abstract class OAuthMailboxConnectorBase(IAppDbContext db, ISecretProtector secrets, IHttpClientFactory clients) : IOAuthMailboxConnector
{
    protected IAppDbContext Db => db;
    protected HttpClient Client => clients.CreateClient("MailboxOAuth");
    protected MailboxOptions Options => GetOptions();
    protected abstract MailboxOptions GetOptions();
    public abstract string Provider { get; }
    public abstract bool IsConfigured { get; }
    protected abstract string ClientId { get; }
    protected abstract string ClientSecret { get; }
    protected abstract string AuthorizationEndpoint { get; }
    protected abstract string TokenEndpoint { get; }
    protected abstract string Scope { get; }
    protected abstract Task<string> GetEmailAsync(string accessToken, CancellationToken ct);
    public abstract Task<IReadOnlyList<MailboxMessageDto>> FetchMessagesAsync(Guid connectionId, CancellationToken ct = default);

    public Task<MailboxConnectionDto?> ConnectMockAsync(string userId, CancellationToken ct = default) =>
        Task.FromException<MailboxConnectionDto?>(new NotSupportedException($"{Provider} must be connected through OAuth."));

    public async Task<string> StartOAuthAsync(string userId, string redirectUri, CancellationToken ct = default)
    {
        if (!IsConfigured) throw new InvalidOperationException($"{Provider} mailbox is not configured.");
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        db.OAuthStateRecords.Add(new OAuthStateRecord { Id = Guid.NewGuid(), StateHash = Hash(state), UserId = userId, Provider = Provider, RedirectUri = redirectUri, ExpiresAt = DateTime.UtcNow.AddMinutes(10), CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        var query = new Dictionary<string, string> { ["client_id"] = ClientId, ["redirect_uri"] = redirectUri, ["response_type"] = "code", ["scope"] = Scope, ["state"] = state, ["access_type"] = "offline", ["prompt"] = "consent" };
        return $"{AuthorizationEndpoint}?{string.Join("&", query.Where(x => !string.IsNullOrWhiteSpace(x.Value)).Select(x => $"{Uri.EscapeDataString(x.Key)}={Uri.EscapeDataString(x.Value)}"))}";
    }

    public async Task<MailboxConnectionDto> CompleteOAuthAsync(string code, string state, CancellationToken ct = default)
    {
        var record = await db.OAuthStateRecords.SingleOrDefaultAsync(x => x.StateHash == Hash(state) && x.Provider == Provider, ct)
            ?? throw new InvalidOperationException("OAuth state is invalid.");
        if (record.UsedAt is not null || record.ExpiresAt <= DateTime.UtcNow) throw new InvalidOperationException("OAuth state is expired or already used.");
        record.UsedAt = DateTime.UtcNow;
        var token = await TokenAsync(new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = code, ["client_id"] = ClientId, ["client_secret"] = ClientSecret, ["redirect_uri"] = record.RedirectUri }, ct);
        var refreshToken = token.GetProperty("refresh_token").GetString() ?? throw new InvalidOperationException("OAuth provider did not return a refresh token.");
        var accessToken = token.GetProperty("access_token").GetString() ?? throw new InvalidOperationException("OAuth provider did not return an access token.");
        var email = await GetEmailAsync(accessToken, ct);
        var connection = await db.MailboxConnections.SingleOrDefaultAsync(x => x.UserId == record.UserId && x.Provider == Provider && x.EmailAddress == email, ct);
        if (connection is null) { connection = new MailboxConnection { Id = Guid.NewGuid(), UserId = record.UserId, Provider = Provider, EmailAddress = email, CreatedAt = DateTime.UtcNow }; db.MailboxConnections.Add(connection); }
        connection.Status = MailboxConnectionStatus.Connected; connection.Scopes = Scope; connection.EncryptedRefreshToken = secrets.Protect(refreshToken); connection.TokenExpiresAt = DateTime.UtcNow.AddSeconds(token.TryGetProperty("expires_in", out var seconds) ? seconds.GetInt32() : 3600); connection.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); return MockMailboxConnector.Map(connection);
    }

    protected async Task<MailboxConnection> ConnectionAsync(Guid id, CancellationToken ct) => await db.MailboxConnections.SingleOrDefaultAsync(x => x.Id == id && x.Provider == Provider, ct) ?? throw new InvalidOperationException("Mailbox connection was not found.");
    protected async Task<string> AccessTokenAsync(MailboxConnection connection, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(connection.EncryptedRefreshToken)) throw new InvalidOperationException("Mailbox refresh token is missing.");
        try { var token = await TokenAsync(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = secrets.Unprotect(connection.EncryptedRefreshToken), ["client_id"] = ClientId, ["client_secret"] = ClientSecret }, ct); return token.GetProperty("access_token").GetString() ?? throw new InvalidOperationException("OAuth provider did not return an access token."); }
        catch (HttpRequestException ex) when (ex.Message.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase)) { connection.Status = MailboxConnectionStatus.NeedsReauth; connection.LastError = "OAuth refresh token was rejected; reconnect the mailbox."; await db.SaveChangesAsync(ct); throw new InvalidOperationException(connection.LastError, ex); }
    }
    protected async Task EnsureTokenResponseAsync(HttpResponseMessage response, MailboxConnection connection, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(ct);
        if (body.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase) || response.StatusCode == System.Net.HttpStatusCode.Unauthorized) { connection.Status = MailboxConnectionStatus.NeedsReauth; connection.LastError = "Mailbox authorization expired; reconnect required."; await db.SaveChangesAsync(ct); }
        throw new HttpRequestException(body, null, response.StatusCode);
    }
    private async Task<JsonElement> TokenAsync(Dictionary<string, string> values, CancellationToken ct)
    {
        using var response = await Client.PostAsync(TokenEndpoint, new FormUrlEncodedContent(values), ct); var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException(body, null, response.StatusCode);
        using var json = JsonDocument.Parse(body); return json.RootElement.Clone();
    }
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

public sealed class MockMailboxConnector(IAppDbContext db, ISecretProtector secrets) : IAuthorizedMailboxConnector
{
    public string Provider => "Mock";
    public bool IsConfigured => true;
    public async Task<MailboxConnectionDto?> ConnectMockAsync(string userId, CancellationToken ct = default)
    {
        var connection = await db.MailboxConnections.FirstOrDefaultAsync(x => x.UserId == userId && x.Provider == Provider, ct);
        if (connection is null)
        {
            connection = new MailboxConnection { Id = Guid.NewGuid(), UserId = userId, Provider = Provider, EmailAddress = "mock@contoso.example", CreatedAt = DateTime.UtcNow };
            db.MailboxConnections.Add(connection);
        }
        connection.Status = MailboxConnectionStatus.Connected;
        connection.EncryptedRefreshToken = secrets.Protect("mock-refresh-token");
        connection.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Map(connection);
    }
    public async Task<IReadOnlyList<MailboxMessageDto>> FetchMessagesAsync(Guid connectionId, CancellationToken ct = default)
    {
        var connection = await db.MailboxConnections.AsNoTracking().FirstOrDefaultAsync(x => x.Id == connectionId, ct)
            ?? throw new InvalidOperationException("Mailbox connection was not found.");
        if (connection.Status != MailboxConnectionStatus.Connected) return [];
        return [new MailboxMessageDto($"mock-{connection.Id:N}", "recruiting@contoso.example",
            "Contoso technical interview invitation", "We would like to schedule a technical interview for your application at Contoso.",
            DateTime.UtcNow, "Contoso")];
    }
    internal static MailboxConnectionDto Map(MailboxConnection x) => new(x.Id, x.Provider, x.EmailAddress, x.Status.ToString(), x.LastSuccessfulSyncAt, x.LastError);
}

public sealed class GoogleMailboxConnector(IAppDbContext db, IOptions<MailboxOptions> options, ISecretProtector secrets, IHttpClientFactory clients) : OAuthMailboxConnectorBase(db, secrets, clients)
{
    public override string Provider => "Google";
    public override bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.GoogleClientId) && !string.IsNullOrWhiteSpace(options.Value.GoogleClientSecret);
    protected override MailboxOptions GetOptions() => options.Value;
    protected override string ClientId => options.Value.GoogleClientId;
    protected override string ClientSecret => options.Value.GoogleClientSecret;
    protected override string AuthorizationEndpoint => "https://accounts.google.com/o/oauth2/v2/auth";
    protected override string TokenEndpoint => "https://oauth2.googleapis.com/token";
    protected override string Scope => "https://www.googleapis.com/auth/gmail.readonly";
    protected override async Task<string> GetEmailAsync(string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://gmail.googleapis.com/gmail/v1/users/me/profile");
        request.Headers.Authorization = new("Bearer", accessToken);
        using var response = await Client.SendAsync(request, ct); response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return json.RootElement.TryGetProperty("emailAddress", out var email) ? email.GetString() ?? "unknown@gmail" : "unknown@gmail";
    }
    public override async Task<IReadOnlyList<MailboxMessageDto>> FetchMessagesAsync(Guid connectionId, CancellationToken ct = default)
    {
        var connection = await ConnectionAsync(connectionId, ct);
        var token = await AccessTokenAsync(connection, ct);
        var url = string.IsNullOrWhiteSpace(connection.SyncCursor)
            ? $"https://gmail.googleapis.com/gmail/v1/users/me/messages?q={Uri.EscapeDataString($"newer_than:{Math.Max(1, Options.InitialLookbackDays)}d (interview OR recruiter OR application OR hiring)")}&maxResults=100"
            : $"https://gmail.googleapis.com/gmail/v1/users/me/history?startHistoryId={Uri.EscapeDataString(connection.SyncCursor)}&historyTypes=messageAdded";
        using var request = new HttpRequestMessage(HttpMethod.Get, url); request.Headers.Authorization = new("Bearer", token);
        using var response = await Client.SendAsync(request, ct);
        if ((int)response.StatusCode == 404 && !string.IsNullOrWhiteSpace(connection.SyncCursor)) { connection.SyncCursor = null; await Db.SaveChangesAsync(ct); return await FetchMessagesAsync(connectionId, ct); }
        await EnsureTokenResponseAsync(response, connection, ct);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var ids = new List<string>();
        if (document.RootElement.TryGetProperty("messages", out var messages)) ids.AddRange(messages.EnumerateArray().Select(x => x.GetProperty("id").GetString()!).Where(x => x is not null));
        if (document.RootElement.TryGetProperty("history", out var history))
            ids.AddRange(history.EnumerateArray().SelectMany(x => x.TryGetProperty("messagesAdded", out var added) ? added.EnumerateArray() : []).Select(x => x.GetProperty("message").GetProperty("id").GetString()!).Where(x => x is not null));
        if (document.RootElement.TryGetProperty("historyId", out var historyId)) connection.SyncCursor = historyId.GetString();
        var result = new List<MailboxMessageDto>();
        foreach (var id in ids.Distinct())
        {
            using var messageRequest = new HttpRequestMessage(HttpMethod.Get, $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{id}?format=metadata&metadataHeaders=From&metadataHeaders=Subject");
            messageRequest.Headers.Authorization = new("Bearer", token);
            using var messageResponse = await Client.SendAsync(messageRequest, ct); if (!messageResponse.IsSuccessStatusCode) continue;
            using var message = JsonDocument.Parse(await messageResponse.Content.ReadAsStringAsync(ct));
            var headers = message.RootElement.GetProperty("payload").GetProperty("headers").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString() ?? "", x => x.GetProperty("value").GetString(), StringComparer.OrdinalIgnoreCase);
            result.Add(new MailboxMessageDto(id, headers.GetValueOrDefault("From"), headers.GetValueOrDefault("Subject"), message.RootElement.TryGetProperty("snippet", out var snippet) ? snippet.GetString() : null, DateTime.UtcNow));
        }
        await Db.SaveChangesAsync(ct); return result;
    }
}

public sealed class MicrosoftMailboxConnector(IAppDbContext db, IOptions<MailboxOptions> options, ISecretProtector secrets, IHttpClientFactory clients) : OAuthMailboxConnectorBase(db, secrets, clients)
{
    public override string Provider => "Microsoft";
    public override bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.MicrosoftClientId) && !string.IsNullOrWhiteSpace(options.Value.MicrosoftClientSecret);
    protected override MailboxOptions GetOptions() => options.Value;
    protected override string ClientId => options.Value.MicrosoftClientId;
    protected override string ClientSecret => options.Value.MicrosoftClientSecret;
    protected override string AuthorizationEndpoint => "https://login.microsoftonline.com/common/oauth2/v2.0/authorize";
    protected override string TokenEndpoint => "https://login.microsoftonline.com/common/oauth2/v2.0/token";
    protected override string Scope => "Mail.Read offline_access User.Read";
    protected override async Task<string> GetEmailAsync(string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://graph.microsoft.com/v1.0/me"); request.Headers.Authorization = new("Bearer", accessToken);
        using var response = await Client.SendAsync(request, ct); response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return json.RootElement.TryGetProperty("mail", out var mail) ? mail.GetString() ?? "unknown@outlook" : json.RootElement.GetProperty("userPrincipalName").GetString() ?? "unknown@outlook";
    }
    public override async Task<IReadOnlyList<MailboxMessageDto>> FetchMessagesAsync(Guid connectionId, CancellationToken ct = default)
    {
        var connection = await ConnectionAsync(connectionId, ct); var token = await AccessTokenAsync(connection, ct);
        var url = connection.SyncCursor ?? "https://graph.microsoft.com/v1.0/me/mailFolders/inbox/messages/delta?$select=id,from,subject,bodyPreview,receivedDateTime&$top=100";
        using var request = new HttpRequestMessage(HttpMethod.Get, url); request.Headers.Authorization = new("Bearer", token);
        using var response = await Client.SendAsync(request, ct); await EnsureTokenResponseAsync(response, connection, ct);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (json.RootElement.TryGetProperty("@odata.deltaLink", out var delta)) connection.SyncCursor = delta.GetString();
        var values = json.RootElement.TryGetProperty("value", out var value) ? value.EnumerateArray() : [];
        var result = values.Where(x => x.TryGetProperty("id", out _)).Select(x => new MailboxMessageDto(x.GetProperty("id").GetString()!, x.TryGetProperty("from", out var from) && from.TryGetProperty("emailAddress", out var address) ? address.GetProperty("address").GetString() : null, x.TryGetProperty("subject", out var subject) ? subject.GetString() : null, x.TryGetProperty("bodyPreview", out var preview) ? preview.GetString() : null, x.TryGetProperty("receivedDateTime", out var received) && received.TryGetDateTime(out var date) ? date.ToUniversalTime() : DateTime.UtcNow)).ToList();
        await Db.SaveChangesAsync(ct); return result;
    }
}

public sealed class MailboxService(
    IAppDbContext db,
    IEnumerable<IAuthorizedMailboxConnector> connectors,
    IApplicationResponseService responses,
    IOptions<MailboxOptions> options,
    IHostEnvironment environment,
    IAuditService audit) : IMailboxService
{
    // Compatibility constructor for unit tests and local callers that predate environment-aware mock gating.
    public MailboxService(IAppDbContext db, IEnumerable<IAuthorizedMailboxConnector> connectors, IApplicationResponseService responses)
        : this(db, connectors, responses, Options.Create(new MailboxOptions()), new DevelopmentHostEnvironment(), new AuditService(db))
    {
    }

    public async Task<IReadOnlyList<MailboxConnectionDto>> ListAsync(CancellationToken ct = default) =>
        await db.MailboxConnections.AsNoTracking().OrderBy(x => x.Provider).Select(x =>
            new MailboxConnectionDto(x.Id, x.Provider, x.EmailAddress, x.Status.ToString(), x.LastSuccessfulSyncAt, x.LastError)).ToListAsync(ct);
    public Task<IReadOnlyList<MailboxProviderDto>> ProvidersAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MailboxProviderDto>>(connectors.Select(x => new MailboxProviderDto(x.Provider, x.IsConfigured,
            x is IOAuthMailboxConnector && x.IsConfigured ? $"/api/mailbox/connect/{x.Provider.ToLowerInvariant()}" : null)).ToList());
    public async Task<MailboxConnectionDto> ConnectMockAsync(string userId, CancellationToken ct = default)
    {
        if (environment.IsProduction() || !options.Value.UseMockProvider)
            throw new InvalidOperationException("Mock mailbox connections are disabled outside approved local/test environments.");
        var result = await connectors.OfType<MockMailboxConnector>().Single().ConnectMockAsync(userId, ct)
            ?? throw new InvalidOperationException("Mock mailbox connection was not created.");
        await audit.RecordAsync(AuditEventType.MailboxConnect, "Connected mock mailbox.", "MailboxConnection", result.Id.ToString(), userId, ct);
        return result;
    }
    public async Task<string> StartOAuthAsync(string provider, string userId, string redirectUri, CancellationToken ct = default) =>
        await OAuth(provider).StartOAuthAsync(userId, redirectUri, ct);
    public async Task<MailboxConnectionDto> CompleteOAuthAsync(string provider, string code, string state, CancellationToken ct = default)
    {
        var result = await OAuth(provider).CompleteOAuthAsync(code, state, ct);
        await audit.RecordAsync(AuditEventType.MailboxConnect, $"Connected {provider} mailbox.", "MailboxConnection", result.Id.ToString(), null, ct);
        return result;
    }
    public async Task DisconnectAsync(Guid connectionId, CancellationToken ct = default)
    {
        var connection = await db.MailboxConnections.FirstOrDefaultAsync(x => x.Id == connectionId, ct)
            ?? throw new InvalidOperationException("Mailbox connection was not found.");
        connection.Status = MailboxConnectionStatus.Disconnected; connection.EncryptedRefreshToken = null; connection.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(AuditEventType.MailboxDisconnect, $"Disconnected {connection.Provider} mailbox.", "MailboxConnection", connection.Id.ToString(), connection.UserId, ct);
    }
    public async Task<int> SyncAsync(Guid? connectionId = null, CancellationToken ct = default)
    {
        var connections = await db.MailboxConnections.Where(x => x.Status == MailboxConnectionStatus.Connected && (connectionId == null || x.Id == connectionId)).ToListAsync(ct);
        var count = 0;
        foreach (var connection in connections)
        {
            var connector = connectors.FirstOrDefault(x => x.Provider == connection.Provider);
            if (connector is null) continue;
            try
            {
                foreach (var message in await connector.FetchMessagesAsync(connection.Id, ct))
                {
                    await responses.ImportAsync(new ApplicationResponseMessage(connection.Provider, message.ExternalReference, message.Sender, message.Subject, message.Snippet, message.ReceivedAt, message.CompanyHint, message.JobTitleHint), ct);
                    count++;
                }
                connection.LastSyncAt = connection.LastSuccessfulSyncAt = DateTime.UtcNow; connection.LastError = null;
            }
            catch (Exception ex) { connection.LastSyncAt = DateTime.UtcNow; connection.LastError = ex.Message[..Math.Min(1000, ex.Message.Length)]; }
        }
        await db.SaveChangesAsync(ct);
        return count;
    }
    private IOAuthMailboxConnector OAuth(string provider) =>
        connectors.OfType<IOAuthMailboxConnector>().SingleOrDefault(x => string.Equals(x.Provider, provider, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"{provider} mailbox is not configured.");
}
