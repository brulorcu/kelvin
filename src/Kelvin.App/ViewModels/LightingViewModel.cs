using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Services;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

/// <summary>A preset colour button.</summary>
public sealed class Swatch
{
    public Swatch(Rgb color)
    {
        Color = color;
        Brush = ToBrush(color);
    }

    public Rgb Color { get; }
    public Brush Brush { get; }
    public string Hex => RgbHex.ToHex(Color);

    public static Brush ToBrush(Rgb c)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }

    public static IReadOnlyList<Swatch> Presets { get; } =
    [
        new(new Rgb(255, 0, 0)), new(new Rgb(255, 90, 0)), new(new Rgb(255, 180, 0)), new(new Rgb(255, 255, 0)),
        new(new Rgb(120, 255, 0)), new(new Rgb(0, 255, 0)), new(new Rgb(0, 255, 160)), new(new Rgb(0, 220, 255)),
        new(new Rgb(0, 120, 255)), new(new Rgb(0, 0, 255)), new(new Rgb(150, 0, 255)), new(new Rgb(255, 0, 200)),
    ];
}

/// <summary>One threshold of the temperature gauge: a temperature and its colour.</summary>
public sealed partial class StopRow : ObservableObject
{
    private readonly Func<StopRow, double?, bool> _tryChangeTemp;
    private readonly Action<StopRow> _colorChanged;
    private Rgb _color;
    private double _temp;
    private string _hex;

    public StopRow(ColorStop stop, Func<StopRow, double?, bool> tryChangeTemp, Action<StopRow> colorChanged)
    {
        _tryChangeTemp = tryChangeTemp;
        _colorChanged = colorChanged;
        _temp = stop.TempC;
        _color = stop.Color;
        _hex = RgbHex.ToHex(stop.Color);
        PickCommand = new RelayCommand<Swatch>(sw => { if (sw != null) SetColor(sw.Color); });
    }

    public IReadOnlyList<Swatch> Swatches => Swatch.Presets;
    public IRelayCommand<Swatch> PickCommand { get; }
    public Rgb Color => _color;
    public Brush ColorBrush => Swatch.ToBrush(_color);
    public ColorStop ToStop() => new(_temp, _color);

    /// <summary>Nullable so a cleared NumberBox does not break binding; null and order violations are rejected.</summary>
    public double? Temp
    {
        get => _temp;
        set
        {
            if (value is double v && v == _temp) return;
            if (!_tryChangeTemp(this, value)) { RejectedTemp?.Invoke(); return; }
            _temp = Math.Round(value!.Value);
            OnPropertyChanged();
        }
    }

    /// <summary>Raised when an entered temperature was rejected so the view can re-read the old value.</summary>
    public event Action? RejectedTemp;

    public string Hex
    {
        get => _hex;
        set
        {
            if (RgbHex.TryParse(value, out var rgb))
            {
                HexInvalid = false;
                SetColor(rgb);
            }
            else
            {
                HexInvalid = true;
                OnPropertyChanged();
            }
        }
    }

    [ObservableProperty] private bool _hexInvalid;

    public void SetTempSilently(double temp)
    {
        _temp = temp;
        OnPropertyChanged(nameof(Temp));
    }

    private void SetColor(Rgb rgb)
    {
        HexInvalid = false;
        _hex = RgbHex.ToHex(rgb);
        OnPropertyChanged(nameof(Hex));
        if (rgb == _color) return;
        _color = rgb;
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(ColorBrush));
        _colorChanged(this);
    }
}

/// <summary>Lighting page state. Reads <see cref="EngineHost.Latest"/>/<see cref="EngineHost.Updated"/>; every change goes through <see cref="EngineHost.Mutate"/>.</summary>
public sealed partial class LightingViewModel : ObservableObject
{
    private const double MinTemp = 20, MaxTemp = 100;

    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private bool _attached;
    private string? _loadedProfile;
    private bool _syncing;
    private Rgb _color = new(0, 120, 255);

    public LightingViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        PickCommand = new RelayCommand<Swatch>(sw => { if (sw != null) SetColor(sw.Color); });
        ResetStopsCommand = new RelayCommand(ResetStops);
    }

    public static IReadOnlyList<string> EffectNames { get; } = ["Sıcaklık Göstergesi", "Statik", "Nefes", "Kapalı"];
    public IReadOnlyList<Swatch> Swatches => Swatch.Presets;
    public ObservableCollection<StopRow> Stops { get; } = new();
    public IRelayCommand<Swatch> PickCommand { get; }
    public IRelayCommand ResetStopsCommand { get; }

    [ObservableProperty] private string _profileTitle = "";
    [ObservableProperty] private int _effectIndex;
    [ObservableProperty] private bool _showColor;
    [ObservableProperty] private string _colorHex = "#0078FF";
    [ObservableProperty] private bool _colorHexInvalid;
    [ObservableProperty] private double _brightness = 10;
    [ObservableProperty] private bool _rgbMissing;
    [ObservableProperty] private Brush? _previewBrush;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;
        LoadStops();
        SyncProfile(_host.Latest?.ActiveProfile ?? _host.Settings.ActiveProfile);
        if (_host.Latest is { } latest) Apply(latest);
        else UpdatePreview(null);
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
        SyncProfile(state.ActiveProfile);
        RgbMissing = !state.RgbAvailable;
        UpdatePreview(state.LightColor);
    }

    private void UpdatePreview(Rgb? live)
    {
        var effect = (LightEffect)EffectIndex;
        Rgb? shown = effect == LightEffect.Off ? null : live ?? (effect == LightEffect.TemperatureGauge ? null : _color);
        PreviewBrush = shown is Rgb c ? Swatch.ToBrush(c) : null;
    }

    /// <summary>Reloads profile-dependent state when the active profile changes.</summary>
    private void SyncProfile(string name)
    {
        if (name == _loadedProfile) return;
        var profiles = _host.TryProfilesSnapshot();
        if (profiles == null) return; // list changing on the loop thread; retry next tick
        _loadedProfile = name;
        ProfileTitle = $"Düzenlenen profil: {name}";
        var light = profiles.FirstOrDefault(p => p.Name == name)?.Light ?? new LightSettings();
        _syncing = true;
        EffectIndex = (int)light.Effect;
        ShowColor = light.Effect is LightEffect.Static or LightEffect.Breathing;
        _color = light.Color;
        ColorHex = RgbHex.ToHex(light.Color);
        ColorHexInvalid = false;
        Brightness = light.Brightness;
        _syncing = false;
    }

    partial void OnEffectIndexChanged(int value)
    {
        ShowColor = (LightEffect)value is LightEffect.Static or LightEffect.Breathing;
        if (_syncing) return;
        var effect = (LightEffect)value;
        EditLight(l => l with { Effect = effect });
        UpdatePreview(null);
    }

    partial void OnColorHexChanged(string value)
    {
        if (_syncing) return;
        if (RgbHex.TryParse(value, out var rgb))
        {
            ColorHexInvalid = false;
            SetColor(rgb);
        }
        else ColorHexInvalid = true;
    }

    private void SetColor(Rgb rgb)
    {
        _syncing = true;
        ColorHex = RgbHex.ToHex(rgb);
        ColorHexInvalid = false;
        _syncing = false;
        if (rgb == _color) return;
        _color = rgb;
        EditLight(l => l with { Color = rgb });
        UpdatePreview(null);
    }

    /// <summary>Called by the view when the slider is released (or changed by keyboard).</summary>
    public void CommitBrightness()
    {
        int value = Math.Clamp((int)Math.Round(Brightness), 0, 10);
        EditLight(l => l with { Brightness = value });
    }

    private void EditLight(Func<LightSettings, LightSettings> change)
    {
        var name = _loadedProfile ?? _host.Settings.ActiveProfile;
        _host.Mutate(s =>
        {
            var profile = s.Profiles.FirstOrDefault(p => p.Name == name);
            if (profile != null) profile.Light = change(profile.Light);
        }, reapplyProfile: true);
    }

    // ---- temperature gauge thresholds (global) ----

    private void LoadStops()
    {
        Stops.Clear();
        foreach (var stop in _host.Settings.ColorStops.OrderBy(s => s.TempC))
            Stops.Add(NewRow(stop));
    }

    private StopRow NewRow(ColorStop stop)
    {
        var row = new StopRow(stop, TryChangeTemp, _ => CommitStops());
        row.RejectedTemp += () => _dispatcher.BeginInvoke(() => row.SetTempSilently(row.ToStop().TempC));
        return row;
    }

    private bool TryChangeTemp(StopRow row, double? value)
    {
        if (value is not double v || double.IsNaN(v)) return false;
        v = Math.Round(v);
        if (v < MinTemp || v > MaxTemp) return false;
        int i = Stops.IndexOf(row);
        if (i < 0) return false;
        if (i > 0 && v <= Stops[i - 1].ToStop().TempC) return false;
        if (i < Stops.Count - 1 && v >= Stops[i + 1].ToStop().TempC) return false;

        // Commit after the row stores the new value.
        _dispatcher.BeginInvoke(CommitStops);
        return true;
    }

    private void CommitStops()
    {
        var snapshot = Stops.Select(r => r.ToStop()).ToList();
        _host.Mutate(s => s.ColorStops = snapshot, reapplyProfile: true);
    }

    private void ResetStops()
    {
        var defaults = TemperatureColorScale.Default.ToList();
        _host.Mutate(s => s.ColorStops = defaults.ToList(), reapplyProfile: true);
        Stops.Clear();
        foreach (var stop in defaults) Stops.Add(NewRow(stop));
    }
}
