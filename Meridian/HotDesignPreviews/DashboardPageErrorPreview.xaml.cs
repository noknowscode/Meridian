using Meridian.Presentation;
using Meridian.Views;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

[Preview("Dashboard: Error", typeof(DashboardPage))]
public sealed partial class DashboardPageErrorPreview : Preview
{
    public DashboardPageErrorPreview() => this.InitializeComponent();

    protected override object? LoadDataContext() => new DashboardViewModel(new PreviewMarketDataService(PreviewState.Error));
}
