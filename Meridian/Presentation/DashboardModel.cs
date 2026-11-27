using Meridian.Helpers;
using Meridian.Services;

namespace Meridian.Presentation;

public partial record DashboardModel(IMarketDataService MarketData)
{
    public IState<string> SearchQuery => State<string>.Value(this, () => "");

    // State-derived feeds also combine Reload, a refreshable source: a FeedView's Retry (Refresh)
    // reaches it and re-runs the query. States alone are not refreshable, so Retry would stay disabled.
    private static IFeed<long> Reload => Feed.Async(ct => ValueTask.FromResult(Environment.TickCount64));

    // Revision of the mock portfolio and watchlist: feeds that read them re-run after a trade or a watchlist edit
    private IFeed<long> Changes => Feed.AsyncEnumerable(MarketData.ObserveChangesAsync);

    /// <summary>Watchlist rows (stock + sparkline), filtered by the search.</summary>
    public IListFeed<WatchRow> Watchlist => Feed.Combine(SearchQuery, Changes, Reload)
        .SelectAsync(async (input, ct) =>
        {
            var query = input.Item1;
            var stocks = (await MarketData.GetWatchlistAsync(ct))
                .Where(s => string.IsNullOrWhiteSpace(query)
                          || s.Ticker.Contains(query, StringComparison.OrdinalIgnoreCase)
                          || s.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var histories = await Task.WhenAll(stocks.Select(s => MarketData.GetStockHistoryAsync(s.Ticker, ct).AsTask()));
            return (IImmutableList<WatchRow>)stocks
                .Select((s, i) => new WatchRow(s, histories[i].TakeLast(24).Select(p => (double)p.Value).ToImmutableList()))
                .ToImmutableList();
        })
        .AsListFeed();

    /// <summary>None when there are no holdings (the hero then explains why it is empty).</summary>
    public IFeed<PortfolioSummary> Portfolio => Feed.Combine(Changes, Reload).SelectAsync(async (_, ct) =>
    {
        var holdings = await MarketData.GetHoldingsAsync(ct);
        return holdings.Count == 0 ? null! : PortfolioSummary.From(holdings);
    });

    public IListFeed<Holding> Holdings => Feed.Combine(Changes, Reload)
        .SelectAsync(async (_, ct) => await MarketData.GetHoldingsAsync(ct))
        .AsListFeed();
    /// <summary>Sector allocation of the current holdings by market value (updates after every trade).</summary>
    public IListFeed<Sector> Sectors => Feed.Combine(Changes, Reload)
        .SelectAsync(async (_, ct) =>
        {
            var holdings = await MarketData.GetHoldingsAsync(ct);
            var sectorOf = await MarketData.GetTickerSectorsAsync(ct);
            var total = holdings.Sum(h => h.MarketValue);
            if (total <= 0)
                return (IImmutableList<Sector>)ImmutableList<Sector>.Empty;
            return (IImmutableList<Sector>)holdings
                .GroupBy(h => sectorOf.TryGetValue(h.Ticker, out var sector) ? sector : "Other")
                .Select(g => new Sector(g.Key, Math.Round((double)(g.Sum(h => h.MarketValue) / total * 100), 1), ""))
                .OrderByDescending(s => s.Pct)
                .ToImmutableList();
        })
        .AsListFeed();
    public IListFeed<VolumeBar> Volume => ListFeed.Async(MarketData.GetVolumeAsync);
    public IListFeed<NewsItem> News => ListFeed.Async(MarketData.GetNewsAsync);

    public IListFeed<IndexTicker> IndexTickers => ListFeed.Async(MarketData.GetIndexTickersAsync);

    /// <summary>Ticker tape text; None when there are no quotes.</summary>
    public IFeed<TickerTape> Tape => Feed.Async(async ct =>
    {
        var tickers = await MarketData.GetStreamTickersAsync(ct);
        return tickers.Count == 0 ? null! : new TickerTape(tickers);
    });

    /// <summary>Chart timeframe (1D, 1W, 1M, 3M, YTD, 1Y).</summary>
    public IState<string> Timeframe => State<string>.Value(this, () => "3M");

    /// <summary>Stock shown in the performance chart; empty for the whole portfolio.</summary>
    public IState<string> ChartTicker => State<string>.Value(this, () => "");

    /// <summary>The performance chart series; None when the range has no history.</summary>
    public IFeed<ChartSeries> Chart => Feed.Combine(ChartTicker, Timeframe, Changes, Reload).SelectAsync(async (selection, ct) =>
    {
        var (ticker, timeframe, _, _) = selection;
        var history = string.IsNullOrEmpty(ticker)
            ? await PortfolioHistoryAsync(ct)
            : await MarketData.GetStockHistoryAsync(ticker, ct);
        var points = ChartHelper.FilterByTimeframe(history, timeframe);
        if (points.Count == 0)
            return null!;

        var stock = string.IsNullOrEmpty(ticker)
            ? null
            : await MarketData.GetStockAsync(ticker, ct);
        return new ChartSeries(ticker ?? "", points, stock);
    });

    // The stored performance curve, scaled so its latest point is today's portfolio value:
    // a trade moves the end of the line (and the badge) to the new value
    private async ValueTask<IImmutableList<ChartPoint>> PortfolioHistoryAsync(CancellationToken ct)
    {
        var history = await MarketData.GetPortfolioHistoryAsync(ct);
        var holdings = await MarketData.GetHoldingsAsync(ct);
        var current = holdings.Sum(h => h.MarketValue);
        if (history.Count == 0 || history[^1].Value <= 0 || current <= 0)
            return history;
        var scale = current / history[^1].Value;
        return history.Select(p => p with { Value = Math.Round(p.Value * scale, 2) }).ToImmutableList();
    }

    public async ValueTask ShowChart(string symbol, CancellationToken ct) =>
        await ChartTicker.UpdateAsync(_ => symbol ?? "", ct);

    public async ValueTask SelectTimeframe(string selected, CancellationToken ct) =>
        await Timeframe.UpdateAsync(_ => selected, ct);

    public async ValueTask ClearSearch(CancellationToken ct) =>
        await SearchQuery.UpdateAsync(_ => "", ct);

    /// <summary>NYSE session (regular hours, Eastern time), re-checked every 30 seconds.</summary>
    public IFeed<MarketSession> Market => Feed.AsyncEnumerable(WatchMarketAsync);

    private static async IAsyncEnumerable<MarketSession> WatchMarketAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            yield return new MarketSession(MarketHoursHelper.IsMarketOpen());
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
        }
    }

    /// <summary>Opens the article for a Market Pulse headline in the browser.</summary>
    public async ValueTask OpenArticle(NewsItem item, CancellationToken ct) =>
        await Windows.System.Launcher.LaunchUriAsync(item.ArticleUri);

    /// <summary>Runs an order from the trade drawer against the portfolio; Holdings and the hero update through Changes.</summary>
    public ValueTask<TradeResult> PlaceOrder(TradeOrder order, CancellationToken ct) =>
        MarketData.ExecuteTradeAsync(order, ct);
}
