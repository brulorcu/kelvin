using Kelvin.Core.Fans;

namespace Kelvin.Core.Settings;

/// <summary>Pure profile-list operations used by the settings page.</summary>
public static class ProfileOps
{
    public static string UniqueName(IEnumerable<string> existing, string baseName)
    {
        var names = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++)
        {
            var candidate = $"{baseName} {i}";
            if (!names.Contains(candidate)) return candidate;
        }
    }

    public static Profile CopyOf(Profile source, string newName) => new()
    {
        Name = newName,
        IsBuiltIn = false,
        Curves = source.Curves.ToDictionary(kv => kv.Key, kv => new FanCurve(kv.Value.Points.ToList())),
        PumpPercent = source.PumpPercent,
        PowerMode = source.PowerMode,
        Light = source.Light,
    };

    public static bool CanRename(AppSettings s, string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return false;
        var profile = s.Profiles.FirstOrDefault(p => p.Name == oldName);
        if (profile == null || profile.IsBuiltIn) return false;
        return !s.Profiles.Any(p => !ReferenceEquals(p, profile)
                                    && string.Equals(p.Name, newName, StringComparison.OrdinalIgnoreCase));
    }

    public static void Delete(AppSettings s, string name)
    {
        var profile = s.Profiles.FirstOrDefault(p => p.Name == name);
        if (profile == null || profile.IsBuiltIn) return;
        s.Profiles.Remove(profile);
        if (s.ActiveProfile == name) s.ActiveProfile = BuiltInProfiles.Balanced;
    }
}
