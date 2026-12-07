using Nuvix.Domain.Models;

namespace Nuvix.Abstractions;

public interface IGpuDetector
{
    IReadOnlyList<GpuDeviceInfo> GetDetectedGpus();
    GpuDeviceInfo? GetPrimaryDiscreteGpu();
    GpuDeviceInfo? GetPrimaryIntegratedGpu();
}
