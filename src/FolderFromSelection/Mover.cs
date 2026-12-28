using FolderFromSelection.Core;

namespace FolderFromSelection;

internal sealed record MoveResult(IReadOnlyList<Move> Done, IReadOnlyList<Skip> Skipped);

/// <summary>Carries out a plan. Never overwrites: File.Move and Directory.Move fail when the name is taken.</summary>
internal static class Mover
{
    public static MoveResult Run(IReadOnlyList<Move> moves)
    {
        var done = new List<Move>();
        var skipped = new List<Skip>();
        foreach (var m in moves)
        {
            try
            {
                if (m.IsFolder) Directory.Move(m.From, m.To);
                else File.Move(m.From, m.To, overwrite: false);
                done.Add(m);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                skipped.Add(new Skip(m.From, Reason(e)));
            }
        }
        return new MoveResult(done, skipped);
    }

    private static string Reason(Exception e) => e switch
    {
        UnauthorizedAccessException => "Windows did not allow moving it",
        FileNotFoundException or DirectoryNotFoundException => "it is no longer there",
        IOException io when (io.HResult & 0xFFFF) is 32 or 33 => "it is open in another program",
        IOException io when (io.HResult & 0xFFFF) is 80 or 183 => "something with that name is already in the new folder",
        _ => e.Message,
    };

    /// <summary>Moves everything back and removes the new folder if it is then empty.</summary>
    public static MoveResult Undo(IReadOnlyList<Move> done, string newFolder)
    {
        var back = Run(MovePlan.Undo(done));
        try
        {
            if (Directory.Exists(newFolder) && !Directory.EnumerateFileSystemEntries(newFolder).Any()) Directory.Delete(newFolder);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return back;
    }
}
