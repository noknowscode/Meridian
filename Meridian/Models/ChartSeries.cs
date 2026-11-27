using Liveline.Models;

namespace Meridian.Models;

/// <summary>
/// The dashboard performance chart: the portfolio (empty <see cref="Ticker"/>) or one stock,
/// over the selected timeframe, with the chart header's figures.
/// </summary>
public record ChartSeries(string Ticker, IImmutableList<ChartPoint> Points, Stock? Stock)
{
    public IList<LivelinePoint> LivelineData { get; } = ChartData.ToLiveline(Points);
    public double LastValue => (double)Points[^1].Value;
    public bool IsPositive => Points.Count >= 2 && Points[^1].Value >= Points[0].Value;

    public bool IsStock => Stock is not null;
    public Visibility StockVisibility => IsStock ? Visibility.Visible : Visibility.Collapsed;
    public string Label => Stock?.Name.ToUpperInvariant() ?? "PERFORMANCE";
    public string PriceText => Stock is null ? "" : $"${Stock.Price:N2}";
    public string DeltaText => Stock is null ? "" : $"{(Stock.Pct >= 0 ? "+" : "")}{Stock.Pct:N2}%";
    public string DeltaKey => Stock is { Pct: < 0 } ? "MeridianLossBrush" : "MeridianGainBrush";
    public string AutomationName => Stock is null ? "Portfolio performance chart" : $"{Stock.Name} price chart";
}

/// <summary>The stock detail chart: price line, volume proxy and the cost-basis line when held.</summary>
public record StockChartSeries(IImmutableList<ChartPoint> Points, bool IsPositive, decimal? AverageCost)
{
    public IList<LivelinePoint> LivelineData { get; } = ChartData.ToLiveline(Points);
    public double LastValue => (double)Points[^1].Value;
    public double BaselineY => AverageCost is { } cost ? (double)cost : double.NaN;
    public IList<decimal> VolumeValues => Points.Select(p => p.Value).ToList();
}

/// <summary>Ticker tape text (header marquee segment and the repeated footer strip).</summary>
public record TickerTape(IImmutableList<StreamTicker> Tickers)
{
    public string Text => string.Concat(Tickers.Select(t => $"⣤⣴⣶⣷ {t.Ticker}  {t.Price}  {t.Delta}   │   "));
    public string FooterText => string.Concat(Enumerable.Repeat(
        string.Concat(Tickers.Select(t => $"⣤⣴⣶⣷ {t.Ticker} {t.Price}  ·  ")), 5));
}

internal static class ChartData
{
    public static IList<LivelinePoint> ToLiveline(IEnumerable<ChartPoint> points) =>
        points.Select(p => new LivelinePoint(
            DateTime.TryParse(p.Date, out var parsed) ? new DateTimeOffset(parsed) : DateTimeOffset.Now,
            (double)p.Value)).ToList();
}
