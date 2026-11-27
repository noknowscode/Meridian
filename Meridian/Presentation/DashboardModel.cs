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

    public IListFeed<Stock> Watchlist => Feed.Combine(SearchQuery, Changes, Reload)
        .SelectAsync(async (input, ct) =>
        {
            var query = input.Item1;
            var all = await MarketData.GetWatchlistAsync(ct);
            if (string.IsNullOrWhiteSpace(query))
                return all;
            return (IImmutableList<Stock>)all
                .Where(s => s.Ticker.Contains(query, StringComparison.OrdinalIgnoreCase)
                          || s.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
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
    public IListFeed<Sector> Sectors => ListFeed.Async(MarketData.GetSectorsAsync);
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
    public IFeed<ChartSeries> Chart => Feed.Combine(ChartTicker, Timeframe, Reload).SelectAsync(async (selection, ct) =>
    {
        var (ticker, timeframe, _) = selection;
        var history = string.IsNullOrEmpty(ticker)
            ? await MarketData.GetPortfolioHistoryAsync(ct)
            : await MarketData.GetStockHistoryAsync(ticker, ct);
        var points = ChartHelper.FilterByTimeframe(history, timeframe);
        if (points.Count == 0)
            return null!;

        var stock = string.IsNullOrEmpty(ticker)
            ? null
            : await MarketData.GetStockAsync(ticker, ct);
        return new ChartSeries(ticker ?? "", points, stock);
    });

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
