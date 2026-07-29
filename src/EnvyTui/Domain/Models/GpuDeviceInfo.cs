using EnvyTui.Domain.Enums;

namespace EnvyTui.Domain.Models;

public sealed record GpuDeviceInfo
{
    public required string VendorId { get; init; }
    public required string DeviceId { get; init; }
    public required GpuVendor Vendor { get; init; }
    public required string PciPath { get; init; }
    public string? Driver { get; init; }
    public GpuPowerState PowerState { get; init; } = GpuPowerState.Unknown;
    public required string PciClass { get; init; }
    public bool IsDiscrete { get; init; }

    public string FormattedPciId => $"{VendorId}:{DeviceId}";

    public string DisplayName => Vendor switch
    {
        GpuVendor.Nvidia => $"NVIDIA GPU ({FormattedPciId})",
        GpuVendor.Amd => $"AMD Graphics ({FormattedPciId})",
        GpuVendor.Intel => $"Intel Graphics ({FormattedPciId})",
        _ => $"Unknown GPU ({FormattedPciId})"
    };
}
