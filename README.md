# Meridian

**Owner:** Matthew Mattei (@noknowscode) · **Status:** ready for review

**What it is:** a portfolio and market terminal dashboard for Uno Platform in an editorial style, with animated SkiaSharp
charts, a watchlist, a stock detail page and a mock trade drawer. All data is mock.

![The dashboard on desktop, Light](.studiolive/screenshots/dashboard-light.png)

![The dashboard on desktop, Dark](.studiolive/screenshots/dashboard-dark.png)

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

![The stock detail page, Light](.studiolive/screenshots/stock-detail-light.png)

<p>
  <img src=".studiolive/screenshots/dashboard-phone-light.png" alt="The dashboard on a phone" width="260" />
  <img src=".studiolive/screenshots/stock-detail-phone-dark.png" alt="The stock detail page on a phone, Dark" width="260" />
</p>

The data comes from `MockMarketDataService`. Set `FINNHUB_API_KEY` to fill the ticker tape and news with live Finnhub
data; without it nothing leaves the device.

## Theming, layout and previews

- **Light and Dark:** the app follows the system theme. The brand sits in the Material palette roles
  (`Themes/ColorPaletteOverride.xaml`, Light and Dark), so Studio's Themes tab rebrands it: cream paper, ink text, forest
  green and gold in Light; deep green-black paper, cream text, lifted green and gold in Dark. Market colours (gain, loss),
  tints and chart series live in `Themes/MeridianColors.xaml` with both themes. The SkiaSharp charts, Liveline included,
  read their colours from these resources and redraw when the theme changes.
- **Type and tokens:** `Themes/Typography.xaml` is the only place with font sizes: Meridian styles on the Material type
  ramp in Instrument Serif, IBM Plex Mono and Outfit. Radii, paddings and gutters are in `Themes/Tokens.xaml`.
- **States:** everything that loads data is an MVUX `FeedView` with shared loading, empty and error templates
  (`Themes/FeedStates.xaml`), the Liveline charts and the ticker tape included; Retry refreshes the feed. The selected
  timeframe and the stock shown in the dashboard chart are model states.
- **Responsive:** Toolkit `{utu:Responsive}` breakpoints from 360 to 1920 wide. The watchlist sidebar moves under the
  content below desktop width, cards stack on phones, and the trade drawer goes full width.
- **Hot Design previews:** `Meridian/HotDesignPreviews/` (Debug only) has Loading, Empty, Error and Data previews for the
  dashboard and the stock detail page, driven by `PreviewMarketDataService`, plus the trade drawer and the sector ring and
  volume charts with sample data.

## Everything works

Every control changes something you can see. Orders in the trade drawer (market, limit, stop; buy or sell) run against
an in-memory mock portfolio: holdings, the portfolio value, the performance chart's latest point, the sector
allocation and the stock page's position update, and selling more than
you hold is refused. The stock page's Watchlist button adds or removes the stock from the dashboard watchlist. Search
filters the watchlist, timeframes and Line/Area switch the charts, holdings and View Chart drill the chart into a stock,
and news headlines, Website and SEC Filings open the browser. The header shows whether the NYSE is open right now.
Changes last until the app closes.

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
