using FolderFromSelection.Core;
using Microsoft.Win32;

namespace FolderFromSelection;

internal static class ShellIntegration
{
    public static void Install(string exe)
    {
        foreach (var k in ShellMenu.Keys(exe))
        {
            using var key = Registry.CurrentUser.CreateSubKey(k.Path);
            foreach (var v in k.Values) key.SetValue(v.Key, v.Value);
        }
    }

    public static void Uninstall()
    {
        foreach (var r in ShellMenu.RootKeys()) Registry.CurrentUser.DeleteSubKeyTree(r, throwOnMissingSubKey: false);
    }
}
