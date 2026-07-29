using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Abstractions;

public interface IOptimusEngine
{
    OptimusMode GetCurrentMode();
    Task<bool> SetModeAsync(OptimusMode targetMode, bool noReboot = false, CancellationToken ct = default);
    IReadOnlyList<GpuDeviceInfo> GetGpus();
    PowerSupplyInfo GetPowerStatus();
}
