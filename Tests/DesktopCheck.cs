using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Forms;
using Peely;

internal static class DesktopCheck
{
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern void mouse_event(uint flags, int dx, int dy, uint data, nuint info);
    [DllImport("user32")] static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    internal static void Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "Peely-gesture-" + Guid.NewGuid());
        var app = new Host(root);
        Desktop.GetCursorPos(out var previous);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        Desktop.Pt target = default;
        int step = 0;
        void Finish(string status, int code)
        {
            Console.WriteLine(status); SetCursorPos(previous.X, previous.Y);
            Environment.ExitCode = code; timer.Stop(); app.Shutdown();
        }
        timer.Tick += (_, _) =>
        {
            switch (step++)
            {
                case 0:
                    foreach (var screen in Screen.AllScreens)
                    {
                        var a = screen.WorkingArea;
                        for (int y = a.Top + 50; y < a.Bottom - 220; y += 60)
                            for (int x = a.Left + 50; x < a.Right - 240; x += 60)
                            {
                                target = new Desktop.Pt { X = x, Y = y };
                                if (Desktop.Blank(target)) { SetCursorPos(x, y); return; }
                            }
                    }
                    Finish("SKIP no unobstructed desktop space", 2);
                    break;
                case 1:
                case 2:
                    Desktop.GetCursorPos(out var point);
                    if (point.X != target.X || point.Y != target.Y || !Desktop.Blank(point))
                    { Finish("SKIP desktop changed", 2); return; }
                    mouse_event(2, 0, 0, 0, 0); mouse_event(4, 0, 0, 0, 0);
                    break;
                case 3:
                    var note = app.Windows.OfType<Note>().SingleOrDefault();
                    if (note == null || Desktop.GetForegroundWindow() != new WindowInteropHelper(note).Handle)
                    { Finish("FAIL double-click or foreground focus", 1); return; }
                    keybd_event(0x31, 0, 0, 0); keybd_event(0x31, 0, 2, 0);
                    break;
                case 4:
                    Finish(app.Data.Notes.Single().Text == "1" ? "PASS desktop double-click and first key" : "FAIL first key",
                        app.Data.Notes.Single().Text == "1" ? 0 : 1); break;
            }
        };
        timer.Start(); app.Run();
        foreach (var file in Directory.GetFiles(root)) File.Delete(file);
        Directory.Delete(root);
    }
}
