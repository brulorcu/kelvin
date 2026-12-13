using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using Kelvin.Core.Diagnostics;
using Kelvin.Core.Engine;
using Kelvin.Core.Localization;
using Kelvin.Core.Settings;
using Kelvin.Hardware;
using Microsoft.Win32;

namespace Kelvin.App.Services;

/// <summary>
/// Owns the hardware and the control engine. Everything that touches the engine or mutates settings
/// runs on one dedicated loop thread; other threads only enqueue work.
/// </summary>
public sealed class EngineHost
{
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private readonly string _dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kelvin");
    private readonly SettingsStore _store;
    private readonly ConcurrentQueue<Action> _queue = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly object _lifecycle = new();
    private AppSettings _settings;
    private Thread? _thread;
    private ControlEngine? _engine;
    private volatile MysticLightDevice? _rgb;
    private volatile EngineState? _latest;
    private bool _settingsDirty;
    private DateTime _lastSave = DateTime.MinValue;
    private bool _stopRequested;
    private bool _loadFailed; // settings file exists but could not be read: never overwrite it silently
    private volatile Phrase? _hardwareFault;

    public EngineHost()
    {
        _store = new SettingsStore(Path.Combine(_dir, "ayarlar.json"));
        try { _settings = _store.Load(); }
        catch (Exception ex)
        {
            Log.Error(ex, "Ayarlar okunamadı, varsayılanlar kullanılıyor");
            _settings = AppSettings.CreateDefault();
            _loadFailed = true;
        }
    }

    /// <summary>Last engine state (null before the first tick).</summary>
    public EngineState? Latest => _latest;

    /// <summary>Why the hardware is unreachable (null when fine). Read from any thread.</summary>
    public Phrase? HardwareFault => _hardwareFault;

    /// <summary>Raised on the loop thread when <see cref="HardwareFault"/> is set. UI subscribers must marshal to their dispatcher.</summary>
    public event Action? HardwareFaultChanged;

    /// <summary>Raised on the loop thread after each tick. UI subscribers must marshal to their dispatcher.</summary>
    public event Action<EngineState>? Updated;

    /// <summary>Live settings object for read-only display. UI must change it only through <see cref="Mutate"/>.</summary>
    public AppSettings Settings => _settings;

    /// <summary>MSI services found running at start (empty when none or unknown).</summary>
    public IReadOnlyList<string> MsiConflicts { get; private set; } = [];

    public void Start()
    {
        lock (_lifecycle)
        {
            if (_thread != null) return;
            MsiConflicts = MsiServiceCheck.RunningConflicts(IsServiceRunning);
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Kelvin.Engine" };
            _thread.Start();
        }
    }

    /// <summary>"Fan sesi": the curves the fans follow. Read live by the engine on its next tick.</summary>
    public void SetFanMode(FanMode mode) => Mutate(s => s.FanMode = mode, reapply: false);

    /// <summary>"Güç": the Windows power mode, applied at once.</summary>
    public void SetPowerMode(PowerMode mode) => Mutate(s => s.PowerMode = mode, reapply: true);

    /// <summary>"DİL": "tr", "en", or null to follow Windows. The window switches itself through Loc.</summary>
    public void SetLanguage(string? code) => Mutate(s => s.Language = Languages.Normalize(code), reapply: false);

    /// <summary>"Varsayılana dön": the built-in curves of <paramref name="mode"/>.</summary>
    public void ResetFanMode(FanMode mode) => Mutate(s => s.FanModes[mode] = BuiltInFanModes.Default(mode), reapply: false);

    /// <summary>"Doğru, kaydet": saves the proposed wiring. The engine raises SettingsChanged when it saved.</summary>
    public void ConfirmWiring() => Enqueue(() => _engine?.ConfirmWiring());

    /// <summary>"Elle düzelt": saves one header's role if the last probe allows it.</summary>
    public void SetRole(string id, ChannelRole role) => Enqueue(() =>
    {
        if (_engine?.TrySetRole(id, role) == false) Log.Write($"{id} rolü {role} yapılamadı (ölçüm buna izin vermiyor).");
    });

    /// <summary>Runs <paramref name="change"/> on the loop thread, optionally re-applies the settings
    /// (power mode and light) through the engine, and marks settings dirty (saved by the debounce).</summary>
    public void Mutate(Action<AppSettings> change, bool reapply)
    {
        Enqueue(() =>
        {
            change(_settings);
            if (reapply) _engine?.ApplySettings();
            MarkDirtyByUser();
        });
    }

    /// <summary>Puts the lights back to what they were before Kelvin first touched them (backup file).</summary>
    public void RestoreLights() => Enqueue(() => _rgb?.RestoreBackup());

    public void SaveSettings() => Enqueue(() =>
    {
        if (ResolveLoadFailure()) SaveNow();
    });

    /// <summary>A deliberate user change after a failed load: keep the old file as ayarlar.yedek.json, then allow saving.</summary>
    private void MarkDirtyByUser()
    {
        if (ResolveLoadFailure()) _settingsDirty = true;
    }

    private bool ResolveLoadFailure()
    {
        if (!_loadFailed) return true;
        try
        {
            _store.BackupExisting();
            _loadFailed = false;
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Eski ayar dosyası yedeklenemedi, kaydedilmeyecek");
            return false;
        }
    }

    public async Task StopAsync()
    {
        var thread = BeginStop();
        if (thread == null) return;
        await Task.Run(() => JoinOrLog(thread));
    }

    /// <summary>Synchronous stop for SessionEnding / crash paths. Idempotent.</summary>
    public void StopBlocking()
    {
        var thread = BeginStop();
        if (thread != null) JoinOrLog(thread);
    }

    private Thread? BeginStop()
    {
        lock (_lifecycle)
        {
            if (!_stopRequested)
            {
                _stopRequested = true;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                _cts.Cancel();
            }
            return _thread;
        }
    }

    private static void JoinOrLog(Thread thread)
    {
        if (!thread.Join(StopTimeout)) Log.Write("Motor döngüsü 5 sn içinde durmadı.");
    }

    private void Enqueue(Action action) => _queue.Enqueue(action);

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Enqueue(() => _engine?.OnResume());
    }

    private void Loop()
    {
        LhmHardware? hardware = null;
        MysticLightDevice? rgb = null;
        try
        {
            try { hardware = new LhmHardware(); }
            catch (Exception ex)
            {
                Log.Error(ex, "Donanıma erişilemedi");
                SetHardwareFault();
                IdleUntilStopped();
                return;
            }

            rgb = new MysticLightDevice(Path.Combine(_dir, "rgb_yedek.bin"));
            _rgb = rgb;
            var engine = new ControlEngine(hardware, hardware, rgb, new PowerModeService(), () => _settings)
            {
                Log = Log.Write, // wiring decisions and every alert raise (once per raise)
            };
            engine.SettingsChanged += MarkDirtyByUser; // only on the user's "Doğru, kaydet" / "Elle düzelt"
            engine.Updated += OnEngineUpdated;
            _engine = engine;

            SafeRun(engine.ApplySettings, "Ayarlar uygulanamadı");

            bool checkedChannels = false;
            var clock = Stopwatch.StartNew();
            double last = 0;
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            do
            {
                DrainQueue();
                double now = clock.Elapsed.TotalSeconds;
                double elapsed = now - last;
                last = now;
                SafeRun(() => engine.Tick(elapsed), "Motor turu");
                if (!checkedChannels)
                {
                    checkedChannels = true;
                    if (hardware.Channels.Count == 0) SetHardwareFault();
                }
                SaveIfDue();
            }
            while (WaitNextTick(timer));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Motor döngüsü çöktü");
        }
        finally
        {
            ShutDown(hardware, rgb);
        }
    }

    private void SetHardwareFault()
    {
        _hardwareFault = Phrase.Of("text_hardware_fault");
        SafeRun(() => HardwareFaultChanged?.Invoke(), "HardwareFaultChanged aboneliği");
    }

    /// <summary>Hardware is unreachable: stay alive (window, tray, settings) until stop is requested.</summary>
    private void IdleUntilStopped()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        do
        {
            DrainQueue();
            SaveIfDue();
        }
        while (WaitNextTick(timer));
    }

    private bool WaitNextTick(PeriodicTimer timer)
    {
        try { return timer.WaitForNextTickAsync(_cts.Token).AsTask().GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return false; }
    }

    private void ShutDown(LhmHardware? hardware, MysticLightDevice? rgb)
    {
        // Fans back to BIOS and lights restored first; queued actions then become no-ops on the engine.
        SafeRun(() => _engine?.Shutdown(), "Motor kapatılamadı");
        SafeRun(DrainQueue, "Kuyruk boşaltılamadı");
        if (_settingsDirty) SafeRun(SaveNow, "Ayarlar kaydedilemedi");
        SafeRun(() => rgb?.Dispose(), "RGB kapatılamadı");
        SafeRun(() => hardware?.Dispose(), "Donanım kapatılamadı");
    }

    private void DrainQueue()
    {
        while (_queue.TryDequeue(out var action)) SafeRun(action, "Kuyruk işlemi");
    }

    private void SaveIfDue()
    {
        if (_settingsDirty && DateTime.UtcNow - _lastSave >= SaveDebounce) SafeRun(SaveNow, "Ayarlar kaydedilemedi");
    }

    private void SaveNow()
    {
        if (_loadFailed) return; // never overwrite a file we could not read
        _settingsDirty = false;
        _lastSave = DateTime.UtcNow;
        try { _store.Save(_settings); }
        catch (Exception ex) { Log.Error(ex, "Ayarlar kaydedilemedi"); }
    }

    private void OnEngineUpdated(EngineState state)
    {
        _latest = state;
        var handlers = Updated;
        if (handlers == null) return;
        foreach (var handler in handlers.GetInvocationList().Cast<Action<EngineState>>())
        {
            try { handler(state); }
            catch (Exception ex) { Log.Error(ex, "Updated aboneliği"); }
        }
    }

    private static void SafeRun(Action action, string context)
    {
        try { action(); }
        catch (Exception ex) { Log.Error(ex, context); }
    }

    private static bool IsServiceRunning(string name)
    {
        using var controller = new ServiceController(name);
        return controller.Status == ServiceControllerStatus.Running; // missing service throws -> treated as not running
    }
}
