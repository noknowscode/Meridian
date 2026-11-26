using Liveline.Models;

namespace Meridian.Helpers;

/// <summary>Builds the Liveline theme for a chart from the app's resources and the chart's ActualTheme.</summary>
public static class ChartThemes
{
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
