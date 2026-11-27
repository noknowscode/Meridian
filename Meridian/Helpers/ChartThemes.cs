using Liveline;
using Liveline.Models;

namespace Meridian.Helpers;

/// <summary>
/// Builds the Liveline theme for a chart from the app's resources and the chart's ActualTheme.
/// In XAML, bind <c>helpers:ChartThemes.IsPositive</c> on a <see cref="LivelineChart"/>: the line takes
/// the gain or loss colour and the theme is rebuilt whenever the chart's theme changes.
/// </summary>
public static class ChartThemes
{
    public static readonly DependencyProperty IsPositiveProperty =
        DependencyProperty.RegisterAttached("IsPositive", typeof(object), typeof(ChartThemes),
            new PropertyMetadata(null, OnIsPositiveChanged));

    private static readonly DependencyProperty IsTrackedProperty =
        DependencyProperty.RegisterAttached("IsTracked", typeof(bool), typeof(ChartThemes), new PropertyMetadata(false));

    public static object? GetIsPositive(DependencyObject d) => d.GetValue(IsPositiveProperty);
    public static void SetIsPositive(DependencyObject d, object? value) => d.SetValue(IsPositiveProperty, value);

    private static void OnIsPositiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not LivelineChart chart) return;
        if (!(bool)chart.GetValue(IsTrackedProperty))
        {
            chart.SetValue(IsTrackedProperty, true);
            chart.ActualThemeChanged += (s, _) => Apply((LivelineChart)s);
        }
        Apply(chart);
    }

    private static void Apply(LivelineChart chart) =>
        chart.Theme = For(chart, GetIsPositive(chart) is not false);

    public static LivelineTheme For(FrameworkElement chart, bool isPositive) => new()
    {
        Color = Hex(ThemeLookup.Color(chart, isPositive ? "MeridianGainColor" : "MeridianLossColor")),
        IsDark = chart.ActualTheme == ElementTheme.Dark,
        Background = Hex(ThemeLookup.Color(chart, "SurfaceColor")),
        Text = Hex(ThemeLookup.Color(chart, "OnSurfaceColor")),
        TextDim = Hex(ThemeLookup.Color(chart, "MeridianChartLabelColor")),
        Surface = Hex(ThemeLookup.Color(chart, "SurfaceColor")),
    };

    private static string Hex(Windows.UI.Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
}
