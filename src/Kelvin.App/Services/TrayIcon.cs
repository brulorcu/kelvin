using Kelvin.App.Localization;
using Kelvin.Core.Display;
using Kelvin.Core.Engine;
using Kelvin.Core.Localization;
using Kelvin.Core.Settings;
using Forms = System.Windows.Forms;

namespace Kelvin.App.Services;

/// <summary>
/// The tray icon (WinForms <see cref="Forms.NotifyIcon"/>: WPF-UI's tray has no balloons). Create, update and
/// dispose it on the UI thread; the WPF dispatcher pumps its messages. Texts follow <see cref="Loc"/>; call
/// <see cref="ApplyLanguage"/> and <see cref="Update"/> after the language changed.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    /// <summary>Windows rejects longer tooltips.</summary>
    private const int MaxTooltip = 127;
    private const int BalloonMilliseconds = 10_000;

    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _fanMenu;
    private readonly Forms.ToolStripMenuItem _powerMenu;
    private readonly Forms.ToolStripMenuItem _openItem;
    private readonly Forms.ToolStripMenuItem _exitItem;
    private readonly Dictionary<FanMode, Forms.ToolStripMenuItem> _fanItems = new();
    private readonly Dictionary<PowerMode, Forms.ToolStripMenuItem> _powerItems = new();
    private bool _disposed;

    public TrayIcon(Action open, Action exit, Action<FanMode> setFan, Action<PowerMode> setPower)
    {
        var menu = new Forms.ContextMenuStrip();

        _fanMenu = new Forms.ToolStripMenuItem();
        foreach (var mode in Enum.GetValues<FanMode>())
        {
            var item = new Forms.ToolStripMenuItem();
            item.Click += (_, _) =>
            {
                ShowModes(mode, null);
                setFan(mode);
            };
            _fanItems[mode] = item;
            _fanMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(_fanMenu);

        _powerMenu = new Forms.ToolStripMenuItem();
        foreach (var mode in Enum.GetValues<PowerMode>())
        {
            var item = new Forms.ToolStripMenuItem();
            item.Click += (_, _) =>
            {
                ShowModes(null, mode);
                setPower(mode);
            };
            _powerItems[mode] = item;
            _powerMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(_powerMenu);

        menu.Items.Add(new Forms.ToolStripSeparator());
        _openItem = new Forms.ToolStripMenuItem();
        _openItem.Click += (_, _) => open();
        menu.Items.Add(_openItem);
        _exitItem = new Forms.ToolStripMenuItem();
        _exitItem.Click += (_, _) => exit();
        menu.Items.Add(_exitItem);

        ApplyLanguage();

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Kelvin",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
    }

    /// <summary>Relabels the menu in the language shown.</summary>
    public void ApplyLanguage()
    {
        if (_disposed) return;
        var lang = Loc.Current;
        _fanMenu.Text = Strings.Get(lang, "dash_fan_name");
        _powerMenu.Text = Strings.Get(lang, "dash_power_name");
        _openItem.Text = Strings.Get(lang, "tray_open");
        _exitItem.Text = Strings.Get(lang, "tray_exit");
        foreach (var (mode, item) in _fanItems) item.Text = DisplayText.FanModeName(mode, lang);
        foreach (var (mode, item) in _powerItems) item.Text = DisplayText.PowerModeName(mode, lang);
    }

    /// <summary>Updates the tooltip and the menu check marks. <paramref name="s"/> is null until the engine's first tick
    /// (and stays null when the hardware is unreachable).</summary>
    public void Update(EngineState? s, Phrase? hardwareFault)
    {
        if (_disposed) return;
        string text = DisplayText.Tooltip(s, hardwareFault, Loc.Current);
        _icon.Text = text.Length > MaxTooltip ? text[..MaxTooltip] : text;
        if (s is not null) ShowModes(s.FanMode, s.PowerMode);
    }

    /// <summary>Checks the given modes in the menu; null leaves that submenu as it is.</summary>
    public void ShowModes(FanMode? fan, PowerMode? power)
    {
        if (_disposed) return;
        if (fan is FanMode f)
            foreach (var (mode, item) in _fanItems) item.Checked = mode == f;
        if (power is PowerMode p)
            foreach (var (mode, item) in _powerItems) item.Checked = mode == p;
    }

    /// <summary>Shows a balloon. The caller shows each alert raise once (on its rising edge).</summary>
    public void Notify(string title, string text)
    {
        if (_disposed) return;
        // An empty balloon text throws.
        _icon.ShowBalloonTip(BalloonMilliseconds, title, text.Length > 0 ? text : title, Forms.ToolTipIcon.Warning);
    }

    /// <summary>The Kelvin icon from this assembly's resources; the Windows application icon if it can't be read.</summary>
    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Kelvin;component/Assets/kelvin.ico"));
            if (resource is not null)
            {
                using var stream = resource.Stream;
                return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Tepsi simgesi yüklenemedi");
        }
        return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone(); // a copy: Dispose must not touch the shared one
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var menu = _icon.ContextMenuStrip;
        var icon = _icon.Icon;
        _icon.Visible = false; // removes the icon at once instead of on the next mouse-over
        _icon.Dispose();
        menu?.Dispose();
        icon?.Dispose();
    }
}
