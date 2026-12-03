using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Services;
using Kelvin.Core.Engine;
using Kelvin.Core.Fans;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

/// <summary>One fan channel card. The name is editable; empty text restores the default name.</summary>
public sealed partial class ChannelCard : ObservableObject
{
    private readonly Action<string, string> _rename;
    private readonly Action<string> _select;
    private string _name;

    public ChannelCard(string id, ChannelRole role, string name, Action<string, string> rename, Action<string> select)
    {
        Id = id;
        Role = role;
        _name = EngineName = name;
        _rename = rename;
        _select = select;
        SelectCommand = new RelayCommand(() => _select(Id));
    }

    public string Id { get; }
    public ChannelRole Role { get; }
    public bool IsPump => Role == ChannelRole.Pump;
    public bool HasCurve => Role != ChannelRole.Pump;
    public IRelayCommand SelectCommand { get; }

    /// <summary>Last name reported by the engine; used to avoid overwriting text the user is typing.</summary>
    public string EngineName { get; private set; }

    public string Name
    {
        get => _name;
        set
        {
            value = (value ?? "").Trim();
            if (value == _name) return;
            if (value.Length == 0)
            {
                // Entry will be removed; show the old name until the engine reports the default.
                OnPropertyChanged();
            }
            else
            {
                _name = value;
                OnPropertyChanged();
            }
            _rename(Id, value);
        }
    }

    [ObservableProperty] private string _rpm = "—";
    [ObservableProperty] private string _target = "";
    [ObservableProperty] private bool _isSelected;

    public void Update(ChannelState state)
    {
        if (state.DisplayName != EngineName)
        {
            EngineName = state.DisplayName;
            _name = state.DisplayName;
            OnPropertyChanged(nameof(Name));
        }
        Rpm = state.Rpm is double r ? $"{r:0} RPM" : "—";
        Target = $"hedef %{state.TargetPercent:0}";
    }
}

/// <summary>Fans page state. Reads <see cref="EngineHost.Latest"/>/<see cref="EngineHost.Updated"/>; every change goes through <see cref="EngineHost.Mutate"/>.</summary>
public sealed partial class FansViewModel : ObservableObject
{
    private const string CaseTemplateChannel = "System Fan #1";

    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private bool _attached;
    private string? _loadedProfile;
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
    [ObservableProperty] private bool _canReset;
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
        SyncProfile(_host.Latest?.ActiveProfile ?? _host.Settings.ActiveProfile);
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
        SyncProfile(state.ActiveProfile);

        var managed = state.Channels.Where(c => c.Managed).ToList();
        for (int i = Channels.Count - 1; i >= 0; i--)
            if (managed.All(c => c.Id != Channels[i].Id)) Channels.RemoveAt(i);
        foreach (var c in managed)
        {
            var card = Channels.FirstOrDefault(x => x.Id == c.Id);
            if (card == null)
            {
                card = new ChannelCard(c.Id, c.Role, c.DisplayName, Rename, Select);
                Channels.Add(card);
            }
            card.Update(c);
        }

        if (SelectedId == null || Channels.All(c => c.Id != SelectedId || !c.HasCurve))
        {
            var first = Channels.FirstOrDefault(c => c.HasCurve);
            if (first != null) Select(first.Id); else ClearSelection();
        }
        else
        {
            var card = Channels.First(c => c.Id == SelectedId);
            SelectedTitle = $"Eğri: {card.Name}";
        }

        CurrentTemp = TempFor(state, SelectedId);
    }

    private double? TempFor(EngineState state, string? id)
    {
        if (id == null) return null;
        return ChannelRoles.RoleOf(id) switch
        {
            ChannelRole.Radiator => state.CpuAvgC,
            ChannelRole.Case when _host.Settings.CaseFanSource == CaseFanSource.CpuOnly => state.CpuAvgC,
            ChannelRole.Case => state.CpuAvgC is double c && state.GpuAvgC is double g ? Math.Max(c, g) : state.CpuAvgC ?? state.GpuAvgC,
            _ => null,
        };
    }

    /// <summary>Reloads profile-dependent state when the active profile changes.</summary>
    private void SyncProfile(string name)
    {
        if (name == _loadedProfile) return;
        _loadedProfile = name;
        var profile = FindProfile(name);
        ProfileTitle = $"Düzenlenen profil: {name}";
        CanReset = profile?.IsBuiltIn == true;
        SetPumpFlags(profile?.PumpPercent ?? 100);
        SetSource(_host.Settings.CaseFanSource);
        if (SelectedId != null) Curve = LoadCurve(SelectedId, profile);
    }

    private Profile? FindProfile(string name) => _host.Settings.Profiles.FirstOrDefault(p => p.Name == name);

    private FanCurve LoadCurve(string id, Profile? profile)
    {
        var curves = profile?.Curves;
        var curve = curves?.GetValueOrDefault(id)
                    ?? curves?.GetValueOrDefault(CaseTemplateChannel)
                    ?? BuiltInProfiles.Default(BuiltInProfiles.Balanced).Curves[CaseTemplateChannel];
        return new FanCurve(curve.Points.ToList());
    }

    private void Select(string id)
    {
        if (Channels.FirstOrDefault(c => c.Id == id) is not { HasCurve: true }) return; // pump has no curve
        SelectedId = id;
        MinPercent = ChannelRoles.MinPercent(id);
        HasSelection = true;
        Curve = LoadCurve(id, FindProfile(_loadedProfile ?? _host.Settings.ActiveProfile));
        foreach (var c in Channels) c.IsSelected = c.Id == id;
        SelectedTitle = $"Eğri: {Channels.FirstOrDefault(c => c.Id == id)?.Name ?? id}";
        if (_host.Latest is { } latest) CurrentTemp = TempFor(latest, id);
    }

    private void ClearSelection()
    {
        SelectedId = null;
        HasSelection = false;
        Curve = null;
        CurrentTemp = null;
    }

    public void OnCurveCommitted(FanCurve curve)
    {
        if (SelectedId is not { } id || ChannelRoles.RoleOf(id) == ChannelRole.Pump) return;
        Curve = curve;
        var name = _loadedProfile ?? _host.Settings.ActiveProfile;
        _host.Mutate(s =>
        {
            var profile = s.Profiles.FirstOrDefault(p => p.Name == name);
            if (profile != null) profile.Curves[id] = new FanCurve(curve.Points.ToList());
        }, reapplyProfile: false);
    }

    private void Rename(string id, string name) =>
        _host.Mutate(s =>
        {
            if (name.Length == 0) s.ChannelNames.Remove(id);
            else s.ChannelNames[id] = name;
        }, reapplyProfile: false);

    private void SetPumpFlags(int percent)
    {
        _syncingPump = true;
        IsPump80 = percent == 80;
        IsPump100 = percent != 80;
        _syncingPump = false;
    }

    partial void OnIsPump80Changed(bool value) { if (value && !_syncingPump) SetPump(80); }
    partial void OnIsPump100Changed(bool value) { if (value && !_syncingPump) SetPump(100); }

    private void SetPump(int percent)
    {
        var name = _loadedProfile ?? _host.Settings.ActiveProfile;
        _host.Mutate(s =>
        {
            var profile = s.Profiles.FirstOrDefault(p => p.Name == name);
            if (profile != null) profile.PumpPercent = percent;
        }, reapplyProfile: false);
    }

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
        _host.Mutate(s => s.CaseFanSource = source, reapplyProfile: false);
    }

    private void Reset()
    {
        var name = _loadedProfile ?? _host.Settings.ActiveProfile;
        if (!CanReset) return;
        var defaults = BuiltInProfiles.Default(name);
        _host.Mutate(s =>
        {
            var profile = s.Profiles.FirstOrDefault(p => p.Name == name);
            if (profile == null) return;
            profile.Curves = defaults.Curves;
            profile.PumpPercent = defaults.PumpPercent;
            profile.PowerMode = defaults.PowerMode;
            profile.Light = defaults.Light;
        }, reapplyProfile: true);

        // Reflect immediately; the engine applies the same defaults on its thread.
        SetPumpFlags(defaults.PumpPercent);
        if (SelectedId is { } id) Curve = LoadCurve(id, defaults);
    }
}
