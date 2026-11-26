using SkiaSharp;

namespace Meridian.Helpers;

/// <summary>
/// Resolves theme resources for code (Skia drawing, brushes set from code-behind) against the
/// theme an element actually renders in, so a page under a forced RequestedTheme or Studio's
/// theme toggle gets the right colours. Call again from ActualThemeChanged.
/// </summary>
public static class ThemeLookup
{
    public static object? Resolve(FrameworkElement scope, string key)
    {
        var themeKey = scope.ActualTheme == ElementTheme.Dark ? "Dark" : "Light";
        return Find(Application.Current.Resources, themeKey, key)
            ?? (Application.Current.Resources.TryGetValue(key, out var value) ? value : null);
    }

    public static Brush Brush(FrameworkElement scope, string key) => Resolve(scope, key) switch
    {
        Brush b => b,
        Windows.UI.Color c => new SolidColorBrush(c),
        _ => new SolidColorBrush(Microsoft.UI.Colors.Transparent),
    };

    public static Windows.UI.Color Color(FrameworkElement scope, string key) => Resolve(scope, key) switch
    {
        Windows.UI.Color c => c,
        SolidColorBrush b => b.Color,
        _ => Microsoft.UI.Colors.Transparent,
    };

    public static SKColor Sk(FrameworkElement scope, string key)
    {
        var c = Color(scope, key);
        return new SKColor(c.R, c.G, c.B, c.A);
    }

    private static object? Find(ResourceDictionary dictionary, string themeKey, string key)
    {
        if (TryTheme(dictionary, themeKey, key, out var themed))
        {
            return themed;
        }

        for (var i = dictionary.MergedDictionaries.Count - 1; i >= 0; i--)
        {
            if (Find(dictionary.MergedDictionaries[i], themeKey, key) is { } found)
            {
                return found;
            }
        }

        return dictionary.TryGetValue(key, out var plain) ? plain : null;
    }

    private static bool TryTheme(ResourceDictionary dictionary, string themeKey, string key, out object? value)
    {
        value = null;
        foreach (var name in new[] { themeKey, "Default" })
        {
            if (dictionary.ThemeDictionaries.TryGetValue(name, out var theme)
                && theme is ResourceDictionary themeDictionary
                && themeDictionary.TryGetValue(key, out value))
            {
                return true;
            }
        }
        return false;
    }
}
