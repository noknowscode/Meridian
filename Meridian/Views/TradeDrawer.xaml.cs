using System.Diagnostics;
using Meridian.Helpers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;

namespace Meridian.Views;

public sealed partial class TradeDrawer : UserControl
{
    public event EventHandler? CloseRequested;

    private Stock? _stock;
    private bool _isBuy = true;
    private string _orderType = "market";
    private DispatcherTimer? _autoCloseTimer;

    // Brush keys for the code-driven states, resolved per theme by ThemeBrushes
    private const string Transparent = "Transparent";

    public TradeDrawer()
    {
        this.InitializeComponent();

        CloseButton.Click += (_, _) =>
        {
            StopAndDisposeTimer();
            CloseRequested?.Invoke(this, EventArgs.Empty);
        };
        BuyButton.Click += (_, _) => SetSide(true);
        SellButton.Click += (_, _) => SetSide(false);
        MarketButton.Click += (_, _) => SetOrderType("market");
        LimitButton.Click += (_, _) => SetOrderType("limit");
        StopButton.Click += (_, _) => SetOrderType("stop");
        QuantityInput.TextChanged += OnQuantityTextChanged;
        QuantityInput.BeforeTextChanging += OnQuantityBeforeTextChanging;
        SubmitButton.Click += (_, _) => Submit();
        Unloaded += OnUnloaded;

        // Quick select buttons
        foreach (var child in QuickSelectPanel.Children)
        {
            if (child is Button b && b.Tag is string tag && int.TryParse(tag, out _))
            {
                b.Click += (s, _) =>
                {
                    if (s is Button qb && qb.Tag is string t)
                        QuantityInput.Text = t;
                };
            }
        }

        SetSide(true);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        StopAndDisposeTimer();
    }

    private void StopAndDisposeTimer()
    {
        if (_autoCloseTimer is not null)
        {
            _autoCloseTimer.Stop();
            _autoCloseTimer = null;
        }
    }

    private void OnQuantityBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        // Reject any text that is not a valid non-negative integer within range
        if (string.IsNullOrEmpty(args.NewText))
            return;

        if (!int.TryParse(args.NewText, out var value) || value < 0 || value > 99999)
        {
            args.Cancel = true;
        }
    }

    private void OnQuantityTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePreview();
    }

    public void FocusQuantityInput()
    {
        QuantityInput.Focus(FocusState.Programmatic);
    }

    public void SetStock(Stock stock, bool isSell = false, int prefillQty = 0)
    {
        _stock = stock;
        StockTicker.Text = stock.Ticker;
        StockName.Text = stock.Name;
        StockPrice.Text = $"${stock.Price:N2}";

        var isUp = stock.Pct >= 0;
        StockDelta.Text = $"{(isUp ? "+" : "")}{stock.Pct:N2}%";
        ThemeBrushes.SetForegroundKey(StockDelta, isUp ? "MeridianGainBrush" : "MeridianLossBrush");
        ThemeBrushes.SetBackgroundKey(DeltaBadge, isUp ? "MeridianGainBgTintBrush" : "MeridianLossBgTintBrush");

        // Reset form state
        _isBuy = !isSell;
        _orderType = "market";
        QuantityInput.Text = prefillQty > 0 ? prefillQty.ToString() : "";
        SetSide(!isSell);
        SetOrderType("market");
        FormPanel.Visibility = Visibility.Visible;
        ConfirmationPanel.Visibility = Visibility.Collapsed;
        StopAndDisposeTimer();
        UpdatePreview();
    }

    private void SetSide(bool isBuy)
    {
        _isBuy = isBuy;
        ThemeBrushes.SetBackgroundKey(BuyButton, isBuy ? "SurfaceBrush" : Transparent);
        ThemeBrushes.SetForegroundKey(BuyButton, isBuy ? "MeridianGainBrush" : "MeridianTextSubtleBrush");
        ThemeBrushes.SetBackgroundKey(SellButton, !isBuy ? "SurfaceBrush" : Transparent);
        ThemeBrushes.SetForegroundKey(SellButton, !isBuy ? "MeridianLossBrush" : "MeridianTextSubtleBrush");
        UpdatePreview();
    }

    private void SetOrderType(string type)
    {
        _orderType = type;

        foreach (var (button, kind) in new[] { (MarketButton, "market"), (LimitButton, "limit"), (StopButton, "stop") })
        {
            var active = type == kind;
            ThemeBrushes.SetBorderBrushKey(button, active ? "SecondaryBrush" : "OutlineVariantBrush");
            ThemeBrushes.SetBackgroundKey(button, active ? "MeridianAccentBgTintBrush" : Transparent);
            ThemeBrushes.SetForegroundKey(button, active ? "MeridianAccentTextBrush" : "OnSurfaceVariantBrush");
        }

        // Limit price panel with fadeUp animation
        if (type != "market" && LimitPricePanel.Visibility != Visibility.Visible)
        {
            LimitPricePanel.Visibility = Visibility.Visible;
            AnimateLimitPriceFadeUp();
        }
        else if (type == "market")
        {
            LimitPricePanel.Visibility = Visibility.Collapsed;
        }

        // Reset limit price when switching to Market (per interaction spec edge case)
        if (type == "market")
            LimitPriceInput.Text = "";

        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (_stock == null) return;

        var qty = int.TryParse(QuantityInput.Text, out var q) ? q : 0;
        var side = _isBuy ? "Buy" : "Sell";
        var total = qty * _stock.Price;

        PreviewAction.Text = $"{side} {_stock.Ticker}";
        PreviewQuantity.Text = $"{qty} shares";
        PreviewPrice.Text = $"@ {(_orderType == "market" ? "Market" : $"${_stock.Price:N2}")}";
        PreviewTotal.Text = $"${total:N2}";

        if (qty > 0)
        {
            SubmitButton.IsEnabled = true;
            SubmitButton.Content = $"{side} {qty} {_stock.Ticker} · ${total:N2}";
            ThemeBrushes.SetBackgroundKey(SubmitButton, _isBuy ? "MeridianGainBrush" : "MeridianLossBrush");
            ThemeBrushes.SetForegroundKey(SubmitButton, "SurfaceBrush");
        }
        else
        {
            SubmitButton.IsEnabled = false;
            SubmitButton.Content = "Enter quantity";
            ThemeBrushes.SetBackgroundKey(SubmitButton, "MeridianChartMutedBrush");
            ThemeBrushes.SetForegroundKey(SubmitButton, "OnSurfaceVariantBrush");
        }
    }

    private void Submit()
    {
        try
        {
            if (_stock == null) return;

            var qty = int.TryParse(QuantityInput.Text, out var q) ? q : 0;
            if (qty <= 0) return;

            var side = _isBuy ? "Buy" : "Sell";
            ConfirmationSummary.Text = $"{side} {qty} {_stock.Ticker} @ {(_orderType == "market" ? "Market" : "Limit")}";

            FormPanel.Visibility = Visibility.Collapsed;
            ConfirmationPanel.Visibility = Visibility.Visible;

            // Dispose any existing timer before creating a new one
            StopAndDisposeTimer();

            // Auto-close after 1.8s
            _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
            _autoCloseTimer.Tick += (_, _) =>
            {
                StopAndDisposeTimer();
                CloseRequested?.Invoke(this, EventArgs.Empty);
            };
            _autoCloseTimer.Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"TradeDrawer.Submit failed: {ex}");
        }
    }

    // ── Micro-interactions ───────────────────────────────────────────

    private void OnSubmitPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button btn || btn.RenderTransform is not CompositeTransform) return;
        var anim = new DoubleAnimation { To = 1.02, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        var animY = new DoubleAnimation { To = 1.02, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(anim, btn);
        Storyboard.SetTargetProperty(anim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");
        Storyboard.SetTarget(animY, btn);
        Storyboard.SetTargetProperty(animY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
        var sb = new Storyboard(); sb.Children.Add(anim); sb.Children.Add(animY); sb.Begin();
    }

    private void OnSubmitPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button btn || btn.RenderTransform is not CompositeTransform) return;
        var anim = new DoubleAnimation { To = 1.0, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        var animY = new DoubleAnimation { To = 1.0, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(anim, btn);
        Storyboard.SetTargetProperty(anim, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");
        Storyboard.SetTarget(animY, btn);
        Storyboard.SetTargetProperty(animY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
        var sb = new Storyboard(); sb.Children.Add(anim); sb.Children.Add(animY); sb.Begin();
    }

    private void OnClosePointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button btn || btn.RenderTransform is not RotateTransform) return;
        var anim = new DoubleAnimation { To = 90, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(anim, btn);
        Storyboard.SetTargetProperty(anim, "(UIElement.RenderTransform).(RotateTransform.Angle)");
        var sb = new Storyboard(); sb.Children.Add(anim); sb.Begin();
    }

    private void OnClosePointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button btn || btn.RenderTransform is not RotateTransform) return;
        var anim = new DoubleAnimation { To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(200)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(anim, btn);
        Storyboard.SetTargetProperty(anim, "(UIElement.RenderTransform).(RotateTransform.Angle)");
        var sb = new Storyboard(); sb.Children.Add(anim); sb.Begin();
    }

    private void AnimateLimitPriceFadeUp()
    {
        var fadeIn = new DoubleAnimation
        {
            From = 0, To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(fadeIn, LimitPricePanel);
        Storyboard.SetTargetProperty(fadeIn, "Opacity");

        var slideUp = new DoubleAnimation
        {
            From = 12, To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(slideUp, LimitPricePanel);
        Storyboard.SetTargetProperty(slideUp, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");

        var sb = new Storyboard();
        sb.Children.Add(fadeIn);
        sb.Children.Add(slideUp);
        sb.Begin();
    }
}
