using EnvyTui.Domain.Enums;

namespace EnvyTui.Abstractions;

public interface IOptimusModeStrategy
{
    OptimusMode TargetMode { get; }
    Task ApplyAsync(CancellationToken ct = default);
    Task CleanupAsync(CancellationToken ct = default);
}
