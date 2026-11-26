using Meridian.Presentation;
using Meridian.Services;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Stock detail: Data", typeof(StockDetailPage))]
public sealed partial class StockDetailPageDataPreview : Preview
{
    public StockDetailPageDataPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new StockDetailViewModel(new MockMarketDataService(), "AAPL");
}
