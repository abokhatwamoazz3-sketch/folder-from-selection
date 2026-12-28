namespace FolderFromSelection.Core;

public enum Mode { Help, Install, Uninstall, Run }

public sealed record Options(Mode Mode, IReadOnlyList<string> Paths);

public static class CommandLine
{
    public static Options Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return new(Mode.Help, Array.Empty<string>());
        switch (args[0].Trim().ToLowerInvariant())
        {
            case "--install": return new(Mode.Install, Array.Empty<string>());
            case "--uninstall": return new(Mode.Uninstall, Array.Empty<string>());
            case "--help" or "-h" or "/?": return new(Mode.Help, Array.Empty<string>());
        }
        var paths = args.Select(a => a.Trim().Trim('"')).Where(a => a.Length > 0).ToList();
        return new(paths.Count == 0 ? Mode.Help : Mode.Run, paths);
    }

    public const string HelpText =
        "folder-from-selection.exe --install      add \"New folder with selection\" to the right-click menu\n" +
        "folder-from-selection.exe --uninstall    remove it\n" +
        "folder-from-selection.exe <paths...>     put these files and folders into a new folder next to them";
}

/// <summary>The right-click entries, under HKEY_CURRENT_USER\Software\Classes only.</summary>
public static class ShellMenu
{
    public const string Verb = "FolderFromSelection";
    public const string Label = "New folder with selection";

    public sealed record Key(string Path, IReadOnlyDictionary<string, string> Values);

    public static IReadOnlyList<Key> Keys(string exe)
    {
        var q = "\"" + exe + "\"";
        var list = new List<Key>();
        foreach (var root in RootKeys())
        {
            list.Add(new Key(root, new Dictionary<string, string>
            {
                ["MUIVerb"] = Label,
                ["Icon"] = q,
                // "Player": the entry shows for many selected items (up to 100 for this kind of entry),
                // not only up to 15. Explorer still starts the program once per item.
                ["MultiSelectModel"] = "Player",
            }));
            list.Add(new Key(root + @"\command", new Dictionary<string, string> { [""] = q + " \"%1\"" }));
        }
        return list;
    }

    public static IReadOnlyList<string> RootKeys() => new[]
    {
        @"Software\Classes\*\shell\" + Verb,
        @"Software\Classes\Directory\shell\" + Verb,
    };
}
