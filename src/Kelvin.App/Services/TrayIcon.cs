using Kelvin.Core.Engine;
using Kelvin.Core.Settings;
using Forms = System.Windows.Forms;

namespace Kelvin.App.Services;

/// <summary>
/// The tray icon (WinForms <see cref="Forms.NotifyIcon"/>: WPF-UI's tray has no balloons). Create, update and
/// dispose it on the UI thread; the WPF dispatcher pumps its messages.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    /// <summary>Windows rejects longer tooltips.</summary>
    private const int MaxTooltip = 127;
    private const int BalloonMilliseconds = 10_000;

    private readonly Forms.NotifyIcon _icon;
    private readonly Dictionary<FanMode, Forms.ToolStripMenuItem> _fanItems = new();
    private readonly Dictionary<PowerMode, Forms.ToolStripMenuItem> _powerItems = new();
    private bool _disposed;

    public TrayIcon(Action open, Action exit, Action<FanMode> setFan, Action<PowerMode> setPower)
    {
        var menu = new Forms.ContextMenuStrip();

        var fan = new Forms.ToolStripMenuItem("Fan sesi");
        foreach (var mode in Enum.GetValues<FanMode>())
        {
            var item = new Forms.ToolStripMenuItem(FanModes.DisplayName(mode));
            item.Click += (_, _) =>
            {
                ShowModes(mode, null);
                setFan(mode);
            };
            _fanItems[mode] = item;
            fan.DropDownItems.Add(item);
        }
        menu.Items.Add(fan);

        var power = new Forms.ToolStripMenuItem("Güç");
        foreach (var mode in Enum.GetValues<PowerMode>())
        {
            var item = new Forms.ToolStripMenuItem(PowerName(mode));
            item.Click += (_, _) =>
            {
                ShowModes(null, mode);
                setPower(mode);
            };
            _powerItems[mode] = item;
            power.DropDownItems.Add(item);
        }
        menu.Items.Add(power);

        menu.Items.Add(new Forms.ToolStripSeparator());
        var openItem = new Forms.ToolStripMenuItem("Aç");
        openItem.Click += (_, _) => open();
        menu.Items.Add(openItem);
        var exitItem = new Forms.ToolStripMenuItem("Çıkış");
        exitItem.Click += (_, _) => exit();
        menu.Items.Add(exitItem);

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

    /// <summary>Updates the tooltip and the menu check marks. <paramref name="s"/> is null until the engine's first tick
    /// (and stays null when the hardware is unreachable).</summary>
    public void Update(EngineState? s, string? hardwareFault)
    {
        if (_disposed) return;
        string text = Tooltip(s, hardwareFault);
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

    /// <summary>The tooltip: the most important active warning, otherwise the CPU temperature and the two modes.</summary>
    internal static string Tooltip(EngineState? s, string? hardwareFault)
    {
        if (hardwareFault is not null) return $"Kelvin · UYARI: {hardwareFault}";
        if (s is null) return "Kelvin";
        if (s.PumpStopped) return "Kelvin · UYARI: Pompa durdu — fanlar %100";
        if (s.Wiring.CableWarning) return "Kelvin · UYARI: Kablolar değişmiş görünüyor";
        if (s.Safety.Emergency) return "Kelvin · UYARI: Aşırı sıcaklık — fanlar %100";
        if (s.Safety.CpuLost) return "Kelvin · UYARI: CPU sıcaklığı okunamıyor — fanlar %100";
        if (s.TemperatureWarning) return $"Kelvin · UYARI: {s.TemperatureText}";
        string cpu = s.CpuFanC is double c ? $"{c:0}" : "—";
        return $"Kelvin · CPU {cpu} °C · Fan {FanModes.DisplayName(s.FanMode)} · Güç {PowerName(s.PowerMode)}";
    }

    internal static string PowerName(PowerMode mode) => mode switch
    {
        PowerMode.Efficiency => "Tasarruf",
        PowerMode.Balanced => "Dengeli",
        PowerMode.Performance => "Performans",
        _ => mode.ToString(),
    };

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
