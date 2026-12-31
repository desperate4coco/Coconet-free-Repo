// Spears: reads the bar of the spear game, which grows from the middle and shows with an arrow which mouse button comes next.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

class SpearBar { public double Fill; public int Arrow; public bool Locked; public int Half, Mid, Row, Tall; } // Arrow: -1 left, 1 right, 0 not seen

static class SpearEye
{
    public static Rectangle Area(Rectangle g) { int w = (int)Math.Min(g.Width, 0.92 * g.Height), y = (int)(0.76 * g.Height); return new Rectangle(g.X + (g.Width - w) / 2, g.Y + y, w, (int)(0.17 * g.Height)); }
    static int Top(int p) { return Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)); }
    static int Low(int p) { return Math.Min((p >> 16) & 255, Math.Min((p >> 8) & 255, p & 255)); }
    static bool White(int p) { return Low(p) > 222; }
    static bool Red(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return r >= 55 && r - g >= 18 && r - b >= 18 && g < 110 && b < 110; } // after a wrong click
    static bool Dark(int p) { return Top(p) < 46; }

    // The first look: a block around the middle, the same dark track on both sides of it, and both ends of the track equally far out.
    public static SpearBar Find(Frame f, int gameHeight)
    {
        double k = gameHeight / 1009.0; int mid = f.W / 2, lo = (int)(24 * k), hi = Math.Min(mid - 8, (int)(470 * k)), step = Math.Max(2, (int)(5 * k));
        for (int y = 4; y < f.H - 4; y += step)
        {
            int o = y * f.W + mid, d = -1; for (int m = -1; m <= 1 && d < 0; m++) for (int e = lo; e < hi - 6; e++) if (Block(f.Px[o + m - e]) && Block(f.Px[o + m + e]) && Dark(f.Px[o + m - e - 3]) && Dark(f.Px[o + m + e + 3]) && Dark(f.Px[o + m - e - 6]) && Dark(f.Px[o + m + e + 6])) { d = e; mid += m; o += m; break; }
            if (d < 0) { mid = f.W / 2; continue; }
            int end = -1, bad = 0; for (int e = d + 4; e < hi; e++) { bool l = Edge(f, o - e, -1), r = Edge(f, o + e, 1); if (l && r && e > 300 * k) { end = e; break; } if (!Dark(f.Px[o - e])) bad++; if (!Dark(f.Px[o + e])) bad++; }
            if (end < 0 || bad > 0.12 * 2 * (end - d) || end - d < 8) { mid = f.W / 2; continue; }
            int x = mid - d + 3, x2 = mid + d - 3, t = y, b = y; while (t > 0 && (Block(f.Px[(t - 1) * f.W + x]) || Block(f.Px[(t - 1) * f.W + x2]))) t--; while (b < f.H - 1 && (Block(f.Px[(b + 1) * f.W + x]) || Block(f.Px[(b + 1) * f.W + x2]))) b++;
            int tall = b - t + 1; if (tall < 24 * k || tall > 58 * k) { mid = f.W / 2; continue; }
            SpearBar s = new SpearBar(); s.Half = end; s.Mid = mid; s.Row = (t + b) / 2; s.Tall = tall; if (Read(f, s) && s.Arrow != 0) return s; mid = f.W / 2;
        }
        return null;
    }
    static bool Block(int p) { return White(p) || Red(p); }
    static bool Edge(Frame f, int o, int way) { int a = Math.Max(Top(f.Px[o]), Top(f.Px[o + way])), was = Math.Max(Top(f.Px[o - 3 * way]), Top(f.Px[o - 4 * way])); return a - was >= 11 && was < 46; }

    // Later looks, now that its place is known. Bright fish shine through the track, and dark streaks and green claws cross the block, so a part of it may be hidden. False when it is gone.
    public static bool Read(Frame f, SpearBar s)
    {
        if (s.Fill > 0 && s.Fill < 0.97) Follow(f, s); int white = 0, red = 0, n = 0, h = s.Tall; int[] cols = new int[s.Half + 2]; // how many of a few rows belong to the block at this distance, on both sides
        int[] rows = new int[] { s.Row - h * 2 / 5, s.Row - h * 3 / 10, s.Row + h * 3 / 10, s.Row + h * 2 / 5 }; s.Arrow = 0; s.Locked = false;
        foreach (int y in rows) { if (y < 0 || y >= f.H) return false; for (int e = 0; e <= s.Half; e++) { int p = f.Px[y * f.W + s.Mid - e], q = f.Px[y * f.W + s.Mid + e]; if (Lit(p)) cols[e]++; if (Lit(q)) cols[e]++; if (e < 22 * h / 40) { n += 2; if (White(p)) white++; if (White(q)) white++; if (Red(p)) red++; if (Red(q)) red++; } } }
        int edge = s.Half; while (edge > 0 && !(cols[edge] >= 5 && cols[Math.Max(0, edge - 3)] >= 5)) edge--; if (edge < 0.05 * s.Half) return false;
        int gaps = 0, all = 0, pale = 0; for (int e = 0; e < edge; e++) if (cols[e] < 4) gaps++; if (gaps > 0.25 * edge) return false; s.Locked = red > 0.5 * n;
        if (!s.Locked) { foreach (int y in rows) for (int e = 0; e < edge - 2; e += 2) { all += 2; if (White(f.Px[y * f.W + s.Mid - e])) pale++; if (White(f.Px[y * f.W + s.Mid + e])) pale++; } if (pale < (edge > 0.9 * s.Half ? 0.3 : 0.12) * all) return false; }
        s.Fill = (double)edge / s.Half; double u = h / 40.0, w = edge / u, off = (w < 111 ? 0.27 * w : 30 + 0.107 * (w - 111)) * u, half = Math.Min(14, 0.125 * w) * u; // where the arrow is, and half its size
        if (half < 2.5) return true; double l = 0, r = 0; for (int d = -2; d <= 2; d++) { l = Math.Max(l, Glyph(f, s.Mid - edge + off + d, s.Row, half, -1)); r = Math.Max(r, Glyph(f, s.Mid + edge - off + d, s.Row, half, 1)); }
        if (l > 38 && l > r + 22) s.Arrow = -1; else if (r > 38 && r > l + 22) s.Arrow = 1; return true;
    }
    // The whole bar slides up a little as the game starts.
    static void Follow(Frame f, SpearBar s)
    {
        List<int> rows = new List<int>(); int reach = Math.Max(4, (int)(0.85 * s.Fill * s.Half)); for (int i = -8; i <= 8; i++)
        {
            int x = s.Mid + i * reach / 8, y = s.Row - s.Tall / 4; if (y < 0 || x < 0 || x >= f.W || !White(f.Px[y * f.W + x])) continue; int t = y, b = y; while (t > 0 && White(f.Px[(t - 1) * f.W + x]) && y - t < s.Tall) t--; while (b < f.H - 1 && White(f.Px[(b + 1) * f.W + x]) && b - y < s.Tall + 8) b++;
            if (Math.Abs(b - t + 1 - s.Tall) <= 2) rows.Add((t + b) / 2);
        }
        if (rows.Count < 3) return; rows.Sort(); int row = rows[rows.Count / 2]; if ((rows[rows.Count - 1] - rows[0] <= 3 || rows.Count >= 5) && Math.Abs(row - s.Row) <= s.Tall / 3) s.Row = row;
    }
    static bool Lit(int p) { return White(p) || Top(p) > 74; }
    // How clearly an arrow stands here: its shaft and its two slanted lines are grey, and just beside them it is not.
    static double Glyph(Frame f, double x, double y, double half, int way)
    {
        double ink = 0, bare = 0; int a = 0, b = 0;
        for (double t = -0.8; t <= 0.81; t += 0.2) { ink += Grey(f, x + t * half, y); a++; if (way * t < -0.1) { bare += Grey(f, x + t * half, y - 0.5 * half) + Grey(f, x + t * half, y + 0.5 * half); b += 2; } } // the shaft, and above and below its tail
        for (double t = 0.3; t <= 0.81; t += 0.17) { ink += Grey(f, x + way * (0.9 - t) * half, y - t * half) + Grey(f, x + way * (0.9 - t) * half, y + t * half); a += 2; bare += Grey(f, x + way * (1.35 - t + 0.15) * half, y - t * half) + Grey(f, x + way * (1.35 - t + 0.15) * half, y + t * half); b += 2; } // the head, and what is in front of it
        return bare / b - ink / a;
    }
    static double Grey(Frame f, double x, double y) { int X = (int)Math.Round(x), Y = (int)Math.Round(y); return X < 0 || Y < 0 || X >= f.W || Y >= f.H ? 0 : Low(f.Px[Y * f.W + X]); }
}

// Decides from one look after another what to click. The arrow turns around as soon as the game has taken a click, so the other button is due then.
class SpearHand
{
    public bool Fight, Caught; public double Fill, From; public int Clicks, Wrong; SpearBar bar; double seenAt = -9, clickAt = -9, fullAt = -1, tried = -9; int last, sure; bool wasLocked;
    public const double Gap = 0.055; // between two clicks, at the least
    // 0: nothing to click, -1: left, 1: right. at: when the picture was taken; now: when it would be clicked; answer: how long this PC takes to show a click.
    public int Look(Frame f, int gameHeight, double at, double now, double answer)
    {
        if (!Fight)
        {
            SpearBar b = SpearEye.Find(f, gameHeight); if (b == null) { if (at - tried > 0.2) sure = 0; return 0; } if (sure > 0 && bar != null && Math.Abs(b.Half - bar.Half) <= 3 && Math.Abs(b.Row - bar.Row) <= 3) sure++; else sure = 1;
            tried = at; bar = b; if (sure < 2) return 0; Fight = true; Caught = false; From = at; Fill = b.Fill; seenAt = at; clickAt = -9; last = 0; fullAt = -1; Clicks = Wrong = 0; wasLocked = false;
        }
        bool ok = SpearEye.Read(f, bar) && Math.Abs(bar.Fill - Fill) < 0.12 + 0.8 * Math.Min(0.5, at - seenAt); if (ok && bar.Fill > 0.985 && bar.Arrow == 0 && at - seenAt > 0.3) ok = false; // a bright ground alone looks like a full bar
        if (ok) { Fill = bar.Fill; if (bar.Fill < 0.985 || bar.Arrow != 0) seenAt = at; if (bar.Locked && !wasLocked) Wrong++; wasLocked = bar.Locked; }
        if (at - seenAt > 0.45) { Fight = false; sure = 0; Caught = Fill > 0.88; return 0; }
        if (Fill >= 0.98) { if (fullAt < 0) fullAt = at; if (at - fullAt < 0.4) return 0; } else fullAt = -1; // it is in: another click would throw the spear again
        if (ok && bar.Locked || now - clickAt < Gap) return 0; int next = 0;
        if (ok && bar.Arrow != 0) { if (bar.Arrow != last || at - clickAt > answer) next = bar.Arrow; }
        else if (last != 0 && at - clickAt > Math.Max(0.13, answer * 0.8) && at - seenAt < 0.3 && Fill < 0.93) next = -last; // hidden for a moment: carry on as before
        if (next == 0) return 0; last = next; clickAt = now; Clicks++; return next;
    }
}

partial class Worker
{
    public Action<int> SpHand; public Action<string> PeekSpear; [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out Native.POINT p);
    // Spears: the player throws, this plays the game that follows.
    void SpearLoop()
    {
        SpearHand hand = new SpearHand(); double tick = Now, rodAt = -99, saidAt = -99; bool on = false; Game = null; Last = new Seen(); Rod = "";
        while (Running)
        {
            Rectangle game; if (!HpFocus(out game)) { Status = "Paused: click into Roblox to continue"; tick = Now; hand = new SpearHand(); on = false; Fill = 0; Thread.Sleep(150); continue; }
            if (on) BusySeconds += Now - tick; tick = Now;
            if (!on && HpEye == null && Now - rodAt > 30) { string name, kind; int filled; if (rodAt < 0) Status = "Passive: reading your hotbar"; if (!RodName.Look(Frame.Shot, game, out name, out kind, out filled)) { Status = BannedText; return; } rodAt = Now; continue; } // this app never plays with a certain rod in the hotbar
            Frame f = HpGrab(SpearEye.Area(game)); double at = Now; int click = hand.Look(f, game.Height, at, Now, Math.Max(0.16, Steer / 1000.0 + 0.1));
            if (hand.Fight && !on) { on = true; Fill = 0; if (PeekSpear != null) PeekSpear("fight"); }
            if (on && !hand.Fight)
            {
                on = false; Fill = 0; Reels++; if (hand.Caught) { Caught++; Status = "Caught one"; } else { Lost++; Status = "It got away"; } saidAt = Now; if (PeekSpear != null) PeekSpear((hand.Caught ? "caught" : "lost") + " after " + (at - hand.From).ToString("0.0") + " s, " + hand.Clicks + " clicks, " + hand.Wrong + " wrong, bar " + hand.Fill.ToString("0.00")); continue;
            }
            if (!on) { if (Now - saidAt > 2) Status = "Passive: " + (WatchOnly ? "watching for the spear mini-game" : "throw your spear whenever you like"); Thread.Sleep(25); continue; }
            Fill = hand.Fill; Status = "Passive: " + (WatchOnly ? "a fish is on the spear" : "pulling it in"); if (click != 0 && !WatchOnly) SpearClick(click, game); else Thread.Sleep(1);
        }
    }
    void SpearClick(int side, Rectangle game)
    {
        if (SpHand != null) { SpHand(side); return; } Native.POINT p; IntPtr was = Native.Exact(); bool got = GetCursorPos(out p); Native.Usual(was); if (got && !(game.Contains(p.X, p.Y) && OnGame(new Point(p.X, p.Y)))) MoveTo(game.X + game.Width / 2, game.Y + game.Height / 2); // never on another window
        if (side < 0) { Mouse(true); Thread.Sleep(20); Mouse(false); } else { RightMouse(true); Thread.Sleep(20); RightMouse(false); }
    }
}

// A pretend spear game that answers to the clicks, in a few window sizes.
static class SpearTest
{
    static Frame Draw(Rectangle game, double fill, int arrow, bool red, bool both, Color back)
    {
        Rectangle a = SpearEye.Area(game); double k = game.Height / 1009.0; float mid = a.Width / 2f, y = (float)(862 * k - (a.Y - game.Y)), half = (float)(388 * k), h = (float)(40 * k), e = (float)(fill * half);
        using (Bitmap b = new Bitmap(a.Width, a.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(back); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; if (fill > 0)
            {
                using (Brush t = new SolidBrush(Color.FromArgb(10, 11, 15))) g.FillRectangle(t, mid - half, y - 0.4f * h, 2 * half, 0.8f * h); using (Pen p = new Pen(Color.FromArgb(62, 62, 68), Math.Max(1, (float)k))) g.DrawRectangle(p, mid - half, y - 0.4f * h, 2 * half, 0.8f * h);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None; using (Brush t = new SolidBrush(red ? Color.FromArgb(80, 48, 43) : Color.FromArgb(241, 241, 241))) g.FillRectangle(t, mid - e, y - h / 2, 2 * e, h); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                double w = fill * 388; float off = (float)((w < 111 ? 0.27 * w : 30 + 0.107 * (w - 111)) * k), z = (float)(Math.Min(14, 0.125 * w) * k);
                using (Pen p = new Pen(Color.FromArgb(138, 138, 138), 0.34f * z)) for (int d = -1; d <= 1; d += 2) if (both || arrow == d) { float x = mid + d * (e - off); g.DrawLine(p, x - 0.9f * z, y, x + 0.9f * z, y); g.DrawLines(p, new PointF[] { new PointF(x, y - 0.9f * z), new PointF(x + d * 0.9f * z, y), new PointF(x, y + 0.9f * z) }); }
            }
            return Frame.FromBitmap(b);
        }
    }
    public static bool Run(System.Text.StringBuilder log)
    {
        bool pass = true; foreach (Size z in new Size[] { new Size(1920, 1009), new Size(1280, 690), new Size(2560, 1369) }) foreach (int late in new int[] { 1, 5 })
        {
            Rectangle game = new Rectangle(0, 0, z.Width, z.Height); SpearHand hand = new SpearHand(); double fill = 0.12, redTill = -1, t = 0, done = -1; int arrow = -1, good = 0, bad = 0, after = 0; List<KeyValuePair<double, int>> due = new List<KeyValuePair<double, int>>(); bool won = false, ended = false;
            for (int i = 0; i < 1500 && !ended; i++, t += 1 / 60.0)
            {
                while (due.Count > 0 && due[0].Key <= t) { int c = due[0].Value; due.RemoveAt(0); if (done >= 0) after++; else if (t < redTill) { } else if (c == arrow) { arrow = -arrow; good++; fill = Math.Min(1, fill + 0.02); } else { bad++; redTill = t + 0.6; } } if (fill >= 1 && done < 0) { won = true; done = t; }
                bool show = done < 0 || t - done < 0.1, was = hand.Fight; int click = hand.Look(Draw(game, show ? fill : 0, arrow, t < redTill, false, Color.FromArgb(32, 44, 60)), game.Height, t, t, 0.16 + late / 60.0); if (click != 0) due.Add(new KeyValuePair<double, int>(t + late / 60.0, click)); ended = was && !hand.Fight;
            }
            bool ok = won && ended && hand.Caught && bad == 0 && after == 0; pass &= ok; log.AppendLine((ok ? "PASS" : "FAIL") + " spear game at " + z.Width + "x" + z.Height + ", " + late + " frames late: " + good + " right clicks, " + bad + " wrong, " + after + " after it was in, " + (done / Math.Max(1, good) * 1000).ToString("0") + " ms each");
        }
        Rectangle g1 = new Rectangle(0, 0, 1920, 1009); bool calm = true; foreach (Color c in new Color[] { Color.White, Color.Black, Color.FromArgb(32, 44, 60) }) if (SpearEye.Find(Draw(g1, 0, 0, false, false, c), 1009) != null) calm = false; if (SpearEye.Find(Draw(g1, 0.3, 0, false, true, Color.FromArgb(32, 44, 60)), 1009) != null || SpearEye.Find(Draw(g1, 0.3, 0, false, false, Color.FromArgb(32, 44, 60)), 1009) != null) calm = false;
        pass &= calm; log.AppendLine((calm ? "PASS" : "FAIL") + " no spear game where there is none, nor in the usual reel"); return pass;
    }
}