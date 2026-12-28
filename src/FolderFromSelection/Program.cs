using FolderFromSelection.Core;

namespace FolderFromSelection;

internal static class Program
{
    private const string Title = "New folder with selection";

    [STAThread]
    private static int Main(string[] args)
    {
        var o = CommandLine.Parse(args);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var exe = Environment.ProcessPath ?? Application.ExecutablePath;

        switch (o.Mode)
        {
            case Mode.Install:
                ShellIntegration.Install(exe);
                MessageBox.Show("Select files or folders in Explorer, right-click and pick \"New folder with selection\".\n\n" +
                                "On Windows 11 it is under \"Show more options\" (or Shift+right-click).\n\n" +
                                "Keep folder-from-selection.exe where it is now: the menu runs it from this folder.", Title);
                return 0;
            case Mode.Uninstall:
                ShellIntegration.Uninstall();
                MessageBox.Show("The right-click entry is removed. You can delete the program folder now.", Title);
                return 0;
            case Mode.Help:
                MessageBox.Show(CommandLine.HelpText, Title);
                return 0;
        }

        Gather? gather;
        try { gather = Gather.StartOrHandOver(o.Paths); }
        catch (TimeoutException e) { MessageBox.Show(e.Message, Title); return 1; }
        if (gather == null) return 0; // handed over to the first copy

        using (gather)
        {
            var form = new MainForm(gather);
            form.FormClosed += (_, _) =>
            {
                if (form.UndoStillOpen) KeepUndoInTray(form);
                else Application.ExitThread();
            };
            form.Show();
            Application.Run();
            form.Dispose();
        }
        return 0;
    }

    /// <summary>The window was closed early: Undo stays in a tray icon until the minute is over.</summary>
    private static void KeepUndoInTray(MainForm form)
    {
        var icon = new NotifyIcon { Icon = SystemIcons.Information, Visible = true };
        var undo = new ToolStripMenuItem("Undo");
        var menu = new ContextMenuStrip();
        menu.Items.Add(undo);
        menu.Items.Add("Open folder", null, (_, _) => form.OpenFolder());
        menu.Items.Add("Done (keep it)", null, (_, _) => Finish());
        icon.ContextMenuStrip = menu;
        undo.Click += (_, _) => { form.DoUndo(); Finish(); };
        icon.BalloonTipClicked += (_, _) => { form.DoUndo(); Finish(); };
        SetText(form.SecondsLeft);
        icon.ShowBalloonTip(5000, Title, "Click here, or right-click the tray icon, to undo the move.", ToolTipIcon.Info);
        form.KeepCounting(SetText, Finish);

        void SetText(int left)
        {
            var t = $"Undo the move ({left} s left)";
            icon.Text = t;
            undo.Text = $"Undo ({left} s)";
        }
        void Finish()
        {
            icon.Visible = false;
            icon.Dispose();
            Application.ExitThread();
        }
    }
}
