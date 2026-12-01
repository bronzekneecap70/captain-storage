using System.Windows;
using CaptainStorage.App.Services;

namespace CaptainStorage.App;

/// <summary>The program's message and confirmation window, in the program's colors and fonts.</summary>
public partial class CaptainDialog : Window
{
    private CaptainDialog(Window? owner, string title, string message, IReadOnlyList<(string, string)>? lines)
    {
        InitializeComponent();
        if (owner is { IsLoaded: true }) Owner = owner;
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowLook.Follow(this);
        TitleText.Text = title;
        MessageText.Text = message;
        // Never taller than the screen: the list scrolls instead.
        MaxHeight = SystemParameters.WorkArea.Height * 0.9;
        ListScroll.MaxHeight = Math.Max(120, Math.Min(260, SystemParameters.WorkArea.Height * 0.35));
        if (lines is { Count: > 0 })
        {
            Lines.ItemsSource = lines.Select(l => Tuple.Create(l.Item1, l.Item2)).ToList();
            ListCard.Visibility = Visibility.Visible;
        }
    }

    /// <summary>An OK message (for example after files were moved).</summary>
    public static void Show(Window? owner, string title, string message, IReadOnlyList<(string, string)>? lines = null)
    {
        var dialog = new CaptainDialog(owner, title, message, lines);
        dialog.ShowDialog();
    }

    /// <summary>A question with a yes button and Cancel. True when the user clicked yes.</summary>
    public static bool Confirm(Window owner, string title, string message, IReadOnlyList<(string, string)>? lines, string yes)
    {
        var dialog = Build(owner, title, message, lines, yes);
        return dialog.ShowDialog() == true;
    }

    /// <summary>Builds a dialog without showing it (also used for the layout screenshots).</summary>
    internal static CaptainDialog Build(Window? owner, string title, string message, IReadOnlyList<(string, string)>? lines, string? yes)
    {
        var dialog = new CaptainDialog(owner, title, message, lines);
        if (yes is not null)
        {
            dialog.YesButton.Content = yes;
            dialog.NoButton.Visibility = Visibility.Visible;
        }
        return dialog;
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void No_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
