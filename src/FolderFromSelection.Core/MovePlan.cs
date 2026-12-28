namespace FolderFromSelection.Core;

public sealed record Move(string From, string To, bool IsFolder);
public sealed record Skip(string Path, string Reason);

public sealed record Plan(IReadOnlyList<Move> Moves, IReadOnlyList<Skip> Skips);

public static class MovePlan
{
    /// <summary>
    /// What to move into the new folder. An item is skipped (never overwritten) when the new
    /// folder already holds that name, when the item is the new folder itself or a folder that
    /// would contain it, or when it was listed twice.
    /// </summary>
    public static Plan Build(IReadOnlyList<Item> items, string targetFolder, Func<string, bool> existsInTarget)
    {
        var moves = new List<Move>();
        var skips = new List<Skip>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var target = Norm(targetFolder);
        foreach (var it in items)
        {
            var src = Norm(it.Path);
            if (!seen.Add(src)) continue;
            if (it.IsFolder && (target == src || target.StartsWith(src + "\\", StringComparison.OrdinalIgnoreCase)))
            {
                skips.Add(new Skip(it.Path, "the new folder would be inside it"));
                continue;
            }
            if (existsInTarget(it.Name) || moves.Any(m => string.Equals(new Item(m.To, m.IsFolder).Name, it.Name, StringComparison.OrdinalIgnoreCase)))
            {
                skips.Add(new Skip(it.Path, "something with that name is already in the new folder"));
                continue;
            }
            moves.Add(new Move(it.Path, Join(targetFolder, it.Name), it.IsFolder));
        }
        return new Plan(moves, skips);
    }

    /// <summary>The moves that put back what was moved, last one first.</summary>
    public static IReadOnlyList<Move> Undo(IReadOnlyList<Move> done) =>
        done.Reverse().Select(m => new Move(m.To, m.From, m.IsFolder)).ToList();

    private static string Norm(string p) => p.Replace('/', '\\').TrimEnd('\\');

    /// <summary>Windows-style join that also works when the tests run on Linux.</summary>
    public static string Join(string folder, string name) => Norm(folder) + "\\" + name;

    public static string ParentOf(string path)
    {
        var n = Norm(path);
        var i = n.LastIndexOf('\\');
        return i <= 0 ? n : (i == 2 && n[1] == ':' ? n[..3] : n[..i]);
    }
}

/// <summary>The paths gathered from every copy Explorer started, in the order they came, each once.</summary>
public sealed class Gathered
{
    private readonly List<string> _paths = new();
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public bool Add(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var p = path.Trim().Trim('"');
        lock (_lock) { if (!_seen.Add(p.TrimEnd('\\'))) return false; _paths.Add(p); return true; }
    }

    public IReadOnlyList<string> Snapshot() { lock (_lock) return _paths.ToList(); }
    public int Count { get { lock (_lock) return _paths.Count; } }
}
