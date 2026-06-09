using System.Drawing;
using ClaudeStatus;
using Xunit;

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
        var resetsAt = DateTime.UtcNow.AddHours(3).AddMinutes(26).AddSeconds(30); // buffer for test execution time
        Assert.Equal("3h 26m", BarPainter.FormatCountdown(resetsAt));
    }

    [Fact]
    public void FormatCountdown_WhenExactly60Min_ReturnsHoursAndMinutes()
    {
        var resetsAt = DateTime.UtcNow.AddHours(1).AddSeconds(10); // buffer for test execution time
        Assert.Equal("1h 0m", BarPainter.FormatCountdown(resetsAt));
    }

    [Fact]
    public void FormatCountdown_WhenLessThan60Min_ReturnsMinutesOnly()
    {
        var resetsAt = DateTime.UtcNow.AddMinutes(18).AddSeconds(30); // buffer for test execution time
        Assert.Equal("18m", BarPainter.FormatCountdown(resetsAt));
    }

    [Fact]
    public void FormatCountdown_WhenExpired_ReturnsResetting()
    {
        var resetsAt = DateTime.UtcNow.AddSeconds(-1);
        Assert.Equal("resetting", BarPainter.FormatCountdown(resetsAt));
    }
}
