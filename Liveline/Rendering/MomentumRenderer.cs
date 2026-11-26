using Liveline.Helpers;
using Liveline.Models;
using SkiaSharp;

namespace Liveline.Rendering;

/// <summary>
/// Draws a live dot at the last data point with a directional arrow.
/// Green for up, red for down, grey for flat.
/// </summary>
public static class MomentumRenderer
{
    private const float DotRadius = 5f;

    public static void Draw(
        SKCanvas canvas,
        float width, float height,
        double[] yValues,
        double minY, double maxY,
        MomentumDirection direction,
        ChartPalette palette,
        RenderResources res)
    {
        if (yValues.Length < 2) return;

        var (_, right, top, bottom) = GridRenderer.GetChartArea(width, height);
        float chartHeight = bottom - top;
        double range = maxY - minY;
        if (range <= 0) range = 1;

        // Live dot at last data point
        float dotX = right;
        float dotY = (float)(bottom - (yValues[^1] - minY) / range * chartHeight);
        dotY = Math.Clamp(dotY, top, bottom);

        // Outer glow ring
        var paint = res.Fill;
        paint.Color = ColorHelper.WithAlpha(palette.LineColor, 50);
        canvas.DrawCircle(dotX, dotY, DotRadius + 4f, paint);

        // Solid dot
        paint.Color = palette.LineColor;
        canvas.DrawCircle(dotX, dotY, DotRadius, paint);

        // Specular highlight
        paint.Color = new SKColor(255, 255, 255, 120);
        canvas.DrawCircle(dotX - 1.5f, dotY - 1.5f, 2f, paint);

    }
}
