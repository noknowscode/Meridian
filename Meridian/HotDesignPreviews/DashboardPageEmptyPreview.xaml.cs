using Meridian.Presentation;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Dashboard: Empty", typeof(DashboardPage))]
public sealed partial class DashboardPageEmptyPreview : Preview
{
    public DashboardPageEmptyPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new DashboardViewModel(new PreviewMarketDataService(PreviewState.Empty));
}
