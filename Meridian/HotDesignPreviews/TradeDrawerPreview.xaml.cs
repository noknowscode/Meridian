using Meridian.Services;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Trade drawer: AAPL", typeof(TradeDrawer))]
public sealed partial class TradeDrawerPreview : Preview
{
    public TradeDrawerPreview()
    {
        this.InitializeComponent();
        // Orders run against an in-memory mock portfolio, so Submit shows the real confirmation or refusal
        var market = new MockMarketDataService();
        Drawer.Executor = market.ExecuteTradeAsync;
        Drawer.SetStock(new Stock("AAPL", "Apple Inc.", 247.63m, 3.42m, 1.40m, 251.20m, 244.18m, 244.88m, "62.1M"), prefillQty: 10);
    }
}
