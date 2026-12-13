using System.ComponentModel;
using Kelvin.Core.Localization;

namespace Kelvin.App.Localization;

/// <summary>
/// The language shown, for XAML (<c>{l:Loc key}</c> binds to this indexer) and code (<see cref="T"/>, <see cref="F"/>).
/// <see cref="Apply"/> switches it live: bound texts update at once, and <see cref="Changed"/> tells view models,
/// the window and the tray to re-render their own texts. Use on the UI thread only.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private Loc() { }

    public Lang Lang { get; private set; } = Lang.Tr;

    /// <summary>The language shown now.</summary>
    public static Lang Current => Instance.Lang;

    public string this[string key] => Strings.Get(Lang, key);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed (bindings have been told already).</summary>
    public event Action? Changed;

    public void Apply(Lang lang)
    {
        if (lang == Lang) return;
        Lang = lang;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Lang)));
        Changed?.Invoke();
    }

    public static string T(string key) => Strings.Get(Current, key);

    public static string F(string key, params object?[] args) => Strings.Format(Current, key, args);
}
