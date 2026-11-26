using Meridian.Presentation;
using Meridian.Services;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Dashboard: Data", typeof(DashboardPage))]
public sealed partial class DashboardPageDataPreview : Preview
{
    public DashboardPageDataPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new DashboardViewModel(new MockMarketDataService());
}
