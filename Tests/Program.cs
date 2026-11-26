using System;
using System.IO;
using System.Linq;
using System.Windows;
using Peely;

class Checks
{
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
    static void WindowCheck()
    {
        var root = Path.Combine(Path.GetTempPath(), "Peely-window-" + Guid.NewGuid());
        var store = new Store(root);
        var paper = new Paper { Text = "\u8cb7\u725b\u5976", X = 80, Y = 80 };
        store.Data.Notes.Add(paper);
        store.Save();
        var app = new Host(root);
        int phase = 0;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        timer.Tick += (_, _) =>
        {
            if (phase++ == 0)
            {
                var window = app.Windows.OfType<Note>().Single();
                Check(window.IsLoaded && window.Width == 240, "native WPF note restored");
                window.Edit();
                var editor = ((System.Windows.Controls.Grid)window.Content).Children.OfType<System.Windows.Controls.TextBox>().Single();
                editor.AppendText("\u548c\u9eb5\u5305");

                File.WriteAllText(store.Themes, Palette.Starter.Replace("width = 240", "width = 300"));
                return;
            }
            var n = app.Windows.OfType<Note>().Single();
            Check(paper.Id == n.Paper.Id && n.Paper.Text == "\u8cb7\u725b\u5976\u548c\u9eb5\u5305", "edit through the live text control");
            Check(n.Width == 300, "TOML save resizes open note");
            Check(n.Paper.X == paper.X && n.Paper.Y == paper.Y, "theme reload keeps paper coordinates");
            app.Tear(n);
            Check(!app.Windows.OfType<Note>().Any(), "tear removes live note");
            Check(!app.Windows.OfType<Window>().Any(), "no floating archive button");
            Check(store.Recent(10).Single().Paper.Text == "\u8cb7\u725b\u5976\u548c\u9eb5\u5305", "archived note is listed");
            timer.Stop(); app.Shutdown();
        };
        timer.Start(); app.Run();
        foreach (var file in Directory.GetFiles(root)) File.Delete(file);
        Directory.Delete(root);
    }
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--desktop")) { DesktopCheck.Run(); return; }
        if (args.Contains("--window")) { WindowCheck(); return; }
        _ = new Application();
        var area = new Rect(-640, -200, 1920, 1080);
        var start = new Point(14, 24);
        var paperSize = new Size(240, 220);
        foreach (var direction in new[] { new Vector(-1, 0), new Vector(1, 0), new Vector(0, -1), new Vector(0, 1), new Vector(2, -1) })
        {
            var slide = PeelMotion.ExitVector(start, paperSize, area, direction);
            Check(Math.Abs(Vector.CrossProduct(slide, direction)) < .001 && Vector.Multiply(slide, direction) > 0 &&
                !area.IntersectsWith(new Rect(start + slide, paperSize)), "slide follows release direction entirely past screen edge");
        }
        using (var row = Menus.Item("Parchment"))
        using (var idle = new System.Drawing.Bitmap(208, 34))
        using (var selected = new System.Drawing.Bitmap(208, 34))
        {
            row.AutoSize = false; row.Size = idle.Size;
            Menus.Swatch(row, new Look("#F1E8CF", "#443D30", "Segoe UI", 240, 220, 16));
            using (var g = System.Drawing.Graphics.FromImage(idle)) row.DrawRow(g);
            row.Checked = true;
            using (var g = System.Drawing.Graphics.FromImage(selected)) row.DrawRow(g);
            int changed = 0;
            for (int x = 0; x < idle.Width; x++) for (int y = 0; y < idle.Height; y++)
            {
                if (idle.GetPixel(x, y) == selected.GetPixel(x, y)) continue;
                if (x >= 34) throw new Exception("Selection moved the label or swatch");
                var pixel = selected.GetPixel(x, y);
                if (pixel.B > pixel.R + 10) throw new Exception("Blue selection background");
                changed++;
            }
            Check(changed > 8 && changed < 100, "flat checkmark, unchanged label and swatch alignment");
        }
        var secondMonitor = new Rect(-1920, 0, 1920, 1080);
        Check(Note.Placement(new Point(-900, 500), new Size(360, 330), secondMonitor, true) == new Point(-1080, 335), "new note centered on a scaled secondary monitor");
        Check(Note.Placement(new Point(-1919, 1), new Size(360, 330), secondMonitor, true) == new Point(-1920, 0), "edge placement keeps new paper visible");
        Check(Note.Placement(new Point(-900, 500), new Size(360, 330), secondMonitor, false) == new Point(-900, 500), "restored note keeps its own anchor");
        var samples = Palette.Read(Palette.Starter);
        bool archivedFromMenu = false;
        using (var noteMenu = Menus.NoteMenu(samples.Values, "ember", samples["butter"].Look, _ => { }, () => archivedFromMenu = true))
        {
            Menus.SizeToItems(noteMenu); noteMenu.PerformLayout();
            var command = noteMenu.Items[^1] as Menus.Row;
            var first = noteMenu.Items[0].Bounds;
            Check(first.Left == 0 && first.Right == noteMenu.Width && first.Top == noteMenu.Height - command!.Bounds.Bottom && first.Top >= 5, "full-width targets and equal vertical menu padding");
            Check(command?.Text == "Archive" && noteMenu.Items[^2] is System.Windows.Forms.ToolStripSeparator, "archive is in the note menu's last section");
            command!.PerformClick(); Check(archivedFromMenu, "note archive action invoked");
            {
                using var bitmap = new System.Drawing.Bitmap(noteMenu.Width, noteMenu.Height);
                command.Select();
                noteMenu.DrawToBitmap(bitmap, new System.Drawing.Rectangle(System.Drawing.Point.Empty, noteMenu.Size));
                int y = command.Bounds.Top + command.Height / 2;
                var hover = System.Drawing.Color.FromArgb(49, 49, 53).ToArgb();
                var span = Enumerable.Range(0, bitmap.Width).Where(x => bitmap.GetPixel(x, y).ToArgb() == hover).ToArray();
                Check(span.Length > 0 && Math.Abs(span.First() - (bitmap.Width - 1 - span.Last())) <= 1 && span.First() >= 5, "hover fill has symmetric breathing room");
                if (args.Contains("--menu-preview")) bitmap.Save(Path.Combine("dist", "note-menu.png"));
            }
        }
        using (var trayMenu = Menus.Create())
        {
            var theme = Menus.Item("Default theme", glyph: "palette");
            trayMenu.Items.Add(theme);
            foreach (var style in Palette.Read(Palette.Starter).Values)
            {
                var choice = Menus.Item(style.Name, selected: style.Id == "butter");
                Menus.Swatch(choice, style.Look); theme.DropDownItems.Add(choice);
            }
            theme.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
            theme.DropDownItems.Add(Menus.Item("Edit themes\u2026"));
            foreach (var (name, icon) in new[] { ("Text size", "type"), ("Archive", "archive") })
            {
                var row = Menus.Item(name, glyph: icon); row.DropDownItems.Add(Menus.Item("Auto")); trayMenu.Items.Add(row);
            }
            trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            trayMenu.Items.Add(Menus.Item("Always on top"));
            trayMenu.Items.Add(Menus.Item("Start with Windows"));
            trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            trayMenu.Items.Add(Menus.Item("Quit Peely", glyph: "log-out"));
            foreach (var menu in new System.Windows.Forms.ToolStripDropDown[] { trayMenu, theme.DropDown })
            {
                Menus.SizeToItems(menu);
                menu.PerformLayout();
                foreach (var row in menu.Items.OfType<Menus.Row>())
                    Check(row.Width >= row.GetPreferredSize(System.Drawing.Size.Empty).Width && row.Width == menu.DisplayRectangle.Width,
                        $"popup layout fits entire row: {row.Text}");
                using var render = new System.Drawing.Bitmap(menu.Width, menu.Height);
                menu.DrawToBitmap(render, new System.Drawing.Rectangle(System.Drawing.Point.Empty, menu.Size));
                if (args.Contains("--menu-preview"))
                    render.Save(Path.Combine("dist", menu == trayMenu ? "tray-menu.png" : "theme-menu.png"));
            }
        }
        Check(PeelMotion.Fraction(0, -95, 220) < 1 && PeelMotion.Fraction(0, -220, 220) == 1, "partial and full peel thresholds");
        var testSheet = new System.Windows.Controls.Border { Width = 240, Height = 220, Background = System.Windows.Media.Brushes.Wheat };
        testSheet.Measure(new Size(240, 220)); testSheet.Arrange(new Rect(0, 0, 240, 220));
        Point position = default;
        var peel = new PeelMotion(testSheet, new Point(100, 100), new Point(110, 310), true, p => position = p, _ => { });
        var scene = (System.Windows.Media.Media3D.Model3DGroup)((System.Windows.Media.Media3D.ModelVisual3D)peel.View.Children[0]).Content;
        var mesh = (System.Windows.Media.Media3D.MeshGeometry3D)((System.Windows.Media.Media3D.GeometryModel3D)scene.Children.Last()).Geometry;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(testSheet);
        foreach (var point in new[] { new Point(125, 245), new Point(112, 108), new Point(110, 95) })
        {
            peel.Drag(point);
            foreach (var i in Enumerable.Range(0, mesh.Positions.Count).Where(i => mesh.TextureCoordinates[i].Y == 0))
            {
                var vertex = mesh.Positions[i];
                var world = position + new Vector(vertex.X * dpi.DpiScaleX, -vertex.Y * dpi.DpiScaleY);
                var expected = new Point(100 + mesh.TextureCoordinates[i].X * 240 * dpi.DpiScaleX, 100);
                if ((world - expected).Length > .001 || vertex.Z != 0) throw new Exception("Top edge shifted while attached");
            }
            Check(true, "entire adhesive edge stays fixed during peel");
        }
        peel.Drag(new Point(110, 85));
        var detached = position;
        peel.Drag(new Point(260, 185));
        Check(Math.Abs(position.X - detached.X - 150) < .01 && Math.Abs(position.Y - detached.Y - 100) < .01, "fully lifted sheet remains attached to the pointer");
        peel.Stop();
        foreach (bool fullyLifted in new[] { false, true })
        {
            bool? archived = null;
            var frame = new System.Windows.Threading.DispatcherFrame();
            var gesture = new PeelMotion(testSheet, new Point(100, 100), new Point(110, 310), true, p => position = p,
                result => { archived = result; frame.Continue = false; });
            gesture.Drag(new Point(110, fullyLifted ? 85 : 220));
            gesture.Release(false);
            var watchdog = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            watchdog.Tick += (_, _) => frame.Continue = false;
            watchdog.Start();
            if (archived == null) System.Windows.Threading.Dispatcher.PushFrame(frame);
            watchdog.Stop(); gesture.Stop();
            Check(archived == fullyLifted, fullyLifted ? "flight completes and requests archive" : "partial release returns and keeps note");
            if (!fullyLifted && SystemParameters.ClientAreaAnimation) Check((position - new Point(100, 100)).Length < .1, "return ends at original position");
        }
        var root = Path.Combine(Path.GetTempPath(), "Peely-test-" + Guid.NewGuid());
        var store = new Store(root);
        var themes = Palette.Read(Palette.Starter + "\n[themes.wide]\npaper_size={width=400}\nname='Wide'\n");
        var b = themes["butter"].Look;
        var userFile = Palette.LightStarter + "\n\n[themes.ember]\nname='My custom orange'\n";
        var upgraded = Palette.AddMissingDarkThemes(userFile);
        Check(upgraded.StartsWith(userFile.TrimEnd(), StringComparison.Ordinal) && Palette.Read(upgraded)["ember"].Name == "My custom orange" &&
            Palette.AddMissingDarkThemes(upgraded) == upgraded, "dark palette upgrade preserves custom themes and is idempotent");
        Check(themes["wide"].Look == b with { Width = 400 }, "partial size inheritance");
        Check(themes["mist"].Look.Font == b.Font, "font inheritance");
        foreach (var bad in new[] { Palette.Starter.Replace("padding = 16", "padding = 200"), Palette.Starter.Replace("#443D30", "broken"), "this is invalid" })
        {
            bool rejected = false;
            try { Palette.Read(bad); } catch { rejected = true; }
            Check(rejected, "invalid theme rejected");
        }
        foreach (var theme in themes.Values)
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.Look.Paper);
            var surface = new PaperSurface { Width = 120, Height = 100, Paper = color, Band = color, Ink = System.Windows.Media.Colors.Black, BandHeight = 20 };
            surface.Measure(new Size(120, 100)); surface.Arrange(new Rect(0, 0, 120, 100));
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(120, 100, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(surface);
            byte[] pixels = new byte[8];
            bitmap.CopyPixels(new Int32Rect(0, 50, 2, 1), pixels, 8, 0);
            Check(pixels[2] < color.R && pixels[1] < color.G && pixels[0] < color.B && pixels[6] == color.R && pixels[5] == color.G && pixels[4] == color.B,
                $"one-pixel darker paper edge: {theme.Name}");
        }
        using(var cursorData=typeof(Note).Assembly.GetManifestResourceStream("Peely.Assets.LightIBeam.cur"))
        using(var cursor=new System.Windows.Input.Cursor(cursorData!,true))
            Check(cursor!=null,"dark-theme I-beam resource loads without changing the desktop cursor");
        var graphite = System.Windows.Media.Color.FromRgb(52, 54, 56);
        Check(Note.CaretFor(graphite) == System.Windows.Media.Brushes.White && Note.CaretFor(System.Windows.Media.Colors.Ivory) == System.Windows.Media.Brushes.Black, "contrasting light and dark carets");
        var curled = new PaperSurface { Width = 160, Height = 140, Paper = graphite, Band = graphite, Lift = 38 };
        var sheetSize = new Size(160, 140);
        curled.Measure(sheetSize); curled.Arrange(new Rect(sheetSize));
        var flat = curled.CreateFlatSheet(new System.Windows.Controls.TextBlock { Text = "Note" }, sheetSize, new DpiScale(1, 1));
        var texture = new System.Windows.Media.Imaging.RenderTargetBitmap(160, 140, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        texture.Render(flat);
        foreach (int x in new[] { 8, 151 })
        {
            byte[] rgba = new byte[4];
            texture.CopyPixels(new Int32Rect(x, 129, 1, 1), rgba, 4, 0);
            Check(rgba[2] == graphite.R && rgba[1] == graphite.G && rgba[0] == graphite.B && rgba[3] == 255, "peel starts from flat opaque paper at both lower corners");
        }
        var box = Note.Box();
        double? Fit(string s, Look look) => Note.MeasureFit(box, s, look, "Auto", false);
        Check(Fit("\u5e36\u5098", b) == 26, "short note uses largest size");
        var lines = string.Join("\n", Enumerable.Repeat("\u6f22\u5b57", 7));
        Check(Fit(lines, b) is >= 14 and < 26, "auto font shrinks");
        Check(Fit(new string('\n', 100), b) == null, "newlines exceed capacity");
        Check(Fit(lines, b with { Height = 80 }) == null && Fit(lines, b) != null, "previous appearance still fits");
        var note = new Paper { Text = "\u7b2c\u4e00\u884c\r\n\u7b2c\u4e8c\u884c", Theme = "mist", X = 18, Y = 92 };
        store.Data.Notes.Add(note); store.Save();
        var t = store.Tear(note);
        Check(store.Data.Notes.Count == 0 && File.ReadAllText(store.Archive).Contains(note.Text), "archive preserves lines");
        store.Data.Pending = t; store.Save();
        store = new Store(root);
        Check(File.ReadAllText(store.Archive).Split(t.Entry).Length == 2, "interrupted archive recovery is idempotent");
        var recent = store.Recent(10).Single();
        Check(recent.Paper.Id == note.Id && recent.Paper.Text == note.Text, "recent archive preserves identity and content");
        store.Restore(recent);
        store = new Store(root);
        Check(store.Data.Notes.Single().Id == note.Id && store.Data.Notes[0].Theme == "mist" && !File.ReadAllText(store.Archive).Contains(t.Entry), "undo persisted");
        using (var locked = new FileStream(store.Archive, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            bool failed = false;
            try { store.Tear(note); } catch (IOException) { failed = true; }
            Check(failed && store.Data.Notes.Count == 1, "failed archive retains paper");
        }
        for (int i = 0; i < 12; i++) store.Tear(new Paper { Text = "Archive " + i });
        store.ClearArchive();
        var reopened = new Store(root);
        Check(!reopened.Recent(20).Any() && reopened.Data.Notes.Single().Id == note.Id && File.ReadAllText(reopened.Archive) == "# Peely archive\n", "clearing the entire archive preserves active notes across restart");
        foreach (var file in Directory.GetFiles(root)) File.Delete(file);
        Directory.Delete(root);
    }
}
