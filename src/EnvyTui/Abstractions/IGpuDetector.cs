using EnvyTui.Domain.Models;

namespace EnvyTui.Abstractions;

public interface IGpuDetector
{
    IReadOnlyList<GpuDeviceInfo> GetDetectedGpus();
    GpuDeviceInfo? GetPrimaryDiscreteGpu();
    GpuDeviceInfo? GetPrimaryIntegratedGpu();
}
