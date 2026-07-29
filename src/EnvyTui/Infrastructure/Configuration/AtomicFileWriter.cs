using System.IO;
using EnvyTui.Abstractions;

namespace EnvyTui.Infrastructure.Configuration;

public sealed class AtomicFileWriter : IAtomicFileWriter
{
    public async Task WriteFileAtomicAsync(
        string targetFilePath, 
        string content, 
        UnixFileMode permissions = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead, 
        CancellationToken ct = default)
    {
        var targetDir = Path.GetDirectoryName(targetFilePath);
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            throw new ArgumentException("Hedef dosya yolu geçersiz bir dizin içeriyor.", nameof(targetFilePath));
        }

        if (!Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        // Cross-device link (EXDEV) hatasını önlemek için temp dosya KESİNLİKLE hedef dizin içinde oluşturulur
        var tempFileName = $"{Path.GetFileName(targetFilePath)}.{Guid.NewGuid():N}.tmp";
        var tempFilePath = Path.Combine(targetDir, tempFileName);

        try
        {
            await File.WriteAllTextAsync(tempFilePath, content, ct).ConfigureAwait(false);

            if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD() || OperatingSystem.IsMacOS())
            {
                File.SetUnixFileMode(tempFilePath, permissions);
            }

            // Target dizindeki temp dosyayı atomik olarak hedef dosyaya taşı (replace)
            File.Move(tempFilePath, targetFilePath, overwrite: true);
        }
        catch
        {
            // İşlem sırasında hata oluşursa yarım kalan temp dosyayı temizle
            if (File.Exists(tempFilePath))
            {
                try { File.Delete(tempFilePath); } catch { }
            }
            throw;
        }
    }

    public Task DeleteFileIfExistsAsync(string targetFilePath, CancellationToken ct = default)
    {
        try
        {
            if (File.Exists(targetFilePath))
            {
                File.Delete(targetFilePath);
            }
        }
        catch (Exception ex)
        {
            throw new IOException($"'{targetFilePath}' dosyası silinirken hata oluştu.", ex);
        }

        return Task.CompletedTask;
    }
}
