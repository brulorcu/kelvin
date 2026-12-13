using System.Globalization;
using System.Windows;
using Kelvin.App.Localization;
using Kelvin.App.Services;
using Kelvin.Core.Localization;

namespace Kelvin.App;

public partial class App : Application
{
    private SingleInstance? _single;
    private EngineHost? _host;
    private MainWindow? _window;
    private int _exiting;
    private int _exitRequested;

    /// <summary>Engine host for pages (created in OnStartup, before any page exists).</summary>
    public EngineHost Host => _host ?? throw new InvalidOperationException("Engine host not started.");

    public bool IsExiting => Volatile.Read(ref _exiting) != 0;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Headless diagnostics first (ruling R3), before the single-instance check.
        if (e.Args.Contains("--tani"))
        {
            Diagnostics.Run();
            Shutdown(0);
            return;
        }
        if (e.Args.Contains("--rgb-tarama"))
        {
            RgbDiagnostics.Run();
            Shutdown(0);
            return;
        }

        if (e.Args.Contains("--cik"))
        {
            // Installer switch: ask the running copy to exit cleanly (fans to BIOS), then leave.
            SingleInstance.SignalExit();
            Shutdown(0);
            return;
        }

        if (e.Args.Contains("--baslangic-ac") || e.Args.Contains("--baslangic-kapat"))
        {
            Shutdown(RunStartupSwitch(e.Args.Contains("--baslangic-ac")));
            return;
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _single = new SingleInstance();
        if (!_single.TryAcquire())
        {
            SingleInstance.SignalFirst();
            _single.Dispose();
            Shutdown(0);
            return;
        }

        // Listen right away: the dispatcher queues the callback until OnStartup has finished,
        // so an early --cik still finds the host and window and exits cleanly.
        _single.ListenForExit(() => Dispatcher.BeginInvoke(async () => await RequestExitAsync()));

        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "DispatcherUnhandledException");
            args.Handled = true; // a UI glitch must not take the fan controller down
            if (TooManyUiExceptions()) ExitNow();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.Write($"UnhandledException: {args.ExceptionObject}");
            _host?.StopBlocking();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _host?.StopBlocking();
        SessionEnding += (_, _) =>
        {
            Interlocked.Exchange(ref _exiting, 1);
            _host?.StopBlocking();
        };

        // The HUD theme is always dark (ThemesDictionary Theme="Dark"); glows follow the Windows animation setting.
        ApplyMotionPreference();
        SystemParameters.StaticPropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SystemParameters.ClientAreaAnimation)) ApplyMotionPreference();
        };

        _host = new EngineHost();
        // The saved language, or the Windows display language; before any window or tray text exists.
        Loc.Instance.Apply(Languages.Resolve(_host.Settings.Language, CultureInfo.CurrentUICulture));
        _host.Start();

        // Without a window and tray the user could neither see nor stop Kelvin: never keep controlling fans then.
        try
        {
            _window = new MainWindow(_host, this);
            _single.ListenForShow(() => Dispatcher.BeginInvoke(() => _window?.ShowAndActivate()));
            _window.InitializeTray();
            if (!e.Args.Contains("--tray")) _window.ShowAndActivate();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Pencere veya tepsi simgesi açılamadı");
            Interlocked.Exchange(ref _exiting, 1);
            try { _host.StopBlocking(); } catch { } // the fans go back to BIOS before the message says so
            System.Windows.MessageBox.Show(Loc.F("app_start_failed", ex.Message),
                "Kelvin", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitNow();
        }
    }

    /// <summary>Turns the HUD glows off while Windows animations are off (RingGauge checks the setting itself).</summary>
    private void ApplyMotionPreference() =>
        Resources["HudGlowOpacity"] = SystemParameters.ClientAreaAnimation ? 1.0 : 0.0;

    private const int MaxUiExceptions = 20;
    private static readonly TimeSpan UiExceptionWindow = TimeSpan.FromSeconds(60);
    private readonly Queue<DateTime> _uiExceptions = new();

    /// <summary>Records a UI exception; true when more than 20 happened within 60 s (UI is stuck in a failure loop).</summary>
    private bool TooManyUiExceptions()
    {
        var now = DateTime.UtcNow;
        _uiExceptions.Enqueue(now);
        while (_uiExceptions.Count > 0 && now - _uiExceptions.Peek() > UiExceptionWindow) _uiExceptions.Dequeue();
        return _uiExceptions.Count > MaxUiExceptions;
    }

    private static int RunStartupSwitch(bool enable)
    {
        try
        {
            if (enable) SchtasksRunner.EnableStartup();
            else Kelvin.Core.Settings.StartupTask.Disable(SchtasksRunner.Run);
            return 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Başlangıç görevi değiştirilemedi");
            return 1;
        }
    }

    /// <summary>Clean exit: releases fans to BIOS and restores lights, then shuts the app down.</summary>
    public async Task RequestExitAsync()
    {
        if (Interlocked.Exchange(ref _exitRequested, 1) != 0) return; // single-flight
        Interlocked.Exchange(ref _exiting, 1);
        try
        {
            if (_host != null) await _host.StopAsync();
        }
        catch (Exception ex) { Log.Error(ex, "RequestExit"); }
        _window?.DisposeTray();
        Shutdown();
    }

    private void ExitNow()
    {
        Interlocked.Exchange(ref _exiting, 1);
        try { _host?.StopBlocking(); } catch { }
        try { _window?.DisposeTray(); } catch { }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _host?.StopBlocking(); } catch { }
        try { _window?.DisposeTray(); } catch { } // no ghost icon left in the tray
        _single?.Dispose();
        base.OnExit(e);
    }
}
