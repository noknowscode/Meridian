using Meridian.Services;

namespace Meridian.HotDesignPreviews;

/// <summary>The feed state a page preview forces.</summary>
public enum PreviewState { Loading, Empty, Error }

/// <summary>
/// Preview-only market data: every async call stays pending (Loading), returns nothing (Empty)
/// or throws (Error), so each FeedView shows that template in Hot Design.
/// </summary>
internal sealed class PreviewMarketDataService(PreviewState state) : IMarketDataService
{
    private ValueTask<T> Answer<T>(T empty, CancellationToken ct) => state switch
    {
        PreviewState.Loading => new(Pending<T>(ct)),
        PreviewState.Error => ValueTask.FromException<T>(new InvalidOperationException("Preview: market data is unavailable.")),
        _ => ValueTask.FromResult(empty),
    };

    private static async Task<T> Pending<T>(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new OperationCanceledException(ct);
    }

    private ValueTask<IImmutableList<T>> List<T>(CancellationToken ct) => Answer<IImmutableList<T>>(ImmutableList<T>.Empty, ct);

    public ValueTask<IImmutableList<Stock>> GetWatchlistAsync(CancellationToken ct) => List<Stock>(ct);
    public ValueTask<IImmutableList<Holding>> GetHoldingsAsync(CancellationToken ct) => List<Holding>(ct);
    public ValueTask<IImmutableList<Sector>> GetSectorsAsync(CancellationToken ct) => List<Sector>(ct);
    public ValueTask<IImmutableDictionary<string, string>> GetTickerSectorsAsync(CancellationToken ct) =>
        Answer<IImmutableDictionary<string, string>>(ImmutableDictionary<string, string>.Empty, ct);
    public ValueTask<IImmutableList<VolumeBar>> GetVolumeAsync(CancellationToken ct) => List<VolumeBar>(ct);
    public ValueTask<IImmutableList<NewsItem>> GetNewsAsync(CancellationToken ct) => List<NewsItem>(ct);
    public ValueTask<IImmutableList<ChartPoint>> GetPortfolioHistoryAsync(CancellationToken ct) => List<ChartPoint>(ct);
    public ValueTask<IImmutableList<ChartPoint>> GetStockHistoryAsync(string ticker, CancellationToken ct) => List<ChartPoint>(ct);
    public ValueTask<IImmutableList<IndexTicker>> GetIndexTickersAsync(CancellationToken ct) => List<IndexTicker>(ct);
    public ValueTask<IImmutableList<StreamTicker>> GetStreamTickersAsync(CancellationToken ct) => List<StreamTicker>(ct);

    public ValueTask<Stock> GetStockAsync(string ticker, CancellationToken ct) => Answer<Stock>(null!, ct);
    public ValueTask<Holding?> GetHoldingAsync(string ticker, CancellationToken ct) => Answer<Holding?>(null, ct);
    public ValueTask<StockProfile> GetStockProfileAsync(string ticker, CancellationToken ct) => Answer<StockProfile>(null!, ct);
    public ValueTask<AnalystData> GetAnalystDataAsync(string ticker, CancellationToken ct) => Answer<AnalystData>(null!, ct);
    public ValueTask<IImmutableList<Financial>> GetFinancialsAsync(string ticker, string period, CancellationToken ct) => List<Financial>(ct);
    public ValueTask<IImmutableList<KeyStat>> GetKeyStatsAsync(string ticker, CancellationToken ct) => List<KeyStat>(ct);
    public ValueTask<IImmutableList<ChartPoint>> GetStockHistoryAsync(string ticker, string timeframe, CancellationToken ct) => List<ChartPoint>(ct);
    public ValueTask<IImmutableList<NewsItem>> GetNewsForTickerAsync(string ticker, CancellationToken ct) => List<NewsItem>(ct);
    public ValueTask<IImmutableList<SimilarStock>> GetSimilarHoldingsAsync(string ticker, CancellationToken ct) => List<SimilarStock>(ct);

    public ValueTask<TradeResult> ExecuteTradeAsync(TradeOrder order, CancellationToken ct) =>
        Answer(new TradeResult(false, "Preview: orders are not executed."), ct);
    public ValueTask<bool> IsWatchedAsync(string ticker, CancellationToken ct) => Answer(false, ct);
    public ValueTask SetWatchedAsync(string ticker, bool watched, CancellationToken ct) => ValueTask.CompletedTask;

    // Nothing changes in a preview: one revision right away, so the data calls decide the state
    public async IAsyncEnumerable<long> ObserveChangesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        yield return 0;
        await Task.Delay(Timeout.Infinite, ct);
    }
}
