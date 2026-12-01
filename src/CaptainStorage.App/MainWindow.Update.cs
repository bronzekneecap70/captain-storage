using System.Windows;
using System.Windows.Input;
using CaptainStorage.App.Services;

namespace CaptainStorage.App;

/// <summary>Check for Updates (gear menu) and the quiet check at start. Nothing is downloaded without a yes.</summary>
public partial class MainWindow
{
    private ProgramRelease? _newRelease;
    private bool _updating;

    /// <summary>After an update: the new copy closes the old one and says so. When Online: one quiet check at start.</summary>
    private async Task StartUpdateChecksAsync()
    {
        if (ProgramUpdate.JustUpdated)
        {
            ProgramUpdate.CleanUpAfterUpdate();
            Say($"Fresh sails! Ye now sail version {AppData.Version}.", parrotMayTalk: false);
            return;
        }
        if (!Network.CanUse || ScreenshotFolder is not null) return;
        try
        {
            if (await ProgramUpdate.CheckAsync() is { } r && ProgramUpdate.IsNewer(r))
            {
                _newRelease = r;
                UpdateMenuText.Text = $"Update to {r.Version}";
                Log.Info("update", $"Version {r.Version} is ready");
                Say($"A new Captain Storage be ready: version {r.Version}. Click the gear when ye want it.", parrotMayTalk: false);
            }
        }
        catch (UpdateException) { /* quiet: the user can check by hand */ }
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        SettingsMenu.IsOpen = false;
        if (_updating) return;
        if (!Network.CanUse)
        {
            CaptainDialog.Show(this, "Captain Storage is Offline.",
                "To check for updates, click Offline at the top left to go Online, then try again.");
            return;
        }
        try
        {
            _updating = true;
            var r = _newRelease ?? await ProgramUpdate.CheckAsync();
            if (r is null || !ProgramUpdate.IsNewer(r))
            {
                CaptainDialog.Show(this, "No update.", $"You have the newest version ({AppData.Version}).");
                return;
            }
            _newRelease = r;
            if (!CaptainDialog.Confirm(this, $"Update to version {r.Version}?",
                    $"You have {AppData.Version}. Captain Storage downloads the new version, checks it, replaces this program and " +
                    "starts the new version. This window then closes by itself. Your settings and logs stay.",
                    null, "Update"))
                return;
            Say("Hoistin' the new sails. Hold fast...", parrotMayTalk: false);
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try { await ProgramUpdate.InstallAsync(r); }
            finally { Mouse.OverrideCursor = null; }
            Application.Current.Shutdown();
        }
        catch (UpdateException ex)
        {
            Log.Warn("update", "Update not done: " + ex.Message);
            if (CaptainDialog.Confirm(this, "Update not done.", ex.Message + "\n\nNothing was changed.", null, "Open Download Page"))
                ProgramUpdate.OpenDownloadPage();
        }
        finally { _updating = false; }
    }
}
