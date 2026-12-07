using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Infrastructure.Engine;

public sealed class OptimusEngine : IOptimusEngine
{
    private readonly IEnumerable<IOptimusModeStrategy> _strategies;
    private readonly IRootAccessValidator _rootValidator;
    private readonly ISysFsReader _sysFsReader;
    private readonly IGpuDetector _gpuDetector;
    private readonly IPowerManager _powerManager;
    private readonly ISystemRebooter _rebooter;
    private readonly OptimusConfigPathOptions _options;

    public OptimusEngine(
        IEnumerable<IOptimusModeStrategy> strategies,
        IRootAccessValidator rootValidator,
        ISysFsReader sysFsReader,
        IGpuDetector gpuDetector,
        IPowerManager powerManager,
        ISystemRebooter rebooter,
        OptimusConfigPathOptions options)
    {
        _strategies = strategies;
        _rootValidator = rootValidator;
        _sysFsReader = sysFsReader;
        _gpuDetector = gpuDetector;
        _powerManager = powerManager;
        _rebooter = rebooter;
        _options = options;
    }

    public OptimusMode GetCurrentMode()
    {
        var modprobeFile = _options.FullModprobePath;

        if (!_sysFsReader.Exists(modprobeFile))
        {
            return OptimusMode.Hybrid; // Default fallback for Linux laptops without custom config
        }

        var content = _sysFsReader.ReadAllText(modprobeFile);

        if (content.Contains("blacklist nvidia", StringComparison.OrdinalIgnoreCase) ||
            content.Contains("# Mode: Integrated", StringComparison.OrdinalIgnoreCase))
        {
            return OptimusMode.Integrated;
        }

        if (content.Contains("NVreg_DynamicPowerManagement=0x00", StringComparison.OrdinalIgnoreCase) ||
            content.Contains("# Mode: Nvidia", StringComparison.OrdinalIgnoreCase))
        {
            return OptimusMode.Nvidia;
        }

        if (content.Contains("NVreg_DynamicPowerManagement=0x02", StringComparison.OrdinalIgnoreCase) ||
            content.Contains("# Mode: Hybrid", StringComparison.OrdinalIgnoreCase))
        {
            return OptimusMode.Hybrid;
        }

        return OptimusMode.Hybrid;
    }

    public async Task<bool> SetModeAsync(OptimusMode targetMode, bool noReboot = true, CancellationToken ct = default)
    {
        // 1. Validate root privileges before modifying system files.
        _rootValidator.EnsureRootAccess();

        var currentMode = GetCurrentMode();
        if (currentMode == targetMode)
        {
            return true;
        }

        // 2. Resolve the mode strategy without reflection (NativeAOT-safe).
        var strategy = _strategies.FirstOrDefault(s => s.TargetMode == targetMode);
        if (strategy is null)
        {
            throw new NotSupportedException($"No strategy is registered for Optimus mode '{targetMode}'.");
        }

        // 3. Apply configuration files atomically (modprobe, udev, Xorg).
        await strategy.ApplyAsync(ct).ConfigureAwait(false);

        // 4. Trigger graceful reboot only when explicitly requested.
        if (!noReboot)
        {
            await _rebooter.TryRebootAsync(ct).ConfigureAwait(false);
        }

        return true;
    }

    public Task<bool> RebootAsync(CancellationToken ct = default)
    {
        _rootValidator.EnsureRootAccess();
        return _rebooter.TryRebootAsync(ct);
    }

    public IReadOnlyList<GpuDeviceInfo> GetGpus()
    {
        return _gpuDetector.GetDetectedGpus();
    }

    public PowerSupplyInfo GetPowerStatus()
    {
        return _powerManager.GetPowerStatus();
    }
}
