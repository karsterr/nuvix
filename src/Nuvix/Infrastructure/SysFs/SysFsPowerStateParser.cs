using Nuvix.Abstractions;
using Nuvix.Domain.Enums;

namespace Nuvix.Infrastructure.SysFs;

internal static class SysFsPowerStateParser
{
    public static GpuPowerState ReadPowerState(ISysFsReader sysFsReader, string pciDeviceDir)
    {
        var powerStateFile = Path.Combine(pciDeviceDir, "power_state");
        var powerStateRaw = sysFsReader.Exists(powerStateFile)
            ? sysFsReader.ReadAllText(powerStateFile).Trim().ToLowerInvariant()
            : string.Empty;

        // ACPI/PCI device power state file reports D0, D1, D2, D3hot, D3cold, unknown.
        if (powerStateRaw is "d3cold" or "d3hot" or "d3")
        {
            return GpuPowerState.RuntimeD3;
        }

        if (powerStateRaw == "off")
        {
            return GpuPowerState.Off;
        }

        // Linux runtime PM status reports active, suspended, suspending, resuming, unsupported.
        var runtimeStatusFile = Path.Combine(pciDeviceDir, "power", "runtime_status");
        var runtimeStatusRaw = sysFsReader.Exists(runtimeStatusFile)
            ? sysFsReader.ReadAllText(runtimeStatusFile).Trim().ToLowerInvariant()
            : string.Empty;

        return runtimeStatusRaw switch
        {
            "active" or "resuming" => GpuPowerState.Active,
            "suspended" or "suspending" => GpuPowerState.Suspended,
            "unsupported" => powerStateRaw == "d0" ? GpuPowerState.Active : GpuPowerState.Unknown,
            "" => powerStateRaw switch
            {
                "d0" => GpuPowerState.Active,
                "d1" or "d2" => GpuPowerState.Suspended,
                _ => GpuPowerState.Unknown
            },
            _ => GpuPowerState.Unknown
        };
    }
}
