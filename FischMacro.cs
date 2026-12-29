// Fisch macro: looks at the screen, sends ordinary mouse/keyboard input.
// It never opens the Roblox process, reads its memory, injects code or touches game files.
// Every Windows function it uses is listed in the Native class below.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Coconet")]
[assembly: AssemblyVersion("1.1.0.0")]

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern short VkKeyScan(char c);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size); // colors this app's own title bar

    // Windows 10 only knows the dark title bar; Windows 11 also takes the exact colors.
    public static void PaintTitle(IntPtr h, Color back, Color text)
    {
        int dark = 1, b = ColorTranslator.ToWin32(back), t = ColorTranslator.ToWin32(text);
        try { DwmSetWindowAttribute(h, 20, ref dark, 4); DwmSetWindowAttribute(h, 35, ref b, 4); DwmSetWindowAttribute(h, 36, ref t, 4); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
    }
}

class Config
{
    // Regions are fractions of the game window: left, top, right, bottom.
    public double ReelL = 0.2974, ReelT = 0.8355, ReelR = 0.7026, ReelB = 0.8712;
    public double ShakeL = 0.08, ShakeT = 0.08, ShakeR = 0.92, ShakeB = 0.90;
    public int FastExtraMs = 0, ShakePauseMs = 20, InputDelayMs = 52;
    public int BiteTimeoutSec = 40, RecastMs = 0, AutoStopMin = 60, RodSlot = 1, EquipSec = 5;
    public string CastMode = "Regular", ShakeMode = "Click", NavKey = "\\", ActionKey = "Shift", Updates = "On";

    static string FilePath { get { return Path.Combine(Application.StartupPath, "settings.ini"); } }

    public static Config Load()
    {
        Config c = new Config();
        if (!File.Exists(FilePath)) return c;
        foreach (string line in File.ReadAllLines(FilePath))
        {
            int i = line.IndexOf('=');
            if (i < 1) continue;
            FieldInfo f = typeof(Config).GetField(line.Substring(0, i));
            if (f == null) continue;
            try { f.SetValue(c, Convert.ChangeType(line.Substring(i + 1), f.FieldType, CultureInfo.InvariantCulture)); }
            catch (FormatException) { }
            catch (OverflowException) { }
        }
        return c;
    }

    public void Save()
    {
        List<string> lines = new List<string>();
        foreach (FieldInfo f in typeof(Config).GetFields(BindingFlags.Public | BindingFlags.Instance))
            lines.Add(f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
        File.WriteAllLines(FilePath, lines.ToArray());
    }

    public Rectangle Reel(Rectangle g) { return Sub(g, ReelL, ReelT, ReelR, ReelB); }
    public Rectangle Shake(Rectangle g) { return Sub(g, ShakeL, ShakeT, ShakeR, ShakeB); }
    static Rectangle Sub(Rectangle g, double l, double t, double r, double b)
    {
        return new Rectangle(g.X + (int)(g.Width * l), g.Y + (int)(g.Height * t),
            Math.Max(8, (int)(g.Width * (r - l))), Math.Max(4, (int)(g.Height * (b - t))));
    }
}

class Frame
{
    public int[] Px; public int W, H;

    public static Frame FromBitmap(Bitmap b)
    {
        Frame f = new Frame(); f.W = b.Width; f.H = b.Height; f.Px = new int[f.W * f.H];
        BitmapData d = b.LockBits(new Rectangle(0, 0, f.W, f.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        Marshal.Copy(d.Scan0, f.Px, 0, f.Px.Length);
        b.UnlockBits(d);
        return f;
    }

    public static Bitmap Shot(Rectangle r)
    {
        Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size);
        return b;
    }

    public static Frame Grab(Rectangle r) { using (Bitmap b = Shot(r)) return FromBitmap(b); }

    public Frame Cut(int x, int y, int w, int h)
    {
        Frame f = new Frame(); f.W = w; f.H = h; f.Px = new int[w * h];
        for (int i = 0; i < h; i++) Array.Copy(Px, (y + i) * W + x, f.Px, i * w, w);
        return f;
    }
}

struct Seen
{
    public bool Fish, Bar;
    public double FishX, BarL, BarR; // 0..1 across the reel region
    public double BarMid { get { return (BarL + BarR) / 2; } }
}

static class Detector
{
    // Reads the casting power meter: a tall tube with black side lines, filling with white from the bottom,
    // and a green cap on top. Returns how full it is from 0 to 1, or -1 if no meter is on screen.
    public static double Meter(Frame f, double k) { int at; return Meter(f, k, -99, out at); }

    // skip: a column that already looked like a meter before the press, so it is scenery.
    public static double Meter(Frame f, double k, int skip, out int at)
    {
        at = -99;
        int minLen = (int)(36 * k), near = 3, far = (int)(26 * k); double best = -1; int bestLen = 0;
        int[] len = new int[f.W], bottom = new int[f.W]; // the longest unbroken black line in each column
        for (int x = 0; x < f.W; x++)
        {
            if (Math.Abs(x - skip) < 5) continue;
            int run = 0;
            for (int y = 0; y <= f.H; y++)
            {
                if (y < f.H && Black(f.Px[y * f.W + x])) { run++; continue; }
                if (run >= minLen && run > len[x] && y - run > 4 && (Green(f.Px[(y - run - 2) * f.W + x]) || Green(f.Px[(y - run - 4) * f.W + x]))) { len[x] = run; bottom[x] = y; }
                run = 0;
            }
        }
        for (int x = 0; x < f.W; x++)
            for (int d = near; d <= far && x + d < f.W && len[x] > 0; d++)
            {
                if (len[x] <= bestLen || Math.Abs(len[x + d] - len[x]) > 3 || Math.Abs(bottom[x + d] - bottom[x]) > 2) continue;
                int dark = 0; // the lines are thin; a dark area is something else
                for (int i = bottom[x] - len[x]; i < bottom[x]; i++) if (x >= 2 && Black(f.Px[i * f.W + x - 2]) || x + d + 2 < f.W && Black(f.Px[i * f.W + x + d + 2])) dark++;
                if (dark > len[x] / 2) continue;
                int full = 0, y = Math.Min(bottom[x], bottom[x + d]) - 2, cx = x + d - 1 - d / 4;
                while (full < len[x] && White(f.Px[(y - full) * f.W + cx])) full++;
                best = Math.Min(1, (full == 0 ? 0 : full + 2) / (len[x] * 1.055)); bestLen = len[x]; at = x; // the cap adds a little on top
            }
        return best;
    }

    static bool Black(int p) { return ((p >> 16) & 255) < 32 && ((p >> 8) & 255) < 32 && (p & 255) < 32; }
    static bool Green(int p) { int g = (p >> 8) & 255; return g > 50 && g > ((p >> 16) & 255) + 18 && g > (p & 255) + 18; }
    static bool White(int p) { return ((p >> 16) & 255) > 215 && ((p >> 8) & 255) > 212 && (p & 255) > 200; }
    // The SHAKE lettering as drawn in a game window 1009 pixels tall. # is white, . is background.
    static readonly string[] Letters = {
        "...####.........#...........#..........##..........#..........#.....###########",
        ".##....###......#...........#..........##..........#.........#......#..........",
        "##.......#......#...........#.........#............#........#.......#..........",
        "#...............#...........#.........#..#.........#.......##.......#..........",
        "#...............#...........#.........#..#.........#......##........#..........",
        "#...............#...........#........#...#.........#.....##.........#..........",
        "#...............#...........#........#....#........#.....#..........#..........",
        ".#..............#...........#........#....#........#....#...........#..........",
        "..##............#...........#.......#.....#........#...###..........#..........",
        "....##..........#############.......#......#.......#..#..#..........#########..",
        "......###.......#...........#.......#......#.......#.#....#.........#..........",
        "........##......#...........#......#.......##......###....#.........#..........",
        ".........##.....#...........#......##########......##......#........#..........",
        "..........#.....#...........#......#........#......#.......##.......#..........",
        "..........#.....#...........#.....#.........##.....#........#.......#..........",
        "..........#.....#...........#.....#..........#.....#.........#......#..........",
        "..........#.....#...........#.....#..........#.....#.........#......#..........",
        "........##......#...........#....#...........##....#..........#.....#..........",
        "###....###......#...........#....#............#....#..........##....#..........",
        "...####.........#...........#....#............#....#...........#....###########",
    };

    // Looks for the shape of the word SHAKE: thin white letters with darkness between them.
    // Snow, ribbons and other white scenery fail because the gaps between the letters are bright too.
    public static bool Shake(Frame f, int gameHeight, out Point at)
    {
        at = Point.Empty;
        double k = gameHeight / 1009.0;
        int tw = (int)Math.Round(Letters[0].Length * k), th = (int)Math.Round(Letters.Length * k);
        if (tw < 20 || th < 6 || f.W < tw + 4 || f.H < th + 4) return false;
        List<int> on = new List<int>(), off = new List<int>();
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                int ly = Math.Min(Letters.Length - 1, (int)(y / k)), lx = Math.Min(Letters[0].Length - 1, (int)(x / k));
                if (Letters[ly][lx] == '#') on.Add(y * f.W + x);
                else if (Clear(lx, ly)) off.Add(y * f.W + x);
            }
        int[] sum = new int[(f.W + 1) * (f.H + 1)]; bool[] lit = new bool[f.W * f.H];
        System.Threading.Tasks.Parallel.For(0, f.H, y =>
        {
            int row = 0;
            for (int x = 0; x < f.W; x++)
            {
                int p = f.Px[y * f.W + x];
                if (((p >> 16) & 255) > 170 && ((p >> 8) & 255) > 170 && (p & 255) > 170) { lit[y * f.W + x] = true; row++; }
                sum[(y + 1) * (f.W + 1) + x + 1] = row;
            }
        });
        for (int i = f.W + 1; i < sum.Length; i++) sum[i] += sum[i - f.W - 1];
        double best = 0.72; int stride = f.W + 1; Point found = Point.Empty; object gate = new object();
        System.Threading.Tasks.Parallel.For(1, f.H - th - 1, y =>
        {
            for (int x = 1; x + tw + 1 < f.W; x++)
            {
                int inBox = sum[(y + th) * stride + x + tw] - sum[y * stride + x + tw] - sum[(y + th) * stride + x] + sum[y * stride + x];
                if (inBox < on.Count * 0.5 || inBox > on.Count * 1.8) continue;
                int o = y * f.W + x, bad = 0, badMax = off.Count / 12;
                for (int i = 0; i < off.Count && bad <= badMax; i++) if (lit[o + off[i]]) bad++;
                if (bad > badMax) continue;
                int good = 0;
                for (int i = 0; i < on.Count; i++)
                {
                    int q = o + on[i];
                    if (lit[q]) good += 2;
                    else if (lit[q - 1] || lit[q + 1] || lit[q - f.W] || lit[q + f.W]) good++;
                }
                double score = good / (2.0 * on.Count);
                lock (gate) if (score > best) { best = score; found = new Point(x + tw / 2, y + th / 2); }
            }
        });
        at = found;
        return found != Point.Empty;
    }

    public static void DrawLetters(Bitmap b, Point at)
    {
        for (int y = 0; y < Letters.Length; y++)
            for (int x = 0; x < Letters[0].Length; x++)
                if (Letters[y][x] == '#') b.SetPixel(at.X - Letters[0].Length / 2 + x, at.Y - Letters.Length / 2 + y, Color.White);
    }

    static bool Clear(int x, int y)
    {
        for (int b = Math.Max(0, y - 1); b <= Math.Min(Letters.Length - 1, y + 1); b++)
            for (int a = Math.Max(0, x - 1); a <= Math.Min(Letters[0].Length - 1, x + 1); a++)
                if (Letters[b][a] == '#') return false;
        return true;
    }
}
// Tracks the reel of any rod without knowing its colors.
// Every reel opens with the fish and the bar frozen in the middle of the track, so those first frames are
// used to learn what this rod's fish line looks like and how wide its bar is. After that the fish line is
// matched by its learned look, and the bar by its two edges, which stay a fixed distance apart.
class RodEye
{
    // Layout in pixels for a track 778 wide, measured from the track's left end and 88 above its top.
    public const int BaseW = 778, BaseH = 166, Above = 88;
    static readonly string[] Hint = { // "Click & ... Anywhere!" as white pixels, 11 rows tall ("Hold" is left out: the angler stands behind it)
        "..........#...##..........##.....................................",
        "...###....#...##..........##............##..........##....#......",
        ".######...#...............##...........#..#.........##....#......",
        ".##.......#...##.....##...##...#.......#..#.........##....#......",
        "##........#...##...####...##..##.......#.##.........##....#......",
        "##........#...##..##......##.##........###..........#######......",
        "##........#...##..##......####........####..##......#######......",
        "##........#...##..##......#####......##..##.#.......##....#......",
        ".##.......#...##..##......##..#......##...###.......##....#......",
        ".######...##..##...#####..##..##......########......##....#......",
        "...###.....#..##.....##...##...##......###..........##....#......" };
    const int HintX = 308, HintY = 7;

    public bool Patterned; // the bar carries an ornate pattern whose lines pass for its ends, so it is matched as a whole picture
    public double PatternCost; float[] pattern; int patternWide;
    const int Bins = 8;

    // Color of column x in each of eight strips across the height of the bar.
    void Strips(Frame f, float[] to)
    {
        double y0 = 91 * k, high = 32 * k / Bins;
        System.Threading.Tasks.Parallel.For(0, Bins, b =>
        {
            int a = R(y0 + b * high), z = Math.Max(a + 1, R(y0 + (b + 1) * high));
            for (int y = a; y < z; y++) for (int x = 0; x < w; x++)
                {
                    int p = f.Px[y * w + x], o = (x * Bins + b) * 3;
                    to[o] += ((p >> 16) & 255) / (float)(z - a); to[o + 1] += ((p >> 8) & 255) / (float)(z - a); to[o + 2] += (p & 255) / (float)(z - a);
                }
        });
    }

    void LearnPattern(Frame f, int half)
    {
        float[] now = new float[w * Bins * 3]; Strips(f, now); int wide = 2 * half + 1, from = (w / 2 - half) * Bins * 3;
        if (pattern == null || patternWide != wide) { patternWide = wide; pattern = new float[wide * Bins * 3]; Array.Copy(now, from, pattern, 0, pattern.Length); }
        else for (int i = 0; i < pattern.Length; i++) pattern[i] += 0.3f * (now[from + i] - pattern[i]);
    }

    // Slides the learned picture along the track. The fish marker, at fishAt here and in the middle of the picture, is left out.
    int FindPattern(Frame f, double pred, double spread, int fishAt)
    {
        float[] now = new float[w * Bins * 3]; Strips(f, now); int best = -1, hide = marker + R(3 * k); double least = 1e9; PatternCost = 999;
        for (int x = 0; x + patternWide <= w; x++)
        {
            double sum = 0, off = Math.Abs(x + patternWide / 2.0 - pred * w) / spread, extra = 1.5 * Math.Min(off, 4); int n = 0;
            for (int c = 1; c < patternWide; c += 3)
            {
                if (Math.Abs(c - patternWide / 2) <= hide || Math.Abs(x + c - fishAt) <= hide) continue;
                int o = (x + c) * Bins * 3, q = c * Bins * 3; double d = 0;
                for (int i = 0; i < Bins * 3; i++) d += Math.Abs(now[o + i] - pattern[q + i]);
                sum += Math.Min(d / (Bins * 3), 60); n++; // a passing rock only spoils the columns it covers
            }
            if (n > 0 && sum / n + extra < least) { least = sum / n + extra; best = x; PatternCost = sum / n; }
        }
        return PatternCost < 22 ? best : -1;
    }

    public bool Art; // the rod draws its own panel; on some of those the bar changes size while reeling
    public int Learned; // frames learned from so far
    public double Width; // bar width as a share of the track
    public double FishCost, FishRest, BarScore;
    public double LastFish { get { return lastFish; } }
    float[] look; int w; double k; float[,] blur, col, empty; bool[] known; double lastFish, lastBar, vFish, vBar; int lostBar, lostFish; bool edgeClean; int marker;
    readonly List<double> widths = new List<double>();

    static int R(double v) { return (int)Math.Round(v); }

    public static Rectangle Region(Rectangle track)
    {
        double k = track.Width / (double)BaseW;
        return new Rectangle(track.X, track.Y - R(Above * k), track.Width, R(BaseH * k));
    }

    // True while a reel is on screen.
    public static bool HintShown(Frame f) { return HintShown(f, 185) || HintShown(f, 225); } // the stricter one for bright daylight water

    static bool HintShown(Frame f, int level)
    {
        double k = f.W / (double)BaseW; int on = 0, lit = 0, off = 0, glare = 0;
        for (int y = 0; y < Hint.Length; y++)
            for (int x = 0; x < Hint[0].Length; x++)
            {
                int px = R((HintX + x) * k), py = R((HintY + y) * k);
                bool white = White(f, px, py, level);
                if (Hint[y][x] == '#')
                {
                    on++;
                    if (white || k != 1 && (White(f, px - 1, py, level) || White(f, px + 1, py, level) || White(f, px, py - 1, level) || White(f, px, py + 1, level))) lit++;
                }
                else { off++; if (white) glare++; }
            }
        return lit > on * 0.85 && glare < off * 0.35;
    }

    static bool White(Frame f, int x, int y, int level)
    {
        if (x < 0 || y < 0 || x >= f.W || y >= f.H) return false;
        int p = f.Px[y * f.W + x];
        return ((p >> 16) & 255) > level && ((p >> 8) & 255) > level && (p & 255) > level;
    }

    bool lined; // the bar's ends are only told apart by being straight lines over its full height
    double[] line;

    // How much each column is a straight upright edge: the same color step in every row across the bar's height.
    // Scenery practically never is one, so this finds even a pale bar on a pale, glowing track.
    void Lines(Frame f)
    {
        int g = Math.Max(1, R(k)), n = Math.Max(1, R(3 * k)), rows = 0, b0 = R(91 * k), b1 = R(124 * k), step = Math.Max(1, R(2 * k));
        line = new double[w]; double[,] d = new double[(b1 - b0) / step + 1, 3];
        for (int x = g + n; x < w - g - n; x++)
        {
            double m0 = 0, m1 = 0, m2 = 0, dev = 0; rows = 0;
            for (int y = b0; y < b1; y += step, rows++)
            {
                int r = 0, gr = 0, b = 0, at = y * w + x;
                for (int i = g; i < g + n; i++)
                {
                    int p = f.Px[at + i], q = f.Px[at - i];
                    r += ((p >> 16) & 255) - ((q >> 16) & 255); gr += ((p >> 8) & 255) - ((q >> 8) & 255); b += (p & 255) - (q & 255);
                }
                m0 += d[rows, 0] = r / (double)n; m1 += d[rows, 1] = gr / (double)n; m2 += d[rows, 2] = b / (double)n;
            }
            m0 /= rows; m1 /= rows; m2 /= rows; double size = Math.Sqrt(m0 * m0 + m1 * m1 + m2 * m2);
            if (size < 3) continue;
            for (int i = 0; i < rows; i++) dev += Math.Sqrt((d[i, 0] - m0) * (d[i, 0] - m0) + (d[i, 1] - m1) * (d[i, 1] - m1) + (d[i, 2] - m2) * (d[i, 2] - m2)) / rows;
            line[x] = Math.Max(0, size - 2 * dev);
        }
    }

    double LineBox(Frame f, out int half)
    {
        Lines(f); double best = 0; half = 0; int mid = w / 2;
        for (int h = R(14 * k); h < mid * 0.95; h++)
        {
            double s = Math.Min(Near1(mid - h), Near1(mid + h));
            if (s > best) { best = s; half = h; }
        }
        return best;
    }
    double Near1(int x) { return Math.Max(line[x], Math.Max(line[x - 1], line[x + 1])); }

    // Averages: "col" is the color of each column across the bar's height, "blur" each pixel smoothed over the line's width.
    void Prepare(Frame f)
    {
        w = f.W; k = w / (double)BaseW;
        int y0 = R((74 - Bob) * k), y1 = R((136 + Bob) * k), half = Math.Max(1, R(2 * k)), b0 = R(92 * k), b1 = R(122 * k);
        blur = new float[y1 - y0, w * 3]; col = new float[w, 3];
        for (int y = y0; y < y1; y++)
            for (int c = 0; c < 3; c++)
            {
                int shift = 16 - 8 * c; float run = 0; int row = y * w;
                for (int x = -half; x < w; x++)
                {
                    if (x + half < w) run += (f.Px[row + x + half] >> shift) & 255;
                    if (x - half - 1 >= 0) run -= (f.Px[row + x - half - 1] >> shift) & 255;
                    if (x >= 0)
                    {
                        blur[y - y0, x * 3 + c] = run / (2 * half + 1);
                        if (y >= b0 && y < b1) col[x, c] += ((f.Px[row + x] >> shift) & 255) / (float)(b1 - b0);
                    }
                }
            }
    }

    const int Bob = 14; // some rods' fish markers bob up and down by up to this much
    int shift; // where the marker was last found, in rows above or below where it was learned

    int Rows { get { return R(62 * k); } }
    float At(int x, int row, int c) { return blur[row + R(Bob * k), x * 3 + c]; }

    double LookCost(int x, int up)
    {
        double sum = 0; int rows = Rows, y0 = R(Bob * k) + up;
        for (int y = 0; y < rows; y++)
            for (int c = 0; c < 3; c++) sum += Math.Abs(blur[y + y0, x * 3 + c] - look[y * 3 + c]);
        return sum / (rows * 3);
    }

    // How strongly x looks like the left (side=1) or right (side=-1) end of the bar: inside minus outside.
    bool Edge(int x, int side, double[] d)
    {
        int g = Math.Max(1, R(2 * k)), n = Math.Max(1, R(3 * k));
        // Where the empty track is known, take it away first so scenery behind it cannot look like an edge.
        bool clean = known != null;
        for (int i = -g - n + 1; i < g + n && clean; i++) if (x + i >= 0 && x + i < w && !known[x + i]) clean = false;
        edgeClean = clean;
        for (int c = 0; c < 3; c++)
        {
            double inn = 0, outt = 0; int ni = 0, no = 0;
            for (int i = 0; i < n; i++)
            {
                int xi = x + side * (g + i), xo = x - side * (g + i);
                if (xi >= 0 && xi < w) { inn += col[xi, c] - (clean ? empty[xi, c] : 0); ni++; }
                if (xo >= 0 && xo < w) { outt += col[xo, c] - (clean ? empty[xo, c] : 0); no++; }
            }
            if (ni == 0) return false;
            d[c] = no == 0 ? double.NaN : inn / ni - outt / no;
        }
        return true;
    }

    void RememberEmpty(double fishAt, double barL, double barR, float rate)
    {
        if (Art) return;
        if (known == null) { known = new bool[w]; empty = new float[w, 3]; }
        for (int x = 0; x < w; x++)
        {
            if (Math.Abs(x - fishAt * w) < 12 * k || x > barL * w - 6 * k && x < barR * w + 6 * k) continue;
            for (int c = 0; c < 3; c++) empty[x, c] = known[x] ? empty[x, c] + rate * (col[x, c] - empty[x, c]) : col[x, c];
            known[x] = true;
        }
    }

    double[,] edgeL, edgeR; double[] sizeL, sizeR; bool[] cleanL, cleanR;

    // Works out every column's edge once per frame. Edges under the fish marker (hideFrom..hideTo) cannot be judged.
    void Edges(int hideFrom, int hideTo)
    {
        edgeL = new double[w, 3]; edgeR = new double[w, 3]; sizeL = new double[w]; sizeR = new double[w]; cleanL = new bool[w]; cleanR = new bool[w];
        double[] d = new double[3];
        for (int x = 0; x < w; x++)
        {
            bool ok = Edge(x, 1, d); cleanL[x] = edgeClean; Keep(edgeL, sizeL, x, d, ok, x >= hideFrom && x <= hideTo);
            ok = Edge(x, -1, d); cleanR[x] = edgeClean; Keep(edgeR, sizeR, x, d, ok, x >= hideFrom && x <= hideTo);
            if (!lined) continue;
            if (sizeL[x] > 0) sizeL[x] = Near1(x);
            if (sizeR[x] > 0) sizeR[x] = Near1(x);
        }
    }

    const double Wall = -1, Hidden = -2;
    static void Keep(double[,] to, double[] size, int x, double[] d, bool ok, bool hidden)
    {
        size[x] = !ok ? 0 : double.IsNaN(d[0]) ? Wall : hidden ? Hidden : Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
        for (int c = 0; c < 3; c++) to[x, c] = d[c];
    }

    // Both ends must step in the same direction (both brighter, both redder...), as one overlay does.
    double PairScore(int left, int right)
    {
        double la = sizeL[left], lb = sizeR[right];
        if (la < 0 && lb < 0) return 0;
        if (la < 0) return lb * (la == Wall ? 0.8 : 0.5);
        if (lb < 0) return la * (lb == Wall ? 0.8 : 0.5);
        if (la < 0.5 || lb < 0.5) return 0;
        if (lined) return Math.Min(la, lb);
        double cos = (edgeL[left, 0] * edgeR[right, 0] + edgeL[left, 1] * edgeR[right, 1] + edgeL[left, 2] * edgeR[right, 2]) / (la * lb);
        // A see-through bar can darken bright scenery at one end and lighten dark scenery at the other.
        if (cleanL[left] && cleanR[right]) cos = Math.Max(cos, 0.5);
        return cos <= 0.3 ? 0 : Math.Min(la, lb) * cos;
    }
    // How clearly a box sits centered on the track, and half its width in pixels.
    public double CenterBox(Frame f, out int half)
    {
        Prepare(f); Edges(-1, -1);
        double best = 0; half = 0; int mid = w / 2;
        for (int h = R(14 * k); h < mid * 0.95; h++) // the last bit is the frame around the track
        {
            double s = PairScore(mid - h, mid + h);
            if (s > best) { best = s; half = h; }
        }
        return best;
    }

    int steady, lastHalf;

    // Some rods replace the whole panel with their own art and show no text. Their reels still open with a box sitting
    // still in the middle of the track and a barely started progress bar. True once that has held for a few frames.
    public bool Opening(Frame f)
    {
        int half, half2; double s = CenterBox(f, out half), s2 = LineBox(f, out half2), p = -1; bool sharp = s2 > 8;
        if (sharp) half = half2;
        if (sharp || s > 45) p = Progress(f, false);
        bool good = (sharp || s > 45) && p > 0.02 && p < 0.35;
        steady = (good || s2 > 12) && Math.Abs(half - lastHalf) <= 3 * k ? steady + (good ? 2 : 1) : 0; // no readable progress bar: wait twice as long
        lastHalf = half;
        return steady >= 10;
    }

    int votes, weak; double fullWidth;

    int BestAt(int bw, double pred, double spread, out double top)
    {
        top = 0; int left = -1;
        for (int x = 0; x + bw <= w; x++)
        {
            double off = (x + bw / 2.0 - pred * w) / spread;
            double score = PairScore(x, x + bw - 1) * (0.05 + Math.Exp(-off * off / 2));
            if (score > top && Filled(x, x + bw - 1)) { top = score; left = x; }
        }
        return left;
    }

    // With only one end to go by, the empty stretch beside the bar would fit as well as the bar itself. Where the
    // empty track is known, the inside of that end has to differ from it more than the outside does.
    bool Filled(int left, int right)
    {
        if (known == null || sizeL[left] > 0 && sizeR[right] > 0) return true;
        int x = sizeR[right] > 0 ? right : left, side = sizeR[right] > 0 ? -1 : 1; double inside = 0, outside = 0;
        for (int i = R(4 * k); i <= R(9 * k); i++)
        {
            int a = x + side * i, b = x - side * i;
            if (a < 0 || b < 0 || a >= w || b >= w || !known[a] || !known[b]) return true;
            for (int c = 0; c < 3; c++) { inside += Math.Abs(col[a, c] - empty[a, c]); outside += Math.Abs(col[b, c] - empty[b, c]); }
        }
        return inside > outside;
    }

    // Call for the first frames of a reel, while everything still sits in the middle.
    public bool Learn(Frame f)
    {
        int bestHalf, half2; lined = false; double best = CenterBox(f, out bestHalf);
        if (Art && LineBox(f, out half2) > 8)
        {
            votes += Math.Abs(half2 - bestHalf) > 4 * k ? 1 : -1; lined = votes > 0;
            bestHalf = half2; best = 100;
        }
        if (Patterned) { if (LineBox(f, out half2) < 8) return false; bestHalf = half2; best = 100; LearnPattern(f, half2); }
        int mid = w / 2, rows = Rows;
        if (best < 6) return false;
        if (look == null) look = new float[rows * 3];
        for (int y = 0; y < rows; y++)
            for (int c = 0; c < 3; c++) look[y * 3 + c] = (look[y * 3 + c] * Learned + At(mid, y, c)) / (Learned + 1);
        // How far the fish marker reaches to each side: until the bar looks the way it does halfway to its end.
        int reachOut = R(4 * k);
        for (int e = reachOut; e < Math.Min(bestHalf / 2, R(26 * k)); e++)
            for (int side = -1; side <= 1; side += 2)
            {
                double gap = 0; for (int c = 0; c < 3; c++) gap += Math.Abs(col[mid + side * e, c] - col[mid + side * bestHalf / 2, c]);
                if (gap > 60) reachOut = e;
            }
        marker = Learned == 0 ? reachOut : Math.Min(marker, reachOut);
        widths.Add(2.0 * bestHalf / w); widths.Sort(); Width = fullWidth = widths[widths.Count / 2];
        if (Learned >= 2) RememberEmpty(0.5, 0.5 - Width / 2, 0.5 + Width / 2, 0.3f);
        Learned++; lastFish = 0.5; lastBar = 0.5; vFish = vBar = 0; lostBar = lostFish = 0;
        return true;
    }

    // guessBar is where the caller expects the bar's middle to be, or less than 0 for no idea.
    public Seen Track(Frame f, double guessBar)
    {
        Prepare(f); if (lined) Lines(f);
        Seen s = new Seen(); int bw = R(Width * w);

        double best = 1e9; int at = -1, bestShift = 0, near = R((lastFish + vFish) * w); double reach = (0.05 + 0.05 * lostFish) * w;
        int step1 = Math.Max(1, R(3 * k)), room1 = Art ? (R(Bob * k) - 1) / step1 * step1 : 0;
        for (int up = -room1; up <= room1; up += step1)
        {
            if (Art && lostFish == 0 && Math.Abs(up - shift) > 2 * step1) continue;
            for (int x = R(3 * k); x < w - R(3 * k); x++)
            {
                double away = 4.0 * Math.Max(0, Math.Abs(x - near) - 6 * k) / reach;
                if (away >= best) continue;
                double cost = LookCost(x, up) + away;
                if (cost < best) { best = cost; at = x; bestShift = up; }
            }
        }
        FishCost = at < 0 ? 999 : LookCost(at, bestShift);
        // It must also fit clearly better than the rest of the track does: something can cover the marker for a moment.
        List<double> others = new List<double>();
        for (int x = R(3 * k); x < w - R(3 * k) && at >= 0; x += Math.Max(1, R(9 * k))) if (Math.Abs(x - at) > marker + 6 * k) others.Add(LookCost(x, bestShift));
        others.Sort(); FishRest = others.Count > 0 ? others[others.Count / 4] : 999;
        if (FishCost < (Art ? 32 : 26) && FishCost < 0.7 * FishRest)
        {
            s.Fish = true; shift = bestShift; s.FishX = (Refine(at) + 0.5) / w;
            vFish = lostFish > 0 ? 0 : s.FishX - lastFish; lastFish = s.FishX; lostFish = 0;
            if (FishCost < 14 && FishCost < 0.4 * FishRest) // follow slow color changes
                for (int y = 0; y < Rows; y++)
                    for (int c = 0; c < 3; c++) look[y * 3 + c] += 0.03f * (At(at, y + shift, c) - look[y * 3 + c]);
        }
        else lostFish++;

        int under = lostFish > 0 ? -9999 : R(s.FishX * w), hide = marker + R(4 * k);
        Edges(under - hide, under + hide);
        double pred = guessBar >= 0 ? guessBar : lastBar + vBar, spread = (0.03 + 0.02 * lostBar) * w, top = 0; int left = -1;
        if (Patterned && pattern != null)
        {
            left = FindPattern(f, pred, spread, under); BarScore = 100 - PatternCost;
            if (left >= 0) { s.Bar = true; s.BarL = left / (double)w; s.BarR = (left + patternWide) / (double)w; double c = s.BarMid; vBar = lostBar > 0 ? 0 : Math.Max(-0.05, Math.Min(0.05, c - lastBar)); lastBar = c; lostBar = 0; }
            else { lostBar++; lastBar = Math.Max(Width / 2, Math.Min(1 - Width / 2, pred)); }
            return s;
        }
        left = BestAt(bw, pred, spread, out top);
        if (!Art && Math.Abs(Width - fullWidth) > 0.006) // back to its usual size as soon as that fits again
        {
            double top0; int bw0 = R(fullWidth * w), left0 = BestAt(bw0, pred, spread, out top0);
            if (left0 >= 0 && top0 > 6 && top0 > 0.6 * top) { top = top0; left = left0; bw = bw0; Width = fullWidth; weak = 0; }
        }
        // A few rods resize the bar while reeling. Switch width only when another one fits far better than the current one,
        // and only by ends that can both be seen.
        double trust = left < 0 ? 0 : sizeL[left] == Wall || sizeR[left + bw - 1] == Wall ? 0.3 : sizeL[left] == Hidden || sizeR[left + bw - 1] == Hidden ? 0.5 : 1; // one end only guessed
        double other = Math.Max(top * 2.2 * trust, 8); int newLeft = -1, newWide = 0, room = R(0.06 * w), at0 = R(pred * w), side = R(0.05 * w);
        weak = top < 6 ? weak + 1 : 0; bool resize = (Art || weak > 3) && !lined;
        for (int wide = R(0.05 * w); resize && wide <= Math.Min(R(0.7 * w), w - 4); wide++)
        {
            if (Math.Abs(wide - bw) < 4 * k) continue;
            double near2 = Math.Abs(wide - bw) <= room ? 1 : 0.7;
            for (int x = Math.Max(0, at0 - wide / 2 - side); x <= Math.Min(w - wide, at0 - wide / 2 + side); x++)
            {
                if (sizeL[x] < 0 || sizeR[x + wide - 1] < 0 || Math.Max(sizeL[x], sizeR[x + wide - 1]) < other) continue;
                double off = (x + wide / 2.0 - pred * w) / spread, score = PairScore(x, x + wide - 1) * Math.Exp(-off * off / 2) * near2;
                if (score > other) { other = score; newLeft = x; newWide = wide; }
            }
        }
        if (newLeft >= 0)
        {
            // An ornament in the middle of the bar can pass for one of its ends: a longer box sharing an end is the real bar.
            double need = 0.6 * PairScore(newLeft, newLeft + newWide - 1); int right = newLeft + newWide - 1, l0 = newLeft, w0 = newWide;
            for (int wide = w0 + R(8 * k); wide <= Math.Min(R(0.5 * w), w0 * 2 + R(16 * k)); wide++)
            {
                double a = l0 + wide <= w && sizeR[l0 + wide - 1] > 0 ? PairScore(l0, l0 + wide - 1) : 0, b = right - wide + 1 >= 0 && sizeL[right - wide + 1] > 0 ? PairScore(right - wide + 1, right) : 0;
                if (Math.Max(a, b) > need) { need = Math.Max(a, b); newLeft = a >= b ? l0 : right - wide + 1; newWide = wide; }
            }
        }
        if (newLeft >= 0) { left = newLeft; bw = newWide; top = other; Width = bw / (double)w; }
        BarScore = top;
        if (left >= 0 && top > 1.5)
        {
            s.Bar = true; s.BarL = left / (double)w; s.BarR = s.BarL + Width;
            double mid = s.BarMid; vBar = lostBar > 0 ? 0 : Math.Max(-0.05, Math.Min(0.05, mid - lastBar)); lastBar = mid; lostBar = 0;
            if (s.Fish && top > 5 && (Width == fullWidth || sizeL[left] > 0 && sizeR[left + bw - 1] > 0)) RememberEmpty(s.FishX, s.BarL, s.BarR, 0.05f);
        }
        else { lostBar++; lastBar = Math.Max(Width / 2, Math.Min(1 - Width / 2, pred)); }
        return s;
    }

    // How full the catch progress bar under the track is, or -1 when it cannot be told. Rods color it differently and
    // place it a few pixels apart, so this looks for the rows that split most cleanly into a left and a right color.
    // With "ramp" each part may also fade from one color to another, which some rods do.
    public static double Progress(Frame f, bool ramp)
    {
        double k = f.W / (double)BaseW, best = ramp ? 0.75 : 0.6, fill = -1; int x0 = R(181 * k), n = R(597 * k) - x0, edge = Math.Max(3, n / 100), near = R(7 * k);
        double[,] v1 = new double[n + 1, 3], vx = new double[n + 1, 3], v2 = new double[n + 1, 3]; // running sums of value, value * x, value squared
        for (int y = R(151 * k); y + 2 < f.H; y++)
        {
            double all = 0;
            for (int x = 0; x < n; x++)
                for (int c = 0; c < 3; c++)
                {
                    double v = 0; for (int r = 0; r < 3; r++) v += ((f.Px[(y + r) * f.W + x0 + x] >> (16 - 8 * c)) & 255) / 3.0;
                    v1[x + 1, c] = v1[x, c] + v; vx[x + 1, c] = vx[x, c] + v * x; v2[x + 1, c] = v2[x, c] + v * v;
                }
            for (int c = 0; c < 3; c++) all += Rest(v1, vx, v2, 0, n, c, false); // total variation along the row
            if (all < 1) continue;
            for (int s = edge; s <= n - edge; s++)
            {
                double gap = 0, left = 0; int a = Math.Max(0, s - near), b = Math.Min(n, s + near);
                for (int c = 0; c < 3; c++)
                    gap += ramp ? Math.Abs((v1[s, c] - v1[a, c]) / (s - a) - (v1[b, c] - v1[s, c]) / (b - s)) : Math.Abs(v1[s, c] / s - (v1[n, c] - v1[s, c]) / (n - s));
                if (gap < 70) continue;
                for (int c = 0; c < 3; c++) left += Rest(v1, vx, v2, 0, s, c, ramp) + Rest(v1, vx, v2, s, n, c, ramp);
                if (1 - left / all > best) { best = 1 - left / all; fill = s / (double)n; }
            }
        }
        return fill;
    }

    // How much columns a..b vary around their average, or around a straight ramp.
    static double Rest(double[,] v1, double[,] vx, double[,] v2, int a, int b, int c, bool ramp)
    {
        double n = b - a, s = v1[b, c] - v1[a, c], q = v2[b, c] - v2[a, c] - s * s / n;
        if (!ramp || n < 4) return Math.Max(0, q);
        double mid = (a + b - 1) / 2.0, cov = vx[b, c] - vx[a, c] - mid * s, spread = n * (n * n - 1) / 12;
        return Math.Max(0, q - cov * cov / spread);
    }
    public static void DrawHint(Bitmap b)
    {
        for (int y = 0; y < Hint.Length; y++)
            for (int x = 0; x < Hint[0].Length; x++) if (Hint[y][x] == '#') b.SetPixel(HintX + x, HintY + y, Color.White);
    }

    double Refine(int x)
    {
        double a = LookCost(x - 1, shift), b = LookCost(x, shift), c = LookCost(x + 1, shift), d = a - 2 * b + c;
        return d > 0.01 ? x + Math.Max(-0.5, Math.Min(0.5, (a - c) / (2 * d))) : x;
    }
}

// Decides whether to hold. The bar speeds up right while held and left while released, and a click takes a
// moment to show. Each frame this works out where the bar will be once the clicks already sent have landed,
// where the fish's current dart is going to end, and then tries out many hold/release plans to find the one
// that keeps the fish inside the bar, and near its middle, for the longest.
// Rods differ in how fast the bar speeds up and how fish move, so it learns both while reeling.
class ReelBrain
{
    static readonly double[] Accels = { 0.7, 0.85, 1.0, 1.2, 1.4, 1.65, 2.0, 2.5 };
    static readonly double[] Slows = { 0.0, 1.0, 2.0, 3.0, 4.5, 6.0, 8.0 }; // how quickly a dart dies down, per second
    static readonly double[] First = { 0.017, 0.05, 0.1, 0.15, 0.2, 0.27, 0.35, 0.45, 0.6, 0.8 };
    static readonly double[] Second = { 0.05, 0.1, 0.16, 0.23, 0.32, 0.45, 0.8 };
    const double Center = 0.5, Horizon = 0.7, Fade = 0.45; // how much the exact middle matters; how far ahead to plan

    readonly List<double[]> sent = new List<double[]>(); // time, +1 hold or -1 release
    readonly Queue<double[]> guesses = new Queue<double[]>(); // time, then where each slowing rate said the fish would be
    readonly double[] bars = new double[Accels.Length], speeds = new double[Accels.Length], barMiss = new double[Accels.Length], slowMiss = new double[Slows.Length];
    double lastT = -1, fish, vFish, prevFish, half = 0.15, startMid; bool moving;

    // What was learned, so the next reel with the same rod starts out knowing it.
    public ReelBrain(ReelBrain before)
    {
        if (before == null) { barMiss[3] = -1e-6; slowMiss[2] = -1e-6; return; }
        for (int i = 0; i < barMiss.Length; i++) barMiss[i] = before.barMiss[i] * 0.5;
        for (int i = 0; i < slowMiss.Length; i++) slowMiss[i] = before.slowMiss[i] * 0.5;
    }
    public ReelBrain() : this(null) { }

    static int Least(double[] v) { int b = 0; for (int i = 1; i < v.Length; i++) if (v[i] < v[b]) b = i; return b; }
    public double Accel { get { return Accels[Least(barMiss)]; } }
    public double Slow { get { return Slows[Least(slowMiss)]; } }

    double Input(double t)
    {
        for (int i = sent.Count - 1; i >= 0; i--) if (sent[i][0] <= t) return sent[i][1];
        return 0;
    }

    void Move(double from, double to, double delay, double accel, ref double x, ref double v)
    {
        const double h = 0.004;
        for (double t = from; t < to; t += h)
        {
            double dt = Math.Min(h, to - t), a = Input(t - delay) * accel;
            x += v * dt + a * dt * dt / 2; v += a * dt;
        }
    }

    // Where the bar should be at time t going by the clicks sent so far, or -1 before the reel gets moving.
    public double Expect(double t, int delayMs)
    {
        if (!moving) return lastT < 0 ? -1 : startMid;
        int m = Least(barMiss); double x = bars[m], v = speeds[m];
        Move(lastT, t, delayMs / 1000.0, Accels[m], ref x, ref v);
        return Math.Max(half, Math.Min(1 - half, x));
    }

    // Where a fish now at x moving at v will be after t seconds, if its dart dies down at this rate.
    static double Drift(double x, double v, double slow, double t)
    {
        double p = slow < 0.01 ? x + v * t : x + v * (1 - Math.Exp(-slow * t)) / slow;
        return Math.Max(0, Math.Min(1, p));
    }

    bool pressed; double edgeAt = -9; // the button itself, for rods where the clicks matter too

    // flip: holding moves the bar left. wish: what the rod's mini game asks for.
    public bool Hold(Seen s, double seenAt, double now, int delayMs, Wish wish = null, bool flip = false)
    {
        double delay = delayMs / 1000.0, mid = s.BarMid;
        if (s.Bar) half = (s.BarR - s.BarL) / 2;
        if (lastT < 0)
        {
            if (!s.Bar) return false;
            for (int i = 0; i < bars.Length; i++) bars[i] = mid;
            fish = prevFish = s.FishX; startMid = mid;
        }
        else
        {
            double dt = Math.Max(0.004, seenAt - lastT);
            if (s.Bar && Math.Abs(mid - startMid) > 0.006) moving = true;
            for (int i = 0; i < bars.Length; i++)
            {
                if (!moving) { bars[i] = startMid; speeds[i] = 0; continue; } // the bar is frozen as a reel opens
                Move(lastT, seenAt, delay, Accels[i], ref bars[i], ref speeds[i]);
                double miss = s.Bar ? mid - bars[i] : 0;
                bool wall = bars[i] - half < 0.01 || bars[i] + half > 0.99 || s.Bar && (mid - half < 0.01 || mid + half > 0.99);
                if (s.Bar && !wall) barMiss[i] = barMiss[i] * 0.995 + Math.Min(miss * miss, 1e-4);
                bars[i] += 0.6 * miss; speeds[i] += 0.18 * miss / dt;
                if (bars[i] - half < 0.008 && speeds[i] < 0 || bars[i] + half > 0.992 && speeds[i] > 0) speeds[i] = 0;
            }

            if (s.Fish)
            {
                double slowNow = Slow, next = Drift(fish, vFish, slowNow, dt), miss = s.FishX - next;
                vFish *= Math.Exp(-slowNow * dt);
                fish = next + 0.7 * miss;
                // A fish that darts changes speed at once, so trust the newest movement straight away.
                if (Math.Abs(miss) > 0.0025) vFish += 0.7 * ((s.FishX - prevFish) / dt - vFish);
                else vFish += 0.2 * miss / dt;
                prevFish = s.FishX;

                while (guesses.Count > 0 && seenAt - guesses.Peek()[0] > 0.2)
                {
                    double[] g = guesses.Dequeue();
                    for (int i = 0; i < Slows.Length; i++) slowMiss[i] = slowMiss[i] * 0.998 + Math.Min(Math.Abs(g[i + 1] - s.FishX), 0.03);
                }
                if (Math.Abs(vFish) > 0.08)
                {
                    double[] g = new double[Slows.Length + 1]; g[0] = seenAt;
                    for (int i = 0; i < Slows.Length; i++) g[i + 1] = Drift(fish, vFish, Slows[i], 0.2);
                    guesses.Enqueue(g);
                }
            }
        }
        lastT = seenAt;

        int m = Least(barMiss); double accel = Accels[m], slow = Slow, land = now + delay, x = bars[m], v = speeds[m];
        if (moving) Move(seenAt, land, delay, accel, ref x, ref v);
        bool hold; PressAt = -1;
        if (wish != null && wish.Beats != null) hold = PlanBeats(x, v, accel, slow, land, seenAt, now, delay, wish, flip);
        else if (wish != null && wish.Limited) hold = PlanClicks(x, v, accel, slow, land, seenAt, now, wish, flip);
        else hold = Plan(x, v, accel, slow, land - seenAt, wish, land) != flip;
        sent.Add(new double[] { now, hold != flip ? 1 : -1 });
        if (sent.Count > 60) sent.RemoveAt(0);
        if (hold != pressed) { pressed = hold; edgeAt = now; if (hold) pressedAt = now; }
        return hold;
    }

    public double PressAt = -1; double pressedAt = -9; // the exact moment for the next press, when a mini game has a beat
    public void Pressed(double now, bool flip) { sent.Add(new double[] { now, flip ? -1 : 1 }); pressed = true; edgeAt = pressedAt = now; PressAt = -1; }

    static readonly double[] Holds = { 0.034, 0.07, 0.11, 0.15, 0.19, 0.23, 0.27, 0.31, 0.36, 0.45, 0.6 };
    const double Apart = 0.045, Loop = 0.048; // the button has to be up this long before the next beat; about how long one look at the screen takes

    // For rods with a beat: every beat gets its press, so all that is left to choose is when to let go in between.
    bool PlanBeats(double x, double v, double accel, double slow, double land, double seenAt, double now, double delay, Wish wish, bool flip)
    {
        const double step = 0.0125; int steps = (int)(1.0 / step); double[] path = new double[steps], weight = new double[steps];
        for (int i = 0; i < steps; i++) { path[i] = Drift(fish, vFish, slow, land - seenAt + (i + 1) * step); weight[i] = Math.Exp(-(i + 1) * step / 0.6); }
        List<double> beats = new List<double>(); foreach (double b in wish.Beats) if (b - delay - pressedAt > 0.15) beats.Add(Math.Max(0, b - land)); // the one just played may still be listed
        if (beats.Count == 0) return false; while (beats.Count < 4) beats.Add(beats[beats.Count - 1] + 0.375);
        double[][] offs = new double[3][]; int first = pressed ? 0 : 1; // offs[0]: when to end the present press; offs[i]: how long to hold beat i
        List<double> now0 = new List<double>();
        if (pressed) { double least = Math.Max(0, 0.034 - (now - edgeAt)); for (double o = least; o < beats[0] - Apart - Loop; o += 0.036) now0.Add(o); if (now0.Count == 0) now0.Add(0); } else now0.Add(0);
        double best = double.MaxValue; double chosen = 0;
        foreach (double o0 in now0) foreach (double h1 in Holds)
            {
                if (h1 > beats[1] - beats[0] - Apart && h1 > 0.04) break;
                foreach (double h2 in Holds)
                {
                    if (h2 > beats[2] - beats[1] - Apart && h2 > 0.04) break;
                    double p = x, u = v, cost = 0;
                    for (int i = 0; i < steps && cost < best; i++)
                    {
                        double t = i * step + step / 2; bool on = pressed && t < o0 || t >= beats[0] && t < beats[0] + h1 || t >= beats[1] && t < beats[1] + h2 || t >= beats[2] && t < beats[2] + 0.17;
                        double a = (on != flip ? 1 : -1) * accel; p += u * step + a * step * step / 2; u += a * step;
                        if (p < half) { p = half; if (u < 0) u = 0; } else if (p > 1 - half) { p = 1 - half; if (u > 0) u = 0; }
                        double goal = Math.Max(half, Math.Min(1 - half, path[i])), off = Math.Abs(goal - p), q = off / half;
                        cost += weight[i] * (Center * off * 10 + (q < 0.85 ? 0 : q < 1.15 ? (q - 0.85) / 0.3 : 1) * 2);
                    }
                    if (cost < best) { best = cost; chosen = o0; }
                }
            }
        if (pressed && chosen > 0.012) return true;
        if (pressed) PressAt = -1; else PressAt = now + beats[0];
        return false;
    }

    // Cost of being at p at time t when something has to be caught or dodged around then.
    double Wanted(Wish wish, double t, double step, double p)
    {
        double cost = 0;
        foreach (double[] g in wish.Targets)
        {
            double off = Math.Abs(g[1] - p);
            if (g[3] > 0) { double reach = half * 0.8 + g[2]; if (g[0] >= t - step && g[0] < t && off > reach) cost += g[3] * Math.Min(1, 0.5 + (off - reach) * 4); }
            else if (Math.Abs(g[0] - t) < 0.035) { double deep = half + g[2] + 0.015 - off; if (deep > 0) cost -= g[3] * step / 0.07 * Math.Min(1, deep / 0.045); } // barely touching is still worth a try
        }
        return cost;
    }

    static readonly double[] Edges = { 0, 0.03, 0.06, 0.1, 0.15, 0.2, 0.27, 0.35, 0.45, 0.6, 0.8 };

    // For rods that judge every click: tries out sequences of up to three presses and releases, using only the moments
    // the mini game allows, and counts what each well-placed click is worth.
    bool PlanClicks(double x, double v, double accel, double slow, double land, double seenAt, double now, Wish wish, bool flip)
    {
        const double step = 0.0125; double fade = wish.Press != null ? 0.7 : Fade; int steps = (int)((wish.Press != null ? 1.1 : 0.8) / step);
        double[] path = new double[steps], weight = new double[steps];
        for (int i = 0; i < steps; i++) { path[i] = Drift(fish, vFish, slow, land - seenAt + (i + 1) * step); weight[i] = Math.Exp(-(i + 1) * step / fade); }
        List<double> press = new List<double>();
        if (wish.Press == null) press.AddRange(Edges);
        else foreach (double[] w in wish.Press)
            {
                double a = w[0] - land, b = w[1] - land, c = w[2] - land; if (c <= 0) continue;
                if (a <= 0) { press.Add(0); if (b > 0.01) press.Add(b); if (c > 0.03) press.Add(c * 0.6); }
                else { press.Add(a + 0.004); press.Add(b); press.Add((b + c) / 2); }
            }
        double first = Math.Max(0, wish.MinGap - (now - edgeAt)), best = double.MaxValue; bool act = false; const double never = 99; double[] at = new double[3];
        List<double> one = new List<double>(), two = new List<double>(); // times for odd and even edges
        one.AddRange(pressed ? (IEnumerable<double>)Edges : press); two.AddRange(pressed ? press : (IEnumerable<double>)Edges); one.Add(never); two.Add(never);
        bool pressesOnly = wish.Press != null;
        foreach (double e1 in one)
        {
            at[0] = e1; if (e1 < first - 0.004) { if (pressesOnly && !pressed) continue; at[0] = first; }
            foreach (double e2 in two)
            {
                // Releases are timed from the press before them; presses in a limited game have fixed moments.
                at[1] = at[0] == never || e2 == never ? never : pressesOnly && pressed ? e2 : at[0] + Math.Max(e2, wish.MinGap);
                if (at[1] < at[0] + wish.MinGap - 0.001 && at[0] != never) continue; if (at[0] == never && e2 != never) continue;
                foreach (double e3 in one)
                {
                    at[2] = at[1] == never || e3 == never ? never : pressesOnly && !pressed ? e3 : at[1] + Math.Max(e3, wish.MinGap);
                    if (at[1] == never && e3 != never) continue; if (at[1] != never && at[2] < at[1] + wish.MinGap - 0.001) continue;
                    double p = x, u = v, cost = 0; int next = 0; bool on = pressed;
                    for (int j = 0; j < 3; j++) if (at[j] < steps * step && (!pressesOnly || (j & 1) == 0 != pressed)) cost -= wish.Reward * Math.Exp(-at[j] / fade);
                    for (int i = 0; i < steps && cost < best; i++)
                    {
                        double t = i * step;
                        while (next < 3 && at[next] <= t + step / 2)
                        {
                            on = !on; if (Math.Abs(p - path[i]) > half * 0.95 && (!pressesOnly || on)) cost += wish.Reward * Math.Exp(-at[next] / fade) * (pressesOnly ? 0.3 : 1); next++;
                        }
                        double a = (on != flip ? 1 : -1) * accel; p += u * step + a * step * step / 2; u += a * step;
                        if (p < half) { p = half; if (u < 0) u = 0; } else if (p > 1 - half) { p = 1 - half; if (u > 0) u = 0; }
                        double goal = Math.Max(half, Math.Min(1 - half, path[i])), off = Math.Abs(goal - p), q = off / half;
                        cost += weight[i] * (Center * off * 10 + (q < 0.85 ? 0 : q < 1.15 ? (q - 0.85) / 0.3 : 1) * 2);
                    }
                    if (cost < best) { best = cost; act = at[0] <= 0.005; }
                }
            }
        }
        return act ? !pressed : pressed;
    }

    bool Plan(double x, double v, double accel, double slow, double ahead, Wish wish, double land)
    {
        const double step = 0.0125; double far = Horizon;
        if (wish != null && wish.Targets.Count == 0) wish = null;
        if (wish != null) foreach (double[] g in wish.Targets) far = Math.Max(far, Math.Min(1.3, g[0] - land + 0.1));
        int steps = (int)(far / step);
        double[] path = new double[steps], weight = new double[steps];
        for (int i = 0; i < steps; i++) { path[i] = Drift(fish, vFish, slow, ahead + (i + 1) * step); weight[i] = Math.Exp(-(i + 1) * step / Fade); }
        double best = double.MaxValue; bool hold = false;
        for (int sign = -1; sign <= 1; sign += 2)
            foreach (double t1 in First)
                foreach (double t2 in Second)
                {
                    double p = x, u = v, cost = 0;
                    for (int i = 0; i < steps && cost < best; i++)
                    {
                        double t = i * step, a = (t < t1 || t >= t1 + t2 ? sign : -sign) * accel;
                        p += u * step + a * step * step / 2; u += a * step;
                        if (p < half) { p = half; if (u < 0) u = 0; } else if (p > 1 - half) { p = 1 - half; if (u > 0) u = 0; }
                        double goal = Math.Max(half, Math.Min(1 - half, path[i])), off = Math.Abs(goal - p), q = off / half;
                        cost += weight[i] * (Center * off * 10 + (q < 0.85 ? 0 : q < 1.15 ? (q - 0.85) / 0.3 : 1));
                        if (wish != null) cost += Wanted(wish, land + t + step, step, p);
                    }
                    if (cost < best) { best = cost; hold = sign > 0; }
                }
        return hold;
    }
}

class Worker
{
    public Config Cfg;
    public volatile string Status = "Stopped";
    public volatile bool Running;
    public int Reels, Shakes, Caught, Lost;
    public double BusySeconds, Fill, LastWidth;
    public Seen Last;
    public bool WatchOnly;
    public volatile string Rod = ""; // the hotbar text for the rod in use, and which mini game goes with it
    string special = ""; public string Special { get { return special; } } int slotsSeen; volatile bool reeling; public MiniGame Game; public int GameHits;
    public List<double[]> Trace; // testing only: time, fish, bar left, bar right, holding
    bool down;
    Thread thread;
    readonly Stopwatch clock = Stopwatch.StartNew();

    public void Start(bool watchOnly)
    {
        if (Running || (thread != null && thread.IsAlive)) return;
        WatchOnly = watchOnly; Running = true; meterWorks = false;
        thread = new Thread(Run); thread.IsBackground = true; thread.Start();
    }

    public void Stop()
    {
        Running = false;
        if (thread != null) thread.Join(1500);
        Mouse(false);
    }

    double Now { get { return clock.Elapsed.TotalSeconds; } }

    public static bool GameRect(IntPtr h, out Rectangle r)
    {
        Native.RECT c; Native.POINT p = new Native.POINT(); r = Rectangle.Empty;
        if (h == IntPtr.Zero || !Native.GetClientRect(h, out c) || !Native.ClientToScreen(h, ref p)) return false;
        r = new Rectangle(p.X, p.Y, c.R, c.B);
        return r.Width > 300 && r.Height > 200;
    }

    static bool Focused(out Rectangle r)
    {
        IntPtr h = Native.GetForegroundWindow();
        StringBuilder s = new StringBuilder(64);
        Native.GetWindowText(h, s, 64);
        r = Rectangle.Empty;
        return s.ToString() == "Roblox" && GameRect(h, out r);
    }

    void Mouse(bool press)
    {
        Rectangle r;
        if (press == down || (press && !Focused(out r))) return;
        down = press;
        Native.mouse_event(press ? 2u : 4u, 0, 0, 0, UIntPtr.Zero);
    }

    static void MoveTo(int x, int y)
    {
        Native.SetCursorPos(x, y);
        Native.mouse_event(1, 1, 0, 0, UIntPtr.Zero); // a real 1px move, so the game notices the cursor
    }

    void Key(byte vk)
    {
        Rectangle r;
        if (!Focused(out r)) return;
        byte scan = (byte)Native.MapVirtualKey(vk, 0);
        Native.keybd_event(vk, scan, 0, UIntPtr.Zero);
        Thread.Sleep(15);
        Native.keybd_event(vk, scan, 2, UIntPtr.Zero);
    }

    // Sleeps in small slices so Stop and losing focus act straight away.
    bool Wait(int ms)
    {
        double end = Now + ms / 1000.0; Rectangle r;
        while (Now < end)
        {
            if (!Running || !Focused(out r)) return false;
            Thread.Sleep(Math.Max(1, Math.Min(10, (int)((end - Now) * 1000))));
        }
        return true;
    }

    static byte ActionCode(string name)
    {
        switch (name) { case "Ctrl": return 0xA2; case "Alt": return 0xA4; case "Space": return 0x20; case "E": case "F": case "Q": case "R": return (byte)name[0]; default: return 0xA0; }
    }

    void Action()
    {
        Rectangle r; if (!Focused(out r)) return;
        if (Cfg.ActionKey != "Right click") { Key(ActionCode(Cfg.ActionKey)); return; }
        Native.mouse_event(8, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(15); Native.mouse_event(16, 0, 0, 0, UIntPtr.Zero);
    }

    // The power meter only shows with a rod in hand. When presses bring up none for a while, the rod is not out: press its hotbar key.
    // That key also puts a rod away, so a press too many is put right by the next one.
    // Before the first cast there is no catch to wait for, so the first press comes sooner.
    public static bool RodMissing(int slot, bool castBefore, int equips, int tries, double stuck, int equipSec)
    {
        return slot > 0 && tries >= 3 && stuck >= (castBefore ? equipSec : equips == 0 ? 1 : 3);
    }
    double meterAt = -99; public int Equips; // when the power meter was last seen; how often the rod was taken out

    // False when the hotbar holds a rod this app must never fish with.
    bool Equip(Rectangle game)
    {
        Mouse(false); Status = "Taking out your rod"; int r = CheckRod(game); if (r < 0) return false;
        if (r > 0) { Key((byte)(0x30 + Cfg.RodSlot)); Equips++; Wait(700); } // time for the rod to come out
        return true;
    }

    // Reads which rod is in the hotbar. 1: fine, 0: could not be read, -1: a rod this app must never fish with.
    int CheckRod(Rectangle game)
    {
        string before = "";
        for (int look = 0; look < 4; look++) // a name that differs from the last known one has to be seen twice: captions can cover the hotbar
        {
            List<string> slots; using (Bitmap b = Frame.Shot(RodName.Hotbar(game))) slots = RodName.Slots(b);
            string name = "", kind = ""; int filled = 0;
            foreach (string t in slots) if (RodName.IsBanned(t)) return -1;
            if (RodName.IsBanned(string.Join(" ", slots.ToArray()))) return -1;
            foreach (string t in slots) { if (t.Length > 3) filled++; if (name == "" && t.Length > 3) name = t; if (kind == "" && RodName.Match(t) != "") { kind = RodName.Match(t); name = t; } }
            if (name != "" && (filled > 1 || kind != "") && !reeling && filled >= 0.6 * slotsSeen && name.IndexOf("rogress", StringComparison.OrdinalIgnoreCase) < 0)
            {
                if (name == Rod || name == before || kind != "" && kind == special) { Rod = name; special = kind; slotsSeen = filled; return 1; }
                before = name;
            }
            Thread.Sleep(before == "" ? 60 : 150);
        }
        return 0;
    }
    void Run()
    {
        try { Loop(); }
        catch (Exception e) { Status = "Stopped by an error: " + e.Message; }
        finally { Running = false; Mouse(false); }
    }

    void Loop()
    {
        string state = "cast"; double nearlyAt = 0, fishAt = 0, since = 0, lastShake = 0, fillAt = 0, began = Now, openAt = 0, hintAt = 0, tick = Now;
        int shakes = 0, failedCasts = 0, extraHold = 0, tries = 0, equips = 0; double stuckAt = Now; bool sure = false; bool navOn = false; Point lastClick = Point.Empty;
        RodEye eye = null, scout = new RodEye(); ReelBrain brain = null; bool plain = true, lostSight = false, filled = false; // plain: the usual panel with its text
        double lastFishX = 0.5, rodAt = -99, unread = -1, redAt = -9; int redSeen = 0; System.Threading.Tasks.Task<int> reading = null; string kindNow = null;
        while (Running)
        {
            Rectangle game;
            if (!WatchOnly && Cfg.AutoStopMin > 0 && Now - began > Cfg.AutoStopMin * 60)
            { Status = "Stopped: reached the auto-stop time"; return; }
            if (!Focused(out game))
            {
                Mouse(false); state = "cast"; eye = null; Last = new Seen(); tick = Now; rodAt = -99; slotsSeen = 0;
                Status = "Paused: click into Roblox to continue";
                Thread.Sleep(150); continue;
            }
            BusySeconds += Now - tick; tick = Now; reeling = eye != null;

            double seenAt = Now;
            Rectangle track = Cfg.Reel(game), region = RodEye.Region(track), wide = region; Frame f; View view = null;
            if (eye != null && Game != null && !Game.Area(track).IsEmpty) wide = Rectangle.Intersect(game, Rectangle.Union(region, Game.Area(track)));
            f = Frame.Grab(wide);
            if (wide != region) { view = new View(f, wide.X, wide.Y, track); f = f.Cut(region.X - wide.X, region.Y - wide.Y, region.Width, region.Height); }
            bool text = RodEye.HintShown(f), hint = text;
            if (eye == null && !text && state != "cast") { hint = scout.Opening(f); plain = !hint; }
            else if (eye != null && !plain) hint = !lostSight && (!filled || Now - fillAt < (Fill > 0.95 ? 0.35 : 3));
            else if (eye != null && !text && Game != null && Game.Own) { double a, b, c; hint = Game.Bar(f, out a, out b) && Game.Fish(f, out c); } // the text may bob along with the panel
            if (text) plain = true;

            if (!WatchOnly && state == "cast" && !hint && tries >= 3)
            {
                // The cast seems stuck. The line may have gone out unnoticed, with a fish already on it: look for a reel for a moment.
                scout = new RodEye(); Mouse(false);
                for (double until = Now + 0.2; Now < until && !hint; Thread.Sleep(1))
                {
                    Frame g = Frame.Grab(region);
                    if (RodEye.HintShown(g)) hint = plain = true; else if (scout.Opening(g)) { hint = true; plain = false; }
                }
                if (hint) { tries = retries = 0; }
            }
            // Know the rod before touching anything. The first look has to succeed; later ones run beside the wait for a bite.
            if (reading != null && reading.IsCompleted)
            {
                int r = reading.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? reading.Result : 0; reading = null;
                if (r < 0) { Mouse(false); Status = BannedText; return; }
                if (r > 0) { rodAt = Now; unread = -1; }
            }
            if (!WatchOnly && eye == null && rodAt < 0 && !hint)
            {
                Mouse(false); if (unread < 0) unread = Now; Status = "Reading the rod's name";
                int r = CheckRod(game);
                if (r < 0) { Status = BannedText; return; }
                if (r > 0) { rodAt = Now; unread = -1; }
                else if (Now - unread > 12) { Status = "Stopped: cannot read your rod's name in the hotbar." + (RodName.Error != "" ? " " + RodName.Error : ""); return; }
                else Thread.Sleep(100);
                continue;
            }

            if (!WatchOnly && special == "Tranquility Rod") { Mouse(false); Status = "Stopped: Tranquility Rod has no bar, only notes to play. That needs Coconet Plus."; return; }
            if (!WatchOnly && state == "cast" && !hint)
            {
                if (Now - rodAt > 90) { rodAt = -99; slotsSeen = 0; continue; } // not confirmed for a while: look again before casting
                // The game ignores presses until the last catch is put away, so press until the power meter shows up.
                Status = Cfg.CastMode == "Perfect" ? "Casting (perfect)" : "Casting";
                bool blind = !meterWorks && tries >= 8 && (equips >= 2 || Cfg.RodSlot == 0); // the meter cannot be read here, so go by time alone
                int result = Cast(game, extraHold, blind);
                if (result == 0) continue;
                if (result == 2)
                {
                    if (tries == 0) stuckAt = Now; stuckAt = Math.Max(stuckAt, meterAt);
                    retries = tries + 1; if (++tries > 40) { Status = "Stopped: the rod will not cast. " + (Cfg.RodSlot > 0 ? "Is it in hotbar slot " + Cfg.RodSlot + "?" : "Is it in your hand?"); return; }
                    if (RodMissing(Cfg.RodSlot, meterWorks, equips, tries, Now - stuckAt, Cfg.EquipSec)) { if (!Equip(game)) { Status = BannedText; return; } equips++; stuckAt = Now; continue; }
                    Wait(40); continue;
                }
                state = "shake"; since = Now; shakes = tries = retries = equips = 0; navOn = false; lastClick = Point.Empty; sure = !blind; continue;
            }

            if (eye == null) // no reel open yet
            {
                if (hint)
                {
                    if (special != kindNow) { brain = null; kindNow = special; } // another rod moves differently
                    Game = MiniGame.For(special); redAt = -9; redSeen = 0;
                    state = "shake"; eye = new RodEye(); eye.Art = !plain; eye.Patterned = Game != null && Game.Patterned; scout = new RodEye(); lostSight = filled = false; fillAt = Now; brain = new ReelBrain(brain); openAt = hintAt = Now; Fill = 0; Last = new Seen();
                    Status = "Reel open: learning this rod"; continue;
                }
                if (WatchOnly) { Status = "Watching: waiting for a reel"; Thread.Sleep(15); continue; }
                Status = "Shaking / waiting for a bite";
                if (reading == null && Now - since > 0.3 && rodAt < since) { Rectangle g = game; rodAt = Math.Max(rodAt, 0); reading = System.Threading.Tasks.Task.Factory.StartNew(() => CheckRod(g)); }
                double waited = Now - since;
                if (waited > Cfg.BiteTimeoutSec || shakes == 0 && waited > (sure ? 10 : 5) && Cfg.ShakeMode == "Click")
                {
                    // Nothing at all after a cast usually means the line fell short, so hold a little longer next time.
                    if (shakes == 0) { failedCasts++; extraHold = Math.Min(extraHold + 70, 500); }
                    if (failedCasts >= 6) { Status = "Stopped: 6 casts got no bite. Is your rod in hand and facing water?"; return; }
                    // Casting by time alone cannot tell whether the rod is out, so try its key after every second cast without a sign of life.
                    if (!sure && shakes == 0 && failedCasts % 2 == 0 && Cfg.RodSlot > 0 && !Equip(game)) { Status = BannedText; return; }
                    state = "cast"; continue;
                }
                if ((Now - lastShake) * 1000 >= Cfg.ShakePauseMs)
                {
                    lastShake = Now;
                    if (Cfg.ShakeMode == "Navigation") NavShake(ref navOn);
                    else if (ClickShake(game, ref lastClick, ref lastShake)) { shakes++; Shakes++; }
                }
                Thread.Sleep(1);
                continue;
            }

            if (hint) hintAt = Now;
            double age = Now - openAt;
            Seen s = new Seen();
            if (age < 0.25) { Thread.Sleep(1); continue; } // still sliding into place
            bool own = Game != null && Game.Own;
            if (!own && eye.Learned < 10 && age < 1.5) { eye.Learn(f); Thread.Sleep(1); continue; }
            if (own || eye.Learned > 0)
            {
                Status = "Reeling"; if (!own) LastWidth = eye.Width;
                if (!own) s = eye.Track(f, WatchOnly ? -1 : brain.Expect(seenAt, Cfg.InputDelayMs)); double gl, gr; if (Game != null && Game.Bar(f, out gl, out gr)) { s.Bar = true; s.BarL = gl; s.BarR = gr; LastWidth = gr - gl; } if (Game != null && Game.Fish(f, out gl)) { s.Fish = true; s.FishX = gl; } Last = s; lostSight = !s.Fish;
                double p = Game == null ? double.NaN : Game.Progress(f), gone = Now - fillAt; // one that moves faster than it ever really does is a misreading
                if (double.IsNaN(p)) p = RodEye.Progress(f, !plain);
                if (p >= 0 && hint && !(filled && (Fill > 0.85 && p < Fill - 0.25 || p < Fill - 0.1 - 0.6 * gone || p > Fill + 0.15 + 1.5 * gone))) {
                    if (!filled && Continued(p, openAt - endAt) && endKind != 0) { Reels--; if (endKind > 0) Caught--; else Lost--; endKind = 0; } // the last reel was only out of sight for a moment
                    Fill = p; fillAt = Now; filled = true;
                }
                if (s.Fish) { fishAt = Now; lastFishX = s.FishX; }
                if (!WatchOnly && hint && Now - fishAt < 0.6)
                {
                    if (!s.Fish) { s.Fish = true; s.FishX = lastFishX; } // covered for a moment: it is most likely still there
                    if (Game != null)
                    {
                        if (view != null) Game.See(view, seenAt, Now + Cfg.InputDelayMs / 1000.0);
                        if (Game.Tap) { Action(); Game.Tap = false; }
                        GameHits = Game.Hits;
                    }
                    if (Fill > StallAt && age < 25) s.FishX = s.FishX > 0.5 ? s.FishX - LastWidth * 0.62 : s.FishX + LastWidth * 0.62;
                    bool hold = brain.Hold(s, seenAt, Now, Cfg.InputDelayMs, Game == null ? null : Game.Wish, Game != null && Game.Flips(Fill));
                    // Letting go just as the fish lands would send out a weak cast, so for perfect casts keep a pressed button down at the very end.
                    if (Fill < 0.93) nearlyAt = Now;
                    if (Cfg.CastMode == "Perfect" && down && Fill >= 0.93 && Now - nearlyAt < 0.5) hold = true;
                    Mouse(hold);
                    if (!hold && brain.PressAt > 0 && brain.PressAt - Now < 0.048) // the next beat comes before another look would be done: wait for its exact moment
                    {
                        double left; while ((left = brain.PressAt - Now) > 0.0003) if (left > 0.002) Thread.Sleep(1);
                        Mouse(true); if (down) { brain.Pressed(Now, Game != null && Game.Flips(Fill)); if (Game != null) GameHits = ++Game.Hits; }
                    }
                    if (Trace != null) Trace.Add(new double[] { seenAt, s.FishX, s.Bar ? s.BarL : -1, s.Bar ? s.BarR : -1, down ? 1 : 0, Now, Fill, eye.FishCost, eye.BarScore });
                }
            }
            else Status = "Cannot make out this rod's reel";

            if (hint && Red(f, Fill)) { if (age < 1.2) redSeen++; redAt = Now; }
            double shaky = Game == null ? 0 : Game.Shaky;
            if (Now - hintAt > 0.6 + shaky || Now - hintAt > (plain ? 0.08 : 0.35) + shaky && !s.Fish)
            {
                if (WatchOnly || Cfg.RecastMs > 0) Mouse(false); // otherwise a held button goes straight on into the next cast
                Reels++; failedCasts = 0; eye = null; Last = new Seen();
                endAt = Now; endKind = 0; int caught = Caught, lost = Lost;
                if (!filled) Status = "Reel over"; // could not tell how it went, so not counted
                else if (Now - redAt < 0.9 + shaky && redSeen < 4 && Fill < 0.88) { Lost++; Status = "The line snapped"; }
                else if (Fill > 0.3) { Caught++; Status = "Caught one"; } // a lost fish always empties the bar first
                else { Lost++; Status = "It got away"; }
                endKind = Caught > caught ? 1 : Lost > lost ? -1 : 0;
                if (!WatchOnly) { Wait(Cfg.RecastMs); state = "cast"; }
            }
            Thread.Sleep(1);
        }
        Status = "Stopped";
    }

    double endAt = -99; int endKind; // when the last reel ended, and whether it was counted as caught (1) or lost (-1)
    // A fresh reel always starts with little progress. One that shows up right after another ended and is well on its way already
    // is that same reel, seen again after a flash or a shake hid it.
    public static bool Continued(double firstFill, double sinceEnd) { return firstFill > 0.45 && sinceEnd < 2; }

    const string BannedText = "Stopped: Stellarwave Melody is in your hotbar. This app never fishes with it.";

    // The progress bar turns solid red when the line snaps.
    static bool Red(Frame f, double fill)
    {
        double k = f.W / (double)RodEye.BaseW; int rows = 0;
        for (int y = (int)(150 * k); y < f.H; y++) // rods draw it a few pixels apart, so any three rows will do
        {
            int red = 0, n = 0;
            for (double x = 184 * k; x < (181 + 416 * Math.Max(0.08, fill * 0.9)) * k; x += 4 * k)
            { int p = f.Px[y * f.W + (int)x], r = (p >> 16) & 255; n++; if (r > 140 && ((p >> 8) & 255) < r * 0.5 && (p & 255) < r * 0.55) red++; }
            if (red > n * 0.8) rows++;
        }
        return rows >= 3 * k;
    }
    public double StallAt = 9; // testing only: steer off the fish past this much progress, to make a reel last
    static void KeyEdge(byte vk, bool press) { Native.keybd_event(vk, (byte)Native.MapVirtualKey(vk, 0), press ? 0u : 2u, UIntPtr.Zero); }

    public string CastInfo = ""; // testing only: how the last cast went
    int retries; bool meterWorks; // the power meter has been read at least once since Start

    // Returns 0 if interrupted, 1 if the line was cast, 2 if the game ignored the press.
    int Cast(Rectangle game, int extraHold, bool blind)
    {
        const double usual = 0.95; double noShow = 0.2 + 0.03 * retries; // seconds: a perfect hold when the meter cannot be read; how soon it must appear
        bool perfect = Cfg.CastMode == "Perfect"; double k = game.Height / 1009.0; Rectangle r;
        Rectangle area = new Rectangle(game.X + game.Width / 2 - (int)(330 * k), game.Y + (int)(game.Height * 0.25), (int)(660 * k), (int)(game.Height * 0.55));
        MoveTo(game.X + game.Width / 2, game.Y + game.Height / 2);
        int scenery = -99, found; // the meter stands on either side of the angler, depending on the camera
        if (!down) // a button still held from the last reel has already started this cast
        {
            Detector.Meter(Frame.Grab(area), k, -99, out scenery);
            if (scenery >= 0)
            {
                // Either scenery that looks like a meter, which stays, or the fading meter of a line that is already on its way.
                double until = Now + 0.7;
                while (Now < until)
                {
                    if (!Wait(15)) return 0;
                    Detector.Meter(Frame.Grab(area), k, -99, out found);
                    if (Math.Abs(found - scenery) > 60 * k) { meterWorks = true; CastInfo = "went out by itself"; return 1; }
                }
            }
            if (!Wait(12)) return 0;
            Mouse(true);
        }
        try
        {
            double start = Now, release = start + usual, slope = 0, from = 0; bool seen = false; List<double[]> climb = new List<double[]>();
            if (blind) return Wait(perfect ? (int)(usual * 1000) : 200 + Cfg.FastExtraMs + extraHold) ? 1 : 0;
            while (Now < release - 0.02)
            {
                if (!Running || !Focused(out r)) return 0;
                double t = Now - start, fill = Detector.Meter(Frame.Grab(area), k, scenery, out found);
                if (fill >= 0)
                {
                    seen = meterWorks = true; meterAt = Now;
                    if (!perfect)
                    {
                        if (!Wait(Cfg.FastExtraMs + extraHold)) return 0;
                        Mouse(false); // the cast has started: let go at once. A real meter lingers while the line flies out.
                        for (double until = Now + 0.15; Now < until; )
                        {
                            int again; Detector.Meter(Frame.Grab(area), k, scenery, out again);
                            if (Math.Abs(again - found) < 40 * k) return 1;
                        }
                        return 2;
                    }
                    // It bounces between empty and full, at a speed that changes from cast to cast. Follow the newest
                    // steady climb, work out when it will be full, and let go early by the click delay. The banner for the
                    // last catch can shade the top of the meter, so once the climb is known, readings that fall behind it are ignored.
                    if (slope > 0)
                    {
                        if (Math.Abs(from + slope * t - fill) > 0.03) continue;
                    }
                    else if (climb.Count > 0 && fill < climb[climb.Count - 1][1] - 0.004) climb.Clear();
                    climb.Add(new double[] { t, fill });
                    if (slope <= 0) release = Math.Max(release, Math.Min(start + 5, Now + 0.1)); // no blind release while it can be read
                    if (climb.Count >= 8 && climb[climb.Count - 1][1] - climb[0][1] > 0.12)
                    {
                        double n = 0, st = 0, sf = 0, stt = 0, stf = 0;
                        foreach (double[] c in climb) if (c[1] > 0.04) { n++; st += c[0]; sf += c[1]; stt += c[0] * c[0]; stf += c[0] * c[1]; }
                        double rate = (n * stf - st * sf) / (n * stt - st * st), at = (sf - rate * st) / n, full = (1 - at) / rate;
                        if (rate > 0.25 && rate < 8 && full > t) { slope = rate; from = at; release = start + full - Cfg.InputDelayMs / 1000.0; }
                    }
                }                else if (!seen && t > noShow) return 2;
                Thread.Sleep(1);
            }
            while (Now < release) Thread.Sleep(1);
            CastInfo = string.Format(CultureInfo.InvariantCulture, "held {0:0.000}s, retries {1}, climbs {2:0.00}/s, {3} readings used", Now - start, retries, slope, climb.Count);
            return 1;
        }
        finally { Mouse(false); }
    }
    void NavShake(ref bool navOn)
    {
        if (!navOn && Cfg.NavKey.Length > 0)
        {
            short vk = Native.VkKeyScan(Cfg.NavKey[0]);
            if (vk != -1) Key((byte)(vk & 255));
            navOn = true;
            Thread.Sleep(50);
        }
        Key(0x53); // S moves the selection onto the button
        Key(0x0D); // Enter presses it
    }

    bool ClickShake(Rectangle game, ref Point lastClick, ref double lastShake)
    {
        Rectangle area = Cfg.Shake(game); Point p;
        if (!Detector.Shake(Frame.Grab(area), game.Height, out p)) return false;
        p.Offset(area.Location);
        MoveTo(p.X, p.Y);
        if (!Wait(17)) return false; // one game frame to notice the cursor, one to notice the press
        Mouse(true); Thread.Sleep(17); Mouse(false);
        lastShake = Now;
        // Same spot again usually means the button is still fading out, so give it longer.
        if (Math.Abs(p.X - lastClick.X) < 8 && Math.Abs(p.Y - lastClick.Y) < 8) lastShake = Now + 0.1;
        lastClick = p;
        return true;
    }
}

class Canvas : Panel { public Canvas() { DoubleBuffered = true; ResizeRedraw = true; } }

class Calibrator : Form
{
    readonly Bitmap shot; readonly Config cfg; readonly Canvas view = new Canvas();
    readonly RadioButton[] tools = new RadioButton[2];
    Point mouse, dragFrom; bool dragging;

    public Calibrator(Bitmap shot, Config cfg)
    {
        this.shot = shot; this.cfg = cfg;
        Text = "Calibrate"; WindowState = FormWindowState.Maximized; BackColor = Art.Back; Icon = Art.AppIcon();
        ForeColor = Art.Bright; Font = new Font("Segoe UI", 10); KeyPreview = true;
        FlowLayoutPanel top = new FlowLayoutPanel(); top.Dock = DockStyle.Top; top.AutoSize = true; top.Padding = new Padding(8);
        string[] names = { "1. Drag a box around the dark reel track, end to end", "2. Drag the area where SHAKE appears" };
        for (int i = 0; i < 2; i++)
        {
            tools[i] = new RadioButton(); tools[i].Text = names[i]; tools[i].AutoSize = true; tools[i].Margin = new Padding(6, 8, 12, 4);
            tools[i].CheckedChanged += delegate { view.Invalidate(); };
            top.Controls.Add(tools[i]);
        }
        tools[0].Checked = true;
        FlatButton ok = new FlatButton(); ok.Text = "Save"; ok.Size = new Size(96, 34); ok.Fill = Art.Coral; ok.Ink = Art.Ink; ok.DialogResult = DialogResult.OK;
        FlatButton no = new FlatButton(); no.Text = "Cancel"; no.Size = new Size(96, 34); no.DialogResult = DialogResult.Cancel;
        top.Controls.Add(ok); top.Controls.Add(no); CancelButton = no;
        view.Dock = DockStyle.Fill; view.Cursor = Cursors.Cross;
        view.Paint += PaintView;
        view.MouseMove += delegate(object o, MouseEventArgs e) { mouse = e.Location; view.Invalidate(); };
        view.MouseDown += delegate(object o, MouseEventArgs e)
        {
            mouse = dragFrom = e.Location; dragging = true;
            view.Invalidate();
        };
        view.MouseUp += delegate(object o, MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            Point a = ToShot(dragFrom), b = ToShot(e.Location);
            if (Math.Abs(a.X - b.X) < 10 || Math.Abs(a.Y - b.Y) < 4) return;
            double l = Math.Min(a.X, b.X) / (double)shot.Width, r = Math.Max(a.X, b.X) / (double)shot.Width;
            double t = Math.Min(a.Y, b.Y) / (double)shot.Height, m = Math.Max(a.Y, b.Y) / (double)shot.Height;
            if (tools[0].Checked) { cfg.ReelL = l; cfg.ReelT = t; cfg.ReelR = r; cfg.ReelB = m; }
            else { cfg.ShakeL = l; cfg.ShakeT = t; cfg.ShakeR = r; cfg.ShakeB = m; }
            view.Invalidate();
        };
        Controls.Add(view); Controls.Add(top);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.PaintTitle(Handle, Art.Back, Art.Bright); }

    double Scale1 { get { return Math.Min(1.0, Math.Min(view.Width / (double)shot.Width, view.Height / (double)shot.Height)); } }

    Point ToShot(Point p)
    {
        double k = Scale1;
        return new Point(Math.Max(0, Math.Min(shot.Width - 1, (int)(p.X / k))), Math.Max(0, Math.Min(shot.Height - 1, (int)(p.Y / k))));
    }

    void PaintView(object o, PaintEventArgs e)
    {
        Graphics g = e.Graphics; float k = (float)Scale1;
        g.DrawImage(shot, 0, 0, shot.Width * k, shot.Height * k);
        Rectangle full = new Rectangle(0, 0, shot.Width, shot.Height);
        Box(g, cfg.Reel(full), k, Color.Lime, "Reel bar"); Box(g, cfg.Shake(full), k, Color.DeepSkyBlue, "Shake area");
        if (dragging)
            using (Pen p = new Pen(Color.Yellow, 2))
                g.DrawRectangle(p, Math.Min(dragFrom.X, mouse.X), Math.Min(dragFrom.Y, mouse.Y), Math.Abs(dragFrom.X - mouse.X), Math.Abs(dragFrom.Y - mouse.Y));
        // Magnifier in the corner away from the cursor, so thin lines are easy to hit.
        Point c = ToShot(mouse); int size = 176; int mx = mouse.X < view.Width / 2 ? view.Width - size - 12 : 12;
        g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(shot, new Rectangle(mx, 12, size, size), new Rectangle(c.X - 5, c.Y - 5, 11, 11), GraphicsUnit.Pixel);
        g.DrawRectangle(Pens.White, mx, 12, size, size); g.DrawRectangle(Pens.Red, mx + 80, 92, 16, 16);
    }

    void Box(Graphics g, Rectangle r, float k, Color c, string name)
    {
        using (Pen p = new Pen(c, 1)) g.DrawRectangle(p, r.X * k, r.Y * k, r.Width * k, r.Height * k);
        using (Brush b = new SolidBrush(c)) g.DrawString(name, Font, b, r.X * k, r.Y * k - 20);
    }

}

class MainForm : Form
{
    public const string Title = "Coconet Free";
    Config cfg = Config.Load();
    readonly Worker worker = new Worker();
    readonly Buddy buddy = new Buddy(); readonly ReelView reel = new ReelView(); readonly ToolTip tips = new ToolTip();
    readonly Page[] pages = new Page[4]; readonly NavButton[] nav = new NavButton[4]; RowCard state, left, right;
    readonly FlatButton start = new FlatButton(), watch = new FlatButton(), calib = new FlatButton();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); readonly Stopwatch clock = Stopwatch.StartNew();
    volatile Release newer; // found on the website, not shown yet
    string note = ""; bool calibrating, asking; int hadCaught, hadLost; double moodUntil; Mood mood;
    const int Bar = 56, Wide = 456, High = 420, Control1 = 160;

    public MainForm()
    {
        worker.Cfg = cfg;
        Text = Title; Icon = Art.AppIcon(); BackColor = Art.Back; ForeColor = Art.Bright; Font = Art.Text(14, false);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; TopMost = true;
        ClientSize = new Size(Wide, High); StartPosition = FormStartPosition.Manual; Location = new Point(20, 20);

        string[] titles = { "Fishing", "Casting", "Reeling", "Settings" };
        buddy.SetBounds(12, 12, 32, 32); buddy.BackColor = Art.Back; Controls.Add(buddy);
        for (int i = 0; i < 4; i++)
        {
            int which = i; pages[i] = new Page(titles[i], Wide - Bar - 1, High); pages[i].Location = new Point(Bar + 1, 0);
            nav[i] = new NavButton(i, titles[i]); nav[i].SetBounds(0, i < 3 ? 58 + i * 46 : High - 52, Bar, 40); nav[i].Click += delegate { Open(which); }; tips.SetToolTip(nav[i], titles[i]);
            Controls.Add(nav[i]); Controls.Add(pages[i]);
        }

        Page p = pages[0]; int w = p.Width - 2 * Page.Pad, half = (w - 10) / 2;
        p.Head("Status"); state = p.Card(); state.Add("Phase", "-"); state.Add("Rod", "-"); state.Add("Mini-game", "-"); p.Under(state);
        p.Head("Statistics"); left = p.Card(); left.Width = half; left.Add("Caught", "0"); left.Add("Lost", "0");
        right = p.Card(); right.Left += half + 10; right.Width = w - half - 10; right.Add("Per hour", "-"); right.Add("Bar width", "-");
        reel.BackColor = Art.Back; reel.SetBounds(Page.Pad, left.Bottom + 10, w, 46); p.Controls.Add(reel);
        start.Key = "F6"; start.Fill = Art.Coral; start.Ink = Art.Ink; start.SetBounds(Page.Pad, High - 52, w - 130, 38); start.Click += delegate { Toggle(false); };
        watch.SetBounds(Page.Pad + w - 120, High - 52, 120, 38); watch.Click += delegate { Toggle(true); }; p.Controls.Add(start); p.Controls.Add(watch);

        p = pages[1]; p.Head("Cast"); RowCard c = p.Card();
        Pick(c, "Mode", "Cast mode", "CastMode", new string[] { "Regular", "Perfect" });
        Num(c, "Extra hold (Regular)", "FastExtraMs", 0, 1000, 10, "ms", "");
        Num(c, "Recast without a bite", "BiteTimeoutSec", 5, 300, 5, "sec", ""); p.Under(c);
        p.Head("Shake"); c = p.Card();
        Pick(c, "Mode", "Shake mode", "ShakeMode", new string[] { "Click", "Navigation" });
        Entry key = new Entry(); key.Inner.MaxLength = 1; key.Inner.Text = cfg.NavKey; key.Inner.TextChanged += delegate { cfg.NavKey = key.Inner.Text; }; c.Add("Navigation key", key, key.Inner, Control1);
        Num(c, "Pause between shakes", "ShakePauseMs", 0, 2000, 10, "ms", "");

        p = pages[2]; p.Head("Reel"); c = p.Card();
        Num(c, "Click delay", "InputDelayMs", 0, 300, 2, "ms", "");
        Num(c, "Wait after a reel", "RecastMs", 0, 15000, 50, "ms", "");
        p.Under(c);
        p.Head("Position"); c = p.Card(); calib.Text = "Calibrate"; calib.Key = "F7"; calib.Font = Art.Text(13, true); calib.Click += delegate { Calibrate(); }; c.Add("Reel and shake areas", calib, calib, Control1); calib.AccessibleName = "Calibrate the reel and shake areas"; p.Under(c);
        p.Head("Rod"); c = p.Card(); Num(c, "Hotbar slot", "RodSlot", 0, 9, 1, "", "off"); Num(c, "Take it out again after", "EquipSec", 2, 60, 1, "sec", "");

        p = pages[3]; p.Head("General"); c = p.Card(); Num(c, "Stop by itself after", "AutoStopMin", 0, 1440, 10, "min", "never");
        Pick(c, "Updates (this is " + Updater.Say(Updater.Now) + ")", "Look for updates when the app opens", "Updates", new string[] { "On", "Off" });
        p.Under(c);
        p.Head("Hotkeys"); c = p.Card(); c.Add("Start or stop", "F6"); c.Add("Calibrate", "F7"); c.Add("Quit at once", "F8"); p.Under(c);
        if (Shop.BuyPage != "") { p.Head("Mini-games"); c = p.Card(); FlatButton more = new FlatButton(); more.Text = "Get Plus"; more.Font = Art.Text(13, true); more.Click += delegate { Web.Open(Shop.BuyPage); }; c.Add("Coconet Plus", more, more, Control1); more.AccessibleName = "Get Coconet Plus"; }

        Open(0); timer.Interval = 50; timer.Tick += delegate { RefreshUi(); }; timer.Start(); RefreshUi();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (cfg.Updates != "Off") ThreadPool.QueueUserWorkItem(delegate { newer = Updater.Find(); });
    }
    // Waits until nothing is running, so that it never gets in the way of a reel.
    void Offer()
    {
        Release r = newer; if (r == null || asking || calibrating || worker.Running) return;
        newer = null; asking = true;
        try { using (UpdateForm f = new UpdateForm(r)) if (f.ShowDialog(this) == DialogResult.OK) Close(); } finally { asking = false; }
    }

    void Open(int which) { for (int i = 0; i < 4; i++) { pages[i].Visible = i == which; nav[i].On = i == which; } }

    void Num(RowCard card, string name, string field, int min, int max, int step, string unit, string zero)
    {
        FieldInfo f = typeof(Config).GetField(field); Stepper n = new Stepper(min, max, step, (int)f.GetValue(cfg), unit, zero);
        n.Changed += delegate { f.SetValue(cfg, n.Value); }; card.Add(name, n, n.Inner, Control1);
    }

    void Pick(RowCard card, string name, string said, string field, string[] choices)
    {
        FieldInfo f = typeof(Config).GetField(field); int at = Math.Max(0, Array.IndexOf(choices, (string)f.GetValue(cfg)));
        if (choices.Length == 2) { Switch s = new Switch(choices, at); s.Changed += delegate { f.SetValue(cfg, s.Choice); }; card.Add(name, s, s, Control1); s.AccessibleName = said; return; }
        FlatButton b = new FlatButton(); b.Menu = true; b.Text = choices[at]; b.Font = Art.Text(14, false);
        ContextMenuStrip list = new ContextMenuStrip(); list.Renderer = new ToolStripProfessionalRenderer(new ListColors()); list.ShowImageMargin = false; list.Font = Art.Text(14, false);
        foreach (string choice in choices) { string c = choice; ToolStripItem i = list.Items.Add(c); i.Click += delegate { b.Text = c; f.SetValue(cfg, c); }; }
        b.Click += delegate { foreach (ToolStripItem i in list.Items) i.ForeColor = i.Text == b.Text ? Art.Coral : Art.Bright; list.Show(b, new Point(0, b.Height + 2)); }; card.Add(name, b, b, Control1); b.AccessibleName = said;
    }
    void Toggle(bool watchOnly)
    {
        if (calibrating || asking) return;
        note = "";
        if (worker.Running) { worker.Stop(); return; }
        SaveCfg(); worker.Start(watchOnly);
    }

    void SaveCfg()
    {
        try { cfg.Save(); } catch (Exception e) { note = "Could not save settings: " + e.Message; }
    }

    void Calibrate()
    {
        if (calibrating || asking) return;
        Rectangle r;
        if (!Worker.GameRect(Native.FindWindow(null, "Roblox"), out r)) { note = "Open Roblox first, then press F7 while the reel bar is showing."; return; }
        // Freeze the picture first, since the reel bar only shows for a few seconds.
        Opacity = 0;
        Bitmap shot = Frame.Shot(r);
        Opacity = 1;
        calibrating = true; worker.Stop(); note = "";
        try
        {
            Config edit = new Config();
            foreach (FieldInfo f in typeof(Config).GetFields(BindingFlags.Public | BindingFlags.Instance)) f.SetValue(edit, f.GetValue(cfg));
            using (Calibrator c = new Calibrator(shot, edit))
            {
                c.TopMost = true;
                if (c.ShowDialog(this) == DialogResult.OK)
                {
                    foreach (string n in new string[] { "ReelL", "ReelT", "ReelR", "ReelB", "ShakeL", "ShakeT", "ShakeR", "ShakeB" })
                    { FieldInfo f = typeof(Config).GetField(n); f.SetValue(cfg, f.GetValue(edit)); }
                    note = "Calibration saved."; SaveCfg();
                }
            }
        }
        finally { calibrating = false; shot.Dispose(); }
    }

    void RefreshUi()
    {
        bool on = worker.Running; double now = clock.Elapsed.TotalSeconds; MiniGame g = worker.Game; string phase = worker.Status, more = "";
        if (worker.Caught > hadCaught) { mood = Mood.Happy; moodUntil = now + 1.6; } else if (worker.Lost > hadLost) { mood = Mood.Sad; moodUntil = now + 1.6; }
        hadCaught = worker.Caught; hadLost = worker.Lost; if (now > moodUntil) mood = on ? Mood.Awake : Mood.Asleep; buddy.Mood = mood;
        // "Stopped: reason" shows Stopped in the row and the whole reason below it.
        int cut = phase.IndexOf(": "); if (cut > 0 && (phase.StartsWith("Stopped") || phase.StartsWith("Paused"))) { more = phase.Substring(cut + 2); more = char.ToUpper(more[0]) + more.Substring(1); if (!more.EndsWith(".") && !more.EndsWith("?")) more += "."; phase = phase.Substring(0, cut); }
        if (!on && note != "") more = note; if (!on && more == "") more = "Keep the Roblox window in front while it runs.";
        string doing = on && g != null && g.Doing != "" ? char.ToUpper(g.Doing[0]) + g.Doing.Substring(1) : "-";
        if (doing == "-" && worker.Special != "" && (g == null || g.Doing == "") && (on || worker.Caught > 0)) doing = "Only in Plus";
        state.Show(0, phase); state.Show(1, worker.Rod == "" ? "-" : worker.Rod); state.Show(2, doing);
        int perHour = worker.BusySeconds > 20 ? (int)(worker.Caught * 3600 / worker.BusySeconds) : 0;
        left.Show(0, worker.Caught.ToString()); left.Show(1, worker.Lost.ToString()); right.Show(0, perHour > 0 ? perHour.ToString() : "-"); right.Show(1, worker.LastWidth > 0 ? (int)Math.Round(worker.LastWidth * 100) + "%" : "-");
        start.Text = on && !worker.WatchOnly ? "Stop" : "Start"; start.Enabled = !on || !worker.WatchOnly;
        watch.Text = on && worker.WatchOnly ? "Stop watching" : "Watch only"; watch.Enabled = !on || worker.WatchOnly;
        reel.Show(worker.Last, more);
        if (newer != null) Offer();
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); Native.PaintTitle(Handle, Art.Back, Art.Bright);
        bool ok = true;
        for (int i = 0; i < 3; i++) ok &= Native.RegisterHotKey(Handle, i + 1, 0x4000, (uint)(0x75 + i)); // F6, F7, F8
        if (!ok) note = "Another program is using F6, F7 or F8, so a hotkey may not work.";
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312)
        {
            int id = m.WParam.ToInt32();
            if (id == 1) Toggle(false);
            else if (id == 2) Calibrate();
            else if (id == 3) { worker.Stop(); SaveCfg(); Environment.Exit(0); }
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        worker.Stop(); SaveCfg();
        for (int i = 1; i <= 3; i++) Native.UnregisterHotKey(Handle, i);
        base.OnFormClosing(e);
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Native.SetProcessDPIAware(); Native.timeBeginPeriod(1);
        if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
        bool first;
        using (Mutex one = new Mutex(true, "FischMacroSingleInstance", out first))
        {
            if (!first && args.Length == 1 && args[0] == "--updated") try { first = one.WaitOne(15000); } catch (AbandonedMutexException) { first = true; } // the old version is still closing
            if (!first) { MessageBox.Show("Coconet is already open."); return 1; }
            Updater.Clean();
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }
        return 0;
    }
}

// Plays a simulated reel through the real detector and controller. Sends no input.
static class SelfTest
{
    class Look { public Color On, Off, Line, Arrow, Track; public Color[] Scene; }

    static Color Rand(Random r) { return Color.FromArgb(r.Next(256), r.Next(256), r.Next(256)); }
    static int Gap(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B); }

    static Look RandomLook(Random r)
    {
        Look l = new Look(); l.Track = Color.FromArgb(r.Next(150, 200), r.Next(40), r.Next(40), r.Next(40));
        do { l.On = Rand(r); l.Line = Rand(r); } while (Gap(l.On, Color.FromArgb(30, 30, 30)) < 130 || Gap(l.On, l.Line) < 130 || Gap(l.Line, Color.FromArgb(30, 30, 30)) < 60);
        l.Off = Color.FromArgb(120, l.On.R * 2 / 3, l.On.G * 2 / 3, l.On.B * 2 / 3); l.Arrow = r.Next(2) == 0 ? Color.FromArgb(132, 133, 135) : Color.FromArgb(220, 215, 215);
        l.Scene = new Color[9]; for (int i = 0; i < 9; i++) l.Scene[i] = Rand(r);
        return l;
    }

    static Bitmap Draw(Look l, double fish, double bar, double width)
    {
        const int w = RodEye.BaseW;
        Bitmap b = new Bitmap(w, RodEye.BaseH, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            for (int i = 0; i < 9; i++) using (Brush s = new SolidBrush(l.Scene[i])) g.FillPolygon(s, new Point[] { new Point(i * 90 - 20, 0), new Point(i * 90 + 90, 0), new Point(i * 90 + 60, RodEye.BaseH), new Point(i * 90 - 50, RodEye.BaseH) });
            g.FillRectangle(Brushes.DimGray, 300, 0, 180, 24);
            using (Brush t = new SolidBrush(l.Track)) { g.FillRectangle(t, 0, 90, w, 33); g.FillRectangle(t, 176, 152, 427, 10); }
            bool on = Math.Abs(fish - bar) <= width / 2; int x0 = (int)Math.Round((bar - width / 2) * w), x1 = x0 + (int)Math.Round(width * w), a = Math.Min(28, (x1 - x0) / 5);
            using (Brush body = new SolidBrush(on ? l.On : l.Off)) g.FillRectangle(body, x0, 87, x1 - x0, 40);
            using (Pen p = new Pen(l.Arrow, 4)) { g.DrawLine(p, x0 + a / 2, 107, x0 + a / 2 + a, 107); g.DrawLine(p, x1 - a / 2 - a, 107, x1 - a / 2, 107); }
            using (Brush f = new SolidBrush(l.Line)) g.FillRectangle(f, (int)Math.Round(fish * w) - 5, 74, 10, 62);
        }
        RodEye.DrawHint(b);
        return b;
    }
    public static int Run(string dir)
    {
        StringBuilder log = new StringBuilder(); bool pass = true; Config c = new Config();
        // Bar widths: 30% + Control. Every run gets its own random colors for bar, fish line and scenery.
        double[] widths = { 0.08, 0.10, 0.153, 0.20, 0.324, 0.50 }; const int looks = 5;
        string[] lines = new string[widths.Length * looks]; bool[] oks = new bool[lines.Length];
        System.Threading.Tasks.Parallel.For(0, lines.Length, job =>
        {
            double width = widths[job / looks]; Random rnd = new Random(100 + job); Look look = RandomLook(rnd);
            double accel = 0.8 + 0.6 * rnd.NextDouble();
            ReelBrain brain = new ReelBrain(); RodEye eye = new RodEye(); int missed = 0, inside = 0, wrong = 0, n = 1500;
            using (Bitmap b = Draw(look, 0.5, 0.5, width)) { Frame f = Frame.FromBitmap(b); for (int i = 0; i < 5; i++) if (RodEye.HintShown(f)) eye.Learn(f); }
            double fish = 0.5, target = 0.5, bar = 0.5, v = 0, off = 0; Queue<bool> lag = new Queue<bool>(new bool[] { false, false, false });
            for (int i = 0; i < n && eye.Learned > 0; i++)
            {
                if (rnd.NextDouble() < 0.012) target = Math.Max(0.05, Math.Min(0.95, fish + (rnd.NextDouble() - 0.5) * 0.36));
                fish += (target - fish) * 0.033; // the game eases the fish towards each new spot
                Seen s; using (Bitmap b = Draw(look, fish, bar, width)) s = eye.Track(Frame.FromBitmap(b), brain.Expect(i / 60.0, 50));
                if (!s.Fish || !s.Bar) missed++;
                else if (Math.Abs(s.FishX - fish) > 0.01 || Math.Abs(s.BarMid - bar) > 0.012) wrong++;
                lag.Enqueue(brain.Hold(s, i / 60.0, i / 60.0, 50));
                double a = lag.Dequeue() ? accel : -accel; bar += v / 60 + a / 7200; v += a / 60;
                if (bar < width / 2) { bar = width / 2; v = -v * 0.4; }
                if (bar > 1 - width / 2) { bar = 1 - width / 2; v = -v * 0.4; }
                if (Math.Abs(fish - bar) <= width / 2) inside++;
                off += Math.Abs(Math.Max(width / 2, Math.Min(1 - width / 2, fish)) - bar);
            }
            double pct = 100.0 * inside / n; oks[job] = eye.Learned > 0 && missed + wrong < n / 25 && pct > 85;
            lines[job] = string.Format(CultureInfo.InvariantCulture, "{0} bar {1:0.000} look {2}: learned width {3:0.000}, inside {4:0.0}%, off-center {5:0.000}, missed {6}, misread {7}", oks[job] ? "PASS" : "FAIL", width, job % looks + 1, eye.Width, pct, off / n, missed, wrong);
        });
        foreach (string l in lines) log.AppendLine(l);
        foreach (bool ok in oks) pass &= ok;

        using (Bitmap blank = new Bitmap(RodEye.BaseW, RodEye.BaseH, PixelFormat.Format32bppRgb))
        using (Graphics g = Graphics.FromImage(blank))
        {
            bool ok = !RodEye.HintShown(Frame.FromBitmap(blank)); g.Clear(Color.White); ok &= !RodEye.HintShown(Frame.FromBitmap(blank));
            pass &= ok; log.AppendLine((ok ? "PASS" : "FAIL") + " black and all-white scenes show no reel");
        }
        foreach (Point at in new Point[] { new Point(200, 150), new Point(700, 420), new Point(1000, 600) })
            using (Bitmap b = new Bitmap(1152, 712, PixelFormat.Format32bppRgb))
            using (Graphics g = Graphics.FromImage(b))
            using (Font f = new Font("Arial", 22, FontStyle.Bold))
            {
                g.Clear(Color.FromArgb(60, 130, 170)); Point p;
                g.FillRectangle(Brushes.White, 100, 60, 700, 300); g.DrawString("FISCHMAS 2026", f, Brushes.White, 820, 400);
                bool none = !Detector.Shake(Frame.FromBitmap(b), 1009, out p);
                using (Brush dark = new SolidBrush(Color.FromArgb(130, 0, 0, 0))) g.FillEllipse(dark, at.X - 60, at.Y - 60, 120, 120);
                Detector.DrawLetters(b, at);
                bool hit = Detector.Shake(Frame.FromBitmap(b), 1009, out p) && Math.Abs(p.X - at.X) < 4 && Math.Abs(p.Y - at.Y) < 4;
                pass &= hit && none; log.AppendLine((hit && none ? "PASS" : "FAIL") + " shake button at " + at + " found at " + p);
            }
        Application.EnableVisualStyles();
        using (MainForm m = new MainForm())
        {
            m.Opacity = 0; m.ShowInTaskbar = false; m.Show(); Application.DoEvents();
            using (Bitmap b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(Point.Empty, m.Size)); b.Save(Path.Combine(dir, "ui.png")); }
        }
        bool same = Worker.Continued(0.73, 0.7) && Worker.Continued(0.99, 0.3), fresh = !Worker.Continued(0.2, 0.7) && !Worker.Continued(0.35, 1.5) && !Worker.Continued(0.8, 3);
        pass &= same && fresh; log.AppendLine((same && fresh ? "PASS" : "FAIL") + " a reel that was out of sight for a moment counts once");
        log.AppendLine(pass ? "ALL PASSED" : "SOME FAILED");
        File.WriteAllText(Path.Combine(dir, "selftest.txt"), log.ToString());
        return pass ? 0 : 1;
    }
}
