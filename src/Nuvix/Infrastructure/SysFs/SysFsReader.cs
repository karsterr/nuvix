using Nuvix.Abstractions;
using Nuvix.Domain.Models;

namespace Nuvix.Infrastructure.SysFs;

public sealed class SysFsReader : ISysFsReader
{
    private readonly string _sysFsRoot;
    private readonly string _normalizedRootPrefix;

    public SysFsReader(OptimusConfigPathOptions options)
    {
        _sysFsRoot = string.IsNullOrWhiteSpace(options?.SysFsRootPath) ? "/sys" : options.SysFsRootPath.TrimEnd('/');
        if (string.IsNullOrEmpty(_sysFsRoot))
        {
            _sysFsRoot = "/";
        }
        _normalizedRootPrefix = _sysFsRoot == "/" ? "/" : _sysFsRoot + "/";
    }

    private string ResolvePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return _sysFsRoot;

        if (path == _sysFsRoot || path.StartsWith(_normalizedRootPrefix, StringComparison.Ordinal))
        {
            return path;
        }

        if (path.StartsWith("/sys/", StringComparison.Ordinal) || path == "/sys")
        {
            if (_sysFsRoot != "/sys")
            {
                var relative = path.Length > 4 ? path[4..].TrimStart('/') : string.Empty;
                return string.IsNullOrEmpty(relative) ? _sysFsRoot : Path.Combine(_sysFsRoot, relative);
            }
            return path;
        }

        if (path.StartsWith("/bus/", StringComparison.Ordinal) || path == "/bus" ||
            path.StartsWith("/class/", StringComparison.Ordinal) || path == "/class" ||
            path.StartsWith("bus/", StringComparison.Ordinal) ||
            path.StartsWith("class/", StringComparison.Ordinal))
        {
            return Path.Combine(_sysFsRoot, path.TrimStart('/'));
        }

        if (Path.IsPathRooted(path))
        {
            return path;
        }

        return Path.Combine(_sysFsRoot, path.TrimStart('/'));
    }

    public bool Exists(string relativeOrAbsolutePath)
    {
        try
        {
            var resolved = ResolvePath(relativeOrAbsolutePath);
            return File.Exists(resolved) || Directory.Exists(resolved);
        }
        catch
        {
            return false;
        }
    }

    public string ReadAllText(string relativeOrAbsolutePath)
    {
        try
        {
            var resolved = ResolvePath(relativeOrAbsolutePath);
            if (!File.Exists(resolved)) return string.Empty;
            return File.ReadAllText(resolved).Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    public string[] ReadLines(string relativeOrAbsolutePath)
    {
        try
        {
            var resolved = ResolvePath(relativeOrAbsolutePath);
            if (!File.Exists(resolved)) return Array.Empty<string>();
            return File.ReadAllLines(resolved);
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public IEnumerable<string> EnumerateDirectories(string relativeOrAbsolutePath)
    {
        try
        {
            var resolved = ResolvePath(relativeOrAbsolutePath);
            if (!Directory.Exists(resolved)) return Enumerable.Empty<string>();
            return Directory.EnumerateDirectories(resolved);
        }
        catch
        {
            return Enumerable.Empty<string>();
        }
    }

    public IEnumerable<string> EnumerateFiles(string relativeOrAbsolutePath, string searchPattern = "*")
    {
        try
        {
            var resolved = ResolvePath(relativeOrAbsolutePath);
            if (!Directory.Exists(resolved)) return Enumerable.Empty<string>();
            return Directory.EnumerateFiles(resolved, searchPattern);
        }
        catch
        {
            return Enumerable.Empty<string>();
        }
    }

    public string? ReadSymlinkTarget(string relativeOrAbsolutePath)
    {
        try
        {
            var resolved = ResolvePath(relativeOrAbsolutePath);

            var fileInfo = new FileInfo(resolved);
            if (!string.IsNullOrEmpty(fileInfo.LinkTarget))
            {
                return fileInfo.LinkTarget;
            }

            if (!File.Exists(resolved) && !Directory.Exists(resolved)) return null;
            var target = File.ResolveLinkTarget(resolved, returnFinalTarget: false);
            return target?.FullName;
        }
        catch
        {
            return null;
        }
    }
}
