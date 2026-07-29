namespace EnvyTui.Domain.Models;

public sealed record PowerSupplyInfo
{
    public bool IsAcConnected { get; init; }
    public int? BatteryLevel { get; init; }
    public string Status { get; init; } = "Unknown";
}
