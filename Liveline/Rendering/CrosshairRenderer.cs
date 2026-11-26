using Liveline.Helpers;
using SkiaSharp;

namespace Liveline.Rendering;

/// <summary>
/// Draws an interactive crosshair, snapping to the nearest data point
/// with a tooltip pill showing the value and a date label above.
/// </summary>
public static class CrosshairRenderer
{
    public static void Draw(
        SKCanvas canvas,
        float width, float height,
        double[] yValues,
        DateTimeOffset[] times,
        double minY, double maxY,
        float crosshairX,
        ChartPalette palette,
        RenderResources res)
    {
        if (yValues.Length < 2 || float.IsNaN(crosshairX)) return;

        var (left, right, top, bottom) = GridRenderer.GetChartArea(width, height);
        float chartWidth = right - left;
        float chartHeight = bottom - top;
        double range = maxY - minY;
        if (range <= 0) range = 1;

        // Clamp crosshair to chart area
        crosshairX = Math.Clamp(crosshairX, left, right);

        // Find nearest data point
        float closestDist = float.MaxValue;
        int closestIdx = 0;
        for (int i = 0; i < yValues.Length; i++)
        {
            float px = left + (float)i / (yValues.Length - 1) * chartWidth;
            float dist = Math.Abs(px - crosshairX);
            if (dist < closestDist)
            {
                closestDist = dist;
                closestIdx = i;
            }
        }

        float pointX = left + (float)closestIdx / (yValues.Length - 1) * chartWidth;
        float pointY = (float)(bottom - (yValues[closestIdx] - minY) / range * chartHeight);

        bool isSnapped = closestDist < 18;
        float drawX = isSnapped ? pointX : crosshairX;

        // Vertical crosshair line (dashed)
        var linePaint = res.Dashed;
        linePaint.Color = palette.Outline;
        linePaint.PathEffect = res.Dash4;
        canvas.DrawLine(drawX, top, drawX, bottom, linePaint);

        // Glow ring around nearest point
        var fill = res.Fill;
        fill.Color = ColorHelper.WithAlpha(palette.LineColor, 20);
        canvas.DrawCircle(pointX, pointY, 10f, fill);

        // Data point dot (larger when snapped)
        fill.Color = palette.LineColor;
        canvas.DrawCircle(pointX, pointY, isSnapped ? 4f : 1.5f, fill);

        // ── Tooltip pill (date + value stacked, white bg) ──
        bool hasTime = times.Length > closestIdx;
        var value = yValues[closestIdx];
        string valueText = value >= 10000 ? $"${value:N0}" : $"${value:N2}";
        string? dateText = hasTime ? times[closestIdx].ToString("MMM d") : null;

        var valueFont = res.ValueFont;
        var dateFont = res.TinyFont;
        float valueWidth = valueFont.MeasureText(valueText);
        float dateWidth = dateText != null ? dateFont.MeasureText(dateText) : 0;
        float contentWidth = Math.Max(valueWidth, dateWidth);

        float pillPadH = 14f;
        float pillPadV = 10f;
        float lineSpacing = dateText != null ? 19f : 0f;
        float pillWidth = contentWidth + pillPadH * 2;
        float pillHeight = (dateText != null ? 36f : 22f) + pillPadV;
        float pillX = pointX - pillWidth / 2;
        float pillY = pointY - pillHeight - 10;

        // Flip below point if too high
        if (pillY < top) pillY = pointY + 14;

        // Clamp within chart bounds
        pillX = Math.Clamp(pillX, left, right - pillWidth);

        // Surface pill with a hairline border
        fill.Color = palette.Surface;
        canvas.DrawRoundRect(pillX, pillY, pillWidth, pillHeight, 6, 6, fill);

        var border = res.Stroke;
        border.Color = ColorHelper.WithAlpha(palette.Outline, (byte)(palette.Outline.Alpha * 20 / 35));
        border.StrokeWidth = 1f;
        canvas.DrawRoundRect(pillX, pillY, pillWidth, pillHeight, 6, 6, border);

        // Date (top line, muted)
        float textY = pillY + pillPadV;
        if (dateText != null)
        {
            textY += 9f;
            var datePaint = res.Text;
            datePaint.Color = ColorHelper.WithAlpha(palette.Text, 160);
            canvas.DrawText(dateText, pillX + pillPadH, textY, SKTextAlign.Left, dateFont, datePaint);
            textY += lineSpacing;
        }
        else
        {
            textY += 13f;
        }

        // Value (bottom line, serif, emboldened font)
        var valuePaint = res.Text;
        valuePaint.Color = palette.Text;
        canvas.DrawText(valueText, pillX + pillPadH, textY, SKTextAlign.Left, valueFont, valuePaint);
    }
}
