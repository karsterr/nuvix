using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;

namespace EnvyTui.Infrastructure.Engine.Strategies;

public sealed class HybridModeStrategy : IOptimusModeStrategy
{
    private readonly IConfigWriter _configWriter;
    private readonly IGpuDetector _gpuDetector;

    public OptimusMode TargetMode => OptimusMode.Hybrid;

    public HybridModeStrategy(IConfigWriter configWriter, IGpuDetector gpuDetector)
    {
        _configWriter = configWriter;
        _gpuDetector = gpuDetector;
    }

    public async Task ApplyAsync(CancellationToken ct = default)
    {
        var dGpu = _gpuDetector.GetPrimaryDiscreteGpu() ?? throw new InvalidOperationException("Discrete GPU (NVIDIA) bulunamadı.");
        var iGpu = _gpuDetector.GetPrimaryIntegratedGpu() ?? throw new InvalidOperationException("Integrated GPU (AMD/Intel) bulunamadı.");

        await _configWriter.ApplyModeAsync(OptimusMode.Hybrid, dGpu, iGpu, ct).ConfigureAwait(false);
    }

    public async Task CleanupAsync(CancellationToken ct = default)
    {
        await _configWriter.RevertAllConfigsAsync(ct).ConfigureAwait(false);
    }
}
