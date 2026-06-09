using System.Net;
using System.Text.Json;

namespace ClaudeStatus;

public sealed class ClaudeApiClient : IDisposable
{
    const string BaseUrl   = "https://claude.ai";
    const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
        "AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/120.0.0.0 Safari/537.36";

    readonly HttpClient     _http;
    readonly ClaudeSettings _settings;
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public ClaudeApiClient(ClaudeSettings settings)
    {
        _settings = settings;
        _http = new HttpClient();
        _http.DefaultRequestHeaders.Add("User-Agent", UserAgent);
        _http.DefaultRequestHeaders.Add("anthropic-client-platform", "web_claude_ai");
    }

    public async Task<string> ResolveOrgIdAsync(CancellationToken ct = default)
    {
        var orgsJson = await SendAsync("/api/organizations",
            $"sessionKey={_settings.SessionKey}", ct);
        var orgs = JsonSerializer.Deserialize<JsonElement[]>(orgsJson, JsonOpts)!;

        try
        {
            var bootJson = await SendAsync("/api/bootstrap",
                $"sessionKey={_settings.SessionKey}", ct);
            var boot = JsonSerializer.Deserialize<JsonElement>(bootJson, JsonOpts);
            if (boot.TryGetProperty("account", out var acc) &&
                acc.TryGetProperty("lastActiveOrgId", out var id))
                return id.GetString()!;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { /* fall through to first org */ }

        if (orgs.Length == 0)
            throw new InvalidOperationException("No Claude organizations found for this account.");

        return orgs[0].GetProperty("id").GetString()!;
    }

    public async Task<UsageData> FetchUsageAsync(string orgId, CancellationToken ct = default)
    {
        var cookie = $"sessionKey={_settings.SessionKey}; lastActiveOrg={orgId}";
        var json   = await SendAsync($"/api/organizations/{orgId}/usage", cookie, ct);
        return JsonSerializer.Deserialize<UsageData>(json, JsonOpts)!;
    }

    async Task<string> SendAsync(string path, string cookieHeader, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
        req.Headers.Add("Cookie", cookieHeader);
        var resp = await _http.SendAsync(req, ct);
        if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException("Session expired or invalid.");
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public void Dispose() => _http.Dispose();
}
