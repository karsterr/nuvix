using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Infrastructure.Configuration;
using Nuvix.Infrastructure.Engine;
using Nuvix.Infrastructure.Engine.Strategies;
using Nuvix.Infrastructure.SysFs;
using Xunit;

namespace Nuvix.Tests;

public sealed class OptimusEngineTests
{
    private sealed class FakeRootValidator(bool isRoot) : IRootAccessValidator
    {
        public bool IsRunningAsRoot() => isRoot;

        public void EnsureRootAccess()
        {
            if (!isRoot)
            {
                throw new UnauthorizedAccessException("Root privileges required.");
            }
        }
    }

    private sealed class FakeRebooter(bool result = true) : ISystemRebooter
    {
        public int RebootCalls { get; private set; }

        public Task<bool> TryRebootAsync(CancellationToken ct = default)
        {
            RebootCalls++;
            return Task.FromResult(result);
        }
    }

    private static (OptimusEngine Engine, FakeRebooter Rebooter) CreateEngine(
        TempWorkspace ws,
        bool isRoot = true,
        bool rebootResult = true)
    {
        ws.CreateMockPciDevice("0000:01:00.0", "0x030200", "0x10de", "0x2520", driverName: "nvidia", powerState: "D3cold", runtimeStatus: "suspended");
        ws.CreateMockPciDevice("0000:06:00.0", "0x030000", "0x1002", "0x1638", driverName: "amdgpu", powerState: "D0", runtimeStatus: "active");

        var sysFsReader = new SysFsReader(ws.Options);
        var gpuDetector = new SysFsGpuDetector(sysFsReader);
        var powerManager = new SysFsPowerManager(sysFsReader);
        var atomicWriter = new AtomicFileWriter();
        var configWriter = new ConfigWriter(
            new ModprobeConfigWriter(atomicWriter, ws.Options),
            new UdevRulesWriter(atomicWriter, ws.Options),
            new XorgConfigWriter(atomicWriter, ws.Options));

        IOptimusModeStrategy[] strategies =
        [
            new OptimusModeStrategy(OptimusMode.Integrated, configWriter, gpuDetector),
            new OptimusModeStrategy(OptimusMode.Hybrid, configWriter, gpuDetector),
            new OptimusModeStrategy(OptimusMode.Nvidia, configWriter, gpuDetector)
        ];

        var rebooter = new FakeRebooter(rebootResult);
        var engine = new OptimusEngine(
            strategies,
            new FakeRootValidator(isRoot),
            sysFsReader,
            gpuDetector,
            powerManager,
            rebooter,
            ws.Options);

        return (engine, rebooter);
    }

    [Fact]
    public void GetCurrentMode_DefaultsToHybrid_WhenConfigFileDoesNotExist()
    {
        using var ws = new TempWorkspace();
        var (engine, _) = CreateEngine(ws);

        Assert.Equal(OptimusMode.Hybrid, engine.GetCurrentMode());
    }

    [Fact]
    public async Task SetModeAsync_DefaultNoReboot_WritesConfigsWithoutTriggeringReboot()
    {
        using var ws = new TempWorkspace();
        var (engine, rebooter) = CreateEngine(ws);

        var ok = await engine.SetModeAsync(OptimusMode.Integrated);

        Assert.True(ok);
        Assert.Equal(0, rebooter.RebootCalls);
        Assert.Equal(OptimusMode.Integrated, engine.GetCurrentMode());
        Assert.True(File.Exists(ws.Options.FullModprobePath));
        Assert.True(File.Exists(ws.Options.FullUdevPath));
        Assert.True(File.Exists(ws.Options.FullXorgPath));
    }

    [Fact]
    public async Task SetModeAsync_WithNoRebootFalse_TriggersGracefulRebootOnce()
    {
        using var ws = new TempWorkspace();
        var (engine, rebooter) = CreateEngine(ws);

        await engine.SetModeAsync(OptimusMode.Nvidia, noReboot: false);

        Assert.Equal(1, rebooter.RebootCalls);
        Assert.Equal(OptimusMode.Nvidia, engine.GetCurrentMode());
    }

    [Fact]
    public async Task SetModeAsync_ThrowsUnauthorizedAccessException_WhenNotRoot()
    {
        using var ws = new TempWorkspace();
        var (engine, rebooter) = CreateEngine(ws, isRoot: false);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => engine.SetModeAsync(OptimusMode.Integrated));
        Assert.Equal(0, rebooter.RebootCalls);
        Assert.False(File.Exists(ws.Options.FullModprobePath));
    }

    [Fact]
    public async Task SetModeAsync_ThrowsNotSupportedException_ForUnregisteredMode()
    {
        using var ws = new TempWorkspace();
        var (engine, _) = CreateEngine(ws);

        await Assert.ThrowsAsync<NotSupportedException>(() => engine.SetModeAsync(OptimusMode.Unknown));
    }

    [Fact]
    public async Task RebootAsync_DelegatesToSystemRebooter_WhenRoot()
    {
        using var ws = new TempWorkspace();
        var (engine, rebooter) = CreateEngine(ws, isRoot: true, rebootResult: true);

        var result = await engine.RebootAsync();

        Assert.True(result);
        Assert.Equal(1, rebooter.RebootCalls);
    }
}
