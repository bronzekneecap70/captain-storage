using System.IO;
using System.Windows;
using CaptainStorage.App.Services;
using CaptainStorage.Core;

namespace CaptainStorage.App;

public enum ReportKind { Bug, Feature }

/// <summary>Report a Bug and Request a Feature. Nothing is sent until the user reads the text and clicks Send.</summary>
public partial class ReportDialog : Window
{
    private readonly ReportKind _kind;
    private readonly string _page;

    internal ReportDialog(Window owner, ReportKind kind, string page)
    {
        InitializeComponent();
        if (owner.IsLoaded) Owner = owner;
        WindowLook.Follow(this);
        MaxHeight = SystemParameters.WorkArea.Height * 0.92;
        _kind = kind;
        _page = page;
        TitleText.Text = kind == ReportKind.Bug ? "Report a Bug" : "Request a Feature";
        LineText.Text = kind == ReportKind.Bug
            ? "What went wrong? What did you click before it happened?"
            : "What should Captain Storage do for you?";
        LogRow.Visibility = kind == ReportKind.Bug ? Visibility.Visible : Visibility.Collapsed;
        Network.Changed += Refresh;
        Closed += (_, _) => Network.Changed -= Refresh;
        Refresh();
        Loaded += (_, _) => UserText.Focus();
    }

    public static void Open(Window owner, ReportKind kind, string page) => new ReportDialog(owner, kind, page).ShowDialog();

    private string FullText => Reports.Build(UserText.Text, AppData.Version, AppData.WindowsText,
        _kind == ReportKind.Bug ? _page : null, AttachLog.IsChecked == true ? ReadLog() : null);

    private static string? ReadLog()
    {
        try
        {
            var path = Log.Newest();
            if (path is null) return null;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private void Input_Changed(object sender, RoutedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (!IsInitialized) return;
        Preview.Text = FullText;
        var why = !Reports.CanSend(UserText.Text) ? "Write a few words first."
                : Network.WhyOffline is { } offline ? offline + " Or click Copy Text and send it another way."
                : null;
        SendButton.IsEnabled = why is null;
        SendButton.ToolTip = why ?? "Send this text to the private inbox.";

        OfflineRow.Visibility = Network.WhyOffline is null ? Visibility.Collapsed : Visibility.Visible;
        GoOnlineButton.Visibility = Network.Enabled ? Visibility.Collapsed : Visibility.Visible;
        OfflineText.Text = Network.Enabled
            ? (Network.WhyOffline ?? "") + " You can also click Copy Text and send it another way."
            : "Captain Storage is Offline, so Send is off. Go Online to send it, or click Copy Text.";
    }

    private void GoOnline_Click(object sender, RoutedEventArgs e)
    {
        Network.SetEnabled(true);
        Log.Info("network", "Online (from the report window)");
        Refresh();
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        SendButton.IsEnabled = false;
        ProblemText.Visibility = Visibility.Collapsed;
        try
        {
            await Relay.SendAsync(_kind == ReportKind.Bug ? "report" : "idea", Reports.Title(UserText.Text), FullText);
            Log.Info("report", $"{_kind} sent");
            Close();
            CaptainDialog.Show(Owner, "Sent. Thank you!", "Your message is in the inbox now.");
        }
        catch (RelayException ex)
        {
            Log.Warn("report", $"{_kind} not sent: {ex.Message}");
            ProblemText.Text = ex.Message;
            ProblemText.Visibility = Visibility.Visible;
            Refresh();
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(FullText);
            CopyButton.Content = "Copied";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ProblemText.Text = "Windows did not let the program copy the text. Try again.";
            ProblemText.Visibility = Visibility.Visible;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
