namespace Nuvix.Abstractions;

public interface ISystemRebooter
{
    Task<bool> TryRebootAsync(CancellationToken ct = default);
}
