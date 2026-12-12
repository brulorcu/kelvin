using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Services;
using Kelvin.Core.Engine;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

public sealed record FanRow(string Name, string Rpm, string Target);

/// <summary>One "Fan sesi" button.</summary>
public sealed partial class FanModeItem : ObservableObject
{
    public FanModeItem(FanMode mode, bool isActive, Action<FanMode> apply)
    {
        Mode = mode;
        Name = FanModes.DisplayName(mode);
        _isActive = isActive;
        ApplyCommand = new RelayCommand(() => apply(mode));
    }

    public FanMode Mode { get; }
    public string Name { get; }
    public IRelayCommand ApplyCommand { get; }

    [ObservableProperty] private bool _isActive;
}

/// <summary>Dashboard state. Updated only from <see cref="EngineHost.Updated"/>; call <see cref="Attach"/>/<see cref="Detach"/> with the page lifetime.</summary>
public sealed partial class DashboardViewModel : ObservableObject
{
    private static Brush OffBrush =>
        System.Windows.Application.Current?.TryFindResource("TextFillColorDisabledBrush") as Brush ?? Brushes.Gray;

    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private readonly History _cpuHistory = new();
    private readonly History _gpuHistory = new();
    private bool _attached;

    public DashboardViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        foreach (var mode in Enum.GetValues<FanMode>())
            FanModeItems.Add(new FanModeItem(mode, mode == host.Settings.FanMode, host.SetFanMode));
    }

    [ObservableProperty] private string _cpuTemp = "—";
    [ObservableProperty] private string _cpuLoad = "Yük —";
    [ObservableProperty] private IReadOnlyList<double> _cpuValues = [];
    [ObservableProperty] private string _gpuTemp = "—";
    [ObservableProperty] private string _gpuLoad = "Yük —";
    [ObservableProperty] private IReadOnlyList<double> _gpuValues = [];
    [ObservableProperty] private Brush _lightBrush = OffBrush;
    [ObservableProperty] private string _lightEffectName = "Kapalı";
    [ObservableProperty] private string _lightStatus = "Kapalı";

    public ObservableCollection<FanRow> Fans { get; } = new();
    public ObservableCollection<FanRow> GpuFans { get; } = new();
    public ObservableCollection<FanModeItem> FanModeItems { get; } = new();

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;
        if (_host.Latest is { } latest) Apply(latest);
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _host.Updated -= OnUpdated;
    }

    private void OnUpdated(EngineState state) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_attached) Apply(state);
        });

    internal void Apply(EngineState state)
    {
        var sensors = state.Sensors;
        CpuTemp = FormatTemp(sensors.CpuTempC);
        CpuLoad = FormatLoad(sensors.CpuLoad);
        if (sensors.CpuTempC is double cpu) _cpuHistory.Add(cpu);
        CpuValues = _cpuHistory.Values;

        GpuTemp = FormatTemp(sensors.GpuTempC);
        GpuLoad = FormatLoad(sensors.GpuLoad);
        if (sensors.GpuTempC is double gpu) _gpuHistory.Add(gpu);
        GpuValues = _gpuHistory.Values;

        // Unmanaged channels (empty headers) are hidden unless something is spinning on them (then BIOS owns it).
        Replace(Fans, state.Channels
            .Where(c => c.Managed || c.Rpm > 0)
            .Select(c => new FanRow(c.DisplayName, FormatRpm(c.Rpm), c.Managed ? $"hedef %{c.TargetPercent:0}" : "BIOS")));
        Replace(GpuFans, sensors.GpuFans.Select((f, i) => new FanRow($"GPU Fanı {i + 1}", FormatRpm(f.Rpm), "")));

        foreach (var item in FanModeItems) item.IsActive = item.Mode == state.FanMode;

        var effect = _host.Settings.Light.Effect;
        LightEffectName = EffectName(effect);
        if (state.LightColor is { } c)
        {
            LightBrush = Frozen(new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)));
            LightStatus = "";
        }
        else
        {
            LightBrush = OffBrush;
            // The effect name already reads "Kapalı" when the effect is off; don't repeat it.
            LightStatus = effect == LightEffect.Off ? "" : "Kapalı";
        }
    }

    public static string EffectName(LightEffect? effect) => effect switch
    {
        LightEffect.TemperatureGauge => "Sıcaklık Göstergesi",
        LightEffect.Static => "Statik",
        LightEffect.Breathing => "Nefes",
        _ => "Kapalı",
    };

    private static string FormatTemp(double? v) => v is double d ? $"{d:0} °C" : "—";
    private static string FormatLoad(double? v) => v is double d ? $"Yük %{d:0}" : "Yük —";
    private static string FormatRpm(double? v) => v is double d ? $"{d:0} RPM" : "—";

    private static void Replace(ObservableCollection<FanRow> target, IEnumerable<FanRow> rows)
    {
        var list = rows.ToList();
        if (list.SequenceEqual(target)) return;
        target.Clear();
        foreach (var r in list) target.Add(r);
    }

    private static Brush Frozen(SolidColorBrush b) { b.Freeze(); return b; }
}
