using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Kelvin.App.Pages;
using Kelvin.App.Services;
using Kelvin.Core.Engine;
using Kelvin.Core.Safety;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using MenuItem = System.Windows.Controls.MenuItem;

namespace Kelvin.App;

public partial class MainWindow : FluentWindow
{
    private readonly EngineHost _host;
    private readonly App _app;
    private readonly List<MenuItem> _profileItems = new();
    private bool _trayRegistered;
    private string _traySignature = "";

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

    /// <summary>Creates the window handle (so a tray-only start works) and registers the tray icon.</summary>
    public void InitializeTray()
    {
        new WindowInteropHelper(this).EnsureHandle();

        TrayIcon.Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/kelvin.ico"));
        TrayIcon.Menu = BuildTrayMenu();
        TrayIcon.Register();
        _trayRegistered = true;
    }

    public void DisposeTray()
    {
        _host.Updated -= OnHostUpdated;
        _host.HardwareFaultChanged -= OnHardwareFaultChanged;
        if (!_trayRegistered) return;
        _trayRegistered = false;
        try { TrayIcon.Unregister(); TrayIcon.Dispose(); } catch { }
    }

    private ContextMenu BuildTrayMenu()
    {
        var menu = new ContextMenu();
        _profileItems.Clear();
        var profileNames = (_host.TryProfilesSnapshot() ?? []).Select(p => p.Name).ToList();
        _traySignature = TraySignature(profileNames, _host.Settings.ActiveProfile);
        foreach (var name in profileNames)
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = name == _host.Settings.ActiveProfile };
            string captured = name;
            item.Click += (_, _) =>
            {
                _host.ApplyProfile(captured);
                RefreshProfileChecks(captured);
            };
            _profileItems.Add(item);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());

        var open = new MenuItem { Header = "Aç" };
        open.Click += (_, _) => ShowAndActivate();
        menu.Items.Add(open);

        var exit = new MenuItem { Header = "Çıkış" };
        exit.Click += async (_, _) => await _app.RequestExitAsync();
        menu.Items.Add(exit);
        return menu;
    }

    private static string TraySignature(IEnumerable<string> names, string active) =>
        string.Join("", names) + "" + active;

    /// <summary>Rebuilds the tray menu when profiles were added, renamed or removed, or the active one changed.</summary>
    private void RefreshTrayMenuIfNeeded(string active)
    {
        if (!_trayRegistered) return;
        var names = _host.TryProfilesSnapshot()?.Select(p => p.Name).ToList();
        if (names == null || TraySignature(names, active) == _traySignature) return;
        TrayIcon.Menu = BuildTrayMenu();
        RefreshProfileChecks(active);
    }

    private void RefreshProfileChecks(string active)
    {
        foreach (var item in _profileItems) item.IsChecked = (string)item.Header == active;
    }

    private void OnTrayDoubleClick(object sender, RoutedEventArgs e) => ShowAndActivate();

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
            if (_trayRegistered) TrayIcon.TooltipText = $"Kelvin · UYARI: {fault}";
        }
    }

    private void ApplyState(EngineState state)
    {
        bool fault = _host.HardwareFault != null;
        CpuLostBar.IsOpen = state.Safety.CpuLost && !fault;
        EmergencyBar.IsOpen = state.Safety.Emergency;
        HardwareBar.IsOpen = fault;
        RefreshTrayMenuIfNeeded(state.ActiveProfile);
        RefreshProfileChecks(state.ActiveProfile);

        string cpu = state.CpuAvgC is double c ? $"{c:0}" : "—";
        TrayIcon.TooltipText = TrayTooltip(_host.HardwareFault, state.Safety, cpu, state.ActiveProfile);
    }

    // WPF-UI.Tray has no balloon API, so warnings are shown in the tooltip and the in-window bars.
    internal static string TrayTooltip(string? hardwareFault, SafetyState safety, string cpu, string profile)
    {
        if (hardwareFault != null) return $"Kelvin · UYARI: {hardwareFault}";
        if (safety.CpuLost) return "Kelvin · UYARI: CPU sıcaklığı okunamıyor — fanlar %100";
        if (safety.Emergency) return "Kelvin · UYARI: Aşırı sıcaklık — fanlar %100";
        return $"Kelvin · CPU {cpu} °C · {profile}";
    }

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
