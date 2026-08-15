# ClaudeStatus

A borderless Windows Forms widget that sits in the empty taskbar space on the left side, near the weather widget, and shows your [Claude.ai](https://claude.ai) usage limits as live progress bars — 5-hour session, 7-day, and 7-day Sonnet.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4) ![Windows Forms](https://img.shields.io/badge/UI-Windows%20Forms-0078D6)

![ClaudeStatus screenshot](Screenshot.png)

## Quick start (download & run)

1. Download the latest release zip from the [Releases](../../releases) page and extract it to a folder of your choice.
2. Log into [claude.ai](https://claude.ai) in your browser, open DevTools → Application/Storage → Cookies, and copy the value of the `sessionKey` cookie (starts with `sk-ant-sid...`).
3. Open `appsettings.json` in the extracted folder and paste it into `Claude.SessionKey`.
4. Run `ClaudeStatus.exe`. The widget docks itself into the taskbar on the left side, near the weather widget — click it any time to force a refresh, or right-click the tray icon for Refresh Now / Open appsettings.json / Exit.
5. *(Optional)* Launch it automatically at sign-in: press `Win+R`, run `shell:startup`, then create a shortcut to `ClaudeStatus.exe` inside the folder that opens.

The release binary is self-contained — it bundles the .NET runtime, so no separate .NET install is required. No install, no admin rights — just extract and run. Building from source instead? See [Getting started](#getting-started) below.

## Features

- Stacked usage bars for 5h / 7d / 7d-Sonnet limits, color-coded by utilization
- Live countdown labels showing time until each limit resets
- Auto-refreshes on a configurable interval; click the widget to refresh on demand
- Always-on-top, click-through-friendly placement over the taskbar, repositions itself on display changes
- Tray icon with Refresh Now / Open appsettings.json / Exit
- Single-instance guard (won't launch a second copy)
- Falls back to `curl.exe` for API requests to avoid Cloudflare TLS fingerprint blocking of `.NET`'s HTTP stack

## Requirements

- Windows 10+ with `curl.exe` available on `PATH` (bundled by default since Windows 10 1803)
- A Claude.ai account and its session cookie value
- .NET 10 SDK — only needed if you're building from source; the release binary is self-contained and needs no separate .NET install

## Getting started

1. Clone the repo and open `ClaudeStatus.slnx` (or build from the CLI):
   ```
   dotnet build
   ```
2. Get your Claude.ai session key: log into [claude.ai](https://claude.ai) in a browser, open DevTools → Application/Storage → Cookies, and copy the value of the `sessionKey` cookie (starts with `sk-ant-sid...`).
3. Edit `appsettings.json` and paste it into `Claude.SessionKey`:
   ```json
   {
     "Claude": {
       "SessionKey": "sk-ant-sid01-...",
       "OrgId": "",
       "RefreshIntervalSeconds": 60,
       "ShowSonnetBar": true,
       "LeftOffsetPx": 200
     }
   }
   ```
   Leave `OrgId` blank to have it auto-resolved on first launch.
4. Run the app:
   ```
   dotnet run
   ```
   The widget appears embedded in the taskbar. Right-click the tray icon for options, or click the widget itself to force a refresh.

## Configuration

| Key | Type | Default | Description |
|---|---|---|---|
| `SessionKey` | string | *(empty)* | Claude.ai `sessionKey` cookie value. Required. |
| `OrgId` | string | *(empty)* | Organization UUID. Leave blank to auto-resolve via `/api/bootstrap`. |
| `RefreshIntervalSeconds` | int | `60` | Poll interval (clamped to a minimum of 30s). |
| `ShowSonnetBar` | bool | `true` | Whether to show the 7-day Sonnet usage bar. |
| `LeftOffsetPx` | int | `200` | Horizontal offset from the left edge of the taskbar where the widget is placed. |

## Project layout

| File | Responsibility |
|---|---|
| `Program.cs` | Entry point, single-instance mutex, unhandled-exception logging |
| `WidgetApplicationContext.cs` | Owns the form/tray/timer, drives the poll loop |
| `ClaudeApiClient.cs` | Talks to `claude.ai`'s API via `curl.exe`, resolves org ID, fetches usage |
| `UsageData.cs` | Records for deserializing the usage API response |
| `ClaudeSettings.cs` | POCO bound from `appsettings.json` |
| `WidgetForm.cs` | Borderless always-on-top form, taskbar positioning, state rendering |
| `BarPainter.cs` | GDI+ drawing helpers for bars, labels, and countdown formatting |
| `ClaudeStatus.Tests/` | Unit tests for `BarPainter` and `UsageData` |
| `docs/superpowers/` | Design spec and implementation plan |

## Testing

```
dotnet test
```

## Notes

- `appsettings.json` is tracked in git as a template with an empty `SessionKey`. **Do not commit your real session key** — once you fill it in, keep the change local (the repo's `.gitignore` calls this out).
- The app logs unhandled exceptions to `%AppData%\ClaudeStatus\error.log`.
