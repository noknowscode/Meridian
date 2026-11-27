using Liveline;
using Uno.Extensions.Reactive.UI;
using Meridian.Helpers;
using Meridian.Presentation;
using Meridian.Services;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Media.Animation;

namespace Meridian.Views;

public sealed partial class DashboardPage : Page
{
    private readonly DispatcherTimer _animationTimer;
    private readonly FinnhubService? _finnhub;
    private string? _currentChartTicker;
    // Template elements of the chart and ticker-tape FeedViews (they register themselves on Loaded)
    private LivelineChart? _chart;
    private Border? _chartSettleWrapper;
    private TextBlock? _tapeA, _tapeB, _footerTicker;
    private TranslateTransform? _tapeTranslateA, _tapeTranslateB, _footerTranslate;
    private Border? _gainPill;
    private ItemsRepeater? _newsRepeater;
    private readonly Dictionary<string, IList<double>> _sparklineCache = new();
    private Border? _currentExpandedPanel;
    private Border? _selectedHoldingBorder;
    private Border? _selectedHoldingDot;
    private int _animationFrame;
    private bool _isDrawerAnimating;

    // Cached braille TextBlock references (avoids visual tree walk every tick)
    private readonly List<TextBlock> _brailleActivityBlocks = new();
    private bool _brailleBlocksCached;

    // Brush keys for code-driven states (resolved per theme by ThemeBrushes)
    private const string HoverBorderKey = "SecondaryBrush";
    private const string DefaultBorderKey = "OutlineVariantBrush";
    private const string HoverBackgroundKey = "MeridianCardHoverBrush";
    private const string NoBackgroundKey = "Transparent";

    // Market breathing
    private bool _isMarketOpen;

    // Weighted Paper — spring hover lift
    private Storyboard? _activeCardEnterSb;

    // Weight Whisper — chart gradient density on holding hover
    private double _chartFillTarget = 1.0;
    private double _chartFillCurrent = 1.0;

    // Silence on Leave — chart content exhale
    private Storyboard? _silenceEnterSb;
    private Storyboard? _silenceExitSb;

    // Chart Data Settle — gauge-needle overshoot
    private Storyboard? _chartSettleSb;

    // Tooltip Magnetism — crosshair tracking
    private double _crosshairTargetX = double.NaN;
    private double _crosshairCurrentX = double.NaN;
    private bool _crosshairVisible;

    // Session warmth — hue drifts warmer the longer the session runs (orb base colours from the theme;
    // the teal orb starts 6.5° greener than the green one)
    private readonly DateTime _sessionStartUtc = DateTime.UtcNow;
    private static readonly (string Key, double HueOffset)[] OrbBases =
    [
        ("MeridianOrbGreenColor", 0),
        ("MeridianOrbGoldColor", 0),
        ("MeridianOrbTealColor", 6.5),
    ];

    /// <summary>Market data from the page's view model (the preview stub in Hot Design), else the app's service.</summary>
    private IMarketDataService MarketData =>
        (DataContext as DashboardViewModel)?.Model.MarketData ?? App.Services.GetRequiredService<IMarketDataService>();

    // ── Braille animation constants ──
    private static readonly string[] SpinnerGlyphs = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];
    private static readonly string BraillePulsePattern = "⠀⣀⣤⣴⣶⣷⣿⣷⣶⣴⣤⣀⠀⠀⠀⠀⠀⠀";
    private static readonly string[] BrailleActivityGlyphs = ["⠀", "⣀", "⣤", "⣴", "⣶", "⣷", "⣿"];

    public DashboardPage()
    {
        this.InitializeComponent();

        _finnhub = App.Services?.GetService<FinnhubService>();
        if (_finnhub is not null)
        {
            _finnhub.QuotesUpdated += OnLiveQuotesUpdated;
            _finnhub.NewsUpdated += OnLiveNewsUpdated;
        }

        UpdateClock(); // Initial clock display

        // Single animation timer — 16ms tick (~60fps), clock piggybacks every ~1s
        _animationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _animationTimer.Tick += OnAnimationTick;
        _animationTimer.Start();

        TradeDrawerPanel.CloseRequested += (_, _) => CloseTradeDrawer();
        TradeDrawerPanel.Executor = (order, ct) =>
            ViewModel?.Model.PlaceOrder(order, ct)
            ?? ValueTask.FromResult(new TradeResult(false, "Market data is unavailable."));

        // Keyboard shortcuts (handledEventsToo catches Escape even from focused TextBoxes)
        AddHandler(KeyDownEvent, new KeyEventHandler(OnPageKeyDown), true);

        // Pause animations when window loses focus to save CPU
        var window = (Application.Current as App)?.MainWindow;
        if (window != null)
        {
            window.Activated += OnWindowActivated;
        }

        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
        ActualThemeChanged += OnActualThemeChanged;
        UpdateTimeframeStyles();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (DataContext is not DashboardViewModel)
        {
            DataContext = new DashboardViewModel(App.Services.GetRequiredService<IMarketDataService>());
        }
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateSessionWarmth(force: true);
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs e)
    {
        // CoreWindowActivationState is used across Uno targets
        if (e.WindowActivationState == Windows.UI.Core.CoreWindowActivationState.Deactivated)
            _animationTimer.Stop();
        else
            _animationTimer.Start();
    }

    // ── Lifecycle ──────────────────────────────────────────────────────

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            AnimateCardEntrance();
            UpdateSessionWarmth(force: true);

            _finnhub?.Start();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Page load error: {ex.Message}");
        }
    }

    // Hero gain pill lives in the portfolio FeedView template; it registers itself for the pulse
    private void OnGainPillLoaded(object sender, RoutedEventArgs e) => _gainPill = sender as Border;

    private void OnNewsRepeaterLoaded(object sender, RoutedEventArgs e) => _newsRepeater = sender as ItemsRepeater;

    private void AnimateCardEntrance()
    {
        // Chart card entrance: opacity 0→1 + translateY 24→0, 700ms
        ChartCard.Opacity = 0;
        ChartCardTranslate.Y = 24;

        var fadeIn = new DoubleAnimation
        {
            From = 0, To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(700)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            BeginTime = TimeSpan.FromMilliseconds(150)
        };
        Storyboard.SetTarget(fadeIn, ChartCard);
        Storyboard.SetTargetProperty(fadeIn, "Opacity");

        var slideUp = new DoubleAnimation
        {
            From = 24, To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(700)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            BeginTime = TimeSpan.FromMilliseconds(150)
        };
        Storyboard.SetTarget(slideUp, ChartCard);
        Storyboard.SetTargetProperty(slideUp, "(UIElement.RenderTransform).(TranslateTransform.Y)");

        var sb = new Storyboard();
        sb.Children.Add(fadeIn);
        sb.Children.Add(slideUp);
        sb.Begin();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _animationTimer.Stop();
        _finnhub?.Stop();
        _brailleActivityBlocks.Clear();
        _brailleBlocksCached = false;
        _cardLiftCache.Clear();

        var window = (Application.Current as App)?.MainWindow;
        if (window != null)
            window.Activated -= OnWindowActivated;
    }

    // Watchlist sparklines: filled as the repeater realizes each row (histories cached per ticker)
    private async void OnWatchlistElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        _brailleBlocksCached = false;
        if (args.Element is not FrameworkElement row || row.DataContext is not Stock stock) return;
        var spark = FindDescendant<Controls.SparklineControl>(row);
        if (spark is null) return;

        try
        {
            if (!_sparklineCache.TryGetValue(stock.Ticker, out var points))
            {
                var history = await MarketData.GetStockHistoryAsync(stock.Ticker, CancellationToken.None);
                points = history.TakeLast(24).Select(p => (double)p.Value).ToList();
                _sparklineCache[stock.Ticker] = points;
            }
            // The row may have been recycled for another stock while the history loaded
            if (row.DataContext is not Stock current || current.Ticker != stock.Ticker || points.Count == 0) return;
            spark.Points = points;
            spark.IsPositive = points[^1] >= points[0];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Sparkline load error: {ex.Message}");
        }
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : class
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            if (FindDescendant<T>(child) is { } found) return found;
        }
        return null;
    }

    // ── Trade Drawer (pre-created storyboards) ────────────────────────

    private Storyboard? _drawerOpenSb;
    private Storyboard? _drawerCloseSb;
    private TranslateTransform? _drawerTransform;

    private void EnsureDrawerStoryboards()
    {
        if (_drawerOpenSb != null) return;

        _drawerTransform = new TranslateTransform { X = 420 };
        TradeDrawerPanel.RenderTransform = _drawerTransform;

        // Open storyboard
        var openBackdrop = new DoubleAnimation
        {
            From = 0, To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(openBackdrop, DrawerBackdrop);
        Storyboard.SetTargetProperty(openBackdrop, "Opacity");

        var openSlide = new DoubleAnimation
        {
            From = 420, To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(350)),
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 },
        };
        Storyboard.SetTarget(openSlide, TradeDrawerPanel);
        Storyboard.SetTargetProperty(openSlide, "(UIElement.RenderTransform).(TranslateTransform.X)");

        _drawerOpenSb = new Storyboard();
        _drawerOpenSb.Children.Add(openBackdrop);
        _drawerOpenSb.Children.Add(openSlide);
        _drawerOpenSb.Completed += (_, _) =>
        {
            _isDrawerAnimating = false;
            TradeDrawerPanel.FocusQuantityInput();
        };

        // Close storyboard
        var closeSlide = new DoubleAnimation
        {
            From = 0, To = 420,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
        };
        Storyboard.SetTarget(closeSlide, TradeDrawerPanel);
        Storyboard.SetTargetProperty(closeSlide, "(UIElement.RenderTransform).(TranslateTransform.X)");

        var closeBackdrop = new DoubleAnimation
        {
            From = 1, To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
        };
        Storyboard.SetTarget(closeBackdrop, DrawerBackdrop);
        Storyboard.SetTargetProperty(closeBackdrop, "Opacity");

        _drawerCloseSb = new Storyboard();
        _drawerCloseSb.Children.Add(closeSlide);
        _drawerCloseSb.Children.Add(closeBackdrop);
        _drawerCloseSb.Completed += (_, _) =>
        {
            DrawerBackdrop.Visibility = Visibility.Collapsed;
            TradeDrawerPanel.Visibility = Visibility.Collapsed;
            _isDrawerAnimating = false;
        };
    }

    private void OpenTradeDrawer(Stock stock)
    {
        if (_isDrawerAnimating) return;

        try
        {
            TradeDrawerPanel.SetStock(stock);
            EnsureDrawerStoryboards();

            DrawerBackdrop.Opacity = 0;
            DrawerBackdrop.Visibility = Visibility.Visible;
            TradeDrawerPanel.Visibility = Visibility.Visible;
            _drawerTransform!.X = 420;

            _isDrawerAnimating = true;
            _drawerOpenSb!.Stop();
            _drawerOpenSb.Begin();
        }
        catch (Exception ex)
        {
            _isDrawerAnimating = false;
            System.Diagnostics.Debug.WriteLine($"Trade drawer error: {ex.Message}");
        }
    }

    private void CloseTradeDrawer()
    {
        if (_isDrawerAnimating) return;

        EnsureDrawerStoryboards();
        _isDrawerAnimating = true;
        _drawerCloseSb!.Stop();
        _drawerCloseSb.Begin();
    }

    private void OnDrawerBackdropTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!_isDrawerAnimating) CloseTradeDrawer();
    }

    // ── Animation Timer ───────────────────────────────────────────────

    private void OnAnimationTick(object? sender, object e)
    {
        _animationFrame = (_animationFrame + 1) % 100_000;

        // Smooth ticker scroll every frame (must be 60fps)
        UpdateTickerScroll();

        // Tooltip Magnetism: smooth crosshair tracking (every frame)
        UpdateCrosshair();

        // Pulse animations every 2nd frame (30fps is smooth enough for breathing)
        if (_animationFrame % 2 == 0)
        {
            var phase = (_animationFrame % 188) / 188.0 * Math.PI * 2;
            var sinVal = Math.Sin(phase);
            if (_gainPill?.RenderTransform is ScaleTransform pillScale)
            {
                _gainPill.Opacity = 0.72 + 0.28 * sinVal;
                var scale = 1.0 + 0.02 * sinVal;
                pillScale.ScaleX = scale;
                pillScale.ScaleY = scale;
            }

            if (_selectedHoldingDot != null)
                _selectedHoldingDot.Opacity = 0.4 + 0.6 * (0.5 + 0.5 * sinVal);

            // Market breathing: 5s sinusoidal glow on chart card
            UpdateMarketBreathing();

            // Weight Whisper: smoothly interpolate chart fill opacity
            if (Math.Abs(_chartFillCurrent - _chartFillTarget) > 0.001)
            {
                _chartFillCurrent += (_chartFillTarget - _chartFillCurrent) * 0.08;
                if (_chart is not null) _chart.FillOpacity = _chartFillCurrent;
            }
        }

        // Slower decorative animations
        if (_animationFrame % 5 == 0)
            BrailleSpinner.Text = SpinnerGlyphs[(_animationFrame / 5) % SpinnerGlyphs.Length];

        if (_animationFrame % 9 == 0)
            UpdateBraillePulse();

        if (_animationFrame % 13 == 0)
            UpdateBrailleActivity();

        // Clock update ~1s (62 * 16ms ≈ 992ms)
        if (_animationFrame % 62 == 0)
        {
            UpdateClock();
            _isMarketOpen = MarketHoursHelper.IsMarketOpen();
        }

        // Session warmth: update orb hue every ~10s
        if (_animationFrame % 625 == 0)
            UpdateSessionWarmth();
    }

    // ── Ticker Tape ───────────────────────────────────────────────────

    private double _tickerWidth;
    private bool _tickerPositioned;

    // The marquee's text comes from the Tape feed; the page only scrolls it.
    private void OnTickerTapeLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Grid host) return;
        var blocks = host.Children.OfType<TextBlock>().ToList();
        if (blocks.Count < 2) return;
        (_tapeA, _tapeB) = (blocks[0], blocks[1]);
        _tapeTranslateA = _tapeA.RenderTransform as TranslateTransform;
        _tapeTranslateB = _tapeB.RenderTransform as TranslateTransform;
        _tickerWidth = 0;
        _tickerPositioned = false;

        // ScrollViewer doesn't clip RenderTransform content: clip the marquee to its host
        void Clip() => host.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, host.ActualWidth, host.ActualHeight) };
        host.SizeChanged += (_, _) => Clip();
        Clip();
    }

    private void OnFooterTickerLoaded(object sender, RoutedEventArgs e)
    {
        _footerTicker = sender as TextBlock;
        _footerTranslate = _footerTicker?.RenderTransform as TranslateTransform;
    }

    // Live Finnhub quotes (optional, outside the market data service) replace the mock tape text
    private void OnLiveQuotesUpdated()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_finnhub is null || _tapeA is null || _tapeB is null) return;
            var tape = new TickerTape(_finnhub.GetLatestQuotes().ToImmutableList());
            _tapeA.Text = tape.Text;
            _tapeB.Text = tape.Text;
            if (_footerTicker is not null) _footerTicker.Text = tape.FooterText;

            // Re-measure width after layout (deferred), but don't stop scrolling
            DispatcherQueue.TryEnqueue(() =>
            {
                var w = _tapeA.ActualWidth;
                if (w > 50) _tickerWidth = w;
            });
        });
    }

    private void OnLiveNewsUpdated(IReadOnlyList<NewsItem> news)
    {
        // Called from Finnhub when news arrives — update Market Pulse on UI thread
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_newsRepeater is not null)
                _newsRepeater.ItemsSource = news;
        });
    }

    private void UpdateTickerScroll()
    {
        // Footer ticker scroll with modular reset (prevents float overflow)
        if (_footerTicker is not null && _footerTranslate is not null)
        {
            _footerTranslate.X -= 0.29;
            var fw = _footerTicker.ActualWidth;
            if (fw > 50 && _footerTranslate.X < -fw / 5.0)
                _footerTranslate.X += fw / 5.0;
        }

        if (_tapeA is null || _tapeTranslateA is null || _tapeTranslateB is null) return;

        // Measure once after layout
        if (_tickerWidth <= 0)
        {
            var w = _tapeA.ActualWidth;
            if (w > 50) _tickerWidth = w;
            else return;
        }

        // Position B right after A on first valid measurement
        if (!_tickerPositioned)
        {
            _tickerPositioned = true;
            _tapeTranslateA.X = 0;
            _tapeTranslateB.X = _tickerWidth;
        }

        // Scroll both TextBlocks left
        _tapeTranslateA.X -= 0.95;
        _tapeTranslateB.X -= 0.95;

        // Leapfrog: when fully off-screen left, jump behind the other
        if (_tapeTranslateA.X < -_tickerWidth)
            _tapeTranslateA.X = _tapeTranslateB.X + _tickerWidth;
        if (_tapeTranslateB.X < -_tickerWidth)
            _tapeTranslateB.X = _tapeTranslateA.X + _tickerWidth;
    }

    private int _pulseOffset;
    private void UpdateBraillePulse()
    {
        _pulseOffset = (_pulseOffset + 1) % BraillePulsePattern.Length;
        BraillePulse.Text = BraillePulsePattern[_pulseOffset..] + BraillePulsePattern[.._pulseOffset];
    }

    // ── Braille Activity (cached references) ──────────────────────────

    private int _brailleActivityFrame;
    private readonly System.Text.StringBuilder _brailleActivitySb = new(6);

    private void CacheBrailleBlocks()
    {
        if (_brailleBlocksCached) return;
        _brailleBlocksCached = true;
        _brailleActivityBlocks.Clear();
        FindTaggedBlocks(this, "BrailleActivity", _brailleActivityBlocks);
    }

    private static void FindTaggedBlocks(DependencyObject parent, string tag, List<TextBlock> results)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock tb && tb.Tag as string == tag)
                results.Add(tb);
            else
                FindTaggedBlocks(child, tag, results);
        }
    }

    private void UpdateBrailleActivity()
    {
        CacheBrailleBlocks();
        if (_brailleActivityBlocks.Count == 0) return;

        _brailleActivityFrame = (_brailleActivityFrame + 1) % 10_000;

        foreach (var tb in _brailleActivityBlocks)
        {
            var pct = ExtractPct(tb.DataContext);
            var intensity = Math.Min(1.0, Math.Abs(pct) / 2.0 + 0.15);
            var seed = Math.Abs(tb.DataContext?.GetHashCode() ?? 0) * 0.01;

            _brailleActivitySb.Clear();
            for (int i = 0; i < 6; i++)
            {
                var v = (Math.Sin(_brailleActivityFrame * 0.3 * intensity + i * 0.9 + seed) * 0.5 + 0.5) * intensity;
                var level = (int)Math.Round(v * (BrailleActivityGlyphs.Length - 1));
                _brailleActivitySb.Append(BrailleActivityGlyphs[Math.Clamp(level, 0, BrailleActivityGlyphs.Length - 1)]);
            }
            tb.Text = _brailleActivitySb.ToString();
            tb.Opacity = 0.25 + intensity * 0.65;
        }
    }

    // ── Chart (Liveline) ──────────────────────────────────────────────

    // Chart data comes from the Chart feed (DashboardModel.ChartTicker + Timeframe); the page keeps the
    // pointer crosshair, the Weight Whisper fill and the settle overshoot when a new series arrives.
    private void OnChartLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not LivelineChart chart || chart == _chart) return;
        _chart = chart;
        _chartSettleWrapper = chart.Parent as Border;
        chart.FillOpacity = _chartFillCurrent;
        chart.RegisterPropertyChangedCallback(LivelineChart.DataProperty, (_, _) => PlayChartSettleAnimation());
        PlayChartSettleAnimation();
    }

    private DashboardViewModel? ViewModel => DataContext as DashboardViewModel;

    /// <summary>Shows a stock (or the portfolio, for null) in the performance chart.</summary>
    private void ShowChart(string? ticker)
    {
        _currentChartTicker = ticker;
        ViewModel?.ShowChart.Execute(ticker ?? "");
    }

    // ── Holdings tap ──────────────────────────────────────────────────

    // Item templates bind the records themselves (FeedView hands the repeaters the plain list)
    private static string? ExtractTicker(object? dataContext) => dataContext switch
    {
        Holding h => h.Ticker,
        Stock s => s.Ticker,
        _ => null,
    };

    private void OnHoldingTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not Border tappedBorder) return;
        if (tappedBorder.DataContext is not { } dc) return;

        var ticker = ExtractTicker(dc);
        if (ticker == null) return;

        var isDeselecting = _currentChartTicker == ticker;

        // Clear previous selection
        if (_selectedHoldingBorder != null)
        {
            ThemeBrushes.SetBorderBrushKey(_selectedHoldingBorder, DefaultBorderKey);
            ThemeBrushes.SetBackgroundKey(_selectedHoldingBorder, NoBackgroundKey);
        }
        if (_selectedHoldingDot != null)
            _selectedHoldingDot.Visibility = Visibility.Collapsed;

        if (isDeselecting)
        {
            _selectedHoldingBorder = null;
            _selectedHoldingDot = null;
            ShowChart(null);
        }
        else
        {
            // Highlight new selection
            _selectedHoldingBorder = tappedBorder;
            ThemeBrushes.SetBorderBrushKey(tappedBorder, HoverBorderKey);
            ThemeBrushes.SetBackgroundKey(tappedBorder, HoverBackgroundKey);

            // Find and show the ActiveDot
            _selectedHoldingDot = FindActiveDot(tappedBorder);
            if (_selectedHoldingDot != null)
                _selectedHoldingDot.Visibility = Visibility.Visible;

            ShowChart(ticker);
        }
    }

    private static Border? FindActiveDot(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Border b && b.Tag as string == "ActiveDot")
                return b;
            var found = FindActiveDot(child);
            if (found != null) return found;
        }
        return null;
    }

    private void OnBackButtonClick(object sender, RoutedEventArgs e)
    {
        // Clear holding selection
        if (_selectedHoldingBorder != null)
        {
            ThemeBrushes.SetBorderBrushKey(_selectedHoldingBorder, DefaultBorderKey);
            ThemeBrushes.SetBackgroundKey(_selectedHoldingBorder, NoBackgroundKey);
            _selectedHoldingBorder = null;
        }
        if (_selectedHoldingDot != null)
        {
            _selectedHoldingDot.Visibility = Visibility.Collapsed;
            _selectedHoldingDot = null;
        }
        ShowChart(null);
    }

    // ── Watchlist expand/collapse ─────────────────────────────────────

    private void OnWatchlistRowTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement tappedRow) return;
        if (tappedRow.Parent is not StackPanel parent) return;

        Border? expandedPanel = null;
        foreach (var child in parent.Children)
        {
            if (child is Border b && b.Tag as string == "ExpandedPanel")
            {
                expandedPanel = b;
                break;
            }
        }
        if (expandedPanel is null) return;

        var chevron = FindTaggedElement<TextBlock>(parent, "Chevron");

        // Collapse previous panel (instant if different row)
        if (_currentExpandedPanel != null && _currentExpandedPanel != expandedPanel)
        {
            var prevChevron = FindTaggedElement<TextBlock>(_currentExpandedPanel.Parent as DependencyObject ?? this, "Chevron");
            CollapseWatchlistPanel(_currentExpandedPanel, prevChevron);
        }

        var isExpanding = expandedPanel.Visibility != Visibility.Visible;

        if (isExpanding)
        {
            expandedPanel.Visibility = Visibility.Visible;
            ExpandWatchlistPanel(expandedPanel, chevron);
            _currentExpandedPanel = expandedPanel;
        }
        else
        {
            CollapseWatchlistPanel(expandedPanel, chevron);
            _currentExpandedPanel = null;
        }

        // Invalidate braille cache when watchlist layout changes
        _brailleBlocksCached = false;
    }

    private void ExpandWatchlistPanel(Border panel, TextBlock? chevron)
    {
        // Compute dynamic day-range bar from Stock data
        UpdateDayRangeBar(panel);

        // Panel: fade in + slide down
        var fadeIn = new DoubleAnimation
        {
            From = 0, To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(fadeIn, panel);
        Storyboard.SetTargetProperty(fadeIn, "Opacity");

        var slideDown = new DoubleAnimation
        {
            From = -8, To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(slideDown, panel);
        Storyboard.SetTargetProperty(slideDown, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

        var sb = new Storyboard();
        sb.Children.Add(fadeIn);
        sb.Children.Add(slideDown);
        sb.Begin();

        // Chevron: rotate 0→180°
        if (chevron?.RenderTransform is RotateTransform)
        {
            var rotate = new DoubleAnimation
            {
                To = 180,
                Duration = new Duration(TimeSpan.FromMilliseconds(300)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(rotate, chevron);
            Storyboard.SetTargetProperty(rotate, "(UIElement.RenderTransform).(RotateTransform.Angle)");
            var chevSb = new Storyboard();
            chevSb.Children.Add(rotate);
            chevSb.Begin();
        }
    }

    private static void UpdateDayRangeBar(Border panel)
    {
        if (panel.DataContext is not Stock stock) return;
        if (FindTaggedElement<Grid>(panel, "DayRange") is not { } rangeGrid) return;

        var ratio = stock.DayRangeRatio;
        rangeGrid.ColumnDefinitions[0].Width = new GridLength(ratio, GridUnitType.Star);
        rangeGrid.ColumnDefinitions[2].Width = new GridLength(1.0 - ratio, GridUnitType.Star);
    }

    private void CollapseWatchlistPanel(Border panel, TextBlock? chevron)
    {
        // Panel: fade out + slide up
        var fadeOut = new DoubleAnimation
        {
            To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        Storyboard.SetTarget(fadeOut, panel);
        Storyboard.SetTargetProperty(fadeOut, "Opacity");

        var slideUp = new DoubleAnimation
        {
            To = -8,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        Storyboard.SetTarget(slideUp, panel);
        Storyboard.SetTargetProperty(slideUp, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

        var sb = new Storyboard();
        sb.Children.Add(fadeOut);
        sb.Children.Add(slideUp);
        sb.Completed += (_, _) => panel.Visibility = Visibility.Collapsed;
        sb.Begin();

        // Chevron: rotate back to 0°
        if (chevron?.RenderTransform is RotateTransform)
        {
            var rotate = new DoubleAnimation
            {
                To = 0,
                Duration = new Duration(TimeSpan.FromMilliseconds(300)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(rotate, chevron);
            Storyboard.SetTargetProperty(rotate, "(UIElement.RenderTransform).(RotateTransform.Angle)");
            var chevSb = new Storyboard();
            chevSb.Children.Add(rotate);
            chevSb.Begin();
        }
    }

    private static T? FindTaggedElement<T>(DependencyObject parent, string tag) where T : FrameworkElement
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T fe && fe.Tag as string == tag)
                return fe;
            var found = FindTaggedElement<T>(child, tag);
            if (found != null) return found;
        }
        return null;
    }

    private void OnViewChartFromWatchlist(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            var parent = fe;
            while (parent != null)
            {
                var ticker = ExtractTicker(parent.DataContext);
                if (ticker != null)
                {
                    ShowChart(ticker);
                    return;
                }
                parent = parent.Parent as FrameworkElement;
            }
        }
    }

    // The chart header's TRADE sits in the Chart feed's template: its data carries the stock
    private void OnChartTradeButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FeedViewState { Data: ChartSeries { Stock: { } stock } } })
            OpenTradeDrawer(stock);
    }

    // Watchlist row actions: the row's data is the Stock
    private void OnWatchlistTradeButtonTapped(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Stock stock })
            OpenTradeDrawer(stock);
    }

    // ── Stock Detail navigation ────────────────────────────────────────

    private void OnWatchlistDetailsButtonTapped(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            // Walk up the tree to find the ticker from DataContext
            var parent = fe;
            string? ticker = null;
            while (parent != null && ticker == null)
            {
                ticker = ExtractTicker(parent.DataContext);
                parent = parent.Parent as FrameworkElement;
            }

            if (ticker == null) return;

            Frame.Navigate(typeof(StockDetailPage), ticker);
        }
    }

    private void OnChartDetailsButtonClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentChartTicker)) return;

        Frame.Navigate(typeof(StockDetailPage), _currentChartTicker);
    }

    // ── Hover effects ─────────────────────────────────────────────────

    private void OnCardPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border b)
        {
            ThemeBrushes.SetBorderBrushKey(b, HoverBorderKey);
            ThemeBrushes.SetBackgroundKey(b, HoverBackgroundKey);

            // Weighted Paper: press-down-then-lift spring animation
            AnimateWeightedPaperEnter(b);

            // Weight Whisper: shift chart gradient density proportional to weight
            var marketValue = ExtractMarketValue(b.DataContext);
            if (marketValue > 0)
            {
                var weightRatio = Math.Clamp(marketValue / 22000.0, 0.05, 1.0);
                _chartFillTarget = 1.0 + weightRatio * 0.5;
            }
        }
    }

    private void OnCardPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border b)
        {
            // Don't clear highlight on the selected holding
            if (b == _selectedHoldingBorder) return;
            ThemeBrushes.SetBorderBrushKey(b, DefaultBorderKey);
            ThemeBrushes.SetBackgroundKey(b, NoBackgroundKey);

            // Weighted Paper: return spring
            AnimateWeightedPaperExit(b);

            // Weight Whisper: reset gradient density
            _chartFillTarget = 1.0;
        }
    }

    private void OnRowPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border b) ThemeBrushes.SetBackgroundKey(b, HoverBackgroundKey);
    }

    private void OnRowPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border b) ThemeBrushes.SetBackgroundKey(b, NoBackgroundKey);
    }

    // News item hover slide (translateX 4px per spec)
    private void OnNewsItemPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
            fe.RenderTransform = new TranslateTransform { X = 4 };
    }

    private void OnNewsItemPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
            fe.RenderTransform = null;
    }

    private void OnChartCardPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border b)
        {
            ThemeBrushes.SetBorderBrushKey(b, HoverBorderKey);

            // Card shadow: subtle lift (skip ChartCard — has its own transforms)
            if (sender != ChartCard)
                AnimateCardLift(b, true);
        }

        // Silence on Leave: snap content to full opacity
        if (sender == ChartCard)
        {
            EnsureSilenceStoryboards();
            _silenceExitSb!.Stop();
            _silenceEnterSb!.Begin();
        }
    }

    private void OnChartCardPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border b)
        {
            ThemeBrushes.SetBorderBrushKey(b, DefaultBorderKey);

            if (sender != ChartCard)
                AnimateCardLift(b, false);
        }

        // Silence on Leave: exhale — dip to 92% then recover
        if (sender == ChartCard)
        {
            EnsureSilenceStoryboards();
            _silenceEnterSb!.Stop();
            _silenceExitSb!.Begin();
        }
    }

    // Cached lift storyboards per card to avoid GC pressure on hover
    private readonly Dictionary<Border, (Storyboard Sb, DoubleAnimation TransY, DoubleAnimation ScaleX, DoubleAnimation ScaleY)> _cardLiftCache = new();

    private void AnimateCardLift(Border card, bool lifting)
    {
        if (card.RenderTransform is not CompositeTransform)
        {
            card.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
            card.RenderTransform = new CompositeTransform();
        }

        if (!_cardLiftCache.TryGetValue(card, out var cached))
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = new Duration(TimeSpan.FromMilliseconds(300));

            var translateAnim = new DoubleAnimation { Duration = dur, EasingFunction = ease };
            Storyboard.SetTarget(translateAnim, card);
            Storyboard.SetTargetProperty(translateAnim, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

            var scaleXAnim = new DoubleAnimation { Duration = dur, EasingFunction = ease };
            Storyboard.SetTarget(scaleXAnim, card);
            Storyboard.SetTargetProperty(scaleXAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");

            var scaleYAnim = new DoubleAnimation { Duration = dur, EasingFunction = ease };
            Storyboard.SetTarget(scaleYAnim, card);
            Storyboard.SetTargetProperty(scaleYAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");

            var sb = new Storyboard();
            sb.Children.Add(translateAnim);
            sb.Children.Add(scaleXAnim);
            sb.Children.Add(scaleYAnim);

            cached = (sb, translateAnim, scaleXAnim, scaleYAnim);
            _cardLiftCache[card] = cached;
        }

        cached.TransY.To = lifting ? -3 : 0;
        cached.ScaleX.To = lifting ? 1.008 : 1.0;
        cached.ScaleY.To = lifting ? 1.008 : 1.0;
        cached.Sb.Stop();
        cached.Sb.Begin();
    }

    private void UpdateClock()
    {
        ClockText.Text = DateTime.Now.ToString("ddd, MMM d · hh:mm:ss tt");
    }

    // ── Market Breathing ─────────────────────────────────────────────

    private void UpdateMarketBreathing()
    {
        if (_isMarketOpen)
        {
            // 5-second sinusoidal cycle (313 frames at 16ms ≈ 5s)
            var breathPhase = (_animationFrame % 313) / 313.0 * Math.PI * 2;
            var breathVal = (Math.Sin(breathPhase) + 1) / 2; // 0 to 1
            ChartBreathingGlow.Opacity = breathVal * 0.15;
        }
        else if (ChartBreathingGlow.Opacity > 0)
        {
            // Ease-out fade when market closes (~1.2s)
            ChartBreathingGlow.Opacity *= 0.95;
            if (ChartBreathingGlow.Opacity < 0.001) ChartBreathingGlow.Opacity = 0;
        }
    }

    // ── Session Warmth ───────────────────────────────────────────────

    private void UpdateSessionWarmth(bool force = false)
    {
        var elapsed = (DateTime.UtcNow - _sessionStartUtc).TotalSeconds;
        var hueShift = Math.Min(elapsed * 0.02, 25.0);
        if (hueShift < 0.1 && !force) return; // No visible change yet

        GradientStop[] stops = [Orb1Center, Orb2Center, Orb3Center];
        for (var i = 0; i < stops.Length; i++)
        {
            var baseColor = ThemeLookup.Color(this, OrbBases[i].Key);
            var (h, sat, l) = ColorToHsl(baseColor);
            stops[i].Color = HslToColor(h + OrbBases[i].HueOffset + hueShift, sat, l, baseColor.A);
        }
    }

    private static (double H, double S, double L) ColorToHsl(Windows.UI.Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, h = 0, sat = 0;
        if (max != min)
        {
            var d = max - min;
            sat = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0)
                : max == g ? (b - r) / d + 2
                : (r - g) / d + 4;
            h *= 60;
        }
        return (h, sat, l);
    }

    private static Windows.UI.Color HslToColor(double h, double s, double l, byte a)
    {
        h %= 360;
        if (h < 0) h += 360;
        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        var m = l - c / 2;

        double r, g, b;
        if (h < 60) { r = c; g = x; b = 0; }
        else if (h < 120) { r = x; g = c; b = 0; }
        else if (h < 180) { r = 0; g = c; b = x; }
        else if (h < 240) { r = 0; g = x; b = c; }
        else if (h < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }

        return Windows.UI.Color.FromArgb(a,
            (byte)((r + m) * 255),
            (byte)((g + m) * 255),
            (byte)((b + m) * 255));
    }

    // ── Data-Driven Braille Helper ───────────────────────────────────

    private static double ExtractPct(object? dataContext) => dataContext is Stock s ? (double)s.Pct : 0;

    // ── Weighted Paper ───────────────────────────────────────────────

    private void AnimateWeightedPaperEnter(Border card)
    {
        if (card.RenderTransform is not CompositeTransform) return;

        _activeCardEnterSb?.Stop();

        // TranslateY: press → lift → settle back to origin
        var translateAnim = new DoubleAnimationUsingKeyFrames();
        translateAnim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
        translateAnim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.5, KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80)) });
        translateAnim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = -2,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 4 }
        });
        translateAnim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 0,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        Storyboard.SetTarget(translateAnim, card);
        Storyboard.SetTargetProperty(translateAnim, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

        // Scale: subtle elevation once settled — card feels like it's floating
        var scaleXAnim = new DoubleAnimationUsingKeyFrames();
        scaleXAnim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)) });
        scaleXAnim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.015,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        Storyboard.SetTarget(scaleXAnim, card);
        Storyboard.SetTargetProperty(scaleXAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");

        var scaleYAnim = new DoubleAnimationUsingKeyFrames();
        scaleYAnim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)) });
        scaleYAnim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.015,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        Storyboard.SetTarget(scaleYAnim, card);
        Storyboard.SetTargetProperty(scaleYAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");

        _activeCardEnterSb = new Storyboard();
        _activeCardEnterSb.Children.Add(translateAnim);
        _activeCardEnterSb.Children.Add(scaleXAnim);
        _activeCardEnterSb.Children.Add(scaleYAnim);
        _activeCardEnterSb.Begin();
    }

    private void AnimateWeightedPaperExit(Border card)
    {
        if (card.RenderTransform is not CompositeTransform) return;

        _activeCardEnterSb?.Stop();

        var translateAnim = new DoubleAnimation
        {
            To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(translateAnim, card);
        Storyboard.SetTargetProperty(translateAnim, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

        var scaleXAnim = new DoubleAnimation
        {
            To = 1.0,
            Duration = new Duration(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(scaleXAnim, card);
        Storyboard.SetTargetProperty(scaleXAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");

        var scaleYAnim = new DoubleAnimation
        {
            To = 1.0,
            Duration = new Duration(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(scaleYAnim, card);
        Storyboard.SetTargetProperty(scaleYAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");

        var sb = new Storyboard();
        sb.Children.Add(translateAnim);
        sb.Children.Add(scaleXAnim);
        sb.Children.Add(scaleYAnim);
        sb.Begin();
    }

    // ── Silence on Leave ─────────────────────────────────────────────

    private void EnsureSilenceStoryboards()
    {
        if (_silenceEnterSb != null) return;

        // Enter: snap to 1.0 (150ms)
        var enterAnim = new DoubleAnimation
        {
            To = 1.0,
            Duration = new Duration(TimeSpan.FromMilliseconds(150)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        Storyboard.SetTarget(enterAnim, ChartContentLayer);
        Storyboard.SetTargetProperty(enterAnim, "Opacity");

        _silenceEnterSb = new Storyboard();
        _silenceEnterSb.Children.Add(enterAnim);

        // Exit: hold → dip → recover (200ms delay, 200ms dip, 400ms recovery)
        var exitAnim = new DoubleAnimationUsingKeyFrames();
        exitAnim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
        exitAnim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200)) });
        exitAnim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 0.92,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        exitAnim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.0,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(800)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        });
        Storyboard.SetTarget(exitAnim, ChartContentLayer);
        Storyboard.SetTargetProperty(exitAnim, "Opacity");

        _silenceExitSb = new Storyboard();
        _silenceExitSb.Children.Add(exitAnim);
    }

    // ── Scroll Anticipation ─────────────────────────────────────────

    private void OnWatchlistScrollChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        if (sender is not ScrollViewer sv || sv.Parent is not Grid host) return;
        bool atTop = sv.VerticalOffset < 4;
        bool atBottom = sv.ScrollableHeight < 1 || sv.VerticalOffset + sv.ViewportHeight >= sv.ScrollableHeight - 4;

        foreach (var child in host.Children)
        {
            if (child is Border { Tag: "TopMask" } top) top.Opacity = atTop ? 0 : 1;
            else if (child is Border { Tag: "BottomMask" } bottom) bottom.Opacity = atBottom ? 0 : 1;
        }
    }

    // ── Weight Whisper Helper ────────────────────────────────────────

    private static double ExtractMarketValue(object? dataContext) => dataContext is Holding h ? (double)h.MarketValue : 0;

    // ── Chart Data Settle ────────────────────────────────────────────

    private void PlayChartSettleAnimation()
    {
        _chartSettleSb?.Stop();
        if (_chartSettleWrapper is null) return;

        // Gauge-needle overshoot: fires 800ms after data push (lerp mostly converged)
        var anim = new DoubleAnimationUsingKeyFrames
        {
            BeginTime = TimeSpan.FromMilliseconds(800)
        };
        anim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
        anim.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 1.04, KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100)) });
        // (A KeySpline can't undershoot: control points must stay within 0..1, so ease into the dip instead)
        anim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 0.99,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        });
        anim.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.0,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });

        Storyboard.SetTarget(anim, _chartSettleWrapper);
        Storyboard.SetTargetProperty(anim, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");

        _chartSettleSb = new Storyboard();
        _chartSettleSb.Children.Add(anim);
        _chartSettleSb.Begin();
    }

    // ── Tooltip Magnetism ────────────────────────────────────────────

    private void OnChartPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not UIElement chart) return;
        var pos = e.GetCurrentPoint(chart).Position;
        _crosshairTargetX = pos.X;
        _crosshairVisible = true;
    }

    private void OnChartPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _crosshairVisible = false;
    }

    private void UpdateCrosshair()
    {
        if (!_crosshairVisible)
        {
            if (!double.IsNaN(_crosshairCurrentX))
            {
                _crosshairCurrentX = double.NaN;
                if (_chart is not null) _chart.CrosshairX = double.NaN;
            }
            return;
        }

        if (double.IsNaN(_crosshairTargetX)) return;

        if (double.IsNaN(_crosshairCurrentX))
            _crosshairCurrentX = _crosshairTargetX;
        else
            _crosshairCurrentX += (_crosshairTargetX - _crosshairCurrentX) * 0.45;

        if (_chart is not null) _chart.CrosshairX = _crosshairCurrentX;
    }

    // ── Ink Spread (Timeframe Buttons) ───────────────────────────────

    private string _activeTimeframe = "3M";

    private void OnTimeframeClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tf) return;
        if (tf == _activeTimeframe) return;

        _activeTimeframe = tf;
        UpdateTimeframeStyles();
        AnimateTimeframeInk(btn);
        // The button's SelectTimeframe command updates the Timeframe state; the Chart feed reloads
    }

    private void UpdateTimeframeStyles()
    {
        foreach (var child in TimeframeSelector.Children)
        {
            if (child is Button b && b.Tag is string tf)
            {
                bool active = tf == _activeTimeframe;
                ThemeBrushes.SetBackgroundKey(b, active ? "MeridianGainBgTintBrush" : NoBackgroundKey);
                ThemeBrushes.SetForegroundKey(b, active ? "MeridianGainBrush" : "MeridianTextSubtleBrush");
                ThemeBrushes.SetBorderBrushKey(b, active ? "MeridianGainBrush" : NoBackgroundKey);
                b.BorderThickness = active ? new Thickness(0, 0, 0, 2) : new Thickness(0);
            }
        }
    }

    private void AnimateTimeframeInk(Button btn)
    {
        btn.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        btn.RenderTransform = new CompositeTransform();

        // Press-down then overshoot-spring — visible at small button scale
        var animX = new DoubleAnimationUsingKeyFrames();
        animX.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 0.75, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
        animX.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.0,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 5 }
        });
        Storyboard.SetTarget(animX, btn);
        Storyboard.SetTargetProperty(animX, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");

        var animY = new DoubleAnimationUsingKeyFrames();
        animY.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 0.75, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
        animY.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.0,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400)),
            EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 5 }
        });
        Storyboard.SetTarget(animY, btn);
        Storyboard.SetTargetProperty(animY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");

        // Brief opacity flash to sell the "ink" effect
        var flash = new DoubleAnimationUsingKeyFrames();
        flash.KeyFrames.Add(new LinearDoubleKeyFrame
            { Value = 0.5, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
        flash.KeyFrames.Add(new EasingDoubleKeyFrame
        {
            Value = 1.0,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        Storyboard.SetTarget(flash, btn);
        Storyboard.SetTargetProperty(flash, "Opacity");

        var sb = new Storyboard();
        sb.Children.Add(animX);
        sb.Children.Add(animY);
        sb.Children.Add(flash);
        sb.Begin();
    }

    // ── Search Focus Ring ────────────────────────────────────────────

    private void OnSearchFocused(object sender, RoutedEventArgs e)
    {
        // WinUI TextBox overrides BorderBrush in focused VisualState,
        // so we animate the wrapper Border instead
        ThemeBrushes.SetBorderBrushKey(SearchFocusRing, HoverBorderKey);
        SearchFocusRing.BorderThickness = new Thickness(2);
    }

    private void OnSearchUnfocused(object sender, RoutedEventArgs e)
    {
        ThemeBrushes.SetBorderBrushKey(SearchFocusRing, DefaultBorderKey);
        SearchFocusRing.BorderThickness = new Thickness(1);
    }

    // ── Keyboard Shortcuts ───────────────────────────────────────────

    private void OnPageKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        var ctrl = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        // Ctrl+K → focus search
        if (ctrl && e.Key == Windows.System.VirtualKey.K)
        {
            SearchBox.Focus(FocusState.Programmatic);
            e.Handled = true;
            return;
        }

        // Escape → contextual dismiss (drawer → search → holding selection)
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            if (TradeDrawerPanel.Visibility == Visibility.Visible)
            {
                CloseTradeDrawer();
            }
            else if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
                Focus(FocusState.Programmatic); // unfocus search box
            }
            else if (_currentChartTicker != null)
            {
                OnBackButtonClick(this, new RoutedEventArgs());
            }
            e.Handled = true;
        }
    }
}
