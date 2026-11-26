using Meridian.Services;

namespace Meridian.Presentation;

public partial record DashboardModel(IMarketDataService MarketData)
{
    public IFeed<IImmutableList<Stock>> Watchlist =>
        SearchQuery.SelectAsync(async (query, ct) =>
        {
            var all = await MarketData.GetWatchlistAsync(ct);
            if (string.IsNullOrWhiteSpace(query))
                return all;
            return (IImmutableList<Stock>)all
                .Where(s => s.Ticker.Contains(query, StringComparison.OrdinalIgnoreCase)
                          || s.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToImmutableList();
        });
    public IListFeed<Holding> Holdings => ListFeed.Async(MarketData.GetHoldingsAsync);
    public IListFeed<Sector> Sectors => ListFeed.Async(MarketData.GetSectorsAsync);
    public IListFeed<VolumeBar> Volume => ListFeed.Async(MarketData.GetVolumeAsync);
    public IListFeed<NewsItem> News => ListFeed.Async(MarketData.GetNewsAsync);

    public IListFeed<IndexTicker> IndexTickers =>
        ListFeed.Async(async ct => MarketData.GetIndexTickers());

    public IState<string> SearchQuery => State.Value(this, () => "");
}
