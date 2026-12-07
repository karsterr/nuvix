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

    private readonly Func<string?> _executableResolver;
    private readonly IReadOnlyList<string> _arguments;

    public SystemdRebooter()
        : this(ResolveSystemctlPath, ["reboot"])
    {
    }

    internal SystemdRebooter(Func<string?> executableResolver, IReadOnlyList<string> arguments)
    {
        _executableResolver = executableResolver;
        _arguments = arguments;
    }

    public async Task<bool> TryRebootAsync(CancellationToken ct = default)
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        var executable = _executableResolver();
        if (string.IsNullOrWhiteSpace(executable))
        {
            return false;
        }

        Process? process = null;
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
            foreach (var arg in _arguments)
            {
                startInfo.ArgumentList.Add(arg);
            }

            process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            // Concurrently drain both stdout and stderr so full OS pipe buffers can never deadlock WaitForExitAsync.
            var drainStdout = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, ct);
            var drainStderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null, ct);
            var waitExit = process.WaitForExitAsync(ct);

            await Task.WhenAll(drainStdout, drainStderr, waitExit).ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw;
        }
        catch
        {
            TryKillProcess(process);
            return false;
        }
        finally
        {
            process?.Dispose();
        }
    }

    private static void TryKillProcess(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best-effort cleanup on cancellation or error.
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
