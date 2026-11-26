using System.Globalization;

namespace Meridian.Helpers;

/// <summary>
/// Spring count-up for figures: when <c>Value</c> is set, the TextBlock counts from
/// <c>StartRatio × Value</c> to the value with a damped spring, formatted with <c>Format</c>
/// (a .NET numeric format, sections allowed). <c>DelayMs</c> staggers neighbours.
/// One shared 30 fps timer drives every running spring and stops when all have settled.
/// </summary>
public static class SpringText
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.RegisterAttached("Value", typeof(double), typeof(SpringText),
            new PropertyMetadata(double.NaN, OnValueChanged));

    public static readonly DependencyProperty FormatProperty =
        DependencyProperty.RegisterAttached("Format", typeof(string), typeof(SpringText), new PropertyMetadata("N2"));

    public static readonly DependencyProperty StartRatioProperty =
        DependencyProperty.RegisterAttached("StartRatio", typeof(double), typeof(SpringText), new PropertyMetadata(0.0));

    public static readonly DependencyProperty DelayMsProperty =
        DependencyProperty.RegisterAttached("DelayMs", typeof(int), typeof(SpringText), new PropertyMetadata(0));

    public static double GetValue(DependencyObject d) => (double)d.GetValue(ValueProperty);
    public static void SetValue(DependencyObject d, double value) => d.SetValue(ValueProperty, value);
    public static string GetFormat(DependencyObject d) => (string)d.GetValue(FormatProperty);
    public static void SetFormat(DependencyObject d, string value) => d.SetValue(FormatProperty, value);
    public static double GetStartRatio(DependencyObject d) => (double)d.GetValue(StartRatioProperty);
    public static void SetStartRatio(DependencyObject d, double value) => d.SetValue(StartRatioProperty, value);
    public static int GetDelayMs(DependencyObject d) => (int)d.GetValue(DelayMsProperty);
    public static void SetDelayMs(DependencyObject d, int value) => d.SetValue(DelayMsProperty, value);

    private sealed class Spring(TextBlock target, double to, string format, int delayFrames, double from)
    {
        public TextBlock Target { get; } = target;
        public double To { get; } = to;
        public string Format { get; } = format;
        public int DelayFrames { get; set; } = delayFrames;
        public double Current { get; set; } = from;
        public double Velocity { get; set; }
    }

    private static readonly List<Spring> Running = new();
    private static DispatcherTimer? _timer;

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock tb || e.NewValue is not double to || double.IsNaN(to)) return;

        Running.RemoveAll(s => s.Target == tb);
        var spring = new Spring(tb, to, GetFormat(tb), GetDelayMs(tb) / 33, to * GetStartRatio(tb));
        Running.Add(spring);
        Render(spring);

        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _timer.Tick += OnTick;
        }
        _timer.Start();
    }

    private static void OnTick(object? sender, object e)
    {
        for (var i = Running.Count - 1; i >= 0; i--)
        {
            var s = Running[i];
            if (s.DelayFrames > 0) { s.DelayFrames--; continue; }

            s.Velocity = (s.Velocity + (s.To - s.Current) * 0.08) * 0.82;
            s.Current += s.Velocity;
            var tolerance = Math.Max(Math.Abs(s.To) * 0.0005, 0.005);
            if (Math.Abs(s.Current - s.To) < tolerance && Math.Abs(s.Velocity) < tolerance)
            {
                s.Current = s.To;
                Running.RemoveAt(i);
            }
            Render(s);
        }

        if (Running.Count == 0) _timer?.Stop();
    }

    private static void Render(Spring s) =>
        s.Target.Text = s.Current.ToString(s.Format, CultureInfo.CurrentCulture);
}
