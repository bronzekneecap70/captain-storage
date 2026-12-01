namespace CaptainStorage.Core.Scanning;

/// <summary>
/// Path text helpers that work the same on every OS (the tests run on Linux with Windows paths).
/// Windows paths are not case-sensitive; both separators are accepted.
/// </summary>
public static class PathText
{
    private static bool IsSeparator(char c) => c is '\\' or '/';

    public static string Trim(string path) =>
        path.Length > 1 && IsSeparator(path[^1]) && !(path.Length == 3 && path[1] == ':') ? path.TrimEnd('\\', '/') : path;

    public static bool Same(string a, string b) =>
        string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>True when <paramref name="path"/> is inside <paramref name="folder"/> (not the folder itself).</summary>
    public static bool IsUnder(string path, string folder)
    {
        if (string.IsNullOrEmpty(folder)) return false;
        var p = Normal(path);
        var f = Normal(folder);
        if (p.Length <= f.Length || !p.StartsWith(f, StringComparison.OrdinalIgnoreCase)) return false;
        return IsSeparator(f[^1]) || IsSeparator(p[f.Length]);
    }

    /// <summary>True when the path is the folder or inside it.</summary>
    public static bool IsAtOrUnder(string path, string folder) => Same(path, folder) || IsUnder(path, folder);

    public static string NameOf(string path)
    {
        var p = Trim(path);
        var i = p.LastIndexOfAny(new[] { '\\', '/' });
        return i < 0 || i == p.Length - 1 ? p : p[(i + 1)..];
    }

    public static string FolderOf(string path)
    {
        var p = Trim(path);
        var i = p.LastIndexOfAny(new[] { '\\', '/' });
        if (i < 0) return "";
        // Keep the separator of a drive root ("C:\").
        return i == 2 && p[1] == ':' ? p[..3] : i == 0 ? p[..1] : p[..i];
    }

    /// <summary>The file extension in lower case, with the dot (".msi"), or "".</summary>
    public static string Extension(string path)
    {
        var name = NameOf(path);
        var i = name.LastIndexOf('.');
        return i <= 0 ? "" : name[i..].ToLowerInvariant();
    }

    /// <summary>Each folder name in the path, in lower case ("C:\Users\X\Downloads" gives "c:", "users", "x", "downloads").</summary>
    public static string[] Parts(string path) =>
        Normal(path).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToLowerInvariant()).ToArray();

    private static string Normal(string path) => Trim(path.Replace('/', '\\'));
}
