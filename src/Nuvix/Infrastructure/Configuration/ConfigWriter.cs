using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;

namespace Nuvix.Infrastructure.Configuration;

public sealed class ConfigWriter : IConfigWriter
{
    private const UnixFileMode DefaultPermissions =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private readonly ModprobeConfigWriter _modprobeWriter;
    private readonly UdevRulesWriter _udevWriter;
    private readonly XorgConfigWriter _xorgWriter;

    private sealed record FileSnapshot(string Path, bool Existed, string? Content, UnixFileMode Permissions);

    private sealed record ConfigOperation(
        string TargetPath,
        IAtomicFileWriter FileWriter,
        Func<CancellationToken, Task> ExecuteAsync);

    public ConfigWriter(
        ModprobeConfigWriter modprobeWriter,
        UdevRulesWriter udevWriter,
        XorgConfigWriter xorgWriter)
    {
        _modprobeWriter = modprobeWriter;
        _udevWriter = udevWriter;
        _xorgWriter = xorgWriter;
    }

    public Task ApplyModeAsync(OptimusMode mode, GpuDeviceInfo dGpu, GpuDeviceInfo iGpu, CancellationToken ct = default)
    {
        ConfigOperation[] operations =
        [
            new(_modprobeWriter.TargetPath, _modprobeWriter.FileWriter, token => _modprobeWriter.WriteAsync(mode, dGpu, iGpu, token)),
            new(_udevWriter.TargetPath, _udevWriter.FileWriter, token => _udevWriter.WriteAsync(mode, dGpu, iGpu, token)),
            new(_xorgWriter.TargetPath, _xorgWriter.FileWriter, token => _xorgWriter.WriteAsync(mode, dGpu, iGpu, token))
        ];

        return ExecuteTransactionAsync(operations, ct);
    }

    public Task RevertAllConfigsAsync(CancellationToken ct = default)
    {
        ConfigOperation[] operations =
        [
            new(_modprobeWriter.TargetPath, _modprobeWriter.FileWriter, token => _modprobeWriter.RemoveAsync(token)),
            new(_udevWriter.TargetPath, _udevWriter.FileWriter, token => _udevWriter.RemoveAsync(token)),
            new(_xorgWriter.TargetPath, _xorgWriter.FileWriter, token => _xorgWriter.RemoveAsync(token))
        ];

        return ExecuteTransactionAsync(operations, ct);
    }

    private static async Task ExecuteTransactionAsync(ConfigOperation[] operations, CancellationToken ct)
    {
        var snapshots = new FileSnapshot[operations.Length];
        for (int i = 0; i < operations.Length; i++)
        {
            snapshots[i] = await CaptureSnapshotAsync(operations[i].TargetPath, ct).ConfigureAwait(false);
        }

        var completedCount = 0;
        try
        {
            for (int i = 0; i < operations.Length; i++)
            {
                await operations[i].ExecuteAsync(ct).ConfigureAwait(false);
                completedCount = i + 1;
            }
        }
        catch (Exception originalException)
        {
            List<Exception>? rollbackErrors = null;

            for (int i = completedCount - 1; i >= 0; i--)
            {
                try
                {
                    await RestoreSnapshotAsync(snapshots[i], operations[i].FileWriter).ConfigureAwait(false);
                }
                catch (Exception rollbackEx)
                {
                    rollbackErrors ??= [];
                    rollbackErrors.Add(rollbackEx);
                }
            }

            if (rollbackErrors is not null)
            {
                var allErrors = new List<Exception>(rollbackErrors.Count + 1) { originalException };
                allErrors.AddRange(rollbackErrors);
                throw new IOException(
                    $"Configuration transaction failed ({originalException.Message}) and rollback encountered {rollbackErrors.Count} error(s).",
                    new AggregateException(allErrors));
            }

            throw;
        }
    }

    private static async Task<FileSnapshot> CaptureSnapshotAsync(string path, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!File.Exists(path))
        {
            return new FileSnapshot(path, Existed: false, Content: null, Permissions: DefaultPermissions);
        }

        var content = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
        var permissions = DefaultPermissions;
        if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD() || OperatingSystem.IsMacOS())
        {
            permissions = File.GetUnixFileMode(path);
        }

        return new FileSnapshot(path, Existed: true, Content: content, Permissions: permissions);
    }

    private static Task RestoreSnapshotAsync(FileSnapshot snapshot, IAtomicFileWriter fileWriter)
    {
        if (snapshot.Existed)
        {
            return fileWriter.WriteFileAtomicAsync(
                snapshot.Path,
                snapshot.Content ?? string.Empty,
                snapshot.Permissions,
                CancellationToken.None);
        }

        return fileWriter.DeleteFileIfExistsAsync(snapshot.Path, CancellationToken.None);
    }
}
