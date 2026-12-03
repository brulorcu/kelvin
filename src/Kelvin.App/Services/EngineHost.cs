using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using Kelvin.Core.Diagnostics;
using Kelvin.Core.Engine;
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

    public EngineHost()
    {
        _store = new SettingsStore(Path.Combine(_dir, "ayarlar.json"));
        try { _settings = _store.Load(); }
        catch (Exception ex)
        {
            Log.Error(ex, "Ayarlar okunamadı, varsayılanlar kullanılıyor");
            _settings = AppSettings.CreateDefault();
        }
    }

    /// <summary>Last engine state (null before the first tick).</summary>
    public EngineState? Latest => _latest;

    /// <summary>Raised on the loop thread after each tick. UI subscribers must marshal to their dispatcher.</summary>
    public event Action<EngineState>? Updated;

    /// <summary>Live settings object for read-only display. UI must change it only through <see cref="Mutate"/>.</summary>
    public AppSettings Settings => _settings;

    /// <summary>Copy of the profile list for UI reads; null when the loop thread changed it mid-copy (skip this tick).</summary>
    public List<Profile>? TryProfilesSnapshot()
    {
        try { return _settings.Profiles.ToList(); }
        catch (InvalidOperationException) { return null; }
    }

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

    public void ApplyProfile(string name) =>
        Mutate(s =>
        {
            if (s.Profiles.Any(p => p.Name == name)) s.ActiveProfile = name;
        }, reapplyProfile: true);

    /// <summary>Runs <paramref name="change"/> on the loop thread, optionally re-applies the active profile, and marks settings dirty (saved by the debounce).</summary>
    public void Mutate(Action<AppSettings> change, bool reapplyProfile)
    {
        Enqueue(() =>
        {
            change(_settings);
            if (reapplyProfile) _engine?.ApplyActiveProfile();
            _settingsDirty = true;
        });
    }

    /// <summary>Puts the lights back to what they were before Kelvin first touched them (backup file).</summary>
    public void RestoreLights() => Enqueue(() => _rgb?.RestoreBackup());

    public void SaveSettings() => Enqueue(SaveNow);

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
            hardware = new LhmHardware();
            rgb = new MysticLightDevice(Path.Combine(_dir, "rgb_yedek.bin"));
            _rgb = rgb;
            var engine = new ControlEngine(hardware, hardware, rgb, new PowerModeService(), () => _settings);
            engine.SettingsChanged += () => _settingsDirty = true;
            engine.Updated += OnEngineUpdated;
            _engine = engine;

            SafeRun(engine.ApplyActiveProfile, "Profil uygulanamadı");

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

    private bool WaitNextTick(PeriodicTimer timer)
    {
        try { return timer.WaitForNextTickAsync(_cts.Token).AsTask().GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return false; }
    }

    private void ShutDown(LhmHardware? hardware, MysticLightDevice? rgb)
    {
        SafeRun(DrainQueue, "Kuyruk boşaltılamadı");
        if (_settingsDirty) SafeRun(SaveNow, "Ayarlar kaydedilemedi");
        SafeRun(() => _engine?.Shutdown(), "Motor kapatılamadı");
        if (_settingsDirty) SafeRun(SaveNow, "Ayarlar kaydedilemedi"); // Shutdown may have changed settings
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
