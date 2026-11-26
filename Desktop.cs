using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Interop;

namespace Peely;

internal sealed class Desktop : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] internal struct Pt { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public uint Type, Size; public nint Device, Param; }
    [DllImport("user32")] static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
    [DllImport("user32")] static extern uint GetRawInputData(nint input, uint cmd, nint data, ref uint size, uint header);
    [DllImport("user32")] internal static extern bool GetCursorPos(out Pt point);
    [DllImport("user32")] static extern nint WindowFromPoint(Pt p);
    [DllImport("user32")] static extern nint GetAncestor(nint hwnd, uint flag);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint hwnd, StringBuilder name, int count);
    [DllImport("user32")] static extern uint GetDoubleClickTime();
    [DllImport("user32")] static extern int GetSystemMetrics(int index);
    [DllImport("user32")] internal static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern nint GetShellWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32")] internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] internal static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] internal static extern bool GetWindowRect(nint hwnd, out RectI rect);
    [StructLayout(LayoutKind.Sequential)] internal struct RectI { public int Left, Top, Right, Bottom; }
    [DllImport("user32")] static extern nint MonitorFromPoint(Pt point, uint flags);
    [DllImport("shcore")] static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    internal static DpiScale ScaleAt(Point point)
    {
        var monitor = MonitorFromPoint(new Pt { X = (int)point.X, Y = (int)point.Y }, 2);
        return GetDpiForMonitor(monitor, 0, out var x, out var y) == 0 ? new DpiScale(x / 96d, y / 96d) : new DpiScale(1, 1);
    }
    readonly HwndSource source;
    readonly Action<Pt> create;
    readonly Action<nint> pointerDown;
    readonly Action<bool> desktopChanged;
    readonly DispatcherTimer timer;
    bool? onDesktop;
    long last;
    Pt first;
    bool waitingForRelease;
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [DllImport("user32")] static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("user32")] static extern nint SetFocus(nint hwnd);
    internal static void FocusFromDesktop(nint handle)
    {
        var foreground = GetForegroundWindow();
        if (foreground != handle && !IsShell(foreground)) return;
        var current = GetCurrentThreadId();
        var thread = GetWindowThreadProcessId(foreground, out _);
        bool attached = thread != current && AttachThreadInput(current, thread, true);
        try
        {
            if (GetForegroundWindow() == handle || SetForegroundWindow(handle)) SetFocus(handle);
        }
        finally { if (attached) AttachThreadInput(current, thread, false); }
    }
    public Desktop(Action<Pt> create, Action<bool> desktopChanged, Action<nint> pointerDown)
    {
        this.create = create;
        this.pointerDown = pointerDown;
        this.desktopChanged = desktopChanged;
        source = new HwndSource(new HwndSourceParameters("Peely input") { Width = 0, Height = 0, WindowStyle = 0 });
        source.AddHook(Message);
        if (!RegisterRawInputDevices(new[] { new Device { Page = 1, Usage = 2, Flags = 0x100, Target = source.Handle } }, 1, (uint)Marshal.SizeOf<Device>()))
            throw new InvalidOperationException("Could not register desktop mouse input.");
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) =>
        {
            var foreground = GetForegroundWindow();
            GetWindowThreadProcessId(foreground, out var pid);
            if (pid == Environment.ProcessId) { onDesktop = null; return; }
            var now = IsShell(foreground);
            if (now != onDesktop) { desktopChanged(now); onDesktop = now; }
        };
        timer.Start();
    }
    static bool IsShell(nint hwnd)
    {
        if (hwnd == 0) return false;
        var root = GetAncestor(hwnd, 2);
        var name = new StringBuilder(64);
        GetClassName(root, name, 64);
        GetWindowThreadProcessId(root, out var pid);
        GetWindowThreadProcessId(GetShellWindow(), out var shellPid);
        return pid == shellPid && name.ToString() is "WorkerW" or "Progman";
    }
    internal static bool Blank(Pt p)
    {
        if (!IsShell(WindowFromPoint(p))) return false;
        try
        {
            var e = AutomationElement.FromPoint(new Point(p.X, p.Y));
            return e.Current.ControlType == ControlType.List || e.Current.ClassName is "SHELLDLL_DefView" or "Progman" or "WorkerW";
        }
        catch (ElementNotAvailableException) { return false; }
        catch (COMException) { return false; }
    }
    nint Message(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        if (msg != 0xff) return 0;
        uint size = 0, header = (uint)Marshal.SizeOf<Header>();
        GetRawInputData(l, 0x10000003, 0, ref size, header);
        if (size < header + 8 || size > 4096) return 0;
        var data = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(l, 0x10000003, data, ref size, header) != size || Marshal.ReadInt32(data) != 0) return 0;
            GetCursorPos(out var p);
            int buttons = Marshal.ReadInt16(data, (int)header + 4);
            if ((buttons & 0x155) != 0)
            {
                var hit = WindowFromPoint(p);
                var root = GetAncestor(hit, 2);
                var name = new StringBuilder(96);
                GetClassName(root, name, name.Capacity);
                if (!name.ToString().Contains("IME", StringComparison.OrdinalIgnoreCase) && name.ToString() != "Microsoft.UI.Content.PopupWindowSiteBridge")
                    source.Dispatcher.BeginInvoke(() => pointerDown(root), DispatcherPriority.Input);
            }
            if (waitingForRelease && (buttons & 2) != 0)
            {
                waitingForRelease = false;
                if (Blank(p) && Math.Abs(first.X - p.X) <= GetSystemMetrics(36) / 2 && Math.Abs(first.Y - p.Y) <= GetSystemMetrics(37) / 2)
                    source.Dispatcher.BeginInvoke(() => { if (IsShell(GetForegroundWindow()) && Blank(p)) create(p); }, DispatcherPriority.Input);
            }
            if ((buttons & 1) == 0) return 0;
            waitingForRelease = false;
            var now = Environment.TickCount64;
            if (!IsShell(WindowFromPoint(p))) { last = 0; return 0; }
            if (last != 0 && now - last <= GetDoubleClickTime() &&
                Math.Abs(first.X - p.X) <= GetSystemMetrics(36) / 2 && Math.Abs(first.Y - p.Y) <= GetSystemMetrics(37) / 2 && Blank(p))
            {
                last = 0;
                waitingForRelease = true; first = p;
            }
            else { first = p; last = Blank(p) ? now : 0; }
        }
        finally { Marshal.FreeHGlobal(data); }
        return 0;
    }
    public void Dispose() { timer.Stop(); source.Dispose(); }
}
