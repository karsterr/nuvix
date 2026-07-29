using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Abstractions;

public interface IPowerManager
{
    PowerSupplyInfo GetPowerStatus();
    GpuPowerState GetGpuPowerState(GpuDeviceInfo gpu);
}
