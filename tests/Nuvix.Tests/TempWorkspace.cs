using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Tests;

internal sealed class TempWorkspace : IDisposable
{
    public string RootDir { get; }
    public string SysFsRoot { get; }
    public string ModprobeDir { get; }
    public string UdevDir { get; }
    public string XorgDir { get; }
    public OptimusConfigPathOptions Options { get; }

    public TempWorkspace()
    {
        RootDir = Path.Combine(Path.GetTempPath(), $"nuvix-tests-{Guid.NewGuid():N}");
        SysFsRoot = Path.Combine(RootDir, "sys");
        ModprobeDir = Path.Combine(RootDir, "etc", "modprobe.d");
        UdevDir = Path.Combine(RootDir, "etc", "udev", "rules.d");
        XorgDir = Path.Combine(RootDir, "etc", "X11", "xorg.conf.d");

        Directory.CreateDirectory(SysFsRoot);
        Directory.CreateDirectory(ModprobeDir);
        Directory.CreateDirectory(UdevDir);
        Directory.CreateDirectory(XorgDir);

        Options = new OptimusConfigPathOptions
        {
            SysFsRootPath = SysFsRoot,
            ModprobeDir = ModprobeDir,
            UdevRulesDir = UdevDir,
            XorgConfDir = XorgDir
        };
    }

    public string CreateMockPciDevice(
        string pciSlot,
        string pciClass,
        string vendorId,
        string deviceId,
        string? driverName = null,
        string? powerState = null,
        string? runtimeStatus = null)
    {
        var devDir = Path.Combine(SysFsRoot, "bus", "pci", "devices", pciSlot);
        Directory.CreateDirectory(devDir);

        File.WriteAllText(Path.Combine(devDir, "class"), pciClass + "\n");
        File.WriteAllText(Path.Combine(devDir, "vendor"), vendorId + "\n");
        File.WriteAllText(Path.Combine(devDir, "device"), deviceId + "\n");

        if (!string.IsNullOrEmpty(driverName))
        {
            var driverTargetDir = Path.Combine(SysFsRoot, "bus", "pci", "drivers", driverName);
            Directory.CreateDirectory(driverTargetDir);
            Directory.CreateSymbolicLink(Path.Combine(devDir, "driver"), driverTargetDir);
        }

        if (powerState is not null)
        {
            File.WriteAllText(Path.Combine(devDir, "power_state"), powerState + "\n");
        }

        if (runtimeStatus is not null)
        {
            var powerDir = Path.Combine(devDir, "power");
            Directory.CreateDirectory(powerDir);
            File.WriteAllText(Path.Combine(powerDir, "runtime_status"), runtimeStatus + "\n");
        }

        return devDir;
    }

    public void CreateMockPowerSupply(string name, string type, string? online = null, string? capacity = null, string? status = null)
    {
        var supplyDir = Path.Combine(SysFsRoot, "class", "power_supply", name);
        Directory.CreateDirectory(supplyDir);

        File.WriteAllText(Path.Combine(supplyDir, "type"), type + "\n");
        if (online is not null) File.WriteAllText(Path.Combine(supplyDir, "online"), online + "\n");
        if (capacity is not null) File.WriteAllText(Path.Combine(supplyDir, "capacity"), capacity + "\n");
        if (status is not null) File.WriteAllText(Path.Combine(supplyDir, "status"), status + "\n");
    }

    public static GpuDeviceInfo SampleNvidiaGpu(string pciPath = "0000:01:00.0") => new()
    {
        VendorId = "0x10de",
        DeviceId = "0x2520",
        Vendor = GpuVendor.Nvidia,
        PciPath = pciPath,
        Driver = "nvidia",
        PowerState = GpuPowerState.RuntimeD3,
        PciClass = "0x030200",
        IsDiscrete = true
    };

    public static GpuDeviceInfo SampleAmdGpu(string pciPath = "0000:06:00.0") => new()
    {
        VendorId = "0x1002",
        DeviceId = "0x1638",
        Vendor = GpuVendor.Amd,
        PciPath = pciPath,
        Driver = "amdgpu",
        PowerState = GpuPowerState.Active,
        PciClass = "0x030000",
        IsDiscrete = false
    };

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(RootDir))
            {
                Directory.Delete(RootDir, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup errors on teardown.
        }
    }
}
