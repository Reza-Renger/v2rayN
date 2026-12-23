namespace ServiceLib.Models.Configs;

public class FailoverItem
{
    public bool Enabled { get; set; }
    public int IntervalSeconds { get; set; } = 30;
    public int FailureThreshold { get; set; } = 3;
    public int CooldownSeconds { get; set; } = 60;
}
