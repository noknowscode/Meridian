using Microsoft.UI.Xaml.Data;

namespace Meridian.Converters;

/// <summary>
/// Maps a signed value (or bool) to the gain or loss brush key for <see cref="Helpers.ThemeBrushes"/>,
/// so the colour follows the theme. ConverterParameter "Tint" returns the tinted background keys.
/// </summary>
public sealed class GainLossKeyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var positive = value switch
        {
            bool b => b,
            decimal d => d >= 0,
            double d => d >= 0,
            _ => true,
        };
        var tint = parameter as string == "Tint";
        return (positive, tint) switch
        {
            (true, false) => "MeridianGainBrush",
            (false, false) => "MeridianLossBrush",
            (true, true) => "MeridianGainBgTintBrush",
            (false, true) => "MeridianLossBgTintBrush",
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
