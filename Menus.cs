using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace Peely;

internal static class Menus
{
    static readonly System.Drawing.Font Typeface = new("Segoe UI", 9.5f);
    static readonly System.Drawing.Color Surface = System.Drawing.Color.FromArgb(29, 29, 32);
    static readonly System.Drawing.Color TextColor = System.Drawing.Color.FromArgb(241, 241, 242);
    sealed class Popup : Forms.ContextMenuStrip
    {
        public override System.Drawing.Rectangle DisplayRectangle
        {
            get
            {
                int inset = Inset(DeviceDpi);
                return new System.Drawing.Rectangle(0, inset, ClientSize.Width, Math.Max(0, ClientSize.Height - 2 * inset));
            }
        }
    }
    static int Inset(int dpi) => (int)Math.Round(6 * dpi / 96d);
    public static Forms.ContextMenuStrip Create()
    {
        var menu = new Popup { ShowImageMargin = false, ShowCheckMargin = false, Renderer = new Renderer() };
        Style(menu);
        return menu;
    }
    internal static Forms.ContextMenuStrip NoteMenu(IEnumerable<Theme> themes, string? selected, Look defaultLook, Action<string?> select, Action archive)
    {
        var menu = Create();
        void Choice(string name, string? id, Look look)
        {
            var row = Item(name, () => select(id), selected == id);
            Swatch(row, look); menu.Items.Add(row);
        }
        Choice("Use default theme", null, defaultLook);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        foreach (var t in themes) Choice(t.Name, t.Id, t.Look);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(Item("Archive", archive, glyph: "archive"));
        return menu;
    }
    public static Row Item(string label, Action? action = null, bool selected = false, string? glyph = null)
    {
        var item = new Row(label) { Glyph = glyph, Checked = selected, Padding = Forms.Padding.Empty, Font = Typeface, ForeColor = TextColor };
        if (action != null) item.Click += (_, _) => action();
        return item;
    }
    private static void Style(Forms.ToolStripDropDown menu)
    {
        if (menu is Forms.ToolStripDropDownMenu list) { list.ShowImageMargin = false; list.ShowCheckMargin = false; }
        menu.Font = Typeface; menu.BackColor = Surface; menu.ForeColor = TextColor; menu.Padding = new Forms.Padding(Inset(menu.DeviceDpi));
        menu.Renderer = new Renderer();
        menu.AutoSize = false;
        menu.Opening += (_, _) => SizeToItems(menu);
        menu.DpiChangedAfterParent += (_, _) => SizeToItems(menu);
        menu.SizeChanged += (_, _) =>
        {
            if (menu.Width < 12 || menu.Height < 12) return;
            using var outline = Round(new System.Drawing.Rectangle(0, 0, menu.Width, menu.Height), 6);
            var old = menu.Region; menu.Region = new Region(outline); old?.Dispose();
        };
    }
    internal static void SizeToItems(Forms.ToolStripDropDown menu)
    {
        // Size the hit targets and popup together. A minimum popup width alone
        // leaves WinForms free to lay out narrow rows inside the larger window.
        float scale = menu.DeviceDpi / 96f;
        int outer = Inset(menu.DeviceDpi);
        var rows = menu.Items.OfType<Row>().Where(row => row.Available).ToArray();
        int width = Math.Max((int)Math.Ceiling(202 * scale), rows.Select(row => row.GetPreferredSize(System.Drawing.Size.Empty).Width).DefaultIfEmpty().Max());
        width = Math.Min(width, Forms.Screen.FromControl(menu).WorkingArea.Width - 2 * outer);
        menu.SuspendLayout();
        try
        {
            int height = 2 * outer;
            foreach (Forms.ToolStripItem item in menu.Items)
            {
                if (!item.Available) continue;
                item.AutoSize = false; item.Margin = Forms.Padding.Empty;
                int h = item is Row row ? row.GetPreferredSize(System.Drawing.Size.Empty).Height : (int)Math.Ceiling(7 * scale);
                item.Size = new System.Drawing.Size(width + 2 * outer, h);
                height += h;
            }
            menu.Size = new System.Drawing.Size(width + 2 * outer, height);
        }
        finally { menu.ResumeLayout(true); }
    }
    public static void Swatch(Row item, Look look)
    {
        item.SwatchColor = ColorTranslator.FromHtml(look.Paper);
        item.InkColor = ColorTranslator.FromHtml(look.Ink);
    }

    // Own the complete row, including the checked image well. WinForms can
    // otherwise draw a themed blue rectangle behind a checked item's swatch.
    internal sealed class Row : Forms.ToolStripMenuItem
    {
        protected override Forms.ToolStripDropDown CreateDefaultDropDown() => Create();
        readonly string label;
        internal System.Drawing.Color? SwatchColor, InkColor;
        internal string? Glyph;
        static readonly Dictionary<string, Bitmap> Icons = new();
        static void DrawIcon(Graphics g, string name, System.Drawing.Rectangle bounds)
        {
            if (!Icons.TryGetValue(name, out var image))
            {
                using var stream = typeof(Menus).Assembly.GetManifestResourceStream($"Peely.Assets.Phosphor.{name}.png")
                    ?? throw new InvalidOperationException($"Missing menu icon: {name}");
                using var source = new Bitmap(stream);
                Icons[name] = image = new Bitmap(source);
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(image, bounds);
        }
        public Row(string label) : base(label.Replace("&", "&&")) { this.label = label; AccessibleName = label; }
        static readonly Forms.TextFormatFlags Flags = Forms.TextFormatFlags.VerticalCenter | Forms.TextFormatFlags.SingleLine |
            Forms.TextFormatFlags.NoPadding | Forms.TextFormatFlags.NoPrefix | Forms.TextFormatFlags.EndEllipsis;
        public override System.Drawing.Size GetPreferredSize(System.Drawing.Size constraint)
        {
            float scale = (Owner?.DeviceDpi ?? 96) / 96f;
            var textSize = Forms.TextRenderer.MeasureText(label ?? "", Font, System.Drawing.Size.Empty, Flags);
            return new System.Drawing.Size(textSize.Width + (int)Math.Ceiling(80 * scale), Math.Max(textSize.Height + 8, (int)Math.Ceiling(32 * scale)));
        }
        protected override void OnPaint(Forms.PaintEventArgs e) => DrawRow(e.Graphics);
        internal void DrawRow(Graphics g)
        {
            float scale = g.DpiX / 96f;
            int D(double x) => (int)Math.Round(x * scale);
            int middle = Height / 2;
            using var background = new SolidBrush(Surface);
            g.FillRectangle(background, 0, 0, Width, Height);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Selected && Enabled)
            {
                using var bg = new SolidBrush(System.Drawing.Color.FromArgb(49, 49, 53));
                using var path = Round(new System.Drawing.Rectangle(D(6), D(1), Width - D(12), Height - 2 * D(1)), D(5));
                g.FillPath(bg, path);
            }
            var iconBox = new System.Drawing.Rectangle(D(16), middle - D(8), D(16), D(16));
            if (Checked || Glyph != null) DrawIcon(g, Checked ? "check" : Glyph!, iconBox);
            var textBounds = new System.Drawing.Rectangle(D(42), 0, Math.Max(0, Width - D(92)), Height);
            Forms.TextRenderer.DrawText(g, label, Font, textBounds, Enabled ? ForeColor : System.Drawing.SystemColors.GrayText, Flags);
            int right = Width - D(24);
            if (SwatchColor is { } color)
            {
                int diameter = D(10), gap = D(4);
                int end = Width - D(16);
                var paper = new System.Drawing.Rectangle(end - 2 * diameter - gap, middle - diameter / 2, diameter, diameter);
                var ink = new System.Drawing.Rectangle(end - diameter, middle - diameter / 2, diameter, diameter);
                using var paperBrush = new SolidBrush(color);
                using var inkBrush = new SolidBrush(InkColor ?? TextColor);
                using var outline = new System.Drawing.Pen(System.Drawing.Color.FromArgb(58, TextColor), scale);
                g.FillEllipse(paperBrush, paper); g.DrawEllipse(outline, paper);
                g.FillEllipse(inkBrush, ink); g.DrawEllipse(outline, ink);
            }
            else if (HasDropDownItems)
                DrawIcon(g, "chevron-right", new System.Drawing.Rectangle(right - D(6), middle - D(6), D(12), D(12)));
        }
    }
    static GraphicsPath Round(System.Drawing.Rectangle r, int radius)
    {
        var path = new GraphicsPath(); int d = 2 * radius;
        path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
        return path;
    }
    sealed class Renderer : Forms.ToolStripProfessionalRenderer
    {
        protected override void OnRenderImageMargin(Forms.ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e) => e.Graphics.Clear(Surface);
        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            using var path = Round(new System.Drawing.Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), 6);
            using var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(63, 63, 67));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(pen, path);
        }
        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(51, 51, 55));
            int inset = Inset(e.ToolStrip?.DeviceDpi ?? 96) * 2;
            e.Graphics.DrawLine(pen, inset, e.Item.Height / 2, e.Item.Width - inset, e.Item.Height / 2);
        }
    }
}
