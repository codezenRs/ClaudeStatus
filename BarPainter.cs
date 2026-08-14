using System.Drawing;

namespace ClaudeStatus;

public static class BarPainter
{
    public static readonly Color Indigo = Color.FromArgb(99,  102, 241);
    public static readonly Color Amber  = Color.FromArgb(245, 158, 11);
    public static readonly Color Red    = Color.FromArgb(239, 68,  68);

    static readonly Color TrackColor = Color.FromArgb(55,  65,  81);
    static readonly Color LabelColor = Color.FromArgb(156, 163, 175);

    public static Color GetBarColor(double utilization) => utilization switch
    {
        >= 90 => Red,
        >= 75 => Amber,
        _     => Indigo
    };

    public static string FormatCountdown(DateTime? resetsAt)
    {
        if (resetsAt == null) return "—";
        var remaining = resetsAt.Value.ToUniversalTime() - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero) return "resetting";
        if (remaining.TotalMinutes < 60) return $"{(int)remaining.TotalMinutes}m";
        return $"{(int)remaining.TotalHours}h {remaining.Minutes}m";
    }

    // Same as FormatCountdown but without the space, for use as a compact bar-row label.
    public static string FormatCountdownCompact(DateTime? resetsAt)
    {
        if (resetsAt == null) return "—";
        var remaining = resetsAt.Value.ToUniversalTime() - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero) return "now";
        if (remaining.TotalDays >= 1) return $"{(int)remaining.TotalDays}d{remaining.Hours}h";
        if (remaining.TotalMinutes < 60) return $"{(int)remaining.TotalMinutes}m";
        return $"{(int)remaining.TotalHours}h{remaining.Minutes}m";
    }

    // Draws one bar row: [label]  [====track====]  [pct%]
    public static void DrawBarRow(Graphics g, RectangleF area, string label, double utilization)
    {
        const float labelWidth = 40f;
        const float pctWidth   = 34f;
        const float innerGap   = 4f;
        const float barHeight  = 4f;

        float trackX = area.Left + labelWidth + innerGap;
        float trackW = area.Width - labelWidth - pctWidth - innerGap * 2f;
        float barY   = area.Top + (area.Height - barHeight) / 2f;

        using var font       = new Font("Segoe UI", 7.5f);
        using var labelBrush = new SolidBrush(LabelColor);
        using var trackBrush = new SolidBrush(TrackColor);
        var barColor         = GetBarColor(utilization);
        using var barBrush   = new SolidBrush(barColor);

        var lSize = g.MeasureString(label, font);
        g.DrawString(label, font, labelBrush,
            area.Left, area.Top + (area.Height - lSize.Height) / 2f);

        g.FillRectangle(trackBrush, trackX, barY, trackW, barHeight);

        float fillW = Math.Clamp((float)(utilization / 100.0) * trackW, 0f, trackW);
        if (fillW > 0)
            g.FillRectangle(barBrush, trackX, barY, fillW, barHeight);

        string pctText = $"{(int)Math.Clamp(utilization, 0, 100)}%";
        var pSize = g.MeasureString(pctText, font);
        g.DrawString(pctText, font, barBrush,
            trackX + trackW + innerGap, area.Top + (area.Height - pSize.Height) / 2f);
    }
}
