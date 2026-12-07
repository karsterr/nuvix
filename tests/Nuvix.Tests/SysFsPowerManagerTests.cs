using Nuvix.Domain.Enums;
using Nuvix.Infrastructure.SysFs;
using Xunit;

namespace Nuvix.Tests;

public sealed class SysFsPowerManagerTests
{
    [Fact]
    public void GetPowerStatus_ReadsAcOnlineAndBatteryDetails()
    {
        using var ws = new TempWorkspace();
        ws.CreateMockPowerSupply("ACAD", "Mains", online: "1");
        ws.CreateMockPowerSupply("BAT0", "Battery", capacity: "82", status: "Charging");

        var powerManager = new SysFsPowerManager(new SysFsReader(ws.Options));
        var info = powerManager.GetPowerStatus();

        Assert.True(info.IsAcConnected);
        Assert.Equal(82, info.BatteryLevel);
        Assert.Equal("Charging", info.Status);
    }

    [Fact]
    public void GetPowerStatus_ReportsBatteryDischargingWhenAcOffline()
    {
        using var ws = new TempWorkspace();
        ws.CreateMockPowerSupply("AC0", "Mains", online: "0");
        ws.CreateMockPowerSupply("BAT0", "Battery", capacity: "47", status: "Discharging");

        var powerManager = new SysFsPowerManager(new SysFsReader(ws.Options));
        var info = powerManager.GetPowerStatus();

        Assert.False(info.IsAcConnected);
        Assert.Equal(47, info.BatteryLevel);
        Assert.Equal("Discharging", info.Status);
    }

    [Theory]
    [InlineData("D3cold", "suspended", GpuPowerState.RuntimeD3)]
    [InlineData("D3hot", "suspended", GpuPowerState.RuntimeD3)]
    [InlineData("D0", "active", GpuPowerState.Active)]
    [InlineData("D0", "unsupported", GpuPowerState.Active)]
    [InlineData(null, "suspended", GpuPowerState.Suspended)]
    [InlineData(null, "suspending", GpuPowerState.Suspended)]
    [InlineData(null, "resuming", GpuPowerState.Active)]
    [InlineData(null, "unsupported", GpuPowerState.Unknown)]
    [InlineData("off", null, GpuPowerState.Off)]
    [InlineData(null, null, GpuPowerState.Unknown)]
    public void GetGpuPowerState_ParsesPowerStateAndRuntimeStatusAccurately(
        string? powerState,
        string? runtimeStatus,
        GpuPowerState expected)
    {
        using var ws = new TempWorkspace();
        const string slot = "0000:01:00.0";
        ws.CreateMockPciDevice(slot, "0x030200", "0x10de", "0x2520", powerState: powerState, runtimeStatus: runtimeStatus);

        var powerManager = new SysFsPowerManager(new SysFsReader(ws.Options));
        var state = powerManager.GetGpuPowerState(TempWorkspace.SampleNvidiaGpu(slot));

        Assert.Equal(expected, state);
    }
}
