// The special mini games some rods add to the reel. Everything here only looks at the screen.
// Each game watches its own part of the panel and tells the reel planner what it wants: places the bar has to be
// (or must not be) at a certain moment, moments when a click is welcome, or a key to press right now.
// PLUS marks what only the full app has: playing the mini games. The free app keeps what it takes to see and steer each rod.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

// What a mini game asks of the reel planner. All times are "as seen on screen".
class Wish
{
    public List<double[]> Targets = new List<double[]>(); // time, x along the track, half width, weight: + the bar must cover it, - it must stay clear
    public List<double[]> Press; // null: click any time. Otherwise the only moments a press may land: from, best, to
    public List<double> Beats;   // moments that each need exactly one press, in order; the plan only chooses how long to hold
    public double MinGap;        // shortest time between a press and a release, 0 for no limit
    public double Reward;        // how much a well-timed click is worth to the planner
    public bool Limited { get { return Press != null || Beats != null || MinGap > 0; } }
}

// Part of the screen, with where it came from.
class View
{
    public Frame F; public int X0, Y0; public Rectangle Track; public double K; // K: size compared with a 1920 x 1009 game window
    public View(Frame f, int x0, int y0, Rectangle track) { F = f; X0 = x0; Y0 = y0; Track = track; K = track.Width / 778.0; }
    public int At(double x, double y) // screen position to pixel, -1 when outside
    {
        int xi = (int)Math.Round(x) - X0, yi = (int)Math.Round(y) - Y0;
        return xi < 0 || yi < 0 || xi >= F.W || yi >= F.H ? -1 : F.Px[yi * F.W + xi] & 0xFFFFFF; // without the mask, pure white would read as -1
    }
    public static int Lum(int p) { return (((p >> 16) & 255) * 3 + ((p >> 8) & 255) * 6 + (p & 255)) / 10; }
    public static int Low(int p) { return Math.Min((p >> 16) & 255, Math.Min((p >> 8) & 255, p & 255)); }
}

// Reads the rod's name off the hotbar with the text reader built into Windows.
static class RodName
{
    public const string Banned = "Stellarwave Melody";
    static readonly string[] Special = { "Black Fairy", "Lullaby", "Requiem", "Dreambreaker", "Tranquility Rod", "Pinion's Aria", "Meteoric Rod", "Apollo's Sunshot", "Noiseform", "Verdant Oath", "Rod of the Singularity" };
    static Windows.Media.Ocr.OcrEngine engine; static readonly object gate = new object();
    public static string Error = "";

    static string Letters(string s) { char[] c = new char[s.Length]; int n = 0; foreach (char x in s.ToLowerInvariant()) if (x >= 'a' && x <= 'z') c[n++] = x; return new string(c, 0, n); }

    // Fewest wrong letters between the name and any stretch of the text.
    static int Off(string text, string name)
    {
        string t = Letters(text), k = Letters(name); int[] row = new int[k.Length + 1]; int best = k.Length;
        for (int j = 0; j <= k.Length; j++) row[j] = j;
        foreach (char c in t)
        {
            int diag = row[0]; row[0] = 0;
            for (int j = 1; j <= k.Length; j++) { int up = row[j]; row[j] = Math.Min(diag + (c == k[j - 1] ? 0 : 1), Math.Min(up, row[j - 1]) + 1); diag = up; }
            best = Math.Min(best, row[k.Length]);
        }
        return best;
    }

    public static bool IsBanned(string text) { return Off(text, "Stellarwave") <= 3 || Off(text, "Stellarwave Melody") <= 5; }
    public static string Match(string text) { foreach (string s in Special) if (Off(text, s) <= (s.Length > 9 ? 2 : 1)) return s; return ""; }

    // The words in a picture, each with its box.
    static List<KeyValuePair<string, RectangleF>> Words(Bitmap src, int scale)
    {
        List<KeyValuePair<string, RectangleF>> found = new List<KeyValuePair<string, RectangleF>>(); int w = src.Width * scale, h = src.Height * scale;
        using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, w, h); }
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] bytes = new byte[w * h * 4]; Marshal.Copy(d.Scan0, bytes, 0, bytes.Length); b.UnlockBits(d);
            Windows.Storage.Streams.DataWriter dw = new Windows.Storage.Streams.DataWriter(); dw.WriteBytes(bytes);
            using (Windows.Graphics.Imaging.SoftwareBitmap sb = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(dw.DetachBuffer(), Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, w, h))
            {
                if (engine == null) engine = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
                if (engine == null) { Error = "Windows has no text reader installed for your language"; return found; }
                Windows.Foundation.IAsyncOperation<Windows.Media.Ocr.OcrResult> op = engine.RecognizeAsync(sb);
                for (int i = 0; op.Status == Windows.Foundation.AsyncStatus.Started && i < 1000; i++) Thread.Sleep(2);
                foreach (Windows.Media.Ocr.OcrLine line in op.GetResults().Lines)
                    foreach (Windows.Media.Ocr.OcrWord x in line.Words)
                        found.Add(new KeyValuePair<string, RectangleF>(x.Text, new RectangleF((float)x.BoundingRect.X / scale, (float)x.BoundingRect.Y / scale, (float)x.BoundingRect.Width / scale, (float)x.BoundingRect.Height / scale)));
            }
        }
        return found;
    }

    static string Text(Bitmap b, int scale)
    {
        List<string> s = new List<string>(); foreach (KeyValuePair<string, RectangleF> w in Words(b, scale)) if (Letters(w.Key).Length > 1) s.Add(w.Key);
        return string.Join(" ", s.ToArray());
    }

    public static Rectangle Hotbar(Rectangle game) { double k = game.Height / 1009.0; return new Rectangle(game.X + game.Width / 2 - (int)(316 * k), game.Bottom - (int)(78 * k), (int)(632 * k), (int)(77 * k)); }

    // Text in each hotbar slot from left to right. Empty when the hotbar cannot be read.
    public static List<string> Slots(Bitmap bar)
    {
        List<string> slots = new List<string>();
        lock (gate) try
            {
                double pitch = bar.Width * 69.3 / 632; List<KeyValuePair<string, RectangleF>> words = Words(bar, 3); if (Error != "" || words.Count == 0) return slots;
                double bestCut = 1e9, phase = 0; // nine slots or eight: the grid shifts by half a slot
                for (int half = 0; half < 2; half++)
                {
                    double cut = 0, from = bar.Width / 2.0 - pitch * (half == 0 ? 4.5 : 4);
                    foreach (KeyValuePair<string, RectangleF> w in words) if (Letters(w.Key).Length > 1) { double a = (w.Value.Left - from) / pitch, b = (w.Value.Right - from) / pitch; if (Math.Floor(a) != Math.Floor(b)) cut++; }
                    if (cut < bestCut) { bestCut = cut; phase = from; }
                }
                for (double x = phase; x < bar.Width - pitch / 2; x += pitch)
                {
                    Rectangle r = Rectangle.Intersect(new Rectangle((int)x, 0, (int)pitch, bar.Height), new Rectangle(0, 0, bar.Width, bar.Height)); if (r.Width < pitch * 0.8) continue;
                    using (Bitmap one = bar.Clone(r, PixelFormat.Format32bppRgb)) slots.Add(Text(one, 4));
                }
            }
            catch (Exception e) { Error = e.Message; slots.Clear(); }
        return slots;
    }
}

abstract class MiniGame
{
    public Wish Wish = new Wish();
    public bool Tap;                 // press the action key now
    public string Doing = "";        // shown in the app
    public int Hits;                 // how many times it acted, for testing
    public virtual bool Patterned { get { return false; } }
    public virtual double Progress(Frame reel) { return double.NaN; } // for progress bars the usual reader cannot make out
    public virtual bool Bar(Frame reel, out double left, out double right) { left = right = 0; return false; } // when the rod shows its bar more clearly than the usual reader sees it
    public virtual bool Fish(Frame reel, out double x) { x = 0; return false; }
    // The fish marker is a tall dark capsule that sticks out above and below the bar and the zones.
    // sway: how far down, at most, the rod's panel may bob.
    protected static bool Capsule(Frame f, ref double lastFish, out double at, int sway = 0)
    {
        double k = f.W / 778.0, best = 14; int w = f.W; at = -1; int[] rows = { 77, 79, 81, 83, 86, 126, 129, 131, 133 }; // zone marks can cover its middle
        for (int dy = 0; dy <= sway; dy += 2)
            for (int x = (int)(2 * k); x < w - 2 * k; x++)
            {
                bool dark = true; double contrast = 0; int n = 0; double[] mine = new double[rows.Length];
                for (int i = 0; i < rows.Length && dark; i++)
                {
                    int y = (int)((rows[i] + dy) * k); if (y >= f.H) continue; int o = y * w, m = 0; double c = 0;
                    for (int j = -1; j <= 1; j++) { int q = x + (int)(j * 2 * k); if (q < 0 || q >= w) continue; c += View.Lum(f.Px[o + q]); m++; }
                    mine[i] = c / m; dark = mine[i] < 50;
                }
                if (!dark) continue;
                for (int i = 0; i < rows.Length; i++)
                {
                    int y = (int)((rows[i] + dy) * k); if (y >= f.H) continue; int o = y * w; double a = 0, b = 0;
                    for (int j = 5; j <= 12; j += j < 7 ? 1 : 5) { int l = x - (int)(j * k), r = x + (int)(j * k); a = Math.Max(a, l >= 0 ? View.Lum(f.Px[o + l]) : 255); b = Math.Max(b, r < w ? View.Lum(f.Px[o + r]) : 255); } // it has a bright rim
                    contrast += Math.Min(a, b) == 255 ? 0 : Math.Min(a, b) - mine[i]; n++;
                }
                double score = contrast / Math.Max(1, n) - 25 * Math.Min(1, Math.Abs(x / (double)w - lastFish) * 2);
                if (score > best) { best = score; at = (x + 0.5) / w; }
            }
        if (at < 0) return false; lastFish = at; return true;
    }
    public virtual bool Own { get { return false; } } // reads both the bar and the fish by itself, so there is nothing to learn as a reel opens
    public virtual bool Flips(double fill) { return false; } // holding moves the bar left instead of right
    public virtual double Shaky { get { return 0; } } // seconds the panel may be unreadable without the reel being over
    public virtual Rectangle Area(Rectangle track) { return Rectangle.Empty; }
    public virtual void See(View v, double t, double land) { } // land: the moment on screen when something pressed now takes effect

    public static MiniGame For(string rod)
    {
        switch (rod)
        {
            case "Lullaby": return new Metronome();
            case "Requiem": return new Tapping();
            case "Dreambreaker": return new Inverted();
            case "Apollo's Sunshot": return new Charge();
            case "Rod of the Singularity": return new BlackHole();
            case "Verdant Oath": return new Sprout();
            case "Noiseform": return new Beams();
            case "Meteoric Rod": return new Meteors();
        }
        return null;
    }

    // Straight line through points {t, y}: value at t = 0 and slope.
    public static bool Line(List<double[]> p, int col, out double at0, out double slope)
    {
        double n = p.Count, st = 0, sy = 0, stt = 0, sty = 0; at0 = slope = 0; if (n < 2) return false; double t0 = p[0][0];
        foreach (double[] q in p) { double t = q[0] - t0; st += t; sy += q[col]; stt += t * t; sty += t * q[col]; }
        double d = n * stt - st * st; if (d < 1e-12) return false;
        slope = (n * sty - st * sy) / d; at0 = (sy - slope * st) / n - slope * t0; return true;
    }
}

// Requiem: every press and every release adds progress, but clicking too fast snaps the line.
class Tapping : MiniGame
{
    public static double Gap = 0.25; // measured: 0.15 snapped nearly every line, 0.25 none
    public Tapping()
    {
        Wish.MinGap = Gap;
    }
}

// Dreambreaker: past 40% the controls are reversed.
class Inverted : MiniGame
{
    public Inverted() { Doing = "reversing the controls past 40%"; }
    public override bool Flips(double fill) { return fill > 0.405; }
}

// Apollo's Sunshot: a charge meter rides right above the bar, as wide as the bar itself. Once it is full and yellow,
// a click with the fish on the bar is worth a big step of progress.
class Charge : MiniGame
{
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int y0 = (int)(62 * k), rows = 0, run = 0, gap = 0, best = 0, end = 0, yellow = 0, bestYellow = 0; int[] warm = new int[f.W], gold = new int[f.W]; left = right = 0;
        for (int y = y0; y < 67 * k; y++, rows++)
            for (int x = 0; x < f.W; x++)
            {
                int p = f.Px[y * f.W + x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                if (r - b > 45 && r > g + 8 && r > 95) warm[x]++; if (r > 220 && g > 200 && b < 160) gold[x]++;
            }
        for (int x = 0; x <= f.W; x++)
        {
            if (x < f.W && warm[x] >= rows * 0.6) { run += gap + 1; gap = 0; if (gold[x] >= rows * 0.6) yellow++; if (run > best) { best = run; end = x; bestYellow = yellow; } }
            else if (run > 0 && ++gap > 4 * k) { run = gap = yellow = 0; }
        }
        if (best < 70 * k || best > 700 * k) return false;
        right = (end + 1) / (double)f.W; left = right - best / (double)f.W;
        return true;
    }
}

// Rod of the Singularity: the bar starts off to one side and sometimes goes dark, but its glowing outline stays.
class BlackHole : MiniGame
{
    double lastFish = 0.5;
    public BlackHole() { Doing = "following the glowing outline"; }
    public override bool Own { get { return true; } }
    public override bool Fish(Frame f, out double at) { return Capsule(f, ref lastFish, out at, 14); }
    static bool Vivid(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255, top = Math.Max(r, Math.Max(g, b)); return r > 112 && r >= b - 12 && top - Math.Min(r, Math.Min(g, b)) > 56; }
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int w = f.W, best = 0, end = 0; left = right = 0;
        for (int dy = 0; dy <= 14; dy++) // the whole panel bobs up and down
        {
            int run = 0, gap = 0, a = (int)((85 + dy) * k) * w, b = (int)((128 + dy) * k) * w;
            for (int x = 0; x <= w; x++)
            {
                if (x < w && Vivid(f.Px[a + x]) && Vivid(f.Px[b + x])) { run += gap + 1; gap = 0; if (run > best) { best = run; end = x; } }
                else if (run > 0 && ++gap > 15 * k) run = gap = 0;
            }
        }
        if (best < 150 * k || best > 740 * k) return false; // nearly the whole track: control enchants can make the bar very wide
        right = (end + 1.0) / w; left = right - best / (double)w; return true;
    }
}
// Verdant Oath: the bar is two brown blocks with a green middle that grows while the fish is on it. Brown costs progress.
class Sprout : MiniGame
{
    public double WholeL, WholeR; public override bool Own { get { return true; } }
    static bool Brown(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return r > 60 && r > g + 8 && r - b > r * 0.555; }
    static bool Marker(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return b > r + 9 && b > g + 4; }
    static int Count(Frame f, int x, int y0, int y1, Func<int, bool> test, out int rows) { int n = 0; rows = 0; double k = f.W / 778.0; for (double y = y0; y <= y1; y += 2) { rows++; if (test(f.Px[(int)(y * k) * f.W + x])) n++; } return n; }
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int w = f.W, first = -1, last = -1, start = -1, rows; left = right = 0; List<int[]> runs = new List<int[]>();
        for (int x = 0; x <= w; x++)
        {
            bool on = x < w && Count(f, x, 95, 104, Brown, out rows) >= rows * 0.7;
            if (on) { if (start < 0) start = x; last = x; }
            else if (start >= 0 && (x == w || x - last > 3 * k)) { if (last - start > 8 * k) runs.Add(new int[] { start, last }); start = -1; }
        }
        if (runs.Count == 0) return false;
        first = runs[0][0]; last = runs[runs.Count - 1][1]; WholeL = first / (double)w; WholeR = (last + 1.0) / w;
        left = WholeL; right = WholeR; return last - first >= 100 * k;
    }
    public override bool Fish(Frame f, out double x)
    {
        double k = f.W / 778.0; int start = -1, best = 0, rows; x = 0;
        for (int i = 0; i <= f.W; i++)
        {
            bool on = i < f.W && Count(f, i, 92, 120, Marker, out rows) >= rows * 0.8;
            if (on) { if (start < 0) start = i; } else if (start >= 0) { int n = i - start; if (n > best && n < 16 * k) { best = n; x = (start + i) / 2.0 / f.W; } start = -1; }
        }
        return best >= 4 * k;
    }
}

// Noiseform: a big sign flashes above the reel (green circle, white square or black triangle), then three marked zones
// appear on the track. About 2.3 seconds later beams strike them, and the bar has to be touching the zone with the sign shown.
class Beams : MiniGame
{
    public override double Shaky { get { return 0.7; } } // the beams shake the panel
    public override bool Own { get { return true; } }

    // Right along its lower outline the bar darkens the scenery; the row just below that is untouched.
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int a = (int)Math.Round(126 * k), b = (int)Math.Round(128.5 * k), run = 0, gap = 0, best = 0, end = 0; left = right = 0; if (b >= f.H) return false;
        for (int x = 0; x <= f.W; x++)
        {
            bool dark = false; if (x < f.W) { int u = View.Lum(f.Px[a * f.W + x]), v = View.Lum(f.Px[b * f.W + x]); dark = u < v * 0.8 && v > 12; }
            if (dark) { run += gap + 1; gap = 0; if (run > best) { best = run; end = x; } } else if (run > 0 && ++gap > 16 * k) run = gap = 0;
        }
        if (best < 90 * k || best > 740 * k) return false; // nearly the whole track: control enchants can make the bar very wide
        right = Math.Min(1, (end + 2) / (double)f.W); left = Math.Max(0, right - (best + 3) / (double)f.W); return true;
    }

    public override bool Fish(Frame f, out double at) { return Capsule(f, ref lastFish, out at); }
    double lastFish = 0.5;

}

// Lullaby: a needle swings over a half ring with a bright section at the top and at both ends. A click while it is over
// a section helps; a click anywhere else costs progress. The swing is perfectly steady, so everything seen of it during the
// last few seconds goes into one estimate of its rhythm, and every beat gets one press at its exact moment.
class Metronome : MiniGame
{
    // The bar is one long bright pastel stretch on a dark track. Only the dark fish marker and its star, up to 50 pixels together, interrupt it.
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int w = f.W, start = -1, last = -1, best = 0; left = right = 0;
        for (int x = 0; x <= w; x++)
        {
            int on = 0, n = 0; if (x < w) for (double y = 92; y <= 118; y += 2) { int o = (int)(y * k) * w + x; if (o >= f.Px.Length) break; n++; if (View.Lum(f.Px[o]) > 135) on++; }
            if (n > 0 && on >= n * 0.75) { if (start < 0) start = x; last = x; }
            else if (start >= 0 && (x == w || x - last > 60 * k)) { if (last - start > best) { best = last - start; left = start / (double)w; right = (last + 1.0) / w; } start = -1; }
        }
        return best > 90 * k;
    }
}
// Meteoric Rod: every few seconds a glowing rock, 13% of the track wide, crosses the screen in a straight line and lands on
// the track, sometimes straight from above and sometimes from far out at the side. Dodging it is worth 10% progress, a hit costs 15%.
class Meteors : MiniGame
{
    public override double Shaky { get { return 0.7; } } // a hit shakes the whole panel
    public override bool Patterned { get { return true; } }

    // The Meteoric Rod's progress bar is a glow that fades to black at its right end, followed by a step back up.
    public override double Progress(Frame f)
    {
        double k = f.W / 778.0, best = 11, at = -1; int y0 = (int)(161 * k), y1 = Math.Min(f.H, (int)Math.Ceiling(165 * k)); if (y1 <= y0) return -1;
        double[] lum = new double[f.W]; for (int x = 0; x < f.W; x++) { for (int y = y0; y < y1; y++) lum[x] += View.Lum(f.Px[y * f.W + x]); lum[x] /= y1 - y0; }
        for (double x = 188; x < 592; x++)
        {
            double a = 0, b = 0; for (int i = 1; i <= 4; i++) { a += lum[(int)((x - i) * k)] / 4; b += lum[(int)((x + i) * k)] / 4; }
            if (b - a > best && a < 60) { best = b - a; at = (x - 181) / 416; }
        }
        return at;
    }
}
