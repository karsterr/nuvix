using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Infrastructure.Configuration;
using Xunit;

namespace Nuvix.Tests;

public sealed class ConfigWriterTransactionTests
{
    private sealed class FaultInjectingAtomicFileWriter : IAtomicFileWriter
    {
        private readonly AtomicFileWriter _inner = new();
        private readonly Func<string, bool>? _failOnWrite;
        private readonly Func<string, bool>? _failOnDelete;

        public FaultInjectingAtomicFileWriter(
            Func<string, bool>? failOnWrite = null,
            Func<string, bool>? failOnDelete = null)
        {
            _failOnWrite = failOnWrite;
            _failOnDelete = failOnDelete;
        }

        public Task WriteFileAtomicAsync(
            string targetFilePath,
            string content,
            UnixFileMode permissions = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead,
            CancellationToken ct = default)
        {
            if (_failOnWrite is not null && _failOnWrite(targetFilePath))
            {
                throw new IOException($"Simulated write failure for '{targetFilePath}'.");
            }

            return _inner.WriteFileAtomicAsync(targetFilePath, content, permissions, ct);
        }

        public Task DeleteFileIfExistsAsync(string targetFilePath, CancellationToken ct = default)
        {
            if (_failOnDelete is not null && _failOnDelete(targetFilePath))
            {
                throw new IOException($"Simulated delete failure for '{targetFilePath}'.");
            }

            return _inner.DeleteFileIfExistsAsync(targetFilePath, ct);
        }
    }

    [Fact]
    public async Task ApplyModeAsync_RollsBackNewlyCreatedFiles_WhenThirdWriteFailsOnFreshSystem()
    {
        using var ws = new TempWorkspace();
        var writer = new FaultInjectingAtomicFileWriter(
            failOnWrite: path => string.Equals(path, ws.Options.FullXorgPath, StringComparison.Ordinal));
        var configWriter = new ConfigWriter(
            new ModprobeConfigWriter(writer, ws.Options),
            new UdevRulesWriter(writer, ws.Options),
            new XorgConfigWriter(writer, ws.Options));

        var ex = await Assert.ThrowsAsync<IOException>(() =>
            configWriter.ApplyModeAsync(OptimusMode.Hybrid, TempWorkspace.SampleNvidiaGpu(), TempWorkspace.SampleAmdGpu()));

        Assert.Contains(ws.Options.FullXorgPath, ex.Message);
        Assert.False(File.Exists(ws.Options.FullModprobePath));
        Assert.False(File.Exists(ws.Options.FullUdevPath));
        Assert.False(File.Exists(ws.Options.FullXorgPath));
    }

    [Fact]
    public async Task ApplyModeAsync_RestoresPreviousContentsAndPermissions_WhenSwitchFailsMidway()
    {
        using var ws = new TempWorkspace();
        var realWriter = new AtomicFileWriter();
        var initialConfigWriter = new ConfigWriter(
            new ModprobeConfigWriter(realWriter, ws.Options),
            new UdevRulesWriter(realWriter, ws.Options),
            new XorgConfigWriter(realWriter, ws.Options));

        // Establish a clean prior Integrated state.
        await initialConfigWriter.ApplyModeAsync(OptimusMode.Integrated, TempWorkspace.SampleNvidiaGpu(), TempWorkspace.SampleAmdGpu());

        var originalModprobe = await File.ReadAllTextAsync(ws.Options.FullModprobePath);
        var originalUdev = await File.ReadAllTextAsync(ws.Options.FullUdevPath);
        var originalXorg = await File.ReadAllTextAsync(ws.Options.FullXorgPath);

        if (OperatingSystem.IsLinux())
        {
            var customMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead;
            File.SetUnixFileMode(ws.Options.FullModprobePath, customMode);
        }

        // Now attempt switching to Nvidia, failing on the 3rd file (Xorg).
        var failingWriter = new FaultInjectingAtomicFileWriter(
            failOnWrite: path => string.Equals(path, ws.Options.FullXorgPath, StringComparison.Ordinal));
        var failingConfigWriter = new ConfigWriter(
            new ModprobeConfigWriter(failingWriter, ws.Options),
            new UdevRulesWriter(failingWriter, ws.Options),
            new XorgConfigWriter(failingWriter, ws.Options));

        await Assert.ThrowsAsync<IOException>(() =>
            failingConfigWriter.ApplyModeAsync(OptimusMode.Nvidia, TempWorkspace.SampleNvidiaGpu(), TempWorkspace.SampleAmdGpu()));

        // Every file must match its exact pre-transaction state.
        Assert.Equal(originalModprobe, await File.ReadAllTextAsync(ws.Options.FullModprobePath));
        Assert.Equal(originalUdev, await File.ReadAllTextAsync(ws.Options.FullUdevPath));
        Assert.Equal(originalXorg, await File.ReadAllTextAsync(ws.Options.FullXorgPath));

        if (OperatingSystem.IsLinux())
        {
            var expectedMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead;
            Assert.Equal(expectedMode, File.GetUnixFileMode(ws.Options.FullModprobePath));
        }
    }

    [Fact]
    public async Task ApplyModeAsync_RollsBackFirstWrite_WhenSecondWriteFails()
    {
        using var ws = new TempWorkspace();
        var failingWriter = new FaultInjectingAtomicFileWriter(
            failOnWrite: path => string.Equals(path, ws.Options.FullUdevPath, StringComparison.Ordinal));
        var configWriter = new ConfigWriter(
            new ModprobeConfigWriter(failingWriter, ws.Options),
            new UdevRulesWriter(failingWriter, ws.Options),
            new XorgConfigWriter(failingWriter, ws.Options));

        await Assert.ThrowsAsync<IOException>(() =>
            configWriter.ApplyModeAsync(OptimusMode.Nvidia, TempWorkspace.SampleNvidiaGpu(), TempWorkspace.SampleAmdGpu()));

        Assert.False(File.Exists(ws.Options.FullModprobePath));
        Assert.False(File.Exists(ws.Options.FullUdevPath));
        Assert.False(File.Exists(ws.Options.FullXorgPath));
    }

    [Fact]
    public async Task RevertAllConfigsAsync_RestoresDeletedFiles_WhenSubsequentDeleteFails()
    {
        using var ws = new TempWorkspace();
        var realWriter = new AtomicFileWriter();
        var setupWriter = new ConfigWriter(
            new ModprobeConfigWriter(realWriter, ws.Options),
            new UdevRulesWriter(realWriter, ws.Options),
            new XorgConfigWriter(realWriter, ws.Options));

        await setupWriter.ApplyModeAsync(OptimusMode.Hybrid, TempWorkspace.SampleNvidiaGpu(), TempWorkspace.SampleAmdGpu());
        var originalModprobe = await File.ReadAllTextAsync(ws.Options.FullModprobePath);
        var originalUdev = await File.ReadAllTextAsync(ws.Options.FullUdevPath);
        var originalXorg = await File.ReadAllTextAsync(ws.Options.FullXorgPath);

        var failingWriter = new FaultInjectingAtomicFileWriter(
            failOnDelete: path => string.Equals(path, ws.Options.FullUdevPath, StringComparison.Ordinal));
        var failingConfigWriter = new ConfigWriter(
            new ModprobeConfigWriter(failingWriter, ws.Options),
            new UdevRulesWriter(failingWriter, ws.Options),
            new XorgConfigWriter(failingWriter, ws.Options));

        await Assert.ThrowsAsync<IOException>(() => failingConfigWriter.RevertAllConfigsAsync());

        // Modprobe was deleted in step 1 and must be restored when step 2 fails.
        Assert.True(File.Exists(ws.Options.FullModprobePath));
        Assert.Equal(originalModprobe, await File.ReadAllTextAsync(ws.Options.FullModprobePath));
        Assert.Equal(originalUdev, await File.ReadAllTextAsync(ws.Options.FullUdevPath));
        Assert.Equal(originalXorg, await File.ReadAllTextAsync(ws.Options.FullXorgPath));
    }
}
