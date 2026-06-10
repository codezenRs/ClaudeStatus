# Claude Status Widget Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a borderless Windows Forms widget that sits in the taskbar near the system clock and displays Claude.ai usage bars (5-hour, 7-day, 7-day Sonnet) in real-time.

**Architecture:** A `WidgetApplicationContext` (no main form) owns a `PeriodicTimer` that calls `ClaudeApiClient` every 60 s, pushes `UsageData` into `WidgetForm`, and a `NotifyIcon` for right-click control. `BarPainter` is a static helper for color thresholds and countdown formatting. Config lives in `appsettings.json` bound via `Microsoft.Extensions.Configuration`.

**Tech Stack:** .NET 10, Windows Forms, System.Text.Json, System.Drawing, Microsoft.Extensions.Configuration.Json + Binder, xUnit

---

## File Map

| File | Action |
|------|--------|
| `ClaudeStatus.csproj` | Modify — add NuGet refs, appsettings copy |
| `appsettings.json` | Create — default config |
| `UsageData.cs` | Create — API response records |
| `ClaudeSettings.cs` | Create — config POCO |
| `BarPainter.cs` | Create — static color/countdown helpers |
| `ClaudeApiClient.cs` | Create — HttpClient wrapper |
| `WidgetForm.cs` | Create — borderless taskbar form |
| `WidgetApplicationContext.cs` | Create — app lifetime, timer, tray |
| `Program.cs` | Replace — Mutex + ApplicationContext entry |
| `Form1.cs` / `Form1.Designer.cs` / `Form1.resx` | Delete |
| `ClaudeStatus.Tests/ClaudeStatus.Tests.csproj` | Create — xUnit test project |
| `ClaudeStatus.Tests/BarPainterTests.cs` | Create — color + countdown tests |
| `ClaudeStatus.Tests/UsageDataTests.cs` | Create — JSON deserialization tests |

---

## Task 1: Project Setup

**Files:**
- Modify: `ClaudeStatus.csproj`
- Create: `appsettings.json`
- Create: `ClaudeStatus.Tests/ClaudeStatus.Tests.csproj`

- [ ] **Step 1: Replace csproj content**

Replace the entire content of `ClaudeStatus.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <UseWindowsForms>true</UseWindowsForms>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Configuration.Json" Version="9.0.0" />
    <PackageReference Include="Microsoft.Extensions.Configuration.Binder" Version="9.0.0" />
  </ItemGroup>

  <ItemGroup>
    <None Update="appsettings.json">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
  </ItemGroup>

</Project>
```

- [ ] **Step 2: Create appsettings.json**

Create `appsettings.json` at the project root:

```json
{
  "Claude": {
    "SessionKey": "",
    "OrgId": "",
    "RefreshIntervalSeconds": 60,
    "ShowSonnetBar": true
  }
}
```

- [ ] **Step 3: Create the test project**

Create `ClaudeStatus.Tests/ClaudeStatus.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
    <UseWindowsForms>true</UseWindowsForms>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.11.1" />
    <PackageReference Include="xunit" Version="2.9.0" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\ClaudeStatus.csproj" />
  </ItemGroup>

</Project>
```

- [ ] **Step 4: Add test project to solution**

```powershell
dotnet sln ClaudeStatus.slnx add ClaudeStatus.Tests/ClaudeStatus.Tests.csproj
```

Expected: `Project 'ClaudeStatus.Tests\ClaudeStatus.Tests.csproj' added to the solution.`

- [ ] **Step 5: Restore packages**

```powershell
dotnet restore
```

Expected: `Restore completed` with no errors.

- [ ] **Step 6: Commit**

```powershell
git init
git add ClaudeStatus.csproj appsettings.json ClaudeStatus.Tests/ ClaudeStatus.slnx
git commit -m "chore: project setup — add NuGet deps, appsettings, test project"
```

---

## Task 2: Data Models

**Files:**
- Create: `UsageData.cs`
- Create: `ClaudeSettings.cs`

No unit tests — these are pure data containers with no logic.

- [ ] **Step 1: Create UsageData.cs**

```csharp
using System.Text.Json.Serialization;

namespace ClaudeStatus;

public record UsagePeriod(
    [property: JsonPropertyName("utilization")] double Utilization,
    [property: JsonPropertyName("resets_at")]   DateTime ResetsAt
);

public record UsageData(
    [property: JsonPropertyName("five_hour")]        UsagePeriod FiveHour,
    [property: JsonPropertyName("seven_day")]        UsagePeriod SevenDay,
    [property: JsonPropertyName("seven_day_sonnet")] UsagePeriod SevenDaySonnet
);
```

- [ ] **Step 2: Create ClaudeSettings.cs**

```csharp
namespace ClaudeStatus;

public class ClaudeSettings
{
    public string SessionKey            { get; set; } = "";
    public string OrgId                 { get; set; } = "";
    public int    RefreshIntervalSeconds { get; set; } = 60;
    public bool   ShowSonnetBar          { get; set; } = true;
}
```

- [ ] **Step 3: Verify build**

```powershell
dotnet build ClaudeStatus.csproj
```

Expected: `Build succeeded` with 0 errors.

- [ ] **Step 4: Commit**

```powershell
git add UsageData.cs ClaudeSettings.cs
git commit -m "feat: add UsageData and ClaudeSettings data models"
```

---

## Task 3: BarPainter — TDD

**Files:**
- Create: `BarPainter.cs`
- Create: `ClaudeStatus.Tests/BarPainterTests.cs`

- [ ] **Step 1: Write failing tests**

Create `ClaudeStatus.Tests/BarPainterTests.cs`:

```csharp
using System.Drawing;
using ClaudeStatus;

namespace ClaudeStatus.Tests;

public class BarPainterTests
{
    [Theory]
    [InlineData(0,    99,  102, 241)]  // indigo
    [InlineData(74.9, 99,  102, 241)]  // indigo — just below amber threshold
    [InlineData(75,   245, 158, 11)]   // amber
    [InlineData(89.9, 245, 158, 11)]   // amber — just below red threshold
    [InlineData(90,   239, 68,  68)]   // red
    [InlineData(100,  239, 68,  68)]   // red — full
    public void GetBarColor_ReturnsCorrectColor(double utilization, int r, int g, int b)
    {
        var color = BarPainter.GetBarColor(utilization);
        Assert.Equal(Color.FromArgb(r, g, b), color);
    }

    [Fact]
    public void FormatCountdown_WhenMoreThan60Min_ReturnsHoursAndMinutes()
    {
        var resetsAt = DateTime.UtcNow.AddHours(3).AddMinutes(26);
        Assert.Equal("3h 26m", BarPainter.FormatCountdown(resetsAt));
    }

    [Fact]
    public void FormatCountdown_WhenExactly60Min_ReturnsHoursAndMinutes()
    {
        var resetsAt = DateTime.UtcNow.AddHours(1);
        Assert.Equal("1h 0m", BarPainter.FormatCountdown(resetsAt));
    }

    [Fact]
    public void FormatCountdown_WhenLessThan60Min_ReturnsMinutesOnly()
    {
        var resetsAt = DateTime.UtcNow.AddMinutes(18);
        Assert.Equal("18m", BarPainter.FormatCountdown(resetsAt));
    }

    [Fact]
    public void FormatCountdown_WhenExpired_ReturnsResetting()
    {
        var resetsAt = DateTime.UtcNow.AddSeconds(-1);
        Assert.Equal("resetting", BarPainter.FormatCountdown(resetsAt));
    }
}
```

- [ ] **Step 2: Run tests — expect failure**

```powershell
dotnet test ClaudeStatus.Tests/ClaudeStatus.Tests.csproj --filter "BarPainterTests"
```

Expected: build error — `BarPainter` does not exist yet.

- [ ] **Step 3: Create BarPainter.cs**

```csharp
using System.Drawing;

namespace ClaudeStatus;

public static class BarPainter
{
    public static readonly Color Indigo = Color.FromArgb(99,  102, 241);
    public static readonly Color Amber  = Color.FromArgb(245, 158, 11);
    public static readonly Color Red    = Color.FromArgb(239, 68,  68);

    static readonly Color TrackColor  = Color.FromArgb(55,  65,  81);
    static readonly Color LabelColor  = Color.FromArgb(156, 163, 175);
    static readonly Color ResetColor  = Color.FromArgb(107, 114, 128);

    public static Color GetBarColor(double utilization) => utilization switch
    {
        >= 90 => Red,
        >= 75 => Amber,
        _     => Indigo
    };

    public static string FormatCountdown(DateTime resetsAt)
    {
        var remaining = resetsAt.ToUniversalTime() - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero) return "resetting";
        if (remaining.TotalMinutes < 60) return $"{(int)remaining.TotalMinutes}m";
        return $"{(int)remaining.TotalHours}h {remaining.Minutes}m";
    }

    // Draws one bar row: [label]  [track+fill]  [pct%]
    // area spans the full row rectangle inside the form.
    public static void DrawBarRow(
        Graphics g, RectangleF area, string label, double utilization)
    {
        const float labelWidth = 24f;
        const float pctWidth   = 34f;
        const float innerGap   = 4f;
        const float barHeight  = 4f;

        float trackX = area.Left + labelWidth + innerGap;
        float trackW = area.Width - labelWidth - pctWidth - innerGap * 2f;
        float barY   = area.Top + (area.Height - barHeight) / 2f;

        using var labelFont = new Font("Segoe UI", 7.5f);
        var lSize = g.MeasureString(label, labelFont);
        g.DrawString(label, labelFont, new SolidBrush(LabelColor),
            area.Left, area.Top + (area.Height - lSize.Height) / 2f);

        g.FillRectangle(new SolidBrush(TrackColor), trackX, barY, trackW, barHeight);

        var barColor = GetBarColor(utilization);
        float fillW  = Math.Clamp((float)(utilization / 100.0) * trackW, 0f, trackW);
        if (fillW > 0)
            g.FillRectangle(new SolidBrush(barColor), trackX, barY, fillW, barHeight);

        using var pctFont = new Font("Segoe UI", 7.5f);
        string pctText = $"{(int)Math.Clamp(utilization, 0, 100)}%";
        var pSize = g.MeasureString(pctText, pctFont);
        g.DrawString(pctText, pctFont, new SolidBrush(barColor),
            trackX + trackW + innerGap, area.Top + (area.Height - pSize.Height) / 2f);
    }
}
```

- [ ] **Step 4: Run tests — expect pass**

```powershell
dotnet test ClaudeStatus.Tests/ClaudeStatus.Tests.csproj --filter "BarPainterTests"
```

Expected: `Passed! - 9 test(s)`

- [ ] **Step 5: Commit**

```powershell
git add BarPainter.cs ClaudeStatus.Tests/BarPainterTests.cs
git commit -m "feat: add BarPainter with color thresholds and countdown formatting"
```

---

## Task 4: ClaudeApiClient — TDD (JSON parsing)

**Files:**
- Create: `ClaudeApiClient.cs`
- Create: `ClaudeStatus.Tests/UsageDataTests.cs`

The HTTP calls themselves can't be unit-tested without a live session key. We test that JSON deserialization works correctly.

- [ ] **Step 1: Write failing JSON parse test**

Create `ClaudeStatus.Tests/UsageDataTests.cs`:

```csharp
using System.Text.Json;
using ClaudeStatus;

namespace ClaudeStatus.Tests;

public class UsageDataTests
{
    const string SampleJson = """
        {
            "five_hour":        { "utilization": 62.5, "resets_at": "2026-06-09T15:00:00Z" },
            "seven_day":        { "utilization": 34.0, "resets_at": "2026-06-14T00:00:00Z" },
            "seven_day_sonnet": { "utilization": 18.1, "resets_at": "2026-06-14T00:00:00Z" }
        }
        """;

    [Fact]
    public void Deserialize_ParsesAllPeriods()
    {
        var data = JsonSerializer.Deserialize<UsageData>(SampleJson);

        Assert.NotNull(data);
        Assert.Equal(62.5, data.FiveHour.Utilization);
        Assert.Equal(34.0, data.SevenDay.Utilization);
        Assert.Equal(18.1, data.SevenDaySonnet.Utilization);
    }

    [Fact]
    public void Deserialize_ParsesResetsAt_AsUtc()
    {
        var data = JsonSerializer.Deserialize<UsageData>(SampleJson)!;

        Assert.Equal(DateTimeKind.Utc, data.FiveHour.ResetsAt.Kind);
        Assert.Equal(new DateTime(2026, 6, 9, 15, 0, 0, DateTimeKind.Utc), data.FiveHour.ResetsAt);
    }
}
```

- [ ] **Step 2: Run test — expect pass** (UsageData already exists with correct JsonPropertyName attributes)

```powershell
dotnet test ClaudeStatus.Tests/ClaudeStatus.Tests.csproj --filter "UsageDataTests"
```

Expected: `Passed! - 2 test(s)`

If the `resets_at` DateTime kind test fails, add `JsonSerializerOptions` to `UsageData` deserialization (see Step 3 note).

- [ ] **Step 3: Create ClaudeApiClient.cs**

```csharp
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

    readonly HttpClient       _http;
    readonly ClaudeSettings   _settings;
    static readonly JsonSerializerOptions _jsonOpts = new() { PropertyNameCaseInsensitive = true };

    public ClaudeApiClient(ClaudeSettings settings)
    {
        _settings = settings;
        _http = new HttpClient();
        _http.DefaultRequestHeaders.Add("User-Agent", UserAgent);
        _http.DefaultRequestHeaders.Add("anthropic-client-platform", "web_claude_ai");
    }

    // Fetches the last-active org ID from /api/bootstrap, falling back to
    // the first org in /api/organizations if bootstrap fails or returns no match.
    public async Task<string> ResolveOrgIdAsync(CancellationToken ct = default)
    {
        var orgsJson = await GetAsync("/api/organizations", _settings.SessionKey, ct);
        var orgs     = JsonSerializer.Deserialize<JsonElement[]>(orgsJson, _jsonOpts)!;

        // Prefer lastActiveOrgId from /api/bootstrap
        try
        {
            var bootJson = await GetAsync("/api/bootstrap", _settings.SessionKey, ct);
            var boot     = JsonSerializer.Deserialize<JsonElement>(bootJson, _jsonOpts);
            if (boot.TryGetProperty("account", out var account) &&
                account.TryGetProperty("lastActiveOrgId", out var lastActive))
            {
                return lastActive.GetString()!;
            }
        }
        catch { /* fall through */ }

        return orgs[0].GetProperty("id").GetString()!;
    }

    public async Task<UsageData> FetchUsageAsync(string orgId, CancellationToken ct = default)
    {
        var cookie = $"sessionKey={_settings.SessionKey}; lastActiveOrg={orgId}";
        var json   = await GetAsync($"/api/organizations/{orgId}/usage", cookie, ct);
        return JsonSerializer.Deserialize<UsageData>(json, _jsonOpts)!;
    }

    // cookie param is passed as the full Cookie header value.
    async Task<string> GetAsync(string path, string cookie, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
        req.Headers.Add("Cookie", $"sessionKey={_settings.SessionKey}");
        if (path.Contains("/usage"))
            req.Headers.Remove("Cookie"); // rebuild with lastActiveOrg below — handled by caller

        // For FetchUsageAsync the cookie already contains both values; re-set it.
        req.Headers.Remove("Cookie");
        req.Headers.Add("Cookie", cookie);

        var resp = await _http.SendAsync(req, ct);

        if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException("Claude session expired or invalid.");

        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public void Dispose() => _http.Dispose();
}
```

> **Note on `GetAsync`:** The cookie parameter is passed as the full Cookie header value so both `ResolveOrgIdAsync` and `FetchUsageAsync` can share the method. `ResolveOrgIdAsync` passes `sessionKey=...` only; `FetchUsageAsync` passes `sessionKey=...; lastActiveOrg=...`.

Wait — the above has a logic bug (removing/re-adding cookie in a confusing way). Use this cleaner version instead:

```csharp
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
        var orgsJson = await SendAsync($"/api/organizations",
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
        catch { /* fall through to first org */ }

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
```

- [ ] **Step 4: Build to verify**

```powershell
dotnet build ClaudeStatus.csproj
```

Expected: `Build succeeded` 0 errors.

- [ ] **Step 5: Commit**

```powershell
git add ClaudeApiClient.cs ClaudeStatus.Tests/UsageDataTests.cs
git commit -m "feat: add ClaudeApiClient and UsageData JSON parse tests"
```

---

## Task 5: WidgetForm

**Files:**
- Create: `WidgetForm.cs`

No unit tests — pure UI component. Verified visually in Task 7.

- [ ] **Step 1: Create WidgetForm.cs**

```csharp
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClaudeStatus;

internal sealed class WidgetForm : Form
{
    internal enum WidgetState { Loading, Normal, AuthError, Offline, NotConfigured }

    UsageData?   _data;
    WidgetState  _state = WidgetState.Loading;
    readonly bool       _showSonnet;
    readonly ToolTip    _tooltip = new();

    internal WidgetForm(bool showSonnet)
    {
        _showSonnet = showSonnet;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar   = false;
        TopMost         = true;
        StartPosition   = FormStartPosition.Manual;
        BackColor       = Color.FromArgb(17, 24, 39);
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.DoubleBuffer,
            true);

        PositionOnTaskbar();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    internal void SetState(WidgetState state, UsageData? data = null)
    {
        if (InvokeRequired) { Invoke(() => SetState(state, data)); return; }
        _state = state;
        _data  = data;
        RefreshTooltip();
        Invalidate();
    }

    internal void PositionOnTaskbar()
    {
        var screen    = Screen.PrimaryScreen!;
        int taskbarH  = screen.Bounds.Height - screen.WorkingArea.Height;
        int w         = _showSonnet ? 170 : 155;
        SetBounds(
            screen.WorkingArea.Right - w - 8,
            screen.WorkingArea.Bottom,
            w,
            taskbarH);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        switch (_state)
        {
            case WidgetState.NotConfigured:
                DrawCenteredText(g, "⚠ Open appsettings.json", Color.FromArgb(245, 158, 11));
                return;
            case WidgetState.AuthError:
                DrawCenteredText(g, "⚠ Auth error", Color.FromArgb(239, 68, 68));
                return;
            case WidgetState.Offline:
                if (_data != null) { DrawBars(g); DrawCenteredText(g, "⚠ offline", Color.FromArgb(156, 163, 175), alpha: 140); }
                else DrawCenteredText(g, "⚠ offline", Color.FromArgb(156, 163, 175));
                return;
            case WidgetState.Loading:
                DrawCenteredText(g, "Loading…", Color.FromArgb(156, 163, 175));
                return;
            default:
                DrawBars(g);
                return;
        }
    }

    void DrawBars(Graphics g)
    {
        if (_data == null) return;
        var bars  = GetBars();
        float rowH = (ClientSize.Height - 10f) / bars.Length;
        float y   = 5f;
        foreach (var (label, period) in bars)
        {
            BarPainter.DrawBarRow(g,
                new RectangleF(8, y, ClientSize.Width - 16, rowH),
                label, period.Utilization);
            y += rowH;
        }
    }

    void DrawCenteredText(Graphics g, string text, Color color, int alpha = 255)
    {
        using var font = new Font("Segoe UI", 7.5f);
        var sz = g.MeasureString(text, font);
        g.DrawString(text, font,
            new SolidBrush(Color.FromArgb(alpha, color)),
            (ClientSize.Width  - sz.Width)  / 2f,
            (ClientSize.Height - sz.Height) / 2f);
    }

    void RefreshTooltip()
    {
        if (_data == null) { _tooltip.SetToolTip(this, ""); return; }
        var lines = GetBars()
            .Select(b => $"{b.label}: resets in {BarPainter.FormatCountdown(b.period.ResetsAt)}");
        _tooltip.SetToolTip(this, string.Join("\n", lines));
    }

    (string label, UsagePeriod period)[] GetBars()
    {
        var list = new List<(string, UsagePeriod)>
        {
            ("5h",  _data!.FiveHour),
            ("7d",  _data.SevenDay)
        };
        if (_showSonnet) list.Add(("son", _data.SevenDaySonnet));
        return [.. list];
    }

    // Hide from Alt+Tab
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
            return cp;
        }
    }

    void OnDisplaySettingsChanged(object? sender, EventArgs e) => PositionOnTaskbar();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _tooltip.Dispose();
        }
        base.Dispose(disposing);
    }
}
```

- [ ] **Step 2: Build**

```powershell
dotnet build ClaudeStatus.csproj
```

Expected: `Build succeeded` 0 errors.

- [ ] **Step 3: Commit**

```powershell
git add WidgetForm.cs
git commit -m "feat: add WidgetForm — borderless taskbar widget with GDI+ bar painting"
```

---

## Task 6: WidgetApplicationContext + Program.cs

**Files:**
- Create: `WidgetApplicationContext.cs`
- Modify: `Program.cs`

- [ ] **Step 1: Create WidgetApplicationContext.cs**

```csharp
using System.Timers;
using Microsoft.Win32;

namespace ClaudeStatus;

internal sealed class WidgetApplicationContext : ApplicationContext
{
    readonly ClaudeSettings  _settings;
    readonly ClaudeApiClient? _client;
    readonly WidgetForm       _form;
    readonly NotifyIcon       _tray;
    readonly System.Timers.Timer? _timer;
    string? _orgId;

    internal WidgetApplicationContext(ClaudeSettings settings)
    {
        _settings = settings;
        _form     = new WidgetForm(settings.ShowSonnetBar);
        _form.Show();
        _tray = BuildTray();
        _tray.Visible = true;

        if (string.IsNullOrWhiteSpace(settings.SessionKey))
        {
            _form.SetState(WidgetForm.WidgetState.NotConfigured);
            return;
        }

        _client = new ClaudeApiClient(settings);
        _orgId  = string.IsNullOrWhiteSpace(settings.OrgId) ? null : settings.OrgId;

        int intervalMs = Math.Max(settings.RefreshIntervalSeconds, 30) * 1000;
        _timer = new System.Timers.Timer(intervalMs) { AutoReset = true };
        _timer.Elapsed += async (_, _) => await PollAsync();
        _timer.Start();

        _ = InitAsync();
    }

    async Task InitAsync()
    {
        try
        {
            if (_orgId == null)
                _orgId = await _client!.ResolveOrgIdAsync();
            await PollAsync();
        }
        catch (UnauthorizedAccessException)
        {
            _form.SetState(WidgetForm.WidgetState.AuthError);
        }
        catch
        {
            _form.SetState(WidgetForm.WidgetState.Offline);
        }
    }

    async Task PollAsync()
    {
        try
        {
            var data = await _client!.FetchUsageAsync(_orgId!);
            _form.SetState(WidgetForm.WidgetState.Normal, data);
        }
        catch (UnauthorizedAccessException)
        {
            _form.SetState(WidgetForm.WidgetState.AuthError);
        }
        catch
        {
            _form.SetState(WidgetForm.WidgetState.Offline);
        }
    }

    NotifyIcon BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Refresh Now", null, async (_, _) => await PollAsync());
        menu.Items.Add("Open appsettings.json", null, (_, _) =>
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            System.Diagnostics.Process.Start("notepad.exe", path);
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Application.Exit());

        return new NotifyIcon
        {
            Icon             = BuildTrayIcon(),
            Text             = "Claude Status",
            ContextMenuStrip = menu
        };
    }

    static Icon BuildTrayIcon()
    {
        using var bmp = new System.Drawing.Bitmap(16, 16);
        using var g   = System.Drawing.Graphics.FromImage(bmp);
        g.Clear(System.Drawing.Color.FromArgb(17, 24, 39));
        using var font = new System.Drawing.Font("Segoe UI", 7f, System.Drawing.FontStyle.Bold);
        g.DrawString("C", font,
            new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(99, 102, 241)),
            1f, 1f);
        return Icon.FromHandle(bmp.GetHicon());
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer?.Dispose();
            _client?.Dispose();
            _tray.Dispose();
            _form.Dispose();
        }
        base.Dispose(disposing);
    }
}
```

- [ ] **Step 2: Replace Program.cs**

```csharp
using Microsoft.Extensions.Configuration;

namespace ClaudeStatus;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "ClaudeStatusWidget_SingleInstance", out bool isNew);
        if (!isNew) return;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogError(e.ExceptionObject as Exception
                     ?? new Exception(e.ExceptionObject?.ToString()));

        ApplicationConfiguration.Initialize();

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        var settings = config.GetSection("Claude").Get<ClaudeSettings>() ?? new ClaudeSettings();
        Application.Run(new WidgetApplicationContext(settings));
    }

    static void LogError(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ClaudeStatus");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n");
        }
        catch { /* logging must not throw */ }
    }
}
```

- [ ] **Step 3: Build**

```powershell
dotnet build ClaudeStatus.csproj
```

Expected: `Build succeeded` 0 errors.

- [ ] **Step 4: Run all tests**

```powershell
dotnet test ClaudeStatus.Tests/ClaudeStatus.Tests.csproj
```

Expected: all tests pass.

- [ ] **Step 5: Commit**

```powershell
git add WidgetApplicationContext.cs Program.cs
git commit -m "feat: add WidgetApplicationContext and update Program.cs with single-instance guard"
```

---

## Task 7: Cleanup + Smoke Test

**Files:**
- Delete: `Form1.cs`, `Form1.Designer.cs`, `Form1.resx`

- [ ] **Step 1: Delete Form1 files**

```powershell
Remove-Item Form1.cs, Form1.Designer.cs, Form1.resx
```

- [ ] **Step 2: Build to confirm nothing references Form1**

```powershell
dotnet build ClaudeStatus.csproj
```

Expected: `Build succeeded` 0 errors.

- [ ] **Step 3: Add your session key to appsettings.json**

Open `appsettings.json` and set `SessionKey` to your `sk-ant-sid01-...` value from Claude.ai (DevTools → Application → Cookies → `sessionKey`).

- [ ] **Step 4: Run the app**

```powershell
dotnet run --project ClaudeStatus.csproj
```

Expected:
- A small dark widget appears in the taskbar near the clock
- After a few seconds the bars fill with real percentages in indigo/amber/red
- Hovering the widget shows reset countdowns in a tooltip
- Right-clicking the system tray icon shows Refresh Now / Open appsettings.json / Exit

- [ ] **Step 5: Verify error states**

Temporarily set `SessionKey` to `sk-ant-invalid` in `appsettings.json`, restart, verify widget shows `⚠ Auth error` in red.

Restore the real session key.

- [ ] **Step 6: Final commit**

```powershell
git add -A
git commit -m "feat: complete Claude Status Widget — taskbar usage bars with real-time polling"
```

---

## Troubleshooting

**403 from Cloudflare:** `HttpClient` may be fingerprinted by Cloudflare. If the widget shows `⚠ offline` immediately and logs show 403, the fallback is to shell out to `curl.exe`: replace `_http.SendAsync(...)` in `ClaudeApiClient.SendAsync` with a `Process.Start("curl", ...)` invocation matching the reference project's approach.

**Widget invisible:** Taskbar may be auto-hiding. Call `PositionOnTaskbar()` again after `Show()` in `WidgetApplicationContext` constructor, or subscribe to `SystemEvents.WorkAreaChanged`.

**Wrong position (taskbar not at bottom):** `WidgetForm.PositionOnTaskbar()` assumes a bottom taskbar. For other positions, compare `WorkingArea` offsets to determine taskbar edge and adjust `x`/`y` accordingly.
