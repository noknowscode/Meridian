using SkiaSharp;

namespace Liveline.Rendering;

/// <summary>
/// Skia objects reused across frames (the chart redraws every frame while it animates).
/// Renderers set colours and geometry on these instead of allocating paints, fonts and paths.
/// Owned by one <see cref="LivelineChartCanvas"/>; dispose with it.
/// </summary>
public sealed class RenderResources : IDisposable
{
    private static SKTypeface? _serifTypeface;
    private static SKTypeface? _sansTypeface;
    private static SKTypeface? _sansBoldTypeface;

    public static SKTypeface SerifTypeface => _serifTypeface ??= LoadSerifTypeface();
    public static SKTypeface SansTypeface => _sansTypeface ??= SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal) ?? SKTypeface.Default;
    public static SKTypeface SansBoldTypeface => _sansBoldTypeface ??= SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;

    private static SKTypeface LoadSerifTypeface()
    {
        // Instrument Serif ships in the host app's font assets; fall back to a system serif
        var fontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Instrument_Serif", "InstrumentSerif-Regular.ttf");
        if (File.Exists(fontPath))
            return SKTypeface.FromFile(fontPath);
        return SKTypeface.FromFamilyName("Georgia") ?? SKTypeface.Default;
    }

    public SKPaint Fill { get; } = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    public SKPaint Stroke { get; } = new()
    {
        IsAntialias = true,
        Style = SKPaintStyle.Stroke,
        StrokeCap = SKStrokeCap.Round,
        StrokeJoin = SKStrokeJoin.Round,
    };
    public SKPaint Text { get; } = new() { IsAntialias = true };

    /// <summary>Dashed hairline; the dash effect is swapped between the cached patterns below.</summary>
    public SKPaint Dashed { get; } = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1f };
    public SKPathEffect Dash4 { get; } = SKPathEffect.CreateDash([4f, 4f], 0);
    public SKPathEffect Dash6x4 { get; } = SKPathEffect.CreateDash([6f, 4f], 0);

    public SKFont AxisFont { get; } = new(SansTypeface, 11f);
    public SKFont SmallFont { get; } = new(SansTypeface, 9f);
    public SKFont TinyFont { get; } = new(SansTypeface, 8f);
    public SKFont MessageFont { get; } = new(SansTypeface, 14f);
    public SKFont BadgeFont { get; } = new(SansBoldTypeface, 12f);
    public SKFont ValueFont { get; } = new(SerifTypeface, 13f) { Embolden = true };

    public SKPath Line { get; } = new();
    public SKPath Area { get; } = new();

    private SKShader? _fillShader;
    private (SKColor Top, SKColor Bottom, float Y0, float Y1) _fillShaderKey;

    /// <summary>Vertical gradient for area fills, rebuilt only when its colours or extent change.</summary>
    public SKShader FillShader(SKColor top, SKColor bottom, float y0, float y1)
    {
        var key = (top, bottom, y0, y1);
        if (_fillShader is null || _fillShaderKey != key)
        {
            _fillShader?.Dispose();
            _fillShader = SKShader.CreateLinearGradient(
                new SKPoint(0, y0), new SKPoint(0, y1),
                [top, bottom], null, SKShaderTileMode.Clamp);
            _fillShaderKey = key;
        }
        return _fillShader;
    }

    public void Dispose()
    {
        _fillShader?.Dispose();
        Fill.Dispose();
        Stroke.Dispose();
        Text.Dispose();
        Dashed.Dispose();
        Dash4.Dispose();
        Dash6x4.Dispose();
        AxisFont.Dispose();
        SmallFont.Dispose();
        TinyFont.Dispose();
        MessageFont.Dispose();
        BadgeFont.Dispose();
        ValueFont.Dispose();
        Line.Dispose();
        Area.Dispose();
    }
}
