using Meridian.Helpers;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace Meridian.Controls;

public sealed class SparklineControl : ThemedCanvas
{
    public static readonly DependencyProperty PointsProperty =
        DependencyProperty.Register(nameof(Points), typeof(IList<double>),
            typeof(SparklineControl), new PropertyMetadata(null, OnDataChanged));

    public static readonly DependencyProperty IsPositiveProperty =
        DependencyProperty.Register(nameof(IsPositive), typeof(bool),
            typeof(SparklineControl), new PropertyMetadata(true, OnDataChanged));

    public IList<double>? Points
    {
        get => (IList<double>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public bool IsPositive
    {
        get => (bool)GetValue(IsPositiveProperty);
        set => SetValue(IsPositiveProperty, value);
    }

    private SKColor _gain;
    private SKColor _loss;

    private readonly SKPaint _strokePaint = new()
    {
        IsAntialias = true,
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1.5f,
        StrokeCap = SKStrokeCap.Round,
        StrokeJoin = SKStrokeJoin.Round,
    };
    private readonly SKPaint _fillPaint = new() { IsAntialias = true };
    private readonly SKPath _linePath = new();
    private readonly SKPath _areaPath = new();

    // Shader is rebuilt only when what it depends on changes
    private (bool Positive, int Height, SKColor Color) _shaderKey;

    private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((SparklineControl)d).Invalidate();

    public SparklineControl()
    {
        PaintSurface += OnPaintSurface;
        Width = 72;
        Height = 30;
    }

    protected override void ApplyTheme()
    {
        _gain = ThemeLookup.Sk(this, "MeridianGainColor");
        _loss = ThemeLookup.Sk(this, "MeridianLossColor");
    }

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        var points = Points;
        if (points is null || points.Count < 2) return;

        var w = e.Info.Width;
        var h = e.Info.Height;
        if (w <= 0 || h <= 0) return;

        var padding = 2f;
        var isPositive = IsPositive;
        var color = isPositive ? _gain : _loss;
        _strokePaint.Color = color;

        var key = (isPositive, h, color);
        if (_shaderKey != key || _fillPaint.Shader is null)
        {
            _fillPaint.Shader?.Dispose();
            _fillPaint.Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(0, h),
                [color.WithAlpha(50), color.WithAlpha(0)],
                SKShaderTileMode.Clamp);
            _shaderKey = key;
        }

        var min = double.MaxValue;
        var max = double.MinValue;
        for (var i = 0; i < points.Count; i++)
        {
            min = Math.Min(min, points[i]);
            max = Math.Max(max, points[i]);
        }
        var range = max - min;
        if (range == 0) range = 1;

        _linePath.Reset();
        for (var i = 0; i < points.Count; i++)
        {
            var x = padding + (float)i / (points.Count - 1) * (w - padding * 2);
            var y = padding + (float)(h - padding * 2 - (points[i] - min) / range * (h - padding * 2));
            if (i == 0) _linePath.MoveTo(x, y);
            else _linePath.LineTo(x, y);
        }

        _areaPath.Reset();
        _areaPath.AddPath(_linePath);
        _areaPath.LineTo(w - padding, h);
        _areaPath.LineTo(padding, h);
        _areaPath.Close();

        canvas.DrawPath(_areaPath, _fillPaint);
        canvas.DrawPath(_linePath, _strokePaint);
    }
}
