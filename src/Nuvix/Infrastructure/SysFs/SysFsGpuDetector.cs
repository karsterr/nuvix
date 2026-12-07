using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Infrastructure.SysFs;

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

        var deviceDirs = _sysFsReader
            .EnumerateDirectories(pciDevicesDir)
            .OrderBy(d => d, StringComparer.Ordinal);

        foreach (var dirPath in deviceDirs)
        {
            var cleanDirPath = dirPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var pciSlot = Path.GetFileName(cleanDirPath);
            var classFile = Path.Combine(cleanDirPath, "class");

            if (!_sysFsReader.Exists(classFile))
                continue;

            var classRaw = _sysFsReader.ReadAllText(classFile).ToLowerInvariant();

            // Check if PCI class is a display/graphics controller (base class 0x03).
            if (!IsGraphicsPciClass(classRaw))
                continue;

            var vendorRaw = _sysFsReader.ReadAllText(Path.Combine(cleanDirPath, "vendor")).ToLowerInvariant();
            var deviceRaw = _sysFsReader.ReadAllText(Path.Combine(cleanDirPath, "device")).ToLowerInvariant();

            var vendorId = FormatHex(vendorRaw);
            var deviceId = FormatHex(deviceRaw);
            var pciClass = FormatHex(classRaw);

            var vendor = DetermineVendor(vendorId);

            // Resolve active kernel driver symlink if bound.
            var driverPath = _sysFsReader.ReadSymlinkTarget(Path.Combine(cleanDirPath, "driver"));
            var driverName = string.IsNullOrEmpty(driverPath)
                ? null
                : Path.GetFileName(driverPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            // Read ACPI power_state and runtime PM status.
            var powerState = SysFsPowerStateParser.ReadPowerState(_sysFsReader, cleanDirPath);

            // Identify discrete GPU (NVIDIA or 3D controller class 0x030200).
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

        // Fallback for dual-GPU setups where neither GPU was flagged as discrete.
        if (gpus.Count > 1 && !gpus.Any(g => g.IsDiscrete))
        {
            var lastGpu = gpus[^1];
            gpus[^1] = lastGpu with { IsDiscrete = true };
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
        return clean.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? clean : $"0x{clean}";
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
}
