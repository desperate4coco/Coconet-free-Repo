// The app's window. It uses WPF, which comes with Windows and draws on the graphics card, so it moves smoothly and can be any size.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using D = System.Drawing;
using F = System.Windows.Forms;

static class Sea
{
    public static readonly Brush Back = Of("#0A1420"), Side = Of("#0D1928"), Card = Of("#112031"), Field = Of("#1B2E43"), Line = Of("#1A2C40"), Text = Of("#EDF4FA"), Muted = Of("#8CA3B8"), Coral = Of("#FF8A73"), Aqua = Of("#63D8D2");
    public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Display, Segoe UI");
    public static readonly bool Moves = SystemParameters.ClientAreaAnimation; // Windows' own "animation effects" switch
    public static Color Hue(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    public static Brush Of(string s) { SolidColorBrush b = new SolidColorBrush(Hue(s)); b.Freeze(); return b; }
    public static Brush Of(string s, double see) { SolidColorBrush b = new SolidColorBrush(Hue(s)); b.Opacity = see; b.Freeze(); return b; }
    public static void Go(IAnimatable what, DependencyProperty p, double from, double to, int ms) { DoubleAnimation a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(Moves ? ms : 0)); if (!double.IsNaN(from)) a.From = from; CubicEase e = new CubicEase(); e.EasingMode = EasingMode.EaseOut; a.EasingFunction = e; what.BeginAnimation(p, a); }
    public static TextBlock Say(string s, double size, Brush ink, bool bold) { TextBlock t = new TextBlock(); t.Text = s; t.FontSize = size; t.Foreground = ink; t.TextWrapping = TextWrapping.Wrap; if (bold) t.FontWeight = FontWeights.SemiBold; return t; }

    // How the buttons, switches, chips and fields look and move.
    public static ResourceDictionary Styles()
    {
        const string fade = @"<Trigger Property='IsMouseOver' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='glow' Storyboard.TargetProperty='Opacity' To='0.12' Duration='0:0:0.12'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='glow' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.25'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger>
            <Trigger Property='IsPressed' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='size' Storyboard.TargetProperty='ScaleX' To='0.96' Duration='0:0:0.07'/><DoubleAnimation Storyboard.TargetName='size' Storyboard.TargetProperty='ScaleY' To='0.96' Duration='0:0:0.07'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='size' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:0.22'><DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.8'/></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName='size' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:0.22'><DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.8'/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='#63D8D2'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='all' Property='Opacity' Value='0.4'/></Trigger>";
        const string look = @"<Grid x:Name='all' RenderTransformOrigin='0.5,0.5'><Grid.RenderTransform><ScaleTransform x:Name='size'/></Grid.RenderTransform><Border x:Name='fill' CornerRadius='{0}' Background='{{TemplateBinding Background}}'/><Border x:Name='glow' CornerRadius='{0}' Background='White' Opacity='0'/><Border x:Name='ring' CornerRadius='{0}' BorderThickness='1.5' BorderBrush='Transparent'/><ContentPresenter Margin='{{TemplateBinding Padding}}' HorizontalAlignment='{{TemplateBinding HorizontalContentAlignment}}' VerticalAlignment='Center'/></Grid>";
        const string common = @"<Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='#EDF4FA'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='BorderThickness' Value='0'/>";
        string x = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
          <Style x:Key='Soft' TargetType='ButtonBase'>" + common + @"<Setter Property='Background' Value='#1B2E43'/><Setter Property='Padding' Value='14,0'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ButtonBase'>" + string.Format(look, 12) + @"<ControlTemplate.Triggers>" + fade + @"</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key='Main' TargetType='ButtonBase' BasedOn='{StaticResource Soft}'><Setter Property='Foreground' Value='#2B1420'/><Setter Property='Background'><Setter.Value><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#FFA585' Offset='0'/><GradientStop Color='#FF7B72' Offset='1'/></LinearGradientBrush></Setter.Value></Setter></Style>
          <Style x:Key='Nav' TargetType='RadioButton'>" + common + @"<Setter Property='Background' Value='Transparent'/><Setter Property='HorizontalContentAlignment' Value='Left'/><Setter Property='Padding' Value='12,0'/><Setter Property='Foreground' Value='#8CA3B8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>" + string.Format(look, 12) + @"<ControlTemplate.Triggers>" + fade + @"<Trigger Property='IsChecked' Value='True'><Setter Property='Foreground' Value='#EDF4FA'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key='Part' TargetType='RadioButton'>" + common + @"<Setter Property='Foreground' Value='#8CA3B8'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='FontSize' Value='13'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'><Border x:Name='ring' Background='Transparent' CornerRadius='10' BorderThickness='1.5' BorderBrush='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='#EDF4FA'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter Property='Foreground' Value='#EDF4FA'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='#63D8D2'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key='Chip' TargetType='ToggleButton'>" + common + @"<Setter Property='Background' Value='#1B2E43'/><Setter Property='Padding' Value='13,0'/><Setter Property='Height' Value='32'/><Setter Property='Margin' Value='0,0,7,7'/><Setter Property='FontSize' Value='13'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToggleButton'>" + string.Format(look, 16) + @"<ControlTemplate.Triggers>" + fade + @"<Trigger Property='IsChecked' Value='True'><Setter TargetName='fill' Property='Background' Value='#63D8D2'/><Setter Property='Foreground' Value='#08222A'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key='Flip' TargetType='CheckBox'>" + common + @"<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Grid Width='48' Height='28' Background='Transparent'><Border CornerRadius='14' Background='#2A4059'/><Border x:Name='on' CornerRadius='14' Background='#63D8D2' Opacity='0'/><Border x:Name='ring' CornerRadius='14' BorderThickness='1.5' BorderBrush='Transparent' Margin='-3'/><Ellipse Width='20' Height='20' Fill='White' HorizontalAlignment='Left' Margin='4,0,0,0'><Ellipse.RenderTransform><TranslateTransform x:Name='knob'/></Ellipse.RenderTransform></Ellipse></Grid><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='knob' Storyboard.TargetProperty='X' To='20' Duration='0:0:0.24'><DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.5'/></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName='on' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.18'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='knob' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.24'><DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.5'/></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName='on' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.18'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='#63D8D2'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
          <Style TargetType='TextBox'><Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#EDF4FA'/><Setter Property='CaretBrush' Value='#63D8D2'/><Setter Property='SelectionBrush' Value='#63D8D2'/><Setter Property='BorderThickness' Value='0'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/></Style>
          <Style TargetType='PasswordBox'><Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#EDF4FA'/><Setter Property='CaretBrush' Value='#63D8D2'/><Setter Property='BorderThickness' Value='0'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/></Style>
          <Style TargetType='ToolTip'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='#22384F' CornerRadius='8' Padding='10,6'><ContentPresenter TextElement.Foreground='#EDF4FA'><ContentPresenter.Resources><Style TargetType='TextBlock'><Setter Property='TextWrapping' Value='Wrap'/><Setter Property='MaxWidth' Value='300'/></Style></ContentPresenter.Resources></ContentPresenter></Border></ControlTemplate></Setter.Value></Setter></Style>
          <Style TargetType='ScrollBar'><Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='b' Margin='3,2' CornerRadius='2' Background='#33506D'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#4A6D90'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>
        </ResourceDictionary>";
        return (ResourceDictionary)XamlReader.Parse(x);
    }
}

// The water with the fish in it. While a fish is being reeled in, it shows the bar as the macro sees it.
class Scene : FrameworkElement
{
    public Mood Mood = Mood.Asleep; public bool Running, Small, Still; public Func<Seen> Look; public double Dim = 1;
    readonly DrawingVisual v = new DrawingVisual(); readonly Stopwatch clock = Stopwatch.StartNew(); double t, last, x, y, size, barL = 0.4, barR = 0.6, reel, turn = 1, burst = -9; bool placed, hooked;
    static readonly Dictionary<int, BitmapSource> art = new Dictionary<int, BitmapSource>();
    readonly double[][] bubbles = new double[26][], school = new double[6][];
    static readonly Brush water = Down("#1F7C97", "#12496A", "#0B2540"), shade = Down("#99081522", "#33081522", "#00081522"), ray = Down("#30BFF5F0", "#10BFF5F0", "#00BFF5F0"), far = Sea.Of("#0D3552"), near = Sea.Of("#0A2238"), weed = Sea.Of("#15586A"), weed2 = Sea.Of("#1C7476"), shy = Sea.Of("#0E3A58"), air = Sea.Of("#D6FBFF", 0.22), track = Sea.Of("#06121E", 0.72), good = Sea.Of("#63D8D2", 0.85), bad = Sea.Of("#FF8A73", 0.8);
    static readonly Pen line = Ink("#E6F6FA", 1.2, 0.55), hook = Ink("#F4FBFF", 2.2, 0.95), rim = Ink("#D6FBFF", 1.1, 0.45), edge = Ink("#9FE9E6", 1, 0.25);

    static Brush Down(string a, string b, string c) { LinearGradientBrush g = new LinearGradientBrush(); g.StartPoint = new Point(0, 0); g.EndPoint = new Point(0, 1); g.GradientStops.Add(new GradientStop(Sea.Hue(a), 0)); g.GradientStops.Add(new GradientStop(Sea.Hue(b), 0.5)); g.GradientStops.Add(new GradientStop(Sea.Hue(c), 1)); g.Freeze(); return g; }
    static Pen Ink(string s, double w, double see) { Pen p = new Pen(Sea.Of(s, see), w); p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.Freeze(); return p; }

    public Scene()
    {
        AddVisualChild(v); Random r = new Random(7); for (int i = 0; i < bubbles.Length; i++) bubbles[i] = new double[] { r.NextDouble(), r.NextDouble(), 1.5 + r.NextDouble() * 4.5, 0.03 + r.NextDouble() * 0.05, r.NextDouble() * 6 };
        for (int i = 0; i < school.Length; i++) school[i] = new double[] { r.NextDouble(), 0.24 + r.NextDouble() * 0.45, 9 + r.NextDouble() * 9, (0.008 + r.NextDouble() * 0.012) * (i % 2 == 0 ? 1 : -1) };
        IsHitTestVisible = false; Loaded += delegate { CompositionTarget.Rendering += Tick; }; Unloaded += delegate { CompositionTarget.Rendering -= Tick; };
        SizeChanged += delegate { placed = false; Draw(); };
    }
    protected override int VisualChildrenCount { get { return 1; } }
    protected override Visual GetVisualChild(int i) { return v; }

    // 60 pictures a second while the window is in use, 30 while the macro works, and none when nobody can see it.
    void Tick(object o, EventArgs e)
    {
        if (!IsVisible || Still) return; double now = clock.Elapsed.TotalSeconds; if (now - last < (!Sea.Moves || Running && Calm ? 0.1 : Running || !Active ? 0.030 : 0.014)) return; Draw();
    }
    public bool Active = true, Calm; // Calm: a slow PC, which needs its strength for the game
    public void Caught() { burst = clock.Elapsed.TotalSeconds; }

    static BitmapSource Fish(Mood m, double sway)
    {
        int s = (int)Math.Round((sway + 1) * 8), key = (int)m * 100 + s; BitmapSource b; if (art.TryGetValue(key, out b)) return b; const int n = 192;
        using (D.Bitmap p = new D.Bitmap(n, n, D.Imaging.PixelFormat.Format32bppPArgb))
        {
            using (D.Graphics g = D.Graphics.FromImage(p)) Art.Fish(g, new D.RectangleF(4, 4, n - 8, n - 8), m, s / 8f - 1, false, false, false);
            D.Imaging.BitmapData d = p.LockBits(new D.Rectangle(0, 0, n, n), D.Imaging.ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppPArgb);
            b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, d.Scan0, d.Stride * n, d.Stride); p.UnlockBits(d);
        }
        b.Freeze(); art[key] = b; return b;
    }

    static Geometry Shape(bool closed, params Point[] p) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(p[0], closed, closed); for (int i = 1; i + 2 < p.Length; i += 3) c.BezierTo(p[i], p[i + 1], p[i + 2], true, true); } g.Freeze(); return g; }
    static Point P(double x, double y) { return new Point(x, y); }

    public void Draw()
    {
        double w = ActualWidth, h = ActualHeight; if (w < 20 || h < 20) return; double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.1, now - last); last = now; if (Sea.Moves) t += dt;
        Seen s = Look != null ? Look() : new Seen(); bool reeling = Running && (s.Bar || s.Fish); reel += ((reeling ? 1 : 0) - reel) * (1 - Math.Exp(-dt * 9)); double swift = 1 - Math.Exp(-dt * 26), slow = 1 - Math.Exp(-dt * 3.2);
        using (DrawingContext g = v.RenderOpen())
        {
            double round = Small ? 12 : 20; Rect all = new Rect(0, 0, w, h); g.PushClip(new RectangleGeometry(all, round, round)); g.DrawRectangle(water, null, all);
            for (int i = 0; i < 5; i++) { double a = w * (0.05 + i * 0.23) + Math.Sin(t * 0.21 + i * 1.7) * 26, b = 26 + 18 * Math.Sin(t * 0.33 + i * 2.1) + w * 0.03, lean = h * 0.35; g.DrawGeometry(ray, null, Shape(true, P(a, -4), P(a, -4), P(a - lean, h), P(a - lean, h), P(a - lean, h), P(a - lean + b * 2.4, h), P(a - lean + b * 2.4, h), P(a - lean + b * 2.4, h), P(a + b, -4), P(a + b, -4))); }
            if (!Small) foreach (double[] f in school)
            {
                double fx = ((f[0] + t * f[3]) % 1.2 + 1.2) % 1.2 * w - w * 0.1, fy = f[1] * h + Math.Sin(t * 0.8 + f[0] * 9) * 4, k = f[2], dir = Math.Sign(f[3]), wag = Math.Sin(t * 7 + f[0] * 20) * k * 0.18;
                g.DrawEllipse(shy, null, P(fx, fy), k, k * 0.48); g.DrawGeometry(shy, null, Shape(true, P(fx - dir * k * 0.7, fy), P(fx - dir * k, fy), P(fx - dir * k * 1.4, fy - k * 0.5 + wag), P(fx - dir * k * 1.7, fy - k * 0.55 + wag), P(fx - dir * k * 1.45, fy + wag), P(fx - dir * k * 1.45, fy + wag), P(fx - dir * k * 1.7, fy + k * 0.55 + wag), P(fx - dir * k * 1.3, fy + k * 0.4), P(fx - dir * k, fy), P(fx - dir * k * 0.7, fy)));
            }
            double floor = h - Math.Min(46, h * 0.16);
            g.DrawGeometry(far, null, Shape(true, P(0, floor - 12), P(w * 0.2, floor - 34), P(w * 0.34, floor + 4), P(w * 0.52, floor - 10), P(w * 0.7, floor - 26), P(w * 0.86, floor - 24), P(w, floor), P(w, h), P(w, h), P(w, h), P(0, h), P(0, h), P(0, h)));
            for (int i = 0; i < 7; i++) { double wx = w * (i < 4 ? 0.035 + i * 0.026 : 0.87 + (i - 4) * 0.035), tall = h * (0.16 + 0.055 * ((i * 5) % 4)), a = Math.Sin(t * 0.9 + i * 0.8) * 9, b = 4.5; g.DrawGeometry(i % 2 == 0 ? weed : weed2, null, Shape(true, P(wx - b, h), P(wx - b + a * 0.2, h - tall * 0.4), P(wx - b - a * 0.5, h - tall * 0.7), P(wx + a, h - tall), P(wx + b - a * 0.4, h - tall * 0.65), P(wx + b + a * 0.4, h - tall * 0.35), P(wx + b, h), P(wx + b, h), P(wx - b, h), P(wx - b, h))); }
            g.DrawGeometry(near, null, Shape(true, P(0, floor + 12), P(w * 0.18, floor + 2), P(w * 0.3, floor + 30), P(w * 0.5, floor + 20), P(w * 0.68, floor + 10), P(w * 0.8, floor + 28), P(w, floor + 14), P(w, h), P(w, h), P(w, h), P(0, h), P(0, h), P(0, h)));
            foreach (double[] b in bubbles) { double up = ((b[1] + t * b[3]) % 1 + 1) % 1, by = h * (1.04 - up * 1.1), bx = b[0] * w + Math.Sin(t * 1.3 + b[4]) * 7; g.DrawEllipse(air, rim, P(bx, by), b[2] * (0.6 + up * 0.5), b[2] * (0.6 + up * 0.5)); }

            // Where the fish wants to be. It drifts there, so nothing ever jumps.
            double big = Math.Min(170, Math.Max(54, h * (Small ? 0.46 : 0.40))), barH = Small ? 30 : 40, left = Small ? 12 : 28, wide = w - 2 * left, barY = h - (Small ? 44 : 74), tx, ty, ts; bool asleep = Mood == Mood.Asleep;
            double mid = Small ? 0.76 : w > 560 ? 0.72 : 0.68;
            if (asleep) { tx = w * (Small ? 0.85 : mid); ty = h * (Small ? 0.72 : 0.60) + Math.Sin(t * 0.9) * 4; ts = big; }
            else { tx = w * mid + Math.Sin(t * 0.55) * w * (Small ? 0.08 : 0.15); ty = h * 0.50 + Math.Sin(t * 0.8) * h * 0.10; ts = big * 0.92; if (Math.Abs(Math.Cos(t * 0.55)) > 0.12) turn += ((Math.Cos(t * 0.55) > 0 ? -1 : 1) - turn) * slow * 1.6; }
            if (reeling || reel > 0.6) { if (s.Fish) { double nx = left + s.FishX * wide; if (hooked && Math.Abs(nx - x) > 1.5) turn += ((nx > x ? -1 : 1) - turn) * swift * 0.4; hooked = true; tx = nx; } else tx = x; ty = barY + barH / 2; ts = barH * 1.5; } else hooked = false;
            if (!placed) { x = tx; y = ty; size = ts; placed = true; } double pull = reel > 0.85 ? swift : reeling ? slow * 2.6 : slow; x += (tx - x) * pull; y += (ty - y) * pull; size += (ts - size) * slow * 2;

            if (Running) { double hx = x - turn * size * 0.30, hy = y + size * 0.12, from = w * 0.42 + Math.Sin(t * 0.4) * 8; g.PushOpacity(0.35 + reel * 0.65); if (reel < 0.5) { hx = from + Math.Sin(t * 0.7) * 10; hy = h * 0.40 + Math.Sin(t * 1.1) * 5; } g.DrawGeometry(null, line, Shape(false, P(from, -4), P(from, h * 0.15), P(hx + 6, hy - h * 0.2), P(hx, hy))); if (reel < 0.5) g.DrawGeometry(null, hook, Shape(false, P(hx, hy), P(hx + 1, hy + 18), P(hx - 13, hy + 18), P(hx - 11, hy + 8))); g.Pop(); }
            if (reel > 0.02)
            {
                g.PushOpacity(Math.Min(1, reel * 1.4)); Rect tr = new Rect(left, barY, wide, barH); g.DrawRoundedRectangle(track, edge, tr, barH / 2, barH / 2);
                if (s.Bar) { barL += (s.BarL - barL) * swift; barR += (s.BarR - barR) * swift; } double bl = left + Math.Max(0, barL) * wide, bw = Math.Max(10, (Math.Min(1, barR) - Math.Max(0, barL)) * wide); bool inside = !s.Fish || s.FishX >= s.BarL && s.FishX <= s.BarR;
                Rect br = new Rect(Math.Min(bl, left + wide - 10), barY + 5, bw, barH - 10); double rr = Math.Min((barH - 10) / 2, bw / 2); Brush c = inside ? good : bad; g.PushOpacity(0.25); g.DrawRoundedRectangle(c, null, Rect.Inflate(br, 4, 4), rr + 4, rr + 4); g.Pop(); g.DrawRoundedRectangle(c, null, br, rr, rr); g.Pop();
            }
            double since = now - burst, hop = since < 0.9 ? Math.Sin(since / 0.9 * Math.PI) * h * 0.13 : 0, sway = Math.Sin(t * (asleep ? 1.6 : reeling ? 13 : 5.5)); if (since < 1.1) for (int i = 0; i < 14; i++) { double a = i * Math.PI / 7 + 0.3, d = size * (0.4 + since * 0.9), q = Math.Max(0, 1 - since / 1.1); g.PushOpacity(q); g.DrawEllipse(air, rim, P(x + Math.Cos(a) * d, y - hop + Math.Sin(a) * d * 0.8 - since * 24), 3 + i % 3 * 2, 3 + i % 3 * 2); g.Pop(); }
            double face = turn < 0 ? Math.Min(-0.25, turn) : Math.Max(0.25, turn); g.PushTransform(new TranslateTransform(x, y - hop)); g.PushTransform(new RotateTransform(asleep ? Math.Sin(t * 0.9) * 2 : since < 0.9 ? Math.Sin(since / 0.9 * Math.PI * 2) * 14 : Math.Sin(t * 1.1) * 4)); g.PushTransform(new ScaleTransform(face, 1)); g.DrawImage(Fish(Mood, sway), new Rect(-size / 2, -size / 2, size, size)); g.Pop(); g.Pop(); g.Pop();
            if (asleep) for (int i = 0; i < 3; i++) { double q = ((t * 0.28 + i / 3.0) % 1); g.PushOpacity(Math.Sin(q * Math.PI) * 0.8); g.DrawText(new FormattedText("z", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Sea.Font, FontStyles.Italic, FontWeights.SemiBold, FontStretches.Normal), size * (0.10 + q * 0.09), Sea.Text), P(x + size * (0.05 + q * 0.22), y - size * (0.40 + q * 0.42))); g.Pop(); }
            g.DrawRectangle(shade, null, new Rect(0, 0, w, h * 0.62)); g.Pop();
        }
    }
}

// Cards beside each other when there is room, below each other when there is not.
class Columns : Panel
{
    const double Gap = 16; int count = 1; double each;
    double[] Fill(bool place)
    {
        double[] at = new double[count]; foreach (UIElement c in InternalChildren) { int k = 0; for (int i = 1; i < count; i++) if (at[i] < at[k] - 1) k = i; if (place) c.Arrange(new Rect(k * (each + Gap), at[k], each, c.DesiredSize.Height)); at[k] += c.DesiredSize.Height + Gap; } return at;
    }
    protected override Size MeasureOverride(Size room)
    {
        double w = double.IsInfinity(room.Width) ? 600 : room.Width; count = w >= 760 && InternalChildren.Count > 1 ? 2 : 1; each = Math.Max(0, (w - Gap * (count - 1)) / count); foreach (UIElement c in InternalChildren) c.Measure(new Size(each, double.PositiveInfinity));
        double most = 0; foreach (double d in Fill(false)) most = Math.Max(most, d); return new Size(w, Math.Max(0, most - Gap));
    }
    protected override Size ArrangeOverride(Size s) { each = Math.Max(0, (s.Width - Gap * (count - 1)) / count); Fill(true); return s; }
}

// The wheel glides instead of jumping.
class Glide : ScrollViewer
{
    public static readonly DependencyProperty At = DependencyProperty.Register("At", typeof(double), typeof(Glide), new PropertyMetadata(0.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs e) { ((Glide)o).ScrollToVerticalOffset((double)e.NewValue); })); double goal; DateTime when;
    public Glide() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto; HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; Focusable = false; }
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) { if ((DateTime.Now - when).TotalMilliseconds > 400) goal = VerticalOffset; when = DateTime.Now; goal = Math.Max(0, Math.Min(ScrollableHeight, goal - e.Delta * 0.8)); Sea.Go(this, At, VerticalOffset, goal, 260); e.Handled = true; }
}

// A group of settings: a heading and a card with rows.
class Group : StackPanel
{
    readonly StackPanel rows = new StackPanel();
    public Group(string name) { TextBlock t = Sea.Say(name, 13, Sea.Muted, true); t.Margin = new Thickness(4, 0, 0, 8); Children.Add(t); Border b = new Border(); b.Background = Sea.Card; b.CornerRadius = new CornerRadius(16); b.Child = rows; Children.Add(b); }
    void Put(FrameworkElement row) { if (rows.Children.Count > 0) { Rectangle l = new Rectangle(); l.Height = 1; l.Fill = Sea.Line; l.Margin = new Thickness(16, 0, 16, 0); rows.Children.Add(l); } row.Margin = new Thickness(16, 10, 16, 10); rows.Children.Add(row); }
    static StackPanel Words(string name, string about) { StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(0, 0, 14, 0); s.Children.Add(Sea.Say(name, 14, Sea.Text, false)); if (about != "") { TextBlock t = Sea.Say(about, 12.5, Sea.Muted, false); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); } return s; }
    public void Add(string name, string about, FrameworkElement c) { DockPanel d = new DockPanel(); d.MinHeight = 34; DockPanel.SetDock(c, Dock.Right); c.VerticalAlignment = VerticalAlignment.Center; if (AutomationProperties.GetName(c) == "") AutomationProperties.SetName(c, name); d.Children.Add(c); d.Children.Add(Words(name, about)); Put(d); }
    public void Wide(string name, string about, FrameworkElement c) { StackPanel s = new StackPanel(); if (name != "") { StackPanel n = Words(name, about); n.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(n); } s.Children.Add(c); Put(s); }
    public TextBlock Value(string name, string about = "") { TextBlock t = Sea.Say("-", 14, Sea.Text, true); t.TextAlignment = TextAlignment.Right; t.MaxWidth = 230; Add(name, about, t); return t; }
}

// Two choices with a slider under the chosen one.
class Pair : Grid
{
    readonly TranslateTransform slide = new TranslateTransform(); readonly Border thumb = new Border(); readonly string[] names; readonly RadioButton[] parts = new RadioButton[2]; public event Action Changed; int at;
    public Pair(ResourceDictionary styles, string[] names, int start)
    {
        this.names = names; at = start; Width = 190; Height = 36; Border back = new Border(); back.Background = Sea.Field; back.CornerRadius = new CornerRadius(12); Children.Add(back);
        thumb.Background = Sea.Of("#345371"); thumb.CornerRadius = new CornerRadius(9); thumb.HorizontalAlignment = HorizontalAlignment.Left; thumb.Margin = new Thickness(3); thumb.Width = 92; thumb.RenderTransform = slide; Children.Add(thumb); slide.X = start * 92;
        UniformGrid u = new UniformGrid(); u.Columns = 2; Children.Add(u); for (int i = 0; i < 2; i++) { int k = i; RadioButton r = parts[i] = new RadioButton(); r.Style = (Style)styles["Part"]; r.Content = names[i]; r.IsChecked = i == start; r.Checked += delegate { at = k; Sea.Go(slide, TranslateTransform.XProperty, double.NaN, k * 92, 220); if (Changed != null) Changed(); }; u.Children.Add(r); }
    }
    public string Choice { get { return names[at]; } }
}

// A number with minus and plus. Type it, click, hold a button down, turn the wheel, or use the arrow keys.
class Step : Border
{
    readonly int min, max, step; readonly string unit, zero; int value; public readonly TextBox Box = new TextBox(); public event Action Changed;
    public Step(ResourceDictionary styles, int min, int max, int step, int start, string unit, string zero)
    {
        this.min = min; this.max = max; this.step = step; this.unit = unit; this.zero = zero; value = Math.Max(min, Math.Min(max, start)); Width = 190; Height = 36; Background = Sea.Field; CornerRadius = new CornerRadius(12); DockPanel d = new DockPanel(); Child = d;
        for (int s = -1; s <= 1; s += 2) { int side = s; RepeatButton b = new RepeatButton(); b.Style = (Style)styles["Soft"]; b.Background = Brushes.Transparent; b.Padding = new Thickness(0); b.Width = 38; b.Delay = 400; b.Interval = 55; b.Focusable = false; Path i = new Path(); i.Data = Geometry.Parse(s < 0 ? "M0,5 H10" : "M0,5 H10 M5,0 V10"); i.Stroke = Sea.Text; i.StrokeThickness = 1.6; i.StrokeStartLineCap = i.StrokeEndLineCap = PenLineCap.Round; i.Width = i.Height = 10; b.Content = i; b.Click += delegate { Take(Next(side)); }; DockPanel.SetDock(b, s < 0 ? Dock.Left : Dock.Right); AutomationProperties.SetName(b, s < 0 ? "Less" : "More"); d.Children.Add(b); }
        Box.Tag = "number"; Box.MaxLength = Math.Max(5, max.ToString().Length); Box.FontSize = 14; d.Children.Add(Box); Show();
        Box.GotKeyboardFocus += delegate { Box.Text = value.ToString(); Box.Dispatcher.BeginInvoke((Action)Box.SelectAll); }; Box.LostKeyboardFocus += delegate { Typed(); Show(); }; Box.PreviewTextInput += delegate(object o, TextCompositionEventArgs e) { foreach (char c in e.Text) if (c < '0' || c > '9') e.Handled = true; };
        Box.TextChanged += delegate { int v; if (Box.IsKeyboardFocused && int.TryParse(Box.Text, out v) && v >= min && v <= max) Set(v); };
        Box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Up || e.Key == Key.Down) { Take(Next(e.Key == Key.Up ? 1 : -1)); e.Handled = true; } else if (e.Key == Key.Enter) { Typed(); Box.Text = value.ToString(); } };
        PreviewMouseWheel += delegate(object o, MouseWheelEventArgs e) { if (Box.IsKeyboardFocused) { Take(Next(Math.Sign(e.Delta))); e.Handled = true; } };
    }
    public int Value { get { return value; } }
    int Next(int side) { return side > 0 && value == min && min % step != 0 ? (min / step + 1) * step : value + side * step; } // 1, 10, 20 and not 1, 11, 21
    void Typed() { int v; if (int.TryParse(Box.Text, out v)) Set(v); }
    void Show() { Box.Text = value == 0 && zero != "" ? char.ToUpper(zero[0]) + zero.Substring(1) : (value + " " + unit).Trim(); }
    void Take(int v) { Set(v); if (Box.IsKeyboardFocused) Box.Text = value.ToString(); else Show(); }
    void Set(int v) { v = Math.Max(min, Math.Min(max, v)); if (v == value) return; value = v; if (Changed != null) Changed(); }
}

class MainForm : Window
{
    public new const string Title = "Coconet Free"; const string Kind = "Free";
    static readonly string[] Titles = { "Fishing", "Casting", "Reeling", "Extras", "Setup", "Settings" };
    static string Icon1(string name)
    {
        if (name == "Fishing") return "M3,18 C5,10 8,4 14,2 V11 M11.5,14 A2.5,2.5 0 1 1 16.5,14 A2.5,2.5 0 1 1 11.5,14 M5.6,11 L8.6,12.4";
        if (name == "Casting") return "M10,1.5 V5 M5,10 A5,5 0 1 1 15,10 A5,5 0 1 1 5,10 H15 M2,17 Q6,19.5 10,17.5 T18,17";
        if (name == "Reeling") return "M3.5,6.5 H16.5 A2.5,2.5 0 0 1 19,9 V11 A2.5,2.5 0 0 1 16.5,13.5 H3.5 A2.5,2.5 0 0 1 1,11 V9 A2.5,2.5 0 0 1 3.5,6.5 M7,6.5 V13.5 M13,6.5 V13.5 M10,3 V17";
        if (name == "Extras") return "M11.5,1.5 L4,11.5 H9.5 L8.5,18.5 L16,8.5 H10.5 Z";
        if (name == "Setup") return "M1.5,4.5 L3,6 L6,2.5 M9,4.5 H18.5 M1.5,10.5 L3,12 L6,8.5 M9,10.5 H18.5 M1.5,16.5 L3,18 L6,14.5 M9,16.5 H18.5";
        return "M2,4 H10.5 M15.5,4 H18 M10.5,4 A2.5,2.5 0 1 1 15.5,4 A2.5,2.5 0 1 1 10.5,4 M2,10 H4 M9,10 H18 M4,10 A2.5,2.5 0 1 1 9,10 A2.5,2.5 0 1 1 4,10 M2,16 H10.5 M15.5,16 H18 M10.5,16 A2.5,2.5 0 1 1 15.5,16 A2.5,2.5 0 1 1 10.5,16";
    }

    Config cfg = Config.Load(); readonly Worker worker = new Worker(); readonly ResourceDictionary styles = Sea.Styles(); readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Grid root = new Grid(), body = new Grid(), menu = new Grid(); readonly ColumnDefinition side = new ColumnDefinition(); readonly FrameworkElement[] pages = new FrameworkElement[Titles.Length]; readonly RadioButton[] nav = new RadioButton[Titles.Length]; readonly TextBlock[] navText = new TextBlock[Titles.Length];
    readonly TranslateTransform pill = new TranslateTransform(); readonly Border mark = new Border(); readonly StackPanel brand = new StackPanel(), brandText = new StackPanel(); readonly Scene scene = new Scene();
    readonly ToggleButton passive = new ToggleButton(); readonly Button start = new Button(), watch = new Button(), calib = new Button(), grow = new Button(); readonly TextBlock startText = Sea.Say("Start", 15, null, true), startKey = Sea.Say("", 12, null, true), calibText = Sea.Say("Calibrate", 13, Sea.Text, true);
    readonly TextBlock phase = Sea.Say("", 30, Sea.Text, true), rod = Sea.Say("", 14, Sea.Of("#CFE3EE"), false), more = Sea.Say("", 13.5, Sea.Of("#CFE3EE"), false), trick = Sea.Say("", 13, Sea.Of("#08222A"), true), tally = Sea.Say("", 13, Sea.Muted, false); readonly Border trickBox = new Border(); TextBlock power, lockSaid, petSaid, keySaid; Button ready; WrapPanel actions; int prepared;
    readonly TextBlock[] stats = new TextBlock[4], statNames = new TextBlock[4]; readonly UniformGrid tiles = new UniformGrid(); readonly Grid fishing = new Grid(), buttons = new Grid(); readonly StackPanel over = new StackPanel();
    readonly Button[] keys = new Button[4]; int waiting = -1; readonly bool[] held = { true, true, true, true }; readonly DispatcherTimer timer = new DispatcherTimer(), listen = new DispatcherTimer(DispatcherPriority.Input);
    double row = 46; // the height of one line in the menu
    string note = ""; bool calibrating, asking, small, busy; int hadCaught, hadLost, open; double moodUntil; Mood mood; Rect full = Rect.Empty, tiny = Rect.Empty;
    volatile Release newer; // found on the website, not shown yet

    public MainForm()
    {
        Hotkey.Tidy(cfg); worker.Cfg = cfg; base.Title = Title; Background = Sea.Back; Foreground = Sea.Text; FontFamily = Sea.Font; FontSize = 14; UseLayoutRounding = true; Resources = styles; MinWidth = 300; MinHeight = 190; Focusable = true; FocusVisualStyle = null;
        D.Icon ico = Art.AppIcon(); if (ico != null) Icon = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        WindowChrome wc = new WindowChrome(); wc.CaptionHeight = 38; wc.ResizeBorderThickness = new Thickness(6); wc.GlassFrameThickness = new Thickness(0, 0, 0, 1); wc.CornerRadius = new CornerRadius(0); wc.UseAeroCaptionButtons = false; WindowChrome.SetWindowChrome(this, wc);
        Rect desk = SystemParameters.WorkArea; WindowStartupLocation = WindowStartupLocation.Manual; Width = Math.Min(cfg.WinW > 0 ? cfg.WinW : 940, desk.Width); Height = Math.Min(cfg.WinH > 0 ? cfg.WinH : 620, desk.Height);
        bool seen = cfg.WinW > 0 && cfg.WinX > SystemParameters.VirtualScreenLeft - Width + 120 && cfg.WinX < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 120 && cfg.WinY >= SystemParameters.VirtualScreenTop - 8 && cfg.WinY < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80;
        Left = seen ? cfg.WinX : desk.Left + (desk.Width - Width) / 2; Top = seen ? cfg.WinY : desk.Top + (desk.Height - Height) / 2; full = new Rect(Left, Top, Width, Height);

        Content = root; root.Background = Sea.Back; root.ColumnDefinitions.Add(side); root.ColumnDefinitions.Add(new ColumnDefinition()); BuildMenu(); Grid.SetColumn(body, 1); root.Children.Add(body); BuildFishing(); BuildSettings(); BuildCaption();
        for (int i = 0; i < pages.Length; i++) { pages[i].Visibility = Visibility.Collapsed; pages[i].RenderTransform = new TranslateTransform(); body.Children.Add(pages[i]); }
        SizeChanged += delegate { Fit(); }; StateChanged += delegate { root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0); Fit(); }; LocationChanged += delegate { Remember(); };
        Activated += delegate { scene.Active = true; }; Deactivated += delegate { scene.Active = false; StopWaiting(); }; MouseDown += delegate { StopWaiting(); Focus(); }; PreviewKeyDown += TakeKey;
        nav[0].IsChecked = true; Fit(); timer.Interval = TimeSpan.FromMilliseconds(50); timer.Tick += delegate { RefreshUi(); }; timer.Start(); RefreshUi(); listen.Interval = TimeSpan.FromMilliseconds(20); listen.Tick += delegate { Listen(); }; listen.Start();
        Loaded += delegate { Sea.Go(root, OpacityProperty, 0, 1, 350);
            if (cfg.Updates != "Off") ThreadPool.QueueUserWorkItem(delegate { newer = Updater.Find(); });
            if (cfg.Discord != "Off" && Array.IndexOf(Environment.GetCommandLineArgs(), "--updated") < 0) ThreadPool.QueueUserWorkItem(delegate { Web.Open(Shop.Discord); }); // not after a restart or an update: it was opened a moment ago
        };
    }

    // --- the parts of the window

    static Path Drawn(string data, double size) { Path p = new Path(); p.Data = Geometry.Parse(data); p.StrokeThickness = 1.6; p.StrokeLineJoin = PenLineJoin.Round; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.Width = p.Height = size; return p; }

    void BuildMenu()
    {
        Border back = new Border(); back.Background = Sea.Side; back.Child = menu; root.Children.Add(back); RowDefinition top = new RowDefinition(); top.Height = GridLength.Auto; menu.RowDefinitions.Add(top); menu.RowDefinitions.Add(new RowDefinition());
        brand.Orientation = Orientation.Horizontal; brand.Margin = new Thickness(16, 18, 0, 20); Image fish = new Image(); fish.Width = fish.Height = 34; fish.Source = Picture(96); brand.Children.Add(fish); brandText.Margin = new Thickness(10, 0, 0, 0); brandText.VerticalAlignment = VerticalAlignment.Center; brandText.Children.Add(Sea.Say("Coconet", 17, Sea.Text, true)); TextBlock kind = Sea.Say(Kind, 12, Kind == "Plus" ? Sea.Coral : Sea.Muted, true); kind.Margin = new Thickness(0, -3, 0, 0); brandText.Children.Add(kind); brand.Children.Add(brandText); menu.Children.Add(brand);
        Grid list = new Grid(); list.Margin = new Thickness(10, 0, 10, 10); Grid.SetRow(list, 1); menu.Children.Add(list); mark.Height = 42; mark.VerticalAlignment = VerticalAlignment.Top; mark.CornerRadius = new CornerRadius(12); mark.Background = Sea.Field; mark.RenderTransform = pill; Border stripe = new Border(); stripe.Width = 3; stripe.Height = 18; stripe.CornerRadius = new CornerRadius(2); stripe.Background = Sea.Coral; stripe.HorizontalAlignment = HorizontalAlignment.Left; mark.Child = stripe; list.Children.Add(mark);
        StackPanel items = new StackPanel(); list.Children.Add(items);
        for (int i = 0; i < Titles.Length; i++)
        {
            int k = i; RadioButton r = nav[i] = new RadioButton(); r.Style = (Style)styles["Nav"]; r.Height = 42; r.Margin = new Thickness(0, 0, 0, 4); r.GroupName = "nav"; StackPanel c = new StackPanel(); c.Orientation = Orientation.Horizontal; Path p = Drawn(Icon1(Titles[i]), 20); p.SetBinding(Shape.StrokeProperty, Bind(r)); c.Children.Add(p);
            navText[i] = Sea.Say(Titles[i], 14, null, false); navText[i].Margin = new Thickness(12, 0, 0, 0); navText[i].VerticalAlignment = VerticalAlignment.Center; navText[i].SetBinding(TextBlock.ForegroundProperty, Bind(r)); c.Children.Add(navText[i]); r.Content = c; AutomationProperties.SetName(r, Titles[i]); r.Checked += delegate { Open(k); }; items.Children.Add(r);
        }
    }
    static System.Windows.Data.Binding Bind(object from) { System.Windows.Data.Binding b = new System.Windows.Data.Binding("Foreground"); b.Source = from; return b; }
    static BitmapSource Picture(int size) { using (D.Bitmap b = Art.IconPicture(size)) using (System.IO.MemoryStream m = new System.IO.MemoryStream()) { b.Save(m, D.Imaging.ImageFormat.Png); m.Position = 0; return BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); } }

    void BuildCaption()
    {
        StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.HorizontalAlignment = HorizontalAlignment.Right; s.VerticalAlignment = VerticalAlignment.Top; s.Margin = new Thickness(0, 4, 5, 0); Grid.SetColumnSpan(s, 2); string[] icons = { "M0,5 H10", "M0.5,0.5 H9.5 V9.5 H0.5 Z", "M0,0 L10,10 M10,0 L0,10" }, names = { "Minimize", "Maximize", "Close" };
        for (int i = 0; i < 3; i++) { int k = i; Button b = i == 1 ? grow : new Button(); b.Style = (Style)styles["Soft"]; b.Background = Brushes.Transparent; b.Padding = new Thickness(0); b.Width = 38; b.Height = 30; b.Focusable = false; Path p = Drawn(icons[i], 10); p.Stroke = Sea.Text; p.StrokeThickness = 1.2; b.Content = p; AutomationProperties.SetName(b, names[i]); WindowChrome.SetIsHitTestVisibleInChrome(b, true); b.Click += delegate { if (k == 0) WindowState = WindowState.Minimized; else if (k == 2) Close(); else if (small) Expand(); else WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }; s.Children.Add(b); }
        root.Children.Add(s);
    }

    void BuildFishing()
    {
        pages[0] = fishing; for (int i = 0; i < 3; i++) { RowDefinition r = new RowDefinition(); if (i > 0) r.Height = GridLength.Auto; fishing.RowDefinitions.Add(r); }
        scene.Look = delegate { return worker.Last; }; fishing.Children.Add(scene); over.VerticalAlignment = VerticalAlignment.Top; over.HorizontalAlignment = HorizontalAlignment.Left; fishing.Children.Add(over); over.Children.Add(phase); rod.Margin = new Thickness(1, 2, 0, 0); over.Children.Add(rod); more.Margin = new Thickness(1, 6, 0, 0); more.MaxWidth = 340; over.Children.Add(more);
        trickBox.Background = Sea.Aqua; trickBox.CornerRadius = new CornerRadius(11); trickBox.Padding = new Thickness(11, 3, 11, 4); trickBox.Margin = new Thickness(0, 9, 0, 0); trickBox.HorizontalAlignment = HorizontalAlignment.Left; trickBox.Child = trick; trickBox.Visibility = Visibility.Collapsed; over.Children.Add(trickBox); AutomationProperties.SetLiveSetting(phase, AutomationLiveSetting.Polite);
        Grid.SetRow(tiles, 1); fishing.Children.Add(tiles); string[] n = { "Caught", "Lost", "Per hour", "Bar width" }; for (int i = 0; i < 4; i++) { Border b = new Border(); b.Background = Sea.Card; b.CornerRadius = new CornerRadius(16); b.Padding = new Thickness(16, 10, 16, 12); b.Margin = new Thickness(5, 0, 5, 10); StackPanel s = new StackPanel(); stats[i] = Sea.Say("0", 25, i == 0 ? Sea.Aqua : Sea.Text, true); stats[i].RenderTransformOrigin = new Point(0, 0.6); stats[i].RenderTransform = new ScaleTransform(); s.Children.Add(stats[i]); s.Children.Add(statNames[i] = Sea.Say(n[i], 12.5, Sea.Muted, false)); b.Child = s; tiles.Children.Add(b); }
        Grid.SetRow(buttons, 2); fishing.Children.Add(buttons); for (int i = 0; i < 4; i++) { ColumnDefinition c = new ColumnDefinition(); if (i > 0) c.Width = GridLength.Auto; buttons.ColumnDefinitions.Add(c); }
        start.Style = (Style)styles["Main"]; start.Height = 46; StackPanel t = new StackPanel(); t.Orientation = Orientation.Horizontal; startText.Foreground = startKey.Foreground = Sea.Of("#2B1420"); t.Children.Add(startText); Border kb = new Border(); kb.Background = Sea.Of("#2B1420", 0.16); kb.CornerRadius = new CornerRadius(6); kb.Padding = new Thickness(7, 1, 7, 2); kb.Margin = new Thickness(10, 1, 0, 0); kb.VerticalAlignment = VerticalAlignment.Center; kb.Child = startKey; t.Children.Add(kb); start.Content = t; start.Click += delegate { Toggle(false); }; buttons.Children.Add(start);
        passive.Style = (Style)styles["Chip"]; passive.Content = "Passive"; passive.Height = double.NaN; passive.MinWidth = 90; passive.Margin = new Thickness(10, 0, 0, 0); passive.FontWeight = FontWeights.SemiBold; passive.IsChecked = cfg.Passive == "On"; passive.ToolTip = "You cast and shake yourself. The macro only reels, once a fish is on the hook."; passive.Click += delegate { cfg.Passive = passive.IsChecked == true ? "On" : "Off"; SaveCfg(); }; Grid.SetColumn(passive, 1); buttons.Children.Add(passive);
        watch.Style = (Style)styles["Soft"]; watch.MinWidth = 130; watch.Margin = new Thickness(10, 0, 0, 0); watch.FontWeight = FontWeights.SemiBold; watch.ToolTip = "Shows what the macro sees, without clicking anything"; watch.Click += delegate { Toggle(true); }; Grid.SetColumn(watch, 2); buttons.Children.Add(watch); tally.VerticalAlignment = VerticalAlignment.Center; tally.Margin = new Thickness(12, 0, 4, 0); Grid.SetColumn(tally, 3); buttons.Children.Add(tally);
    }

    Columns NewPage(int i, string about)
    {
        Glide g = new Glide(); g.Margin = new Thickness(0, 38, 4, 6); StackPanel s = new StackPanel(); s.MaxWidth = 1500; s.Margin = new Thickness(26, 6, 18, 22); TextBlock t = Sea.Say(Titles[i], 30, Sea.Text, true); s.Children.Add(t); TextBlock a = Sea.Say(about, 14, Sea.Muted, false); a.Margin = new Thickness(1, 2, 0, 20); s.Children.Add(a); Columns c = new Columns(); s.Children.Add(c); g.Content = s; pages[i] = g; return c;
    }
    static Group NewGroup(Columns c, string name) { Group g = new Group(name); c.Children.Add(g); return g; }
    Button Soft(string text) { Button b = new Button(); b.Style = (Style)styles["Soft"]; b.Height = 36; b.Width = 190; b.FontSize = 13; b.FontWeight = FontWeights.SemiBold; b.Content = text; return b; }

    void Num(Group g, string name, string about, string field, int min, int max, int step, string unit, string zero) { FieldInfo f = typeof(Config).GetField(field); Step n = new Step(styles, min, max, step, (int)f.GetValue(cfg), unit, zero); n.Changed += delegate { f.SetValue(cfg, n.Value); }; AutomationProperties.SetName(n.Box, name); g.Add(name, about, n); }
    CheckBox Flip(Group g, string name, string about, string field) { FieldInfo f = typeof(Config).GetField(field); CheckBox c = new CheckBox(); c.Style = (Style)styles["Flip"]; c.IsChecked = (string)f.GetValue(cfg) == "On"; c.Click += delegate { f.SetValue(cfg, c.IsChecked == true ? "On" : "Off"); }; g.Add(name, about, c); return c; }
    // A switch, with a number beside it while it is on.
    void FlipNum(Group g, string name, string about, string field, string number, int min, int max, int step, string unit)
    {
        FieldInfo f = typeof(Config).GetField(field), v = typeof(Config).GetField(number); CheckBox c = new CheckBox(); c.Style = (Style)styles["Flip"]; c.IsChecked = (string)f.GetValue(cfg) == "On"; c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, name);
        Step n = new Step(styles, min, max, step, (int)v.GetValue(cfg), unit, ""); n.Width = 150; n.Margin = new Thickness(0, 0, 14, 0); n.Changed += delegate { v.SetValue(cfg, n.Value); }; AutomationProperties.SetName(n.Box, name + ", " + unit); n.Visibility = c.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        c.Click += delegate { bool on = c.IsChecked == true; f.SetValue(cfg, on ? "On" : "Off"); n.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) Sea.Go(n, OpacityProperty, 0, 1, 220); };
        StackPanel both = new StackPanel(); both.Orientation = Orientation.Horizontal; both.Children.Add(n); both.Children.Add(c); g.Add(name, about, both);
    }
    void Two(Group g, string name, string about, string field, string a, string b) { FieldInfo f = typeof(Config).GetField(field); Pair p = new Pair(styles, new string[] { a, b }, (string)f.GetValue(cfg) == b ? 1 : 0); p.Changed += delegate { f.SetValue(cfg, p.Choice); }; g.Add(name, about, p); }
    ToggleButton Chip(string name, bool on) { ToggleButton b = new ToggleButton(); b.Style = (Style)styles["Chip"]; b.Content = name; b.IsChecked = on; return b; }
    WrapPanel One(Group g, string name, string about, string field, string[] choices)
    {
        FieldInfo f = typeof(Config).GetField(field); WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 0, 0, -7); foreach (string c in choices) { string me = c; ToggleButton b = Chip(c, (string)f.GetValue(cfg) == c); b.Click += delegate { f.SetValue(cfg, me); foreach (ToggleButton o in w.Children) o.IsChecked = o == b; }; w.Children.Add(b); } g.Wide(name, about, w); return w;
    }

    void BuildSettings()
    {
        int end = Titles.Length - 1; Columns c = NewPage(1, "How the line goes out, and how it shakes."); Group g = NewGroup(c, "Cast");
        Two(g, "Mode", "Regular is quicker. Perfect waits for a full bar.", "CastMode", "Regular", "Perfect"); Num(g, "Extra hold", "Only for Regular", "FastExtraMs", 0, 1000, 10, "ms", ""); Num(g, "Recast without a bite", "", "BiteTimeoutSec", 5, 300, 5, "sec", "");
        g = NewGroup(c, "Shake"); Two(g, "Mode", "Click finds the button and clicks it. Navigation just presses Enter.", "ShakeMode", "Click", "Navigation"); Num(g, "Pause between shakes", "", "ShakePauseMs", 0, 2000, 10, "ms", "");
        c = NewPage(2, "The bar, the rod and the areas on the screen."); g = NewGroup(c, "Reel"); Two(g, "Click delay", "Automatic measures how fast this PC is, so slow laptops steer well too.", "Delay", "Automatic", "Manual"); Num(g, "Delay", "Only for Manual", "InputDelayMs", 0, 300, 2, "ms", ""); Num(g, "Wait after a reel", "", "RecastMs", 0, 15000, 50, "ms", "");
        g = NewGroup(c, "Position"); Two(g, "Calibration", "Automatic fits most screens.", "Calibration", "Automatic", "Manual"); calib.Style = (Style)styles["Soft"]; calib.Height = 36; calib.Width = 190; calib.Content = calibText; calib.Click += delegate { Calibrate(); }; g.Add("Draw the areas", "Only for Manual", calib);
        g = NewGroup(c, "Rod"); Num(g, "Hotbar slot", "", "RodSlot", 0, 9, 1, "", "off"); Num(g, "Take it out again after", "", "EquipSec", 2, 60, 1, "sec", ""); g = NewGroup(c, "Black Fairy and Oppressor"); actions = One(g, "Action key", "The same key as the special action key in the game", "ActionKey", new string[] { "Shift", "Right click", "Ctrl", "Alt", "Space", "E", "F", "Q", "R" });

        c = NewPage(3, "Harpoon guns, spears, and things it does between casts."); g = NewGroup(c, "Harpoon guns and spears"); One(g, "Use one instead of your rod", "Passive: you shoot the harpoon gun, it does the pulling. Active: it also looks for fish and shoots them, from where you stand. Spear: you throw the spear, it does the left and right clicking. Off: it fishes with your rod.", "Harpoon", new string[] { "Off", "Passive", "Active", "Spear" });
        g = NewGroup(c, "Sovereign rods"); power = g.Value("Rod power"); Flip(g, "Auto recharge", "Needs the Enchant Anywhere gamepass. At 50% power it uses up Enchant Relics without a mutation until the rod is full, so stock up first.", "Recharge");
        g = NewGroup(c, "In Coconet Plus"); foreach (string[] m in new string[][] { new string[] { "Auto totem", "Keeps the weather and events you pick going" }, new string[] { "Auto aquarium", "Feeds your fish every hour and five minutes" }, new string[] { "Auto appraise", "Appraises a fish until it has the mutation you want" }, new string[] { "Auto enchant", "Enchants your rod until it has the enchant you want" }, new string[] { "Hunt alerts", "A Discord message when a hunt starts" }, new string[] { "Quest alerts", "A Discord message when your quest is done" }, new string[] { "Estimated value", "Shows about how much your catches sell for" }, new string[] { "XP and levels", "Shows the XP and levels you gain" }, new string[] { "Discord reports", "A live panel with your catches in your own channel" } }) { TextBlock plus = Sea.Say("Plus", 13, Sea.Coral, true); g.Add(m[0], m[1], plus); }

        c = NewPage(end - 1, "Check these three things in Fisch before you start."); g = NewGroup(c, "Before you start");
        lockSaid = g.Value("1. Turn off Shift Lock", "It is in your Roblox settings."); petSaid = g.Value("2. Put away companions that move you", "Nico, Little Meg, Rudolph, Hail Husky, Him, or any other companion that tugs or rams you out of place."); keySaid = g.Value("3. Set your special action key to Shift", "It is in the game's settings. If you use another key, pick the same one here under Reeling, Action key.");
        ready = Soft("Do it for me"); ready.Click += delegate { Prepare(); }; g.Add("All three at once", "Have Fisch open. It opens the menus, sets these and closes them again. Keep your hands off the mouse and keyboard until it is done, about half a minute.", ready);

        c = NewPage(end, "The app itself."); g = NewGroup(c, "General"); FlipNum(g, "Stop by itself", "After this much fishing time.", "AutoStop", "AutoStopMin", 1, 1440, 10, "min"); Flip(g, "Shrink while it runs", "A small window at the side, so it does not cover the game or the chat.", "Shrink");
        Flip(g, "Look for updates", "This is version " + Updater.Say(Updater.Now) + ".", "Updates");
        Flip(g, "Open the Discord", "Each time the app opens. News, help and Plus codes are there.", "Discord");
        g = NewGroup(c, "Hotkeys"); string[] jobs = { "Start and stop", "Restart the app", "Calibrate", "Quit at once" }; for (int i = 0; i < 4; i++) { int k = i; keys[i] = Soft(Hotkey.Name(Hotkey.Of(cfg, i))); keys[i].Click += delegate { int was = waiting; StopWaiting(); if (was != k) { waiting = k; keys[k].Content = "Press a key"; keys[k].Foreground = Sea.Coral; } }; g.Add(jobs[i], i == 0 ? "Click, then press the new key. Letters are ignored while you chat." : "", keys[i]); }
        if (Shop.BuyPage != "") { g = NewGroup(c, "More"); Button more = Soft("Get Plus"); more.Click += delegate { Web.Open(Shop.BuyPage); }; g.Add("Coconet Plus", "", more); }
    }
    static Border Field(Control inside) { Border b = new Border(); b.Width = 190; b.Height = 36; b.Background = Sea.Field; b.CornerRadius = new CornerRadius(12); b.Padding = new Thickness(10, 0, 10, 0); b.Child = inside; return b; }

    // --- size

    void Open(int which)
    {
        open = which; for (int i = 0; i < pages.Length; i++) pages[i].Visibility = i == which ? Visibility.Visible : Visibility.Collapsed; Sea.Go(pill, TranslateTransform.YProperty, double.NaN, which * row, 260);
        Sea.Go(pages[which], OpacityProperty, 0, 1, 220); Sea.Go((TranslateTransform)pages[which].RenderTransform, TranslateTransform.YProperty, 16, 0, 300);
    }

    // Lays everything out for the size the window has now.
    void Fit()
    {
        double w = ActualWidth > 0 ? ActualWidth : Width, h = ActualHeight > 0 ? ActualHeight : Height; bool was = small; small = w < 460 || h < 380; bool words = w >= 780;
        side.Width = new GridLength(small ? 0 : words ? 196 : 62); menu.Visibility = small ? Visibility.Collapsed : Visibility.Visible; brandText.Visibility = words ? Visibility.Visible : Visibility.Collapsed; brand.Margin = new Thickness(words ? 18 : 14, 18, 0, 20);
        for (int i = 0; i < nav.Length; i++) { navText[i].Visibility = words ? Visibility.Visible : Visibility.Collapsed; nav[i].Padding = new Thickness(words ? 14 : 11, 0, 0, 0); nav[i].ToolTip = words ? null : Titles[i]; }
        double fit = Math.Max(28, Math.Min(46, Math.Floor((h - 96) / nav.Length))); // a low window gets a tighter menu, so the last page stays in reach
        if (fit != row) { row = fit; mark.Height = row - 4; foreach (RadioButton r in nav) r.Height = row - 4; Sea.Go(pill, TranslateTransform.YProperty, double.NaN, open * row, 1); }
        if (small && open != 0) nav[0].IsChecked = true; scene.Small = small; tiles.Visibility = passive.Visibility = watch.Visibility = small ? Visibility.Collapsed : Visibility.Visible; tally.Visibility = small ? Visibility.Visible : Visibility.Collapsed; tiles.Columns = w - side.Width.Value < 560 ? 2 : 4; if (h < 480 && tiles.Columns == 2) tiles.Visibility = Visibility.Collapsed;
        fishing.Margin = small ? new Thickness(8, 36, 8, 8) : new Thickness(16, 42, 16, 16); scene.Margin = small ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 0, 12); tiles.Margin = new Thickness(-5, 0, -5, 2); over.Margin = small ? new Thickness(14, 9, 14, 0) : new Thickness(26, 20, 26, 0); phase.FontSize = small ? 19 : 30; rod.FontSize = small ? 12.5 : 14; more.FontSize = small ? 12 : 13.5; more.MaxWidth = small ? Math.Max(120, w - 132) : 360; start.Height = small ? 36 : 46;
        AutomationProperties.SetName(grow, small ? "Make bigger" : "Maximize"); Topmost = small;
        if (small != was) Sea.Go(fishing, OpacityProperty, 0, 1, 260); Remember();
    }
    void Remember() { if (busy || WindowState != WindowState.Normal || !IsLoaded) return; if (small) tiny = new Rect(Left, Top, Width, Height); else full = new Rect(Left, Top, Width, Height); }
    void Place(Rect r) { busy = true; Left = r.X; Top = r.Y; Width = r.Width; Height = r.Height; busy = false; }

    // The small window goes to the right side of the game, away from the chat, the shake button and the hotbar.
    void Shrink()
    {
        if (cfg.Shrink != "On" || small) return; if (WindowState != WindowState.Normal) WindowState = WindowState.Normal; Rect to = tiny;
        if (to.IsEmpty)
        {
            to = SystemParameters.WorkArea; D.Rectangle g; PresentationSource s = PresentationSource.FromVisual(this); if (s != null && Worker.GameRect(Native.FindWindow(null, "Roblox"), out g)) { Matrix m = s.CompositionTarget.TransformFromDevice; Rect q = new Rect(m.Transform(new Point(g.X, g.Y)), m.Transform(new Point(g.Right, g.Bottom))); if (q.Width > 500 && q.Height > 400) to = q; }
            to = new Rect(to.Right - 324, to.Y + to.Height * 0.24, 310, 220);
        }
        Place(to);
    }
    void Expand() { Rect r = full; if (r.IsEmpty || r.Width < 460 || r.Height < 380) { Rect d = SystemParameters.WorkArea; r = new Rect(d.X + (d.Width - 940) / 2, d.Y + (d.Height - 620) / 2, 940, 620); } Place(r); }

    // --- keys

    void StopWaiting() { if (waiting < 0) return; int k = waiting; waiting = -1; keys[k].Content = Hotkey.Name(Hotkey.Of(cfg, k)); keys[k].Foreground = Sea.Text; }
    void TakeKey(object o, KeyEventArgs e)
    {
        if (waiting < 0) return; e.Handled = true; Key key = e.Key == Key.System ? e.SystemKey : e.Key; if (key == Key.Escape) { StopWaiting(); return; } if (key == Key.LeftShift || key == Key.RightShift || key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt) return;
        F.Keys k = (F.Keys)KeyInterop.VirtualKeyFromKey(key); string wrong = Hotkey.Wrong(cfg, waiting, k); if (wrong != "") { keys[waiting].Content = wrong; return; } // still waiting for a better one
        for (int i = 0; i < 4; i++) held[i] = true; Hotkey.Set(cfg, waiting, k); StopWaiting(); SaveCfg();
    }
    void Listen()
    {
        bool stop = Worker.Pasting || waiting >= 0; F.Keys[] k = new F.Keys[4]; bool[] hit = new bool[4]; D.Rectangle r; for (int i = 0; i < 4; i++) k[i] = Hotkey.Of(cfg, i);
        for (int i = 0; i < 4; i++) { bool now = Hotkey.Down(k[i]); hit[i] = now && !held[i] && !stop; held[i] = now || stop; }
        int tick = Environment.TickCount; bool wrote = Wrote(tick);
        if (pending >= 0) { if (wrote || stop) pending = -1; else if (tick - pendingAt > 350) { int p = pending; pending = -1; if (p == 1) Restart(); else Toggle(false); return; } }
        for (int i = 0; i < 4; i++)
        {
            // Keys that also write something only count in Roblox and in this app, and not together with Ctrl, Alt or the Windows key.
            if (!hit[i] || !(k[i] >= F.Keys.F1 && k[i] <= F.Keys.F12) && (Hotkey.WithOthers || !(IsActive ? !Typing : Worker.Focused(out r)))) continue;
            // In the game the same letter may be meant for the chat. While the macro fishes nobody can chat, so it counts at once; otherwise only when nothing else is written around it.
            if (i < 2 && !IsActive && Hotkey.Letter(k[i]) && !(worker.Running && !worker.WatchOnly && (cfg.Appraises || cfg.Enchanting || cfg.Harpoon == "Active" || cfg.Harpoon != "Passive" && cfg.Harpoon != "Spear" && cfg.Passive != "On"))) { pending = !chat && tick - wroteAt > 1500 && !wrote ? i : -1; pendingAt = wroteAt = tick; return; }
            if (i == 3) { worker.Stop(); SaveCfg(); Environment.Exit(0); } else if (i == 2) Calibrate(); else if (i == 1) Restart(); else Toggle(false); return;
        }
    }
    // Notices chatting in the game: "/" opens the chat, Enter, Esc or a click ends it, and words are letters shortly after one another. Nothing of it is kept.
    int pending = -1, pendingAt, wroteAt = Environment.TickCount - 5000, chatAt; bool chat; readonly bool[] lay = new bool[256];
    bool Wrote(int now)
    {
        bool any = false; F.Keys a = Hotkey.Of(cfg, 0), b = Hotkey.Of(cfg, 1);
        for (int c = 0; c < 32; c++)
        {
            int key = c < 26 ? 65 + c : c == 26 ? 0x20 : c == 27 ? 0x08 : c == 28 ? 0x0D : c == 29 ? 0x1B : c == 30 ? 0xBF : 0x01; if (key == (int)a || key == (int)b) continue; // those two are looked at by Listen
            bool down = Hotkey.Down((F.Keys)key), hit = down && !lay[key]; lay[key] = down; if (!hit) continue;
            if (key == 0xBF) { chat = true; chatAt = now; } else if (key == 0x0D || key == 0x1B || key == 0x01) { chat = false; if (key == 0x0D) any = true; } else { any = true; if (chat) chatAt = now; if (c < 26 && "WASD".IndexOf((char)key) < 0) wroteAt = now; } // walking is not writing
        }
        if (chat && now - chatAt > 20000) chat = false; return any;
    }
    static bool Typing { get { TextBox t = Keyboard.FocusedElement as TextBox; return t != null && (string)t.Tag != "number" || Keyboard.FocusedElement is PasswordBox; } }

    // --- work

    class Over : F.IWin32Window { readonly IntPtr h; public Over(Window w) { h = new WindowInteropHelper(w).Handle; } public IntPtr Handle { get { return h; } } }
    // Waits until nothing is running, so that it never gets in the way of a reel.
    void Offer() { Release r = newer; if (r == null || asking || calibrating || worker.Running) return; newer = null; asking = true; try { using (UpdateForm f = new UpdateForm(r)) if (f.ShowDialog(new Over(this)) == F.DialogResult.OK) Close(); } finally { asking = false; } }

    void Toggle(bool watchOnly)
    {
        if (calibrating || asking) return; note = ""; if (worker.Running) { worker.Stop(); return; }
        SaveCfg(); worker.Start(watchOnly); Shrink();
    }
    // Sets the game up for the macro. This window comes back with what was done.
    void Prepare()
    {
        if (calibrating || asking) return; note = ""; if (worker.Running) { bool mine = worker.Preparing; worker.Stop(); if (mine) return; }
        SaveCfg(); worker.Prepare();
    }
    void PreparedNow()
    {
        int now = worker.Prepared; if (now != prepared) { prepared = now; if (now == 2 && cfg.ActionKey != "Shift") { cfg.ActionKey = "Shift"; foreach (ToggleButton o in actions.Children) o.IsChecked = (string)o.Content == "Shift"; SaveCfg(); } if (now > 0) Activate(); }
        Put(lockSaid, worker.LockSaid); Put(petSaid, worker.PetSaid); Put(keySaid, worker.KeySaid); string b = worker.Preparing ? "Stop" : "Do it for me"; if ((string)ready.Content != b) ready.Content = b;
    }
    // Closes the app and opens it again. The new one waits until this one is gone.
    void Restart()
    {
        if (asking) return; worker.Stop(); SaveCfg(); string me = F.Application.ExecutablePath;
        try { Process.Start(new ProcessStartInfo(me, "--updated") { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(me) }); } catch (Exception e) { note = "Could not restart: " + e.Message; return; }
        Environment.Exit(0);
    }
    void SaveCfg()
    {
        if (!full.IsEmpty) { cfg.WinX = (int)full.X; cfg.WinY = (int)full.Y; cfg.WinW = (int)full.Width; cfg.WinH = (int)full.Height; } try { cfg.Save(); } catch (Exception e) { note = "Could not save settings: " + e.Message; }
    }
    void Calibrate()
    {
        if (calibrating || asking) return; if (!cfg.ByHand) { note = "Calibration is automatic. To draw the areas yourself, choose Manual on the Reeling page first."; nav[0].IsChecked = true; return; }
        D.Rectangle r; if (!Worker.GameRect(Native.FindWindow(null, "Roblox"), out r)) { note = "Open Roblox first, then press " + Hotkey.Name(Hotkey.Of(cfg, 2)) + " while the reel bar is showing."; nav[0].IsChecked = true; return; }
        // Freeze the picture first, since the reel bar only shows for a few seconds. This window is made invisible for that moment.
        IntPtr me = new WindowInteropHelper(this).Handle; int hide = 1; Native.DwmSetWindowAttribute(me, 13, ref hide, 4); Thread.Sleep(50); D.Bitmap shot; try { shot = Frame.Shot(r); } finally { hide = 0; Native.DwmSetWindowAttribute(me, 13, ref hide, 4); }
        calibrating = true; worker.Stop(); note = "";
        try
        {
            Config edit = new Config(); foreach (FieldInfo f in typeof(Config).GetFields(BindingFlags.Public | BindingFlags.Instance)) f.SetValue(edit, f.GetValue(cfg));
            using (Calibrator c = new Calibrator(shot, edit)) { c.TopMost = true; if (c.ShowDialog(new Over(this)) == F.DialogResult.OK) { foreach (string n in new string[] { "ReelL", "ReelT", "ReelR", "ReelB", "ShakeL", "ShakeT", "ShakeR", "ShakeB" }) { FieldInfo f = typeof(Config).GetField(n); f.SetValue(cfg, f.GetValue(edit)); } note = "Calibration saved."; SaveCfg(); } }
        }
        finally { calibrating = false; shot.Dispose(); }
    }

    // A picture of the window, for the self-test.
    public void Save(string file)
    {
        UpdateLayout(); scene.Draw(); RenderTargetBitmap b = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render(root); PngBitmapEncoder e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (System.IO.FileStream f = System.IO.File.Create(file)) e.Save(f);
    }
    public static void Pump(int ms) { DispatcherFrame f = new DispatcherFrame(); DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }

    static void Put(TextBlock t, string s) { if (t.Text != s) t.Text = s; }
    void Stat(int i, string s) { if (stats[i].Text == s) return; stats[i].Text = s; ScaleTransform k = (ScaleTransform)stats[i].RenderTransform; Sea.Go(k, ScaleTransform.ScaleXProperty, 1.3, 1, 380); Sea.Go(k, ScaleTransform.ScaleYProperty, 1.3, 1, 380); }


    void RefreshUi()
    {
        PreparedNow(); bool on = worker.Running; double now = clock.Elapsed.TotalSeconds; MiniGame g = worker.Game; string say = worker.Status, why = "";
        if (worker.Caught > hadCaught) { mood = Mood.Happy; moodUntil = now + 1.6; scene.Caught(); } else if (worker.Lost > hadLost) { mood = Mood.Sad; moodUntil = now + 1.6; }
        hadCaught = worker.Caught; hadLost = worker.Lost; if (now > moodUntil) mood = on ? Mood.Awake : Mood.Asleep; scene.Mood = mood; scene.Running = on; scene.Calm = worker.Meter.Taps > 58 || Environment.ProcessorCount <= 4 || RenderCapability.Tier >> 16 < 2;
        // "Stopped: reason" shows Stopped in large letters and the whole reason below it.
        int cut = say.IndexOf(": "); if (cut > 0 && (say.StartsWith("Stopped") || say.StartsWith("Paused") || say.StartsWith("Passive") || say.StartsWith("Harpoon") || say.StartsWith("Appraising") || say.StartsWith("Enchanting") || say.StartsWith("Waiting for night"))) { why = say.Substring(cut + 2); why = char.ToUpper(why[0]) + why.Substring(1); if (!why.EndsWith(".") && !why.EndsWith("?")) why += "."; say = say.Substring(0, cut); }
        if (!on && note != "") why = note; bool spear = cfg.Harpoon == "Spear", gun = cfg.Harpoon == "Passive" || cfg.Harpoon == "Active"; if (!on && why == "") why = spear ? "Keep the Roblox window in front while it runs. Spear mode is on: you throw, it does the clicking. Change that under Extras." : gun ? "Keep the Roblox window in front while it runs. Harpoon mode is on (" + cfg.Harpoon.ToLowerInvariant() + "), so it leaves your rod alone. Change that under Extras." : "Keep the Roblox window in front while it runs."; if (!on && say == "Stopped" && worker.Caught + worker.Lost == 0 && note == "" && why.StartsWith("Keep")) say = gun ? "Ready to harpoon" : spear ? "Ready to spear" : "Ready to fish";
        string doing = on && g != null && g.Doing != "" ? char.ToUpper(g.Doing[0]) + g.Doing.Substring(1) : ""; Put(trick, doing); trickBox.Visibility = doing == "" || small ? Visibility.Collapsed : Visibility.Visible;
        if (phase.Text != say) { phase.Text = say; Sea.Go(phase, OpacityProperty, 0.2, 1, 260); } Put(rod, worker.Rod); rod.Visibility = worker.Rod == "" ? Visibility.Collapsed : Visibility.Visible; Put(more, why); more.Visibility = why == "" ? Visibility.Collapsed : Visibility.Visible; Put(power, worker.PowerSaid);
        int perHour = worker.BusySeconds > 20 ? (int)(worker.Caught * 3600 / worker.BusySeconds) : 0; bool coins = false;
        if (!coins) { Stat(0, worker.Caught.ToString()); Stat(1, worker.Lost.ToString()); Stat(2, perHour > 0 ? perHour.ToString() : "-"); Stat(3, worker.LastWidth > 0 ? (int)Math.Round(worker.LastWidth * 100) + "%" : "-"); Put(tally, worker.Caught + " caught, " + worker.Lost + " lost"); }
        Put(startKey, Hotkey.Name(Hotkey.Of(cfg, 0))); Put(calibText, "Calibrate  (" + Hotkey.Name(Hotkey.Of(cfg, 2)) + ")"); Put(startText, on && !(worker.WatchOnly && !small) ? "Stop" : "Start"); start.IsEnabled = !on || !worker.WatchOnly || small; string w = on && worker.WatchOnly ? "Stop watching" : "Watch only"; if ((string)watch.Content != w) watch.Content = w; watch.IsEnabled = !on || worker.WatchOnly;
        if (newer != null) Offer();
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { listen.Stop(); timer.Stop(); worker.Stop(); SaveCfg(); base.OnClosing(e); }
}
