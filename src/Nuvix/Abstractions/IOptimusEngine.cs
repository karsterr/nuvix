using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Abstractions;

public interface IOptimusEngine
{
    OptimusMode GetCurrentMode();
    OptimusMode? GetConfiguredMode();
    Task<bool> SetModeAsync(OptimusMode targetMode, bool noReboot = true, CancellationToken ct = default);
    Task<bool> RebootAsync(CancellationToken ct = default);
    IReadOnlyList<GpuDeviceInfo> GetGpus();
    PowerSupplyInfo GetPowerStatus();
}
