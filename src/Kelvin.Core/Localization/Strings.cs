using System.Globalization;

namespace Kelvin.Core.Localization;

/// <summary>
/// Every user-visible text of Kelvin, in Turkish and English. Formats use <see cref="CultureInfo.InvariantCulture"/>
/// placeholders (<c>{0}</c>); arguments are passed already formatted. HUD labels stay upper case in both languages.
/// </summary>
public static class Strings
{
    private static readonly Dictionary<string, (string Tr, string En)> Entries = new(StringComparer.Ordinal)
    {
        // ---- shell ----
        ["nav_dashboard"] = ("ANA", "HOME"),
        ["nav_fans"] = ("FANLAR", "FANS"),
        ["nav_lighting"] = ("IŞIK", "LIGHTING"),
        ["nav_settings"] = ("AYARLAR", "SETTINGS"),
        ["strip_confirm"] = ("Doğru, kaydet", "Looks right, save"),
        ["strip_fix"] = ("Elle düzelt", "Fix manually"),
        ["strip_close"] = ("Kapat", "Close"),
        ["app_start_failed"] = ("Kelvin başlatılamadı: {0}. Fanlar BIOS denetimine bırakıldı.",
            "Kelvin couldn't start: {0}. The fans are back under BIOS control."),

        // ---- modes ----
        ["fan_quiet"] = ("SESSİZ", "QUIET"),
        ["fan_balanced"] = ("DENGELİ", "BALANCED"),
        ["fan_performance"] = ("PERFORMANS", "PERFORMANCE"),
        ["fan_quiet_name"] = ("Sessiz", "Quiet"),
        ["fan_balanced_name"] = ("Dengeli", "Balanced"),
        ["fan_performance_name"] = ("Performans", "Performance"),
        ["power_efficiency"] = ("TASARRUF", "EFFICIENCY"),
        ["power_balanced"] = ("DENGELİ", "BALANCED"),
        ["power_performance"] = ("PERFORMANS", "PERFORMANCE"),
        ["power_efficiency_name"] = ("Tasarruf", "Efficiency"),
        ["power_balanced_name"] = ("Dengeli", "Balanced"),
        ["power_performance_name"] = ("Performans", "Performance"),
        ["header"] = ("FAN SESİ: {0} · GÜÇ: {1}", "FAN MODE: {0} · POWER: {1}"),
        ["percent"] = ("%{0}", "{0}%"),

        // ---- dashboard ----
        ["dash_live"] = ("KELVIN // CANLI", "KELVIN // LIVE"),
        ["dash_cpu"] = ("İŞLEMCİ", "CPU"),
        ["dash_gpu"] = ("EKRAN KARTI", "GPU"),
        ["dash_cpu_gauge"] = ("İşlemci sıcaklığı", "CPU temperature"),
        ["dash_gpu_gauge"] = ("Ekran kartı sıcaklığı", "GPU temperature"),
        ["dash_power"] = ("GÜÇ", "POWER"),
        ["dash_power_name"] = ("Güç", "Power"),
        ["dash_fan"] = ("FAN SESİ", "FAN MODE"),
        ["dash_fan_name"] = ("Fan sesi", "Fan mode"),
        ["dash_alerts"] = ("SON UYARILAR", "RECENT ALERTS"),
        ["dash_no_alerts"] = ("Uyarı yok.", "No alerts."),
        ["dash_protected"] = ("KORUMALI", "PROTECTED"),
        ["gauge_sub"] = ("ANLIK {0} · YÜK {1}", "NOW {0} · LOAD {1}"),
        ["zone_blue"] = ("MAVİ", "BLUE"),
        ["zone_yellow"] = ("SARI", "YELLOW"),
        ["zone_red"] = ("KIRMIZI", "RED"),
        ["zone_n"] = ("BÖLGE {0}", "ZONE {0}"),
        ["zone_caption"] = ("{0} BÖLGE", "{0} ZONE"),

        // ---- alerts ----
        ["alert_cable"] = ("KABLO", "CABLES"),
        ["alert_pump_stopped"] = ("POMPA DURDU", "PUMP STOPPED"),
        ["alert_temperature"] = ("SICAKLIK", "TEMPERATURE"),
        ["alert_emergency"] = ("ACİL DURUM", "EMERGENCY"),
        ["alert_first_run"] = ("İLK TANIMA", "FIRST SETUP"),
        ["alert_probe"] = ("ÖLÇÜM", "DETECTION"),
        ["alert_error"] = ("HATA", "ERROR"),
        ["alert_warning"] = ("UYARI", "WARNING"),
        ["alert_msi"] = ("MSI CENTER ÇALIŞIYOR", "MSI CENTER IS RUNNING"),
        ["text_emergency"] = ("Acil durum: bütün fanlar %100", "Emergency: all fans at 100%"),
        ["text_pump_stopped"] = ("Pompa durdu: bütün fanlar %100.", "Pump stopped: all fans at 100%."),
        ["text_probing"] = ("Donanım tanınıyor… fanlar birkaç saniye tam hızda",
            "Detecting hardware… fans at full speed for a few seconds"),
        ["text_sensor_lost"] = ("CPU sıcaklığı okunamıyor — fanlar %100'de.", "Can't read the CPU temperature — fans at 100%."),
        ["text_msi"] = ("MSI Center ayarlarınızı ezebilir; kaldırmanız önerilir.",
            "MSI Center may override your settings; uninstalling it is recommended."),
        ["text_hardware_fault"] = ("Donanıma erişilemiyor (PawnIO sürücüsü kurulu mu?) — fanlar BIOS denetiminde.",
            "Can't access the hardware (is the PawnIO driver installed?) — the BIOS controls the fans."),
        ["temp_cpu_high"] = ("İşlemci {0}° — 10 sn'dir yüksek.", "CPU {0}° — too hot for 10 s."),
        ["temp_gpu_high"] = ("Ekran kartı {0}° — 10 sn'dir yüksek.", "GPU {0}° — too hot for 10 s."),

        // ---- wiring ----
        ["wiring_probe_failed"] = ("Fan girişleri ölçülemedi — fanlar %100.", "Couldn't detect the fan connections — fans at 100%."),
        ["wiring_first_run"] = ("Donanım tanındı. Doğru mu?", "Hardware detected. Is this right?"),
        ["wiring_pump_missing"] = ("Pompa bulunamadı — pompa kablosunu kontrol et.", "Pump not found — check the pump cable."),
        ["wiring_mismatch"] = ("Kablolar değişmiş görünüyor: pompa artık {0} girişinde.",
            "Cabling seems to have changed: the pump is now on {0}."),
        ["wiring_fan_on_pump"] = ("Pompa girişinde fan var gibi görünüyor.", "A fan seems to be connected to the pump header."),
        ["wiring_pump_on"] = ("{0} girişinde pompa var gibi görünüyor.", "The pump seems to be connected to {0}."),
        ["wiring_pump_reason"] = ("Bu girişte pompa var (≈3850 devir).", "A pump is connected here (≈3850 rpm)."),
        ["wiring_proposal"] = ("\"Doğru, kaydet\" bu atamayı kaydeder ve elle seçtiğiniz rollerin (Pompa dahil) yerine geçer: {0}",
            "\"Looks right, save\" saves this assignment and replaces the roles you picked by hand (Pump included): {0}"),

        // ---- roles and probe ----
        ["role_radiator"] = ("Radyatör fanları", "Radiator fans"),
        ["role_pump"] = ("Pompa", "Pump"),
        ["role_case"] = ("Kasa fanları", "Case fans"),
        ["role_empty"] = ("Boş", "Empty"),
        ["role_running"] = ("ŞU AN: {0}", "RUNNING AS: {0}"),
        ["probe_pump"] = ("ÖLÇÜM: POMPA", "DETECTED: PUMP"),
        ["probe_fan"] = ("ÖLÇÜM: FAN", "DETECTED: FAN"),
        ["probe_empty"] = ("ÖLÇÜM: BOŞ", "DETECTED: EMPTY"),
        ["probe_unknown"] = ("ÖLÇÜM: ?", "DETECTED: ?"),

        // ---- fans page ----
        ["fans_editing"] = ("Düzenlenen:", "Editing:"),
        ["fans_editing_name"] = ("Düzenlenen", "Editing"),
        ["fans_reset"] = ("Varsayılana dön", "Restore defaults"),
        ["fans_headers"] = ("GİRİŞLER", "FAN PORTS"),
        ["fans_empty_headers"] = ("BOŞ GİRİŞLER", "EMPTY PORTS"),
        ["fans_role_of"] = ("{0} rolü", "{0} role"),
        ["fans_choose"] = ("Seçin", "Choose"),
        ["fans_pump_speed"] = ("POMPA HIZI", "PUMP SPEED"),
        ["fans_pump_speed_name"] = ("Pompa hızı", "Pump speed"),
        ["fans_curve_name"] = ("Eğri", "Curve"),
        ["fans_curve_radiator"] = ("RADYATÖR EĞRİSİ", "RADIATOR CURVE"),
        ["fans_curve_case"] = ("KASA EĞRİSİ", "CASE CURVE"),
        ["fans_curve_hint"] = ("Noktaları sürükleyin; boş alana çift tıklayarak nokta ekleyin; noktaya sağ tıklayarak silin.",
            "Drag the points; double-click empty space to add one; right-click a point to remove it."),
        ["fans_source"] = ("Kasa fanları hangi sıcaklığı izlesin", "Which temperature the case fans follow"),
        ["fans_source_max"] = ("İşlemci ve ekran kartının yükseği", "Higher of CPU and GPU"),
        ["fans_source_cpu"] = ("Yalnızca işlemci", "CPU only"),

        // ---- lighting page ----
        ["light_rgb_missing"] = ("RGB denetleyicisi bulunamadı. Işık ayarları uygulanamıyor; fan kontrolü etkilenmez.",
            "RGB controller not found. Lighting settings can't be applied; fan control is unaffected."),
        ["light_preview"] = ("ÖNİZLEME", "PREVIEW"),
        ["light_effect"] = ("EFEKT", "EFFECT"),
        ["light_effect_name"] = ("Efekt", "Effect"),
        ["light_color"] = ("RENK", "COLOR"),
        ["light_color_of"] = ("Renk {0}", "Color {0}"),
        ["light_color_code"] = ("Renk kodu", "Color code"),
        ["light_brightness"] = ("PARLAKLIK", "BRIGHTNESS"),
        ["light_brightness_name"] = ("Parlaklık", "Brightness"),
        ["light_colors"] = ("IŞIK RENKLERİ", "LIGHT COLORS"),
        ["light_by_temperature"] = ("SICAKLIĞA GÖRE", "BY TEMPERATURE"),
        ["light_degrees_of"] = ("{0} derece", "{0} degrees"),
        ["light_fade_note"] = ("Renk, sıcaklık yeni bölgede ~10 sn kalınca yumuşakça geçer.",
            "The color fades smoothly once the temperature has stayed in a new zone for about 10 s."),
        ["effect_temperature"] = ("SICAKLIK", "TEMPERATURE"),
        ["effect_static"] = ("SABİT", "STATIC"),
        ["effect_breathing"] = ("NEFES", "BREATHING"),
        ["effect_off"] = ("KAPALI", "OFF"),
        ["stop_cold"] = ("SOĞUK · ALTI", "COLD · AND BELOW"),
        ["stop_warm"] = ("ILIK", "WARM"),
        ["stop_hot"] = ("SICAK · ÜSTÜ", "HOT · AND ABOVE"),
        ["stop_n"] = ("DURAK {0}", "STOP {0}"),
        ["stops_count"] = ("Üç renk durağı olmalı.", "There must be three color stops."),
        ["stops_range"] = ("Sıcaklıklar 30–100 °C arasında olmalı.", "Temperatures must be between 30 and 100 °C."),
        ["stops_order"] = ("Sıcaklıklar artan sırada ve en az 5 °C arayla olmalı.",
            "Temperatures must increase, at least 5 °C apart."),

        // ---- settings page ----
        ["set_startup"] = ("BAŞLANGIÇ", "STARTUP"),
        ["set_start_with_windows"] = ("Windows açılınca Kelvin'i başlat", "Start Kelvin with Windows"),
        ["set_start_note"] = ("Kelvin kapalıyken fanları anakart yönetir.", "While Kelvin is closed, the motherboard controls the fans."),
        ["set_tray"] = ("Pencereyi kapatınca tepsiye küçült", "Keep running in the tray when the window is closed"),
        ["set_response"] = ("TEPKİ", "RESPONSE"),
        ["set_response_name"] = ("Tepki", "Response"),
        ["set_response_note"] = ("Fanların sıcaklık değişimine ne kadar hızlı tepki vereceği.",
            "How quickly the fans react to temperature changes."),
        ["set_alerts"] = ("UYARILAR", "ALERTS"),
        ["set_always_on"] = ("HER ZAMAN AÇIK", "ALWAYS ON"),
        ["set_alert_cable"] = ("Kablo değişikliği uyarısı", "Cable change alert"),
        ["set_alert_pump"] = ("Pompa durdu uyarısı", "Pump stopped alert"),
        ["set_alert_temp"] = ("Yüksek sıcaklık uyarısı", "High temperature alert"),
        ["set_light"] = ("IŞIK", "LIGHTING"),
        ["set_restore_lights"] = ("Işıkları ilk hâline döndür", "Restore the original lighting"),
        ["set_restore_sent"] = ("Işıkları ilk hâline döndürme isteği gönderildi.", "Request to restore the original lighting sent."),
        ["set_language"] = ("DİL / LANGUAGE", "DİL / LANGUAGE"),
        ["set_language_name"] = ("Dil", "Language"),
        ["set_language_system"] = ("SİSTEM", "SYSTEM"),
        ["set_language_tr"] = ("TÜRKÇE", "TÜRKÇE"),
        ["set_language_en"] = ("ENGLISH", "ENGLISH"),
        ["set_about"] = ("HAKKINDA", "ABOUT"),
        ["response_calm"] = ("SAKİN", "CALM"),
        ["response_normal"] = ("NORMAL", "NORMAL"),
        ["response_fast"] = ("HIZLI", "FAST"),
        ["startup_create_failed"] = ("Başlangıç görevi oluşturulamadı (çıkış kodu {0}).",
            "Couldn't create the startup task (exit code {0})."),
        ["startup_delete_failed"] = ("Başlangıç görevi silinemedi (çıkış kodu {0}).",
            "Couldn't remove the startup task (exit code {0})."),

        // ---- tray ----
        ["tray_open"] = ("Aç", "Open"),
        ["tray_exit"] = ("Çıkış", "Exit"),
        ["tray_warning"] = ("Kelvin · UYARI: {0}", "Kelvin · WARNING: {0}"),
        ["tray_pump_stopped"] = ("Pompa durdu — fanlar %100", "Pump stopped — fans at 100%"),
        ["tray_cable"] = ("Kablolar değişmiş görünüyor", "Cabling seems to have changed"),
        ["tray_emergency"] = ("Aşırı sıcaklık — fanlar %100", "Overheating — fans at 100%"),
        ["tray_cpu_lost"] = ("CPU sıcaklığı okunamıyor — fanlar %100", "Can't read the CPU temperature — fans at 100%"),
        ["tray_status"] = ("Kelvin · CPU {0} °C · Fan {1} · Güç {2}", "Kelvin · CPU {0} °C · Fan {1} · Power {2}"),
    };

    private static readonly IReadOnlyDictionary<string, string> Turkish =
        Entries.ToDictionary(e => e.Key, e => e.Value.Tr, StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string> English =
        Entries.ToDictionary(e => e.Key, e => e.Value.En, StringComparer.Ordinal);

    /// <summary>The whole table of one language (for tests).</summary>
    public static IReadOnlyDictionary<string, string> Table(Lang lang) => lang == Lang.En ? English : Turkish;

    /// <summary>The text of <paramref name="key"/>; the key itself when it is missing (never throws).</summary>
    public static string Get(Lang lang, string key) => Table(lang).TryGetValue(key, out var text) ? text : key;

    /// <summary>The text of <paramref name="key"/> with its placeholders filled (invariant culture).</summary>
    public static string Format(Lang lang, string key, params object?[] args)
    {
        var text = Get(lang, key);
        if (args.Length == 0) return text;
        try { return string.Format(CultureInfo.InvariantCulture, text, args); }
        catch (FormatException) { return text; }
    }
}
