using Meridian.Controls;
using Meridian.Services;
using Uno.UI.HotDesign;

namespace Meridian.HotDesignPreviews;

/// <summary>Sample data for the Skia sector ring and volume profile (both themes via Studio's toggle).</summary>
[Preview("Sector ring + volume: Sample", typeof(SectorRingControl))]
public sealed partial class PortfolioChartsPreview : Preview
{
    public PortfolioChartsPreview() => this.InitializeComponent();

    protected override object? LoadDataContext()
    {
        var data = new MockMarketDataService();
        return new ChartsSample(
            data.GetSectorsAsync(CancellationToken.None).Result,
            data.GetVolumeAsync(CancellationToken.None).Result);
    }
}

public sealed record ChartsSample(IImmutableList<Sector> Sectors, IImmutableList<VolumeBar> Volume);
