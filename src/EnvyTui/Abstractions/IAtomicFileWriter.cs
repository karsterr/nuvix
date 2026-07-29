using System.IO;

namespace EnvyTui.Abstractions;

public interface IAtomicFileWriter
{
    Task WriteFileAtomicAsync(
        string targetFilePath, 
        string content, 
        UnixFileMode permissions = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead, 
        CancellationToken ct = default);

    Task DeleteFileIfExistsAsync(string targetFilePath, CancellationToken ct = default);
}
