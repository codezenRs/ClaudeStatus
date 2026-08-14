using System.Text.Json.Serialization;

namespace ClaudeStatus;

public record UsagePeriod(
    [property: JsonPropertyName("utilization")] double    Utilization,
    [property: JsonPropertyName("resets_at")]   DateTime? ResetsAt
);

public record UsageData(
    [property: JsonPropertyName("five_hour")]        UsagePeriod? FiveHour,
    [property: JsonPropertyName("seven_day")]        UsagePeriod? SevenDay,
    [property: JsonPropertyName("seven_day_sonnet")] UsagePeriod? SevenDaySonnet
);
