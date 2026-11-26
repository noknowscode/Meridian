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
    /// Derives chart palette colors from a single base color.
    /// </summary>
    public static ChartPalette DerivePalette(string hexColor, bool isDark)
    {
        var baseColor = ParseHex(hexColor);
        var (_, _, l) = ToHsl(baseColor);

        var lineColor = baseColor;
        var fillTop = WithAlpha(baseColor, 80);
        var fillBottom = WithAlpha(baseColor, 0);

        SKColor background, textDim;
        if (isDark)
        {
            background = new SKColor(17, 17, 17);
            textDim = new SKColor(255, 255, 255, 100);
        }
        else
        {
            background = new SKColor(255, 255, 255);
            textDim = new SKColor(0, 0, 0, 100);
        }

        var badgeBg = baseColor;
        var badgeText = l > 0.55f ? new SKColor(0, 0, 0, 230) : new SKColor(255, 255, 255, 240);

        return new ChartPalette(
            lineColor, fillTop, fillBottom,
            background, textDim,
            badgeBg, badgeText);
    }
}

public record ChartPalette(
    SKColor LineColor,
    SKColor FillTop,
    SKColor FillBottom,
    SKColor Background,
    SKColor TextDim,
    SKColor BadgeBg,
    SKColor BadgeText);
