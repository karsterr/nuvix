using System.Runtime.InteropServices;
using EnvyTui.Abstractions;

namespace EnvyTui.Infrastructure.Security;

public partial class LinuxRootAccessValidator : IRootAccessValidator
{
    [LibraryImport("libc", EntryPoint = "geteuid")]
    private static partial uint GetEuid();

    public bool IsRunningAsRoot()
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        try
        {
            return GetEuid() == 0;
        }
        catch
        {
            return false;
        }
    }

    public void EnsureRootAccess()
    {
        if (!IsRunningAsRoot())
        {
            throw new UnauthorizedAccessException("Bu işlem root (sudo) yetkisi gerektirmektedir. Lütfen komutu 'sudo' ile çalıştırın.");
        }
    }
}
