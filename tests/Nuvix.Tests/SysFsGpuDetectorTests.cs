using Nuvix.Domain.Enums;
using Nuvix.Infrastructure.SysFs;
using Xunit;

namespace Nuvix.Tests;

public sealed class SysFsGpuDetectorTests
{
    [Fact]
    public void GetDetectedGpus_ParsesOptimusDualGpuSetupAndIgnoresNonGpuDevices()
    {
        using var ws = new TempWorkspace();

        // Non-GPU PCI device (network controller 0x020000) must be ignored.
        ws.CreateMockPciDevice("0000:02:00.0", "0x020000", "0x8086", "0x2725", driverName: "iwlwifi");

        // NVIDIA discrete GPU in D3cold runtime power state.
        ws.CreateMockPciDevice(
            "0000:01:00.0",
            "0x030200",
            "0x10de",
            "0x2520",
            driverName: "nvidia",
            powerState: "D3cold",
            runtimeStatus: "suspended");

        // AMD integrated GPU active.
        ws.CreateMockPciDevice(
            "0000:06:00.0",
            "0x030000",
            "0x1002",
            "0x1638",
            driverName: "amdgpu",
            powerState: "D0",
            runtimeStatus: "active");

        var reader = new SysFsReader(ws.Options);
        var detector = new SysFsGpuDetector(reader);

        var gpus = detector.GetDetectedGpus();
        Assert.Equal(2, gpus.Count);

        var dGpu = detector.GetPrimaryDiscreteGpu();
        var iGpu = detector.GetPrimaryIntegratedGpu();

        Assert.NotNull(dGpu);
        Assert.Equal(GpuVendor.Nvidia, dGpu.Vendor);
        Assert.Equal("0x10de", dGpu.VendorId);
        Assert.Equal("0x2520", dGpu.DeviceId);
        Assert.Equal("0000:01:00.0", dGpu.PciPath);
        Assert.Equal("nvidia", dGpu.Driver);
        Assert.Equal(GpuPowerState.RuntimeD3, dGpu.PowerState);
        Assert.True(dGpu.IsDiscrete);

        Assert.NotNull(iGpu);
        Assert.Equal(GpuVendor.Amd, iGpu.Vendor);
        Assert.Equal("0x1002", iGpu.VendorId);
        Assert.Equal("0x1638", iGpu.DeviceId);
        Assert.Equal("0000:06:00.0", iGpu.PciPath);
        Assert.Equal("amdgpu", iGpu.Driver);
        Assert.Equal(GpuPowerState.Active, iGpu.PowerState);
        Assert.False(iGpu.IsDiscrete);
    }

    [Fact]
    public void GetDetectedGpus_HandlesUnboundDriverGracefully()
    {
        using var ws = new TempWorkspace();
        ws.CreateMockPciDevice("0000:01:00.0", "0x030200", "0x10de", "0x2520", driverName: null, powerState: "D3cold");

        var detector = new SysFsGpuDetector(new SysFsReader(ws.Options));
        var dGpu = detector.GetPrimaryDiscreteGpu();

        Assert.NotNull(dGpu);
        Assert.Null(dGpu.Driver);
        Assert.Equal(GpuPowerState.RuntimeD3, dGpu.PowerState);
    }
}
