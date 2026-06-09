using System.Text.Json;
using ClaudeStatus;
using Xunit;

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
