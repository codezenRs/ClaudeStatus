using System.Diagnostics;
using System.Text.Json;

namespace ClaudeStatus;

public sealed class ClaudeApiClient : IDisposable
{
    const string BaseUrl   = "https://claude.ai";
    const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
        "AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/120.0.0.0 Safari/537.36";

    readonly ClaudeSettings _settings;
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public ClaudeApiClient(ClaudeSettings settings) => _settings = settings;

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

        return orgs[0].GetProperty("uuid").GetString()!;
    }

    public async Task<UsageData> FetchUsageAsync(string orgId, CancellationToken ct = default)
    {
        var cookie = $"sessionKey={_settings.SessionKey}; lastActiveOrg={orgId}";
        var json   = await SendAsync($"/api/organizations/{orgId}/usage", cookie, ct);
        return JsonSerializer.Deserialize<UsageData>(json, JsonOpts)!;
    }

    // curl.exe (bundled with Windows 10+) bypasses Cloudflare TLS fingerprinting
    // that blocks .NET's SocketsHttpHandler.
    async Task<string> SendAsync(string path, string cookieHeader, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("curl.exe")
        {
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
        };
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add("-H"); psi.ArgumentList.Add($"Cookie: {cookieHeader}");
        psi.ArgumentList.Add("-H"); psi.ArgumentList.Add($"User-Agent: {UserAgent}");
        psi.ArgumentList.Add("-H"); psi.ArgumentList.Add("anthropic-client-platform: web_claude_ai");
        psi.ArgumentList.Add("-H"); psi.ArgumentList.Add("Accept: application/json");
        psi.ArgumentList.Add("-w"); psi.ArgumentList.Add("\n%{http_code}");
        psi.ArgumentList.Add(BaseUrl + path);

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start curl.exe");

        var output = await proc.StandardOutput.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        var lastNl = output.LastIndexOf('\n');
        var body   = lastNl < 0 ? output : output[..lastNl];
        var status = lastNl < 0 ? "" : output[(lastNl + 1)..].Trim();

        if (!int.TryParse(status, out var code))
            throw new HttpRequestException("curl returned unexpected output.");

        if (code is 401 or 403)
            throw new UnauthorizedAccessException("Session expired or invalid.");

        if (code < 200 || code >= 300)
            throw new HttpRequestException($"HTTP {code}");

        return body;
    }

    public void Dispose() { /* no unmanaged resources */ }
}
