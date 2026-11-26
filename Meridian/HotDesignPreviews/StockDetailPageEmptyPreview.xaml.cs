using Meridian.Presentation;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Stock detail: Empty", typeof(StockDetailPage))]
public sealed partial class StockDetailPageEmptyPreview : Preview
{
    public StockDetailPageEmptyPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new StockDetailViewModel(new PreviewMarketDataService(PreviewState.Empty), "AAPL");
}
