using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Infrastructure.SysFs;

public sealed class SysFsPowerManager : IPowerManager
{
    private readonly ISysFsReader _sysFsReader;

    public SysFsPowerManager(ISysFsReader sysFsReader)
    {
        _sysFsReader = sysFsReader;
    }

    public PowerSupplyInfo GetPowerStatus()
    {
        var powerSupplyDir = "/class/power_supply";
        var supplyDirs = _sysFsReader.EnumerateDirectories(powerSupplyDir);

        bool isAcConnected = false;
        int? batteryLevel = null;
        string batteryStatus = "Unknown";

        foreach (var dir in supplyDirs)
        {
            var typePath = Path.Combine(dir, "type");
            if (!_sysFsReader.Exists(typePath)) continue;

            var type = _sysFsReader.ReadAllText(typePath).Trim();

            if (type.Equals("Mains", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("AC", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("ADP", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("ACAD", StringComparison.OrdinalIgnoreCase))
            {
                var onlinePath = Path.Combine(dir, "online");
                if (_sysFsReader.Exists(onlinePath))
                {
                    var onlineVal = _sysFsReader.ReadAllText(onlinePath).Trim();
                    if (onlineVal == "1")
                    {
                        isAcConnected = true;
                    }
                }
            }
            else if (type.Equals("Battery", StringComparison.OrdinalIgnoreCase))
            {
                var capacityPath = Path.Combine(dir, "capacity");
                if (_sysFsReader.Exists(capacityPath) && int.TryParse(_sysFsReader.ReadAllText(capacityPath).Trim(), out var cap))
                {
                    batteryLevel = cap;
                }

                var statusPath = Path.Combine(dir, "status");
                if (_sysFsReader.Exists(statusPath))
                {
                    batteryStatus = _sysFsReader.ReadAllText(statusPath).Trim();
                }
            }
        }

        return new PowerSupplyInfo
        {
            IsAcConnected = isAcConnected,
            BatteryLevel = batteryLevel,
            Status = batteryStatus
        };
    }

    public GpuPowerState GetGpuPowerState(GpuDeviceInfo gpu)
    {
        var pciDir = Path.Combine("/bus/pci/devices", gpu.PciPath);
        var statusFile = Path.Combine(pciDir, "power", "runtime_status");

        if (!_sysFsReader.Exists(statusFile))
            return GpuPowerState.Unknown;

        var status = _sysFsReader.ReadAllText(statusFile).ToLowerInvariant();

        return status switch
        {
            "active" => GpuPowerState.Active,
            "suspended" => GpuPowerState.Suspended,
            "d3cold" or "d3hot" => GpuPowerState.RuntimeD3,
            "off" or "unsupported" => GpuPowerState.Off,
            _ => GpuPowerState.Unknown
        };
    }
}
