using Liveline.Helpers;
using SkiaSharp;

namespace Liveline.Rendering;

/// <summary>
/// Draws the main line path with optional gradient fill below it.
/// </summary>
public static class LineRenderer
{
    public static void Draw(
        SKCanvas canvas,
        float width, float height,
        double[] yValues,
        double minY, double maxY,
        bool showFill,
        float fillOpacity,
        ChartPalette palette,
        RenderResources res)
    {
        if (yValues.Length < 2) return;

        var (left, right, top, bottom) = GridRenderer.GetChartArea(width, height);
        float chartHeight = bottom - top;
        float chartWidth = right - left;
        double range = maxY - minY;
        if (range <= 0) range = 1;

        var path = res.Line;
        path.Reset();
        float firstX = left;
        float firstY = (float)(bottom - (yValues[0] - minY) / range * chartHeight);
        path.MoveTo(firstX, firstY);

        for (int i = 1; i < yValues.Length; i++)
        {
            float x = left + (float)i / (yValues.Length - 1) * chartWidth;
            float y = (float)(bottom - (yValues[i] - minY) / range * chartHeight);

            float prevX = left + (float)(i - 1) / (yValues.Length - 1) * chartWidth;
            float prevY = (float)(bottom - (yValues[i - 1] - minY) / range * chartHeight);
            float cpOffset = (x - prevX) * 0.3f;

            path.CubicTo(prevX + cpOffset, prevY, x - cpOffset, y, x, y);
        }

        // Gradient fill
        if (showFill)
        {
            var fillPath = res.Area;
            fillPath.Reset();
            fillPath.AddPath(path);
            fillPath.LineTo(right, bottom);
            fillPath.LineTo(firstX, bottom);
            fillPath.Close();

            // Gradient built once at the densest fill; the paint alpha scales it (Weight Whisper)
            const float MaxFillOpacity = 1.5f;
            var denseTop = ColorHelper.WithAlpha(palette.FillTop, (byte)Math.Min(255, palette.FillTop.Alpha * MaxFillOpacity));
            var fillPaint = res.Fill;
            fillPaint.Shader = res.FillShader(denseTop, palette.FillBottom, top, bottom);
            fillPaint.Color = SKColors.White.WithAlpha((byte)Math.Clamp(255 * fillOpacity / MaxFillOpacity, 0, 255));
            canvas.DrawPath(fillPath, fillPaint);
            fillPaint.Shader = null;
        }

        // Line stroke
        var linePaint = res.Stroke;
        linePaint.Color = palette.LineColor;
        linePaint.StrokeWidth = 2.5f;

        canvas.DrawPath(path, linePaint);
    }
}
