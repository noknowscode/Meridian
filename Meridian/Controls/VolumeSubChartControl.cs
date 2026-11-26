using Meridian.Helpers;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace Meridian.Controls;

public sealed class VolumeSubChartControl : ThemedCanvas
{
	private SKColor _accent;
	private SKColor _muted;
	private SKColor _highlight;

	private readonly SKPaint _barPaint = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
	private readonly SKPaint _textPaint = new() { IsAntialias = true };
	private readonly SKPaint _bgPaint = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
	private readonly SKPaint _borderPaint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };
	private readonly SKFont _textFont = new();

	private double _pointerX = -1;

	public static readonly DependencyProperty ValuesProperty =
		DependencyProperty.Register(nameof(Values), typeof(IList<decimal>),
			typeof(VolumeSubChartControl), new PropertyMetadata(null, OnDataChanged));

	public IList<decimal>? Values
	{
		get => (IList<decimal>?)GetValue(ValuesProperty);
		set => SetValue(ValuesProperty, value);
	}

	private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
		=> ((VolumeSubChartControl)d).Invalidate();

	protected override void ApplyTheme()
	{
		_accent = ThemeLookup.Sk(this, "MeridianAccentColor");
		_muted = ThemeLookup.Sk(this, "MeridianChartMutedColor");
		_highlight = ThemeLookup.Sk(this, "MeridianGainColor");
		_textPaint.Color = ThemeLookup.Sk(this, "OnSurfaceColor");
		_bgPaint.Color = ThemeLookup.Sk(this, "SurfaceColor").WithAlpha(0xF0);
		_borderPaint.Color = ThemeLookup.Sk(this, "OutlineVariantColor");
	}

	public VolumeSubChartControl()
	{
		PaintSurface += OnPaintSurface;
		PointerMoved += OnPointerMoved;
		PointerExited += OnPointerExited;
	}

	private void OnPointerMoved(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		_pointerX = e.GetCurrentPoint(this).Position.X;
		Invalidate();
	}

	private void OnPointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		_pointerX = -1;
		Invalidate();
	}

	private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
	{
		var canvas = e.Surface.Canvas;
		canvas.Clear(SKColors.Transparent);

		var values = Values;
		if (values is null || values.Count == 0)
			return;

		var info = e.Info;
		var maxVal = 0m;
		for (var i = 0; i < values.Count; i++) maxVal = Math.Max(maxVal, values[i]);
		if (maxVal <= 0) return;

		var count = values.Count;
		var barWidth = Math.Max(2f, (info.Width - (count - 1) * 2f) / count);
		var recentThreshold = (int)(count * 0.75);
		var scaleX = ActualWidth > 0 ? info.Width / (float)ActualWidth : 1f;

		// Determine hovered bar index
		var hoveredIndex = -1;
		if (_pointerX >= 0)
		{
			var skPointerX = (float)_pointerX * scaleX;
			hoveredIndex = (int)(skPointerX / (barWidth + 2f));
			if (hoveredIndex < 0 || hoveredIndex >= count) hoveredIndex = -1;
		}

		var paint = _barPaint;

		for (var i = 0; i < count; i++)
		{
			var barHeight = (float)(values[i] / maxVal) * (info.Height - 4f);
			if (barHeight < 1f) barHeight = 1f;

			var x = i * (barWidth + 2f);
			var y = info.Height - barHeight;

			if (i == hoveredIndex)
				paint.Color = _highlight;
			else
				paint.Color = i >= recentThreshold ? _accent : _muted;

			canvas.DrawRoundRect(new SKRect(x, y, x + barWidth, info.Height), 2f, 2f, paint);
		}

		// Draw tooltip for hovered bar
		if (hoveredIndex >= 0 && hoveredIndex < count)
		{
			var val = values[hoveredIndex];
			var text = FormatValue(val);

			var textPaint = _textPaint;
			var textFont = _textFont;
			textFont.Size = 10 * scaleX;

			textFont.MeasureText(text, out var textBounds, textPaint);

			var barX = hoveredIndex * (barWidth + 2f) + barWidth / 2f;
			var barY = info.Height - (float)(values[hoveredIndex] / maxVal) * (info.Height - 4f);

			// Position tooltip above the bar
			var tooltipX = barX - textBounds.Width / 2f;
			var tooltipY = barY - 10;

			// Clamp to canvas bounds
			tooltipX = Math.Clamp(tooltipX, 4, info.Width - textBounds.Width - 4);
			if (tooltipY < textBounds.Height + 8) tooltipY = barY + textBounds.Height + 8;

			// Background pill
			var pillPadH = 6f * scaleX;
			var pillPadV = 3f * scaleX;
			var pillRect = new SKRect(
				tooltipX - pillPadH,
				tooltipY - textBounds.Height - pillPadV,
				tooltipX + textBounds.Width + pillPadH,
				tooltipY + pillPadV
			);

			var pillRadius = 4f * scaleX;
			canvas.DrawRoundRect(pillRect, pillRadius, pillRadius, _bgPaint);

			_borderPaint.StrokeWidth = scaleX;
			canvas.DrawRoundRect(pillRect, pillRadius, pillRadius, _borderPaint);

			canvas.DrawText(text, tooltipX, tooltipY, SKTextAlign.Left, textFont, textPaint);
		}
	}

	private static string FormatValue(decimal val)
	{
		if (val >= 1_000_000) return $"{val / 1_000_000:N1}M";
		if (val >= 1_000) return $"{val / 1_000:N1}K";
		return $"{val:N0}";
	}
}
