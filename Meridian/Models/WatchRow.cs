namespace Meridian.Models;

/// <summary>A watchlist row: the stock and its sparkline (last 24 closes).</summary>
public record WatchRow(Stock Stock, IImmutableList<double> Points)
{
    /// <summary>Sparkline colour: the trend over the sparkline, falling back to the day's change.</summary>
    public bool IsPositive => Points.Count >= 2 ? Points[^1] >= Points[0] : Stock.Pct >= 0;
}
