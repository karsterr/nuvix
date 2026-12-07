using System.Text;
using Nuvix.Abstractions;

namespace Nuvix.Infrastructure.Configuration;

public sealed class AtomicFileWriter : IAtomicFileWriter
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public async Task WriteFileAtomicAsync(
        string targetFilePath,
        string content,
        UnixFileMode permissions = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead,
        CancellationToken ct = default)
    {
        var targetDir = Path.GetDirectoryName(targetFilePath);
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            throw new ArgumentException("Target file path must include a valid parent directory.", nameof(targetFilePath));
        }

        if (!Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        // Create the temporary file in the destination directory to avoid cross-device link (EXDEV) errors on rename.
        var tempFileName = $"{Path.GetFileName(targetFilePath)}.{Guid.NewGuid():N}.tmp";
        var tempFilePath = Path.Combine(targetDir, tempFileName);

        try
        {
            var bytes = Utf8NoBom.GetBytes(content);

            await using (var fs = new FileStream(
                tempFilePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await fs.WriteAsync(bytes, ct).ConfigureAwait(false);
                await fs.FlushAsync(ct).ConfigureAwait(false);
                fs.Flush(flushToDisk: true);
            }

            if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD() || OperatingSystem.IsMacOS())
            {
                File.SetUnixFileMode(tempFilePath, permissions);
            }

            // Atomically replace the destination file within the same filesystem.
            File.Move(tempFilePath, targetFilePath, overwrite: true);
        }
        catch
        {
            // Clean up any partial temporary file if writing or renaming fails.
            if (File.Exists(tempFilePath))
            {
                try { File.Delete(tempFilePath); } catch { }
            }
            throw;
        }
    }

    public Task DeleteFileIfExistsAsync(string targetFilePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            if (File.Exists(targetFilePath))
            {
                File.Delete(targetFilePath);
            }
        }
        catch (Exception ex)
        {
            throw new IOException($"Failed to delete file '{targetFilePath}'.", ex);
        }

        return Task.CompletedTask;
    }
}
