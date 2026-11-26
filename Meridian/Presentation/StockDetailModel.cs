using Meridian.Services;

namespace Meridian.Presentation;

public partial record StockDetailModel(IMarketDataService MarketData, string Ticker)
{
    // A feed that yields null is None: the FeedView shows its empty template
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
    public IFeed<PositionView> Position => Feed.Async(async ct =>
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

    public IState<string> Period => State<string>.Value(this, () => "Annual");

    /// <summary>None when the period has no filings.</summary>
    public IFeed<FinancialTable> Financials => Period.SelectAsync(async (period, ct) =>
    {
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
