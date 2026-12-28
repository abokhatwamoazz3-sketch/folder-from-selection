using System.Diagnostics;
using FolderFromSelection.Core;

namespace FolderFromSelection;

/// <summary>Asks for the folder name, moves the items, then offers Undo for a minute.</summary>
internal sealed class MainForm : Form
{
    private const int UndoSeconds = 60;
    private readonly Gather _gather;
    private readonly Label _intro = new() { AutoSize = true, MaximumSize = new Size(480, 0) };
    private readonly TextBox _name = new() { Width = 460 };
    private readonly Label _problem = new() { AutoSize = true, ForeColor = Color.Firebrick, MaximumSize = new Size(480, 0) };
    private readonly ListBox _items = new() { Width = 460, Height = 140, IntegralHeight = false };
    private readonly Button _create = new() { Text = "Create and move", AutoSize = true };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
    private readonly Button _undo = new() { AutoSize = true, Visible = false };
    private readonly Button _open = new() { Text = "Open folder", AutoSize = true, Visible = false };
    private readonly System.Windows.Forms.Timer _poll = new() { Interval = 200 };
    private readonly System.Windows.Forms.Timer _countdown = new() { Interval = 1000 };
    private bool _nameEdited;
    private int _shown = -1;
    private string _parent = "";
    private string? _newFolder;
    private MoveResult? _result;
    private int _left = UndoSeconds;

    /// <summary>True when the user closed the window while Undo is still possible.</summary>
    public bool UndoStillOpen => _result != null && _left > 0 && _newFolder != null;
    public int SecondsLeft => _left;
    public string? NewFolder => _newFolder;

    public MainForm(Gather gather)
    {
        _gather = gather;
        Text = "New folder with selection";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        TopMost = true;

        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        flow.Controls.Add(_intro);
        flow.Controls.Add(new Label { Text = "Folder name:", AutoSize = true, Margin = new Padding(3, 10, 3, 3) });
        flow.Controls.Add(_name);
        flow.Controls.Add(_problem);
        flow.Controls.Add(_items);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Width = 470 };
        buttons.Controls.AddRange(new Control[] { _cancel, _create, _undo, _open });
        flow.Controls.Add(buttons);
        Controls.Add(flow);
        AcceptButton = _create;
        CancelButton = _cancel;

        _name.TextChanged += (_, _) => { if (_name.Focused) _nameEdited = true; Validate(); };
        _create.Click += (_, _) => Create();
        _undo.Click += (_, _) => DoUndo();
        _open.Click += (_, _) => OpenFolder();
        _poll.Tick += (_, _) => Refresh(false);
        _countdown.Tick += (_, _) => Tick();
        Shown += (_, _) => { _name.Focus(); _name.SelectAll(); Activate(); };
        Refresh(true);
        _poll.Start();
    }

    private List<Item> CurrentItems() =>
        _gather.Paths.Snapshot().Select(p => new Item(p, Directory.Exists(p))).Where(i => i.IsFolder || File.Exists(i.Path)).ToList();

    /// <summary>Picks up items that other copies handed over since the window opened.</summary>
    private void Refresh(bool first)
    {
        if (_result != null) return;
        var count = _gather.Paths.Count;
        if (!first && count == _shown) return;
        _shown = count;
        var items = CurrentItems();
        _parent = items.Count > 0 ? MovePlan.ParentOf(items[0].Path) : "";
        _intro.Text = items.Count == 0
            ? "None of the selected items exist any more."
            : $"Put {items.Count} selected item(s) into a new folder in\n{_parent}";
        _items.BeginUpdate();
        _items.Items.Clear();
        foreach (var i in items) _items.Items.Add((i.IsFolder ? "[folder] " : "") + i.Name);
        _items.EndUpdate();
        if (!_nameEdited)
        {
            var suggestion = FolderNamer.Suggest(items);
            _name.Text = _parent.Length == 0 ? suggestion : FolderNamer.Unique(suggestion, n => Exists(Path.Combine(_parent, n)));
            if (_name.Focused) _name.SelectAll();
        }
        Validate();
    }

    private static bool Exists(string p) => Directory.Exists(p) || File.Exists(p);

    private new void Validate()
    {
        if (_result != null) return;
        var problem = FolderNamer.Problem(_name.Text);
        if (problem == null && _parent.Length > 0 && Exists(Path.Combine(_parent, _name.Text.Trim())))
            problem = "Something with that name is already here. Pick another name.";
        if (_parent.Length == 0) problem = "There is nothing to move.";
        _problem.Text = problem ?? "";
        _create.Enabled = problem == null;
    }

    private void Create()
    {
        Validate();
        if (!_create.Enabled) return;
        _poll.Stop();
        _gather.Close(); // no more items from now on
        var items = CurrentItems();
        var target = Path.Combine(_parent, _name.Text.Trim());
        try { Directory.CreateDirectory(target); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _problem.Text = "Could not create the folder: " + e.Message;
            return;
        }
        _newFolder = target;
        var plan = MovePlan.Build(items, target, n => Exists(Path.Combine(target, n)));
        var run = Mover.Run(plan.Moves);
        _result = new MoveResult(run.Done, plan.Skips.Concat(run.Skipped).ToList());

        _name.Enabled = false;
        _create.Visible = false;
        _cancel.Text = "Close";
        _undo.Visible = _open.Visible = true;
        _undo.Enabled = run.Done.Count > 0;
        _items.Items.Clear();
        foreach (var s in _result.Skipped) _items.Items.Add($"Not moved: {new Item(s.Path, false).Name} ({s.Reason})");
        _intro.Text = $"Moved {run.Done.Count} item(s) into \"{Path.GetFileName(target)}\"." +
                      (_result.Skipped.Count > 0 ? $" {_result.Skipped.Count} were left where they were (see below)." : "");
        _problem.Text = "";
        _items.Visible = _result.Skipped.Count > 0;
        AcceptButton = _cancel;
        UpdateUndoText();
        if (run.Done.Count > 0) _countdown.Start(); else _left = 0;
    }

    private void Tick()
    {
        _left--;
        UpdateUndoText();
        if (_left <= 0) { _countdown.Stop(); _undo.Enabled = false; _undo.Text = "Undo (time is up)"; }
    }

    private void UpdateUndoText() => _undo.Text = $"Undo ({_left} s)";

    public void DoUndo()
    {
        if (_result == null || _newFolder == null || _left <= 0) return;
        _countdown.Stop();
        var back = Mover.Undo(_result.Done, _newFolder);
        _left = 0;
        var msg = back.Skipped.Count == 0
            ? "Everything is back where it was."
            : "These could not be moved back and are still in the new folder:\n" + string.Join("\n", back.Skipped.Select(s => $"{new Item(s.Path, false).Name} ({s.Reason})"));
        if (Visible) { _intro.Text = msg; _undo.Enabled = false; _open.Visible = Directory.Exists(_newFolder); _items.Visible = false; }
        else MessageBox.Show(msg, "New folder with selection");
    }

    public void OpenFolder()
    {
        if (_newFolder != null && Directory.Exists(_newFolder))
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _newFolder + "\"") { UseShellExecute = true });
    }

    /// <summary>The seconds tick on while the window is closed, for the tray Undo.</summary>
    public void KeepCounting(Action<int> tick, Action done)
    {
        _countdown.Tick += (_, _) => { tick(_left); if (_left <= 0) done(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _poll.Dispose(); }
        base.Dispose(disposing);
    }
}
