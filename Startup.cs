using Microsoft.Win32;
namespace Peely;

internal static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Command => "\"" + (Environment.ProcessPath ?? throw new InvalidOperationException("Executable path unavailable.")) + "\"";
    internal static bool Enabled
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(RunKey); return string.Equals(key?.GetValue("Peely") as string, Command, StringComparison.OrdinalIgnoreCase); }
    }
    internal static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue("Peely", Command);
        else key.DeleteValue("Peely", false);
    }
}
