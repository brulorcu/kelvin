using System.Globalization;
using System.Reflection;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kelvin.App.Localization;
using Kelvin.App.Services;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Localization;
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
            ResponseChoices.Add(new ModeChoice((int)speed, () => DisplayText.ResponseLabel(speed, Loc.Current), () => SetResponse(speed)));
        LanguageChoices.Add(new ModeChoice(SystemLanguage, () => Loc.T("set_language_system"), () => SetLanguage(null)));
        LanguageChoices.Add(new ModeChoice(TurkishLanguage, () => Loc.T("set_language_tr"), () => SetLanguage(Languages.Turkish)));
        LanguageChoices.Add(new ModeChoice(EnglishLanguage, () => Loc.T("set_language_en"), () => SetLanguage(Languages.English)));
    }

    public IRelayCommand RestoreLightsCommand { get; }

    /// <summary>TEPKİ: Sakin / Normal / Hızlı (fan EMA time constant; the engine reads it every tick).</summary>
    public List<ModeChoice> ResponseChoices { get; } = [];

    /// <summary>DİL / LANGUAGE: Sistem / Türkçe / English, applied at once.</summary>
    public List<ModeChoice> LanguageChoices { get; } = [];

    private const int SystemLanguage = 0, TurkishLanguage = 1, EnglishLanguage = 2;

    /// <summary>The error and status lines as phrases, so they re-render when the language changes.</summary>
    private Phrase? _error;
    private string _rawError = "";
    private Phrase? _status;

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
        Loc.Instance.Changed += OnLanguageChanged;
        Relabel(); // the language may have changed while the page was away

        _syncingTray = true;
        MinimizeToTray = _host.Settings.MinimizeToTray;
        _syncingTray = false;
        ShowResponse(_host.Settings.Response);
        ShowLanguage(Languages.Normalize(_host.Settings.Language));

        RgbAvailable = _host.Latest?.RgbAvailable ?? false;
        _ = LoadStartupAsync();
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
        SetError(null, "");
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
            SetError(StartupTask.MessageOf(ex), ex.Message);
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

    // ---- language ----

    private void ShowLanguage(string? code)
    {
        int value = code switch { Languages.Turkish => TurkishLanguage, Languages.English => EnglishLanguage, _ => SystemLanguage };
        foreach (var choice in LanguageChoices) choice.IsActive = choice.Value == value;
    }

    /// <summary>Saves the choice and switches the window and the tray at once (no restart).</summary>
    private void SetLanguage(string? code)
    {
        ShowLanguage(code);
        _host.SetLanguage(code);
        Loc.Instance.Apply(Languages.Resolve(code, CultureInfo.CurrentUICulture));
    }

    private void OnLanguageChanged()
    {
        Relabel();
        SetError(_error, _rawError);
        if (_status is not null) StatusMessage = _status.Render(Loc.Current);
    }

    private void Relabel()
    {
        foreach (var choice in ResponseChoices.Concat(LanguageChoices)) choice.Relabel();
    }

    // ---- lights ----

    private void RestoreLights()
    {
        if (!RgbAvailable) return;
        _host.RestoreLights();
        _status = Phrase.Of("set_restore_sent");
        StatusMessage = _status.Render(Loc.Current);
    }

    // ---- misc ----

    /// <summary>Shows <paramref name="text"/> in the language shown, or <paramref name="raw"/> when there is no phrase
    /// (an unexpected exception's own message).</summary>
    private void SetError(Phrase? text, string raw)
    {
        _error = text;
        _rawError = raw;
        ErrorMessage = text?.Render(Loc.Current) ?? raw;
        HasError = ErrorMessage.Length > 0;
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
