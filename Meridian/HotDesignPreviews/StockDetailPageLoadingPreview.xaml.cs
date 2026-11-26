using Meridian.Presentation;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Stock detail: Loading", typeof(StockDetailPage))]
public sealed partial class StockDetailPageLoadingPreview : Preview
{
    public StockDetailPageLoadingPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new StockDetailViewModel(new PreviewMarketDataService(PreviewState.Loading), "AAPL");
}
