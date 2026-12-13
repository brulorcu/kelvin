using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using Kelvin.App.Localization;
using Kelvin.App.Pages;
using Kelvin.App.Services;
using Kelvin.Core.Alerts;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Localization;

namespace Kelvin.App;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly EngineHost _host;
    private readonly App _app;
    private TrayIcon? _tray;
    /// <summary>The newest alert already handled for balloons. Starts empty, so alerts the engine raised before
    /// the window's first update are shown too.</summary>
    private AlertEvent? _lastAlert;

    /// <summary>The user closed the MSI Center strip for this session.</summary>
    private bool _msiClosed;
    private IReadOnlyList<AlertStrip> _strips = [];
    /// <summary>The text block of each strip in <see cref="StripHost"/>, in order.</summary>
    private readonly List<TextBlock> _stripTexts = [];
    private readonly Dictionary<RadioButton, Page> _pages = [];

    public MainWindow(EngineHost host, App app)
    {
        _host = host;
        _app = app;
        InitializeComponent();
        PageHost.Navigated += ClearJournal;

        host.Updated += OnHostUpdated;
        host.HardwareFaultChanged += OnHardwareFaultChanged;
        Loc.Instance.Changed += OnLanguageChanged;
        Loaded += (_, _) =>
        {
            NavDashboard.IsChecked = true;
            ApplyStrips();
        };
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
        Loc.Instance.Changed -= OnLanguageChanged;
        var tray = _tray;
        _tray = null;
        try { tray?.Dispose(); } catch (Exception ex) { Log.Error(ex, "Tepsi simgesi kapatılamadı"); }
    }

    private void OnHostUpdated(EngineState state) =>
        Dispatcher.BeginInvoke(() => ApplyState(state));

    private void OnHardwareFaultChanged() =>
        Dispatcher.BeginInvoke(() =>
        {
            ApplyStrips();
            if (_host.HardwareFault is { } fault) _tray?.Update(_host.Latest, fault);
        });

    /// <summary>The language changed: rebuild the strips (titles and buttons) and relabel the tray.</summary>
    private void OnLanguageChanged()
    {
        _strips = [];
        StripHost.Children.Clear();
        _stripTexts.Clear();
        ApplyStrips();
        _tray?.ApplyLanguage();
        _tray?.Update(_host.Latest, _host.HardwareFault);
    }

    private void ApplyState(EngineState state)
    {
        ApplyStrips();
        _tray?.Update(state, _host.HardwareFault);
        NotifyRaises(state);
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton item) PageHost.Navigate(PageFor(item));
    }

    private Page PageFor(RadioButton item)
    {
        if (!_pages.TryGetValue(item, out var page))
        {
            page = item == NavFans ? new FansPage()
                : item == NavLighting ? new LightingPage()
                : item == NavSettings ? new SettingsPage()
                : new DashboardPage();
            _pages[item] = page;
        }
        return page;
    }

    /// <summary>"Elle düzelt": the Fans page, with its role combos highlighted.</summary>
    private void OpenRoleFix()
    {
        ((FansPage)PageFor(NavFans)).ShowRoleFix();
        NavFans.IsChecked = true;
    }

    /// <summary>One page at a time, no history: drops the back stack once a navigation lands.</summary>
    private void ClearJournal(object sender, NavigationEventArgs e)
    {
        while (PageHost.CanGoBack) PageHost.RemoveBackEntry();
    }

    /// <summary>
    /// Rebuilds the warning strips only when strips or buttons come or go. When only texts changed (the SICAKLIK
    /// text carries live degrees) they are updated in place, so the buttons keep focus and a click in progress.
    /// </summary>
    private void ApplyStrips()
    {
        bool msi = _host.MsiConflicts.Count > 0 && !_msiClosed;
        var strips = AlertStrips.For(_host.Latest, _host.HardwareFault, msi, Loc.Current);
        if (strips.SequenceEqual(_strips)) return;

        if (AlertStrips.SameLayout(strips, _strips) && _stripTexts.Count == strips.Count)
        {
            for (int i = 0; i < strips.Count; i++)
            {
                _stripTexts[i].Text = strips[i].Text;
                AutomationProperties.SetName(StripHost.Children[i], StripName(strips[i]));
            }
        }
        else
        {
            StripHost.Children.Clear();
            _stripTexts.Clear();
            foreach (var strip in strips) StripHost.Children.Add(BuildStrip(strip));
        }
        _strips = strips;
    }

    private static string StripName(AlertStrip strip) => $"{strip.Title}: {strip.Text}";

    private Border BuildStrip(AlertStrip strip)
    {
        var row = new DockPanel { LastChildFill = true };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        if (strip.CanConfirm) actions.Children.Add(StripButton(Loc.T("strip_confirm"), "HudButton", () => _host.ConfirmWiring()));
        if (strip.CanFix) actions.Children.Add(StripButton(Loc.T("strip_fix"), "HudButtonGhost", OpenRoleFix));
        if (strip.Closable)
        {
            var close = StripButton("\uE711", "HudButtonGhost", () =>
            {
                _msiClosed = true;
                ApplyStrips();
            });
            close.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); // the ✕ glyph
            AutomationProperties.SetName(close, Loc.T("strip_close"));
            actions.Children.Add(close);
        }
        DockPanel.SetDock(actions, Dock.Right);
        row.Children.Add(actions);

        var title = new TextBlock { Text = strip.Title, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(title, Dock.Left);
        row.Children.Add(title);
        var text = new TextBlock { Text = strip.Text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        _stripTexts.Add(text);
        row.Children.Add(text);

        var border = new Border { Child = row };
        border.SetResourceReference(StyleProperty, strip.Tone switch
        {
            StripTone.Red => "HudAlertRed",
            StripTone.Amber => "HudAlertAmber",
            _ => "HudAlertBlue",
        });
        AutomationProperties.SetName(border, StripName(strip));
        return border;
    }

    private static Button StripButton(string text, string styleKey, Action click)
    {
        var button = new Button { Content = text, Margin = new Thickness(6, 0, 0, 0) };
        button.SetResourceReference(StyleProperty, styleKey);
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>One balloon per engine raise: the entries added to the alert snapshot since the last update, oldest first.</summary>
    private void NotifyRaises(EngineState state)
    {
        foreach (var alert in AlertLog.NewSince(state.Alerts, _lastAlert))
            if (ShowsBalloon(alert.Kind)) _tray?.Notify(DisplayText.AlertLabel(alert.Kind, Loc.Current), alert.Text.Render(Loc.Current));
        if (state.Alerts.Count > 0) _lastAlert = state.Alerts[0];
    }

    /// <summary>KABLO, POMPA DURDU, SICAKLIK and ACİL DURUM get a balloon; İLK TANIMA and ÖLÇÜM show in the window only.</summary>
    private static bool ShowsBalloon(AlertKind kind) =>
        kind is AlertKind.Cable or AlertKind.PumpStopped or AlertKind.Temperature or AlertKind.Emergency;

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
