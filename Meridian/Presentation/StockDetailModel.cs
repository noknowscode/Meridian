using Meridian.Services;

namespace Meridian.Presentation;

public partial record StockDetailModel(IMarketDataService MarketData, string Ticker)
{
    // A feed that yields null is None: the FeedView shows its empty template
    // State-derived feeds also combine Reload, a refreshable source: a FeedView's Retry (Refresh)
    // reaches it and re-runs the query. States alone are not refreshable, so Retry would stay disabled.
    private static IFeed<long> Reload => Feed.Async(ct => ValueTask.FromResult(Environment.TickCount64));

    // Revision of the mock portfolio and watchlist: Position, Chart and Watching re-run after a change
    private IFeed<long> Changes => Feed.AsyncEnumerable(MarketData.ObserveChangesAsync);

    public IFeed<PriceHero> Hero => Feed.Async(async ct =>
        await MarketData.GetStockAsync(Ticker, ct) is { } stock ? new PriceHero(stock) : null!);

    /// <summary>The symbol as a plain bindable value (empty-position copy, previews).</summary>
    public IFeed<string> Symbol => Feed.Async(ct => ValueTask.FromResult(Ticker));

    public IFeed<AboutView> About => Feed.Async(async ct =>
    {
        var stock = await MarketData.GetStockAsync(Ticker, ct);
        var profile = await MarketData.GetStockProfileAsync(Ticker, ct);
        return stock is null || profile is null ? null! : new AboutView(profile, stock.Name);
    });

    public IFeed<AnalystView> Analyst => Feed.Async(async ct =>
    {
        var stock = await MarketData.GetStockAsync(Ticker, ct);
        var analyst = await MarketData.GetAnalystDataAsync(Ticker, ct);
        return stock is null || analyst is null ? null! : new AnalystView(analyst, stock.Price);
    });

    /// <summary>None when the portfolio does not hold the stock (the card then offers to buy).</summary>
    public IFeed<PositionView> Position => Feed.Combine(Changes, Reload).SelectAsync(async (_, ct) =>
    {
        var holding = await MarketData.GetHoldingAsync(Ticker, ct);
        if (holding is null)
            return null!;
        var holdings = await MarketData.GetHoldingsAsync(ct);
        return new PositionView(holding, holdings.Sum(h => h.MarketValue));
    });

    public IListFeed<StatRow> Stats => ListFeed.Async(async ct =>
        (IImmutableList<StatRow>)(await MarketData.GetKeyStatsAsync(Ticker, ct))
            .Select((s, i) => new StatRow(s, i % 2 == 1))
            .ToImmutableList());

    /// <summary>Chart timeframe (1D ... ALL).</summary>
    public IState<string> Timeframe => State<string>.Value(this, () => "3M");

    /// <summary>Price chart for the timeframe, with the cost-basis line when the stock is held; None without history.</summary>
    public IFeed<StockChartSeries> Chart => Feed.Combine(Timeframe, Changes, Reload).SelectAsync(async (input, ct) =>
    {
        var timeframe = input.Item1;
        var stock = await MarketData.GetStockAsync(Ticker, ct);
        if (stock is null)
            return null!;
        var points = await MarketData.GetStockHistoryAsync(Ticker, timeframe, ct);
        if (points.Count == 0)
            return null!;
        var holding = await MarketData.GetHoldingAsync(Ticker, ct);
        return new StockChartSeries(points, stock.Pct >= 0, holding?.AvgCost);
    });

    /// <summary>Whether the stock is on the watchlist.</summary>
    public IFeed<WatchState> Watching => Feed.Combine(Changes, Reload).SelectAsync(async (_, ct) =>
        new WatchState(await MarketData.IsWatchedAsync(Ticker, ct)));

    /// <summary>Adds the stock to the watchlist or removes it (the dashboard watchlist follows).</summary>
    public async ValueTask ToggleWatchlist(CancellationToken ct) =>
        await MarketData.SetWatchedAsync(Ticker, !await MarketData.IsWatchedAsync(Ticker, ct), ct);

    /// <summary>Runs an order from the trade drawer; Position and the cost-basis line update through Changes.</summary>
    public ValueTask<TradeResult> PlaceOrder(TradeOrder order, CancellationToken ct) =>
        MarketData.ExecuteTradeAsync(order, ct);

    /// <summary>Opens a related-news headline in the browser.</summary>
    public async ValueTask OpenArticle(NewsItem item, CancellationToken ct) =>
        await Windows.System.Launcher.LaunchUriAsync(item.ArticleUri);

    /// <summary>Opens the company website (the about feed's current value is passed in).</summary>
    public async ValueTask OpenWebsite(AboutView about, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(about?.Profile.WebsiteUrl))
            await Windows.System.Launcher.LaunchUriAsync(new Uri(about.Profile.WebsiteUrl));
    }

    /// <summary>Opens the company's SEC EDGAR filings.</summary>
    public async ValueTask OpenFilings(CancellationToken ct) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri($"https://www.sec.gov/edgar/search/#/entityName={Uri.EscapeDataString(Ticker)}"));

    public async ValueTask SelectTimeframe(string selected, CancellationToken ct) =>
        await Timeframe.UpdateAsync(_ => selected, ct);

    public IState<string> Period => State<string>.Value(this, () => "Annual");

    /// <summary>None when the period has no filings.</summary>
    public IFeed<FinancialTable> Financials => Feed.Combine(Period, Reload).SelectAsync(async (input, ct) =>
    {
        var period = input.Item1;
        var items = await MarketData.GetFinancialsAsync(Ticker, period, ct);
        return items.Count == 0
            ? null!
            : new FinancialTable(items.Select((f, i) => new FinancialRow(f, i % 2 == 0)).ToImmutableList(), items);
    });

    public IListFeed<NewsRow> News => ListFeed.Async(async ct =>
        (IImmutableList<NewsRow>)(await MarketData.GetNewsForTickerAsync(Ticker, ct))
            .Select((n, i) => new NewsRow(n, i == 0))
            .ToImmutableList());

    public IListFeed<SimilarRow> Similar => ListFeed.Async(async ct =>
    {
        var similar = await MarketData.GetSimilarHoldingsAsync(Ticker, ct);
        var histories = await Task.WhenAll(similar.Select(s => MarketData.GetStockHistoryAsync(s.Ticker, "3M", ct).AsTask()));
        return (IImmutableList<SimilarRow>)similar
            .Select((s, i) => new SimilarRow(
                s,
                histories[i].TakeLast(24).Select(p => (double)p.Value).ToImmutableList(),
                i == similar.Count - 1))
            .ToImmutableList();
    });

    public async ValueTask SelectPeriod(string selected, CancellationToken ct) =>
        await Period.UpdateAsync(_ => selected, ct);
}
