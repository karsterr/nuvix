using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Infrastructure.SysFs;

public sealed class SysFsGpuDetector : IGpuDetector
{
    private readonly ISysFsReader _sysFsReader;

    public SysFsGpuDetector(ISysFsReader sysFsReader)
    {
        _sysFsReader = sysFsReader;
    }

    public IReadOnlyList<GpuDeviceInfo> GetDetectedGpus()
    {
        var gpus = new List<GpuDeviceInfo>();
        var pciDevicesDir = "/bus/pci/devices";

        var deviceDirs = _sysFsReader.EnumerateDirectories(pciDevicesDir);

        foreach (var dirPath in deviceDirs)
        {
            var pciSlot = Path.GetFileName(dirPath);
            var classFile = Path.Combine(dirPath, "class");
            
            if (!_sysFsReader.Exists(classFile))
                continue;

            var classRaw = _sysFsReader.ReadAllText(classFile).ToLowerInvariant();
            
            // Check if PCI class is display/graphics controller (starts with 0x03 or 03)
            if (!IsGraphicsPciClass(classRaw))
                continue;

            var vendorRaw = _sysFsReader.ReadAllText(Path.Combine(dirPath, "vendor")).ToLowerInvariant();
            var deviceRaw = _sysFsReader.ReadAllText(Path.Combine(dirPath, "device")).ToLowerInvariant();

            var vendorId = FormatHex(vendorRaw);
            var deviceId = FormatHex(deviceRaw);
            var pciClass = FormatHex(classRaw);

            var vendor = DetermineVendor(vendorId);

            // Read driver symlink
            var driverPath = _sysFsReader.ReadSymlinkTarget(Path.Combine(dirPath, "driver"));
            var driverName = string.IsNullOrEmpty(driverPath) ? null : Path.GetFileName(driverPath);

            // Read power runtime_status
            var powerState = DeterminePowerState(dirPath);

            // Determine if discrete
            var isDiscrete = vendor == GpuVendor.Nvidia || pciClass == "0x030200";

            gpus.Add(new GpuDeviceInfo
            {
                VendorId = vendorId,
                DeviceId = deviceId,
                Vendor = vendor,
                PciPath = pciSlot,
                Driver = driverName,
                PowerState = powerState,
                PciClass = pciClass,
                IsDiscrete = isDiscrete
            });
        }

        // Post-processing for multi-GPU setup (e.g. AMD iGPU + AMD dGPU or Intel + Nvidia)
        if (gpus.Count > 1 && !gpus.Any(g => g.IsDiscrete))
        {
            // If no clear dGPU was marked, mark the last one or 3D controller as dGPU
            var lastGpu = gpus.Last();
            var updatedLastGpu = lastGpu with { IsDiscrete = true };
            gpus[gpus.Count - 1] = updatedLastGpu;
        }

        return gpus.AsReadOnly();
    }

    public GpuDeviceInfo? GetPrimaryDiscreteGpu()
    {
        var gpus = GetDetectedGpus();
        return gpus.FirstOrDefault(g => g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Nvidia);
    }

    public GpuDeviceInfo? GetPrimaryIntegratedGpu()
    {
        var gpus = GetDetectedGpus();
        return gpus.FirstOrDefault(g => !g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Amd || g.Vendor == GpuVendor.Intel);
    }

    private static bool IsGraphicsPciClass(string classRaw)
    {
        var clean = classRaw.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? classRaw[2..] : classRaw;
        return clean.StartsWith("03", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatHex(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "0x0000";
        var clean = raw.Trim().ToLowerInvariant();
        if (clean.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return clean;
        return $"0x{clean}";
    }

    private static GpuVendor DetermineVendor(string vendorId)
    {
        return vendorId switch
        {
            "0x10de" => GpuVendor.Nvidia,
            "0x1002" => GpuVendor.Amd,
            "0x8086" => GpuVendor.Intel,
            _ => GpuVendor.Unknown
        };
    }

    private GpuPowerState DeterminePowerState(string dirPath)
    {
        var statusFile = Path.Combine(dirPath, "power", "runtime_status");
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
