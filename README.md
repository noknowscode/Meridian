# Meridian

**Owner:** Matthew Mattei (@noknowscode) · **Status:** ready for review

**What it is:** a portfolio and market terminal dashboard for Uno Platform in an editorial style, with animated SkiaSharp
charts, a watchlist, a stock detail page and a mock trade drawer. All data is mock.

![The dashboard on desktop](.studiolive/screenshots/dashboard-desktop.png)

## What's inside

- **Dashboard:** the portfolio value and its gain, index cards, a scrolling braille ticker tape, an animated performance
  chart (1D to 1Y), holdings, a sector allocation ring, intraday volume, a searchable watchlist with sparklines and
  expandable rows, market news and a trade drawer. Tapping a holding swaps the chart to that stock.
- **Stock detail:** price and OHLC, chart and volume, statistics, position, analyst ratings, about, financials, related
  news and similar holdings.
- **Liveline:** a small animated line-chart library (`Liveline/Liveline.csproj`) drawn with SkiaSharp, used for the main
  charts.
- **Custom controls:** `BrailleRevealControl`, `RevenueBarChartControl`, `SectorRingControl`, `SparklineControl`,
  `VolumeChartControl`, `VolumeSubChartControl`.

![A holding in the chart](.studiolive/screenshots/holding-chart-desktop.png)

![The stock detail page](.studiolive/screenshots/stock-detail-desktop.png)

The data comes from `MockMarketDataService`. Set `FINNHUB_API_KEY` to fill the ticker tape and news with live Finnhub
data; without it nothing leaves the device.

## Built with

- Uno Platform single project, Uno.Sdk 6.7.49 (pinned in `global.json`): desktop and WebAssembly.
- MVUX, Hosting and dependency injection, Uno Toolkit, Material (with Meridian's own palette and fonts), SkiaSharp, Skia
  renderer.

## Run it

You need the .NET 10 SDK. Run `uno-check` first on a fresh machine.

```bash
# Desktop
dotnet run --project Meridian/Meridian.csproj -f net10.0-desktop

# WebAssembly
dotnet run --project Meridian/Meridian.csproj -f net10.0-browserwasm
```

## License

MIT. See [LICENSE](LICENSE).
