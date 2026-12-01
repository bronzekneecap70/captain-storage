using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using CaptainStorage.App.Art;
using CaptainStorage.App.Services;
using CaptainStorage.Core;

namespace CaptainStorage.App.Controls;

/// <summary>
/// The Captain's corner. Idle: an 8-bit, two-frame bounce. <see cref="Say"/> pops the speech bubble in with a few
/// hard steps and types the text letter by letter (all capital letters, pixel font). Now and then, after the Captain
/// speaks, Parrot-byte squawks in the same bubble (red frame), then the Captain's words come back.
/// When Windows animations are turned off, the Captain stands still and the text shows at once.
/// </summary>
public partial class CaptainCorner : UserControl
{
    private static readonly double[] PopSteps = { 0.55, 0.85, 1.06, 1.0 };

    private readonly DispatcherTimer _bounce = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _pop = new() { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly DispatcherTimer _type = new() { Interval = TimeSpan.FromMilliseconds(24) };
    private readonly Random _random = new();
    private readonly Run _shown = new();
    private readonly Run _hidden = new() { Foreground = Brushes.Transparent };
    private string _text = "";
    private string _captainText = "";
    private int _visible;
    private int _popStep;
    private int _version;
    private bool _up;
    private bool _parrotTalking;

    /// <summary>How often Parrot-byte adds a squawk after the Captain (1 in N).</summary>
    public int ParrotEvery { get; set; } = 3;

    public CaptainCorner()
    {
        InitializeComponent();
        BubbleText.Inlines.Add(_shown);
        BubbleText.Inlines.Add(_hidden);
        _bounce.Tick += (_, _) => { _up = !_up; Bob.Y = _up ? -Sprite.Scale : 0; };
        _pop.Tick += OnPopTick;
        _type.Tick += OnTypeTick;
        Loaded += (_, _) => { if (Animate) _bounce.Start(); PlaceTail(); };
        Unloaded += (_, _) => { _bounce.Stop(); _pop.Stop(); _type.Stop(); };
        Sprite.CostumeChanged += PlaceTail;
    }

    private static bool Animate => SystemParameters.ClientAreaAnimation;

    /// <summary>The last words of the Captain (for screenshots and tests).</summary>
    public string LastWords => _captainText;

    /// <summary>
    /// Family rule: the full-body mascot is about 1/4 of the window's inner height, never under 180 px and never over
    /// 300 px, at a whole pixel scale (so the pixels stay sharp).
    /// </summary>
    public static double ScaleFor(double windowHeight, int rows)
    {
        var target = Math.Clamp(windowHeight / 4, 180, 300);
        var scale = Math.Floor(target / rows);
        if (scale * rows < 180) scale = Math.Ceiling(180.0 / rows);
        if (scale * rows > 300) scale = Math.Floor(300.0 / rows);
        return Math.Max(1, scale);
    }

    public void FitTo(double windowHeight)
    {
        var scale = ScaleFor(windowHeight, CaptainArt.BaseHeight);
        if (scale == Sprite.Scale) return;
        Sprite.Scale = scale;
        if (!_up) Bob.Y = 0;
        PlaceTail();
    }

    /// <summary>The Captain speaks. Parrot-byte may add a squawk a few seconds later.</summary>
    public void Say(string text, bool parrotMayTalk = true)
    {
        var version = ++_version;
        _captainText = text;
        Show(text, parrot: false, animate: true);
        if (parrotMayTalk && ParrotEvery > 0 && _random.Next(ParrotEvery) == 0)
            _ = ParrotLaterAsync(version);
    }

    /// <summary>Parrot-byte squawks now (the Captain's words come back after a few seconds).</summary>
    public void Squawk(string? text = null)
    {
        var version = ++_version;
        _ = ParrotNowAsync(version, text ?? PickSquawk());
    }

    private string PickSquawk()
    {
        var holiday = CaptainQuotes.HolidayParrot(HolidayCostume.Current);
        if (holiday is not null && _random.Next(2) == 0) return holiday;
        return CaptainQuotes.Parrot[_random.Next(CaptainQuotes.Parrot.Length)];
    }

    private async Task ParrotLaterAsync(int version)
    {
        await Task.Delay(TimeSpan.FromSeconds(4.5));
        if (version != _version) return;
        await ParrotNowAsync(version, PickSquawk());
    }

    private async Task ParrotNowAsync(int version, string squawk)
    {
        Show(squawk, parrot: true, animate: true);
        await Task.Delay(TimeSpan.FromSeconds(4));
        if (version != _version) return;
        if (_captainText.Length > 0) Show(_captainText, parrot: false, animate: false);
        else Bubble.Visibility = Visibility.Collapsed;
    }

    private void Show(string text, bool parrot, bool animate)
    {
        _pop.Stop();
        _type.Stop();
        _parrotTalking = parrot;
        BubbleFrame.SetResourceReference(Border.BorderBrushProperty, parrot ? "ParrotBrush" : "AccentBrush");
        TailTip.SetResourceReference(Shape.FillProperty, parrot ? "ParrotBrush" : "AccentBrush");
        PlaceTail();
        Bubble.Visibility = Visibility.Visible;
        _text = text.ToUpperInvariant();

        if (!animate || !Animate)
        {
            BubbleScale.ScaleX = BubbleScale.ScaleY = 1;
            SetVisible(_text.Length);
            return;
        }
        SetVisible(0);
        _popStep = 0;
        BubbleScale.ScaleX = BubbleScale.ScaleY = PopSteps[0];
        _pop.Start();
    }

    private void SetVisible(int count)
    {
        _visible = Math.Clamp(count, 0, _text.Length);
        _shown.Text = _text[.._visible];
        _hidden.Text = _text[_visible..];
    }

    /// <summary>Puts the tail above the Captain's mouth, or above Parrot-byte's beak.</summary>
    private void PlaceTail()
    {
        var look = Sprite.Current;
        var pointX = look.OriginX + (_parrotTalking ? CaptainArt.ParrotBeakX : CaptainArt.CaptainMouthX);
        var fromRight = (look.Width - pointX) * Sprite.Scale + Sprite.Margin.Right - Bubble.Margin.Right;
        Tail.Margin = new Thickness(0, -3, Math.Max(6, fromRight - Tail.Width / 2), 0);
    }

    private void OnPopTick(object? sender, EventArgs e)
    {
        _popStep++;
        if (_popStep >= PopSteps.Length)
        {
            _pop.Stop();
            _type.Start();
            return;
        }
        BubbleScale.ScaleX = BubbleScale.ScaleY = PopSteps[_popStep];
    }

    private void OnTypeTick(object? sender, EventArgs e)
    {
        SetVisible(_visible + 2);
        if (_visible >= _text.Length) _type.Stop();
    }
}
