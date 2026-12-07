using System.Diagnostics;
using Nuvix.Abstractions;

namespace Nuvix.Infrastructure.Engine;

/// <summary>
/// Performs a graceful system reboot via systemd (systemctl reboot) instead of a raw kernel reset.
/// </summary>
public sealed class SystemdRebooter : ISystemRebooter
{
    private static readonly string[] SystemctlCandidatePaths =
    [
        "/usr/bin/systemctl",
        "/bin/systemctl"
    ];

    public async Task<bool> TryRebootAsync(CancellationToken ct = default)
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        var executable = ResolveSystemctlPath();
        if (executable is null)
        {
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            startInfo.ArgumentList.Add("reboot");

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            await process.WaitForExitAsync(ct).ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    private static string? ResolveSystemctlPath()
    {
        foreach (var path in SystemctlCandidatePaths)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }
}
