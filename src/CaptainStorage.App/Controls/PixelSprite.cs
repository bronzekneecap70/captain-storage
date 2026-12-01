using System.Windows;
using System.Windows.Media;
using CaptainStorage.App.Art;
using CaptainStorage.App.Services;
using CaptainStorage.Core;

namespace CaptainStorage.App.Controls;

/// <summary>
/// Draws Captain Gigabeard (with Parrot-byte) at a whole-number scale, so the pixels stay sharp.
/// Near a holiday he wears his costume (see <see cref="HolidayCostume"/>).
/// </summary>
public sealed class PixelSprite : FrameworkElement
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(PixelSprite),
        new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }

    private sealed record Built(SpriteLook Look, Dictionary<char, StreamGeometry> Layers);

    private static readonly Dictionary<Holiday, Built> Cache = new();
    private static readonly Dictionary<int, Brush> Brushes = new();

    public static SpriteLook LookFor(Holiday holiday) => holiday switch
    {
        Holiday.Halloween => CaptainArt.Halloween,
        Holiday.Christmas => CaptainArt.Christmas,
        Holiday.NewYear => CaptainArt.NewYear,
        Holiday.Valentine => CaptainArt.Valentine,
        Holiday.StPatrick => CaptainArt.StPatrick,
        Holiday.Easter => CaptainArt.Easter,
        Holiday.July4 => CaptainArt.July4,
        Holiday.Thanksgiving => CaptainArt.Thanksgiving,
        _ => CaptainArt.Normal,
    };

    private static Built BuiltFor(Holiday holiday)
    {
        if (Cache.TryGetValue(holiday, out var built)) return built;
        var look = LookFor(holiday);
        built = new Built(look, BuildLayers(look.Rows));
        Cache[holiday] = built;
        return built;
    }

    public SpriteLook Current => BuiltFor(HolidayCostume.Current).Look;

    /// <summary>Raised after the costume changes, so the corner can move the bubble tails.</summary>
    public event Action? CostumeChanged;

    public PixelSprite()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        Loaded += (_, _) => HolidayCostume.Changed += OnCostumeChanged;
        Unloaded += (_, _) => HolidayCostume.Changed -= OnCostumeChanged;
    }

    private void OnCostumeChanged()
    {
        InvalidateMeasure();
        InvalidateVisual();
        CostumeChanged?.Invoke();
    }

    protected override Size MeasureOverride(Size available) => new(Current.Width * Scale, Current.Height * Scale);

    protected override void OnRender(DrawingContext dc)
    {
        var built = BuiltFor(HolidayCostume.Current);
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        foreach (var (c, geometry) in built.Layers)
            if (CaptainArt.Colors.TryGetValue(c, out var rgb)) dc.DrawGeometry(BrushFor(rgb), null, geometry);
        dc.Pop();
    }

    private static Brush BrushFor(int rgb)
    {
        if (Brushes.TryGetValue(rgb, out var brush)) return brush;
        brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        Brushes[rgb] = brush;
        return brush;
    }

    /// <summary>One geometry per color, one rectangle per run of same-colored pixels (built once per costume).</summary>
    private static Dictionary<char, StreamGeometry> BuildLayers(string[] rows)
    {
        var contexts = new Dictionary<char, (StreamGeometry G, StreamGeometryContext Ctx)>();
        for (var y = 0; y < rows.Length; y++)
        {
            var row = rows[y];
            var x = 0;
            while (x < row.Length)
            {
                var c = row[x];
                if (c == '.') { x++; continue; }
                var run = 1;
                while (x + run < row.Length && row[x + run] == c) run++;
                if (!contexts.TryGetValue(c, out var entry))
                {
                    var g = new StreamGeometry();
                    entry = (g, g.Open());
                    contexts[c] = entry;
                }
                entry.Ctx.BeginFigure(new Point(x, y), true, true);
                entry.Ctx.PolyLineTo(new[] { new Point(x + run, y), new Point(x + run, y + 1), new Point(x, y + 1) }, false, false);
                x += run;
            }
        }
        var result = new Dictionary<char, StreamGeometry>();
        foreach (var (c, (g, ctx)) in contexts)
        {
            ctx.Close();
            g.Freeze();
            result[c] = g;
        }
        return result;
    }
}
