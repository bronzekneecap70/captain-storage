namespace CaptainStorage.Core;

/// <summary>File sizes as people read them, the same way as File Explorer (1 KB = 1024 bytes).</summary>
public static class Sizes
{
    private static readonly string[] Units = { "bytes", "KB", "MB", "GB", "TB" };

    /// <summary>"12.4 GB", "820 MB", "4 KB", "0 bytes". Three digits at most, so columns stay short.</summary>
    public static string Text(long bytes)
    {
        if (bytes < 1024) return bytes == 1 ? "1 byte" : $"{Math.Max(0, bytes)} bytes";
        double value = bytes;
        var unit = 0;
        while (value >= 1000 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        var text = value >= 100 ? value.ToString("0", Invariant)
                 : value >= 10 ? value.ToString("0.#", Invariant)
                 : value.ToString("0.##", Invariant);
        return $"{text} {Units[unit]}";
    }

    /// <summary>A short, rounded size for the Captain's speech: "22 GB", "800 MB".</summary>
    public static string Spoken(long bytes)
    {
        if (bytes < 1024 * 1024) return "a few KB";
        double value = bytes;
        var unit = 0;
        while (value >= 1000 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{(value >= 10 ? Math.Round(value) : Math.Round(value, 1)).ToString(Invariant)} {Units[unit]}";
    }

    /// <summary>Part of a whole, 0 to 1. Zero when the whole is zero.</summary>
    public static double Share(long part, long whole) => whole <= 0 ? 0 : Math.Clamp((double)part / whole, 0, 1);

    private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;
}
