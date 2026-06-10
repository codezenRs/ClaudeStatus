# Claude Status Widget — Design Spec

**Date:** 2026-06-09  
**Project:** ClaudeStatus (.NET 10, Windows Forms)  
**Reference:** [niccolo-sabato/claude-usage-widget](https://github.com/niccolo-sabato/claude-usage-widget)

---

## Overview

A Windows taskbar widget that displays Claude.ai usage limits in real-time. A borderless, always-on-top Form sits in the empty taskbar space near the system clock, showing stacked progress bars for each usage limit (5-hour session, 7-day, 7-day Sonnet).

---

## Architecture

### Components

| Component | Type | Responsibility |
|-----------|------|----------------|
| `Program` | Static class | Entry point, single-instance Mutex, `Application.Run` |
| `WidgetApplicationContext` | `ApplicationContext` | Owns all components, drives the poll loop |
| `ClaudeApiClient` | Class | HTTP calls to `claude.ai`, org discovery, usage fetch |
| `UsageData` | Record | Immutable snapshot of one API response |
| `WidgetForm` | `Form` | Borderless taskbar widget, GDI+ painting |
| `BarPainter` | Static helper | Color logic, bar/label/countdown rendering |
| `ClaudeSettings` | POCO | Config bound from `appsettings.json` |

### Dependency Graph

```
Program
  └─ WidgetApplicationContext
        ├─ ClaudeSettings (via IConfiguration)
        ├─ ClaudeApiClient (owns HttpClient)
        ├─ WidgetForm (display)
        │     └─ BarPainter (paint helper)
        └─ NotifyIcon (tray icon + right-click menu)
        └─ PeriodicTimer (poll loop)
```

### Data Flow

1. Startup → read `appsettings.json` → if `OrgId` blank, call `/api/organizations` to resolve it
2. `PeriodicTimer` fires every `RefreshIntervalSeconds` (default 60) → `ClaudeApiClient.FetchUsageAsync()`
3. Returns `UsageData` → `WidgetForm.UpdateData()` → `Invalidate()` → `OnPaint()`
4. On error → `WidgetForm` switches to error state (grayed bars + inline message)
5. Right-click `NotifyIcon` → Refresh Now · Open appsettings.json · Exit

---

## Configuration

**File:** `appsettings.json` (copied to output dir, `CopyToOutputDirectory = Always`)

```json
{
  "Claude": {
    "SessionKey": "sk-ant-sid01-...",
    "OrgId": "",
    "RefreshIntervalSeconds": 60,
    "ShowSonnetBar": true
  }
}
```

- `SessionKey` — Claude.ai browser session key (format `sk-ant-sid01-...`). Required.
- `OrgId` — Claude organization UUID. Optional; auto-resolved on startup if empty.
- `RefreshIntervalSeconds` — poll interval, minimum 30s enforced in code.
- `ShowSonnetBar` — whether to show the third 7-day Sonnet bar (Pro/Max users).

**NuGet packages required:**
- `Microsoft.Extensions.Configuration.Json`
- `Microsoft.Extensions.Configuration.Binder`

---

## API

**Base URL:** `https://claude.ai`

### Org Discovery (startup only, when OrgId is blank)

```
GET /api/organizations
Cookie: sessionKey={SessionKey}
anthropic-client-platform: web_claude_ai
User-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36
```

Response: JSON array of org objects. Pick the one whose `id` matches `lastActiveOrgId` from `/api/bootstrap`, or fall back to the first entry.

### Usage Fetch (every poll)

```
GET /api/organizations/{orgId}/usage
Cookie: sessionKey={SessionKey}; lastActiveOrg={OrgId}
anthropic-client-platform: web_claude_ai
User-Agent: <same as above>
```

**Response shape:**
```json
{
  "five_hour":        { "utilization": 62.0, "resets_at": "2026-06-09T15:00:00Z" },
  "seven_day":        { "utilization": 34.0, "resets_at": "2026-06-14T00:00:00Z" },
  "seven_day_sonnet": { "utilization": 18.0, "resets_at": "2026-06-14T00:00:00Z" }
}
```

**Note:** Uses `HttpClient` with browser-spoofed headers. If Cloudflare returns 403, the app logs the error and shows an offline state — no curl fallback in this version.

**HTTP error handling:**
- `401` / `403` → auth error state ("⚠ Auth — update appsettings.json")
- `≥ 400` other → generic error, retry on next poll
- Network exception → offline state, retain last known values

---

## WidgetForm

### Window Properties

```
FormBorderStyle = None
ShowInTaskbar   = false
TopMost         = true
StartPosition   = Manual
BackColor       = Color.FromArgb(17, 24, 39)   // #111827
```

No title bar, no resize handles. Mouse clicks on the widget do nothing (no interactive elements beyond right-clicking the `NotifyIcon`).

### Positioning

Taskbar is at the bottom by default. The widget sits at the right edge of the taskbar:

```
taskbarHeight = Screen.PrimaryScreen.Bounds.Height
              - Screen.PrimaryScreen.WorkingArea.Height

x = Screen.PrimaryScreen.WorkingArea.Right - widgetWidth - 8
y = Screen.PrimaryScreen.WorkingArea.Bottom
h = taskbarHeight
w = calculated from number of visible bars × barColumnWidth + padding
```

The widget re-calculates position on `SystemEvents.DisplaySettingsChanged` and `WorkAreaChanged`.

### Painting (OnPaint)

For each visible bar row, `BarPainter.DrawBar()` renders:
- **Label** (left-aligned): `5h`, `7d`, `son` — 11px Segoe UI, `Color.Gray`
- **Track** (rounded rect): `#374151`, height 5px
- **Fill** (rounded rect, color by threshold):
  - `< 75%` → Indigo `#6366f1`
  - `75–89%` → Amber `#f59e0b`
  - `≥ 90%` → Red `#ef4444`
- **Percentage** (right-aligned): `62%` — 10px, same color as fill
- **Reset countdown** (below bars, light gray): `resets in 3h 26m` or `resets in 18m`

Countdown format:
- `≥ 60 min` → `Xh Ym`
- `< 60 min` → `Xm`

### States

| State | Appearance |
|-------|-----------|
| Normal | Bars with live data |
| Loading (first fetch) | Dim bars, "Loading…" label |
| Auth error | Gray bars, `⚠ Auth` in red |
| Offline | Last values + `⚠ offline` dim overlay |
| Not configured | Solid amber bar, `⚠ Open appsettings.json` text |

### NotifyIcon Menu

Right-click tray icon shows:
- **Refresh Now** — triggers immediate fetch outside timer
- **Open appsettings.json** — `Process.Start("notepad.exe", appsettingsPath)`
- **Exit** — `Application.Exit()`

---

## Single Instance

`Mutex("ClaudeStatusWidget_SingleInstance")` acquired in `Program.Main`. If already owned, the second instance exits silently.

---

## Error Handling

- No unhandled exception dialogs. Top-level `Application.ThreadException` handler logs to `%APPDATA%\ClaudeStatus\error.log` and keeps running.
- Config errors (missing `SessionKey`) caught at startup, widget enters "not configured" state — no crash.
- API errors caught per-poll, never propagate to UI thread unhandled.

---

## Files to Create / Modify

| File | Action |
|------|--------|
| `Program.cs` | Replace with Mutex + ApplicationContext runner |
| `WidgetApplicationContext.cs` | New — owns timer, tray, client, form |
| `WidgetForm.cs` | New — replaces Form1, all layout in code |
| `BarPainter.cs` | New — static paint helper |
| `ClaudeApiClient.cs` | New — HttpClient wrapper |
| `UsageData.cs` | New — response record |
| `ClaudeSettings.cs` | New — config POCO |
| `appsettings.json` | New — config file |
| `ClaudeStatus.csproj` | Add NuGet packages + appsettings copy |
| `Form1.cs` / `Form1.Designer.cs` / `Form1.resx` | Delete (replaced by WidgetForm) |
