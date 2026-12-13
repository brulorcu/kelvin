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

/// <summary>A colour square that opens the picker popup: the 1.0 swatches and a "#RRGGBB" box.</summary>
public sealed partial class ColorChoice : ObservableObject
{
    private readonly Action<Rgb> _changed;
    private bool _syncing;

    public ColorChoice(Rgb color, Action<Rgb> changed)
    {
        _changed = changed;
        _color = color;
        _hex = RgbHex.ToHex(color);
        PickCommand = new RelayCommand<Swatch>(sw =>
        {
            if (sw == null) return;
            Pick(sw.Color);
            IsOpen = false;
        });
        OpenCommand = new RelayCommand(() => IsOpen = true);
    }

    public IReadOnlyList<Swatch> Swatches => Swatch.Presets;
    public IRelayCommand<Swatch> PickCommand { get; }
    public IRelayCommand OpenCommand { get; }
    public Brush Brush => Swatch.ToBrush(Color);

    /// <summary>The square's accessible name, <c>Renk #RRGGBB</c>.</summary>
    public string Name => Loc.F("light_color_of", Hex);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Brush))]
    private Rgb _color;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    private string _hex;
    [ObservableProperty] private bool _hexInvalid;
    [ObservableProperty] private bool _isOpen;

    /// <summary>Re-reads <see cref="Name"/> after the language changed.</summary>
    public void Relabel() => OnPropertyChanged(nameof(Name));

    /// <summary>Shows <paramref name="color"/> without reporting a change (loading, reset).</summary>
    public void Show(Rgb color)
    {
        _syncing = true;
        Color = color;
        Hex = RgbHex.ToHex(color);
        HexInvalid = false;
        _syncing = false;
    }

    partial void OnHexChanged(string value)
    {
        if (_syncing) return;
        if (RgbHex.TryParse(value, out var rgb)) Pick(rgb);
        else HexInvalid = true; // keep the typed text, change nothing
    }

    private void Pick(Rgb rgb)
    {
        bool changed = rgb != Color;
        Show(rgb);
        if (changed) _changed(rgb);
    }
}

/// <summary>One colour stop's box in the zone editor: its colour and the typed degree.</summary>
public sealed partial class ZoneBox : ObservableObject
{
    private readonly Action _edited;
    private readonly int _index;
    private bool _syncing;

    public ZoneBox(int index, ColorStop stop, Action edited)
    {
        _edited = edited;
        _index = index;
        _label = DisplayText.StopLabel(index, Loc.Current);
        Color = new ColorChoice(stop.Color, _ => _edited());
        _tempText = Format(stop.TempC);
    }

    public ColorChoice Color { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DegreeName))]
    private string _label;

    /// <summary>The degree box's accessible name, <c>ILIK derece</c>.</summary>
    public string DegreeName => Loc.F("light_degrees_of", Label);

    public void Relabel()
    {
        Label = DisplayText.StopLabel(_index, Loc.Current);
        Color.Relabel();
    }

    /// <summary>The degree box (updated on focus loss or Enter); the whole set is validated before anything is saved.</summary>
    [ObservableProperty] private string _tempText;

    public void Show(ColorStop stop)
    {
        _syncing = true;
        TempText = Format(stop.TempC);
        _syncing = false;
        Color.Show(stop.Color);
    }

    partial void OnTempTextChanged(string value)
    {
        if (!_syncing) _edited();
    }

    private static string Format(double tempC) => Math.Round(tempC).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A label on the 40–100 °C colour bar. The view splits the bar at <see cref="Fraction"/> (two star columns)
/// and places a <see cref="Width"/>-wide label at the split, shifted by <see cref="Left"/>.</summary>
public sealed record ScaleTick(string Text, double Fraction, TextAlignment Align)
{
    public const double Width = 40;
    public GridLength Before => new(Fraction, GridUnitType.Star);
    public GridLength After => new(1 - Fraction, GridUnitType.Star);
    public double Left => Align switch { TextAlignment.Left => 0, TextAlignment.Right => -Width, _ => -Width / 2 };
}

/// <summary>IŞIK page state. Reads <see cref="EngineHost.Latest"/>/<see cref="EngineHost.Updated"/>; every change goes through <see cref="EngineHost.Mutate"/>.</summary>
public sealed partial class LightingViewModel : ObservableObject
{
    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private bool _attached;
    private Rgb? _live;

    public LightingViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        foreach (var effect in Enum.GetValues<LightEffect>())
            Effects.Add(new ModeChoice((int)effect, () => DisplayText.EffectLabel(effect, Loc.Current), () => SetEffect(effect)));
        EffectColor = new ColorChoice(new LightSettings().Color, rgb => EditLight(l => l with { Color = rgb }));
        var defaults = ColorZones.DefaultStops;
        Zones = Enumerable.Range(0, 3).Select(i => new ZoneBox(i, defaults[i], CommitStops)).ToArray();
        ResetStopsCommand = new RelayCommand(ResetStops);
    }

    public List<ModeChoice> Effects { get; } = [];
    public ColorChoice EffectColor { get; }
    public IReadOnlyList<ZoneBox> Zones { get; }
    public IRelayCommand ResetStopsCommand { get; }

    [ObservableProperty] private bool _showColor;
    [ObservableProperty] private double _brightness = 10;
    [ObservableProperty] private bool _rgbMissing;
    [ObservableProperty] private Brush? _previewBrush;
    [ObservableProperty] private Brush? _scaleBrush;
    [ObservableProperty] private IReadOnlyList<ScaleTick> _ticks = [];

    /// <summary>The <see cref="ColorZones.Validate"/> message for the typed stops, kept to re-render it in another language.</summary>
    private Phrase? _stopsErrorText;

    /// <summary>The <see cref="ColorZones.Validate"/> message for the typed stops; empty when they are valid (and saved).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStopsError))]
    private string _stopsError = "";

    public bool HasStopsError => StopsError.Length > 0;

    private LightEffect Effect => (LightEffect)(Effects.FirstOrDefault(e => e.IsActive)?.Value ?? 0);

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;
        Loc.Instance.Changed += OnLanguageChanged;
        Relabel(); // the language may have changed while the page was away
        LoadLight();
        LoadStops();
        if (_host.Latest is { } latest) Apply(latest);
        else UpdatePreview();
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _host.Updated -= OnUpdated;
        Loc.Instance.Changed -= OnLanguageChanged;
        EffectColor.IsOpen = false;
        foreach (var zone in Zones) zone.Color.IsOpen = false;
    }

    private void OnLanguageChanged() => Relabel();

    private void Relabel()
    {
        foreach (var effect in Effects) effect.Relabel();
        EffectColor.Relabel();
        foreach (var zone in Zones) zone.Relabel();
        ShowStopsError(_stopsErrorText);
    }

    private void ShowStopsError(Phrase? error)
    {
        _stopsErrorText = error;
        StopsError = error?.Render(Loc.Current) ?? "";
    }

    private void OnUpdated(EngineState state) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_attached) Apply(state);
        });

    internal void Apply(EngineState state)
    {
        RgbMissing = !state.RgbAvailable;
        _live = state.LightColor;
        UpdatePreview();
    }

    /// <summary>The colour on the LEDs; the chosen colour for Sabit/Nefes until the engine reports one; nothing when off.</summary>
    private void UpdatePreview()
    {
        var effect = Effect;
        Rgb? shown = effect == LightEffect.Off ? null
            : _live ?? (effect == LightEffect.TemperatureGauge ? null : EffectColor.Color);
        PreviewBrush = shown is Rgb c ? Swatch.ToBrush(c) : null;
    }

    // ---- effect, colour, brightness ----

    private void LoadLight()
    {
        var light = _host.Settings.Light;
        ShowEffect(light.Effect);
        EffectColor.Show(light.Color);
        Brightness = light.Brightness;
    }

    private void ShowEffect(LightEffect effect)
    {
        foreach (var choice in Effects) choice.IsActive = choice.Value == (int)effect;
        ShowColor = effect is LightEffect.Static or LightEffect.Breathing;
    }

    private void SetEffect(LightEffect effect)
    {
        if (effect == Effect) return;
        ShowEffect(effect);
        _live = null; // the old effect's colour is stale until the engine reports again
        UpdatePreview();
        EditLight(l => l with { Effect = effect });
    }

    /// <summary>Called by the view when the slider is released (or changed by keyboard).</summary>
    public void CommitBrightness()
    {
        int value = Math.Clamp((int)Math.Round(Brightness), 0, 10);
        EditLight(l => l with { Brightness = value });
    }

    private void EditLight(Func<LightSettings, LightSettings> change)
    {
        UpdatePreview();
        _host.Mutate(s => s.Light = change(s.Light), reapply: true);
    }

    // ---- colour zones (global) ----

    private void LoadStops()
    {
        var saved = _host.Settings.ColorStops;
        var stops = saved is { Count: 3 } && saved.All(s => s is not null) ? saved : ColorZones.DefaultStops;
        ShowStops(stops);
        // A file can hold invalid stops (the engine then leaves the light alone); say so instead of hiding it.
        ShowStopsError(ColorZones.Validate(saved));
    }

    private void ShowStops(IReadOnlyList<ColorStop> stops)
    {
        for (int i = 0; i < Zones.Count; i++) Zones[i].Show(stops[i]);
        ShowStopsError(null);
        UpdateScale(stops);
    }

    /// <summary>Validates the three boxes together; saves them only when valid, otherwise shows the message.</summary>
    private void CommitStops()
    {
        var error = DisplayText.StopsFromInput(
            Zones.Select(z => z.TempText).ToArray(), Zones.Select(z => z.Color.Color).ToArray(), out var stops);
        if (error is not null || stops is null)
        {
            ShowStopsError(error);
            return;
        }

        ShowStops(stops); // normalises the boxes ("70°" → "70")
        _host.Mutate(s => s.ColorStops = stops.ToList(), reapply: true);
    }

    private void ResetStops()
    {
        var defaults = ColorZones.DefaultStops.ToList();
        ShowStops(defaults);
        _host.Mutate(s => s.ColorStops = defaults.ToList(), reapply: true);
    }

    /// <summary>The bar: each stop's colour at its temperature, flat beyond the ends; labels at the stops and the ends.</summary>
    private void UpdateScale(IReadOnlyList<ColorStop> stops)
    {
        var gradient = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var stop in stops)
        {
            var c = stop.Color;
            gradient.GradientStops.Add(new GradientStop(Color.FromRgb(c.R, c.G, c.B), DisplayText.ScaleFraction(stop.TempC)));
        }
        gradient.Freeze();
        ScaleBrush = gradient;

        var temps = stops.Select(s => s.TempC).ToArray();
        var ticks = new List<ScaleTick>();
        if (DisplayText.ShowScaleEdge(40, temps)) ticks.Add(new ScaleTick("40°", 0, TextAlignment.Left));
        ticks.AddRange(temps.Select(t => new ScaleTick(DisplayText.GaugeText(t), DisplayText.ScaleFraction(t), TextAlignment.Center)));
        if (DisplayText.ShowScaleEdge(100, temps)) ticks.Add(new ScaleTick("100°", 1, TextAlignment.Right));
        Ticks = ticks;
    }
}
