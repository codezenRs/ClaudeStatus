using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

using Font = System.Drawing.Font;

namespace ClaudeStatus;

internal sealed class WidgetForm : Form
{
    internal enum WidgetState { Loading, Normal, AuthError, Offline, NotConfigured }

    [DllImport("user32.dll")] static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001, SWP_NOACTIVATE = 0x0010;

    UsageData?        _data;
    WidgetState       _state = WidgetState.Loading;
    readonly bool     _showSonnet;
    readonly int      _leftOffsetPx;
    readonly ToolTip  _tooltip    = new();
    readonly System.Windows.Forms.Timer _topmostTimer = new() { Interval = 500 };

    internal WidgetForm(ClaudeSettings settings)
    {
        _showSonnet   = settings.ShowSonnetBar;
        _leftOffsetPx = settings.LeftOffsetPx;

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
        _topmostTimer.Tick += (_, _) => SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        _topmostTimer.Start();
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
        var screen = Screen.PrimaryScreen;
        if (screen == null) return;
        int taskbarH = screen.Bounds.Height - screen.WorkingArea.Height;
        if (taskbarH <= 0) return;
        int w = _showSonnet ? 170 : 155;
        SetBounds(screen.WorkingArea.Left + _leftOffsetPx, screen.WorkingArea.Bottom, w, taskbarH);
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
        var bars   = GetBars();
        float rowH = (ClientSize.Height - 10f) / bars.Length;
        float y    = 5f;
        foreach (var (label, period) in bars)
        {
            string displayLabel = label is "5h" or "7d"
                ? BarPainter.FormatCountdownCompact(period.ResetsAt)
                : label;
            BarPainter.DrawBarRow(g,
                new RectangleF(8, y, ClientSize.Width - 16, rowH),
                displayLabel, period.Utilization);
            y += rowH;
        }
    }

    void DrawCenteredText(Graphics g, string text, Color color, int alpha = 255)
    {
        using var font  = new Font("Segoe UI", 7.5f);
        using var brush = new SolidBrush(Color.FromArgb(alpha, color));
        var sz = g.MeasureString(text, font);
        g.DrawString(text, font, brush,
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
        var candidates = new (string, UsagePeriod?)[]
        {
            ("5h",  _data!.FiveHour),
            ("7d",  _data.SevenDay),
            ("son", _showSonnet ? _data.SevenDaySonnet : null),
        };
        return [.. candidates
            .Where(b => b.Item2 != null)
            .Select(b => (b.Item1, b.Item2!))];
    }

    // WS_EX_TOOLWINDOW hides the window from Alt+Tab and the taskbar
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080;
            return cp;
        }
    }

    void OnDisplaySettingsChanged(object? sender, EventArgs e) => PositionOnTaskbar();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _topmostTimer.Dispose();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _tooltip.Dispose();
        }
        base.Dispose(disposing);
    }
}
