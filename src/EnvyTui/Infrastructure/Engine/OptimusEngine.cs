using System.Runtime.InteropServices;
using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Infrastructure.Engine;

public partial class OptimusEngine : IOptimusEngine
{
    private readonly IEnumerable<IOptimusModeStrategy> _strategies;
    private readonly IRootAccessValidator _rootValidator;
    private readonly ISysFsReader _sysFsReader;
    private readonly IGpuDetector _gpuDetector;
    private readonly IPowerManager _powerManager;
    private readonly OptimusConfigPathOptions _options;

    [LibraryImport("libc", EntryPoint = "sync")]
    private static partial void SyncFileSystems();

    [LibraryImport("libc", EntryPoint = "reboot")]
    private static partial int RebootSystem(int magic);

    // Linux reboot magic constants
    private const int LINUX_REBOOT_CMD_RESTART = 0x01234567;

    public OptimusEngine(
        IEnumerable<IOptimusModeStrategy> strategies,
        IRootAccessValidator rootValidator,
        ISysFsReader sysFsReader,
        IGpuDetector gpuDetector,
        IPowerManager powerManager,
        OptimusConfigPathOptions options)
    {
        _strategies = strategies;
        _rootValidator = rootValidator;
        _sysFsReader = sysFsReader;
        _gpuDetector = gpuDetector;
        _powerManager = powerManager;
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

    public async Task<bool> SetModeAsync(OptimusMode targetMode, bool noReboot = false, CancellationToken ct = default)
    {
        // 1. Root Yetki Kontrolü
        _rootValidator.EnsureRootAccess();

        var currentMode = GetCurrentMode();
        if (currentMode == targetMode)
        {
            return true; // Zaten istenen modda
        }

        // 2. DI üzerinden Reflection kullanmaksızın uygun Stratejiyi bul
        var strategy = _strategies.FirstOrDefault(s => s.TargetMode == targetMode);
        if (strategy == null)
        {
            throw new NotSupportedException($"'{targetMode}' modu için uygun bir değişim stratejisi bulunamadı.");
        }

        // 3. Stratejiyi uygula (Modprobe, Udev, Xorg konfigürasyonları yazılır)
        await strategy.ApplyAsync(ct).ConfigureAwait(false);

        // 4. Yeniden başlatma gerekiyorsa tetikle
        if (!noReboot)
        {
            TriggerReboot();
        }

        return true;
    }

    public IReadOnlyList<GpuDeviceInfo> GetGpus()
    {
        return _gpuDetector.GetDetectedGpus();
    }

    public PowerSupplyInfo GetPowerStatus()
    {
        return _powerManager.GetPowerStatus();
    }

    private static void TriggerReboot()
    {
        if (OperatingSystem.IsLinux())
        {
            try
            {
                SyncFileSystems();
                RebootSystem(LINUX_REBOOT_CMD_RESTART);
            }
            catch
            {
                // Fallback: sysrq trigger if reboot syscall failed
                if (File.Exists("/proc/sysrq-trigger"))
                {
                    File.WriteAllText("/proc/sysrq-trigger", "b");
                }
            }
        }
    }
}
