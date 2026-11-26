using Liveline.Helpers;
using SkiaSharp;

namespace Liveline.Rendering;

/// <summary>
/// Draws a dashed horizontal reference line at the user's average cost basis.
/// </summary>
public static class BaselineRenderer
{
    public static void Draw(SKCanvas canvas, float width, float height,
        float baselineValue, string label, double minY, double maxY, ChartPalette palette, RenderResources res)
    {
        var (left, right, top, bottom) = GridRenderer.GetChartArea(width, height);
        float chartHeight = bottom - top;
        double range = maxY - minY;
        if (range <= 0) return;

        float y = (float)(bottom - (baselineValue - minY) / range * chartHeight);
        y = Math.Clamp(y, top, bottom);

        // Dashed line - use the line color at 30% opacity
        var linePaint = res.Dashed;
        linePaint.Color = ColorHelper.WithAlpha(palette.LineColor, 80);
        linePaint.PathEffect = res.Dash6x4;
        canvas.DrawLine(left, y, right, y, linePaint);

        // Label ("Avg $XXX.XX", formatted once by the canvas) just above the line at the right edge
        var textFont = res.SmallFont;
        var textPaint = res.Text;
        textPaint.Color = ColorHelper.WithAlpha(palette.LineColor, 140);

        float textWidth = textFont.MeasureText(label);
        canvas.DrawText(label, right - textWidth, y - 6f, SKTextAlign.Left, textFont, textPaint);
    }
}
