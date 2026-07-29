namespace EnvyTui.Abstractions;

public interface ISysFsReader
{
    bool Exists(string relativeOrAbsolutePath);
    string ReadAllText(string relativeOrAbsolutePath);
    string[] ReadLines(string relativeOrAbsolutePath);
    IEnumerable<string> EnumerateDirectories(string relativeOrAbsolutePath);
    IEnumerable<string> EnumerateFiles(string relativeOrAbsolutePath, string searchPattern = "*");
    string? ReadSymlinkTarget(string relativeOrAbsolutePath);
}
