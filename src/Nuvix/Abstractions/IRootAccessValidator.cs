namespace Nuvix.Abstractions;

public interface IRootAccessValidator
{
    bool IsRunningAsRoot();
    void EnsureRootAccess();
}
