using Meridian.Services;

namespace Meridian.Presentation;

public partial record DashboardModel(IMarketDataService MarketData)
{
    public IState<string> SearchQuery => State<string>.Value(this, () => "");

    public IListFeed<Stock> Watchlist => SearchQuery
        .SelectAsync(async (query, ct) =>
        {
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
    public IFeed<PortfolioSummary> Portfolio => Feed.Async(async ct =>
    {
        var holdings = await MarketData.GetHoldingsAsync(ct);
        return holdings.Count == 0 ? null! : PortfolioSummary.From(holdings);
    });

    public IListFeed<Holding> Holdings => ListFeed.Async(MarketData.GetHoldingsAsync);
    public IListFeed<Sector> Sectors => ListFeed.Async(MarketData.GetSectorsAsync);
    public IListFeed<VolumeBar> Volume => ListFeed.Async(MarketData.GetVolumeAsync);
    public IListFeed<NewsItem> News => ListFeed.Async(MarketData.GetNewsAsync);

    public IListFeed<IndexTicker> IndexTickers =>
        ListFeed.Async(ct => ValueTask.FromResult(MarketData.GetIndexTickers()));

    public async ValueTask ClearSearch(CancellationToken ct) =>
        await SearchQuery.UpdateAsync(_ => "", ct);
}
