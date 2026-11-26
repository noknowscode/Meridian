using SkiaSharp.Views.Windows;

namespace Meridian.Controls;

/// <summary>
/// Skia canvas whose colours come from theme resources: <see cref="ApplyTheme"/> runs when the
/// control loads and whenever its ActualTheme changes, then the surface is redrawn.
/// </summary>
public abstract class ThemedCanvas : SKXamlCanvas
{
    protected ThemedCanvas()
    {
        Loaded += (_, _) => RefreshTheme();
        ActualThemeChanged += (_, _) => RefreshTheme();
    }

    private void RefreshTheme()
    {
        ApplyTheme();
        Invalidate();
    }

    /// <summary>Re-read colours with <see cref="Helpers.ThemeLookup"/> into the cached paints.</summary>
    protected abstract void ApplyTheme();
}
