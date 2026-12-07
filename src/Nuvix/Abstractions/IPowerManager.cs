using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Abstractions;

public interface IPowerManager
{
    PowerSupplyInfo GetPowerStatus();
    GpuPowerState GetGpuPowerState(GpuDeviceInfo gpu);
}
