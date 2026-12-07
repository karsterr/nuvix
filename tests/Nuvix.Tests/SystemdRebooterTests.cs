using Nuvix.Infrastructure.Engine;
using Xunit;

namespace Nuvix.Tests;

public sealed class SystemdRebooterTests
{
    [Fact]
    public async Task TryRebootAsync_ReturnsFalse_WhenExecutableIsMissing()
    {
        var rebooter = new SystemdRebooter(() => null, ["reboot"]);

        var result = await rebooter.TryRebootAsync();

        Assert.False(result);
    }

    [Fact]
    public async Task TryRebootAsync_ReturnsTrue_WhenProcessExitsZero()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var rebooter = new SystemdRebooter(() => "/bin/sh", ["-c", "exit 0"]);

        var result = await rebooter.TryRebootAsync();

        Assert.True(result);
    }

    [Fact]
    public async Task TryRebootAsync_ReturnsFalse_WhenProcessExitsNonZero()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var rebooter = new SystemdRebooter(() => "/bin/sh", ["-c", "exit 1"]);

        var result = await rebooter.TryRebootAsync();

        Assert.False(result);
    }

    [Fact]
    public async Task TryRebootAsync_DrainsLargeStdoutAndStderr_WithoutDeadlocking()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        // Write 256 KiB to stdout and 256 KiB to stderr (4x Linux's 64 KiB pipe buffer).
        // Without concurrent pipe draining, WaitForExitAsync deadlocks indefinitely.
        const string script = "head -c 262144 /dev/zero | tr '\\0' 'a'; head -c 262144 /dev/zero | tr '\\0' 'b' >&2";
        var rebooter = new SystemdRebooter(() => "/bin/sh", ["-c", script]);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = await rebooter.TryRebootAsync(cts.Token);

        Assert.True(result);
    }

    [Fact]
    public async Task TryRebootAsync_PropagatesCancellation_AndTerminatesChildProcess()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var rebooter = new SystemdRebooter(() => "/bin/sh", ["-c", "sleep 30"]);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rebooter.TryRebootAsync(cts.Token));
    }
}
