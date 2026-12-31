// Harpoon guns: finds the round PULL buttons, and tells the ones to click from the ones to leave alone.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;

class PullButton { public double X, Y, R; public int Kind; public string Read = ""; public double Ring; public const int Pull = 1, Face = 2, Bad = 3, Other = 0; }

static class PullEye
{
    static readonly double[] Ux = new double[40], Uy = new double[40]; static PullEye() { for (int a = 0; a < 40; a++) { Ux[a] = Math.Cos(a * Math.PI / 20); Uy[a] = Math.Sin(a * Math.PI / 20); } }
    // Every circle about the size of a button, clearest first. Works on a small copy: each edge votes for the middles it could belong to.
    public static List<PullButton> Circles(Frame f, double k)
    {
        int q = Math.Max(2, (int)Math.Round(4 * k)), w = f.W / q, h = f.H / q, lo = Math.Max(5, (int)(30 * k / q)), hi = (int)(112 * k / q); List<PullButton> all = new List<PullButton>(); if (w < 40 || h < 40) return all;
        int[] c = new int[w * h * 3];
        System.Threading.Tasks.Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0; for (int i = 0; i < 4; i++) { int p = f.Px[(y * q + (i >> 1) * (q / 2)) * f.W + x * q + (i & 1) * (q / 2)]; r += (p >> 16) & 255; g += (p >> 8) & 255; b += p & 255; }
                int o = (y * w + x) * 3; c[o] = r >> 2; c[o + 1] = g >> 2; c[o + 2] = b >> 2;
            }
        });
        float[] gx = new float[w * h], gy = new float[w * h], mag = new float[w * h]; float[] votes = new float[w * h];
        System.Threading.Tasks.Parallel.For(1, h - 1, () => new float[w * h], (y, state, mine) => { for (int x = 1; x < w - 1; x++)
        {
            int o = y * w + x; float best = 0;
            for (int i = 0; i < 3; i++) { float dx = c[(o + 1) * 3 + i] - c[(o - 1) * 3 + i], dy = c[(o + w) * 3 + i] - c[(o - w) * 3 + i], m = dx * dx + dy * dy; if (m > best) { best = m; gx[o] = dx; gy[o] = dy; } }
            if (best < 26 * 26) continue; best = (float)Math.Sqrt(best); mag[o] = best; gx[o] /= best; gy[o] /= best;
            for (int side = -1; side <= 1; side += 2) for (int r = lo; r <= hi; r++) { int cx = (int)(x + side * r * gx[o] + 0.5f), cy = (int)(y + side * r * gy[o] + 0.5f); if (cx < 1 || cy < 1 || cx >= w - 1 || cy >= h - 1) break; mine[cy * w + cx]++; }
        } return mine; }, mine => { lock (votes) for (int o = 0; o < votes.Length; o++) votes[o] += mine[o]; });
        float[] sum = new float[w * h]; for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int o = y * w + x; sum[o] = 2 * votes[o] + votes[o - 1] + votes[o + 1] + votes[o - w] + votes[o + w] + 0.5f * (votes[o - w - 1] + votes[o - w + 1] + votes[o + w - 1] + votes[o + w + 1]); }
        for (int n = 0; n < 14; n++)
        {
            int at = 0; for (int o = 0; o < sum.Length; o++) if (sum[o] > sum[at]) at = o; if (sum[at] < 40) break; int X = at % w, Y = at / w; double bestSeen = 0, bestR = 0, bx = X, by = Y;
            for (int jy = -1; jy <= 1; jy++) for (int jx = -1; jx <= 1; jx++) for (double r = lo; r <= hi; r += 0.5)
            {
                int got = 0; for (int a = 0; a < 40; a++) { double ux = Ux[a], uy = Uy[a]; int x = (int)(X + jx + r * ux + 0.5), y = (int)(Y + jy + r * uy + 0.5); if (x < 1 || y < 1 || x >= w - 1 || y >= h - 1) continue; int o = y * w + x; if (mag[o] > 0 && Math.Abs(gx[o] * ux + gy[o] * uy) > 0.86) got++; }
                if (got > bestSeen) { bestSeen = got; bestR = r; bx = X + jx; by = Y + jy; }
            }
            for (int y = Math.Max(0, Y - 5); y <= Math.Min(h - 1, Y + 5); y++) for (int x = Math.Max(0, X - 5); x <= Math.Min(w - 1, X + 5); x++) sum[y * w + x] = 0;
            if (bestSeen >= 22) { PullButton b = new PullButton(); b.X = (bx + 0.5) * q; b.Y = (by + 0.5) * q; b.R = bestR * q; b.Ring = bestSeen / 40; bool twice = false; foreach (PullButton a in all) if (Math.Abs(a.X - b.X) < 20 * k && Math.Abs(a.Y - b.Y) < 20 * k) twice = true; if (!twice) all.Add(b); }
        }
        return all;
    }

    static int Mid(List<int> v) { v.Sort(); return v.Count == 0 ? 0 : v[v.Count / 2]; }
    static int At(Frame f, double x, double y) { int X = (int)x, Y = (int)y; return X < 0 || Y < 0 || X >= f.W || Y >= f.H ? 0 : f.Px[Y * f.W + X]; }

    // The colour of the button itself, above and below its writing.
    public static Color Fill(Frame f, PullButton b)
    {
        List<int> r = new List<int>(), g = new List<int>(), u = new List<int>();
        for (int s = -1; s <= 1; s += 2) for (int a = -4; a <= 4; a++) for (double d = 0.5; d < 0.75; d += 0.1) { int p = At(f, b.X + a * 0.09 * b.R, b.Y + s * d * b.R); r.Add((p >> 16) & 255); g.Add((p >> 8) & 255); u.Add(p & 255); }
        return Color.FromArgb(Mid(r), Mid(g), Mid(u));
    }
    // The dots that take progress away: nearly black, but clearly violet. Every good button is grey, see-through or a much brighter blue.
    public static bool Dark(Color c) { return c.B >= 50 && c.B <= 150 && c.R + c.G + c.B < 268 && c.B > 1.55 * Math.Max(c.R, c.G) && c.B - Math.Max(c.R, c.G) >= 28; }
    static bool Spent(Color c) { return c.R > 170 && c.G < 90 && c.B < 100; } // a button that ran out flashes red

    static bool White(int p) { return ((p >> 16) & 255) > 185 && ((p >> 8) & 255) > 185 && (p & 255) > 185; }
    // The snowman's face: two eyes, nothing between them, and a mouth.
    static bool FaceIn(Frame f, PullButton b)
    {
        for (double dy = -0.06; dy <= 0.061; dy += 0.03) for (double dx = -0.06; dx <= 0.061; dx += 0.03)
        {
            double x = b.X + dx * b.R, y = b.Y + dy * b.R, r = b.R; if (!White(At(f, x - 0.35 * r, y - 0.38 * r)) || !White(At(f, x + 0.35 * r, y - 0.38 * r))) continue;
            if (White(At(f, x, y - 0.38 * r)) || White(At(f, x, y - 0.1 * r)) || White(At(f, x, y - 0.65 * r)) || White(At(f, x - 0.35 * r, y - 0.12 * r)) || White(At(f, x + 0.35 * r, y - 0.12 * r)) || White(At(f, x - 0.62 * r, y - 0.38 * r)) || White(At(f, x + 0.62 * r, y - 0.38 * r))) continue;
            int mouth = 0; for (int i = -9; i <= 9; i++) for (double m = 0.15; m <= 0.32; m += 0.02) if (White(At(f, x + i * 0.02 * r, y + m * r))) { mouth++; break; } if (mouth >= 6) return true;
        }
        return false;
    }

    public static bool SaysPull(string s)
    {
        string t = ""; foreach (char c in s.ToUpperInvariant()) if (char.IsLetterOrDigit(c) || c == '!' || c == '|') t += c == 'I' || c == '1' || c == '!' || c == '|' ? 'L' : c == '0' ? 'O' : c;
        return t.Contains("PUL") || t.Contains("ULL") || t.Contains("PLLL") || t.Contains("POLL") || t.Contains("PUUL");
    }
    static string Words(Frame f, PullButton b)
    {
        int w = (int)(1.7 * b.R), h = (int)(0.9 * b.R), x0 = (int)(b.X - w / 2), y0 = (int)(b.Y - h / 2); if (x0 < 0 || y0 < 0 || x0 + w > f.W || y0 + h > f.H || h < 10) return ""; Frame c = f.Cut(x0, y0, w, h);
        using (Bitmap m = new Bitmap(w, h, PixelFormat.Format32bppRgb))
        {
            BitmapData d = m.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); System.Runtime.InteropServices.Marshal.Copy(c.Px, 0, d.Scan0, c.Px.Length); m.UnlockBits(d);
            string s = ""; foreach (KeyValuePair<string, RectangleF> p in RodName.Read(m, h < 50 ? 3 : 2)) s += p.Key; return s;
        }
    }

    // What a circle is. Reading takes a moment, so only what could be a button gets that far.
    public static void Judge(Frame f, PullButton b)
    {
        Color c = Fill(f, b); if (Spent(c)) return; if (Dark(c)) { b.Kind = PullButton.Bad; return; }
        if (b.Ring >= 0.8 && c.R < 120 && c.G < 120 && c.B < 120 && FaceIn(f, b)) { b.Kind = PullButton.Face; return; }
        b.Read = Words(f, b); if (SaysPull(b.Read)) b.Kind = PullButton.Pull;
    }

    // The buttons on the screen. The clearest circle comes first, and others around the same middle are only parts of it. Bad ones are looked for before anything is read.
    public static List<PullButton> Buttons(Frame f, double k, Action<PullButton> likely = null)
    {
        List<PullButton> all = Circles(f, k), found = new List<PullButton>(); all.Sort((a, b) => b.Ring.CompareTo(a.Ring));
        foreach (PullButton b in all) if (Dark(Fill(f, b)) && b.Ring >= 0.7 && b.R < 75 * k) { b.Kind = PullButton.Bad; Keep(found, b); }
        int read = 0; foreach (PullButton b in all) { if (b.Kind != 0 || Inside(found, b)) continue; if (b.Ring < 0.6 || ++read > 4) continue; if (likely != null && b.Ring >= 0.85) { Color c = Fill(f, b); if (Math.Max(c.R, Math.Max(c.G, c.B)) < 110) likely(b); } Judge(f, b); if (b.Kind == PullButton.Pull || b.Kind == PullButton.Face) { found.Add(b); read = Math.Max(read, 2); } }
        return found;
    }
    static bool Inside(List<PullButton> l, PullButton b) { foreach (PullButton a in l) if (Far(a, b) < 0.6 * Math.Max(a.R, b.R)) return true; return false; }
    static void Keep(List<PullButton> l, PullButton b) { if (!Inside(l, b)) l.Add(b); }
    static double Far(PullButton a, PullButton b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

    // How strongly the ring of a button stands out from its inside, all around. The game lights the ring once it has noticed the mouse on the button; a click before that counts as a miss.
    public static int Glow(Frame f, PullButton b)
    {
        List<int> all = new List<int>(); for (int i = 0; i < 32; i++)
        {
            double cx = Math.Cos(i * Math.PI / 16), cy = Math.Sin(i * Math.PI / 16); int ix = (int)(b.X + 0.74 * b.R * cx), iy = (int)(b.Y + 0.74 * b.R * cy); if (ix < 0 || iy < 0 || ix >= f.W || iy >= f.H) continue; int inner = f.Px[iy * f.W + ix], best = 0;
            for (double r = 0.84; r <= 1.0; r += 0.02) { int x = (int)(b.X + r * b.R * cx), y = (int)(b.Y + r * b.R * cy); if (x < 0 || y < 0 || x >= f.W || y >= f.H) continue; int p = f.Px[y * f.W + x], up = Math.Max(((p >> 16) & 255) - ((inner >> 16) & 255), Math.Max(((p >> 8) & 255) - ((inner >> 8) & 255), (p & 255) - (inner & 255))); best = Math.Max(best, up); }
            all.Add(best);
        }
        if (all.Count < 12) return 0; all.Sort(); return all[all.Count / 3];
    }
    static int Gap(int p, int q) { return Math.Max(Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255)), Math.Max(Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255)), Math.Abs((p & 255) - (q & 255)))); }
    public static Rectangle BarArea(Rectangle g) { double k = g.Height / 1009.0; int w = (int)(0.42 * g.Width), h = (int)Math.Min(g.Height / 3, Math.Max(80, 90 * k)); return new Rectangle(g.X + (g.Width - w) / 2, g.Bottom - h, w, h); }
    // The thin progress bar at the bottom, there as long as a fish is on the harpoon. How full it is, or -1. Its size may differ between windows, so it is
    // known by its shape: two upright ends equally far from the middle, over a few rows only. (The hotbar's slots are much taller.)
    public static double Bar(Frame f, int gameWidth)
    {
        int mid = f.W / 2, lo = (int)(0.09 * gameWidth), hi = Math.Min(mid - 5, (int)(0.2 * gameWidth)); int[] run = new int[hi + 1];
        for (int y = 0; y < f.H; y++) for (int d = lo; d <= hi; d++)
        {
            bool ends = End(f, mid - d, y) && End(f, mid + d, y); if (ends) { run[d]++; continue; }
            int tall = run[d]; run[d] = 0; if (tall < 6 || tall > 24) continue;
            int row = y - 1 - tall / 2, dark = 0, light = 0, last = 0, mixed = 0, x0 = mid - d + 5, x1 = mid + d - 5;
            for (int i = 0; i < 100; i++) { int p = f.Px[row * f.W + x0 + i * (x1 - x0) / 99]; int m = Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)); if (m > 112) { light++; last = i + 1; } else dark++; }
            for (int i = 0; i < last; i++) { int p = f.Px[row * f.W + x0 + i * (x1 - x0) / 99]; if (Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)) <= 112) mixed++; }
            if (mixed > 6) continue; // full on the left, dark on the right, nothing in between
            int above = 0; for (int i = 5; i < 95; i += 3) { int x = x0 + i * (x1 - x0) / 99; if (Edge(f, x, y - tall)) above++; } if (above < 18) continue; // a clean upper edge all along
            return last / 100.0;
        }
        return -1;
    }
    public static int Seen = 28; // how much a line of the bar has to stand out
    static bool End(Frame f, int x, int y) { int o = y * f.W + x; return Gap(f.Px[o - 2], f.Px[o + 2]) > Seen || Gap(f.Px[o - 3], f.Px[o + 1]) > Seen || Gap(f.Px[o - 1], f.Px[o + 3]) > Seen; }
    static bool Edge(Frame f, int x, int y) { for (int d = -2; d <= 2; d++) { int a = y + d - 1, b = y + d + 1; if (a >= 0 && b < f.H && Gap(f.Px[a * f.W + x], f.Px[b * f.W + x]) > Seen) return true; } return false; }

    // The aiming dot around the cursor: 1 when it is red, so a shot would hit; 0 when it is white; -1 when there is none.
    public const int DotArea = 25;
    public static int Dot(Frame f)
    {
        int red = 0, white = 0, core = 0; for (int y = 0; y < f.H; y++) for (int x = 0; x < f.W; x++)
        {
            int p = f.Px[y * f.W + x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; bool isRed = r > 200 && g < 95 && b < 95; if (isRed) red++; else if (r > 235 && g > 235 && b > 235) white++;
            if (isRed && Math.Abs(x - f.W / 2) <= 2 && Math.Abs(y - f.H / 2) <= 2) core++;
        }
        if (core >= 18 && red >= 25 && red <= 150) return 1; return white >= 25 && white < 200 ? 0 : -1; // red all around is a flash or lava, not the dot
    }
}

partial class Worker
{
    // Testing only: another screen to look at, and somebody else to do the clicking.
    public Func<Rectangle, Frame> HpEye; public Action<Point, bool> HpHand; public Action<bool> HpTurn; public Func<Rectangle> HpGame; public Action<string> PeekHarpoon; public int Pulls, Shots;
    bool HpFocus(out Rectangle g) { if (HpGame != null) { g = HpGame(); return true; } return Focused(out g); }
    Frame HpGrab(Rectangle r) { return HpEye != null ? HpEye(r) : Frame.Grab(r); }
    bool HpWait(int ms) { double end = Now + ms / 1000.0; Rectangle r; while (Now < end) { if (!Running || !HpFocus(out r)) return false; Thread.Sleep(Math.Max(1, Math.Min(10, (int)((end - Now) * 1000)))); } return true; }
    void HpMove(Point p) { if (HpHand != null) HpHand(p, false); else MoveTo(p.X, p.Y); }
    // The game only notices the mouse while it moves, so it never rests quite still on a target.
    int hpStep = 2; void HpNudge() { if (HpHand != null) return; Rectangle r; if (!Focused(out r)) return; hpStep = -hpStep; Native.mouse_event(1, hpStep, 0, 0, UIntPtr.Zero); }
    // A red flash around the mouse means the game did not take the press: stay longer on the next ones.
    void HpMissed(Frame f, Point at)
    {
        int red = 0, all = 0; for (int y = Math.Max(0, at.Y - 20); y < Math.Min(f.H, at.Y + 20); y++) for (int x = Math.Max(0, at.X - 20); x < Math.Min(f.W, at.X + 20); x++) { int c = f.Px[y * f.W + x]; all++; if (((c >> 16) & 255) > 185 && ((c >> 8) & 255) < 105 && (c & 255) < 105) red++; }
        if (red <= 0.6 * all) return; hover = Math.Min(0.26, hover + 0.03); pressed = -99; if (PeekHarpoon != null) PeekHarpoon("miss");
    }
    bool HpClick(Point p, bool there)
    {
        if (!there) { HpMove(p); if (!HpWait(17)) return false; } // one game frame to notice the cursor, one to notice the press
        if (HpHand != null) HpHand(p, true); else { Mouse(true); Thread.Sleep(17); Mouse(false); } return true;
    }

    // Presses a PULL! button the way a hand does: onto it, along with it for a moment, then down. The game first has to notice the mouse on the button (its ring lights up); a click before that is a miss.
    double hover = 0.06, pressed = -99; Point pressedAt;
    bool HpPress(PullButton b, Point at, Rectangle game, double k, bool again, double from)
    {
        double x = b.X + game.X, y = b.Y + game.Y, r = b.R, ox = at.X - x, oy = at.Y - y, need = again ? 0.05 : hover; int first = -1, glow = 0; if (from < 0) { HpMove(at); from = Now; }
        do
        {
            HpNudge(); if (!HpWait(10)) return false; int half = (int)(1.7 * r); Rectangle a = Rectangle.Intersect(new Rectangle((int)x - half, (int)y - half, 2 * half, 2 * half), game); if (a.Width < 40 || a.Height < 40) break;
            Frame f = HpGrab(a); PullButton now = null; double near = 0.7 * r; List<PullButton> all = PullEye.Circles(f, k);
            foreach (PullButton c in all) { double cx = c.X + a.X, cy = c.Y + a.Y; if (c.Ring >= 0.7 && c.R < 75 * k && PullEye.Dark(PullEye.Fill(f, c)) && (cx - at.X) * (cx - at.X) + (cy - at.Y) * (cy - at.Y) < (c.R + 16 * k) * (c.R + 16 * k)) return false; /* a bad dot came along */ double d = Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y)); if (c.Ring >= 0.75 && c.R > 0.75 * r && c.R < 1.7 * r && d < near) { near = d; now = c; } }
            if (now == null) continue; x = now.X + a.X; y = now.Y + a.Y; r = now.R; double off = Math.Sqrt((at.X - x) * (at.X - x) + (at.Y - y) * (at.Y - y)); if (off > 0.3 * r && off > Math.Sqrt(ox * ox + oy * oy) + 0.1 * r) { at = new Point((int)(x + ox), (int)(y + oy)); HpMove(at); }
            glow = PullEye.Glow(f, now); if (first < 0) first = glow; else if (Now - from > 0.05 && glow >= 110 && glow > first + 60) break;
        } while (Now - from < need);
        if (PeekHarpoon != null) PeekHarpoon("press kind " + b.Kind + " r " + (int)r + " after " + (int)(1000 * (Now - from)) + " ms, glow " + first + " to " + glow); HpClick(at, true); pressed = Now; pressedAt = at; return true;
    }
    // Harpoon guns. Passive: the player shoots, this does the pulling. Active: it also looks around for fish and shoots them.
    void HarpoonLoop()
    {
        bool active = Cfg.Harpoon == "Active" && !WatchOnly; double began = Now, tick = Now, barAt = -99, buttonAt = -99, clickAt = -99, lookAt = -99, rodAt = -99, barFill = 0, fightFrom = 0, busyAt = -99; bool fight = false, barWorks = false;
        PullButton last = null; List<KeyValuePair<double, PullButton>> bad = new List<KeyValuePair<double, PullButton>>(); List<KeyValuePair<double, Point>> duds = new List<KeyValuePair<double, Point>>(); int empty = 0; Game = null; Last = new Seen(); Rod = "";
        while (Running)
        {
            Rectangle game; string mode = active ? "Harpoon: " : "Passive: "; if (active && Cfg.AutoStop == "On" && Now - began > Cfg.AutoStopMin * 60) { Status = "Stopped: reached the auto-stop time"; return; }
            if (!HpFocus(out game)) { Status = "Paused: click into Roblox to continue"; tick = Now; fight = false; Thread.Sleep(150); continue; }
            if (active || fight) BusySeconds += Now - tick; tick = Now; double k = game.Height / 1009.0;
            if (!fight && HpEye == null && Now - rodAt > 30) // this app never plays with a certain rod in the hotbar
            {
                string name, kind; int filled; Status = mode + "reading your hotbar"; if (!RodName.Look(Frame.Shot, game, out name, out kind, out filled)) { Status = BannedText; return; } rodAt = Now;
            }
            double seen = Now; Rectangle strip = PullEye.BarArea(game); Frame whole = fight ? HpGrab(game) : null; double bar = PullEye.Bar(whole != null ? whole.Cut(strip.X - game.X, strip.Y - game.Y, strip.Width, strip.Height) : HpGrab(strip), game.Width); if (bar < 0.01 && (!fight || barFill > 0.2)) bar = -1; /* an empty one never starts a fight, and a good one never empties at once */ if (bar >= 0) { barAt = seen; barFill = bar; barWorks = true; }
            bool look = bar >= 0 || fight || !barWorks && Now - lookAt > 0.3;
            if (look)
            {
                if (whole == null) { seen = Now; whole = HpGrab(game); } lookAt = seen; double wait = Math.Max(0.15, Steer / 1000.0 + 0.09), early = -1; Point earlyAt = Point.Empty;
                if (seen - pressed > 0.2) pressed = -99; else if (seen - pressed > 0.03) HpMissed(whole, new Point(pressedAt.X - game.X, pressedAt.Y - game.Y));
                // Goes to the next button while it is still being read. It is only pressed once it is known to be a good one.
                List<PullButton> all = PullEye.Buttons(whole, k, b => { Point q; if (!fight || WatchOnly || early >= 0 || last != null && Math.Abs(last.X - b.X) < 70 * k && Math.Abs(last.Y - b.Y) < 70 * k && seen - clickAt <= wait || !Clear(b, bad, k, out q)) return; q.Offset(game.Location); HpMove(q); early = Now; earlyAt = q; }); bad.RemoveAll(q => seen - q.Key > 0.7);
                foreach (PullButton b in all) // a flash over a bad dot can hide its colour for a moment, so where one was is remembered
                    if (b.Kind == PullButton.Pull && b.R < 62 * k) foreach (KeyValuePair<double, PullButton> q in bad) if (Math.Abs(q.Value.X - b.X) < 34 * k && Math.Abs(q.Value.Y - b.Y) < 34 * k && Math.Abs(q.Value.R - b.R) < 14 * k) b.Kind = PullButton.Bad;
                foreach (PullButton b in all) if (b.Kind == PullButton.Bad) { bad.RemoveAll(q => Math.Abs(q.Value.X - b.X) < 40 * k && Math.Abs(q.Value.Y - b.Y) < 40 * k); bad.Add(new KeyValuePair<double, PullButton>(seen, b)); }
                PullButton pick = null; foreach (PullButton b in all) if (b.Kind == PullButton.Pull || b.Kind == PullButton.Face) { buttonAt = seen; if (pick == null || b.Ring > pick.Ring + 0.15) pick = b; }
                if (!fight && (bar >= 0 || pick != null)) { fight = true; fightFrom = seen - 0.01; empty = 0; barFill = Math.Max(0, bar); Fill = 0; if (PeekHarpoon != null) PeekHarpoon("fight"); }
                if (fight) { Fill = barFill; Status = mode + (WatchOnly ? "a fish is on the harpoon" : "pulling it in"); }
                if (pick != null && !WatchOnly)
                {
                    // The picture has to be newer than what the last click did, or the same button would be clicked twice. A miss costs progress.
                    bool same = last != null && Math.Abs(last.X - pick.X) < 70 * k && Math.Abs(last.Y - pick.Y) < 70 * k; Point at;
                    if ((!same || seen - clickAt > wait) && seen - clickAt > 0.04 && Clear(pick, bad, k, out at)) { at.Offset(game.Location); if (HpPress(pick, at, game, k, same && pick.Kind == PullButton.Face, early >= 0 && at == earlyAt ? early : -1)) { clickAt = Now; last = pick; Pulls++; } }
                }
                bool landed = barAt >= fightFrom && barFill > 0.6 && seen - barAt > 0.2 && pick == null && seen - clickAt < 1; /* the bar goes as soon as the last pull lands it */
                if (fight && (landed || seen - barAt > 0.7 && seen - buttonAt > 0.7 && seen - clickAt > 0.5))
                {
                    fight = false; last = null; bad.Clear(); Fill = 0; Reels++; bool got = barAt >= fightFrom ? clickAt > Math.Max(barAt, buttonAt) - 0.9 && barFill > 0.3 : clickAt >= buttonAt - 0.1; /* without a bar to see (dark water): a button that ran out was not clicked last */ if (got) { Caught++; Status = "Caught one"; } else { Lost++; Status = "It got away"; } if (PeekHarpoon != null) PeekHarpoon(got ? "caught" : "lost"); // the pull that lands it comes right before the bar goes
                    busyAt = Now; if (active) HpWait(landed ? 20 : 500); continue;
                }
                if (fight || !active && pick != null) { Thread.Sleep(1); continue; }
            }
            if (!active) { Status = Status == "Caught one" || Status == "It got away" ? Status : mode + (WatchOnly ? "watching for the harpoon mini-game" : "shoot a fish whenever you like"); Thread.Sleep(30); continue; }

            // Nothing on the harpoon: go straight to the fish the game marks, and shoot as soon as the aiming dot turns red on one.
            List<Target> fish = FishEye.Find(HpGrab(game), k); double found = Now; int tried = 0; bool shot = false;
            foreach (Target t in fish)
            {
                Point to = new Point(game.X + (int)t.X, game.Y + (int)t.Y); bool dud = false; foreach (KeyValuePair<double, Point> q in duds) if (Math.Abs(q.Value.X - to.X) < 26 * k && Math.Abs(q.Value.Y - to.Y) < 18 * k) dud = true; if (dud || !OnGame(to)) continue;
                if (++tried > 3 || Now - found > 0.45) break; Status = mode + "aiming at a fish"; HpMove(to); Rectangle dot = new Rectangle(to.X - PullEye.DotArea / 2, to.Y - PullEye.DotArea / 2, PullEye.DotArea, PullEye.DotArea);
                bool red = false; double until = Now + Math.Max(0.2, Steer / 1000.0 + 0.1); double whiteAt = -1; while (!red && Now < until && HpWait(8)) { HpNudge(); int d = PullEye.Dot(HpGrab(dot)); red = d == 1; if (d == 0 && whiteAt < 0) whiteAt = Now; if (whiteAt > 0 && Now - whiteAt > 0.05) break; } // the dot follows the cursor a little later on slow PCs
                if (!Running || !HpFocus(out game)) break; if (!red) { duds.Add(new KeyValuePair<double, Point>(Now, to)); continue; }
                shot = true; empty = 0; Status = mode + "shot at a fish";
                // Nothing shows whether the gun is still loading, and a press then does nothing. So it keeps pressing as long as the dot is red, until the fish is on.
                for (double start = Now; Now - start < (barWorks ? 2.5 : 0.5); )
                {
                    HpClick(to, true); busyAt = Now; Shots++; if (PeekHarpoon != null) PeekHarpoon("shot"); bool on = false;
                    for (double next = Now + 0.1; Now < next && !on; ) { HpNudge(); if (!HpWait(8)) break; on = PullEye.Bar(HpGrab(PullEye.BarArea(game)), game.Width) >= 0.01; }
                    if (on || !Running || !HpFocus(out game) || PullEye.Dot(HpGrab(dot)) != 1) break;
                }
                break;
            }
            if (shot || tried > 0) continue; // there may be more of them, and they swim
            if (Now - busyAt < 1.5) { duds.Clear(); HpWait(20); continue; } /* the harpoon may still be flying, or the gun loading: no reason to look elsewhere yet */
            empty++; Status = mode + (empty >= 8 ? "no fish in reach. Hold your harpoon gun and stand closer to some" : "turning to look for fish"); duds.Clear(); if (HpTurn != null) HpTurn(true); else { KeyEdge(0x27, true); HpWait(330); KeyEdge(0x27, false); } HpWait(200);
        }
    }
    // False where another window, such as this app's own small one, covers the game.
    bool OnGame(Point p) { if (HpGame != null) return true; IntPtr was = Native.Exact(); try { Native.POINT q = new Native.POINT(); q.X = p.X; q.Y = p.Y; return Native.GetAncestor(Native.WindowFromPoint(q), 2) == Native.GetForegroundWindow(); } finally { Native.Usual(was); } }    // The middle of a button, or as near to it as leaves room to every bad dot. False when there is no such place now.
    static bool Clear(PullButton b, List<KeyValuePair<double, PullButton>> bad, double k, out Point at)
    {
        at = new Point((int)b.X, (int)b.Y); double best = 1e9;
        for (double r = 0; r <= 0.66; r += 0.11) for (int a = 0; a < (r == 0 ? 1 : 16); a++)
        {
            double x = b.X + r * b.R * Math.Cos(a * Math.PI / 8), y = b.Y + r * b.R * Math.Sin(a * Math.PI / 8); bool ok = true;
            foreach (KeyValuePair<double, PullButton> q in bad) { double dx = q.Value.X - x, dy = q.Value.Y - y, room = q.Value.R + 20 * k; if (dx * dx + dy * dy < room * room) ok = false; }
            if (ok && r < best) { best = r; at = new Point((int)x, (int)y); }
        }
        return best < 1;
    }
}
