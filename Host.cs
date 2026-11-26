using Forms = System.Windows.Forms;
using System.Diagnostics;
using System.Threading;

namespace Peely;

internal sealed class Host : Application
{
    readonly Store store;
    public State Data => store.Data;
    Dictionary<string, Theme> themes = Palette.Read(Palette.Starter);
    readonly Dictionary<Guid, Note> windows = new();
    readonly Forms.NotifyIcon tray;
    readonly System.Drawing.Icon trayIcon;
    readonly FileSystemWatcher watcher;
    readonly Desktop desktop;
    readonly DispatcherTimer saving = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly DispatcherTimer reload = new() { Interval = TimeSpan.FromMilliseconds(220) };
    bool quitting;
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, @"Local\Peely.Desktop", out var owner);
        if (!owner) return;
        try { var app = new Host(); app.Run(); }
        catch (Exception e) { MessageBox.Show(e.Message, "Peely"); }
    }
    internal Host(string? dataDirectory = null)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        store = new(dataDirectory ?? UserDataDirectory());
        using(var iconStream=typeof(Host).Assembly.GetManifestResourceStream("Peely.Peely.ico")!)
        using(var icon=new System.Drawing.Icon(iconStream))
            trayIcon=(System.Drawing.Icon)icon.Clone();
        tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "Peely", Visible = true };
        LoadThemes();
        foreach (var p in Data.Notes.ToArray()) ShowNote(p);
        desktop = new Desktop(point =>
        {
            var p = new Paper { X = point.X, Y = point.Y }; Data.Notes.Add(p); ShowNote(p, true).Edit(); Dirty();
        }, visible => { foreach (var n in windows.Values) { if (visible) n.Reveal(); else n.Lower(); } }, target => { foreach (var n in windows.Values.ToArray()) n.OutsideClick(target); });
        saving.Tick += (_, _) => Save();
        reload.Tick += (_, _) => { reload.Stop(); LoadThemes(); };
        watcher = new FileSystemWatcher(store.Root, "themes.toml") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        watcher.Changed += Changed; watcher.Created += Changed; watcher.Renamed += Changed; watcher.EnableRaisingEvents = true;
        SessionEnding += (_, e) => { if (!Save()) e.Cancel = true; };
        Exit += (_, _) => { quitting = true; watcher.Dispose(); desktop.Dispose(); tray.Dispose(); trayIcon.Dispose(); };
    }
    static string UserDataDirectory() => File.Exists(Path.Combine(AppContext.BaseDirectory,"portable.flag"))
        ? Path.Combine(AppContext.BaseDirectory,"Data")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Peely");
    void Changed(object sender, FileSystemEventArgs e) => Dispatcher.BeginInvoke(() => { reload.Stop(); reload.Start(); });
    Note ShowNote(Paper p, bool newPaper = false) { var n = new Note(this, p, newPaper); windows.Add(p.Id, n); n.Show(); return n; }
    void Remove(Note n) { windows.Remove(n.Paper.Id); n.Close(); }
    public void DiscardEmpty(Note n)
    {
        if (quitting || n.Paper.Text != "" || !windows.ContainsKey(n.Paper.Id)) return;
        Data.Notes.Remove(n.Paper); Remove(n); Save();
    }
    public Look Resolve(Paper p)
    {
        if (p.Theme != null && themes.TryGetValue(p.Theme, out var t)) return t.Look;
        return (themes.TryGetValue(Data.Theme, out var global) ? global : themes.Values.First()).Look;
    }
    void Notify(string msg) => tray.ShowBalloonTip(4000, "Peely", msg, Forms.ToolTipIcon.Warning);
    bool Attempt(Action act) { try { act(); return true; } catch (Exception e) { Notify(e.Message); return false; } }
    public void Dirty() { saving.Stop(); saving.Start(); }
    public bool Save() { saving.Stop(); return Attempt(store.Save); }
    void LoadThemes()
    {
        var cache = Path.Combine(store.Root, "themes.last-good.toml");
        if (!Attempt(() =>
        {
            var content = File.ReadAllText(store.Themes);
            var parsed = Palette.Read(content);
            Store.Replace(cache, content);
            themes = parsed;
        }) && File.Exists(cache))
            Attempt(() => themes = Palette.Read(File.ReadAllText(cache)));
        Refresh();
    }
    void Refresh()
    {
        foreach (var n in windows.Values) n.ApplyTheme();
        BuildTray(); Dirty();
    }
    void Open(string path) => Attempt(() => Process.Start(new ProcessStartInfo("notepad.exe") { ArgumentList = { path } }));
    void BuildTray()
    {
        var menu = Menus.Create();
        var palette = Menus.Item("Default theme", glyph: "palette");
        foreach (var t in themes.Values)
        {
            var item = Menus.Item(t.Name, () => { Data.Theme = t.Id; Refresh(); }, t.Id == Data.Theme);
            Menus.Swatch(item, t.Look); palette.DropDownItems.Add(item);
        }
        palette.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
        palette.DropDownItems.Add(Menus.Item("Edit themes\u2026", () => Open(store.Themes)));
        menu.Items.Add(palette);
        var sizes = Menus.Item("Text size", glyph: "type");
        foreach (var size in new[] { "Auto", "Large", "Medium", "Small" })
            sizes.DropDownItems.Add(Menus.Item(size, () => { Data.Size = size; Refresh(); }, size == Data.Size));
        menu.Items.Add(sizes);
        var archive = Menus.Item("Archive", glyph: "archive");
        archive.DropDownItems.Add(Menus.Item("Open archive file\u2026", () => Open(store.Archive)));
        archive.DropDownOpening += (_, _) => PopulateArchive(archive);
        menu.Items.Add(archive);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(Menus.Item("Always on top", () =>
        {
            Data.AlwaysOnTop = !Data.AlwaysOnTop;
            foreach (var n in windows.Values) n.Topmost = Data.AlwaysOnTop;
            Save(); BuildTray();
        }, Data.AlwaysOnTop));
        bool starts = false;
        Attempt(() => starts = Peely.Startup.Enabled);
        menu.Items.Add(Menus.Item("Start with Windows", () => { if (Attempt(() => Peely.Startup.Set(!starts))) BuildTray(); }, starts));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(Menus.Item("Quit Peely", () => { if (Save()) { quitting = true; Shutdown(); } }, glyph: "log-out"));
        var old = tray.ContextMenuStrip; tray.ContextMenuStrip = menu;
        if (old != null) Dispatcher.BeginInvoke(old.Dispose);
    }
    void PopulateArchive(Forms.ToolStripMenuItem archive)
    {
        foreach (var old in archive.DropDownItems.Cast<Forms.ToolStripItem>().ToArray())
        {
            archive.DropDownItems.Remove(old);
            old.Dispose();
        }
        Attempt(() =>
        {
            foreach (var t in store.Recent(10))
            {
                var title = t.Paper.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
                if (string.IsNullOrWhiteSpace(title)) title = "Untitled note";
                if (title.Length > 45) title = title[..44] + "\u2026";
                var item = Menus.Item(title, () => Attempt(() => { store.Restore(t); ShowNote(t.Paper); }));
                item.ToolTipText = "Restore to desktop";
                archive.DropDownItems.Add(item);
            }
        });
        bool hasEntries = archive.DropDownItems.Count > 0;
        if (!hasEntries) { var empty = Menus.Item("No archived notes"); empty.Enabled = false; archive.DropDownItems.Add(empty); }
        archive.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
        archive.DropDownItems.Add(Menus.Item("Open archive file\u2026", () => Open(store.Archive)));
        archive.DropDownItems.Add(new Forms.ToolStripSeparator());
        var clear = Menus.Item("Delete All", () =>
        {
            if (MessageBox.Show("Permanently clear the entire archive? Your desktop notes will stay in place.",
                "Delete all archived notes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
                Attempt(store.ClearArchive);
        });
        clear.ForeColor = System.Drawing.Color.FromArgb(255, 139, 135);
        clear.Enabled = hasEntries;
        archive.DropDownItems.Add(clear);
    }
    public void ShowThemes(Note n)
    {
        var menu = Menus.NoteMenu(themes.Values, n.Paper.Theme, Resolve(new Paper()),
            id => { n.Paper.Theme = id; n.ApplyTheme(); Save(); },
            () => { if (n.PrepareToArchive()) Tear(n); });
        menu.Closed += (_, _) => Dispatcher.BeginInvoke(menu.Dispose);
        menu.Show(Forms.Cursor.Position);
    }
    public bool Tear(Note n)
    {
        return Attempt(() => { store.Tear(n.Paper); Remove(n); });
    }
}
