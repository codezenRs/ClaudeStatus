using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

using Font = System.Drawing.Font;

namespace ClaudeStatus;

internal sealed class WidgetForm : Form
{
    internal enum WidgetState { Loading, Normal, AuthError, Offline, NotConfigured }

    UsageData?        _data;
    WidgetState       _state = WidgetState.Loading;
    readonly bool     _showSonnet;
    readonly ToolTip  _tooltip = new();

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
        var screen   = Screen.PrimaryScreen!;
        int taskbarH = screen.Bounds.Height - screen.WorkingArea.Height;
        int w        = _showSonnet ? 170 : 155;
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
        var bars   = GetBars();
        float rowH = (ClientSize.Height - 10f) / bars.Length;
        float y    = 5f;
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
        var list = new List<(string, UsagePeriod)>
        {
            ("5h",  _data!.FiveHour),
            ("7d",  _data.SevenDay)
        };
        if (_showSonnet) list.Add(("son", _data.SevenDaySonnet));
        return [.. list];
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
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _tooltip.Dispose();
        }
        base.Dispose(disposing);
    }
}
