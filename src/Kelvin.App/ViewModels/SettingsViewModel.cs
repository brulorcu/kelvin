using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Services;
using Kelvin.Core.Engine;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

/// <summary>One row of the profile list; renaming happens inline.</summary>
public sealed partial class ProfileRow : ObservableObject
{
    public ProfileRow(string name, bool isBuiltIn, bool isActive, SettingsViewModel owner)
    {
        Name = name;
        IsBuiltIn = isBuiltIn;
        IsActive = isActive;
        BeginRenameCommand = new RelayCommand(() => owner.BeginRename(this), () => !IsBuiltIn);
        CommitRenameCommand = new RelayCommand(() => owner.CommitRename(this));
        CancelRenameCommand = new RelayCommand(() => owner.CancelRename(this));
        DeleteCommand = new AsyncRelayCommand(() => owner.DeleteAsync(this), () => !IsBuiltIn);
    }

    public string Name { get; }
    public bool IsBuiltIn { get; }
    public bool IsActive { get; }
    public IRelayCommand BeginRenameCommand { get; }
    public IRelayCommand CommitRenameCommand { get; }
    public IRelayCommand CancelRenameCommand { get; }
    public IAsyncRelayCommand DeleteCommand { get; }

    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _editText = "";
    [ObservableProperty] private bool _editInvalid;
}

/// <summary>Settings page state. Every change goes through <see cref="EngineHost.Mutate"/>.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private readonly Func<string, Task<bool>> _confirmDelete;
    private bool _attached;
    private bool _syncingStartup;
    private bool _syncingTray;
    private string? _lastActive;

    public SettingsViewModel(EngineHost host, Dispatcher dispatcher, Func<string, Task<bool>> confirmDelete)
    {
        _host = host;
        _dispatcher = dispatcher;
        _confirmDelete = confirmDelete;
        NewProfileCommand = new RelayCommand(NewProfile);
        RestoreLightsCommand = new RelayCommand(RestoreLights);
        Version = ReadVersion();
    }

    public ObservableCollection<ProfileRow> Profiles { get; } = new();
    public IRelayCommand NewProfileCommand { get; }
    public IRelayCommand RestoreLightsCommand { get; }
    public string Version { get; }
    public bool StartupIdle => !StartupBusy;

    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _minimizeToTray = true;
    [ObservableProperty] private bool _rgbAvailable;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartupIdle))]
    private bool _startupBusy;
    [ObservableProperty] private string _errorMessage = "";
    [ObservableProperty] private bool _hasError;
    [ObservableProperty] private string _statusMessage = "";

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _host.Updated += OnUpdated;

        _syncingTray = true;
        MinimizeToTray = _host.Settings.MinimizeToTray;
        _syncingTray = false;

        RgbAvailable = _host.Latest?.RgbAvailable ?? false;
        RefreshProfiles();
        _ = LoadStartupAsync();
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
            if (!_attached) return;
            RgbAvailable = state.RgbAvailable;
            if (state.ActiveProfile != _lastActive) RefreshProfiles();
        });

    // ---- start with Windows ----

    private async Task LoadStartupAsync()
    {
        StartupBusy = true;
        bool enabled = await Task.Run(() => StartupTask.IsEnabled(SchtasksRunner.Run));
        _syncingStartup = true;
        StartWithWindows = enabled;
        _syncingStartup = false;
        StartupBusy = false;
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_syncingStartup) return;
        _ = ChangeStartupAsync(value);
    }

    private async Task ChangeStartupAsync(bool enable)
    {
        SetError("");
        StartupBusy = true;
        try
        {
            await Task.Run(() =>
            {
                if (enable) SchtasksRunner.EnableStartup();
                else StartupTask.Disable(SchtasksRunner.Run);
            });
            _host.Mutate(s => s.StartWithWindows = enable, reapplyProfile: false);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Başlangıç görevi değiştirilemedi");
            _syncingStartup = true;
            StartWithWindows = !enable;
            _syncingStartup = false;
            SetError(ex.Message);
        }
        finally
        {
            StartupBusy = false;
        }
    }

    partial void OnMinimizeToTrayChanged(bool value)
    {
        if (_syncingTray) return;
        _host.Mutate(s => s.MinimizeToTray = value, reapplyProfile: false);
    }

    // ---- profiles ----

    private void RefreshProfiles()
    {
        var profiles = _host.TryProfilesSnapshot();
        if (profiles == null) return;
        _lastActive = _host.Latest?.ActiveProfile ?? _host.Settings.ActiveProfile;
        var editing = Profiles.FirstOrDefault(p => p.IsEditing);
        string? editName = editing?.Name;
        string editText = editing?.EditText ?? "";

        Profiles.Clear();
        foreach (var p in profiles)
        {
            var row = new ProfileRow(p.Name, p.IsBuiltIn, p.Name == _lastActive, this);
            if (p.Name == editName) { row.IsEditing = true; row.EditText = editText; }
            Profiles.Add(row);
        }
    }

    private void MutateProfiles(Action<AppSettings> change, bool reapply) =>
        _host.Mutate(s =>
        {
            change(s);
            _dispatcher.BeginInvoke(() => { if (_attached) RefreshProfiles(); });
        }, reapplyProfile: reapply);

    private void NewProfile() =>
        MutateProfiles(s =>
        {
            var active = s.Profiles.FirstOrDefault(p => p.Name == s.ActiveProfile);
            if (active == null) return;
            var name = ProfileOps.UniqueName(s.Profiles.Select(p => p.Name), "Yeni profil");
            s.Profiles.Add(ProfileOps.CopyOf(active, name));
        }, reapply: false);

    internal void BeginRename(ProfileRow row)
    {
        foreach (var p in Profiles) p.IsEditing = false;
        row.EditText = row.Name;
        row.EditInvalid = false;
        row.IsEditing = true;
    }

    internal void CancelRename(ProfileRow row)
    {
        row.IsEditing = false;
        row.EditInvalid = false;
    }

    internal void CommitRename(ProfileRow row)
    {
        string oldName = row.Name;
        string newName = (row.EditText ?? "").Trim();
        if (newName == oldName) { CancelRename(row); return; }
        if (!ProfileOps.CanRename(_host.Settings, oldName, newName))
        {
            row.EditInvalid = true;
            return;
        }

        row.IsEditing = false;
        row.EditInvalid = false;
        MutateProfiles(s =>
        {
            if (!ProfileOps.CanRename(s, oldName, newName)) return;
            s.Profiles.First(p => p.Name == oldName).Name = newName;
            if (s.ActiveProfile == oldName) s.ActiveProfile = newName;
        }, reapply: false);
    }

    internal async Task DeleteAsync(ProfileRow row)
    {
        if (row.IsBuiltIn) return;
        if (!await _confirmDelete(row.Name)) return;
        string name = row.Name;
        bool wasActive = row.IsActive;
        MutateProfiles(s => ProfileOps.Delete(s, name), reapply: wasActive);
    }

    // ---- lights ----

    private void RestoreLights()
    {
        if (!RgbAvailable) return;
        _host.RestoreLights();
        StatusMessage = "Işıkları ilk hâline döndürme isteği gönderildi.";
    }

    // ---- misc ----

    private void SetError(string message)
    {
        ErrorMessage = message;
        HasError = message.Length > 0;
    }

    private static string ReadVersion()
    {
        var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                   ?? "?";
        int plus = info.IndexOf('+');
        return plus > 0 ? info[..plus] : info;
    }
}
