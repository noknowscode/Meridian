namespace Meridian.Models;

// Display rows for the stock detail page. Formatting lives here because {Binding StringFormat}
// is not available; brush choices are resource keys resolved by Helpers.ThemeBrushes.

/// <summary>One "Label value" pair of the price hero's OHLC strip.</summary>
public record OhlcItem(string Label, string Value);

/// <summary>Price hero: the stock plus its formatted change.</summary>
public record PriceHero(Stock Stock)
{
    public bool IsPositive => Stock.Pct >= 0;
    public double Price => (double)Stock.Price;
    public string ChangeText => $"{(IsPositive ? "+" : "-")}${Math.Abs(Stock.Change):N2}";
    public string PctText => $"({(IsPositive ? "+" : "")}{Stock.Pct:N2}%)";
    public string StatusKey => IsPositive ? "MeridianGainBrush" : "MeridianLossBrush";
    public string StatusTintKey => IsPositive ? "MeridianGainBgTintBrush" : "MeridianLossBgTintBrush";
    public double ArrowScale => IsPositive ? 1 : -1;

    public IImmutableList<OhlcItem> Ohlc => ImmutableList.Create(
        new OhlcItem("Open", $"${Stock.Open:N2}"),
        new OhlcItem("High", $"${Stock.High:N2}"),
        new OhlcItem("Low", $"${Stock.Low:N2}"),
        new OhlcItem("Vol", Stock.Volume),
        new OhlcItem("Mkt Cap", "—"));
}

/// <summary>About card: the company profile under the stock's name.</summary>
public record AboutView(StockProfile Profile, string Name)
{
    public string Title => $"ABOUT {Name.ToUpperInvariant()}";
    public string FoundedText => $"{Profile.Founded} · {Profile.Headquarters}";
}

/// <summary>Financials for the selected period: table rows plus the revenue bars.</summary>
public record FinancialTable(IImmutableList<FinancialRow> Rows, IImmutableList<Financial> Items);

/// <summary>Key statistic row with zebra striping and its value colour.</summary>
public record StatRow(KeyStat Stat, bool IsAlternate)
{
    public string ValueKey => !Stat.IsColored ? "OnSurfaceBrush"
        : Stat.IsPositive ? "MeridianGainBrush" : "MeridianLossBrush";
    public string BackgroundKey => IsAlternate ? "MeridianSurfaceHoverBrush" : "Transparent";
}

/// <summary>Financials table row with zebra striping.</summary>
public record FinancialRow(Financial Financial, bool IsAlternate)
{
    public string BackgroundKey => IsAlternate ? "MeridianSurfaceHoverBrush" : "Transparent";
}

/// <summary>Ticker news row; the newest one carries the breathing recency dot.</summary>
public record NewsRow(NewsItem Item, bool IsLatest)
{
    public string TagText => Item.Tag.ToUpperInvariant();
    public Visibility DotVisibility => IsLatest ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>"Also in portfolio" row with its 3-month sparkline.</summary>
public record SimilarRow(SimilarStock Stock, IImmutableList<double> Points, bool IsLast)
{
    public string PriceText => $"${Stock.Price:N2}";
    public string PctText => $"{(Stock.Pct >= 0 ? "+" : "")}{Stock.Pct:N2}%";
    public bool IsPositive => Points.Count >= 2 ? Points[^1] >= Points[0] : Stock.Pct >= 0;
    public string PctKey => Stock.Pct >= 0 ? "MeridianGainBrush" : "MeridianLossBrush";
    public Thickness Separator => IsLast ? new Thickness(0) : new Thickness(0, 0, 0, 1);
}

/// <summary>Analyst consensus with the current price placed on the target range.</summary>
public record AnalystView(AnalystData Data, decimal CurrentPrice)
{
    public string LowText => $"${Data.PriceTargetLow:N0}";
    public string AvgText => $"${Data.PriceTargetAvg:N0}";
    public string HighText => $"${Data.PriceTargetHigh:N0}";
    public string CurrentText => $"${CurrentPrice:N2}";

    /// <summary>Position of the current price on the target track (0..1, kept off the ends).</summary>
    public double TargetRatio
    {
        get
        {
            var range = Data.PriceTargetHigh - Data.PriceTargetLow;
            return range > 0 ? Math.Clamp((double)((CurrentPrice - Data.PriceTargetLow) / range), 0.05, 0.95) : 0.5;
        }
    }
}

/// <summary>The user's position in the stock.</summary>
public record PositionView(Holding Holding, decimal PortfolioValue)
{
    public string SharesText => Holding.Shares.ToString(System.Globalization.CultureInfo.CurrentCulture);
    public string AvgCostText => $"${Holding.AvgCost:N2}";
    public double MarketValue => (double)Holding.MarketValue;
    public double GainLoss => (double)Holding.GainLoss;
    public double GainPct => (double)Holding.GainPct;
    public string StatusKey => Holding.GainLoss >= 0 ? "MeridianGainBrush" : "MeridianLossBrush";
    public double Weight => PortfolioValue > 0 ? (double)(Holding.MarketValue / PortfolioValue) : 0;
    public string WeightText => $"{Weight * 100:N1}%";
}
