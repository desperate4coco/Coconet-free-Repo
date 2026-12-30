// How the app looks: colors, the little fish, and the buttons and fields drawn in its style.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

enum Mood { Asleep, Awake, Happy, Sad }

static class Art
{
    // The deep sea; the coral of the fish is the accent. The main window has the same colors in Window.cs.
    public static readonly Color Back = Color.FromArgb(10, 20, 32), Card = Color.FromArgb(17, 32, 49), Field = Color.FromArgb(27, 46, 67), Line = Color.FromArgb(10, 20, 32), Bright = Color.FromArgb(237, 244, 250), Muted = Color.FromArgb(140, 163, 184), Coral = Color.FromArgb(255, 138, 115), Ink = Color.FromArgb(43, 33, 64);
    static readonly Color Cream = Color.FromArgb(255, 243, 220), Sun = Color.FromArgb(255, 206, 122); // the fish's outline and fins
    // Sizes are in pixels, so text always fits the drawn shapes around it.
    public static Font Text(float px, bool bold) { return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel); }

    static Icon icon;
    public static Icon AppIcon()
    {
        if (icon == null) using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon")) if (s != null) icon = new Icon(s);
        return icon;
    }

    public static GraphicsPath Round(RectangleF r, float d)
    {
        GraphicsPath p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height)); if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
    public static void Fill(Graphics g, RectangleF r, float d, Color c) { using (GraphicsPath p = Round(r, d)) using (Brush b = new SolidBrush(c)) g.FillPath(b, p); }

    static void Oval(Graphics g, Color c, float x, float y, float w, float h) { using (Brush b = new SolidBrush(c)) g.FillEllipse(b, x - w / 2, y - h / 2, w, h); }

    // The little fish, drawn in a 100 x 100 space and scaled into the box. sway: -1 to 1, moves the tail and the fin.
    // sticker: cream border for the icon. simple: bigger face and fewer details, for tiny sizes.
    public static void Fish(Graphics g, RectangleF box, Mood mood, float sway, bool faceRight, bool sticker, bool simple)
    {
        GraphicsState keep = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(box.X, box.Y); g.ScaleTransform(box.Width / 100, box.Height / 100); if (faceRight) { g.TranslateTransform(100, 0); g.ScaleTransform(-1, 1); }
        Color light = Color.FromArgb(255, 163, 134), dark = Color.FromArgb(250, 104, 108);
        using (GraphicsPath tail = new GraphicsPath(), top = new GraphicsPath(), foot = new GraphicsPath(), body = new GraphicsPath(), belly = new GraphicsPath())
        using (Brush fins = new LinearGradientBrush(new RectangleF(0, 0, 100, 100), Sun, Color.FromArgb(255, 164, 92), 90f))
        using (Brush skin = new LinearGradientBrush(new RectangleF(6, 18, 76, 68), light, dark, 90f))
        {
            float s = sway * 4;
            tail.AddBezier(70, 52, 78, 34 + s, 88, 24 + s, 95, 28 + s); tail.AddBezier(95, 28 + s, 99, 34 + s, 95, 46 + s, 89, 53 + s / 2);
            tail.AddBezier(89, 53 + s / 2, 96, 60 + s, 99, 72 + s, 95, 78 + s); tail.AddBezier(95, 78 + s, 88, 82 + s, 78, 72 + s, 70, 56); tail.CloseFigure();
            top.AddBezier(28, 30, 32, 8, 54, 6, 64, 30); top.CloseFigure();
            foot.AddBezier(34, 78, 36, 94, 50, 94, 54, 78); foot.CloseFigure();
            body.AddEllipse(6, 20, 72, 64);
            if (sticker) using (Pen edge = new Pen(Cream, simple ? 9 : 11)) { edge.LineJoin = LineJoin.Round; foreach (GraphicsPath p in new GraphicsPath[] { tail, top, foot, body }) g.DrawPath(edge, p); }
            g.FillPath(fins, tail); g.FillPath(fins, top); g.FillPath(fins, foot);
            if (!simple) using (Pen rib = new Pen(Color.FromArgb(120, 226, 116, 70), 2)) { rib.StartCap = rib.EndCap = LineCap.Round; g.DrawLine(rib, 80, 48 + s / 2, 89, 37 + s); g.DrawLine(rib, 80, 58 + s / 2, 89, 69 + s); g.DrawLine(rib, 41, 19, 42, 14); g.DrawLine(rib, 49, 19, 51, 14); }
            g.FillPath(skin, body);
            GraphicsState inner = g.Save(); belly.AddEllipse(8, 62, 60, 40); g.SetClip(body, CombineMode.Intersect); using (Brush b = new SolidBrush(Color.FromArgb(255, 226, 206))) g.FillPath(b, belly); g.Restore(inner);
            if (!simple) { using (Pen shine = new Pen(Color.FromArgb(150, 255, 255, 255), 4)) { shine.StartCap = shine.EndCap = LineCap.Round; g.DrawArc(shine, 14, 27, 40, 40, 205, 38); } }
        }
        bool tiny = simple && sticker && box.Width < 100; // drawn four times as large, so up to 24 pixels
        float ex = tiny ? 15 : simple ? 13.5f : 12.5f, cx = 36, ey = tiny ? 52 : 50, r = tiny ? 11.5f : simple ? 10 : 8;
        Oval(g, Color.FromArgb(150, 255, 86, 118), cx - ex - 6, ey + 12, 12, 7); Oval(g, Color.FromArgb(150, 255, 86, 118), cx + ex + 6, ey + 12, 12, 7);
        using (Pen line = new Pen(Ink, simple ? 5 : 3.2f))
        {
            line.StartCap = line.EndCap = LineCap.Round;
            foreach (float x in new float[] { cx - ex, cx + ex })
            {
                if (mood == Mood.Asleep) g.DrawArc(line, x - 6, ey - 5, 12, 9, 20, 140);
                else if (mood == Mood.Happy) g.DrawArc(line, x - 6, ey - 4, 12, 12, 200, 140);
                else { Oval(g, Ink, x, ey, r * 2, r * 2.25f); Oval(g, Color.White, x - r * 0.3f, ey - r * 0.4f, r * 0.8f, r * 0.8f); if (!simple) Oval(g, Color.FromArgb(200, 255, 255, 255), x + r * 0.35f, ey + r * 0.45f, r * 0.4f, r * 0.4f); }
            }
            line.Width = simple ? 4 : 2.6f;
            if (mood == Mood.Happy) { Oval(g, Ink, cx, ey + 12, 10, 9); Oval(g, Color.FromArgb(255, 120, 130), cx, ey + 14.5f, 6, 4); }
            else if (mood == Mood.Sad) g.DrawArc(line, cx - 5, ey + 10, 10, 8, 200, 140);
            else if (tiny) { }
            else if (simple) g.DrawArc(line, cx - 5, ey + 6, 10, 8, 20, 140);
            else { g.DrawArc(line, cx - 6, ey + 7, 6, 6, 10, 160); g.DrawArc(line, cx, ey + 7, 6, 6, 10, 160); }
        }
        if (mood == Mood.Sad) Oval(g, Color.FromArgb(220, 150, 215, 255), cx - ex - 5, ey + 9, 5, 8);
        if (!simple)
        {
            g.TranslateTransform(63, 60); g.RotateTransform(28 + sway * 14); // the near fin
            using (Brush b = new SolidBrush(Color.FromArgb(255, 186, 104))) g.FillEllipse(b, -3, -5, 19, 11);
        }
        g.Restore(keep);
    }

    public static Bitmap IconPicture(int size)
    {
        // Drawn large and shrunk, which keeps the small sizes smooth.
        int big = size * 4; Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Bitmap a = new Bitmap(big, big, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(a)) { float m = big * 0.02f; Fish(g, new RectangleF(m, m, big - 2 * m, big - 2 * m), Mood.Awake, 0, false, true, size <= 32); }
            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(a, new Rectangle(0, 0, size, size), 0, 0, big, big, GraphicsUnit.Pixel); }
        }
        return b;
    }
}

// A flat card of rows: a name on the left, a value or a control on the right.
class RowCard : Canvas
{
    public const int RowH = 36; readonly List<string> names = new List<string>(), values = new List<string>(); readonly Font font = Art.Text(14, false);
    public RowCard(int x, int y, int w) { BackColor = Art.Back; SetBounds(x, y, w, 0); }
    public int Add(string name, string value) { names.Add(name); values.Add(value); Height = names.Count * RowH; return names.Count - 1; }
    public void Add(string name, Control c, Control reads, int w)
    {
        int i = Add(name, ""); c.SetBounds(Width - w - 8, i * RowH + 4, w, RowH - 8); reads.AccessibleName = name; Controls.Add(c);
    }
    public void Show(int i, string value)
    {
        if (values[i] == value) return; values[i] = value; Invalidate();
        string all = ""; for (int n = 0; n < names.Count; n++) all += names[n] + ": " + values[n] + ". "; AccessibleName = all;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(Art.Back); g.SmoothingMode = SmoothingMode.AntiAlias; Art.Fill(g, new RectangleF(0, 0, Width - 1, Height - 1), 16, Art.Card);
        const TextFormatFlags flat = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        for (int i = 0; i < names.Count; i++)
        {
            int y = i * RowH, left = TextRenderer.MeasureText(g, names[i], font, Size.Empty, flat).Width; if (i > 0) using (Pen p = new Pen(Art.Line)) g.DrawLine(p, 0, y, Width, y);
            TextRenderer.DrawText(g, names[i], font, new Rectangle(14, y, left + 2, RowH), values[i] == "" ? Art.Bright : Art.Muted, flat);
            if (values[i] != "") TextRenderer.DrawText(g, values[i], font, new Rectangle(14 + left + 16, y, Width - 44 - left, RowH), Art.Bright, flat | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
        }
    }
    protected override void Dispose(bool all) { if (all) font.Dispose(); base.Dispose(all); }
}

// The fish at the top of the sidebar. It sleeps while the macro is stopped.
class Buddy : Canvas
{
    Mood mood = Mood.Asleep; public Mood Mood { set { if (mood != value) { mood = value; Invalidate(); } } }
    protected override void OnPaint(PaintEventArgs e) { Art.Fish(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2), mood, 0, false, false, true); }
}

// A flat button, or the closed part of a drop-down list.
class FlatButton : Button
{
    public Color Fill = Art.Field, Ink = Art.Bright; public bool Menu; public string Key = ""; bool over, down; readonly Font small = Art.Text(12, false);
    public FlatButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Font = Art.Text(14, true); Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    static Color Mix(Color a, Color b, double k) { return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k)); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(Parent is RowCard ? Art.Card : Art.Back); g.SmoothingMode = SmoothingMode.AntiAlias; RectangleF r = new RectangleF(0, 0, Width - 1, Height - 1);
        Art.Fill(g, r, 14, !Enabled ? Art.Card : down ? Mix(Fill, Color.Black, 0.12) : over ? Mix(Fill, Color.White, 0.1) : Fill);
        if (Focused && ShowFocusCues) using (GraphicsPath p = Art.Round(new RectangleF(1, 1, Width - 3, Height - 3), 13)) using (Pen f = new Pen(Fill == Art.Coral ? Art.Bright : Art.Coral, 1.5f)) g.DrawPath(f, p);
        Color ink = Enabled ? Ink : Color.FromArgb(104, 107, 116); const TextFormatFlags mid = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        if (Menu)
        {
            TextRenderer.DrawText(g, Text, Font, new Rectangle(12, 0, Width - 34, Height - 1), ink, mid);
            using (Pen p = new Pen(Art.Muted, 1.6f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLines(p, new PointF[] { new PointF(Width - 21, Height / 2f - 2.5f), new PointF(Width - 17, Height / 2f + 1.5f), new PointF(Width - 13, Height / 2f - 2.5f) }); } return;
        }
        int a = TextRenderer.MeasureText(g, Text, Font, Size.Empty, mid).Width, b = Key == "" ? 0 : TextRenderer.MeasureText(g, Key, small, Size.Empty, mid).Width + 8, x = (Width - a - b) / 2;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, a + 2, Height - 1), ink, mid); if (b > 0) TextRenderer.DrawText(g, Key, small, new Rectangle(x + a + 8, 1, b, Height - 1), Mix(ink, Fill, Enabled ? 0.3 : 0), mid);
    }
    public void Hint(string key) { if (Key != key) { Key = key; Invalidate(); } }
    protected override void Dispose(bool all) { if (all) small.Dispose(); base.Dispose(all); }
}
// A rounded field to type in.
class Entry : Control
{
    protected readonly TextBox Box = new TextBox();
    public Entry()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false);
        Font = Art.Text(14, false); Box.BorderStyle = BorderStyle.None; Box.BackColor = Art.Field; Box.ForeColor = Art.Bright; Box.TextAlign = HorizontalAlignment.Center; Controls.Add(Box);
        Box.GotFocus += delegate { Invalidate(); }; Box.LostFocus += delegate { Invalidate(); }; Click += delegate { Box.Focus(); };
    }
    public TextBox Inner { get { return Box; } }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); Place(); }
    protected virtual void Place() { Box.SetBounds(12, (Height - Box.PreferredHeight) / 2, Width - 24, Box.PreferredHeight); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(Art.Card); g.SmoothingMode = SmoothingMode.AntiAlias; Art.Fill(g, new RectangleF(0, 0, Width - 1, Height - 1), 14, Art.Field);
        if (Box.Focused) using (GraphicsPath p = Art.Round(new RectangleF(1, 1, Width - 3, Height - 3), 13)) using (Pen f = new Pen(Art.Muted, 1)) g.DrawPath(f, p);
    }
}

static class Web
{
    // Opens a page in the usual browser. Only real web pages.
    public static void Open(string page) { if (page.StartsWith("https://")) try { System.Diagnostics.Process.Start(page); } catch (Exception) { } }
}
