using Liveline.Models;
using SkiaSharp;

namespace Liveline.Helpers;

/// <summary>
/// Derives a full chart palette from a single hex color using HSL manipulation.
/// </summary>
public static class ColorHelper
{
    public static SKColor ParseHex(string hex)
    {
        if (string.IsNullOrEmpty(hex))
            return new SKColor(76, 175, 80);

        hex = hex.TrimStart('#');

        if (hex.Length == 6)
        {
            byte r = Convert.ToByte(hex.Substring(0, 2), 16);
            byte g = Convert.ToByte(hex.Substring(2, 2), 16);
            byte b = Convert.ToByte(hex.Substring(4, 2), 16);
            return new SKColor(r, g, b);
        }

        if (hex.Length == 8)
        {
            byte a = Convert.ToByte(hex.Substring(0, 2), 16);
            byte r = Convert.ToByte(hex.Substring(2, 2), 16);
            byte g = Convert.ToByte(hex.Substring(4, 2), 16);
            byte b = Convert.ToByte(hex.Substring(6, 2), 16);
            return new SKColor(r, g, b, a);
        }

        return new SKColor(76, 175, 80);
    }

    public static (float H, float S, float L) ToHsl(SKColor color)
    {
        float r = color.Red / 255f;
        float g = color.Green / 255f;
        float b = color.Blue / 255f;

        float max = Math.Max(r, Math.Max(g, b));
        float min = Math.Min(r, Math.Min(g, b));
        float l = (max + min) / 2f;
        float h = 0f, s = 0f;

        if (max != min)
        {
            float d = max - min;
            s = l > 0.5f ? d / (2f - max - min) : d / (max + min);

            if (max == r)
                h = (g - b) / d + (g < b ? 6f : 0f);
            else if (max == g)
                h = (b - r) / d + 2f;
            else
                h = (r - g) / d + 4f;

            h /= 6f;
        }

        return (h * 360f, s, l);
    }

    public static SKColor WithAlpha(SKColor color, byte alpha)
        => new(color.Red, color.Green, color.Blue, alpha);

    /// <summary>
    /// Derives the chart palette from the theme: the line colours from <see cref="LivelineTheme.Color"/>,
    /// the surface colours from the explicit theme values or the light/dark defaults.
    /// </summary>
    public static ChartPalette DerivePalette(LivelineTheme? theme, bool isDark)
    {
        var baseColor = ParseHex(theme?.Color ?? "#4CAF50");
        var (_, _, l) = ToHsl(baseColor);

        SKColor Pick(string? hex, SKColor fallback) => string.IsNullOrEmpty(hex) ? fallback : ParseHex(hex);

        var text = Pick(theme?.Text, isDark ? new SKColor(242, 237, 227) : new SKColor(26, 26, 46));
        var textDim = Pick(theme?.TextDim, isDark ? new SKColor(255, 255, 255, 100) : new SKColor(0, 0, 0, 100));
        var surface = Pick(theme?.Surface, isDark ? new SKColor(28, 38, 33) : new SKColor(255, 255, 255));
        var outline = Pick(theme?.Outline, isDark ? new SKColor(255, 255, 255, 40) : new SKColor(0, 0, 0, 35));

        return new ChartPalette(
            LineColor: baseColor,
            FillTop: WithAlpha(baseColor, 80),
            FillBottom: WithAlpha(baseColor, 0),
            Background: Pick(theme?.Background, SKColors.Transparent),
            Text: text,
            TextDim: textDim,
            Surface: WithAlpha(surface, 240),
            Outline: outline,
            BadgeBg: baseColor,
            BadgeText: l > 0.55f ? new SKColor(0, 0, 0, 230) : new SKColor(255, 255, 255, 240));
    }
}

public record ChartPalette(
    SKColor LineColor,
    SKColor FillTop,
    SKColor FillBottom,
    SKColor Background,
    SKColor Text,
    SKColor TextDim,
    SKColor Surface,
    SKColor Outline,
    SKColor BadgeBg,
    SKColor BadgeText);
