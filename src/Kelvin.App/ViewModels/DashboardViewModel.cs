using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Localization;
using Kelvin.App.Services;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Localization;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

/// <summary>One managed fan header. The bar is two star columns, <see cref="Fill"/> and <see cref="Rest"/>.</summary>
public sealed record FanRow(string Name, string Chip, bool IsPump, bool Protected, string Percent, string Rpm,
    GridLength Fill, GridLength Rest);

/// <summary>One line of "SON UYARILAR".</summary>
public sealed record AlertRow(string Label, string Line);

/// <summary>One segment of a HUD selector ("GÜÇ", "FAN SESİ", …). The label is re-read by <see cref="Relabel"/>
/// when the language changes.</summary>
public sealed partial class ModeChoice : ObservableObject
{
    private readonly Func<string> _labelOf;

    public ModeChoice(int value, Func<string> label, Action apply)
    {
        Value = value;
        _labelOf = label;
        _label = label();
        ApplyCommand = new RelayCommand(apply);
    }

    public int Value { get; }
    public IRelayCommand ApplyCommand { get; }

    [ObservableProperty] private string _label;
    [ObservableProperty] private bool _isActive;

    public void Relabel() => Label = _labelOf();
}

/// <summary>The "ANA" page. Updated only from <see cref="EngineHost.Updated"/>; call <see cref="Attach"/>/<see cref="Detach"/> with the page lifetime.</summary>
public sealed partial class DashboardViewModel : ObservableObject
{
    private const int RecentAlerts = 5;

    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private readonly History _cpuHistory = new();
    private readonly History _gpuHistory = new();
    private bool _attached;

    public DashboardViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        foreach (var mode in Enum.GetValues<PowerMode>())
            PowerModes.Add(new ModeChoice((int)mode, () => DisplayText.PowerModeLabel(mode, Loc.Current), () => host.SetPowerMode(mode)));
        foreach (var mode in Enum.GetValues<FanMode>())
            FanModes.Add(new ModeChoice((int)mode, () => DisplayText.FanModeLabel(mode, Loc.Current), () => host.SetFanMode(mode)));
        ShowModes(host.Settings.FanMode, host.Settings.PowerMode);
    }

    [ObservableProperty] private string _header = "";
    [ObservableProperty] private double _cpuValue;
    [ObservableProperty] private string _cpuText = "—";
    [ObservableProperty] private string _cpuSubText = DisplayText.GaugeSubText(null, null, Loc.Current);
    [ObservableProperty] private string _cpuCaption = "";
    [ObservableProperty] private Brush _cpuBrush = AccentBrush;
    [ObservableProperty] private IReadOnlyList<double> _cpuValues = [];
    [ObservableProperty] private double _gpuValue;
    [ObservableProperty] private string _gpuText = "—";
    [ObservableProperty] private string _gpuSubText = DisplayText.GaugeSubText(null, null, Loc.Current);
    [ObservableProperty] private string _gpuCaption = "";
    [ObservableProperty] private Brush _gpuBrush = AccentBrush;
    [ObservableProperty] private IReadOnlyList<double> _gpuValues = [];
    [ObservableProperty] private bool _hasAlerts;

    public ObservableCollection<FanRow> Fans { get; } = [];
    public ObservableCollection<AlertRow> Alerts { get; } = [];
    public ObservableCollection<ModeChoice> PowerModes { get; } = [];
    public ObservableCollection<ModeChoice> FanModes { get; } = [];

    private static Brush AccentBrush =>
        Application.Current?.TryFindResource("HudAccentBrush") as Brush ?? Brushes.DodgerBlue;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;
        Loc.Instance.Changed += OnLanguageChanged;
        Relabel(); // the language may have changed while the page was away
        if (_host.Latest is { } latest) Apply(latest);
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _host.Updated -= OnUpdated;
        Loc.Instance.Changed -= OnLanguageChanged;
    }

    private void OnUpdated(EngineState state) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_attached) Apply(state);
        });

    private void OnLanguageChanged()
    {
        Relabel();
        if (_host.Latest is { } latest) Apply(latest, sample: false);
        else CpuSubText = GpuSubText = DisplayText.GaugeSubText(null, null, Loc.Current);
    }

    private void Relabel()
    {
        foreach (var choice in PowerModes.Concat(FanModes)) choice.Relabel();
    }

    /// <param name="sample">Adds the temperatures to the sparklines (false when only re-rendering texts).</param>
    internal void Apply(EngineState state, bool sample = true)
    {
        var lang = Loc.Current;
        var sensors = state.Sensors;
        // A copy: the list belongs to the loop thread (CopyTo does not throw on a concurrent change).
        IReadOnlyList<ColorStop> stops = _host.Settings.ColorStops.ToArray();

        Header = DisplayText.Header(state.FanMode, state.PowerMode, lang);
        ShowModes(state.FanMode, state.PowerMode);

        CpuValue = state.CpuFanC ?? 0;
        CpuText = DisplayText.GaugeText(state.CpuFanC);
        CpuSubText = DisplayText.GaugeSubText(sensors.CpuTempC, sensors.CpuLoad, lang);
        CpuCaption = DisplayText.ZoneCaption(state.CpuZone, stops, lang);
        CpuBrush = BrushOf(DisplayText.RingColor(state.LightColor, state.CpuZone, stops), CpuBrush);
        if (sample && sensors.CpuTempC is double cpu) _cpuHistory.Add(cpu);
        CpuValues = _cpuHistory.Values;

        GpuValue = state.GpuFanC ?? 0;
        GpuText = DisplayText.GaugeText(state.GpuFanC);
        GpuSubText = DisplayText.GaugeSubText(sensors.GpuTempC, sensors.GpuLoad, lang);
        GpuCaption = DisplayText.ZoneCaption(state.GpuZone, stops, lang);
        GpuBrush = BrushOf(DisplayText.RingColor(null, state.GpuZone, stops), GpuBrush);
        if (sample && sensors.GpuTempC is double gpu) _gpuHistory.Add(gpu);
        GpuValues = _gpuHistory.Values;

        Replace(Fans, state.Channels.Where(DisplayText.ShowOnDashboard).Select(c => RowOf(c, lang)));
        // The log keeps key and arguments, so older entries re-render in the language shown now.
        Replace(Alerts, state.Alerts.Take(RecentAlerts)
            .Select(a => new AlertRow(DisplayText.AlertLabel(a.Kind, lang), DisplayText.AlertLine(a, lang))));
        HasAlerts = Alerts.Count > 0;
    }

    private static FanRow RowOf(ChannelState c, Lang lang)
    {
        double pct = Math.Clamp(double.IsFinite(c.TargetPercent) ? c.TargetPercent : 0, 0, 100);
        return new FanRow(DisplayText.RoleName(c.Role, lang), DisplayText.ChipOf(c.Id), c.Role == ChannelRole.Pump,
            DisplayText.IsPumpProtected(c), DisplayText.Percent(pct, lang), DisplayText.Rpm(c.Rpm),
            new GridLength(pct, GridUnitType.Star), new GridLength(100 - pct, GridUnitType.Star));
    }

    private void ShowModes(FanMode fan, PowerMode power)
    {
        foreach (var item in PowerModes) item.IsActive = item.Value == (int)power;
        foreach (var item in FanModes) item.IsActive = item.Value == (int)fan;
    }

    /// <summary>The brush for <paramref name="color"/>; the accent when unknown. Keeps <paramref name="current"/> when unchanged.</summary>
    private static Brush BrushOf(Rgb? color, Brush current)
    {
        if (color is not { } c) return AccentBrush;
        var wpf = Color.FromRgb(c.R, c.G, c.B);
        if (current is SolidColorBrush solid && solid.Color == wpf) return current;
        var brush = new SolidColorBrush(wpf);
        brush.Freeze();
        return brush;
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> rows)
    {
        var list = rows.ToList();
        if (list.SequenceEqual(target)) return;
        target.Clear();
        foreach (var r in list) target.Add(r);
    }
}
