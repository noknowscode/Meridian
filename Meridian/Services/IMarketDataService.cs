
namespace Meridian.Services;

public interface IMarketDataService
{
	ValueTask<IImmutableList<Stock>> GetWatchlistAsync(CancellationToken ct);
	ValueTask<IImmutableList<Holding>> GetHoldingsAsync(CancellationToken ct);
	ValueTask<IImmutableList<Sector>> GetSectorsAsync(CancellationToken ct);
	/// <summary>Sector of each listed symbol (the model weighs holdings by it for the allocation ring).</summary>
	ValueTask<IImmutableDictionary<string, string>> GetTickerSectorsAsync(CancellationToken ct);
	ValueTask<IImmutableList<VolumeBar>> GetVolumeAsync(CancellationToken ct);
	ValueTask<IImmutableList<NewsItem>> GetNewsAsync(CancellationToken ct);
	ValueTask<IImmutableList<ChartPoint>> GetPortfolioHistoryAsync(CancellationToken ct);
	ValueTask<IImmutableList<ChartPoint>> GetStockHistoryAsync(string ticker, CancellationToken ct);
	ValueTask<IImmutableList<IndexTicker>> GetIndexTickersAsync(CancellationToken ct);
	ValueTask<IImmutableList<StreamTicker>> GetStreamTickersAsync(CancellationToken ct);

	// Stock Detail page methods
	ValueTask<Stock> GetStockAsync(string ticker, CancellationToken ct);
	ValueTask<Holding?> GetHoldingAsync(string ticker, CancellationToken ct);
	ValueTask<StockProfile> GetStockProfileAsync(string ticker, CancellationToken ct);
	ValueTask<AnalystData> GetAnalystDataAsync(string ticker, CancellationToken ct);
	ValueTask<IImmutableList<Financial>> GetFinancialsAsync(string ticker, string period, CancellationToken ct);
	ValueTask<IImmutableList<KeyStat>> GetKeyStatsAsync(string ticker, CancellationToken ct);
	ValueTask<IImmutableList<ChartPoint>> GetStockHistoryAsync(string ticker, string timeframe, CancellationToken ct);
	ValueTask<IImmutableList<NewsItem>> GetNewsForTickerAsync(string ticker, CancellationToken ct);
	ValueTask<IImmutableList<SimilarStock>> GetSimilarHoldingsAsync(string ticker, CancellationToken ct);

	// Changes: trades move holdings, the watchlist toggle edits the watchlist
	ValueTask<TradeResult> ExecuteTradeAsync(TradeOrder order, CancellationToken ct);
	ValueTask<bool> IsWatchedAsync(string ticker, CancellationToken ct);
	ValueTask SetWatchedAsync(string ticker, bool watched, CancellationToken ct);

	/// <summary>Yields the current data revision, then a new one after every trade or watchlist change.</summary>
	IAsyncEnumerable<long> ObserveChangesAsync(CancellationToken ct);
}
