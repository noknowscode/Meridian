using Meridian.Presentation;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Stock detail: Error", typeof(StockDetailPage))]
public sealed partial class StockDetailPageErrorPreview : Preview
{
    public StockDetailPageErrorPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new StockDetailViewModel(new PreviewMarketDataService(PreviewState.Error), "AAPL");
}
