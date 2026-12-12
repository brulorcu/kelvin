using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using Kelvin.App.Pages;
using Kelvin.App.Services;
using Kelvin.Core.Alerts;
using Kelvin.Core.Engine;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Kelvin.App;

public partial class MainWindow : FluentWindow
{
    private readonly EngineHost _host;
    private readonly App _app;
    private TrayIcon? _tray;
    /// <summary>The newest alert already handled for balloons. Starts empty, so alerts the engine raised before
    /// the window's first update are shown too.</summary>
    private AlertEvent? _lastAlert;

    public MainWindow(EngineHost host, App app)
    {
        _host = host;
        _app = app;
        InitializeComponent();
        SystemThemeWatcher.Watch(this);

        MsiBar.IsOpen = host.MsiConflicts.Count > 0;
        Loaded += (_, _) => RootNavigation.Navigate(typeof(DashboardPage));
        host.Updated += OnHostUpdated;
        host.HardwareFaultChanged += OnHardwareFaultChanged;
        Loaded += (_, _) => ApplyHardwareFault();
    }

    public void ShowAndActivate()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true; // bring to front, then release so it does not stay on top
        Topmost = false;
        Focus();
    }

    /// <summary>Creates the window handle (so a tray-only start works) and shows the tray icon.</summary>
    public void InitializeTray()
    {
        new WindowInteropHelper(this).EnsureHandle();

        _tray = new TrayIcon(
            open: ShowAndActivate,
            exit: () => _ = _app.RequestExitAsync(),
            setFan: _host.SetFanMode,
            setPower: _host.SetPowerMode);
        _tray.ShowModes(_host.Settings.FanMode, _host.Settings.PowerMode);
        _tray.Update(_host.Latest, _host.HardwareFault);
    }

    public void DisposeTray()
    {
        _host.Updated -= OnHostUpdated;
        _host.HardwareFaultChanged -= OnHardwareFaultChanged;
        var tray = _tray;
        _tray = null;
        try { tray?.Dispose(); } catch (Exception ex) { Log.Error(ex, "Tepsi simgesi kapatılamadı"); }
    }

    private void OnHostUpdated(EngineState state) =>
        Dispatcher.BeginInvoke(() => ApplyState(state));

    private void OnHardwareFaultChanged() =>
        Dispatcher.BeginInvoke(ApplyHardwareFault);

    private void ApplyHardwareFault()
    {
        string? fault = _host.HardwareFault;
        HardwareBar.IsOpen = fault != null;
        if (fault != null)
        {
            CpuLostBar.IsOpen = false; // "fans at 100%" would be wrong: nothing is being controlled
            _tray?.Update(_host.Latest, fault);
        }
    }

    private void ApplyState(EngineState state)
    {
        bool fault = _host.HardwareFault != null;
        CpuLostBar.IsOpen = state.Safety.CpuLost && !fault;
        EmergencyBar.IsOpen = state.Safety.Emergency;
        HardwareBar.IsOpen = fault;

        _tray?.Update(state, _host.HardwareFault);
        NotifyRaises(state);
    }

    /// <summary>One balloon per engine raise: the entries added to the alert snapshot since the last update, oldest first.</summary>
    private void NotifyRaises(EngineState state)
    {
        foreach (var alert in AlertLog.NewSince(state.Alerts, _lastAlert))
            if (BalloonTitle(alert.Kind) is { } title) _tray?.Notify(title, alert.Text);
        if (state.Alerts.Count > 0) _lastAlert = state.Alerts[0];
    }

    private static string? BalloonTitle(AlertKind kind) => kind switch
    {
        AlertKind.Cable => "KABLO",
        AlertKind.PumpStopped => "POMPA DURDU",
        AlertKind.Temperature => "SICAKLIK",
        AlertKind.Emergency => "ACİL DURUM",
        _ => null, // İLK TANIMA and ÖLÇÜM show in the window only
    };

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_app.IsExiting)
        {
            e.Cancel = true;
            if (_host.Settings.MinimizeToTray) Hide();
            else _ = _app.RequestExitAsync();
        }
        base.OnClosing(e);
    }
}
