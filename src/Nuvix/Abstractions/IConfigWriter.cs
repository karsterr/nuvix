using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Abstractions;

public interface IConfigWriter
{
    Task ApplyModeAsync(OptimusMode mode, GpuDeviceInfo dGpu, GpuDeviceInfo iGpu, CancellationToken ct = default);
    Task RevertAllConfigsAsync(CancellationToken ct = default);
}
