using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Localization;
using Kelvin.App.Services;
using Kelvin.Core.Alerts;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Fans;
using Kelvin.Core.Localization;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.App.ViewModels;

/// <summary>One item of a header's role combo.</summary>
public sealed record RoleChoice(ChannelRole Role, string Label);

/// <summary>
/// One header on the Fans page. The combo offers only the roles the last probe allows (<see cref="ManualRoleRules"/>);
/// picking one calls <see cref="EngineHost.SetRole"/>. It shows the saved role, which may be absent from the list
/// (a header saved as Radyatör that the probe saw as a pump): the combo is then blank until "Pompa" is picked.
/// </summary>
public sealed partial class FanChannelRow : ObservableObject
{
    /// <summary>Updates a picked role may wait for the loop thread to save it before the saved role is shown again.</summary>
    private const int PendingUpdates = 3;

    private readonly Action<string, ChannelRole> _setRole;
    private ProbeClass? _probe;
    private Lang? _lang;
    private bool _syncing;
    private ChannelRole? _pending;
    private int _pendingLeft;

    public FanChannelRow(string id, Action<string, ChannelRole> setRole)
    {
        Id = id;
        Chip = DisplayText.ChipOf(id);
        _comboName = Strings.Format(Loc.Current, "fans_role_of", Chip);
        _setRole = setRole;
    }

    public string Id { get; }
    public string Chip { get; }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _isPump;
    [ObservableProperty] private string _probeText = DisplayText.ProbeLabel(null, Loc.Current);
    /// <summary>The combo's accessible name, <c>CPU_FAN rolü</c>.</summary>
    [ObservableProperty] private string _comboName;
    [ObservableProperty] private string? _reason;
    [ObservableProperty] private string _percent = "";
    [ObservableProperty] private string _rpm = "";
    [ObservableProperty] private IReadOnlyList<RoleChoice> _roleChoices = [];
    [ObservableProperty] private RoleChoice? _selectedRole;
    [ObservableProperty] private bool _highlight;
    /// <summary><c>ŞU AN: …</c> when the header runs with another role than the combo shows; null when they agree.</summary>
    [ObservableProperty] private string? _running;

    internal void Update(ChannelState channel, ChannelRole shownRole)
    {
        var lang = Loc.Current;
        Name = DisplayText.RoleName(channel.Role, lang);
        ComboName = Strings.Format(lang, "fans_role_of", Chip);
        IsPump = channel.Role == ChannelRole.Pump;
        Percent = DisplayText.Percent(double.IsFinite(channel.TargetPercent) ? channel.TargetPercent : 0, lang);
        Rpm = DisplayText.Rpm(channel.Rpm);

        _syncing = true;
        try
        {
            if (channel.Probe != _probe || RoleChoices.Count == 0 || _lang != lang)
            {
                _probe = channel.Probe;
                _lang = lang;
                var probe = channel.Probe ?? ProbeClass.Unknown;
                ProbeText = DisplayText.ProbeLabel(channel.Probe, lang);
                Reason = ManualRoleRules.Reason(probe)?.Render(lang);
                RoleChoices = ManualRoleRules.Allowed(probe).Select(r => new RoleChoice(r, DisplayText.RoleName(r, lang))).ToList();
            }

            // A pick is shown until the saved role catches up (or a few updates pass: the engine refused it).
            if (_pending is ChannelRole pending && (pending == shownRole || --_pendingLeft <= 0)) _pending = null;
            var role = _pending ?? shownRole;
            SelectedRole = RoleChoices.FirstOrDefault(c => c.Role == role); // null (blank, "Seçin") when not allowed
            Running = DisplayText.RunningNote(role, channel.Role, lang);
        }
        finally { _syncing = false; }
    }

    partial void OnSelectedRoleChanged(RoleChoice? value)
    {
        if (_syncing || value is null) return;
        _pending = value.Role;
        _pendingLeft = PendingUpdates;
        _setRole(Id, value.Role);
    }
}

/// <summary>
/// The "FANLAR" page: header roles ("Elle düzelt") and the curves of the fan mode being edited. Reads
/// <see cref="EngineHost.Latest"/>/<see cref="EngineHost.Updated"/>; every change goes through <see cref="EngineHost"/>.
/// Editing a mode never changes the active fan mode.
/// </summary>
public sealed partial class FansViewModel : ObservableObject
{
    private const int Radiator = (int)ChannelRole.Radiator, Case = (int)ChannelRole.Case;

    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private bool _attached;
    private FanMode _editMode;
    private ChannelRole _curveRole = ChannelRole.Radiator;
    /// <summary>The page was opened through "Elle düzelt"; cleared when the warning clears.</summary>
    private bool _fixRequested;

    public FansViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        foreach (var mode in Enum.GetValues<FanMode>())
            EditModes.Add(new ModeChoice((int)mode, () => DisplayText.FanModeName(mode, Loc.Current), () => SelectEditMode(mode)));
        CurveTabs.Add(new ModeChoice(Radiator, () => Loc.T("fans_curve_radiator"), () => SelectCurve(ChannelRole.Radiator)));
        CurveTabs.Add(new ModeChoice(Case, () => Loc.T("fans_curve_case"), () => SelectCurve(ChannelRole.Case)));
        PumpChoices.Add(new ModeChoice(80, () => DisplayText.Percent(80, Loc.Current), () => SetPump(80)));
        PumpChoices.Add(new ModeChoice(100, () => DisplayText.Percent(100, Loc.Current), () => SetPump(100)));
        SourceChoices.Add(new ModeChoice((int)CaseFanSource.MaxCpuGpu, () => Loc.T("fans_source_max"),
            () => SetSource(CaseFanSource.MaxCpuGpu)));
        SourceChoices.Add(new ModeChoice((int)CaseFanSource.CpuOnly, () => Loc.T("fans_source_cpu"), () => SetSource(CaseFanSource.CpuOnly)));
        ResetCommand = new RelayCommand(Reset);
    }

    public ObservableCollection<ModeChoice> EditModes { get; } = [];
    public ObservableCollection<ModeChoice> CurveTabs { get; } = [];
    public ObservableCollection<ModeChoice> PumpChoices { get; } = [];
    public ObservableCollection<ModeChoice> SourceChoices { get; } = [];
    public ObservableCollection<FanChannelRow> Channels { get; } = [];
    /// <summary>"BOŞ GİRİŞLER": headers the probe saw empty and the main list leaves out.</summary>
    public ObservableCollection<FanChannelRow> EmptyChannels { get; } = [];
    public IRelayCommand ResetCommand { get; }

    [ObservableProperty] private FanCurve? _curve;
    [ObservableProperty] private double _minPercent = ChannelRoles.MinPercent(ChannelRole.Radiator);
    [ObservableProperty] private double? _currentTemp;
    [ObservableProperty] private string _proposal = "";
    [ObservableProperty] private bool _hasProposal;
    [ObservableProperty] private bool _hasEmptyChannels;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;
        Loc.Instance.Changed += OnLanguageChanged;
        Relabel(); // the language may have changed while the page was away
        _editMode = _host.Latest?.FanMode ?? _host.Settings.FanMode; // "Düzenlenen" starts at the active mode
        ShowEditMode();
        ShowCurveTab();
        // Pump and source are read here only: a click shows at once, before the loop thread has saved it.
        ShowPump(_host.Settings.PumpPercent);
        ShowSource(_host.Settings.CaseFanSource);
        Curve = LoadCurve(_curveRole, _editMode);
        if (_host.Latest is { } latest) Apply(latest);
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _host.Updated -= OnUpdated;
        Loc.Instance.Changed -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        Relabel();
        if (_host.Latest is { } latest) Apply(latest);
    }

    private void Relabel()
    {
        foreach (var choice in EditModes.Concat(CurveTabs).Concat(PumpChoices).Concat(SourceChoices)) choice.Relabel();
    }

    /// <summary>"Elle düzelt": highlight the role combos until the warning clears.</summary>
    public void RequestFix()
    {
        _fixRequested = true;
        if (_host.Latest is { } latest) Apply(latest);
        else ShowHighlight(true);
    }

    private void OnUpdated(EngineState state) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_attached) Apply(state);
        });

    internal void Apply(EngineState state)
    {
        var wiring = state.Wiring;
        var saved = _host.Settings.ChannelAssignments; // replaced whole on the loop thread, never changed in place

        Sync(Channels, state.Channels.Where(DisplayText.ShowOnFansPage).ToList(), saved, wiring);
        Sync(EmptyChannels, state.Channels.Where(DisplayText.ShowAsEmptyHeader).ToList(), saved, wiring);
        HasEmptyChannels = EmptyChannels.Count > 0;

        // The fix button shows on KABLO and İLK TANIMA; once neither strip offers it, the highlight goes.
        bool fixable = AlertStrips.For(state, null, false, Loc.Current).Any(s => s.CanFix);
        if (!fixable) _fixRequested = false;
        ShowHighlight(_fixRequested);

        HasProposal = wiring.CanConfirm;
        Proposal = wiring.CanConfirm ? DisplayText.ProposalText(wiring.Effective, Loc.Current) : "";

        CurrentTemp = MarkerOf(state);
    }

    /// <summary>Makes <paramref name="rows"/> match <paramref name="channels"/>, in order, keeping existing rows (and an open combo).</summary>
    private void Sync(ObservableCollection<FanChannelRow> rows, List<ChannelState> channels,
        IReadOnlyDictionary<string, ChannelRole>? saved, WiringState wiring)
    {
        for (int i = rows.Count - 1; i >= 0; i--)
            if (channels.All(c => c.Id != rows[i].Id)) rows.RemoveAt(i);
        for (int i = 0; i < channels.Count; i++)
        {
            var c = channels[i];
            var row = rows.FirstOrDefault(x => x.Id == c.Id);
            if (row is null)
            {
                row = new FanChannelRow(c.Id, _host.SetRole);
                rows.Insert(Math.Min(i, rows.Count), row);
            }
            row.Update(c, DisplayText.ShownRole(c.Id, saved, wiring.Effective, c.Role));
        }
    }

    private void ShowHighlight(bool on)
    {
        foreach (var row in Channels.Concat(EmptyChannels)) row.Highlight = on;
    }

    private double? MarkerOf(EngineState state) => DisplayText.CurveMarkerC(
        _curveRole, _host.Settings.CaseFanSource, state.CpuFanC, state.Safety.GpuLost ? null : state.GpuFanC);

    private void SelectEditMode(FanMode mode)
    {
        _editMode = mode;
        ShowEditMode();
        Curve = LoadCurve(_curveRole, mode);
    }

    private void SelectCurve(ChannelRole role)
    {
        _curveRole = role;
        ShowCurveTab();
        MinPercent = ChannelRoles.MinPercent(role);
        Curve = LoadCurve(role, _editMode);
        if (_host.Latest is { } latest) CurrentTemp = MarkerOf(latest);
    }

    private void ShowEditMode()
    {
        foreach (var c in EditModes) c.IsActive = c.Value == (int)_editMode;
    }

    private void ShowCurveTab()
    {
        foreach (var c in CurveTabs) c.IsActive = c.Value == (int)_curveRole;
    }

    private void ShowPump(int percent)
    {
        foreach (var c in PumpChoices) c.IsActive = c.Value == (percent == 80 ? 80 : 100);
    }

    private void ShowSource(CaseFanSource source)
    {
        foreach (var c in SourceChoices) c.IsActive = c.Value == (int)source;
    }

    /// <summary>The saved curve of <paramref name="role"/> in <paramref name="mode"/>, or the built-in one.</summary>
    private FanCurve LoadCurve(ChannelRole role, FanMode mode)
    {
        FanModeCurves? curves = null;
        try
        {
            // A copy: the loop thread may add a mode while we read. ToArray copies without enumerating
            // (Dictionary's CopyTo does not check for concurrent changes); a torn read falls back to the defaults.
            curves = _host.Settings.FanModes.ToArray().FirstOrDefault(p => p.Key == mode).Value;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fan eğrileri okunamadı");
        }
        var curve = role == ChannelRole.Case ? curves?.Case : curves?.Radiator;
        if (curve?.Points is not { Count: > 0 })
        {
            var defaults = BuiltInFanModes.Default(mode);
            curve = role == ChannelRole.Case ? defaults.Case : defaults.Radiator;
        }
        return new FanCurve(curve.Points.ToList());
    }

    public void OnCurveCommitted(FanCurve curve)
    {
        var role = _curveRole;
        var mode = _editMode;
        Curve = curve;
        var copy = new FanCurve(curve.Points.ToList());
        _host.Mutate(s =>
        {
            if (!s.FanModes.TryGetValue(mode, out var curves)) s.FanModes[mode] = curves = BuiltInFanModes.Default(mode);
            if (role == ChannelRole.Case) curves.Case = copy;
            else curves.Radiator = copy;
        }, reapply: false);
    }

    private void SetPump(int percent)
    {
        ShowPump(percent);
        _host.Mutate(s => s.PumpPercent = percent, reapply: false);
    }

    private void SetSource(CaseFanSource source)
    {
        ShowSource(source);
        _host.Mutate(s => s.CaseFanSource = source, reapply: false);
        if (_host.Latest is { } latest) CurrentTemp = MarkerOf(latest);
    }

    /// <summary>"Varsayılana dön": the built-in curves of the mode being edited.</summary>
    private void Reset()
    {
        var mode = _editMode;
        _host.ResetFanMode(mode);
        // Show it at once; the loop thread stores the same defaults.
        var defaults = BuiltInFanModes.Default(mode);
        Curve = new FanCurve((_curveRole == ChannelRole.Case ? defaults.Case : defaults.Radiator).Points.ToList());
    }
}
