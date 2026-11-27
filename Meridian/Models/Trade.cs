namespace Meridian.Models;

/// <summary>An order from the trade drawer. Limit and stop orders carry their price.</summary>
public record TradeOrder(string Ticker, bool IsBuy, int Quantity, string OrderType, decimal? LimitPrice);

/// <summary>Outcome of an order: on success the portfolio has changed; otherwise why it was refused.</summary>
public record TradeResult(bool Succeeded, string Message);

/// <summary>NYSE session status for the dashboard header.</summary>
public record MarketSession(bool IsOpen)
{
    public string Label => IsOpen ? "NYSE Open" : "NYSE Closed";
    public string StatusKey => IsOpen ? "MeridianGainBrush" : "MeridianTextSubtleBrush";
}

/// <summary>Whether the stock detail's stock is on the watchlist (drives the Watchlist toggle).</summary>
public record WatchState(bool IsWatched)
{
    public string Icon => IsWatched ? "★" : "☆";
    public string Label => IsWatched ? "Watching" : "Watchlist";
    public string BorderKey => IsWatched ? "SecondaryBrush" : "OutlineVariantBrush";
    public string ForegroundKey => IsWatched ? "MeridianAccentTextBrush" : "OnSurfaceVariantBrush";
    public string BackgroundKey => IsWatched ? "MeridianAccentBgTintBrush" : "Transparent";
    public string AutomationName => IsWatched ? "Remove from watchlist" : "Add to watchlist";
}
