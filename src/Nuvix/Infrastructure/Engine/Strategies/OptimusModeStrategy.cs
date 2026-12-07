using Nuvix.Abstractions;
using Nuvix.Domain.Enums;

namespace Nuvix.Infrastructure.Engine.Strategies;

public sealed class OptimusModeStrategy : IOptimusModeStrategy
{
    private readonly IConfigWriter _configWriter;
    private readonly IGpuDetector _gpuDetector;

    public OptimusMode TargetMode { get; }

    public OptimusModeStrategy(OptimusMode targetMode, IConfigWriter configWriter, IGpuDetector gpuDetector)
    {
        TargetMode = targetMode;
        _configWriter = configWriter;
        _gpuDetector = gpuDetector;
    }

    public async Task ApplyAsync(CancellationToken ct = default)
    {
        var dGpu = _gpuDetector.GetPrimaryDiscreteGpu()
            ?? throw new InvalidOperationException("No discrete GPU (NVIDIA) was detected.");
        var iGpu = _gpuDetector.GetPrimaryIntegratedGpu()
            ?? throw new InvalidOperationException("No integrated GPU (AMD/Intel) was detected.");

        await _configWriter.ApplyModeAsync(TargetMode, dGpu, iGpu, ct).ConfigureAwait(false);
    }

    public async Task CleanupAsync(CancellationToken ct = default)
    {
        await _configWriter.RevertAllConfigsAsync(ct).ConfigureAwait(false);
    }
}
