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

        return ParseExplicitModprobeMode(_sysFsReader.ReadAllText(modprobeFile)) ?? OptimusMode.Hybrid;
    }

    public OptimusMode? GetConfiguredMode()
    {
        var modprobeFile = _options.FullModprobePath;
        var udevFile = _options.FullUdevPath;
        var xorgFile = _options.FullXorgPath;

        if (!_sysFsReader.Exists(modprobeFile) ||
            !_sysFsReader.Exists(udevFile) ||
            !_sysFsReader.Exists(xorgFile))
        {
            return null;
        }

        var modprobeMode = ParseExplicitModprobeMode(_sysFsReader.ReadAllText(modprobeFile));
        if (!modprobeMode.HasValue)
        {
            return null;
        }

        var expectedHeader = $"# Mode: {modprobeMode.Value}";
        var udevContent = _sysFsReader.ReadAllText(udevFile);
        var xorgContent = _sysFsReader.ReadAllText(xorgFile);

        if (!udevContent.Contains(expectedHeader, StringComparison.OrdinalIgnoreCase) ||
            !xorgContent.Contains(expectedHeader, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return modprobeMode.Value;
    }

    public async Task<bool> SetModeAsync(OptimusMode targetMode, bool noReboot = true, CancellationToken ct = default)
    {
        // 1. Validate root privileges before modifying system files.
        _rootValidator.EnsureRootAccess();

        // 2. Resolve the mode strategy without reflection (NativeAOT-safe).
        var strategy = _strategies.FirstOrDefault(s => s.TargetMode == targetMode);
        if (strategy is null)
        {
            throw new NotSupportedException($"No strategy is registered for Optimus mode '{targetMode}'.");
        }

        // 3. Skip writing only when all managed config files already explicitly match targetMode.
        var configuredMode = GetConfiguredMode();
        if (configuredMode == targetMode)
        {
            return true;
        }

        // 4. Apply configuration files transactionally (modprobe, udev, Xorg).
        await strategy.ApplyAsync(ct).ConfigureAwait(false);

        // 5. Trigger graceful reboot only when explicitly requested.
        if (!noReboot)
        {
            await _rebooter.TryRebootAsync(ct).ConfigureAwait(false);
        }

        return true;
    }

    private static OptimusMode? ParseExplicitModprobeMode(string content)
    {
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

        return null;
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
