using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Abstractions;

public interface IConfigWriter
{
    Task ApplyModeAsync(OptimusMode mode, GpuDeviceInfo dGpu, GpuDeviceInfo iGpu, CancellationToken ct = default);
    Task RevertAllConfigsAsync(CancellationToken ct = default);
}
