using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
using Forms = System.Windows.Forms;

namespace Peely;

internal sealed class Note : Window
{
    static readonly Lazy<Cursor> LightIBeam = new(() =>
    {
        using var stream = typeof(Note).Assembly.GetManifestResourceStream("Peely.Assets.LightIBeam.cur")!;
        return new Cursor(stream, true);
    });
    readonly Host app;
    public Paper Paper { get; }
    readonly Grid sheet = new();
    readonly TextBox editor = Box();
    readonly TextBlock reading = new() { TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false, ClipToBounds = true };
    readonly TextBox measure = Box();
    readonly PaperSurface surface = new() { IsHitTestVisible = false };
    double dragHeight;
    readonly TextBlock full = new() { Text = "Full", FontSize = 11, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Hidden };
    readonly DispatcherTimer hint = new() { Interval = TimeSpan.FromSeconds(1) };
    bool busy, composing, editing, peeling, leftCorner, inputPending;
    Point? press;
    PeelMotion? motion;
    Point screenPress;
    Point? creationCenter;
    nint Handle => new WindowInteropHelper(this).Handle;
    internal static TextBox Box() => new()
    {
        Template = EditorTemplate(),
        BorderThickness = new(0),
        Padding = new(0),
        Background = Brushes.Transparent,
        TextWrapping = TextWrapping.Wrap,
        AcceptsReturn = true,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalContentAlignment = VerticalAlignment.Top,
        ContextMenu = new ContextMenu()
    };
    static ControlTemplate EditorTemplate()
    {
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        host.SetValue(ScrollViewer.FocusableProperty, false);
        return new ControlTemplate(typeof(TextBox)) { VisualTree = host };
    }
    public Note(Host app, Paper p, bool newPaper = false)
    {
        this.app = app; Paper = p;
        if (newPaper) creationCenter = new Point(p.X, p.Y);
        measure.IsReadOnly = true;
        measure.Focusable = false;
        InputMethod.SetIsInputMethodEnabled(measure, false);
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = newPaper; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = app.Data.AlwaysOnTop;
        Title = "Peely"; Content = sheet; sheet.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); sheet.Children.Add(surface); sheet.Children.Add(reading); sheet.Children.Add(editor); sheet.Children.Add(full);
        editor.IsReadOnly = true; editor.IsHitTestVisible = false; editor.Focusable = false;
        reading.Text = editor.Text = p.Text;
        editor.Visibility = Visibility.Collapsed;
        if (newPaper)
        {
            SetEditing();
            FocusManager.SetFocusedElement(this, editor);
            Activated += (_, _) => { if (editing && !editor.IsKeyboardFocused) editor.Focus(); };
        }
        ApplyTheme();
        sheet.PreviewMouseRightButtonUp += (_, e) => { e.Handled = true; app.ShowThemes(this); };
        editor.ContextMenuOpening += (_, e) => e.Handled = true;
        sheet.PreviewMouseLeftButtonDown += Down;
        sheet.PreviewMouseMove += Move;
        sheet.PreviewMouseLeftButtonUp += Up;
        sheet.MouseLeave += (_, _) => { surface.ShowGrip(false); if (!peeling) surface.Curl(leftCorner, 0); };
        sheet.LostMouseCapture += (_, _) => { if (peeling && !sheet.IsMouseCaptured) ReleasePeel(true); };
        editor.TextChanged += (_, _) => { if (!busy && !composing) QueueInput(); };
        TextCompositionManager.AddPreviewTextInputStartHandler(editor, (_, _) => composing = true);
        TextCompositionManager.AddPreviewTextInputHandler(editor, (_, _) =>
        {
            if (composing) { composing = false; QueueInput(); }
        });
        editor.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Return || composing) return;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                int caret = editor.SelectionStart;
                editor.SelectedText = Environment.NewLine;
                editor.CaretIndex = caret + Environment.NewLine.Length;
            }
            else End();
            e.Handled = true;
        };
        Deactivated += (_, _) => { if (editing) End(); };
        SourceInitialized += (_, _) => Position();
        Loaded += (_, _) => { Position(); creationCenter = null; };
        hint.Tick += (_, _) => { hint.Stop(); full.Visibility = Visibility.Hidden; };
        Closed += (_, _) => { hint.Stop(); motion?.Stop(); };
    }
    static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
    internal void Position()
    {
        if (Handle == 0) return;
        var reference = creationCenter ?? new Point(Paper.X, Paper.Y);
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)reference.X, (int)reference.Y)).WorkingArea;
        var dpi = creationCenter.HasValue ? Desktop.ScaleAt(reference) : VisualTreeHelper.GetDpi(this);
        var location = Placement(reference, new Size(Width * dpi.DpiScaleX, Height * dpi.DpiScaleY),
            new Rect(screen.X, screen.Y, screen.Width, screen.Height), creationCenter.HasValue);
        Desktop.SetWindowPos(Handle, 0, (int)location.X, (int)location.Y, 0, 0, 0x15);
        Paper.X = location.X; Paper.Y = location.Y;
    }
    internal static Point Placement(Point anchor, Size pixels, Rect workArea, bool center)
    {
        double x = center ? anchor.X - pixels.Width / 2 : anchor.X;
        double y = center ? anchor.Y - pixels.Height / 2 : anchor.Y;
        return new Point(Math.Clamp(Math.Round(x), workArea.Left, Math.Max(workArea.Left, workArea.Right - Math.Ceiling(pixels.Width))),
            Math.Clamp(Math.Round(y), workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Math.Ceiling(pixels.Height))));
    }
    internal void Lower() { if (!Topmost && motion == null) Desktop.SetWindowPos(Handle, 1, 0, 0, 0, 0, 0x13); }
    internal void Reveal() { if (Topmost || motion != null) return; Desktop.ShowWindow(Handle, 4); Desktop.SetWindowPos(Handle, 0, 0, 0, 0, 0, 0x13); }
    internal void Edit()
    {
        SetEditing();
        Activate();
        Desktop.FocusFromDesktop(Handle);
        FocusManager.SetFocusedElement(this, editor);
        Keyboard.Focus(editor); editor.CaretIndex = editor.Text.Length;
        Dispatcher.BeginInvoke(() =>
        {
            if (editing && IsActive && !editor.IsKeyboardFocused) Keyboard.Focus(editor);
        }, DispatcherPriority.Input);
    }
    void SetEditing()
    {
        reading.Visibility = Visibility.Collapsed; editor.Visibility = Visibility.Visible;
        editing = true; editor.IsReadOnly = false; editor.Focusable = true; editor.IsHitTestVisible = true;
    }
    internal bool PrepareToArchive()
    {
        if (motion != null || !IsLoaded) return false;
        if (editing) End();
        return Paper.Text.Length != 0;
    }
    internal void OutsideClick(nint target)
    {
        if (editing && target != Handle && !composing) End();
        else if (editing && target != Handle && composing)
            Dispatcher.BeginInvoke(() => { if (editing) End(); }, DispatcherPriority.Background);
    }
    void End()
    {
        editing = false; composing = false; Accept();
        editor.IsReadOnly = true; editor.Focusable = false; editor.IsHitTestVisible = false;
        if (editor.IsKeyboardFocusWithin) Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(this, null);
        editor.Visibility = Visibility.Collapsed;
        reading.Text = Paper.Text; reading.Visibility = Visibility.Visible;
        if (Paper.Text.Length == 0) Dispatcher.BeginInvoke(() => { if (!editing) app.DiscardEmpty(this); });
        else app.Save();
    }
    double? Fit(string text, Look look, bool existing)
    {
        return MeasureFit(measure, text, look, app.Data.Size, existing);
    }
    internal static double? MeasureFit(TextBox measure, string text, Look look, string mode, bool existing)
    {
        measure.Text = text; measure.FontFamily = new FontFamily(look.Font);
        double max = mode switch { "Small" => 14, "Medium" => 18, "Large" => 24, _ => 26 };
        double min = mode == "Auto" || existing ? 14 : max;
        for (double size = max; size >= min; size--)
        {
            measure.FontSize = size;
            measure.Measure(new Size(look.Width - 2 * look.Padding, double.PositiveInfinity));
            if (measure.DesiredSize.Height <= look.Height - look.Padding - TopInset(look)) return size;
        }
        return null;
    }
    public void ApplyTheme()
    {
        if (composing || motion != null) return;
        var look = app.Resolve(Paper);
        var size = Fit(Paper.Text, look, true);
        bool keepOldLayout = false;
        if (size == null && Paper.LastLook != null) { look = Paper.LastLook; size = Paper.LastSize; keepOldLayout = Fit(Paper.Text, look, true) == null; }
        Paper.LastLook = look; Paper.LastSize = size ?? 14;
        Width = look.Width; Height = look.Height;
        var paper = Brush(look.Paper).Color;
        var ink = Brush(look.Ink);
        surface.Paper = paper; surface.Ink = ink.Color;
        surface.Band = look.Header == null ? PaperSurface.Mix(paper, ink.Color, .075) : Brush(look.Header).Color;
        var inset = keepOldLayout ? look.Padding : TopInset(look);
        dragHeight = Math.Min(32, inset);
        surface.BandHeight = dragHeight; surface.InvalidateVisual();
        editor.Foreground = full.Foreground = ink;
        editor.CaretBrush = CaretFor(paper);
        editor.Cursor = editor.CaretBrush == Brushes.White && !SystemParameters.HighContrast ? LightIBeam.Value : Cursors.IBeam;
        editor.FontFamily = new FontFamily(look.Font);
        editor.FontSize = Paper.LastSize; editor.Margin = new Thickness(look.Padding, inset, look.Padding, look.Padding);
        reading.Foreground = editor.Foreground; reading.FontFamily = editor.FontFamily; reading.FontSize = editor.FontSize;
        reading.Margin = new Thickness(look.Padding + 2, inset, look.Padding + 2, look.Padding);

    }
    internal static SolidColorBrush CaretFor(Color paper)
    {
        double luminance = .2126 * paper.ScR + .7152 * paper.ScG + .0722 * paper.ScB;
        return luminance < .179 ? Brushes.White : Brushes.Black;
    }
    void QueueInput()
    {
        if (inputPending) return;
        inputPending = true;
        // Let the native text service release its composition lock before
        // measuring text, changing layout, or restoring an over-capacity edit.
        Dispatcher.BeginInvoke(() =>
        {
            inputPending = false;
            if (IsLoaded && !composing) { Accept(); ApplyTheme(); }
        }, DispatcherPriority.Background);
    }
    void Accept()
    {
        var candidate = editor.Text;
        if (candidate == Paper.Text) return;
        var look = app.Resolve(Paper);
        var size = Fit(candidate, look, false);
        bool shortening = candidate.Length < Paper.Text.Length;
        if (size == null && shortening && Paper.LastLook != null)
            size = Fit(candidate, Paper.LastLook, true);
        if (size == null)
        {
            int caret = editor.CaretIndex;
            busy = true; editor.Text = Paper.Text; editor.CaretIndex = Math.Min(caret, Paper.Text.Length); busy = false;
            full.Visibility = Visibility.Visible; hint.Stop(); hint.Start(); return;
        }
        Paper.Text = candidate; app.Dirty();
    }
    static double TopInset(Look look) => Math.Max(look.Padding, Math.Min(40, (look.Height - look.Padding) * .35));
    bool Corner(Point p)
    {
        var reach = Math.Min(44, Math.Min(Width * .36, Height * .30));
        return p.Y >= Height - reach && (p.X <= reach || p.X >= Width - reach);
    }
    void Down(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(sheet);
        if (motion != null) { e.Handled = true; return; }
        if (e.ClickCount == 2)
        {
            press = null; Edit();
            editor.UpdateLayout();
            var index = editor.GetCharacterIndexFromPoint(e.GetPosition(editor), true);
            if (index >= 0) editor.CaretIndex = index;
            e.Handled = true; return;
        }
        if (Corner(p)) { press = p; leftCorner = p.X < Width / 2; if (editing) End(); screenPress = PointToScreen(p); peeling = sheet.CaptureMouse(); e.Handled = true; }
        else if (p.Y <= dragHeight) { press = p; e.Handled = true; }
    }
    void Move(object sender, MouseEventArgs e)
    {
        var p = e.GetPosition(sheet);
        surface.ShowGrip(!peeling && motion == null && p.Y >= 0 && p.Y <= dragHeight);
        if (peeling)
        {
            Desktop.GetCursorPos(out var raw);
            var cursor = new Point(raw.X, raw.Y);
            if (motion == null && (cursor - screenPress).Length > 4)
            {
                surface.Flatten();
                Desktop.GetWindowRect(Handle, out var bounds);
                var flat = surface.CreateFlatSheet(reading, sheet.RenderSize, VisualTreeHelper.GetDpi(sheet));
                motion = new PeelMotion(flat, new Point(bounds.Left, bounds.Top), screenPress, leftCorner,
                    pos => Desktop.SetWindowPos(Handle, 0, (int)Math.Round(pos.X), (int)Math.Round(pos.Y), 0, 0, 0x15), FinishPeel);
                foreach (UIElement element in sheet.Children) element.Opacity = 0;
                sheet.Children.Add(motion.View);
            }
            motion?.Drag(cursor);
            return;
        }
        if (motion != null) return;
        if (press is { } from && e.LeftButton == MouseButtonState.Pressed &&
            (Math.Abs(p.X - from.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(p.Y - from.Y) >= SystemParameters.MinimumVerticalDragDistance))
        {
            press = null; DragMove(); Desktop.GetWindowRect(Handle, out var r); Paper.X = r.Left; Paper.Y = r.Top; app.Save(); return;
        }
        if (Corner(p)) surface.Curl(p.X < Width / 2, 38); else surface.Curl(leftCorner, 0);
        sheet.Cursor = Corner(p) || p.Y <= dragHeight ? Cursors.Hand : null;
    }
    void Up(object sender, MouseButtonEventArgs e)
    {
        press = null;
        if (!peeling) return;
        ReleasePeel(false);
        e.Handled = true;
    }
    void ReleasePeel(bool cancel)
    {
        peeling = false; press = null;
        if (sheet.IsMouseCaptured) sheet.ReleaseMouseCapture();
        surface.Curl(leftCorner, 0);
        if (!cancel && motion != null && Desktop.GetCursorPos(out var cursor))
            motion.Drag(new Point(cursor.X, cursor.Y));
        motion?.Release(cancel);
    }
    void FinishPeel(bool archive)
    {
        if (motion == null) return;
        if (archive && app.Tear(this)) return;
        sheet.Children.Remove(motion.View);
        motion = null;
        foreach (UIElement element in sheet.Children) element.Opacity = 1;
        Desktop.SetWindowPos(Handle, 0, (int)Paper.X, (int)Paper.Y, 0, 0, 0x15);
        ApplyTheme();
    }
}
