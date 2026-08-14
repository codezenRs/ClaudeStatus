using Microsoft.Win32;

namespace ClaudeStatus;

internal sealed class WidgetApplicationContext : ApplicationContext
{
    readonly ClaudeSettings       _settings;
    readonly ClaudeApiClient?     _client;
    readonly WidgetForm           _form;
    readonly NotifyIcon           _tray;
    readonly System.Timers.Timer? _timer;
    string? _orgId;
    bool    _isPolling;

    internal WidgetApplicationContext(ClaudeSettings settings)
    {
        _settings = settings;
        _form     = new WidgetForm(settings);
        _form.Click += async (_, _) => await PollAsync(showLoading: true);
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
        _timer.Elapsed += async (_, _) =>
        {
            try { await PollAsync(); }
            catch { /* PollAsync handles all errors internally */ }
        };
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
        catch (OperationCanceledException) { throw; }
        catch
        {
            _form.SetState(WidgetForm.WidgetState.Offline);
        }
    }

    async Task PollAsync(bool showLoading = false)
    {
        if (_orgId == null || _isPolling) return;
        _isPolling = true;
        if (showLoading) _form.SetState(WidgetForm.WidgetState.Loading);
        try
        {
            var data = await _client!.FetchUsageAsync(_orgId!);
            _form.SetState(WidgetForm.WidgetState.Normal, data);
        }
        catch (UnauthorizedAccessException)
        {
            _form.SetState(WidgetForm.WidgetState.AuthError);
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            _form.SetState(WidgetForm.WidgetState.Offline);
        }
        finally
        {
            _isPolling = false;
        }
    }

    NotifyIcon BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Refresh Now", null, async (_, _) => await PollAsync(showLoading: true));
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
        using var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(99, 102, 241));
        g.DrawString("C", font, brush, 1f, 1f);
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
