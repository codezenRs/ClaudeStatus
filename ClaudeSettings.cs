namespace ClaudeStatus;

public class ClaudeSettings
{
    public string SessionKey            { get; set; } = "";
    public string OrgId                 { get; set; } = "";
    public int    RefreshIntervalSeconds { get; set; } = 60;
    public bool   ShowSonnetBar          { get; set; } = true;
    public int    LeftOffsetPx            { get; set; } = 200;
}
