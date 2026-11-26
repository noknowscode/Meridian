using Meridian.Helpers;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace Meridian.Controls;

public sealed class RevenueBarChartControl : ThemedCanvas
{
	private SKColor _gain;
	private readonly SKPaint _barPaint = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
	private readonly SKPaint _textPaint = new() { IsAntialias = true };
	private readonly SKFont _textFont = new(SKTypeface.Default, 9f);

	public static readonly DependencyProperty FinancialsProperty =
		DependencyProperty.Register(nameof(Financials), typeof(IEnumerable<Financial>),
			typeof(RevenueBarChartControl), new PropertyMetadata(null, OnDataChanged));

	public IEnumerable<Financial>? Financials
	{
		get => (IEnumerable<Financial>?)GetValue(FinancialsProperty);
		set => SetValue(FinancialsProperty, value);
	}

	private IReadOnlyList<Financial> _items = [];

	private float _animationProgress = 1f;

	private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var ctrl = (RevenueBarChartControl)d;
		ctrl._items = e.NewValue as IReadOnlyList<Financial> ?? (e.NewValue as IEnumerable<Financial>)?.ToList() ?? [];
		ctrl._animationProgress = 1f;
		ctrl.Invalidate();
	}

	protected override void ApplyTheme()
	{
		_gain = ThemeLookup.Sk(this, "MeridianGainColor");
		_textPaint.Color = ThemeLookup.Sk(this, "MeridianChartLabelColor");
	}

	public RevenueBarChartControl()
	{
		PaintSurface += OnPaintSurface;
	}

	private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
	{
		var canvas = e.Surface.Canvas;
		canvas.Clear(SKColors.Transparent);

		var items = _items;
		if (items.Count == 0)
			return;

		var info = e.Info;
		var maxRev = items.Max(f => f.RevenueNum);
		if (maxRev <= 0) return;

		var count = items.Count;
		var gap = 8f;
		var maxBarWidth = 48f;
		var totalGap = (count - 1) * gap;
		var availableWidth = info.Width - totalGap;
		var barWidth = Math.Min(maxBarWidth, availableWidth / count);
		var totalBarsWidth = count * barWidth + totalGap;
		var startX = (info.Width - totalBarsWidth) / 2f;
		var maxBarHeight = info.Height - 20f; // leave room for labels

		var barPaint = _barPaint;

		for (var i = 0; i < count; i++)
		{
			var item = items[i];
			var pct = (float)(item.RevenueNum / maxRev);
			var barHeight = pct * maxBarHeight * _animationProgress;
			if (barHeight < 2f) barHeight = 2f;

			var x = startX + i * (barWidth + gap);
			var y = info.Height - 16f - barHeight;

			// Latest bar (last) = 0.85 opacity, older = 0.3
			barPaint.Color = _gain.WithAlpha((byte)(i == count - 1 ? 217 : 77));
			canvas.DrawRoundRect(new SKRect(x, y, x + barWidth, info.Height - 16f), 6f, 6f, barPaint);

			// Year label below
			var label = item.Period.Length > 4 ? item.Period[..4] : item.Period;
			canvas.DrawText(label, x + barWidth / 2f, info.Height - 2f, SKTextAlign.Center, _textFont, _textPaint);
		}
	}
}
