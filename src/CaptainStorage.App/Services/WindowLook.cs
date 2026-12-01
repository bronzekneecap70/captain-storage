using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CaptainStorage.App.Services;

/// <summary>
/// Family rules for every window: the Windows title bar has the page background color (light and dark), and the
/// main window opens on the primary monitor. Dialogs open in the middle of their owner window.
/// </summary>
public static class WindowLook
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Colors the title bar now and again after every theme change, for as long as the window is open.</summary>
    public static void Follow(Window window)
    {
        void Apply() => ColorTitleBar(window);
        window.SourceInitialized += (_, _) => Apply();
        Theme.Changed += Apply;
        window.Closed += (_, _) => Theme.Changed -= Apply;
        if (new WindowInteropHelper(window).Handle != IntPtr.Zero) Apply();
    }

    private static void ColorTitleBar(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            var dark = Theme.IsLight ? 0 : 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (19 on older Windows 10 builds).
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            // Windows 11: the exact page color (COLORREF is 0x00BBGGRR). Windows 10 uses the dark or light bar above.
            var (caption, text) = Theme.TitleBarColors;
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
            DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));    // DWMWA_TEXT_COLOR
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>
    /// Opens the window in the middle of the primary monitor (SystemParameters.WorkArea is the primary monitor).
    /// On a tall (vertical) primary monitor the window starts tall.
    /// </summary>
    public static void PlaceOnPrimary(Window window)
    {
        var area = SystemParameters.WorkArea;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        if (area.Height > area.Width)
        {
            window.Width = Math.Max(window.MinWidth, area.Width * 0.96);
            window.Height = Math.Max(window.MinHeight, area.Height * 0.9);
        }
        else
        {
            if (window.Width > area.Width) window.Width = Math.Max(window.MinWidth, area.Width * 0.96);
            if (window.Height > area.Height) window.Height = Math.Max(window.MinHeight, area.Height * 0.92);
        }
        window.Left = area.Left + Math.Max(0, (area.Width - window.Width) / 2);
        window.Top = area.Top + Math.Max(0, (area.Height - window.Height) / 2);
    }
}
