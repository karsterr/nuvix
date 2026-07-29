namespace EnvyTui.Abstractions;

public interface IRootAccessValidator
{
    bool IsRunningAsRoot();
    void EnsureRootAccess();
}
