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
    // Quiet grays; the coral of the fish is the only accent.
    public static readonly Color Back = Color.FromArgb(19, 20, 23), Card = Color.FromArgb(27, 28, 32), Field = Color.FromArgb(38, 40, 45), Line = Color.FromArgb(19, 20, 23), Bright = Color.FromArgb(240, 240, 242), Muted = Color.FromArgb(152, 155, 164), Coral = Color.FromArgb(255, 138, 115), Ink = Color.FromArgb(43, 33, 64);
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

// One page: a title, then headings with cards under them.
class Page : Panel
{
    public const int Pad = 20; int at = 56;
    public Page(string title, int w, int h)
    {
        BackColor = Art.Back; Size = new Size(w, h); Visible = false; Put(title, 23, 14, 30);
    }
    void Put(string text, float px, int y, int h) { Label l = new Label(); l.Text = text; l.Font = Art.Text(px, true); l.ForeColor = Art.Bright; l.UseMnemonic = false; l.TextAlign = ContentAlignment.MiddleLeft; l.Padding = Padding.Empty; l.SetBounds(Pad - (px > 20 ? 4 : 2), y, Width - 2 * Pad, h); Controls.Add(l); }
    public void Head(string text) { Put(text, 13, at, 20); at += 24; }
    public RowCard Card() { RowCard c = new RowCard(Pad, at, Width - 2 * Pad); Controls.Add(c); return c; }
    public void Under(Control c) { at = c.Bottom + 14; }
    public void Say(string text, int h) { Label l = new Label(); l.Text = text; l.Font = Art.Text(13, false); l.ForeColor = Art.Muted; l.UseMnemonic = false; l.SetBounds(Pad, at - 6, Width - 2 * Pad, h); Controls.Add(l); at += h + 4; }
}

// A sidebar button: a thin icon, with a mark at the edge for the open page.
class NavButton : Button
{
    readonly int kind; bool on, over;
    public NavButton(int kind, string name) { this.kind = kind; AccessibleName = name; Cursor = Cursors.Hand; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    public bool On { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(Art.Back); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; RectangleF box = new RectangleF(8, 0, Width - 16, Height);
        if (on || over) Art.Fill(g, box, 16, on ? Art.Field : Art.Card); if (on) Art.Fill(g, new RectangleF(0, Height / 2f - 9, 3, 18), 3, Art.Coral);
        if (Focused && ShowFocusCues) using (GraphicsPath p = Art.Round(new RectangleF(9, 1, Width - 18, Height - 2), 16)) using (Pen f = new Pen(Art.Coral, 1.5f)) g.DrawPath(f, p);
        g.TranslateTransform(Width / 2f - 10, Height / 2f - 10); Color ink = on || over ? Art.Bright : Art.Muted;
        using (Pen p = new Pen(ink, 1.6f)) using (Brush b = new SolidBrush(ink))
        {
            p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            if (kind == 0) { g.DrawBezier(p, 3, 18, 5, 10, 8, 4, 14, 2); g.DrawLine(p, 14, 2, 14, 11); g.DrawEllipse(p, 11.5f, 11.5f, 5, 5); g.DrawLine(p, 5.6f, 11, 8.6f, 12.4f); } // a rod with its line out
            else if (kind == 1) { g.DrawLine(p, 10, 1.5f, 10, 5); g.DrawEllipse(p, 5, 5, 10, 10); g.DrawLine(p, 5, 10, 15, 10); g.DrawArc(p, 1, 11, 18, 8, 25, 130); } // a float on the water
            else if (kind == 2) { using (GraphicsPath r = Art.Round(new RectangleF(1, 6.5f, 18, 7), 5)) g.DrawPath(p, r); g.FillRectangle(b, 7, 6.5f, 6, 7); g.DrawLine(p, 10, 3, 10, 17); } // the reel bar
            else if (kind == 3) { g.DrawLines(p, new PointF[] { new PointF(11.5f, 1.5f), new PointF(4, 11.5f), new PointF(9.5f, 11.5f), new PointF(8.5f, 18.5f), new PointF(16, 8.5f), new PointF(10.5f, 8.5f), new PointF(11.5f, 1.5f) }); } // power
            else foreach (float[] l in new float[][] { new float[] { 4, 13 }, new float[] { 10, 6 }, new float[] { 16, 12 } }) { g.DrawLine(p, 2, l[0], l[1] - 2.5f, l[0]); g.DrawEllipse(p, l[1] - 2.2f, l[0] - 2.2f, 4.4f, 4.4f); g.DrawLine(p, l[1] + 2.5f, l[0], 18, l[0]); } // sliders
        }
    }
}

// The fish at the top of the sidebar. It sleeps while the macro is stopped.
class Buddy : Canvas
{
    Mood mood = Mood.Asleep; public Mood Mood { set { if (mood != value) { mood = value; Invalidate(); } } }
    protected override void OnPaint(PaintEventArgs e) { Art.Fish(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2), mood, 0, false, false, true); }
}

// The reel as the macro sees it. While there is nothing to see, a short message takes its place.
class ReelView : Canvas
{
    Seen seen; string message = ""; bool right; double last = 0.5; readonly Font font = Art.Text(13, false);
    public void Show(Seen s, string text)
    {
        if (text != "" && text == message) return; if (s.Fish && Math.Abs(s.FishX - last) > 0.006) { right = s.FishX > last; last = s.FishX; }
        seen = s; message = text; AccessibleName = text; Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (message != "") { TextRenderer.DrawText(g, message, font, new Rectangle(0, 0, Width, Height), Art.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis); return; }
        RectangleF all = new RectangleF(0, 7, Width - 1, 32); Art.Fill(g, all, 16, Art.Card);
        if (seen.Bar) Art.Fill(g, new RectangleF((float)seen.BarL * all.Width, 11, Math.Max(4, (float)(seen.BarR - seen.BarL) * all.Width), 24), 10, Color.FromArgb(84, 88, 98));
        if (seen.Fish) Art.Fish(g, new RectangleF((float)seen.FishX * all.Width - (right ? 17 : 13), 8, 30, 30), Mood.Awake, 0, right, false, true);
    }
    protected override void Dispose(bool all) { if (all) font.Dispose(); base.Dispose(all); }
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
// Shows a hotkey. Click it, then press the new key. Esc or a click elsewhere keeps the old one.
class KeyButton : FlatButton
{
    readonly Config cfg; readonly int which; readonly Timer back = new Timer(); bool waiting; public event EventHandler Changed;
    public bool Waiting { get { return waiting; } }
    public KeyButton(Config cfg, int which) { this.cfg = cfg; this.which = which; Font = Art.Text(13, true); back.Interval = 1400; back.Tick += delegate { back.Stop(); Say(); }; Say(); }
    void Say() { Text = waiting ? "Press a key" : Hotkey.Name(Hotkey.Of(cfg, which)); Ink = waiting ? Art.Coral : Art.Bright; Invalidate(); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); back.Stop(); waiting = !waiting; if (waiting) Focus(); Say(); }
    protected override void OnLostFocus(EventArgs e) { if (waiting) { waiting = false; Say(); } base.OnLostFocus(e); }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (!waiting) return base.ProcessCmdKey(ref m, k);
        k &= Keys.KeyCode; if (k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu) return true; back.Stop();
        if (k == Keys.Escape) { waiting = false; Say(); return true; }
        string wrong = Hotkey.Wrong(cfg, which, k); if (wrong != "") { Text = wrong; Invalidate(); back.Start(); return true; } // still waiting for a better one
        Hotkey.Set(cfg, which, k); waiting = false; Say(); if (Changed != null) Changed(this, EventArgs.Empty); return true;
    }
    protected override void Dispose(bool all) { if (all) back.Dispose(); base.Dispose(all); }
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

// A number with minus and plus. Type it, click, hold a button down, or use the arrow keys.
class Stepper : Entry
{
    readonly int min, max, step; readonly string unit, zero; int value, side, over; readonly Timer repeat = new Timer(); public event EventHandler Changed;
    public Stepper(int min, int max, int step, int start, string unit, string zero)
    {
        this.min = min; this.max = max; this.step = step; this.unit = unit; this.zero = zero; value = Math.Max(min, Math.Min(max, start)); Box.Text = value.ToString(); Box.MaxLength = max.ToString().Length; Box.TextAlign = HorizontalAlignment.Right;
        Box.TextChanged += delegate { int v; if (int.TryParse(Box.Text, out v) && v >= min && v <= max) Take(v, false); };
        Box.KeyPress += delegate(object o, KeyPressEventArgs e) { if (e.KeyChar == '\r') { Take(Typed(), true); e.Handled = true; } else if (!char.IsControl(e.KeyChar) && !(e.KeyChar >= '0' && e.KeyChar <= '9')) e.Handled = true; };
        Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) { Take(value + (e.KeyCode == Keys.Up ? step : -step), true); e.Handled = true; } };
        Box.LostFocus += delegate { Take(Typed(), true); }; Box.MouseWheel += delegate(object o, MouseEventArgs e) { Take(value + Math.Sign(e.Delta) * step, true); };
        repeat.Tick += delegate { repeat.Interval = 60; Take(value + side * step, true); };
    }
    public int Value { get { return value; } }
    int Typed() { int v; return int.TryParse(Box.Text, out v) ? v : value; }
    void Take(int v, bool write)
    {
        v = Math.Max(min, Math.Min(max, v)); bool news = v != value; value = v; if (write && Box.Text != v.ToString()) { Box.Text = v.ToString(); Box.SelectionStart = Box.TextLength; }
        if (news) { Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
    }
    protected override void Place() { Box.SetBounds(30, (Height - Box.PreferredHeight) / 2, 46, Box.PreferredHeight); }
    int SideAt(int x) { return x < 28 ? -1 : x > Width - 28 ? 1 : 0; }
    protected override void OnMouseMove(MouseEventArgs e) { int s = SideAt(e.X); if (s != over) { over = s; Cursor = s == 0 ? Cursors.Default : Cursors.Hand; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { over = 0; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { side = e.Button == MouseButtons.Left ? SideAt(e.X) : 0; if (side != 0) { Take(value + side * step, true); repeat.Interval = 400; repeat.Start(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { repeat.Stop(); side = 0; base.OnMouseUp(e); }
    protected override void OnMouseCaptureChanged(EventArgs e) { repeat.Stop(); base.OnMouseCaptureChanged(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); Graphics g = e.Graphics; float y = (Height - 1) / 2f;
        for (int s = -1; s <= 1; s += 2)
        {
            bool can = s < 0 ? value > min : value < max; float x = s < 0 ? 15.5f : Width - 16.5f;
            using (Pen p = new Pen(!can ? Color.FromArgb(82, 85, 93) : over == s ? Art.Bright : Art.Muted, 1.6f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, x - 4, y, x + 4, y); if (s > 0) g.DrawLine(p, x, y - 4, x, y + 4); }
        }
        TextRenderer.DrawText(g, value == 0 && zero != "" ? zero : unit, Font, new Rectangle(80, 0, Width - 107, Height - 2), Art.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
    protected override void Dispose(bool all) { if (all) repeat.Dispose(); base.Dispose(all); }
}

// Two choices side by side. Click one, or use the arrow keys.
class Switch : Control
{
    readonly string[] names; int at, over = -1; public event EventHandler Changed;
    public Switch(string[] names, int start)
    {
        this.names = names; at = start; TabStop = true; Font = Art.Text(13, true); Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.ComboBox;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
    }
    public string Choice { get { return names[at]; } }
    void Take(int i) { i = Math.Max(0, Math.Min(names.Length - 1, i)); if (i == at) return; at = i; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
    int Cut() { int a = TextRenderer.MeasureText(names[0], Font).Width, b = TextRenderer.MeasureText(names[1], Font).Width; return (Width - a - b) / 2 + a; } // a longer word gets more room
    protected override void OnMouseMove(MouseEventArgs e) { int o = e.X < Cut() ? 0 : 1; if (o != over) { over = o; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { over = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); Take(e.X < Cut() ? 0 : 1); base.OnMouseDown(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left) Take(at - 1); else if (e.KeyCode == Keys.Right) Take(at + 1); else if (e.KeyCode == Keys.Space) Take(1 - at); base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(Art.Card); g.SmoothingMode = SmoothingMode.AntiAlias; int cut = Cut(); Art.Fill(g, new RectangleF(0, 0, Width - 1, Height - 1), 14, Art.Field);
        Rectangle[] parts = { new Rectangle(0, 0, cut, Height), new Rectangle(cut, 0, Width - cut, Height) }; Rectangle p = parts[at]; Art.Fill(g, new RectangleF(p.X + (at == 0 ? 3 : 0), 3, p.Width - 4, Height - 7), 9, Color.FromArgb(70, 73, 82));
        if (Focused && ShowFocusCues) using (GraphicsPath q = Art.Round(new RectangleF(1, 1, Width - 3, Height - 3), 13)) using (Pen f = new Pen(Art.Coral, 1.5f)) g.DrawPath(f, q);
        for (int i = 0; i < 2; i++) TextRenderer.DrawText(g, names[i], Font, new Rectangle(parts[i].X, 0, parts[i].Width, Height - 1), i == at || over == i ? Art.Bright : Art.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
// The colors of the drop-down list.
class ListColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Art.Field; } }
    public override Color ImageMarginGradientBegin { get { return Art.Field; } }
    public override Color ImageMarginGradientMiddle { get { return Art.Field; } }
    public override Color ImageMarginGradientEnd { get { return Art.Field; } }
    public override Color MenuBorder { get { return Color.FromArgb(56, 59, 66); } }
    public override Color MenuItemBorder { get { return Color.FromArgb(56, 59, 66); } }
    public override Color MenuItemSelected { get { return Color.FromArgb(56, 59, 66); } }
    public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(56, 59, 66); } }
    public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(56, 59, 66); } }
}

static class Web
{
    // Opens a page in the usual browser. Only real web pages.
    public static void Open(string page) { if (page.StartsWith("https://")) try { System.Diagnostics.Process.Start(page); } catch (Exception) { } }
}
