using System.Globalization;

namespace Kelvin.Core.Localization;

/// <summary>The languages Kelvin is shown in.</summary>
public enum Lang { Tr, En }

public static class Languages
{
    public const string Turkish = "tr";
    public const string English = "en";

    /// <summary>A saved language code: "tr" or "en" (case and spaces ignored); anything else is null (follow Windows).</summary>
    public static string? Normalize(string? code) =>
        code?.Trim().ToLowerInvariant() switch
        {
            Turkish => Turkish,
            English => English,
            _ => null,
        };

    /// <summary>The language to show: the saved choice, else Turkish when the Windows UI language is Turkish, else English.</summary>
    public static Lang Resolve(string? setting, CultureInfo windowsUi) => Normalize(setting) switch
    {
        Turkish => Lang.Tr,
        English => Lang.En,
        _ => windowsUi.TwoLetterISOLanguageName == Turkish ? Lang.Tr : Lang.En,
    };
}
