namespace Meridian.Models;

/// <summary>Portfolio hero figures, derived from the holdings.</summary>
public record PortfolioSummary(decimal TotalValue, decimal TotalGain, decimal TotalPct)
{
    public bool IsPositive => TotalGain >= 0;
    public string ValueText => $"${TotalValue:N2}";
    public string GainText => $"{(IsPositive ? "+" : "-")}${Math.Abs(TotalGain):N2}";
    public string PctText => $"({(IsPositive ? "+" : "")}{TotalPct:N2}%)";
    public string AccessibleName => $"Portfolio value: {ValueText}";

    public static PortfolioSummary From(IEnumerable<Holding> holdings)
    {
        var list = holdings.ToList();
        var totalValue = list.Sum(h => h.MarketValue);
        var totalCost = list.Sum(h => h.Shares * h.AvgCost);
        var totalGain = totalValue - totalCost;
        var totalPct = totalCost != 0 ? totalGain / totalCost * 100 : 0;
        return new PortfolioSummary(totalValue, totalGain, totalPct);
    }
}
