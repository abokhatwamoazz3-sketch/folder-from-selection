namespace FolderFromSelection.Core;

public sealed record Item(string Path, bool IsFolder)
{
    /// <summary>The last part of the path. Splits on both slashes, so the tests run on Linux too.</summary>
    public string Name
    {
        get
        {
            var t = Path.TrimEnd('\\', '/');
            var i = t.LastIndexOfAny(new[] { '\\', '/' });
            return i >= 0 ? t[(i + 1)..] : t;
        }
    }
}

/// <summary>Suggests a name for the new folder from the names of the selected items.</summary>
public static class FolderNamer
{
    public const string Fallback = "New folder";
    private const int MinLength = 3;

    /// <summary>
    /// The longest start the names share (without file extensions), cut back to a whole word
    /// and with trailing separators removed. "IMG_2024_01.jpg" + "IMG_2024_02.jpg" gives "IMG_2024";
    /// "Report final v1.docx" + "Report final v2.docx" gives "Report final". A start shorter than
    /// three characters, or none, gives "New folder".
    /// </summary>
    public static string Suggest(IReadOnlyList<Item> items)
    {
        if (items.Count == 0) return Fallback;
        var stems = items.Select(i => i.IsFolder ? i.Name : Stem(i.Name)).ToList();
        var prefix = CommonPrefix(stems);

        string candidate;
        var midToken = prefix.Length > 0 && char.IsLetterOrDigit(prefix[^1]) &&
                       stems.Any(s => s.Length > prefix.Length && char.IsLetterOrDigit(s[prefix.Length]));
        if (midToken)
        {
            // Cut back to the last separator so no half-word is left ("v" of "v1"/"v2", "0" of "01"/"02").
            var cut = prefix.Length;
            while (cut > 0 && char.IsLetterOrDigit(prefix[cut - 1])) cut--;
            candidate = TrimEnds(prefix[..cut]);
            // "Report" + "Report2": cutting leaves nothing, but "Report" is a whole word in one of the names.
            if (candidate.Length < MinLength) candidate = TrimEnds(prefix.TrimEnd("0123456789".ToCharArray()));
        }
        else candidate = TrimEnds(prefix);

        candidate = MakeValid(candidate);
        return candidate.Length >= MinLength ? candidate : Fallback;
    }

    /// <summary>The name without its last extension. ".env" keeps its name.</summary>
    public static string Stem(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? name : name[..dot];
    }

    /// <summary>Case-insensitive common start, keeping the letters as the first name has them.</summary>
    public static string CommonPrefix(IReadOnlyList<string> names)
    {
        if (names.Count == 0) return "";
        var first = names[0];
        var len = first.Length;
        foreach (var n in names.Skip(1))
        {
            var i = 0;
            while (i < len && i < n.Length && char.ToUpperInvariant(first[i]) == char.ToUpperInvariant(n[i])) i++;
            len = i;
        }
        return first[..len];
    }

    private static string TrimEnds(string s) => s.Trim(' ', '-', '_', '.', ',', '(', '[', '{', '+', '~', '#', '&').TrimEnd(')', ']', '}').Trim();

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Removes characters Windows does not allow in names and avoids reserved names like CON.</summary>
    public static string MakeValid(string name)
    {
        var bad = new HashSet<char>("<>:\"/\\|?*");
        var chars = name.Where(c => c >= 32 && !bad.Contains(c)).ToArray();
        var s = new string(chars).Trim().TrimEnd('.', ' ');
        if (Reserved.Contains(s)) s += " folder";
        return s;
    }

    /// <summary>Why a name the user typed cannot be used, or null when it can.</summary>
    public static string? Problem(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Type a name for the folder.";
        if (name.IndexOfAny("<>:\"/\\|?*".ToCharArray()) >= 0) return "A folder name cannot contain < > : \" / \\ | ? *";
        if (name.TrimEnd() != name.TrimEnd().TrimEnd('.')) return "A folder name cannot end with a dot.";
        if (Reserved.Contains(name.Trim())) return $"\"{name.Trim()}\" is a name Windows keeps for itself.";
        if (name.Trim().Length > 200) return "That name is too long.";
        return null;
    }

    /// <summary>"name", then "name (2)", "name (3)"... the first one not taken.</summary>
    public static string Unique(string name, Func<string, bool> exists)
    {
        if (!exists(name)) return name;
        for (var n = 2; n < 10_000; n++)
        {
            var c = $"{name} ({n})";
            if (!exists(c)) return c;
        }
        throw new IOException("Could not find a free folder name.");
    }
}
