using Microsoft.UI.Xaml.Data;

namespace Meridian.Converters;

/// <summary>
/// Maps a news tag to the badge brush key for <see cref="Helpers.ThemeBrushes"/>:
/// earnings read as gain, bonds as loss, everything else as accent.
/// ConverterParameter "Text" returns the matching foreground key instead of the tint.
/// </summary>
public sealed class TagKeyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var text = parameter as string == "Text";
        return ((value as string)?.ToLowerInvariant(), text) switch
        {
            ("earnings", false) => "MeridianGainBgTintBrush",
            ("earnings", true) => "MeridianGainBrush",
            ("bonds", false) => "MeridianLossBgTintBrush",
            ("bonds", true) => "MeridianLossBrush",
            (_, false) => "MeridianAccentBgTintBrush",
            (_, true) => "MeridianAccentTextBrush",
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
