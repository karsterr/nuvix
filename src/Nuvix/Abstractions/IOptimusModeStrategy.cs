using Nuvix.Domain.Enums;

namespace Nuvix.Abstractions;

public interface IOptimusModeStrategy
{
    OptimusMode TargetMode { get; }
    Task ApplyAsync(CancellationToken ct = default);
    Task CleanupAsync(CancellationToken ct = default);
}
