using System.Reflection;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Services;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Settings;

namespace Kelvin.App.ViewModels;

/// <summary>Settings page state. Every change goes through <see cref="EngineHost.Mutate"/>.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly EngineHost _host;
    private readonly Dispatcher _dispatcher;
    private bool _attached;
    private bool _syncingStartup;
    private bool _syncingTray;

    public SettingsViewModel(EngineHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        RestoreLightsCommand = new RelayCommand(RestoreLights);
        Version = ReadVersion();
        foreach (var speed in Enum.GetValues<ResponseSpeed>())
            ResponseChoices.Add(new ModeChoice((int)speed, DisplayText.ResponseLabel(speed), () => SetResponse(speed)));
    }

    public IRelayCommand RestoreLightsCommand { get; }

    /// <summary>TEPKİ: Sakin / Normal / Hızlı (fan EMA time constant; the engine reads it every tick).</summary>
    public List<ModeChoice> ResponseChoices { get; } = [];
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
        ShowResponse(_host.Settings.Response);

        RgbAvailable = _host.Latest?.RgbAvailable ?? false;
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
            if (_attached) RgbAvailable = state.RgbAvailable;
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
            _host.Mutate(s => s.StartWithWindows = enable, reapply: false);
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
        _host.Mutate(s => s.MinimizeToTray = value, reapply: false);
    }

    // ---- response ----

    private void ShowResponse(ResponseSpeed speed)
    {
        foreach (var choice in ResponseChoices) choice.IsActive = choice.Value == (int)speed;
    }

    private void SetResponse(ResponseSpeed speed)
    {
        ShowResponse(speed);
        _host.Mutate(s => s.Response = speed, reapply: false);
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
