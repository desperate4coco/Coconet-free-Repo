// Rods with a panel or a question of their own. Everything here only looks at the screen.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

static class PanelEye
{
    public static int Lum(Frame f, double x, double y) { int a = (int)Math.Round(x), b = (int)Math.Round(y); return a < 0 || b < 0 || a >= f.W || b >= f.H ? -1 : View.Lum(f.Px[b * f.W + a]); }
    public static double Median(List<double> v) { if (v.Count == 0) return 0; List<double> s = new List<double>(v); s.Sort(); return s[s.Count / 2]; }
    // The middle brightness of every column over some rows, so that a slash or an arrow across a few of them does not count.
    public static double[] Columns(Frame f, double from, double to, int n, bool most = false) // most: the strongest of the three colors instead of the brightness
    {
        double k = f.W / 778.0; double[] c = new double[f.W]; int[] v = new int[n];
        for (int x = 0; x < f.W; x++) { for (int i = 0; i < n; i++) { int y = Math.Max(0, Math.Min(f.H - 1, (int)Math.Round((from + (to - from) * i / (n - 1)) * k))); int p = f.Px[y * f.W + x]; v[i] = most ? Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)) : View.Lum(p); } Array.Sort(v); c[x] = v[n / 2]; }
        return c;
    }
    // A progress bar that is dark as far as it is full and lighter from there on.
    public static double DarkFill(Frame f, double from, double to)
    {
        double k = f.W / 778.0, best = 0; double[] c = Columns(f, from, to, 5); int a = (int)Math.Round(182 * k), b = (int)Math.Round(596 * k), n = Math.Max(3, (int)Math.Round(7 * k)), at = -1;
        for (int x = a + 2; x < b - 2; x++)
        {
            double l = 0, r = 0; int nl = 0, nr = 0; for (int i = 0; i < n; i++) { if (x - 1 - i >= a) { l += c[x - 1 - i]; nl++; } if (x + 1 + i < b) { r += c[x + 1 + i]; nr++; } }
            l /= nl; r /= nr; double jump = r - l; if (jump < Math.Max(7, r * 0.22) || Math.Abs(c[x + 1] - c[Math.Min(b - 1, x + n)]) > jump * 0.6) continue; if (jump <= best) continue;
            List<double> far = new List<double>(); for (int i = (int)(16 * k); i < 40 * k && x + i < b; i++) far.Add(c[x + i]); if (far.Count > 5 && Median(far) < l + jump * 0.5) continue; // only a glint that runs along it: behind that it is dark again
            best = jump; at = x;
        }
        return at < 0 ? -1 : (at - a) / (double)(b - a);
    }
}

// Darkheart: a black marker on a black bar, and every slash turns the whole screen black for a moment. Then the bar is gone, and of the
// marker only a thin pale outline is left. The bar keeps its size, and while it is out of sight the steering goes by what was sent.
class Dark : MiniGame
{
    double fish = 0.5, mid = 0.5; int unseen = 99, reads, lost; readonly List<double> widths = new List<double>();
    public Dark() { Doing = "following the outline through the dark"; }
    public override bool Own { get { return reads >= 3; } } // a skin may look different: only once it has proven to know the panel
    public override bool Resets { get { return true; } } // a heart saves a snapped line and sets the progress back
    public override double Shaky { get { return 0.3; } }

    public override bool Fish(Frame f, out double at)
    {
        double k = f.W / 778.0, best = 0; int w = f.W, r = Math.Max(1, (int)Math.Round(1.5 * k)); at = fish;
        int y0 = (int)Math.Round(76 * k), y1 = (int)Math.Round(131 * k), step = Math.Max(1, (int)Math.Round(3 * k)); int a = (int)Math.Floor(3 * k), b = (int)Math.Ceiling(5.5 * k);
        for (int x = b; x < w - b; x++)
        {
            bool near = unseen < 30 && Math.Abs(x / (double)w - fish) < 0.05 + 0.01 * unseen; int n = 0, good = 0, black = 0; double sum = 0;
            for (int y = y0; y <= y1; y += step, n++)
            {
                int o = y * w + x, inside = 0, left = 0, right = 0; for (int i = -r; i <= r; i++) inside += View.Lum(f.Px[o + i]); inside /= 2 * r + 1;
                for (int i = a; i <= b; i++) { left = Math.Max(left, View.Lum(f.Px[o - i])); right = Math.Max(right, View.Lum(f.Px[o + i])); }
                if (inside < 60) black++; int less = Math.Min(left, right) - inside; if (less > 9 && inside < 60) { good++; sum += Math.Min(60, less); }
                if (n - good > 8) break;
            }
            if (good < (near ? 12 : 14) || black < good) continue; double score = sum + good * 12 + (near ? 120 : 0); if (score > best) { best = score; at = x; }
        }
        if (best == 0) { unseen++; at = fish; return false; }
        // The middle between the two sides of the outline.
        double s = 0, m = 0; for (int x = (int)at - b; x <= (int)at + b; x++) { if (x < 1 || x >= w - 1) continue; double l = 0; for (int y = y0; y <= y1; y += step) l += Math.Min(70, View.Lum(f.Px[y * w + x])); m = Math.Max(m, l); }
        int c0 = -1, c1 = -1; double low = 1e9; for (int x = (int)at - b; x <= (int)at + b; x++) { if (x < 0 || x >= w) continue; double l = 0; for (int y = y0; y <= y1; y += step) l += Math.Min(70, View.Lum(f.Px[y * w + x])); low = Math.Min(low, l); }
        for (int x = (int)at - b; x <= (int)at + b; x++) { if (x < 0 || x >= w) continue; double l = 0; for (int y = y0; y <= y1; y += step) l += Math.Min(70, View.Lum(f.Px[y * w + x])); if (l < low + (m - low) * 0.4) { if (c0 < 0) c0 = x; c1 = x; s++; } }
        if (c0 >= 0) at = (c0 + c1) / 2.0; at = (at + 0.5) / w; fish = at; unseen = 0; return true;
    }

    public override bool Bar(Frame f, out double left, out double right)
    {
        left = right = 0; double k = f.W / 778.0; int w = f.W; double[] c = PanelEye.Columns(f, 89, 120, 11, true), s = (double[])c.Clone(); Array.Sort(s);
        double low = s[w / 25], high = s[(int)(w * 0.75)]; if (widths.Count > 0 && PanelEye.Median(widths) > 0.6) high = s[(int)(w * 0.95)]; if (high - low < 6 || low > 40 || low > high * 0.62) { lost++; return false; }
        double cut = low + (high - low) * 0.45, wide = widths.Count > 0 ? PanelEye.Median(widths) : 0; int start = -1, last = -1, best = 0, a = 0, b = 0, black = 0;
        for (int x = 0; x <= w; x++) // the marker, the arrow and a slash make holes in it
        {
            if (x < w && c[x] < cut) { if (start < 0) { start = x; black = 0; } last = x; black++; }
            else if (start >= 0 && (x == w || x - last > 24 * k)) { if (last - start > best && black > (last - start) * 0.62) { best = last - start; a = start; b = last + 1; } start = -1; }
        }
        if (best < 40 * k) { lost++; return false; }
        double l = a / (double)w, r = b / (double)w, size = r - l;
        if (widths.Count >= 3 && Math.Abs(size - wide) > 0.012)
        {
            if (size < wide * 0.5 || size > wide * 1.6) { lost++; return false; }
            if (size > wide && unseen == 0 && fish > r - 0.014) r = l + wide; else if (size > wide && unseen == 0 && fish < l + 0.014) l = r - wide; /* the black marker stands right beside it */
            else if (l < 0.006) l = r - wide; else if (r > 0.994) r = l + wide; else if (Math.Abs(l + wide / 2 - mid) < Math.Abs(r - wide / 2 - mid)) r = l + wide; else l = r - wide; // one end runs into something dark: go by the other
            if (Math.Abs((l + r) / 2 - mid) > 0.08 + 0.02 * Math.Min(20, lost)) { lost++; return false; }
        }
        else if (widths.Count < 60 && high - low > 20 && l > 0.01 && r < 0.99) widths.Add(size);
        left = Math.Max(0, l); right = Math.Min(1, r); mid = (left + right) / 2; lost = 0; if (unseen == 0 && low < 30 && widths.Count > 0) reads++; return true;
    }
    public override double Progress(Frame f) { return PanelEye.DarkFill(f, 160, 165); }
}

// Wingripper: no text above the reel. The bar is a grey box with round corners that reaches 13 past its real ends; the marker is a black
// pin in a pale ring. The progress bar fills up dark inside a white frame. At night the bar is much smaller.
class Bat : MiniGame
{
    const double Over = 13; double fish = 0.5, mid = 0.5, wide; int unseen = 99, reads, framed = 99, lost; readonly List<double> widths = new List<double>(); double[] face; int faces;
    public Bat() { Doing = "following the pin on the grey bar"; }
    public override bool Own { get { return reads >= 2; } }
    public override double Shaky { get { return 0.3; } } // a slash can lie right along the marker
    public override bool There(View v) { return framed < 12; }

    // The white frame around the progress bar: its upper line and both ends. Small windows have the panel a little higher.
    static bool Framed(Frame f)
    {
        double k = f.W / 778.0;
        for (double y = 151; y <= 162; y += 0.5)
        {
            int lit = 0, n = 0, dark = 0; for (double x = 186; x <= 592; x += 7) { n++; int line = PanelEye.Lum(f, x * k, y * k), under = PanelEye.Lum(f, x * k, (y + 4.5) * k); if (line > 100) lit++; if (under >= 0 && under < line - 30) dark++; } if (lit < n * 0.75 || dark < n * 0.75) continue;
            int ends = 0; foreach (double at in new double[] { 179.5, 598 }) for (double d = -2; d <= 2; d += 0.8) if (PanelEye.Lum(f, (at + d) * k, (y + 3) * k) > 190) { ends++; break; } if (ends == 2) return true;
        }
        return false;
    }
    public override bool Fish(Frame f, out double at)
    {
        double k = f.W / 778.0, best = 0; int w = f.W; at = fish; int reach = (int)Math.Ceiling(11 * k);
        for (int x = reach; x < w - reach; x++)
        {
            if (View.Lum(f.Px[(int)(107 * k) * w + x]) > 30) continue; bool near = unseen < 20 && Math.Abs(x / (double)w - fish) < 0.05 + 0.01 * unseen; int n = 0, good = 0; double sum = 0;
            for (double y = 77; y <= 135; y += 3, n++)
            {
                double c = Math.Max(PanelEye.Lum(f, x - 1.7 * k, y * k), PanelEye.Lum(f, x + 1.7 * k, y * k)), l = PanelEye.Lum(f, x - 7 * k, y * k), r = PanelEye.Lum(f, x + 7 * k, y * k), edge = Math.Min(l, r) - c; if (c < 32 && edge > 38 && Math.Abs(l - r) < 40) { good++; sum += Math.Min(100, edge); }
                if (n - good > 7) break;
            }
            if (good < (near ? 12 : 15)) continue; double score = sum / good + good * 4 + (near ? 30 : 0); if (score > best) { best = score; at = x; }
        }
        if (best == 0) { unseen++; at = fish; return false; }
        double s = 0; int m = 0; for (int x = (int)(at - 5 * k); x <= at + 5 * k; x++) { int dark = 0; for (double y = 80; y <= 132; y += 4) if (PanelEye.Lum(f, x, y * k) < 40) dark++; if (dark >= 10) { s += x; m++; } }
        if (m > 0) at = s / m; at = (at + 0.5) / w; fish = at; unseen = 0; return true;
    }
    public override bool Bar(Frame f, out double left, out double right)
    {
        left = right = 0; framed = Framed(f) ? 0 : framed + 1; double k = f.W / 778.0, over = Over * k; int w = f.W; double[] c = new double[w]; bool[] on = new bool[w]; const int rows = 10; int[] v = new int[rows]; double at; bool pin = Fish(f, out at); int hide = (int)Math.Round(13 * k);
        for (int x = 0; x < w; x++)
        {
            int odd = 0; double sum = 0; for (int i = 0; i < rows; i++) { int p = f.Px[(int)Math.Round((91 + 3.8 * i) * k) * w + x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; v[i] = View.Lum(p); sum += v[i]; if (Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 11) odd++; }
            Array.Sort(v); c[x] = v[rows / 2]; on[x] = odd <= 2 && v[rows - 2] - v[1] <= 7 && c[x] < 100;
        }
        int start = -1, last = -1, best = 0, a = 0, z = 0;
        for (int x = 0; x <= w; x++)
        {
            if (x < w && (on[x] || pin && Math.Abs(x - at * w) < hide)) { if (start < 0) start = x; if (on[x]) last = Math.Max(last, x); }
            else if (start >= 0 && (x == w || x - Math.Max(last, start) > 30 * k)) { if (last - start > best) { best = last - start; a = start; z = last + 1; } start = last = -1; }
        }
        if (wide == 0 && pin && Math.Abs(at - 0.5) < 0.012) { double h = Math.Min(at * w - a, z - at * w); a = (int)Math.Round(at * w - h); z = (int)Math.Round(at * w + h); best = z - a; } // as a reel opens the pin is in its middle; dark scenery can only make one side look longer
        double l = a, r2 = z; bool sure = best > 60 * k && a > 1 && z < w - 1; if (sure && wide > 0 && Math.Abs(z - a - wide * w) > 3 * k) sure = false;
        if (sure && wide == 0) { widths.Add((z - a) / (double)w); if (widths.Count >= 3 && Math.Abs(widths[widths.Count - 1] - PanelEye.Median(widths)) < 0.006) wide = PanelEye.Median(widths); else if (widths.Count > 9) widths.RemoveAt(0); }
        if (sure && wide > 0) { int n = (int)Math.Round(wide * w); if (face == null) { face = new double[n]; for (int i = 0; i < n; i++) face[i] = -1; } if (faces < 40) { faces++; for (int i = 0; i < n && a + i < w; i++) if (!pin || Math.Abs(a + i - at * w) > hide) face[i] = face[i] < 0 ? c[a + i] : face[i] + 0.2 * (c[a + i] - face[i]); } }
        if (!sure && face != null) // scenery runs into it, or it leans against an end: look for the face it had
        {
            double least = 9; int found = int.MinValue, o = (int)Math.Ceiling(over) + 2;
            for (int x = -o; x + face.Length <= w + o; x++)
            {
                double sum = 0; int n = 0; for (int i = 0; i < face.Length; i += 3) { int q = x + i; if (q < 0 || q >= w || face[i] < 0 || pin && Math.Abs(q - at * w) <= hide) continue; sum += Math.Min(40, Math.Abs(c[q] - face[i])) + (on[q] ? 0 : 8); n++; }
                if (n < face.Length / 12) continue; double cost = sum / n + Math.Min(4, Math.Abs((x + face.Length / 2.0) / w - mid) * 20 / (1 + lost)); if (cost < least) { least = cost; found = x; }
            }
            if (found == int.MinValue) { lost++; return false; } l = found; r2 = found + face.Length; sure = true;
        }
        if (!sure) { lost++; return false; }
        left = Math.Max(0, (l + over) / w); right = Math.Min(1, (r2 - over) / w); mid = (left + right) / 2; lost = 0; if (pin && framed == 0) reads++; return right - left > 0.02;
    }
    public override bool Opens(Frame f)
    {
        double k = f.W / 778.0, x, l, r; if (PanelEye.Lum(f, f.W / 2.0, 107 * k) > 30 || !Framed(f)) return false; Bat g = new Bat(); if (!g.Fish(f, out x) || Math.Abs(x - 0.5) > 0.012) return false;
        return g.Bar(f, out l, out r) && Math.Abs((l + r) / 2 - 0.5) < 0.012;
    }
    public override double Progress(Frame f) { return PanelEye.DarkFill(f, 161.5, 165); }
}

// D.R.E.D.: two fish on one reel, a white one and a blue one with green glitches. Having both on the bar is worth twice as much as having one.
// The bar is a dark plate with a red, a yellow and a green light on it. The reel has no text, and how high the plate sits is found by its lights.
class Truck : MiniGame
{
    static double apart = 104.7; double row = -1, fish = 0.5, other = 0.5, mid = 0.5, fill = -1; int unseen = 99, gone = 99, reads; readonly List<double> widths = new List<double>(); Frame done; double doneMid = -1;
    public Truck() { Doing = "keeping both fish on the bar"; }
    public override bool Own { get { return reads >= 2; } }
    public override double Shaky { get { return 0.3; } } // a slash can lie right along the marker
    public double Other { get { return gone < 12 ? other : -1; } }

    static bool Hue(int light, int p)
    {
        int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        return light == 0 ? r > 30 && r > g * 2.4 && r > b * 2 : light == 1 ? r > 38 && g > 26 && b < g * 0.66 && r < g * 2.1 && g < r * 1.25 : g > 28 && g > r * 1.9 && g > b * 1.5;
    }
    static double Disc(Frame f, double x, double y, int light, double k)
    {
        int n = 0, hit = 0; for (int dy = -6; dy <= 6; dy += 3) for (int dx = -6; dx <= 6; dx += 3) { int a = (int)Math.Round(x + dx * k), b = (int)Math.Round(y + dy * k); if (a < 0 || b < 0 || a >= f.W || b >= f.H) continue; n++; if (Hue(light, f.Px[b * f.W + a])) hit++; }
        return n < 9 ? 0 : hit / (double)n;
    }
    // The middle of the plate, from at least two of its lights.
    double Lights(Frame f)
    {
        if (f == done) return doneMid; done = f; double k = f.W / 778.0, best = 0, at = -1, y = -1;
        for (double q = row < 0 ? 84 : row - 2; q <= (row < 0 ? 112 : row + 2); q += 2)
            for (int x = (int)(40 * k); x < f.W - 40 * k; x++)
            {
                double c = Disc(f, x, q * k, 1, k); if (c < 0.3) { double c1 = Disc(f, x - apart * k, q * k, 0, k); if (c1 < 0.5) continue; }
                double a = Disc(f, x - apart * k, q * k, 0, k), b = Disc(f, x + apart * k, q * k, 2, k), s = a + b + c; if (s < 1.15 || (a > 0.35 ? 1 : 0) + (b > 0.35 ? 1 : 0) + (c > 0.35 ? 1 : 0) < 2) continue;
                s -= Math.Min(0.3, Math.Abs(x / (double)f.W - mid)); if (s > best) { best = s; at = x; y = q; }
            }
        if (at < 0) return doneMid = -1;
        double sum = 0; int n = 0; for (int x = (int)at - 5; x <= at + 5; x++) { double s = Disc(f, x - apart * k, y * k, 0, k) + Disc(f, x, y * k, 1, k) + Disc(f, x + apart * k, y * k, 2, k) - Math.Min(0.3, Math.Abs(x / (double)f.W - mid)); if (s > best - 0.12) { sum += x; n++; } } if (n > 0) at = sum / n;
        double rows = 0; int m = 0; for (double q = y - 12; q <= y + 12; q++) { double s = Disc(f, at - apart * k, q * k, 0, k) + Disc(f, at, q * k, 1, k) + Disc(f, at + apart * k, q * k, 2, k); if (s > best - 0.1) { rows += q; m++; } } if (m > 0) y = rows / m; // the middle of the lights
        row = row < 0 ? y : row + 0.25 * (y - row); return doneMid = (at + 0.5) / f.W;
    }
    // From the lights outwards: the plate is dark along its upper edge, the track behind it shines there.
    static double End(Frame f, double from, int side, double row, double k)
    {
        int run = 0, need = (int)Math.Round(13 * k); for (double x = from + side * 20 * k; x > 0 && x < f.W; x += side) { int l = 0; for (double d = -20.5; d <= -18; d += 1.2) l += PanelEye.Lum(f, x, (row + d) * k); if (l > 3 * 104) { if (++run >= need) return x - side * (run - 1); } else run = 0; } return -1;
    }
    public override bool Bar(Frame f, out double left, out double right)
    {
        left = right = 0; double m = Lights(f); if (m < 0) return false; double k = f.W / 778.0;
        if (widths.Count < 40) { double l = End(f, (m - 0) * f.W - apart * k, -1, row, k), r = End(f, m * f.W + apart * k, 1, row, k); if (l > 0 && r > 0 && Math.Abs((l + r) / 2 - m * f.W) < 4 * k) widths.Add((r - l) / f.W); }
        double wide = widths.Count > 0 ? PanelEye.Median(widths) : apart / 778 * 3.858; left = Math.Max(0, m - wide / 2); right = Math.Min(1, m + wide / 2); mid = m; reads++; return true;
    }
    public override bool Fish(Frame f, out double x)
    {
        x = fish; if (Lights(f) < 0) return false; double k = f.W / 778.0; int w = f.W; int[] white = new int[w], blue = new int[w]; const int n = 9;
        for (int i = 0; i < n; i++)
        {
            int y = (int)Math.Round((row + 27 + 2 * i) * k); if (y >= f.H) break;
            for (int c = 0; c < w; c++) { int p = f.Px[y * w + c], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255, low = Math.Min(r, Math.Min(g, b)); if (b > 105 && b > r + 18 && r > 70) blue[c]++; else if (low > 100 && Math.Max(r, Math.Max(g, b)) - low < 36) white[c]++; }
        }
        double a = Blob(white, n, k, unseen < 30 ? fish : -1), z = Blob(blue, n, k, gone < 30 ? other : -1);
        if (a >= 0) { fish = (a + 0.5) / w; unseen = 0; } else if (z >= 0 && Math.Abs((z + 0.5) / w - fish) < 0.02) { fish = (z + 0.5) / w; unseen = 0; } else unseen++; // the blue one swims in front
        if (z >= 0) { other = (z + 0.5) / w; gone = 0; } else gone++;
        x = unseen < 12 ? fish : other; Wish.Second = gone < 12 && unseen < 12 ? other : -1; return unseen < 12 || gone < 12;
    }
    static double Blob(int[] c, int n, double k, double was)
    {
        double best = 0, at = -1; int start = -1, mass = 0; double sum = 0;
        for (int x = 0; x <= c.Length; x++)
        {
            if (x < c.Length && c[x] >= n * 0.6) { if (start < 0) { start = x; mass = 0; sum = 0; } mass += c[x]; sum += x * (double)c[x]; }
            else if (start >= 0) { int wide = x - start; if (wide >= Math.Max(2, 2 * k) && wide < 16 * k) { double s = mass - (was >= 0 ? Math.Min(20, Math.Abs(sum / mass / c.Length - was) * 100) : 0); if (s > best) { best = s; at = sum / mass; } } start = -1; }
        }
        return at;
    }
    // A reel opens with the plate in the middle and the two fish equally far to each side of it.
    public override bool Opens(Frame f)
    {
        double k = f.W / 778.0, x = f.W / 2.0;
        for (double q = 84; q <= 112; q += 2)
        {
            if (Disc(f, x, q * k, 1, k) < 0.6) continue;
            for (double s = 55; s <= 190; s += 3) if (Disc(f, x - s * k, q * k, 0, k) > 0.6 && Disc(f, x + s * k, q * k, 2, k) > 0.6) { double was = apart; if (Math.Abs(s - apart) > 5) apart = s; Truck g = new Truck(); double l, r; if (g.Bar(f, out l, out r) && Math.Abs((l + r) / 2 - 0.5) < 0.012 && g.Fish(f, out l)) return true; apart = was; }
        }
        return false;
    }
    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0; return new Rectangle(track.X, track.Y - (int)(88 * k), track.Width, (int)(200 * k)); } // its progress bar sits further down than usual
    public override void See(View v, double t, double land)
    {
        if (row < 0) return; double k = v.K, best = -1; int a = 181, b = 600, span = b - a;
        for (double q = row + 72; q <= row + 77; q++)
        {
            double y = v.Track.Y + (q - 88) * k; int end = a, miss = 0, rest = 0, dark = 0; for (int x = a; x < b; x++) { int p = v.At(v.Track.X + x * k, y); if (p < 0) break; if (View.Lum(p) > 95) { end = x + 1; miss = 0; } else if (++miss > 5) break; }
            for (int x = end + 3; x < b; x += 2) { rest++; if (View.Lum(v.At(v.Track.X + x * k, y)) < 60) dark++; } if (end > a + 2 && dark >= rest * 0.85 && end < b - 2) best = Math.Max(best, (end - a) / (double)span);
        }
        if (best >= 0) fill = best; else fill = -1;
    }
    public override double Progress(Frame f) { return fill; }
}

// Luminescent Oath and Ruinous Oath: as long as the fish stays on it the bar shrinks, from 40% of the track down to 15% or less, and goes from white to deep blue or red.
// With the fish off it, it turns into a see-through red, brown or green, by how full the catch is, and is back at its full size at once. The marker is always the same slate.
class Lumen : MiniGame
{
    double fish = 0.5, mid = 0.5, wide; int unseen = 99, reads, lost; bool lit;
    public Lumen() { Doing = "following the bar as it shrinks"; }
    public override bool Own { get { return reads >= 2; } }
    public override double Shaky { get { return 0.3; } } // a slash can lie right along the marker

    static readonly int[] Marks = { 79, 82, 85, 93, 98, 103, 108, 113, 118, 123, 128, 131, 134 };
    static bool Slate(int p) { return Math.Abs(((p >> 16) & 255) - 67) < 11 && Math.Abs(((p >> 8) & 255) - 75) < 11 && Math.Abs((p & 255) - 91) < 13; }
    static bool Bright(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return b > 185 && Math.Abs(r - g) < 16 && b > r - 8 || r > 185 && Math.Abs(g - b) < 24 && r > g - 8; }
    static bool Brown(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return r > 50 && r < 118 && g > 30 && g < 145 && b > 28 && b < 105 && Math.Max(r, g) > b + 11; }

    public override bool Fish(Frame f, out double at)
    {
        double k = f.W / 778.0, sum = 0; int w = f.W, best = 0, c = 0, n = 0; int[] hits = new int[w]; at = fish;
        foreach (int m in Marks) { int y = (int)Math.Round(m * k); if (y < f.H) for (int x = 0; x < w; x++) if (Slate(f.Px[y * w + x])) hits[x]++; }
        for (int x = 0; x < w; x++) { bool near = unseen < 12 && Math.Abs(x / (double)w - fish) < 0.06; int s = hits[x] + (near ? 3 : 0); if (hits[x] >= (near ? 4 : 9) && s > best) { best = s; c = x; } }
        if (best == 0) { unseen++; return false; }
        int least = Math.Max(3, hits[c] / 2), reach = (int)Math.Ceiling(8 * k); for (int x = Math.Max(0, c - reach); x <= Math.Min(w - 1, c + reach); x++) if (hits[x] >= least) { sum += x; n++; }
        at = fish = (sum / n + 0.5) / w; unseen = 0; return true;
    }

    // The longest stretch of one of its two colors. The marker, an arrow, a slash or a bite only make holes in it.
    static int Stretch(Frame f, Func<int, bool> own, double k, out int from, out int to)
    {
        int w = f.W, start = -1, last = -1, count = 0, best = 0; from = to = 0; int[] rows = new int[11]; for (int i = 0; i < 11; i++) rows[i] = (int)Math.Round((92 + 3 * i) * k) * w;
        for (int x = 0; x <= w; x++)
        {
            int on = 0; if (x < w) foreach (int y in rows) if (own(f.Px[y + x])) on++;
            if (on >= 4) { if (start < 0) { start = x; count = 0; } last = x; count++; }
            else if (start >= 0 && (x == w || x - last > 30 * k)) { if (count > best) { best = count; from = start; to = last + 1; } start = -1; }
        }
        return best;
    }
    public override bool Bar(Frame f, out double left, out double right)
    {
        left = right = 0; double k = f.W / 778.0; int w = f.W, a, b, c, d, n = Stretch(f, Bright, k, out a, out b), m = Stretch(f, Brown, k, out c, out d); bool bright = n >= m; if (!bright) { a = c; b = d; n = m; }
        if (n < 45 * k || n < (b - a) * 0.5) { lost++; return false; }
        double l = a / (double)w, r = b / (double)w, half = 7.5 * k / w; bool same = wide > 0 && bright == lit && lost < 8;
        // The marker hides one end: that end is somewhere below it, so go by the size a moment ago.
        if (unseen == 0 && Math.Abs(fish - half - r) < 0.008) r = same ? Math.Max(r, Math.Min(fish + half, l + wide)) : fish; else if (unseen == 0 && Math.Abs(fish + half - l) < 0.008) l = same ? Math.Min(l, Math.Max(fish - half, r - wide)) : fish;
        // So can a slash or a bite, for a few pictures. It never shrinks that fast by itself.
        else if (same && r - l < wide - 0.03 && lost < 4) { lost++; if (l > 0.004 && (r > 0.996 || Math.Abs(l + wide / 2 - mid) > Math.Abs(r - wide / 2 - mid))) l = Math.Max(0, r - wide); else r = Math.Min(1, l + wide); left = l; right = r; mid = (l + r) / 2; return true; }
        left = l; right = r; mid = (l + r) / 2; wide = r - l; lit = bright; lost = 0; if (unseen == 0) reads++; return true;
    }
    // White or grey as far as it is full, nearly black from there on. Small glints run along it, and it can flash red or blue.
    public override double Progress(Frame f)
    {
        double k = f.W / 778.0; double[] c = PanelEye.Columns(f, 161.5, 165, 3, true); int a = (int)Math.Round(182 * k), b = (int)Math.Round(596 * k), end = a, bad = 0, n = 0;
        for (int x = a + 2; x < b; x++) if (c[x] > 120 && c[x - 1] > 120 && c[x - 2] > 120) end = x + 1;
        for (int x = a; x < b; x++) { n++; if (x < end != c[x] > 120) bad++; } return bad > n * 0.15 ? -1 : (end - a) / (double)(b - a);
    }
}
// Nico's Yarncaster: a pastel panel without the usual text. The bar always runs from pink over blue to yellow in a pale frame, with the
// fish on it or off it, and the marker is a thin pink line below a cat's head. In places the panel sits some pixels higher.
class Purr : MiniGame
{
    double fish = 0.5, mid = 0.5, usual; int unseen = 99, reads, lost, lift; bool placed;
    public Purr() { Doing = "following the cat"; }
    public override bool Own { get { return reads >= 2; } }
    public override double Shaky { get { return 0.3; } }
    static readonly double[] At = { 0.05, 0.1, 0.16, 0.2, 0.25, 0.3, 0.35, 0.4, 0.6, 0.65, 0.7, 0.75, 0.8, 0.85, 0.9, 0.95 };
    static readonly int[] Run = { 0x01FA8EA5, 0x01EC99B3, 0x01E2A1BD, 0x01DCA9C6, 0x01D2B0D0, 0x01C4B8D9, 0x01BBC0E1, 0x01B4C7E7, 0x01B2D7EA, 0x01BAD7E0, 0x01C3D6D5, 0x01D0D5CB, 0x01DAD4C0, 0x01E3D3B3, 0x01ECD1A7, 0x01F7D09D };
    static int Gap(int p, int q) { return Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255)) + Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255)) + Math.Abs((p & 255) - (q & 255)); }
    static bool Pink(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return r > 218 && g > 115 && g < 166 && b > 132 && b < 186; }
    static int Row(Frame f, double y) { return Math.Max(0, Math.Min(f.H - 1, (int)Math.Round(y * f.W / 778.0))) * f.W; }

    // The marker sticks out of the bar a little. At the bar's own pink end only the rows of the pale frame tell the two apart.
    static readonly int[] Rim = { -28, -26, -24, 24, 26, 28 }, Core = { -15, -10, -5, 5, 10, 15 };
    public override bool Fish(Frame f, out double at)
    {
        double k = f.W / 778.0; int w = f.W, best = 0, bestLift = lift; double x0 = 0; at = fish;
        for (int d = placed ? lift - 2 : -14; d <= (placed ? lift + 2 : 14); d++)
        {
            int[] rim = new int[w], core = new int[w];
            foreach (int m in Rim) { int o = Row(f, 109 + d + m); for (int x = 0; x < w; x++) if (Pink(f.Px[o + x])) rim[x]++; }
            foreach (int m in Core) { int o = Row(f, 109 + d + m); for (int x = 0; x < w; x++) if (Pink(f.Px[o + x])) core[x]++; }
            for (int x = 0; x < w; x++)
            {
                if (rim[x] < 4 || core[x] < 4) continue; int a = x; while (x + 1 < w && rim[x + 1] >= 4 && core[x + 1] >= 4) x++;
                double wide = (x - a + 1) / k; if (wide > 14) continue; int s = 0; for (int i = a; i <= x; i++) s = Math.Max(s, rim[i] + core[i]);
                double c = (a + x + 1) / 2.0 / w; s = s * 10 - Math.Abs(d - lift) + (unseen < 12 && Math.Abs(c - fish) < 0.06 ? 25 : 0); if (s > best) { best = s; x0 = c; bestLift = d; }
            }
        }
        if (best == 0) { if (++unseen > 40) placed = false; return false; }
        if (!placed) lift = bestLift; at = fish = x0; unseen = 0; return true;
    }

    // How far the colors from l to r are from the bar's own, without the worst few: the marker or a bite can cover those.
    static double Miss(Frame f, int o1, int o2, double l, double r)
    {
        int[] d = new int[At.Length]; int n = 0;
        for (int i = 0; i < At.Length; i++) { int x = (int)(l + (r - l) * At[i]); if (x < 0 || x >= f.W) return 999; d[n++] = Math.Max(Gap(f.Px[o1 + x], Run[i]), Gap(f.Px[o2 + x], Run[i])); }
        Array.Sort(d); double s = 0; for (int i = 0; i < 12; i++) s += d[i]; return s / 12;
    }
    public override bool Bar(Frame f, out double left, out double right) { return usual == 0 && Find(f, out left, out right, true) || Find(f, out left, out right, false); }
    bool Find(Frame f, out double left, out double right, bool middle) // middle: as a reel opens, which is the quicker look
    {
        left = right = 0; double k = f.W / 778.0, best = middle ? 36 : 48, l0 = 0, r0 = 0; int w = f.W, bestLift = lift;
        for (int d = placed || unseen == 0 ? lift : -14; d <= (placed || unseen == 0 ? lift : 14); d += 2)
        {
            int o1 = Row(f, 109 + d - 14), o2 = Row(f, 109 + d + 13);
            for (double wide = usual > 0 ? usual * 0.97 : 0.14; wide <= (usual > 0 ? usual * 1.031 : 0.8); wide += usual > 0 ? usual * 0.015 : 0.01)
                for (double l = middle ? (1 - wide) / 2 * w - 4 * k : 0; l <= (middle ? (1 - wide) / 2 * w + 4 * k : (1 - wide) * w + 1); l += 2 * k) { double m = Miss(f, o1, o2, l, l + wide * w) + (usual > 0 ? 20 * Math.Min(1, Math.Abs(l / w + wide / 2 - mid) * 4 / (1 + lost)) : 0); if (m < best) { best = m; l0 = l; r0 = l + wide * w; bestLift = d; } }
        }
        if (best >= (middle ? 36 : 48)) { if (!middle) lost++; return false; }
        // Its frame is cream on the left and pink on the right: that gives the exact ends.
        int[] rows = new int[7]; for (int i = 0; i < 7; i++) rows[i] = Row(f, 109 + bestLift - 15 + 5 * i); int a = -1, b = -1, reach = (int)Math.Ceiling((usual > 0 ? 8 : 14) * k);
        for (int x = Math.Max(0, (int)l0 - reach); x <= Math.Min(w - 1, (int)l0 + reach) && a < 0; x++) if (On(f, rows, x, 0xFBE2CC) >= 5) a = x;
        for (int x = Math.Min(w - 1, (int)r0 + reach); x >= Math.Max(0, (int)r0 - reach) && b < 0; x--) if (On(f, rows, x, 0xF9B2C0) >= 5) b = x + 1;
        double l1 = a >= 0 ? a : l0, r1 = b >= 0 ? b : r0; if (usual > 0) { if (a < 0 && b >= 0) l1 = b - usual * w; else if (b < 0 && a >= 0) r1 = a + usual * w; }
        left = Math.Max(0, l1 / w); right = Math.Min(1, r1 / w); mid = (left + right) / 2; lost = 0;
        if (a >= 0 && b >= 0 && left > 0.01 && right < 0.99) { usual = usual > 0 ? usual + 0.2 * Math.Max(-0.01, Math.Min(0.01, right - left - usual)) : right - left; lift = bestLift; placed = true; if (unseen == 0) reads++; }
        return true;
    }
    static int On(Frame f, int[] rows, int x, int color) { int n = 0; foreach (int o in rows) if (Gap(f.Px[o + x], color) < 42) n++; return n; }

    // A reel opens with the marker in the middle of the bar, and that in the middle of the track.
    public override bool Opens(Frame f)
    {
        double x, l, r; Purr g = new Purr(); if (!g.Fish(f, out x) || Math.Abs(x - 0.5) > 0.015) return false;
        return g.Find(f, out l, out r, true) && g.placed && Math.Abs((l + r) / 2 - 0.5) < 0.012;
    }
    // White or grey as far as it is full, and the bar's colors from there on.
    public override double Progress(Frame f)
    {
        double k = f.W / 778.0; int a = (int)Math.Round(183 * k), b = (int)Math.Round(596 * k), o = Row(f, Math.Min(164, 164 + lift)); int p = f.Px[o + a + (int)(2 * k)], r = (p >> 16) & 255, g = (p >> 8) & 255, c = p & 255; if (r < 110 || Math.Max(r, Math.Max(g, c)) - Math.Min(r, Math.Min(g, c)) > 34) return -1;
        int end = a, off = 0; for (int x = a; x < b; x++) { if (Gap(f.Px[o + x], p) < 34) { end = x + 1; off = 0; } else if (++off > 9 * k) break; }
        double full = (end - a) / (double)(b - a); if (full < 0.93) { int q = f.Px[o + (int)(592 * k)]; if (Gap(q, 0xF3A0B8) > 110) return -1; } return full;
    }
}
// Splitbranch Twig: before the reel two fish stand left and right of the player for a few seconds, and one has to be clicked.
// The screen is the same size whatever is behind it: "Choose one!" above, and each fish with its name below it.
static class Fork
{
    public const string Rod = "Splitbranch Twig";
    public static Rectangle Area(Rectangle game) { int h = game.Height, w = Math.Min(game.Width, (int)(h * 0.96)); return new Rectangle(game.X + (game.Width - w) / 2, game.Y + (int)(h * 0.12), w, (int)(h * 0.56)); }

    // Large white or faded grey letters all the way across where "Choose one!" stands.
    static bool Ghost(Bitmap area, double h)
    {
        int x0 = (int)(area.Width / 2.0 - 0.13 * h), wide = (int)(0.26 * h), y0 = (int)(0.066 * h), tall = (int)(0.034 * h); if (x0 < 0 || y0 + tall >= area.Height || x0 + wide >= area.Width) return false;
        int[] light = new int[13]; int all = 0; for (int y = 0; y < tall; y++) for (int x = 0; x < wide; x++) { Color c = area.GetPixel(x0 + x, y0 + y); int low = Math.Min(c.R, Math.Min(c.G, c.B)), high = Math.Max(c.R, Math.Max(c.G, c.B)); if (low > 140 && high - low < 26) { light[x * 13 / wide]++; all++; } }
        int cells = 0; foreach (int c in light) if (c > 0.06 * tall * wide / 13 && c < 0.75 * tall * wide / 13) cells++; double share = all / (double)(tall * wide); return cells >= 10 && share > 0.14 && share < 0.5;
    }

    // Where to click, best first, in the picture of that area. Empty when nothing is asked.
    public static List<Point> Find(Bitmap area, int gameHeight)
    {
        List<Point> spots = new List<Point>(); double h = gameHeight, mid = area.Width / 2.0; RectangleF head = RectangleF.Empty; List<KeyValuePair<string, RectangleF>> words = RodName.Read(area, gameHeight < 800 ? 2 : 1);
        foreach (KeyValuePair<string, RectangleF> w in words) if (RodName.Wrong(w.Key, "Choose") <= 4 && Math.Abs(w.Value.X + w.Value.Width / 2 - mid) < 0.16 * h && w.Value.Y < 0.17 * h) head = w.Value;
        bool ghost = head.IsEmpty && Ghost(area, h); if (ghost) head = new RectangleF((float)(mid - 0.05 * h), (float)(0.0665 * h), (float)(0.1 * h), (float)(0.032 * h)); // a level or a message can lie across the words: they always stand at the same place
        if (head.IsEmpty) return spots;
        // Each name is read by itself. A second line above it is a mutation or something like Lucky: worth more. That line can be too dark to read, but it pushes the name down.
        double[] low = new double[2], high = new double[2]; int[] n = new int[2]; double top0 = head.Y + head.Height / 2 + 0.305 * h;
        for (int side = 0; side < 2; side++)
        {
            Rectangle cut = Rectangle.Intersect(new Rectangle(0, 0, area.Width, area.Height), new Rectangle((int)(mid + (side == 0 ? -0.212 : 0.004) * h), (int)top0, (int)(0.208 * h), (int)(0.105 * h))); if (cut.Width < 20 || cut.Height < 10) continue;
            using (Bitmap b = area.Clone(cut, PixelFormat.Format32bppRgb)) foreach (KeyValuePair<string, RectangleF> w in RodName.Read(b, h < 800 ? 3 : 2))
            {
                int letters = 0; foreach (char c in w.Key) if (char.IsLetter(c)) letters++; if (letters < 3 || w.Value.Height > 0.045 * h) continue;
                double top = w.Value.Y; if (n[side]++ == 0) low[side] = high[side] = top; low[side] = Math.Min(low[side], top); high[side] = Math.Max(high[side], top);
            }
        }
        if (ghost && (n[0] == 0 || n[1] == 0)) return spots;
        bool[] more = new bool[2]; for (int i = 0; i < 2; i++) more[i] = high[i] - low[i] > 0.018 * h || n[0] > 0 && n[1] > 0 && high[i] > high[1 - i] + 0.01 * h; /* that line may be too dark to read, but it pushes the name down */ int first = more[1] && !more[0] ? 1 : 0;
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < 2; i++) { int side = i == 0 ? first : 1 - first; double x = mid + (side == 0 ? -0.107 : 0.11) * h, y = head.Y + head.Height / 2 + (pass == 0 ? 0.358 : 0.295) * h; spots.Add(new Point((int)x, (int)y)); } // its name, then the fish above it
        Point swap = spots[1]; spots[1] = spots[2]; spots[2] = swap; return spots;
    }
}

// Draws the three panels and the question, and steers a bar with two fish, for the self-test.
static class RodsTest
{
    public static bool Show; // testing only
    static void Box(Graphics c, double x, double y, double w, double h, int r, int g, int b) { using (Brush q = new SolidBrush(Color.FromArgb(r, g, b))) c.FillRectangle(q, (int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(h)); }
    static void Scene(Graphics c, int r, int g, int b) { c.Clear(Color.FromArgb(r, g, b)); for (int i = 0; i < 60; i++) Box(c, i * 53 % 778, i * 29 % 166, 11, 7, r - 14, g - 12, b - 10); }
    static double Clamp(double wide, double mid) { return Math.Max(wide / 2, Math.Min(1 - wide / 2, mid)); }
    static bool Say(System.Text.StringBuilder log, bool ok, string what) { log.AppendLine((ok ? "PASS" : "FAIL") + " " + what); return ok; }

    public static bool Run(System.Text.StringBuilder log) { bool a = Black(log), b = Grey(log), c = Plate(log), d = Steer(log), e = Ask(log), f = Names(log), g = Shrinks(log), h = Cat(log), i = Arrows(log); return a && b && c && d && e && f && g && h && i; }

    // Volleys left, right and close by, in a large and a small window: the bar and fish have to be read, and the lean has to go there while the fish stays on.
    static bool Arrows(System.Text.StringBuilder log)
    {
        int good = 0, n = 0, early = 0, volleys = 0, calm = 0, still = 0; bool safe = true;
        foreach (double k in new double[] { 1, 0.75 }) foreach (double place in new double[] { 0.25, 0.55, 0.76 })
            {
                Volley g = new Volley(); int w = (int)(778 * k), high = (int)(560 * k); Rectangle track = new Rectangle(0, (int)(450 * k), w, (int)(36 * k)); bool led = false; volleys++;
                for (double t = 0; t < 1.6; t += 0.033)
                {
                    double wide = 0.41, mid = 0.5 + 0.05 * Math.Sin(t * 3), fish = 0.5 + 0.06 * Math.Sin(t * 2), l, r, x; double from = mid - wide / 2, to = mid + wide / 2;
                    using (Bitmap b = new Bitmap(w, high, PixelFormat.Format32bppRgb))
                    {
                        using (Graphics c = Graphics.FromImage(b))
                        {
                            c.ScaleTransform((float)k, (float)k); c.Clear(Color.FromArgb(24, 92, 50)); for (int i = 0; i < 300; i++) Box(c, i * 53 % 778, i * 29 % 560, 9, 5, 14, 40, 24);
                            Box(c, 0, 448, 778, 42, 190, 146, 70); Box(c, 0, 452, 778, 34, 42, 38, 117); Box(c, 10, 467, 758, 4, 100, 98, 205); // the arrows are drawn over the track but under the bar
                            for (int i = 0; i < 7; i++) { double due = 0.95 + i * 0.07, go = (t - due + 0.15) / 0.15; if (go < 0 || t > due + 0.05) continue; go = Math.Min(1, go); int ax = (int)((place + 0.012 * (i % 3 - 1)) * 778), tip = (int)(go * 512); Box(c, ax - 6, tip - 100, 12, 72, 16, 16, 17); using (Brush q = new SolidBrush(Color.FromArgb(20, 20, 20))) c.FillPolygon(q, new Point[] { new Point(ax - 19, tip - 30), new Point(ax + 19, tip - 30), new Point(ax, tip) }); }
                            Box(c, from * 778, 452, wide * 778, 34, 83, 72, 160); Box(c, fish * 778 - 3, 440, 7, 52, 10, 9, 10);
                        }
                        Frame f = Frame.FromBitmap(b); Frame reel = f.Cut(0, track.Y - (int)Math.Round(88 * k), w, (int)(166 * k)); n++;
                        if (g.Fish(reel, out x) && Math.Abs(x - fish) < 0.008 && g.Bar(reel, out l, out r) && Math.Abs(l - from) < 0.01 && Math.Abs(r - to) < 0.01) good++; else if (Show) log.AppendLine("arrows k " + k + " t " + t);
                        g.FishAt = fish; g.See(new View(f, 0, 0, track), t, t); bool leans = g.Wish.LeanFrom >= 0;
                        if (t < 0.75) { still++; if (!leans) calm++; } else if (leans && t < 0.95 && g.Wish.LeanFrom < place && g.Wish.LeanTo > place) led = true;
                        if (leans) { double at = ReelBrain.Lean(g.Wish.LeanFrom, g.Wish.LeanTo, fish, wide / 2); if (Math.Abs(at - fish) > wide / 2 * 0.51) safe = false; }
                    }
                }
                if (led && g.Own) early++; else if (Show) log.AppendLine("arrows at " + place + " not seen in time");
            }
        bool names = MiniGame.For(RodName.Match("Immortal Halibut Harpoon")) is Volley && MiniGame.For(RodName.Match("Hatibut Harpoon")) is Volley && RodName.Match("Halibut Harpoon Gun") == "" && RodName.Match("4 Halibut Harpoon Gun") == "";
        return Say(log, good >= n * 0.95 && early == volleys && calm == still && safe && names, "Halibut Harpoon: leans to " + early + " of " + volleys + " volleys before they land, never away from the fish, and the gun is not taken for the rod (" + good + " of " + n + " pictures read)");
    }

    static bool Cat(System.Text.StringBuilder log)
    {
        int good = 0, n = 0; bool opens = false, calm = true;
        foreach (int lift in new int[] { 0, -10, 2 })
        {
            Purr g = new Purr();
            for (double t = 0; t < 6; t += 0.05)
            {
                double wide = 0.412, mid = t < 1 ? 0.5 : Clamp(wide, 0.5 + 0.42 * Math.Sin((t - 1) * 1.7)), fish = t < 1 ? 0.5 : 0.5 + 0.44 * Math.Sin((t - 1) * 1.1), fill = 0.1 + t * 0.14, l, r, x; int a = (int)Math.Round((mid - wide / 2) * 778), z = (int)Math.Round((mid + wide / 2) * 778), y = 109 + lift;
                using (Bitmap b = new Bitmap(778, 166, PixelFormat.Format32bppRgb))
                {
                    using (Graphics c = Graphics.FromImage(b))
                    {
                        Scene(c, 120, 85, 75); if (t == 0) { double q; if (new Purr().Opens(Frame.FromBitmap(b)) || new Purr().Fish(Frame.FromBitmap(b), out q)) calm = false; }
                        Box(c, 0, y - 16, 778, 32, 203, 180, 180); Box(c, a, y - 25, z - a, 51, 251, 226, 204); Box(c, z - 5, y - 25, 5, 51, 249, 178, 192); int w = z - a - 10; Color[] m = { Color.FromArgb(253, 138, 160), Color.FromArgb(220, 169, 198), Color.FromArgb(176, 203, 236), Color.FromArgb(178, 215, 234), Color.FromArgb(218, 212, 192), Color.FromArgb(250, 208, 153) };
                        for (int i = 0; i < w; i++) { double u = i * 5.0 / w; int j = Math.Min(4, (int)u); u -= j; Box(c, a + 5 + i, y - 20, 1, 41, (int)(m[j].R + u * (m[j + 1].R - m[j].R)), (int)(m[j].G + u * (m[j + 1].G - m[j].G)), (int)(m[j].B + u * (m[j + 1].B - m[j].B))); }
                        Box(c, (a + z) / 2 - 12, y - 10, 24, 20, 255, 255, 255); int f0 = (int)Math.Round(fish * 778 - 0.5); Box(c, f0 - 4, y - 31, 9, 62, 246, 140, 158); Box(c, f0 - 20, y - 80, 40, 40, 246, 140, 158);
                        Box(c, 180, 162 + lift, 419, 12, 255, 255, 255); for (int i = 0; i < 413; i++) if (i > fill * 413) { bool warm = i < 200; Box(c, 183 + i, 162 + lift, 1, 12, warm ? 245 : 236, warm ? 208 : 158, warm ? 170 : 184); }
                    }
                    Frame f = Frame.FromBitmap(b); n++; if (t == 0) opens = new Purr().Opens(f); bool p = g.Fish(f, out x), s = g.Bar(f, out l, out r);
                    if (p && Math.Abs(x - fish) < 0.004 && s && Math.Abs(l - a / 778.0) < 0.01 && Math.Abs(r - z / 778.0) < 0.01 && Math.Abs(g.Progress(f) - Math.Min(1, fill)) < 0.02) good++; else if (Show) log.AppendLine("lift " + lift + " t " + t.ToString("0.00") + " fish " + fish.ToString("0.000") + " seen " + (p ? x : -1).ToString("0.000") + " bar " + (a / 778.0).ToString("0.000") + " " + (z / 778.0).ToString("0.000") + " seen " + l.ToString("0.000") + " " + r.ToString("0.000") + " full " + fill.ToString("0.00") + " seen " + g.Progress(f).ToString("0.00"));
                }
            }
        }
        return Say(log, opens && calm && good >= n * 0.97 && MiniGame.For(RodName.Match("Nico's Yarncaster")) is Purr && MiniGame.For(RodName.Match("Nicos Yarn-caster")) is Purr, "Nico's Yarncaster: knows the cat panel and follows it in " + good + " of " + n + " pictures");
    }

    static bool Shrinks(System.Text.StringBuilder log)
    {
        Lumen g = new Lumen(); int good = 0, n = 0;
        for (double t = 0; t < 9; t += 0.05)
        {
            bool off = t > 4.5 && t < 5.2; double u = t < 1 ? 0 : t < 4.5 ? (t - 1) / 3.5 : t < 5.5 ? 0 : (t - 5.5) / 3.5, wide = 0.42 - 0.27 * u, mid = Clamp(wide, t < 1 ? 0.5 : 0.5 + 0.35 * Math.Sin((t - 1) * 1.6)), fish = off ? (mid > 0.5 ? mid - 0.3 : mid + 0.3) : Math.Max(0.02, Math.Min(0.98, mid + 0.4 * wide * Math.Sin(t * 3))), fill = 0.08 + t * 0.1, l, r, x; int a = (int)Math.Round((mid - wide / 2) * 778), z = (int)Math.Round((mid + wide / 2) * 778);
            using (Bitmap b = new Bitmap(778, 166, PixelFormat.Format32bppRgb))
            {
                using (Graphics c = Graphics.FromImage(b))
                {
                    Scene(c, 20, 90, 45); Box(c, 0, 91, 778, 32, 5, 19, 10); int q = (int)(241 - 238 * u); if (off) Box(c, a, 88, z - a, 39, 78, 52, 44); else if (t < 5.5) Box(c, a, 88, z - a, 39, q, q, 241 + (int)(14 * u)); else Box(c, a, 88, z - a, 39, 241 + (int)(14 * u), q, q);
                    Box(c, a + 20, 104, 20, 6, 132, 133, 135); int m = (int)Math.Round(fish * 778 - 0.5); Box(c, m - 4, 77, 9, 60, 67, 75, 91); Box(c, 182, 162, 414, 7, 12, 22, 16); Box(c, 182, 162, 414 * fill, 7, 250, 250, 250);
                    if ((int)(t * 20) % 7 < 3) using (Pen p = new Pen(Color.FromArgb(0, 0, 30), 7)) c.DrawLine(p, m - 50, 130, m + 50, 70);
                }
                Frame f = Frame.FromBitmap(b); n++; if (g.Fish(f, out x) && Math.Abs(x - fish) < 0.004 && g.Bar(f, out l, out r) && Math.Abs(l - a / 778.0) < 0.012 && Math.Abs(r - z / 778.0) < 0.012 && Math.Abs(g.Progress(f) - fill) < 0.02) good++; else if (Show) log.AppendLine("t " + t.ToString("0.00") + " fish " + fish.ToString("0.000") + " bar " + (mid - wide / 2).ToString("0.000") + ".." + (mid + wide / 2).ToString("0.000"));
            }
        }
        return Say(log, good >= n * 0.95 && g.Own && MiniGame.For(RodName.Match("Luminescent Oath")) is Lumen && MiniGame.For(RodName.Match("Ruinous Oath")) is Lumen && RodName.Match("Verdant Oath") == "Verdant Oath", "Luminescent and Ruinous Oath: follows the shrinking bar in " + good + " of " + n + " pictures");
    }

    static bool Black(System.Text.StringBuilder log)
    {
        Dark g = new Dark(); int good = 0, n = 0, wrong = 0;
        for (double t = 0; t < 7; t += 0.05)
        {
            double wide = 0.2, mid = t < 1 ? 0.5 : Clamp(wide, 0.5 + 0.3 * Math.Sin((t - 1) * 1.4)), fish = t < 1 ? 0.5 : 0.5 + 0.33 * Math.Sin((t - 1) * 1.1), fill = 0.1 + t * 0.11, night = t > 3 && t < 3.5 ? 1 : t >= 3.5 && t < 4.2 ? (4.2 - t) / 0.7 : 0, l, r, x;
            using (Bitmap b = new Bitmap(778, 166, PixelFormat.Format32bppRgb))
            {
                using (Graphics c = Graphics.FromImage(b))
                {
                    Scene(c, 190, 165, 130); Box(c, 0, 91, 778, 32, 92, 88, 78); Box(c, mid * 778 - 78, 87, 156, 40, 8, 8, 9); Box(c, mid * 778 - 66, 105, 18, 4, 235, 235, 235); Box(c, 181, 158, 416, 8, 105, 104, 99); Box(c, 181, 158, 416 * fill, 8, 3, 3, 3);
                    using (Brush q = new SolidBrush(Color.FromArgb((int)(255 * night), 0, 0, 0))) c.FillRectangle(q, 0, 0, 778, 166);
                    int m = (int)Math.Round(fish * 778 - 0.5); Box(c, m - 5, 74, 11, 62, 95, 95, 95); Box(c, m - 3, 75, 7, 60, 8, 8, 8); if (night > 0.3) using (Pen p = new Pen(Color.White, 3)) c.DrawLine(p, m - 50, 126, m + 50, 88);
                }
                Frame f = Frame.FromBitmap(b); n++; bool a = g.Fish(f, out x), z = g.Bar(f, out l, out r); if (a && Math.Abs(x - fish) > 0.008 || z && Math.Abs((l + r) / 2 - mid) > 0.012) { wrong++; if (Show) log.AppendLine("t " + t.ToString("0.00") + " fish " + fish.ToString("0.000") + " seen " + (a ? x : -1).ToString("0.000") + " bar " + mid.ToString("0.000") + " seen " + (z ? (l + r) / 2 : -1).ToString("0.000") + " wide " + (r - l).ToString("0.000") + " dark " + night.ToString("0.00")); }
                if (a && (z && r - l < 0.215 && Math.Abs(g.Progress(f) - fill) < 0.02 || night > 0.6)) good++;
            }
        }
        return Say(log, good >= n * 0.95 && wrong == 0 && g.Own, "Darkheart: follows the black marker and bar through the dark in " + good + " of " + n + " pictures, " + wrong + " wrong");
    }
    static bool Grey(System.Text.StringBuilder log)
    {
        int good = 0, n = 0, wrong = 0; bool opens = true, own = true;
        foreach (double wide in new double[] { 0.52, 0.1 })
        {
            Bat g = new Bat();
            for (double t = 0; t < 6; t += 0.05)
            {
                double mid = t < 1 ? 0.5 : Clamp(wide, 0.5 + 0.45 * Math.Sin((t - 1) * 1.2)), fish = t < 1 ? 0.5 : 0.5 + 0.3 * Math.Sin((t - 1) * 1.5), fill = 0.1 + t * 0.12, l, r, x;
                using (Bitmap b = new Bitmap(778, 166, PixelFormat.Format32bppRgb))
                {
                    using (Graphics c = Graphics.FromImage(b))
                    {
                        Scene(c, 120, 92, 66); Box(c, 0, 91, 778, 32, 60, 45, 33); double a = (mid - wide / 2) * 778 - 13, w = wide * 778 + 26; for (int i = 0; i < w; i++) { int q = (int)(8 + 38 * Math.Sin(Math.PI * i / w)); Box(c, a + i, 74, 1, 66, q, q, q + 1); }
                        int m = (int)Math.Round(fish * 778 - 0.5); Box(c, m - 9, 69, 19, 73, 98, 98, 98); Box(c, m - 3, 69, 7, 73, 0, 0, 0);
                        Box(c, 178, 158.5, 422, 14, 250, 250, 250); Box(c, 182, 162, 414, 9, 92, 92, 92); Box(c, 182, 162, 414 * fill, 9, 26, 26, 26);
                    }
                    Frame f = Frame.FromBitmap(b); if (t == 0) opens &= new Bat().Opens(f); n++; bool z = g.Bar(f, out l, out r), y = g.Fish(f, out x); if (y && Math.Abs(x - fish) > 0.008 || z && (Math.Abs(l - (mid - wide / 2)) > 0.015 || Math.Abs(r - (mid + wide / 2)) > 0.015)) wrong++; else if (y && z && Math.Abs(g.Progress(f) - fill) < 0.03) good++;
                }
            }
            own &= g.Own;
        }
        bool none; using (Bitmap b = new Bitmap(778, 166, PixelFormat.Format32bppRgb)) { using (Graphics c = Graphics.FromImage(b)) Scene(c, 20, 20, 22); none = !new Bat().Opens(Frame.FromBitmap(b)); }
        return Say(log, good >= n * 0.93 && wrong <= n * 0.01 && opens && none && own, "Wingripper: follows the grey bar, wide and narrow, in " + good + " of " + n + " pictures, " + wrong + " wrong" + (opens ? "" : ", does not notice the reel") + (none ? "" : ", sees a reel in dark scenery"));
    }
    static bool Plate(System.Text.StringBuilder log)
    {
        Truck g = new Truck(); int good = 0, n = 0; bool opens = false; const int row = 95; const double wide = 0.522;
        for (double t = 0; t < 6; t += 0.05)
        {
            double mid = t < 1 ? 0.5 : Clamp(wide, 0.5 + 0.3 * Math.Sin((t - 1) * 1.2)), white = t < 1 ? 0.34 : 0.34 + 0.1 * Math.Sin(t - 1), blue = t < 1 ? 0.66 : 0.66 - 0.3 * Math.Sin((t - 1) * 0.9), fill = 0.1 + t * 0.12, l, r, x;
            using (Bitmap b = new Bitmap(778, 200, PixelFormat.Format32bppRgb))
            {
                using (Graphics c = Graphics.FromImage(b))
                {
                    Scene(c, 120, 140, 160); Box(c, 0, row - 30, 778, 76, 26, 26, 27); Box(c, 0, row - 22, 778, 36, 170, 170, 172); Box(c, (mid - wide / 2) * 778, row - 23, wide * 778, 46, 40, 40, 41);
                    Box(c, mid * 778 - 117, row - 12, 24, 24, 48, 0, 3); Box(c, mid * 778 - 12, row - 12, 24, 24, 62, 46, 16); Box(c, mid * 778 + 93, row - 12, 24, 24, 4, 52, 11); Box(c, white * 778 - 4, row - 67, 8, 127, 205, 205, 205); Box(c, blue * 778 - 4, row - 67, 8, 127, 140, 150, 186);
                    Box(c, 175, row + 70, 429, 10, 28, 28, 28); Box(c, 175, row + 70, 6 + 418 * fill, 10, 170, 170, 170);
                }
                Frame whole = Frame.FromBitmap(b), f = whole.Cut(0, 0, 778, 166); if (t == 0) opens = new Truck().Opens(f); n++; bool z = g.Bar(f, out l, out r), y = g.Fish(f, out x); g.See(new View(whole, 0, 0, new Rectangle(0, 88, 778, 36)), t, t);
                if (z && y && Math.Abs(x - white) < 0.01 && Math.Abs(g.Other - blue) < 0.015 && Math.Abs(l - (mid - wide / 2)) < 0.012 && Math.Abs(r - (mid + wide / 2)) < 0.012 && Math.Abs(g.Progress(f) - fill) < 0.03) good++;
            }
        }
        bool none; using (Bitmap b = new Bitmap(778, 166, PixelFormat.Format32bppRgb)) { using (Graphics c = Graphics.FromImage(b)) Scene(c, 60, 50, 20); none = !new Truck().Opens(Frame.FromBitmap(b)); }
        return Say(log, good >= n * 0.93 && opens && none && g.Own, "D.R.E.D.: finds the plate and both fish in " + good + " of " + n + " pictures" + (opens ? "" : ", does not notice the reel") + (none ? "" : ", sees a reel in scenery"));
    }
    // Two fish that can share the bar should nearly always be on it together; of two that cannot, one always should.
    static bool Steer(System.Text.StringBuilder log)
    {
        double[] got = new double[2]; for (int far = 0; far < 2; far++)
        {
            Random rnd = new Random(7); ReelBrain brain = new ReelBrain(); double wide = far == 0 ? 0.522 : 0.3, bar = 0.5, v = 0, a = 0.35, b = 0.65, ta = a, tb = b; int hit = 0, n = 0; Queue<bool> lag = new Queue<bool>(new bool[] { false, false, false }); Wish w = new Wish();
            for (int i = 0; i < 2400; i++)
            {
                if (rnd.NextDouble() < 0.01) ta = far == 0 ? 0.15 + 0.4 * rnd.NextDouble() : 0.05 + 0.15 * rnd.NextDouble(); if (rnd.NextDouble() < 0.01) tb = far == 0 ? Math.Min(0.95, ta + 0.36 * rnd.NextDouble()) : 0.8 + 0.15 * rnd.NextDouble(); a += (ta - a) * 0.033; b += (tb - b) * 0.033;
                Seen s = new Seen(); s.Bar = s.Fish = true; s.BarL = bar - wide / 2; s.BarR = bar + wide / 2; s.FishX = a; w.Second = b; lag.Enqueue(brain.Hold(s, i / 60.0, i / 60.0, 50, w)); v += (lag.Dequeue() ? 1.1 : -1.1) / 60; bar += v / 60; if (bar < wide / 2) { bar = wide / 2; v = Math.Abs(v) * 0.4; } if (bar > 1 - wide / 2) { bar = 1 - wide / 2; v = -Math.Abs(v) * 0.4; }
                if (i < 180) continue; bool on1 = Math.Abs(a - bar) < wide / 2, on2 = Math.Abs(b - bar) < wide / 2; if (far == 0 && Math.Abs(a - b) > wide * 0.85) continue; n++; if (far == 0 ? on1 && on2 : on1 || on2) hit++;
            }
            got[far] = hit / (double)n;
        }
        return Say(log, got[0] > 0.9 && got[1] > 0.95, "two fish: both on the bar " + (got[0] * 100).ToString("0") + "% of the time, one of them when they are too far apart " + (got[1] * 100).ToString("0") + "%");
    }
    static bool Ask(System.Text.StringBuilder log)
    {
        bool ok = true; foreach (int h in new int[] { 720, 1009 }) foreach (bool right in new bool[] { false, true })
        {
            Rectangle game = new Rectangle(0, 0, h * 16 / 9, h), at = Fork.Area(game); using (Bitmap b = new Bitmap(at.Width, at.Height, PixelFormat.Format32bppRgb))
            {
                using (Graphics c = Graphics.FromImage(b)) using (Font big = new Font("Segoe UI", h * 0.04f, FontStyle.Bold, GraphicsUnit.Pixel)) using (Font small = new Font("Segoe UI", h * 0.027f, FontStyle.Bold, GraphicsUnit.Pixel)) using (StringFormat mid = new StringFormat())
                {
                    c.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; mid.Alignment = mid.LineAlignment = StringAlignment.Center; c.Clear(Color.FromArgb(60, 80, 62)); float x = at.Width / 2f, y = h * 0.2f - at.Y; c.DrawString("Choose one!", big, Brushes.White, x, y, mid);
                    for (int i = 0; i < 2; i++) { float q = x + (i == 0 ? -0.108f : 0.108f) * h; if (right == (i == 1)) { c.DrawString("Darkened", small, Brushes.LightGray, q, y + 0.342f * h, mid); c.DrawString("Haddock", small, Brushes.White, q, y + 0.373f * h, mid); } else c.DrawString("Mullet", small, Brushes.White, q, y + 0.358f * h, mid); }
                }
                List<Point> p = Fork.Find(b, h); ok &= p.Count == 4 && (p[0].X > at.Width / 2) == right; using (Graphics c = Graphics.FromImage(b)) c.Clear(Color.FromArgb(60, 80, 62)); ok &= Fork.Find(b, h).Count == 0;
            }
        }
        return Say(log, ok || RodName.Error != "", "Splitbranch Twig: sees the question and picks the fish with a mutation");
    }
    static bool Names(System.Text.StringBuilder log)
    {
        bool ok = RodName.Match("1 D.R.E.D.") == "D.R.E.D." && RodName.Match("DRED") == "D.R.E.D." && RodName.Match("Dreambreaker") == "Dreambreaker" && RodName.Match("Red Dread Dredge Hundred") == "" && RodName.Match("Wingripper") == "Wingripper" && RodName.Match("Darkheart") == "Darkheart" && RodName.Match("Splitbranch Twig") == Fork.Rod && RodName.Match("Darkened Haddock") == "" && MiniGame.For("Darkheart") is Dark && MiniGame.For("Wingripper") is Bat && MiniGame.For("D.R.E.D.") is Truck;
        return Say(log, ok, "knows Darkheart, Wingripper, D.R.E.D. and Splitbranch Twig by name");
    }
}
// Halibut Harpoon: a few times in a reel a volley of black arrows shoots down, all close together, and every one that hits the bar adds
// progress. The first ones show where the rest will land, so the bar leans that way, never further than the fish allows.
class Volley : MiniGame
{
    readonly List<double[]> arrows = new List<double[]>(); // time, place
    public int Seen; public double LastX, LastT = -9;
    public Volley() { Doing = "catching the arrows"; }

    // Its panel always has the same colours, so the bar and the marker can be read at once, whatever moves behind the panel.
    int reads; double fish = 0.5; public override bool Own { get { return reads >= 2; } }
    static readonly int[] Inside = { 8, 10, 12, 14, 16, 22, 24, 26 }, Across = { -3, 0, 3, 8, 12, 16, 22, 26, 30 };
    static int Px(Frame f, int x, double y) { int yi = (int)Math.Round(y); return yi < 0 || yi >= f.H ? 0xFFFFFF : f.Px[yi * f.W + x]; }
    static bool Close(int p, int r, int g, int b) { return Math.Abs(((p >> 16) & 255) - r) < 19 && Math.Abs(((p >> 8) & 255) - g) < 18 && Math.Abs((p & 255) - b) < 22; }
    public override bool Bar(Frame f, out double left, out double right)
    {
        int w = f.W, first = -1, last = -1, run = 0, on = 0, off = 0; double k = w / 778.0; left = right = 0;
        for (int x = 0; x < w; x++)
        {
            int bar = 0, track = 0; foreach (int y in Inside) { int p = Px(f, x, (88 + y) * k); if (Close(p, 83, 72, 160)) bar++; else if (Close(p, 42, 38, 117)) track++; }
            if (track >= 5) off++; if (bar >= 5) { on++; if (++run >= 3) { if (first < 0) first = x - 2; last = x; } } else run = 0;
        }
        double n = (last - first + 1) / (double)w; if (first < 0 || on + off < 0.7 * w || n < 0.06 || on < 0.7 * (last - first)) return false;
        left = Math.Max(0, first - 2 * k) / w; right = Math.Min(w, last + 1 + 2 * k) / w; return true;
    }
    public override bool Fish(Frame f, out double at)
    {
        int w = f.W, st = -1; double k = w / 778.0, best = 9; at = fish;
        for (int x = 0; x <= w; x++)
        {
            int dark = 0; if (x < w) foreach (int y in Across) { int p = Px(f, x, (88 + y) * k); if (Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)) < 56) dark++; }
            if (dark >= 8) { if (st < 0) st = x; continue; } if (st < 0) continue;
            int n = x - st; double c = (st + x) / 2.0 / w; st = -1; if (n < 2 || n > 11 * k + 1) continue; if (Math.Abs(c - fish) < best) { best = Math.Abs(c - fish); at = c; }
        }
        double l, r; if (best > 1) return false; if (reads < 9 && Bar(f, out l, out r)) reads++; fish = at; return true;
    }
    public override Rectangle Area(Rectangle t) { double k = t.Width / 778.0; return Rectangle.FromLTRB(t.X, t.Y - (int)(850 * k), t.Right, t.Y + (int)(68 * k)); }

    // Arrows still in the air: a straight, narrow, nearly upright black stroke where it was lighter a moment ago. Its line shows where it will land.
    class Sky { public double T; public byte[] L; }
    readonly List<Sky> skies = new List<Sky>(); const int Rows = 83; public int InAir; public double AirX, AirT = -9;
    void Above(View v, double t, List<double> found)
    {
        int w = v.Track.Width; double k = v.K; Sky now = new Sky { T = t, L = new byte[Rows * w] };
        for (int r = 0; r < Rows; r++) for (int x = 0; x < w; x++) { int p = v.At(v.Track.X + x, v.Track.Y - (20 + 10 * r) * k); now.L[r * w + x] = p < 0 ? (byte)255 : (byte)Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)); }
        skies.RemoveAll(q => t - q.T > 0.3 || q.T > t); Sky old = null; foreach (Sky q in skies) if (t - q.T > 0.055) old = q; skies.Add(now); if (old == null) return;
        List<double[]> chains = new List<double[]>(); // last row, place there, first row, place there, rows, rows that were lighter before
        for (int r = 0; r < Rows; r++)
        {
            int st = -1, fresh = 0;
            for (int x = 0; x <= w; x++)
            {
                if (x < w && now.L[r * w + x] < 44) { if (st < 0) { st = x; fresh = 0; } if (old.L[r * w + x] > now.L[r * w + x] + 22) fresh++; continue; }
                if (st < 0) continue; int n = x - st; double c = (st + x) / 2.0; st = -1; if (n < 6 * k || n > 36 * k || fresh < 0.6 * n) continue;
                double[] to = null; foreach (double[] q in chains) if (r - q[0] >= 1 && r - q[0] <= 2 && Math.Abs(c - q[1]) < 5.5 * k * (r - q[0]) + 2) to = q;
                if (to == null) chains.Add(new double[] { r, c, r, c, 1 }); else { to[0] = r; to[1] = c; to[4]++; }
            }
        }
        foreach (double[] q in chains)
        {
            double tall = q[0] - q[2] + 1; if (q[4] < 5 || tall > 16) continue; bool clear = q[4] >= 7;
            double slope = (q[1] - q[3]) / Math.Max(1, q[0] - q[2]), c = (q[3] - slope * (q[2] + 5.5)) / w; if (Math.Abs(slope) < 4.5 * k && c > 0.02 && c < 0.98) found.Add(clear ? c : -c); // the strip under the lower rim is five and a half rows further down
        }
    }

    static bool Gold(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return p >= 0 && r > 95 && r > b + 35 && r >= g; }
    static bool Black(int p) { return p >= 0 && ((p >> 16) & 255) < 62 && ((p >> 8) & 255) < 62 && (p & 255) < 66; }
    // An arrowhead covers a piece of the panel's golden lower rim, and below that piece it is black all the way.
    public override void See(View v, double t, double land)
    {
        int w = v.Track.Width, st = -1, gold = 0; double k = v.K; List<double> now = new List<double>();
        for (int x = (int)(14 * k); x <= w - (int)(14 * k); x++)
        {
            bool rim = x == w - (int)(14 * k); for (double y = 36; y <= 42 && !rim; y++) rim = Gold(v.At(v.Track.X + x, v.Track.Y + y * k));
            if (!rim) { if (st < 0) st = x; continue; }
            gold++; if (st < 0) continue; int a = st, n = x - st; st = -1; if (n < 10 * k || n > 70 * k) continue;
            int black = 0, all = 0; for (int q = a + n / 5; q < a + n - n / 5; q += 2) for (double y = 42; y <= 50; y += 2) { all++; if (Black(v.At(v.Track.X + q, v.Track.Y + y * k))) black++; }
            double c = (a + n / 2.0) / w; if (black < 0.75 * all || Math.Abs(c - FishAt) < 0.017) continue; now.Add(c);
        }
        if (gold > 0.6 * w) foreach (double c in now) { arrows.Add(new double[] { t, c, 1 }); if (t - LastT > 0.05 || Math.Abs(c - LastX) > 0.02) Seen++; if (t - LastT > 1) Hits++; LastX = c; LastT = t; }
        List<double> air = new List<double>(); Above(v, t, air); foreach (double a in air) { double c = Math.Abs(a); arrows.Add(new double[] { t, c, a > 0 ? 0 : -1 }); InAir++; AirX = c; AirT = t; }
        if (arrows.Count > 0 && t - arrows[arrows.Count - 1][0] > 0.17) arrows.Clear(); // the volley is over: straight back to the fish
        arrows.RemoveAll(q => t - q[0] > 0.5); if (arrows.Count == 0) { Wish.LeanFrom = -1; return; }
        List<double> at = new List<double>(); foreach (double[] q in arrows) at.Add(q[1]); at.Sort(); double mid = at[at.Count / 2], from = mid - 0.04, to = mid + 0.04; double agree = 0;
        foreach (double[] q in arrows) if (Math.Abs(q[1] - mid) < 0.1) { agree += q[2] >= 0 ? 2 : 1; if (q[2] > 0) { from = Math.Min(from, q[1]); to = Math.Max(to, q[1]); } }
        if (agree < 2) { Wish.LeanFrom = -1; return; } // a single dark stroke in the scenery is not a volley
        Wish.LeanFrom = Math.Max(0, from - 0.04); Wish.LeanTo = Math.Min(1, to + 0.04);
    }
}