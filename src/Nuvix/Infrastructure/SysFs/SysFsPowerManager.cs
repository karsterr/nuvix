using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Infrastructure.SysFs;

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
        var supplyDirs = _sysFsReader
            .EnumerateDirectories(powerSupplyDir)
            .OrderBy(d => d, StringComparer.Ordinal);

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
                    var statusText = _sysFsReader.ReadAllText(statusPath).Trim();
                    if (!string.IsNullOrEmpty(statusText))
                    {
                        batteryStatus = statusText;
                    }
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
        return SysFsPowerStateParser.ReadPowerState(_sysFsReader, pciDir);
    }
}
