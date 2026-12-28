using FolderFromSelection.Core;
using Xunit;

namespace FolderFromSelection.Tests;

public class NamerTests
{
    private static IReadOnlyList<Item> Files(params string[] names) => names.Select(n => new Item(@"C:\Pics\" + n, false)).ToList();

    [Theory]
    [InlineData("IMG_2024_01.jpg|IMG_2024_02.jpg|IMG_2024_10.jpg", "IMG_2024")]
    [InlineData("Report final v1.docx|Report final v2.docx", "Report final")]
    [InlineData("Invoice - March.pdf|Invoice - April.pdf", "Invoice")]
    [InlineData("Report.docx|Report2.docx", "Report")]
    [InlineData("holiday (1).jpg|holiday (2).jpg", "holiday")]
    [InlineData("a.txt|b.txt", "New folder")]
    [InlineData("ab1.txt|ab2.txt", "New folder")]
    [InlineData("song.mp3", "song")]
    [InlineData("Tax 2025.pdf|tax 2025 receipts.pdf", "Tax 2025")]
    public void Suggests_from_the_shared_start(string names, string expected) =>
        Assert.Equal(expected, FolderNamer.Suggest(Files(names.Split('|'))));

    [Fact]
    public void Folders_keep_their_dots_and_no_items_gives_the_fallback()
    {
        Assert.Equal("Project.v2", FolderNamer.Suggest(new[] { new Item(@"C:\x\Project.v2", true) }));
        Assert.Equal("New folder", FolderNamer.Suggest(Array.Empty<Item>()));
    }

    [Fact]
    public void Extension_is_removed_but_not_from_dot_files()
    {
        Assert.Equal("archive.tar", FolderNamer.Stem("archive.tar.gz"));
        Assert.Equal(".env", FolderNamer.Stem(".env"));
    }

    [Fact]
    public void Keeps_the_first_names_letters()
    {
        Assert.Equal("Photos", FolderNamer.Suggest(Files("Photos 1.jpg", "PHOTOS 2.jpg")));
    }

    [Fact]
    public void Makes_names_valid()
    {
        Assert.Equal("CON folder", FolderNamer.MakeValid("CON"));
        Assert.Equal("ab", FolderNamer.MakeValid("a:b."));
    }

    [Theory]
    [InlineData("", "Type a name")]
    [InlineData("a/b", "cannot contain")]
    [InlineData("name.", "end with a dot")]
    [InlineData("nul", "keeps for itself")]
    public void Explains_bad_typed_names(string name, string part) => Assert.Contains(part, FolderNamer.Problem(name));

    [Fact]
    public void A_good_typed_name_has_no_problem() => Assert.Null(FolderNamer.Problem("Holiday 2026"));

    [Fact]
    public void Unique_adds_a_number()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Photos", "photos (2)" };
        Assert.Equal("Photos (3)", FolderNamer.Unique("Photos", taken.Contains));
        Assert.Equal("Music", FolderNamer.Unique("Music", taken.Contains));
    }
}

public class PlanTests
{
    [Fact]
    public void Moves_everything_into_the_new_folder()
    {
        var items = new[] { new Item(@"C:\Pics\a.jpg", false), new Item(@"C:\Pics\Trip", true) };
        var plan = MovePlan.Build(items, @"C:\Pics\Holiday", _ => false);
        Assert.Empty(plan.Skips);
        Assert.Equal(new[] { @"C:\Pics\Holiday\a.jpg", @"C:\Pics\Holiday\Trip" }, plan.Moves.Select(m => m.To));
    }

    [Fact]
    public void Never_overwrites_and_says_why()
    {
        var items = new[] { new Item(@"C:\Pics\a.jpg", false), new Item(@"C:\Pics\b.jpg", false) };
        var plan = MovePlan.Build(items, @"C:\Pics\Holiday", n => n == "a.jpg");
        Assert.Single(plan.Moves);
        Assert.Equal(@"C:\Pics\a.jpg", plan.Skips[0].Path);
        Assert.Contains("already", plan.Skips[0].Reason);
    }

    [Fact]
    public void Two_items_with_the_same_name_from_different_places_do_not_collide()
    {
        var items = new[] { new Item(@"C:\One\a.jpg", false), new Item(@"C:\Two\A.JPG", false) };
        var plan = MovePlan.Build(items, @"C:\One\New", _ => false);
        Assert.Single(plan.Moves);
        Assert.Single(plan.Skips);
    }

    [Fact]
    public void Skips_the_target_itself_and_folders_containing_it_and_duplicates()
    {
        var items = new[]
        {
            new Item(@"C:\Pics\Holiday", true),
            new Item(@"C:\Pics", true),
            new Item(@"C:\Pics\Holidays", true), // not a parent, only a similar name
            new Item(@"C:\Pics\Holidays\", true), // the same again
        };
        var plan = MovePlan.Build(items, @"C:\Pics\Holiday", _ => false);
        Assert.Equal(2, plan.Skips.Count);
        Assert.Single(plan.Moves);
        Assert.Equal(@"C:\Pics\Holidays", plan.Moves[0].From);
    }

    [Fact]
    public void Undo_reverses_the_moves_last_first()
    {
        var done = new[] { new Move(@"C:\P\a", @"C:\P\N\a", false), new Move(@"C:\P\b", @"C:\P\N\b", true) };
        var undo = MovePlan.Undo(done);
        Assert.Equal(new Move(@"C:\P\N\b", @"C:\P\b", true), undo[0]);
        Assert.Equal(new Move(@"C:\P\N\a", @"C:\P\a", false), undo[1]);
    }

    [Theory]
    [InlineData(@"C:\Pics\a.jpg", @"C:\Pics")]
    [InlineData(@"C:\a.jpg", @"C:\")]
    [InlineData(@"\\nas\share\x\y", @"\\nas\share\x")]
    public void Parent_of(string path, string parent) => Assert.Equal(parent, MovePlan.ParentOf(path));
}

public class GatheredAndMenuTests
{
    [Fact]
    public void Gathers_each_path_once_in_order()
    {
        var g = new Gathered();
        Assert.True(g.Add("\"C:\\a.txt\""));
        Assert.True(g.Add(@"C:\b"));
        Assert.False(g.Add(@"c:\A.TXT"));
        Assert.False(g.Add(@"C:\b\"));
        Assert.False(g.Add(" "));
        Assert.Equal(new[] { @"C:\a.txt", @"C:\b" }, g.Snapshot());
    }

    [Fact]
    public void Gathers_safely_from_many_threads()
    {
        var g = new Gathered();
        Parallel.For(0, 500, i => g.Add($@"C:\f{i % 250}.txt"));
        Assert.Equal(250, g.Count);
    }

    [Fact]
    public void Parses_arguments()
    {
        Assert.Equal(Mode.Install, CommandLine.Parse(new[] { "--install" }).Mode);
        Assert.Equal(Mode.Uninstall, CommandLine.Parse(new[] { "--UNINSTALL" }).Mode);
        Assert.Equal(Mode.Help, CommandLine.Parse(Array.Empty<string>()).Mode);
        var run = CommandLine.Parse(new[] { "\"C:\\a b.txt\"", @"C:\c" });
        Assert.Equal(Mode.Run, run.Mode);
        Assert.Equal(new[] { @"C:\a b.txt", @"C:\c" }, run.Paths);
    }

    [Fact]
    public void Menu_uses_player_model_and_only_the_users_classes()
    {
        var keys = ShellMenu.Keys(@"C:\T\folder-from-selection.exe");
        Assert.All(keys, k => Assert.StartsWith(@"Software\Classes\", k.Path));
        Assert.Equal(2, keys.Count(k => k.Values.TryGetValue("MultiSelectModel", out var v) && v == "Player"));
        Assert.Contains(keys, k => k.Path == @"Software\Classes\*\shell\FolderFromSelection\command" && k.Values[""] == "\"C:\\T\\folder-from-selection.exe\" \"%1\"");
    }
}
