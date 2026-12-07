using System.Runtime.InteropServices;
using Nuvix.Abstractions;

namespace Nuvix.Infrastructure.Security;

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
            throw new UnauthorizedAccessException("Root (sudo) privileges are required for this operation. Please rerun the command with 'sudo'.");
        }
    }
}
