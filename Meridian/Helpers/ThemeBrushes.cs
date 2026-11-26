using Microsoft.UI.Xaml.Shapes;

namespace Meridian.Helpers;

/// <summary>
/// Theme-following brushes chosen at runtime. Set a resource key (from a binding with a key
/// converter, or from code-behind for selection and hover) and the brush is resolved for the
/// element's ActualTheme and re-resolved whenever the theme changes. "Transparent" is accepted.
/// </summary>
public static class ThemeBrushes
{
    public static readonly DependencyProperty ForegroundKeyProperty = Register("ForegroundKey");
    public static readonly DependencyProperty BackgroundKeyProperty = Register("BackgroundKey");
    public static readonly DependencyProperty BorderBrushKeyProperty = Register("BorderBrushKey");
    public static readonly DependencyProperty FillKeyProperty = Register("FillKey");

    private static readonly DependencyProperty IsTrackedProperty =
        DependencyProperty.RegisterAttached("IsTracked", typeof(bool), typeof(ThemeBrushes), new PropertyMetadata(false));

    public static string? GetForegroundKey(DependencyObject d) => (string?)d.GetValue(ForegroundKeyProperty);
    public static void SetForegroundKey(DependencyObject d, string? value) => d.SetValue(ForegroundKeyProperty, value);
    public static string? GetBackgroundKey(DependencyObject d) => (string?)d.GetValue(BackgroundKeyProperty);
    public static void SetBackgroundKey(DependencyObject d, string? value) => d.SetValue(BackgroundKeyProperty, value);
    public static string? GetBorderBrushKey(DependencyObject d) => (string?)d.GetValue(BorderBrushKeyProperty);
    public static void SetBorderBrushKey(DependencyObject d, string? value) => d.SetValue(BorderBrushKeyProperty, value);
    public static string? GetFillKey(DependencyObject d) => (string?)d.GetValue(FillKeyProperty);
    public static void SetFillKey(DependencyObject d, string? value) => d.SetValue(FillKeyProperty, value);

    private static DependencyProperty Register(string name) =>
        DependencyProperty.RegisterAttached(name, typeof(string), typeof(ThemeBrushes), new PropertyMetadata(null, OnKeyChanged));

    private static void OnKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;

        if (!(bool)element.GetValue(IsTrackedProperty))
        {
            element.SetValue(IsTrackedProperty, true);
            element.ActualThemeChanged += (s, _) => Apply((FrameworkElement)s);
        }
        Apply(element);
    }

    private static void Apply(FrameworkElement element)
    {
        if (GetForegroundKey(element) is { Length: > 0 } fg)
        {
            var brush = Resolve(element, fg);
            switch (element)
            {
                case TextBlock tb: tb.Foreground = brush; break;
                case Control c: c.Foreground = brush; break;
                case ContentPresenter cp: cp.Foreground = brush; break;
            }
        }

        if (GetBackgroundKey(element) is { Length: > 0 } bg)
        {
            var brush = Resolve(element, bg);
            switch (element)
            {
                case Border b: b.Background = brush; break;
                case Panel p: p.Background = brush; break;
                case Control c: c.Background = brush; break;
            }
        }

        if (GetBorderBrushKey(element) is { Length: > 0 } bb)
        {
            var brush = Resolve(element, bb);
            switch (element)
            {
                case Border b: b.BorderBrush = brush; break;
                case Grid g: g.BorderBrush = brush; break;
                case StackPanel sp: sp.BorderBrush = brush; break;
                case Control c: c.BorderBrush = brush; break;
            }
        }

        if (GetFillKey(element) is { Length: > 0 } fill && element is Shape shape)
        {
            shape.Fill = Resolve(element, fill);
        }
    }

    private static readonly SolidColorBrush TransparentBrush = new(Microsoft.UI.Colors.Transparent);

    private static Brush Resolve(FrameworkElement element, string key) =>
        key == "Transparent" ? TransparentBrush : ThemeLookup.Brush(element, key);
}
