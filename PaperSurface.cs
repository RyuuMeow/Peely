using System.Windows.Media.Animation;

namespace Peely;

// Draw the sheet and its lifted corner as one silhouette, so the desk shows underneath.
internal sealed class PaperSurface : FrameworkElement
{
    public static readonly DependencyProperty LiftProperty = DependencyProperty.Register(
        nameof(Lift), typeof(double), typeof(PaperSurface), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Lift { get => (double)GetValue(LiftProperty); set => SetValue(LiftProperty, value); }
    public Color Paper, Ink, Band;
    public double BandHeight;
    bool gripVisible;
    public void ShowGrip(bool visible)
    {
        if (gripVisible == visible) return;
        gripVisible = visible; InvalidateVisual();
    }
    bool left;
    double target;
    public void Curl(bool atLeft, double amount)
    {
        if (target == amount && (amount == 0 || left == atLeft)) return;
        if (amount > 0) left = atLeft;
        target = amount;
        BeginAnimation(LiftProperty, new DoubleAnimation(amount, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 145 : 0))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
    // The drag texture must have its own flat surface. Resetting Lift on the
    // live visual can leave the previous hover drawing in WPF's render cache.
    internal Grid CreateFlatSheet(TextBlock label, Size size, DpiScale dpi)
    {
        var flat = new Grid();
        VisualTreeHelper.SetRootDpi(flat, dpi);
        flat.Children.Add(new PaperSurface { Paper = Paper, Ink = Ink, Band = Band, BandHeight = BandHeight });
        flat.Children.Add(new TextBlock
        {
            Text = label.Text,
            Margin = label.Margin,
            FontFamily = label.FontFamily,
            FontSize = label.FontSize,
            Foreground = label.Foreground,
            TextWrapping = label.TextWrapping,
            ClipToBounds = true
        });
        flat.Measure(size);
        flat.Arrange(new Rect(size));
        flat.UpdateLayout();
        return flat;
    }
    public void Flatten() { target = 0; BeginAnimation(LiftProperty, null); Lift = 0; InvalidateVisual(); }
    public static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, s = Math.Min(Lift, Math.Min(w, h) * .52);
        if (w < 1 || h < 1) return;
        var bounds = new RectangleGeometry(new Rect(0, 0, w, h), 12, 12);
        // Work in bottom-left coordinates, mirroring the whole fold for the right corner.
        dc.PushTransform(new MatrixTransform(left ? 1 : -1, 0, 0, 1, left ? 0 : w, 0));
        dc.PushClip(bounds);
        Geometry body = bounds;
        if (s > 0.3)
        {
            var cut = new StreamGeometry();
            using (var g = cut.Open())
            {
                g.BeginFigure(new Point(-1, h + 1), true, true);
                g.LineTo(new Point(-1, h - s), true, false);
                g.QuadraticBezierTo(new Point(s * .38, h - s * .21), new Point(s, h + 1), true, false);
            }
            body = new CombinedGeometry(GeometryCombineMode.Exclude, bounds, cut);
        }
        dc.DrawGeometry(new SolidColorBrush(Paper), null, body);
        dc.DrawRectangle(new SolidColorBrush(Band), null, new Rect(0, 0, w, BandHeight));
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(18, Ink.R, Ink.G, Ink.B)), 1), new(0, BandHeight), new(w, BandHeight));
        // Clip a centered stroke to the silhouette for a one-DIP inner edge.
        dc.PushClip(body);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Mix(Paper, Colors.Black, .14)), 2), body);
        dc.Pop();
        double gripWidth = Math.Min(26, w * .15);
        if (gripVisible) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(38, Ink.R, Ink.G, Ink.B)), null,
            new Rect((w - gripWidth) / 2, Math.Max(0, (BandHeight - 3) / 2), gripWidth, 3), 1.5, 1.5);
        if (s > 0.3)
        {
            var face = new StreamGeometry();
            using (var g = face.Open())
            {
                g.BeginFigure(new Point(0, h - s), true, true);
                g.BezierTo(new Point(s * .20, h - s * .85), new Point(s * .60, h - s * .93), new Point(s * .72, h - s * .83), true, true);
                g.QuadraticBezierTo(new Point(s * .64, h - s * .39), new Point(s, h), true, true);
                g.QuadraticBezierTo(new Point(s * .38, h - s * .21), new Point(0, h - s), true, true);
            }
            dc.PushTransform(new TranslateTransform(s * .055, -s * .075));
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(35, Ink.R, Ink.G, Ink.B)), null, face);
            dc.Pop();
            var finish = new LinearGradientBrush { StartPoint = new(0, 1), EndPoint = new(1, 0) };
            finish.GradientStops.Add(new(Mix(Paper, Ink, .30), 0));
            finish.GradientStops.Add(new(Mix(Paper, Colors.White, .37), .55));
            finish.GradientStops.Add(new(Mix(Paper, Colors.White, .78), 1));
            dc.DrawGeometry(finish, null, face);
        }
        dc.Pop(); dc.Pop();
    }
}
