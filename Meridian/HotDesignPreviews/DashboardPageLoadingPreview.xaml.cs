using Meridian.Presentation;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Dashboard: Loading", typeof(DashboardPage))]
public sealed partial class DashboardPageLoadingPreview : Preview
{
    public DashboardPageLoadingPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new DashboardViewModel(new PreviewMarketDataService(PreviewState.Loading));
}
