using System.IO;
using System.Windows;
using System.Windows.Threading;
using CaptainStorage.App.Services;

namespace CaptainStorage.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Layout check for test builds: screenshots of every page at three sizes, then close.
        var shots = Array.IndexOf(e.Args, "--screenshots");
        if (shots >= 0 && shots + 1 < e.Args.Length) global::CaptainStorage.App.MainWindow.ScreenshotFolder = Path.GetFullPath(e.Args[shots + 1]);

        DispatcherUnhandledException += OnUnhandledException;
        Log.CleanUpOldFiles();
        Log.Info("app", $"Start, version {AppData.Version}, {AppData.WindowsText}");
        Exit += (_, args) => Log.Info("app", $"Close, code {args.ApplicationExitCode}");
        Theme.Start();
        HolidayCostume.Start(e.Args);
        base.OnStartup(e);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var root = e.Exception;
        while (root.InnerException is not null) root = root.InnerException;

        // No visible window (the error happened at start): close after the message, so nothing runs in the background.
        var window = Current?.MainWindow;
        var fatal = window is null || !window.IsLoaded || !window.IsVisible;
        Log.Warn("app", $"Error {root.GetType().Name}{(fatal ? " at start, program closes" : "")}");
        Log.Error("app", e.Exception);
        e.Handled = true;

        var message = $"{root.GetType().Name}: {root.Message}\n\nNo file was moved or changed. The details are in the log " +
                      "(Settings > Open Logs Folder). To tell us, use Settings > Report a Bug." +
                      (fatal ? " The program will now close. Please start it again." : "");
        try { CaptainDialog.Show(fatal ? null : window, "Arr, something broke.", message); }
        catch
        {
            MessageBox.Show("Arr, something broke.\n\n" + message, "Captain Storage", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        if (fatal) Current?.Shutdown(1);
    }
}
