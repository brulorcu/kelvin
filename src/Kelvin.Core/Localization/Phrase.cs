namespace Kelvin.Core.Localization;

/// <summary>
/// A user-visible text kept as a table key plus its (language-neutral) arguments, so it can be rendered in the
/// language shown at display time. Compared by value.
/// </summary>
public sealed record Phrase
{
    private Phrase(string key, string[] args)
    {
        Key = key;
        Args = args;
    }

    public string Key { get; }
    public IReadOnlyList<string> Args { get; }

    /// <summary>No text.</summary>
    public static Phrase Empty { get; } = new("", []);

    public bool IsEmpty => Key.Length == 0;

    public static Phrase Of(string key, params string[] args) => new(key, args);

    public string Render(Lang lang) => IsEmpty ? "" : Strings.Format(lang, Key, [.. Args]);

    public bool Equals(Phrase? other) =>
        other is not null && Key == other.Key && Args.SequenceEqual(other.Args);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Key);
        foreach (var arg in Args) hash.Add(arg);
        return hash.ToHashCode();
    }

    /// <summary>The Turkish text (diagnostic logs and debugging).</summary>
    public override string ToString() => Render(Lang.Tr);
}
