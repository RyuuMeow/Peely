using System.Diagnostics;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace Peely;

// A textured sheet bends around a travelling crease. The native window follows
// its projected bounds, so the lifted paper can leave the original note area.
internal sealed class PeelMotion
{
    const int Columns = 12, Rows = 28;
    const double Bend = 2.28;
    readonly MeshGeometry3D mesh = new();
    readonly double width, height;
    readonly bool left;
    readonly Point origin, grab;
    readonly DpiScale dpi;
    readonly Action<Point> move;
    readonly Action<bool> finished;

    Point last;
    Vector velocity, travel, slide;
    double slideTime;
    double progress, returnProgress;
    bool detached, releasing;
    long lastTick;
    readonly Stopwatch animation = new();
    readonly DispatcherTimer frames = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
    public Viewport3D View { get; } = new() { IsHitTestVisible = false, ClipToBounds = true };

    public PeelMotion(FrameworkElement sheet, Point origin, Point grab, bool left, Action<Point> move, Action<bool> finished)
    {
        width = sheet.ActualWidth; height = sheet.ActualHeight; this.origin = origin; this.grab = grab; last = grab;
        this.left = left; this.move = move; this.finished = finished; dpi = VisualTreeHelper.GetDpi(sheet);
        lastTick = Stopwatch.GetTimestamp();
        var scale = Math.Min(dpi.DpiScaleX, 1800 / Math.Max(width, height));
        var bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(width * scale)), Math.Max(1, (int)Math.Ceiling(height * scale)), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(sheet); bitmap.Freeze();
        var material = new DiffuseMaterial(new ImageBrush(bitmap));
        for (int j = 0; j <= Rows; j++) for (int i = 0; i <= Columns; i++)
        {
            mesh.TextureCoordinates.Add(new Point((double)i / Columns, (double)j / Rows));
            if (i == Columns || j == Rows) continue;
            int a = j * (Columns + 1) + i, b = a + Columns + 1;
            foreach (int n in new[] { a, b, a + 1, a + 1, b, b + 1 }) mesh.TriangleIndices.Add(n);
        }
        var group = new Model3DGroup();
        group.Children.Add(new AmbientLight(Color.FromRgb(176, 176, 176)));
        group.Children.Add(new DirectionalLight(Colors.White, new(-.2, -.4, -1)));
        group.Children.Add(new GeometryModel3D(mesh, material) { BackMaterial = material });
        View.Camera = new OrthographicCamera(new(width / 2, -height / 2, height * 3 + 100), new(0, 0, -1), new(0, 1, 0), width) { FarPlaneDistance = height * 8 + 500 };
        View.Children.Add(new ModelVisual3D { Content = group });
        Draw(0);
    }
    internal static double Fraction(double dx, double dy, double height) =>
        Math.Clamp((Math.Max(0, -dy) + Math.Abs(dx) * .7) / Math.Max(1, height), 0, 1);
    public void Drag(Point cursor)
    {
        if (releasing || cursor == last) return;
        var now = Stopwatch.GetTimestamp();
        var dt = Math.Max(.006, Stopwatch.GetElapsedTime(lastTick, now).TotalSeconds);
        var sample = (cursor - last) / dt;
        velocity = Vector.Multiply(velocity, sample) > 0 ? velocity * .35 + sample * .65 : sample;
        var step = cursor - last;
        last = cursor; lastTick = now;
        var delta = cursor - grab;
        if (detached) travel += step;
        else
        {
            progress = Fraction(delta.X / dpi.DpiScaleX, delta.Y / dpi.DpiScaleY, height);
            if (progress >= 1) detached = true;
        }

        Draw(0);
    }
    public void Release(bool cancel)
    {
        if (releasing) return;
        releasing = true;
        if (cancel) detached = false;
        returnProgress = progress;
        if (!SystemParameters.ClientAreaAnimation) { finished(detached); return; }
        if (detached)
        {
            var screen = System.Windows.Forms.SystemInformation.VirtualScreen;
            var bounds = new Rect(screen.X, screen.Y, screen.Width, screen.Height);
            // Keep the final direction even if the pointer paused before release.
            var heading = velocity.LengthSquared > 1 ? velocity : travel;
            if (heading.LengthSquared < 1) heading = new Vector(0, -1);
            slide = ExitVector(lastOrigin, new Size(width * dpi.DpiScaleX, height * dpi.DpiScaleY), bounds, heading);
            slideTime = Math.Clamp(slide.Length / Math.Max(1400, velocity.Length), .20, .75);
        }
        animation.Start(); frames.Tick += Frame; frames.Start();
    }
    public void Stop() { frames.Stop(); frames.Tick -= Frame; }
    void Frame(object? sender, EventArgs args)
    {
        double t = animation.Elapsed.TotalSeconds;
        if (!detached)
        {
            double remaining = Math.Pow(Math.Max(0, 1 - t / .28), 2);
            progress = returnProgress * remaining;
            Draw(0, remaining);
            if (t < .28) return;
        }
        else
        {
            var fraction = Math.Min(1, t / slideTime);
            Draw(0, 1, slide * (fraction * (1.65 - .65 * fraction)));
            if (fraction < 1) return;
        }
        Stop(); finished(detached);
    }
    internal static Vector ExitVector(Point start, Size paper, Rect desktop, Vector direction)
    {
        direction.Normalize();
        double dx = direction.X > 0 ? desktop.Right - start.X : desktop.Left - paper.Width - start.X;
        double dy = direction.Y > 0 ? desktop.Bottom - start.Y : desktop.Top - paper.Height - start.Y;
        double tx = direction.X == 0 ? double.PositiveInfinity : dx / direction.X;
        double ty = direction.Y == 0 ? double.PositiveInfinity : dy / direction.Y;
        return direction * (Math.Max(0, Math.Min(tx, ty)) + 12);
    }
    Point3D Project(double x, double y)
    {
        double radius = height * .14;
        double across = left ? x / width : 1 - x / width;
        double crease = height * (1 - progress) + height * .33 * across * Math.Sin(Math.PI * progress);
        double loose = Math.Max(0, y - crease), angle = Math.Min(Bend, loose / radius);
        double tail = Math.Max(0, loose - radius * Bend);
        double depth = radius * (1 - Math.Cos(angle)) + tail * Math.Sin(angle);
        return new(x + (left ? 1 : -1) * depth * .09, y - loose + radius * Math.Sin(angle) + tail * Math.Cos(angle), depth);
    }
    Point lastOrigin;
    void Draw(double spin, double travelScale = 1, Vector flight = default)
    {
        var points = new Point3DCollection((Columns + 1) * (Rows + 1));
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
        for (int row = 0; row <= Rows; row++) for (int col = 0; col <= Columns; col++)
        {
            var projected = Project(width * col / Columns, height * row / Rows);
            double px = projected.X, py = projected.Y, z = projected.Z;
            double cx = px - width / 2, cy = py - height / 2;
            double rx = width / 2 + cx * Math.Cos(spin) - cy * Math.Sin(spin);
            double ry = height / 2 + cx * Math.Sin(spin) + cy * Math.Cos(spin);
            minX = Math.Min(minX, rx); minY = Math.Min(minY, ry);
            points.Add(new(rx, ry, z));
        }
        for (int i = 0; i < points.Count; i++) { var p = points[i]; points[i] = new(p.X - minX, -(p.Y - minY), p.Z); }
        mesh.Positions = points;
        // Compensate viewport rebasing exactly. Only post-detachment drag translates the sheet.
        lastOrigin = origin + travel * travelScale + flight + new Vector(minX * dpi.DpiScaleX, minY * dpi.DpiScaleY);
        move(lastOrigin);
    }
}
