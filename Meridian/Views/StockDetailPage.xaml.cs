using Liveline;
using Meridian.Helpers;
using Meridian.Presentation;
using Meridian.Services;
using Microsoft.UI.Xaml.Media.Animation;
using Uno.Extensions.Reactive.UI;
using Windows.UI.Text;

namespace Meridian.Views;

/// <summary>
/// Stock detail. Data, the chart series, the watchlist toggle and orders go through
/// <see cref="StockDetailViewModel"/> and FeedViews; this code-behind keeps view-only concerns:
/// Line/Area and the chart crosshair, the trade drawer's motion, the entrance cascade, row
/// staggers and the breathing indicators.
/// </summary>
public sealed partial class StockDetailPage : Page
{
	private Stock? _stock;
	private string _currentTimeframe = "3M";
	private string _currentChartType = "Area";
	private string _currentPeriod = "Annual";

	// Consolidated animation timer
	private DispatcherTimer? _animationTimer;
	private int _animationFrame;

	// Tooltip Magnetism
	private double _crosshairTargetX = double.NaN;
	private double _crosshairCurrentX = double.NaN;
	private bool _crosshairVisible;

	private static readonly string[] SpinnerGlyphs = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];
	private static readonly string[] BrailleActivityGlyphs = ["⠀", "⣀", "⣤", "⣴", "⣶", "⣷", "⣿"];
	private readonly System.Text.StringBuilder _brailleSb = new(4);

	// Template elements animated from the tick (they register themselves when their FeedView shows data)
	private Border? _gainPill;
	private Border? _newsRecencyDot;
	private TextBlock? _brailleSpinner;
	private TextBlock? _brailleActivity;

	public StockDetailPage()
	{
		this.InitializeComponent();
		Loaded += (_, _) => StartAnimationTimer();
		TradeDrawerPanel.Executor = (order, ct) =>
			(DataContext as StockDetailViewModel)?.Model.PlaceOrder(order, ct)
			?? ValueTask.FromResult(new TradeResult(false, "Market data is unavailable."));
		UpdateTimeframeButtons();
		UpdateChartTypeButtons();
		UpdatePeriodToggle();
	}

	protected override void OnNavigatedTo(NavigationEventArgs e)
	{
		base.OnNavigatedTo(e);
		var ticker = e.Parameter switch
		{
			Stock stock => stock.Ticker,
			string symbol => symbol,
			_ => null,
		};

		if (string.IsNullOrEmpty(ticker))
		{
			if (Frame.CanGoBack) Frame.GoBack();
			return;
		}

		DataContext = new StockDetailViewModel(App.Services.GetRequiredService<IMarketDataService>(), ticker);
	}

	protected override void OnNavigatedFrom(NavigationEventArgs e)
	{
		base.OnNavigatedFrom(e);
		_animationTimer?.Stop();
		_animationTimer = null;
	}

	private void StartAnimationTimer()
	{
		AnimatePageEntrance();

		if (_animationTimer is null)
		{
			_animationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
			_animationTimer.Tick += OnAnimationTick;
		}
		_animationTimer.Start();
	}

	// ═══════════════════════════════════════════════════
	// CHART
	// ═══════════════════════════════════════════════════

	// Chart data comes from the Chart feed (StockDetailModel.Timeframe); the page keeps the Line/Area
	// toggle and the pointer crosshair, which are view-only.
	private LivelineChart? _stockChart;

	private void OnStockChartLoaded(object sender, RoutedEventArgs e)
	{
		_stockChart = sender as LivelineChart;
		if (_stockChart is not null) _stockChart.ShowFill = _currentChartType == "Area";
	}

	private void OnTimeframeClick(object sender, RoutedEventArgs e)
	{
		if (sender is Button btn && btn.Tag is string tf)
		{
			_currentTimeframe = tf;
			UpdateTimeframeButtons(); // the button's SelectTimeframe command reloads the Chart feed
		}
	}

	private void UpdateTimeframeButtons()
	{
		foreach (var child in TimeframeButtons.Children)
		{
			if (child is Button btn)
			{
				var isActive = (string)btn.Tag == _currentTimeframe;
				ThemeBrushes.SetForegroundKey(btn, isActive ? "MeridianGainBrush" : "MeridianTextSubtleBrush");
				btn.FontWeight = isActive ? new FontWeight(600) : new FontWeight(400);
			}
		}
	}

	private void OnChartTypeClick(object sender, RoutedEventArgs e)
	{
		if (sender is Button btn && btn.Tag is string type)
		{
			_currentChartType = type;
			if (_stockChart is not null) _stockChart.ShowFill = type == "Area";
			UpdateChartTypeButtons();
		}
	}

	private void UpdateChartTypeButtons() => UpdateSegment(ChartTypeButtons, _currentChartType);

	private static void UpdateSegment(Panel segment, string active)
	{
		foreach (var child in segment.Children)
		{
			if (child is Button btn)
			{
				var isActive = (string)btn.Tag == active;
				ThemeBrushes.SetBackgroundKey(btn, isActive ? "SurfaceBrush" : "Transparent");
				ThemeBrushes.SetForegroundKey(btn, isActive ? "OnSurfaceBrush" : "MeridianTextSubtleBrush");
			}
		}
	}

	// ── Tooltip Magnetism ──────────────────────────────

	private void OnStockChartPointerMoved(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		if (sender is not UIElement chart) return;
		var pos = e.GetCurrentPoint(chart).Position;
		_crosshairTargetX = pos.X;
		_crosshairVisible = true;
	}

	private void OnStockChartPointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		_crosshairVisible = false;
	}

	// ── Consolidated Animation Tick ────────────────────

	private void OnAnimationTick(object? sender, object e)
	{
		_animationFrame = (_animationFrame + 1) % 100_000;

		// Crosshair tracking (every frame)
		UpdateCrosshair();

		// 30fps cadence (every 2nd frame): gain pill glow, news dot
		if (_animationFrame % 2 == 0)
		{
			UpdateGainPillGlow();
			UpdateNewsRecencyDot();
		}

		// Braille spinner (~12fps, every 5 frames)
		if (_animationFrame % 5 == 0 && _brailleSpinner is not null)
			_brailleSpinner.Text = SpinnerGlyphs[(_animationFrame / 5) % SpinnerGlyphs.Length];

		// Braille activity (~5fps, every 13 frames)
		if (_animationFrame % 13 == 0)
			UpdateBrailleActivity();
	}

	private void UpdateCrosshair()
	{
		if (!_crosshairVisible)
		{
			if (!double.IsNaN(_crosshairCurrentX))
			{
				_crosshairCurrentX = double.NaN;
				if (_stockChart is not null) _stockChart.CrosshairX = double.NaN;
			}
			return;
		}

		if (double.IsNaN(_crosshairTargetX)) return;

		if (double.IsNaN(_crosshairCurrentX))
			_crosshairCurrentX = _crosshairTargetX;
		else
			_crosshairCurrentX += (_crosshairTargetX - _crosshairCurrentX) * 0.35;

		if (_stockChart is not null) _stockChart.CrosshairX = _crosshairCurrentX;
	}

	private void UpdateGainPillGlow()
	{
		if (_gainPill?.RenderTransform is not ScaleTransform st) return;
		var phase = (_animationFrame % 188) / 188.0 * Math.PI * 2;
		var sinVal = Math.Sin(phase);
		_gainPill.Opacity = 0.72 + 0.28 * sinVal;
		var scale = 1.0 + 0.02 * sinVal;
		st.ScaleX = scale;
		st.ScaleY = scale;
	}

	private void UpdateBrailleActivity()
	{
		if (_brailleActivity is null || _stock is null) return;
		var intensity = Math.Min(1.0, Math.Abs((double)_stock.Pct) / 2.0 + 0.15);
		_brailleSb.Clear();
		for (var i = 0; i < 4; i++)
		{
			var v = (Math.Sin(_animationFrame * 0.3 * intensity + i * 0.9) * 0.5 + 0.5) * intensity;
			var level = (int)Math.Round(v * (BrailleActivityGlyphs.Length - 1));
			_brailleSb.Append(BrailleActivityGlyphs[Math.Clamp(level, 0, BrailleActivityGlyphs.Length - 1)]);
		}
		_brailleActivity.Text = _brailleSb.ToString();
		_brailleActivity.Opacity = 0.25 + intensity * 0.65;
	}

	private void UpdateNewsRecencyDot()
	{
		if (_newsRecencyDot is null) return;
		var dotPhase = (_animationFrame % 156) / 156.0 * Math.PI * 2;
		var sinVal = Math.Sin(dotPhase);
		_newsRecencyDot.Opacity = 0.4 + 0.6 * (0.5 + 0.5 * sinVal);
		var scale = 0.8 + 0.3 * (0.5 + 0.5 * sinVal);
		if (_newsRecencyDot.RenderTransform is CompositeTransform ct)
		{
			ct.ScaleX = scale;
			ct.ScaleY = scale;
		}
	}

	// ── Template elements register themselves for the tick ──

	private void OnGainPillLoaded(object sender, RoutedEventArgs e) => _gainPill = sender as Border;
	private void OnBrailleSpinnerLoaded(object sender, RoutedEventArgs e) => _brailleSpinner = sender as TextBlock;

	// The header's activity glyphs sit in the Hero feed's template: their data is the stock the
	// trade drawer and the activity intensity use
	private void OnBrailleActivityLoaded(object sender, RoutedEventArgs e)
	{
		if (sender is not TextBlock activity) return;
		_brailleActivity = activity;
		ReadHeroStock(activity);
		activity.DataContextChanged += (s, _) => ReadHeroStock(s);
	}

	private void ReadHeroStock(FrameworkElement element)
	{
		if (DataOf<PriceHero>(element) is { } hero) _stock = hero.Stock;
	}

	private static T? DataOf<T>(FrameworkElement element) where T : class =>
		(element.DataContext as FeedViewState)?.Data as T;

	private void OnRecencyDotLoaded(object sender, RoutedEventArgs e)
	{
		if (sender is Border { Visibility: Visibility.Visible } dot) _newsRecencyDot = dot;
	}

	// ── Row staggers (ItemsRepeater hands over each realized row) ──

	private void OnOhlcElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args) =>
		AnimateEntrance((FrameworkElement)args.Element, 300, 400 + args.Index * 60, translateY: 6);

	private void OnStatRowPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args) =>
		AnimateEntrance((FrameworkElement)args.Element, 300, args.Index * 35, translateX: 6);

	private void OnFinancialRowPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args) =>
		AnimateEntrance((FrameworkElement)args.Element, 350, args.Index * 80, translateY: 8);

	private void OnSimilarRowPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
	{
		if (args.Element is Grid row && row.Children.OfType<Controls.SparklineControl>().FirstOrDefault() is { } spark)
			AnimateEntrance(spark, 300, args.Index * 100);
	}

	// ── Stagger Animation Helper ───────────────────────

	private static void AnimateEntrance(FrameworkElement element, int durationMs, int delayMs,
		double translateX = 0, double translateY = 0)
	{
		element.Opacity = 0;
		element.RenderTransform = new CompositeTransform { TranslateX = translateX, TranslateY = translateY };

		var sb = new Storyboard();

		var fadeIn = new DoubleAnimation
		{
			From = 0, To = 1,
			Duration = new Duration(TimeSpan.FromMilliseconds(durationMs)),
			BeginTime = TimeSpan.FromMilliseconds(delayMs),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		};
		Storyboard.SetTarget(fadeIn, element);
		Storyboard.SetTargetProperty(fadeIn, "Opacity");
		sb.Children.Add(fadeIn);

		if (translateX != 0)
		{
			var slideX = new DoubleAnimation
			{
				From = translateX, To = 0,
				Duration = new Duration(TimeSpan.FromMilliseconds(durationMs)),
				BeginTime = TimeSpan.FromMilliseconds(delayMs),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(slideX, element);
			Storyboard.SetTargetProperty(slideX, "(UIElement.RenderTransform).(CompositeTransform.TranslateX)");
			sb.Children.Add(slideX);
		}

		if (translateY != 0)
		{
			var slideY = new DoubleAnimation
			{
				From = translateY, To = 0,
				Duration = new Duration(TimeSpan.FromMilliseconds(durationMs)),
				BeginTime = TimeSpan.FromMilliseconds(delayMs),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(slideY, element);
			Storyboard.SetTargetProperty(slideY, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");
			sb.Children.Add(slideY);
		}

		sb.Begin();
	}

	// ═══════════════════════════════════════════════════
	// ANALYST CONSENSUS
	// ═══════════════════════════════════════════════════

	private static AnalystView? AnalystOf(FrameworkElement element) => DataOf<AnalystView>(element);

	private void OnRatingBarLoaded(object sender, RoutedEventArgs e)
	{
		if (sender is not Grid bar || AnalystOf(bar) is not { } analyst) return;
		bar.ColumnDefinitions[0].Width = new GridLength(analyst.Data.BuyCount, GridUnitType.Star);
		bar.ColumnDefinitions[1].Width = new GridLength(analyst.Data.HoldCount, GridUnitType.Star);
		bar.ColumnDefinitions[2].Width = new GridLength(analyst.Data.SellCount, GridUnitType.Star);
	}

	// Price target dot spring (#8): from the left of the track to the current price
	private void OnPriceTargetDotLoaded(object sender, RoutedEventArgs e)
	{
		if (sender is not Border dot || AnalystOf(dot) is not { } analyst) return;
		if (dot.Parent is not FrameworkElement track) return;
		var trackWidth = track.ActualWidth - dot.Width;
		if (trackWidth <= 0) return;

		dot.RenderTransform = new TranslateTransform();
		var springAnim = new DoubleAnimation
		{
			From = 0, To = analyst.TargetRatio * trackWidth,
			Duration = new Duration(TimeSpan.FromMilliseconds(900)),
			BeginTime = TimeSpan.FromMilliseconds(600),
			EasingFunction = new ElasticEase
			{
				Oscillations = 1, Springiness = 8,
				EasingMode = EasingMode.EaseOut,
			},
		};
		Storyboard.SetTarget(springAnim, dot);
		Storyboard.SetTargetProperty(springAnim, "(UIElement.RenderTransform).(TranslateTransform.X)");
		var sb = new Storyboard();
		sb.Children.Add(springAnim);
		sb.Begin();
	}

	// ═══════════════════════════════════════════════════
	// ABOUT CARD
	// ═══════════════════════════════════════════════════

	private void OnReadMoreClick(object sender, RoutedEventArgs e)
	{
		if (sender is not Button readMore || readMore.Parent is not Panel card) return;
		if (card.Children.OfType<TextBlock>().FirstOrDefault(t => t.Tag as string == "AboutDescription") is not { } description) return;
		var expanding = description.MaxLines != 0;

		// About smooth expand (#12): fade transition
		var fadeOut = new DoubleAnimation
		{
			To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(150)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
		};
		Storyboard.SetTarget(fadeOut, description);
		Storyboard.SetTargetProperty(fadeOut, "Opacity");
		var sb = new Storyboard();
		sb.Children.Add(fadeOut);
		sb.Completed += (_, _) =>
		{
			description.MaxLines = expanding ? 0 : 3;
			description.TextTrimming = expanding ? TextTrimming.None : TextTrimming.CharacterEllipsis;
			readMore.Content = expanding ? "Show less" : "Read more";

			var fadeIn = new DoubleAnimation
			{
				From = 0, To = 1,
				Duration = new Duration(TimeSpan.FromMilliseconds(expanding ? 300 : 200)),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(fadeIn, description);
			Storyboard.SetTargetProperty(fadeIn, "Opacity");
			var sbIn = new Storyboard();
			sbIn.Children.Add(fadeIn);
			sbIn.Begin();
		};
		sb.Begin();
	}

	// ═══════════════════════════════════════════════════
	// FINANCIALS CARD
	// ═══════════════════════════════════════════════════

	// The period command (SelectPeriod) refreshes the feed; this keeps the toggle's look in step
	private void OnPeriodToggleClick(object sender, RoutedEventArgs e)
	{
		if (sender is Button btn && btn.Tag is string period)
		{
			_currentPeriod = period;
			UpdatePeriodToggle();
		}
	}

	private void UpdatePeriodToggle() => UpdateSegment(PeriodToggle, _currentPeriod);

	// ═══════════════════════════════════════════════════
	// SIMILAR HOLDINGS
	// ═══════════════════════════════════════════════════

	private void OnSimilarRowTapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
	{
		if (sender is FrameworkElement { DataContext: SimilarRow row })
		{
			Frame.Navigate(typeof(StockDetailPage), row.Stock.Ticker);
		}
	}

	private void OnSimilarRowPointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		if (sender is Grid row) ThemeBrushes.SetBackgroundKey(row, "MeridianSurfaceHoverBrush");
	}

	private void OnSimilarRowPointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		if (sender is Grid row) ThemeBrushes.SetBackgroundKey(row, "Transparent");
	}

	// ═══════════════════════════════════════════════════
	// NAVIGATION
	// ═══════════════════════════════════════════════════

	private void OnBackButtonClick(object sender, RoutedEventArgs e)
	{
		if (Frame?.CanGoBack == true)
			Frame.GoBack();
	}

	// Back button trail (#14)
	private void OnBackButtonPointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		var sb = new Storyboard();
		var arrowSlide = new DoubleAnimation
		{
			To = -3, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		};
		Storyboard.SetTarget(arrowSlide, BackArrowTranslate);
		Storyboard.SetTargetProperty(arrowSlide, "X");
		var trailExtend = new DoubleAnimation
		{
			To = 40, Duration = new Duration(TimeSpan.FromMilliseconds(250)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		};
		Storyboard.SetTarget(trailExtend, BackTrailLine);
		Storyboard.SetTargetProperty(trailExtend, "Width");
		sb.Children.Add(arrowSlide);
		sb.Children.Add(trailExtend);
		sb.Begin();
	}

	private void OnBackButtonPointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
	{
		var sb = new Storyboard();
		var arrowReturn = new DoubleAnimation
		{
			To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		};
		Storyboard.SetTarget(arrowReturn, BackArrowTranslate);
		Storyboard.SetTargetProperty(arrowReturn, "X");
		var trailRetract = new DoubleAnimation
		{
			To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		};
		Storyboard.SetTarget(trailRetract, BackTrailLine);
		Storyboard.SetTargetProperty(trailRetract, "Width");
		sb.Children.Add(arrowReturn);
		sb.Children.Add(trailRetract);
		sb.Begin();
	}

	// ═══════════════════════════════════════════════════
	// TRADE
	// ═══════════════════════════════════════════════════

	private TranslateTransform? _drawerTransform;
	private Storyboard? _drawerOpenSb;
	private Storyboard? _drawerCloseSb;
	private bool _isDrawerAnimating;

	private void OnTradeButtonClick(object sender, RoutedEventArgs e)
	{
		if (_stock is not null) OpenTradeDrawer(_stock);
	}

	private void OnSellAllClick(object sender, RoutedEventArgs e)
	{
		if (_stock is null || sender is not FrameworkElement button) return;
		OpenTradeDrawer(_stock, isSell: true, prefillQty: DataOf<PositionView>(button)?.Holding.Shares ?? 0);
	}

	private void OpenTradeDrawer(Stock stock, bool isSell = false, int prefillQty = 0)
	{
		if (_isDrawerAnimating) return;

		TradeDrawerPanel.SetStock(stock, isSell, prefillQty);
		EnsureDrawerStoryboards();

		DrawerBackdrop.Opacity = 0;
		DrawerBackdrop.Visibility = Visibility.Visible;
		TradeDrawerPanel.Visibility = Visibility.Visible;
		_drawerTransform!.X = 420;

		_isDrawerAnimating = true;
		_drawerOpenSb!.Stop();
		_drawerOpenSb.Begin();
	}

	private void CloseTradeDrawer()
	{
		if (_isDrawerAnimating) return;
		_isDrawerAnimating = true;
		_drawerCloseSb?.Stop();
		_drawerCloseSb?.Begin();
	}

	private void OnDrawerBackdropTapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
	{
		CloseTradeDrawer();
	}

	private void EnsureDrawerStoryboards()
	{
		if (_drawerOpenSb != null) return;

		_drawerTransform = new TranslateTransform();
		TradeDrawerPanel.RenderTransform = _drawerTransform;

		// Open animation
		_drawerOpenSb = new Storyboard();
		var openSlide = new DoubleAnimation
		{
			From = 420, To = 0,
			Duration = new Duration(TimeSpan.FromMilliseconds(350)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		};
		Storyboard.SetTarget(openSlide, _drawerTransform);
		Storyboard.SetTargetProperty(openSlide, "X");
		var openBackdrop = new DoubleAnimation
		{
			From = 0, To = 1,
			Duration = new Duration(TimeSpan.FromMilliseconds(250)),
		};
		Storyboard.SetTarget(openBackdrop, DrawerBackdrop);
		Storyboard.SetTargetProperty(openBackdrop, "Opacity");
		_drawerOpenSb.Children.Add(openSlide);
		_drawerOpenSb.Children.Add(openBackdrop);
		_drawerOpenSb.Completed += (_, _) =>
		{
			_isDrawerAnimating = false;
			TradeDrawerPanel.FocusQuantityInput();
		};

		// Close animation
		_drawerCloseSb = new Storyboard();
		var closeSlide = new DoubleAnimation
		{
			From = 0, To = 420,
			Duration = new Duration(TimeSpan.FromMilliseconds(300)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
		};
		Storyboard.SetTarget(closeSlide, _drawerTransform);
		Storyboard.SetTargetProperty(closeSlide, "X");
		var closeBackdrop = new DoubleAnimation
		{
			From = 1, To = 0,
			Duration = new Duration(TimeSpan.FromMilliseconds(200)),
		};
		Storyboard.SetTarget(closeBackdrop, DrawerBackdrop);
		Storyboard.SetTargetProperty(closeBackdrop, "Opacity");
		_drawerCloseSb.Children.Add(closeSlide);
		_drawerCloseSb.Children.Add(closeBackdrop);
		_drawerCloseSb.Completed += (_, _) =>
		{
			DrawerBackdrop.Visibility = Visibility.Collapsed;
			TradeDrawerPanel.Visibility = Visibility.Collapsed;
			_isDrawerAnimating = false;
		};

		TradeDrawerPanel.CloseRequested += (_, _) => CloseTradeDrawer();
	}

	// ═══════════════════════════════════════════════════
	// WATCHLIST
	// ═══════════════════════════════════════════════════


	private void OnWatchlistToggleClick(object sender, RoutedEventArgs e)
	{
		// The ToggleWatchlist command edits the watchlist and the Watching feed restyles the button;
		// the click adds the star bounce: a spring when adding, a dip when removing
		var adding = !IsWatchedNow();

		// Watchlist star bounce (#10)
		WatchlistButton.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
		WatchlistButton.RenderTransform ??= new CompositeTransform();
		var scaleTo = adding ? 1.15 : 0.95;
		var dur = adding ? 350 : 200;
		var scaleAnim = new DoubleAnimationUsingKeyFrames();
		scaleAnim.KeyFrames.Add(new LinearDoubleKeyFrame { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
		scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame
		{
			Value = scaleTo,
			KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(dur / 3)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		});
		scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame
		{
			Value = 1.0,
			KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(dur)),
			EasingFunction = adding
				? new ElasticEase { Oscillations = 1, Springiness = 5, EasingMode = EasingMode.EaseOut }
				: new CubicEase { EasingMode = EasingMode.EaseOut },
		});
		Storyboard.SetTarget(scaleAnim, WatchlistButton);
		Storyboard.SetTargetProperty(scaleAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");
		var scaleAnimY = new DoubleAnimationUsingKeyFrames();
		scaleAnimY.KeyFrames.Add(new LinearDoubleKeyFrame { Value = 1.0, KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero) });
		scaleAnimY.KeyFrames.Add(new EasingDoubleKeyFrame
		{
			Value = scaleTo,
			KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(dur / 3)),
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
		});
		scaleAnimY.KeyFrames.Add(new EasingDoubleKeyFrame
		{
			Value = 1.0,
			KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(dur)),
			EasingFunction = adding
				? new ElasticEase { Oscillations = 1, Springiness = 5, EasingMode = EasingMode.EaseOut }
				: new CubicEase { EasingMode = EasingMode.EaseOut },
		});
		Storyboard.SetTarget(scaleAnimY, WatchlistButton);
		Storyboard.SetTargetProperty(scaleAnimY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
		var sb = new Storyboard();
		sb.Children.Add(scaleAnim);
		sb.Children.Add(scaleAnimY);
		sb.Begin();
	}

	// The button's label shows the state before the toggle (bindings update after the command runs)
	private bool IsWatchedNow() =>
		WatchlistButton.Content is StackPanel { Children.Count: > 1 } panel
		&& panel.Children[1] is TextBlock { Text: "Watching" };

	// ═══════════════════════════════════════════════════
	// ANIMATIONS
	// ═══════════════════════════════════════════════════

	private void AnimatePageEntrance()
	{
		var elements = new (FrameworkElement Element, int DelayMs)[]
		{
			(HeaderBar, 0),
			(PriceHeroPanel, 100),
			(ChartCard, 150),
			(StatsCard, 200),
			(PositionCard, 250),
			(AnalystCard, 300),
			(AboutCard, 300),
			(NewsCard, 350),
			(FinancialsCard, 350),
			(SimilarCard, 400),
			(FooterBar, 600),
		};

		foreach (var (element, delay) in elements)
		{
			if (element.Visibility == Visibility.Collapsed) continue;

			element.RenderTransform = new CompositeTransform { TranslateY = 32, ScaleX = 0.94, ScaleY = 0.94 };
			element.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);

			var sb = new Storyboard();

			var opacityAnim = new DoubleAnimation
			{
				From = 0,
				To = 1,
				Duration = new Duration(TimeSpan.FromMilliseconds(700)),
				BeginTime = TimeSpan.FromMilliseconds(delay),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(opacityAnim, element);
			Storyboard.SetTargetProperty(opacityAnim, "Opacity");

			var translateAnim = new DoubleAnimation
			{
				From = 32,
				To = 0,
				Duration = new Duration(TimeSpan.FromMilliseconds(700)),
				BeginTime = TimeSpan.FromMilliseconds(delay),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(translateAnim, element);
			Storyboard.SetTargetProperty(translateAnim, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

			var scaleXAnim = new DoubleAnimation
			{
				From = 0.94,
				To = 1,
				Duration = new Duration(TimeSpan.FromMilliseconds(700)),
				BeginTime = TimeSpan.FromMilliseconds(delay),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(scaleXAnim, element);
			Storyboard.SetTargetProperty(scaleXAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");

			var scaleYAnim = new DoubleAnimation
			{
				From = 0.94,
				To = 1,
				Duration = new Duration(TimeSpan.FromMilliseconds(700)),
				BeginTime = TimeSpan.FromMilliseconds(delay),
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			Storyboard.SetTarget(scaleYAnim, element);
			Storyboard.SetTargetProperty(scaleYAnim, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");

			sb.Children.Add(opacityAnim);
			sb.Children.Add(translateAnim);
			sb.Children.Add(scaleXAnim);
			sb.Children.Add(scaleYAnim);
			sb.Begin();
		}
	}
}
