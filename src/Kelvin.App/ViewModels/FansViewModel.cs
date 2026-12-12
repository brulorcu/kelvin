using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Services;
using Kelvin.Core.Engine;
using Kelvin.Core.Fans;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

/// <summary>One fan channel card. Its name comes from its role.</summary>
public sealed partial class ChannelCard : ObservableObject
{
    public ChannelCard(string id, Action<string> select)
    {
        Id = id;
        SelectCommand = new RelayCommand(() => select(Id));
    }

    public string Id { get; }
    public IRelayCommand SelectCommand { get; }
    public bool HasCurve => Role is ChannelRole.Radiator or ChannelRole.Case;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPump), nameof(HasCurve))]
    private ChannelRole _role;

    public bool IsPump => Role == ChannelRole.Pump;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _rpm = "—";
    [ObservableProperty] private string _target = "";
    [ObservableProperty] private bool _isSelected;

    public void Update(ChannelState state)
    {
        Role = state.Role;
        Name = state.DisplayName;
        Rpm = state.Rpm is double r ? $"{r:0} RPM" : "—";
        Target = $"hedef %{state.TargetPercent:0}";
    }
}

/// <summary>Fans page state: the curves of the current fan mode. Reads <see cref="EngineHost.Latest"/>/<see cref="EngineHost.Updated"/>;
/// every change goes through <see cref="EngineHost"/>.</summary>
public sealed partial class FansViewModel : ObservableObject
{
    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private bool _attached;
    private FanMode? _loadedMode;
    private ChannelRole? _selectedRole;
    private bool _syncingPump;
    private bool _syncingSource;

    public FansViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        ResetCommand = new RelayCommand(Reset);
    }

    public ObservableCollection<ChannelCard> Channels { get; } = new();
    public IRelayCommand ResetCommand { get; }

    [ObservableProperty] private string _profileTitle = "";
    [ObservableProperty] private bool _canReset = true;
    [ObservableProperty] private string? _selectedId;
    [ObservableProperty] private string _selectedTitle = "";
    [ObservableProperty] private FanCurve? _curve;
    [ObservableProperty] private double _minPercent = 20;
    [ObservableProperty] private double? _currentTemp;
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private bool _isPump80;
    [ObservableProperty] private bool _isPump100 = true;
    [ObservableProperty] private int _caseSourceIndex;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;
        SyncMode(_host.Latest?.FanMode ?? _host.Settings.FanMode);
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
        SyncMode(state.FanMode);

        var managed = state.Channels.Where(c => c.Managed).ToList();
        for (int i = Channels.Count - 1; i >= 0; i--)
            if (managed.All(c => c.Id != Channels[i].Id)) Channels.RemoveAt(i);
        foreach (var c in managed)
        {
            var card = Channels.FirstOrDefault(x => x.Id == c.Id);
            if (card == null)
            {
                card = new ChannelCard(c.Id, Select);
                Channels.Add(card);
            }
            card.Update(c);
        }

        var selected = Channels.FirstOrDefault(c => c.Id == SelectedId);
        if (selected is not { HasCurve: true })
        {
            var first = Channels.FirstOrDefault(c => c.HasCurve);
            if (first != null) Select(first.Id); else ClearSelection();
        }
        else if (selected.Role != _selectedRole)
        {
            Select(selected.Id); // the header's role changed: its curve changes with it
        }
        else
        {
            SelectedTitle = $"Eğri: {selected.Name}";
        }

        CurrentTemp = TempFor(state, _selectedRole);
    }

    private double? TempFor(EngineState state, ChannelRole? role) => role switch
    {
        ChannelRole.Radiator => state.CpuFanC,
        ChannelRole.Case when _host.Settings.CaseFanSource == CaseFanSource.CpuOnly => state.CpuFanC,
        ChannelRole.Case => state.CpuFanC is double c && state.GpuFanC is double g ? Math.Max(c, g) : state.CpuFanC ?? state.GpuFanC,
        _ => null,
    };

    /// <summary>Reloads mode-dependent state when the fan mode changes.</summary>
    private void SyncMode(FanMode mode)
    {
        if (mode == _loadedMode) return;
        _loadedMode = mode;
        ProfileTitle = $"Düzenlenen fan sesi: {FanModes.DisplayName(mode)}";
        SetPumpFlags(_host.Settings.PumpPercent);
        SetSource(_host.Settings.CaseFanSource);
        if (_selectedRole is ChannelRole role) Curve = LoadCurve(role, mode);
    }

    private FanCurve LoadCurve(ChannelRole role, FanMode mode)
    {
        var curves = _host.Settings.FanModes.GetValueOrDefault(mode);
        var curve = role == ChannelRole.Case ? curves?.Case : curves?.Radiator;
        if (curve?.Points is not { Count: > 0 })
        {
            var defaults = BuiltInFanModes.Default(mode);
            curve = role == ChannelRole.Case ? defaults.Case : defaults.Radiator;
        }
        return new FanCurve(curve.Points.ToList());
    }

    private void Select(string id)
    {
        if (Channels.FirstOrDefault(c => c.Id == id) is not { HasCurve: true } card) return; // pump and empty have no curve
        SelectedId = id;
        _selectedRole = card.Role;
        MinPercent = ChannelRoles.MinPercent(card.Role);
        HasSelection = true;
        Curve = LoadCurve(card.Role, CurrentMode);
        foreach (var c in Channels) c.IsSelected = c.Id == id;
        SelectedTitle = $"Eğri: {card.Name}";
        if (_host.Latest is { } latest) CurrentTemp = TempFor(latest, card.Role);
    }

    private FanMode CurrentMode => _loadedMode ?? _host.Settings.FanMode;

    private void ClearSelection()
    {
        SelectedId = null;
        _selectedRole = null;
        HasSelection = false;
        Curve = null;
        CurrentTemp = null;
    }

    public void OnCurveCommitted(FanCurve curve)
    {
        if (_selectedRole is not ChannelRole role) return;
        Curve = curve;
        var mode = CurrentMode;
        var copy = new FanCurve(curve.Points.ToList());
        _host.Mutate(s =>
        {
            if (!s.FanModes.TryGetValue(mode, out var curves)) s.FanModes[mode] = curves = BuiltInFanModes.Default(mode);
            if (role == ChannelRole.Case) curves.Case = copy;
            else curves.Radiator = copy;
        }, reapply: false);
    }

    private void SetPumpFlags(int percent)
    {
        _syncingPump = true;
        IsPump80 = percent == 80;
        IsPump100 = percent != 80;
        _syncingPump = false;
    }

    partial void OnIsPump80Changed(bool value) { if (value && !_syncingPump) SetPump(80); }
    partial void OnIsPump100Changed(bool value) { if (value && !_syncingPump) SetPump(100); }

    private void SetPump(int percent) => _host.Mutate(s => s.PumpPercent = percent, reapply: false);

    private void SetSource(CaseFanSource source)
    {
        _syncingSource = true;
        CaseSourceIndex = source == CaseFanSource.CpuOnly ? 1 : 0;
        _syncingSource = false;
    }

    partial void OnCaseSourceIndexChanged(int value)
    {
        if (_syncingSource) return;
        var source = value == 1 ? CaseFanSource.CpuOnly : CaseFanSource.MaxCpuGpu;
        _host.Mutate(s => s.CaseFanSource = source, reapply: false);
    }

    private void Reset()
    {
        var mode = CurrentMode;
        _host.ResetFanMode(mode);
        // Reflect immediately; the loop thread stores the same defaults.
        if (_selectedRole is ChannelRole role)
        {
            var defaults = BuiltInFanModes.Default(mode);
            Curve = new FanCurve((role == ChannelRole.Case ? defaults.Case : defaults.Radiator).Points.ToList());
        }
    }
}
