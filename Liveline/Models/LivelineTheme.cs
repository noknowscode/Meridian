namespace Liveline.Models;

/// <summary>
/// Chart theme. <see cref="Color"/> drives the line, fill, dot and badge; the surface colours
/// default from <see cref="IsDark"/> and can be set explicitly so the chart sits on the host's
/// card colour. Leave <see cref="IsDark"/> null to follow the control's ActualTheme.
/// Colours are hex strings (#RRGGBB or #AARRGGBB).
/// </summary>
public class LivelineTheme
{
    /// <summary>Primary hex colour (e.g. "#4CAF50"). The line palette is derived from this.</summary>
    public string Color { get; set; } = "#4CAF50";

    /// <summary>True for a dark surface, false for light, null to follow the control's ActualTheme.</summary>
    public bool? IsDark { get; set; }

    /// <summary>Canvas background (usually the host card surface). Transparent when unset.</summary>
    public string? Background { get; set; }

    /// <summary>Strong text (crosshair value).</summary>
    public string? Text { get; set; }

    /// <summary>Dim text (axis labels, empty and loading messages).</summary>
    public string? TextDim { get; set; }

    /// <summary>Tooltip pill fill.</summary>
    public string? Surface { get; set; }

    /// <summary>Hairlines (crosshair, tooltip border).</summary>
    public string? Outline { get; set; }
}
