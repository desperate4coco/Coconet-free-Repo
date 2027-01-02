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
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Coconet")]
[assembly: AssemblyVersion("2.1.6.0")]

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint which);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); // for "Do it for me" only
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern short VkKeyScan(char c);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk); // asks about the four hotkeys, and whether Ctrl, Alt or the Windows key is held with them; no other key is ever looked at
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr how); // so that a second screen with another scaling is seen pixel by pixel too
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int what); // whether the left and right mouse buttons are swapped in Windows

    public static IntPtr Exact() { try { return SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { return IntPtr.Zero; } } // older Windows cannot do this
    public static void Usual(IntPtr was) { if (was != IntPtr.Zero) SetThreadDpiAwarenessContext(was); }
    public static bool ForceSwapped; // testing only
    // Windows swaps the buttons for people who set it up that way, clicks made by programs included. The game wants the main button either way.
    public static uint Button(uint flag) { if (GetSystemMetrics(23) == 0 && !ForceSwapped) return flag; switch (flag) { case 2: return 8; case 4: return 16; case 8: return 2; case 16: return 4; } return flag; }
    [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size); // colors this app's own title bar

    // Windows 10 only knows the dark title bar; Windows 11 also takes the exact colors.
    public static void PaintTitle(IntPtr h, Color back, Color text)
    {
        int dark = 1, b = ColorTranslator.ToWin32(back), t = ColorTranslator.ToWin32(text);
        try { DwmSetWindowAttribute(h, 20, ref dark, 4); DwmSetWindowAttribute(h, 35, ref b, 4); DwmSetWindowAttribute(h, 36, ref t, 4); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
    }
}

// Kept readable on purpose: settings.ini keys and the license check look these fields up by name, so the obfuscator must never rename them.
[System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
class Config
{
    // Regions are fractions of the game window: left, top, right, bottom.
    public double ReelL = 0.2974, ReelT = 0.8355, ReelR = 0.7026, ReelB = 0.8712;
    public double ShakeL = 0.08, ShakeT = 0.08, ShakeR = 0.92, ShakeB = 0.90;
    public int FastExtraMs = 0, ShakePauseMs = 20, InputDelayMs = 52;
    public int BiteTimeoutSec = 40, RecastMs = 0, AutoStopMin = 60, RodSlot = 1, EquipSec = 5, ReportMin = 30, WinX = 0, WinY = 0, WinW = 0, WinH = 0;
    public string CastMode = "Regular", ShakeMode = "Click", ActionKey = "Shift", Updates = "On", Discord = "On", Recharge = "Off", Webhook = "", StartKey = "P", RestartKey = "L", CalibrateKey = "F7", QuitKey = "F8", Calibration = "Automatic", Shrink = "On", Passive = "Off", Harpoon = "Off", Delay = "Automatic", AutoStop = ""; public int Lag = 0; // Lag: the delay measured on this PC, in ms // Automatic: the game's own layout. Manual: the boxes drawn by hand


    public bool Appraises { get { return false; } } public bool Enchanting { get { return false; } }
    static string FilePath { get { return Path.Combine(Application.StartupPath, "settings.ini"); } }

    public static Config Load()
    {
        Config c = new Config();
        if (!File.Exists(FilePath)) { c.AutoStop = "Off"; return c; }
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
        if (c.AutoStop == "") c.AutoStop = c.AutoStopMin > 0 && c.AutoStopMin != 60 ? "On" : "Off"; // from an older version: only a time the player picked stays on (60 was the usual, 0 meant never)
        if (c.AutoStopMin < 1) c.AutoStopMin = 60;
        return c;
    }

    public void Save()
    {
        List<string> lines = new List<string>();
        foreach (FieldInfo f in typeof(Config).GetFields(BindingFlags.Public | BindingFlags.Instance))
            lines.Add(f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
        File.WriteAllLines(FilePath, lines.ToArray());
    }

    static readonly Config Usual = new Config();
    public bool ByHand { get { return Calibration == "Manual"; } }
    public Rectangle Reel(Rectangle g)
    {
        if (ByHand) return Sub(g, ReelL, ReelT, ReelR, ReelB);
        // Measured in the game at eight window shapes from 1100x900 to 1900x800: the panel's size goes with the width, its place with the height, less a fixed bit.
        Rectangle r = Sub(g, Usual.ReelL, Usual.ReelT, Usual.ReelR, Usual.ReelB); r.Y = g.Y + (int)Math.Round(0.8825 * g.Height - 0.01483 * g.Width - 19); r.Height = Math.Max(4, (int)Math.Round(0.01876 * g.Width)); return r;
    }
    public Rectangle Shake(Rectangle g) { Config c = ByHand ? this : Usual; return Sub(g, c.ShakeL, c.ShakeT, c.ShakeR, c.ShakeB); }
    static Rectangle Sub(Rectangle g, double l, double t, double r, double b)
    {
        return new Rectangle(g.X + (int)(g.Width * l), g.Y + (int)(g.Height * t),
            Math.Max(8, (int)(g.Width * (r - l))), Math.Max(4, (int)(g.Height * (b - t))));
    }
}

// The keys that work the app. Windows' own hotkeys would take a letter away from every other program, so these are only looked at.
static class Hotkey
{
    public static readonly string[] Fields = { "StartKey", "RestartKey", "CalibrateKey", "QuitKey" }; // the first one starts and stops
    static FieldInfo Field(int i) { return typeof(Config).GetField(Fields[i]); }

    public static Keys Of(Config c, int i)
    {
        Keys k; string name = (string)Field(i).GetValue(c); if (Enum.TryParse(name, true, out k) && Fits(k)) return k;
        Enum.TryParse((string)Field(i).GetValue(new Config()), out k); return k; // the settings file was changed by hand
    }
    public static string Name(Keys k)
    {
        if (k == Keys.PageUp) return "Page Up"; if (k == Keys.PageDown) return "Page Down"; if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (k - Keys.NumPad0); return k.ToString();
    }
    public static bool Letter(Keys k) { return k >= Keys.A && k <= Keys.Z; }
    static bool Fits(Keys k) { return Letter(k) && "WASDFJKEQR".IndexOf((char)k) < 0 || k >= Keys.F1 && k <= Keys.F12 || k == Keys.Insert || k == Keys.Delete || k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown || k >= Keys.NumPad0 && k <= Keys.NumPad9; }

    // Empty when the key can be used, or else what is wrong with it.
    public static string Wrong(Config c, int i, Keys k)
    {
        if (!Fits(k)) return "Can't use that";
        for (int o = 0; o < 4; o++) if (o != i && Of(c, o) == k) return "Already used";
        return "";
    }
    // Up to 2.0 the second key stopped the macro. Someone who changed the keys back then may already use L for something else.
    public static void Tidy(Config c) { foreach (Keys k in new Keys[] { Of(c, 1), Keys.L, Keys.O, Keys.Insert, Keys.Home }) if (Wrong(c, 1, k) == "") { Set(c, 1, k); return; } }
    public static void Set(Config c, int i, Keys k) { Field(i).SetValue(c, k.ToString()); }
    public static bool Down(Keys k) { return Native.GetAsyncKeyState((int)k) != 0; } // held now, or tapped since the last look
    public static bool WithOthers { get { return Native.GetAsyncKeyState(0x11) < 0 || Native.GetAsyncKeyState(0x12) < 0 || Native.GetAsyncKeyState(0x5B) < 0 || Native.GetAsyncKeyState(0x5C) < 0; } }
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
        IntPtr was = Native.Exact(); try { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size); } finally { Native.Usual(was); }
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

    // In a small window with the camera far away the meter is only two or three pixels wide: one black stripe, too thin to tell how full
    // it is. It still shows that the game took the press, as long as it was not there just before.
    public static bool Thin(Frame before, Frame f, double k, out int at)
    {
        at = -99; if (before == null || before.W != f.W || before.H != f.H) return false;
        int minLen = Math.Max(22, (int)(36 * k)); int[] len = new int[f.W], low = new int[f.W];
        for (int x = 0; x < f.W; x++)
        {
            int run = 0, old = 0;
            for (int y = 0; y <= f.H; y++)
            {
                if (y < f.H && Black(f.Px[y * f.W + x])) { run++; if (Black(before.Px[y * f.W + x])) old++; continue; }
                if (run >= minLen && run > len[x] && old < run / 4) { len[x] = run; low[x] = y; }
                run = old = 0;
            }
        }
        int best = 0;
        for (int x = 2; x < f.W - 2; x++)
        {
            if (len[x] <= best || len[x - 1] > 0 && Math.Abs(len[x - 1] - len[x]) <= 4) continue;
            int end = x; while (end + 1 < f.W && len[end + 1] > 0 && Math.Abs(len[end + 1] - len[x]) <= 4 && Math.Abs(low[end + 1] - low[x]) <= 3) end++;
            if (end - x > 4 || end + 2 >= f.W) continue; // wider than that, its two lines can be read
            int dark = 0; for (int y = low[x] - len[x]; y < low[x]; y++) { if (Black(f.Px[y * f.W + x - 2])) dark++; if (Black(f.Px[y * f.W + end + 2])) dark++; }
            if (dark > len[x] / 4) continue;
            best = len[x]; at = x;
        }
        return best > 0;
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
    public static bool HintShown(Frame f) { return HintShown(f, 185) || HintShown(f, 225) || f.W != BaseW && (HintShown(f, 185, 0, 0, 0, true, true) || HintShown(f, 225, 0, 0, 0, true, true)); } // the stricter one for bright daylight water

    // In a smaller window the panel shrinks, but its text keeps its size and only stays centered on the same spot.
    static bool sameSize; // which of the two was seen last
    static int HX(int x, double k, bool same) { return same ? R(BaseW / 2.0 * k) + HintX - BaseW / 2 + x : R((HintX + x) * k); } // only the first letters are looked for; the whole text is what is centered
    static int HY(int y, double k, bool same) { return same ? R((HintY + Hint.Length / 2.0) * k - Hint.Length / 2.0) + y : R((HintY + y) * k); }

    // Looks for the same text a few pixels off, in a picture that is "more" pixels bigger on every side than the reel region.
    public static bool FindHint(Frame f, int more, out Point off)
    {
        for (int d = 0; d <= more; d++) for (int dy = -d; dy <= d; dy += Math.Max(1, 2 * d)) for (int dx = -Math.Min(3, more); dx <= Math.Min(3, more); dx++)
                    if (HintShown(f, 185, more, more + dx, more + dy) || HintShown(f, 225, more, more + dx, more + dy)) { off = new Point(dx, dy); return true; }
        off = Point.Empty; return false;
    }

    static int[][] letters;
    // Where the text went when something shoved the panel, in a picture that is mx and my pixels bigger on each side than the reel region.
    // Looks around the last place first. Nearly every spot is ruled out after a few pixels, so this takes no time.
    public static bool Follow(Frame f, int mx, int my, Point last, out Point off) { return Follow(f, mx, my, last, out off, false) || Follow(f, mx, my, last, out off, true); }
    static bool Follow(Frame f, int mx, int my, Point last, out Point off, bool loose)
    {
        double k = (f.W - 2 * mx) / (double)BaseW;
        if (letters == null) { List<int[]> l = new List<int[]>(); for (int y = 0; y < Hint.Length; y++) for (int x = 0; x < Hint[0].Length; x++) if (Hint[y][x] == '#') l.Add(new int[] { x, y }); Random r = new Random(1); letters = l.OrderBy(q => r.Next()).ToArray(); }
        double best = double.MaxValue; off = Point.Empty; bool found = false;
        for (int dy = -my; dy <= my; dy++) for (int dx = -mx; dx <= mx; dx++)
            {
                double far = Math.Abs(dx - last.X) + Math.Abs(dy - last.Y); if (far >= best) continue; int miss = 0;
                foreach (int[] q in letters)
                {
                    int px = HX(q[0], k, sameSize) + mx + dx, py = HY(q[1], k, sameSize) + my + dy;
                    if (!White(f, px, py, 185) && (!loose && (k == 1 || sameSize) || !White(f, px - 1, py, 185) && !White(f, px + 1, py, 185) && !White(f, px, py - 1, 185) && !White(f, px, py + 1, 185)) && ++miss > letters.Length * 0.12) break;
                }
                if (miss > letters.Length * 0.12) continue; int glare = 0, bare = 0;
                for (int y = 0; y < Hint.Length; y++) for (int x = 0; x < Hint[0].Length; x++) if (Hint[y][x] != '#') { bare++; if (White(f, HX(x, k, sameSize) + mx + dx, HY(y, k, sameSize) + my + dy, 185)) glare++; }
                if (glare < bare * 0.35) { best = far; off = new Point(dx, dy); found = true; }
            }
        return found;
    }

    static bool HintShown(Frame f, int level, int more = 0, int ox = 0, int oy = 0)
    {
        if (f.W - 2 * more == BaseW) return HintShown(f, level, more, ox, oy, false);
        bool first = sameSize; if (HintShown(f, level, more, ox, oy, first)) return true;
        if (!HintShown(f, level, more, ox, oy, !first)) return false; sameSize = !first; return true;
    }
    static bool HintShown(Frame f, int level, int more, int ox, int oy, bool same, bool loose = false) // loose: it may be a part of a pixel off
    {
        double k = (f.W - 2 * more) / (double)BaseW; int on = 0, lit = 0, off = 0, glare = 0;
        for (int y = 0; y < Hint.Length; y++)
            for (int x = 0; x < Hint[0].Length; x++)
            {
                int px = HX(x, k, same) + ox, py = HY(y, k, same) + oy;
                bool white = White(f, px, py, level);
                if (Hint[y][x] == '#')
                {
                    on++;
                    if (white || k != 1 && (!same || loose) && (White(f, px - 1, py, level) || White(f, px + 1, py, level) || White(f, px, py - 1, level) || White(f, px, py + 1, level))) lit++;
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

    // A bite or a flash can hide a reel for a moment, and a slow start can miss its beginning. The fish and the bar are then
    // anywhere, and learning them as if they sat in the middle would go wrong. What the last good reel showed still finds them.
    // False for a reel that has only just opened: that one is learned as usual.
    public bool Resume(Frame f, RodEye was)
    {
        if (was == null || was == this || was.look == null || Learned > 0 || was.w != f.W || Art || was.Art || Patterned || was.lined) return false;
        int half; double middle = CenterBox(f, out half); float[] old = look; look = (float[])was.look.Clone(); marker = was.marker;
        double here = LookCost(w / 2, 0), best = 1e9; int at = w / 2; List<double> all = new List<double>();
        for (int x = R(3 * k); x < w - R(3 * k); x++) { double c = LookCost(x, 0); all.Add(c); if (c < best) { best = c; at = x; } }
        all.Sort(); bool begun = best < 8 && best < 0.35 * all[all.Count / 4] && here > 15;
        if (!begun && here < 8)
        {
            // The fish is in the middle, as at the start. The bar tells the two apart.
            int hide = marker + R(4 * k); Edges(at - hide, at + hide); double top; int bw = R(was.fullWidth * w), left = BestAt(bw, 0.5, w, out top);
            begun = left >= 0 && Math.Abs(left + bw / 2.0 - w / 2.0) > 0.04 * w && top > 20 && middle < 0.3 * top;
        }
        if (!begun) { look = old; return false; }
        Width = fullWidth = was.fullWidth; widths.Add(Width); Learned = 10; lastFish = (at + 0.5) / w; vFish = vBar = 0; lostFish = 0; lastBar = 0.5; lostBar = 40;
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
    double lastT = -1, fish, vFish, prevFish, half = 0.15, startMid, freshT, wasL, wasR; bool moving; public static bool SeeRepeats = true; // testing only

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

    void Move(double from, double to, double delay, double accel, ref double x, ref double v, bool walls = false)
    {
        const double h = 0.004;
        for (double t = from; t < to; t += h)
        {
            double dt = Math.Min(h, to - t), a = Input(t - delay) * accel;
            x += v * dt + a * dt * dt / 2; v += a * dt;
            // A bar resting against the end of the track has no speed. Believing it still drifts would make every press look better a moment later.
            if (walls) { if (x < half + 0.008 && v < 0) { v = 0; x = Math.Max(x, half); } else if (x > 1 - half - 0.008 && v > 0) { v = 0; x = Math.Min(x, 1 - half); } }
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

    double second, vSecond, prevSecond, secondAt = -1; bool two;
    static double Out(double off, double half) { double q = off / half; return q < 0.85 ? 0 : q < 1.1 ? (q - 0.85) / 0.25 : 1; }
    // With two fish: both on the bar counts double, one is still better than none. Too far apart for the bar, the nearer one is enough.
    double Pair(double p, double a, double b)
    {
        double o1 = Out(Math.Abs(a - p), half), o2 = Out(Math.Abs(b - p), half), goal = Math.Abs(a - b) < 1.9 * half ? (a + b) / 2 : Math.Abs(a - p) < Math.Abs(b - p) ? a : b;
        return o1 * o2 + 0.5 * (o1 + o2 - 2 * o1 * o2) + Center * 4 * Math.Abs(Math.Max(half, Math.Min(1 - half, goal)) - p);
    }

    bool pressed; double edgeAt = -9; // the button itself, for rods where the clicks matter too

    // flip: holding moves the bar left. wish: what the rod's mini game asks for.
    public bool Hold(Seen s, double seenAt, double now, int delayMs, Wish wish = null, bool flip = false)
    {
        double delay = delayMs / 1000.0, mid = s.BarMid;
        if (s.Bar) half = (s.BarR - s.BarL) / 2;
        // A slow PC draws the game less often than this looks at it. The same picture again says nothing new: it does not mean that things stopped.
        bool same = SeeRepeats && lastT >= 0 && moving && s.Bar && s.Fish && s.BarL == wasL && s.BarR == wasR && s.FishX == prevFish && seenAt - freshT < 0.12;
        if (lastT < 0)
        {
            if (!s.Bar) return false;
            for (int i = 0; i < bars.Length; i++) bars[i] = mid;
            fish = prevFish = s.FishX; startMid = mid;
        }
        else
        {
            double dt = Math.Max(0.004, seenAt - lastT), since = Math.Max(0.004, seenAt - freshT);
            if (s.Bar && Math.Abs(mid - startMid) > 0.006) moving = true;
            for (int i = 0; i < bars.Length; i++)
            {
                if (!moving) { bars[i] = startMid; speeds[i] = 0; continue; } // the bar is frozen as a reel opens
                Move(lastT, seenAt, delay, Accels[i], ref bars[i], ref speeds[i]); if (same) continue;
                double miss = s.Bar ? mid - bars[i] : 0;
                bool wall = bars[i] - half < 0.01 || bars[i] + half > 0.99 || s.Bar && (mid - half < 0.01 || mid + half > 0.99);
                if (s.Bar && !wall) barMiss[i] = barMiss[i] * 0.995 + Math.Min(miss * miss, 1e-4);
                bars[i] += 0.6 * miss; speeds[i] += 0.18 * miss / since;
                if (bars[i] - half < 0.008 && speeds[i] < 0 || bars[i] + half > 0.992 && speeds[i] > 0) speeds[i] = 0;
            }

            if (same) { fish = Drift(fish, vFish, Slow, dt); vFish *= Math.Exp(-Slow * dt); }
            else if (s.Fish)
            {
                double slowNow = Slow, next = Drift(fish, vFish, slowNow, dt), miss = s.FishX - next;
                vFish *= Math.Exp(-slowNow * dt);
                fish = next + 0.7 * miss;
                // A fish that darts changes speed at once, so trust the newest movement straight away.
                if (Math.Abs(miss) > 0.0025) vFish += 0.7 * ((s.FishX - prevFish) / since - vFish);
                else vFish += 0.2 * miss / since;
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
        two = wish != null && wish.Second >= 0;
        if (two) // the second fish is followed the same way
        {
            double since2 = Math.Max(0.004, seenAt - secondAt); if (secondAt < 0 || since2 > 0.5) { second = prevSecond = wish.Second; vSecond = 0; secondAt = seenAt; }
            else if (wish.Second != prevSecond || since2 > 0.1)
            {
                double next = Drift(second, vSecond, Slow, since2), miss = wish.Second - next; vSecond *= Math.Exp(-Slow * since2); second = next + 0.7 * miss;
                if (Math.Abs(miss) > 0.0025) vSecond += 0.7 * ((wish.Second - prevSecond) / since2 - vSecond); else vSecond += 0.2 * miss / since2; prevSecond = wish.Second; secondAt = seenAt;
            }
        }
        lastT = seenAt; if (!same) { freshT = seenAt; wasL = s.BarL; wasR = s.BarR; }

        int m = Least(barMiss); double accel = Accels[m], slow = Slow, land = now + delay, x = bars[m], v = speeds[m];
        if (moving) Move(seenAt, land, delay, accel, ref x, ref v, true);
        bool hold; PressAt = -1;
        if (wish != null && wish.Beats != null) hold = PlanBeats(x, v, accel, slow, land, seenAt, now, delay, wish, flip);
        else if (wish != null && wish.Limited) hold = PlanClicks(x, v, accel, slow, land, seenAt, now, wish, flip);
        else if (Falls(wish, land) || wish != null && wish.Notes) hold = PlanNotes(x, v, accel, slow, land - seenAt, wish, land) != flip;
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
            if (g[3] > 0 && g.Length > 4) // a falling note: be under it a little before and after it lands, and not just with the very edge
            {
                if (t < g[0] - 0.06 || t - step > g[0] + 0.04) continue; double deep = half * g[4], edge = half * 0.85;
                cost += g[3] * step / 0.1 * (off > edge ? Math.Min(1.6, 1 + (off - edge) * 4) : off > deep ? 0.12 * (off - deep) / (edge - deep) : 0);
            }
            else if (g[3] > 0) { double reach = half * 0.8 + g[2]; if (g[0] >= t - step && g[0] < t && off > reach) cost += g[3] * Math.Min(1, 0.5 + (off - reach) * 4); }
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

    static bool Falls(Wish wish, double land) { if (wish != null) foreach (double[] g in wish.Targets) if (g.Length > 4 && g[3] > 0 && g[0] > land - 0.05) return true; return false; }

    // How bad it is to have the bar's middle this far from a landing note. 1 is a clean miss.
    static double Miss(double off, double half)
    {
        double q = off / half; return q < 0.55 ? 0 : q < 0.85 ? 0.04 * (q - 0.55) / 0.3 : q < 1.05 ? 0.04 + 0.96 * (q - 0.85) / 0.2 : 1 + 2 * (off - half * 1.05); // out of reach or not, closer is better: the landing time may be off a little
    }

    public static double Early = 0.12, Sure = 0.75, Rest = 0.4; // be there this long before a note lands; plan as if the bar were this much slower than it is
    public double[] Best = new double[5], Other = new double[5], State = new double[5]; // the plan it settled on, for testing
    const double Tick = 0.02, NoteWorth = 100, Least1 = 0.017; // Least1: about how long until the next look
    static readonly double[] D1 = { Least1, 0.04, 0.09, 0.15, 0.22, 0.31, 0.42, 0.55, 0.7, 0.9, 1.2 }, D2 = { 0.06, 0.13, 0.22, 0.33, 0.46, 0.62, 0.85 }, D3 = { 0.08, 0.18, 0.31, 0.47, 0.7 };

    // For rods with falling notes: tries out hundreds of ways to hold and let go over the time all notes in sight need to land, then
    // fine-tunes the best few. A missed note costs far more than any time off the fish, so the fish only decides between paths that
    // catch the same notes.
    bool PlanNotes(double x, double v, double accel, double slow, double ahead, Wish wish, double land)
    {
        double last = 0; foreach (double[] g in wish.Targets) last = Math.Max(last, g[0] - land); int steps = (int)(Math.Min(1.9, Math.Max(0.5, last + 0.12)) / Tick); double push = accel * Sure;
        double[] goal = new double[steps], fade = new double[steps]; List<double[]>[] due = new List<double[]>[steps];
        for (int i = 0; i < steps; i++)
        {
            double t = (i + 1) * Tick; double at = Drift(fish, vFish, slow, ahead + t); goal[i] = Math.Max(half, Math.Min(1 - half, Math.Max(at - 0.6 * half, Math.Min(at + 0.6 * half, 0.5)))); fade[i] = Tick * Math.Exp(-t / 0.6);
            foreach (double[] g in wish.Targets)
            {
                double u = land + t - g[0]; if (g[3] <= 0 || u <= -Early || u >= 0.05) continue;
                if (due[i] == null) due[i] = new List<double[]>(); due[i].Add(new double[] { g[1], NoteWorth * g[3] / 120 * (u < -0.05 ? 0.25 : 1) * Tick / 0.1 });
            }
        }
        // The best plan that holds right now against the best plan that lets go right now. Comparing just those two keeps it from
        // putting off a move look after look until the note is out of reach.
        double[] hold = Search(1, push, x, v, goal, fade, due), free = Search(-1, push, x, v, goal, fade, due);
        Best = hold[0] < free[0] ? hold : free; Other = hold[0] < free[0] ? free : hold; State = new double[] { x, v, half, push, land }; if (Math.Abs(hold[0] - free[0]) < 1e-9) return pressed; return hold[0] < free[0];
    }

    double[] Search(int first, double push, double x, double v, double[] goal, double[] fade, List<double[]>[] due)
    {
        List<double[]> top = new List<double[]>(); const int keep = 6; // cost, first push, then the three moments it turns around
        foreach (double a in D1) foreach (double b in D2) foreach (double c in D3) Try(top, keep, x, v, first * push, a, a + b, a + b + c, goal, fade, due);
        for (double by = 0.04; by > 0.004; by /= 2)
            foreach (double[] q in top.ToArray()) for (int n = 0; n < 3; n++) for (int way = -1; way <= 1; way += 2)
                    { double[] m = { q[2], q[3], q[4] }; for (int k = n; k < 3; k++) m[k] = Math.Max(k == 0 ? Least1 : m[k - 1], m[k] + way * by); Try(top, keep, x, v, q[1], m[0], m[1], m[2], goal, fade, due); }
        return top[0];
    }
    void Try(List<double[]> top, int keep, double x, double v, double push, double m1, double m2, double m3, double[] goal, double[] fade, List<double[]>[] due)
    {
        double cost = 0, limit = top.Count < keep ? double.MaxValue : top[top.Count - 1][0], from = 0; int turns = 0;
        for (int i = 0; i < goal.Length; i++)
        {
            from = i * Tick; double to = from + Tick; // a turn in the middle of a step counts for exactly its share of it
            while (from < to - 1e-9)
            {
                double turn = turns == 0 ? m1 : turns == 1 ? m2 : turns == 2 ? m3 : 1e9; if (turn <= from + 1e-9) { turns++; continue; }
                double dt = Math.Min(to, turn) - from, a = (turns & 1) == 0 ? push : -push; x += v * dt + a * dt * dt / 2; v += a * dt; from += dt;
                if (x < half) { x = half; if (v < 0) v = 0; } else if (x > 1 - half) { x = 1 - half; if (v > 0) v = 0; }
            }
            double off = Math.Abs(goal[i] - x), q = off / half; cost += fade[i] * (off * 2 + (q < 0.85 ? 0 : q < 1.15 ? (q - 0.85) / 0.3 : 1));
            if (due[i] != null) foreach (double[] g in due[i]) cost += g[1] * Miss(Math.Abs(g[0] - x), half); if (cost >= limit) return;
        }
        cost += Rest * Math.Abs(x - 0.5); if (cost >= limit) return; // the next note can come anywhere: the middle is the best place to wait
        int at = top.Count; while (at > 0 && top[at - 1][0] > cost) at--; top.Insert(at, new double[] { cost, push, m1, m2, m3 }); if (top.Count > keep) top.RemoveAt(keep);
    }

    // Where the middle of the bar should be to also cover a stretch beside the fish. The fish comes first: it always stays well on the bar.
    public const double Reach = 0.5; // further out, a fish that darts the other way slips off
    double Lean(Wish wish, double at) { return Lean(wish.LeanFrom, wish.LeanTo, at, half); }
    public static double Lean(double from, double to, double at, double half)
    {
        double low = to - half, high = from + half, goal = low > high ? (from + to) / 2 : Math.Max(low, Math.Min(high, at));
        goal = Math.Max(at - Reach * half, Math.Min(at + Reach * half, goal)); return Math.Max(half, Math.Min(1 - half, goal));
    }

    bool Plan(double x, double v, double accel, double slow, double ahead, Wish wish, double land)
    {
        const double step = 0.0125; double far = Horizon;
        bool lean = wish != null && wish.LeanFrom >= 0;
        if (wish != null) foreach (double[] g in wish.Targets) far = Math.Max(far, Math.Min(1.3, g[0] - land + 0.1));
        int steps = (int)(far / step);
        double[] path = new double[steps], weight = new double[steps], path2 = new double[steps];
        for (int i = 0; i < steps; i++) { path[i] = Drift(fish, vFish, slow, ahead + (i + 1) * step); weight[i] = Math.Exp(-(i + 1) * step / Fade); if (two) path2[i] = Drift(second, vSecond, slow, ahead + (i + 1) * step); }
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
                        double goal = Math.Max(half, Math.Min(1 - half, path[i])), off = Math.Abs(goal - p), q = off / half, aim = lean ? Math.Abs(Lean(wish, path[i]) - p) : off;
                        cost += weight[i] * (two ? Pair(p, path[i], path2[i]) : Center * aim * 10 + (q < 0.85 ? 0 : q < 1.15 ? (q - 0.85) / 0.3 : 1));
                        if (wish != null && wish.Targets.Count > 0) cost += Wanted(wish, land + t + step, step, p);
                    }
                    if (cost < best) { best = cost; hold = sign > 0; }
                }
        return hold;
    }
}

// Measures how long a click takes to show on this PC. A fast one needs about 50 ms, a slow laptop can need well over 100, and steering
// with the wrong number always comes too early or too late. For each possible delay it works out how the bar should have moved after the
// clicks that were sent, and the one that keeps matching what is seen is the right one.
class LagMeter
{
    static readonly double[] Delays = { 0.028, 0.04, 0.052, 0.064, 0.078, 0.094, 0.112, 0.132, 0.155, 0.18, 0.21 }, Accels = { 0.7, 0.85, 1.0, 1.2, 1.4, 1.65, 2.0, 2.5 };
    readonly double[,] x = new double[Delays.Length, Accels.Length], v = new double[Delays.Length, Accels.Length], miss = new double[Delays.Length, Accels.Length];
    readonly List<double[]> sent = new List<double[]>(); double lastT = -1, first, prev; bool moving; int looks, turns, settled; double way;
    public double Seconds = 0.052; // Up to about 50 ms nothing changes. Beyond that, timed clicks use what was measured; steering does best with a bit more, as the picture is old already.
    public int Taps { get { return Known ? 52 + Math.Max(0, (int)Math.Round(Seconds * 1000 - 55)) : 52; } }
    public int Ms { get { return Known ? 52 + Math.Max(0, (int)Math.Round(Seconds * 1300 - 62)) : 52; } }
    public bool Known; // it has been measured, not just assumed

    public void Fresh() { lastT = -1; moving = false; sent.Clear(); way = 0; } // another reel: what was measured stays
    public void Sent(double t, bool right) { double w = right ? 1 : -1; if (w != way) { way = w; turns++; } sent.Add(new double[] { t, w }); if (sent.Count > 400) sent.RemoveRange(0, 150); }
    double Input(double t) { for (int i = sent.Count - 1; i >= 0; i--) if (sent[i][0] <= t) return sent[i][1]; return 0; }

    public void Look(double t, double mid, double half)
    {
        if (lastT < 0 || t - lastT > 0.35) { for (int d = 0; d < Delays.Length; d++) for (int a = 0; a < Accels.Length; a++) { x[d, a] = mid; v[d, a] = lastT < 0 ? 0 : (mid - prev) / Math.Max(0.01, t - lastT); } if (lastT < 0) first = mid; lastT = t; prev = mid; return; }
        double dt = t - lastT; if (dt < 0.002 || mid == prev && dt < 0.12) return; if (Math.Abs(mid - first) > 0.006) moving = true;
        if (!moving) { lastT = t; prev = mid; return; }
        bool wall = mid - half < 0.012 || mid + half > 0.988; int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.004)); double h = dt / steps;
        for (int d = 0; d < Delays.Length; d++)
        {
            double[] push = new double[steps]; for (int i = 0; i < steps; i++) push[i] = Input(lastT + (i + 0.5) * h - Delays[d]);
            for (int a = 0; a < Accels.Length; a++)
            {
                double p = x[d, a], u = v[d, a]; for (int i = 0; i < steps; i++) { double c = push[i] * Accels[a]; p += u * h + c * h * h / 2; u += c * h; }
                double off = mid - p; if (!wall) miss[d, a] = miss[d, a] * 0.997 + Math.Min(off * off, 4e-4);
                p += 0.6 * off; u += 0.18 * off / Math.Max(dt, 0.012); if (p - half < 0.008 && u < 0 || p + half > 0.992 && u > 0) u = 0; x[d, a] = p; v[d, a] = u;
            }
        }
        lastT = t; prev = mid; if (wall) return; looks++;
        if (looks < 90 || turns < 12) return;
        double[] all = new double[Delays.Length]; int best = 0, now = 0; for (int d = 0; d < Delays.Length; d++) { all[d] = double.MaxValue; for (int a = 0; a < Accels.Length; a++) all[d] = Math.Min(all[d], miss[d, a]); if (all[d] < all[best]) best = d; if (Math.Abs(Delays[d] - Seconds) < Math.Abs(Delays[now] - Seconds)) now = d; }
        if (++settled >= 40) Known = true; if (best != now && all[best] > all[now] * (Known ? 0.85 : 0.97)) return; // once it is known, only a clear difference counts
        double to = Delays[best];
        if (best > 0 && best < Delays.Length - 1) { double l = all[best - 1] - all[best], r = all[best + 1] - all[best]; if (l + r > 0) to += l > r ? (Delays[best + 1] - to) * 0.5 * (l - r) / Math.Max(l, 1e-12) : (Delays[best - 1] - to) * 0.5 * (r - l) / Math.Max(r, 1e-12); }
        Seconds += (to - Seconds) * (Known ? 0.05 : 0.3);
    }
}
partial class Worker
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
    public Action<double[], View, Wish> Peek; public Action<double, string> PeekGame; // testing only: what was seen and done
    public List<double[]> Trace; // testing only: time, fish, bar left, bar right, holding
    bool down;
    Thread thread;
    readonly Stopwatch clock = Stopwatch.StartNew();

    public void Start(bool watchOnly)
    {
        if (Running || (thread != null && thread.IsAlive)) return;
        WatchOnly = watchOnly; Running = true; if (!Meter.Known && Cfg.Lag >= 25 && Cfg.Lag <= 220) { Meter.Seconds = Cfg.Lag / 1000.0; Meter.Known = true; } meterWorks = thin = refillOff = false; refillFails = 0; powerAt = -99; Power = -1; PowerSaid = "-";
        thread = new Thread(Run); thread.IsBackground = true; thread.Priority = ThreadPriority.AboveNormal; /* it hardly uses the processor, but must not be kept waiting on a busy one */ thread.Start();
    }

    public void Stop()
    {
        Running = false;
        if (thread != null) thread.Join(1500);
        Mouse(false);
    }

    double Now { get { return clock.Elapsed.TotalSeconds; } }
    public readonly LagMeter Meter = new LagMeter(); // how long a click takes to show here
    int Steer { get { return Cfg.Delay == "Manual" ? Cfg.InputDelayMs : Meter.Ms; } }
    int Taps { get { return Cfg.Delay == "Manual" ? Cfg.InputDelayMs : Meter.Taps; } }

    public static bool GameRect(IntPtr h, out Rectangle r)
    {
        Native.RECT c; Native.POINT p = new Native.POINT(); r = Rectangle.Empty;
        if (h == IntPtr.Zero || !Native.GetClientRect(h, out c) || !Native.ClientToScreen(h, ref p)) return false;
        r = new Rectangle(p.X, p.Y, c.R, c.B);
        return r.Width > 300 && r.Height > 200;
    }

    public static bool Focused(out Rectangle r)
    {
        IntPtr h = Native.GetForegroundWindow();
        StringBuilder s = new StringBuilder(64);
        Native.GetWindowText(h, s, 64);
        r = Rectangle.Empty;
        if (s.ToString() != "Roblox") return false; IntPtr was = Native.Exact(); try { return GameRect(h, out r); } finally { Native.Usual(was); }
    }

    void Mouse(bool press)
    {
        Rectangle r;
        if (press == down || (press && !Focused(out r))) return;
        down = press;
        Native.mouse_event(Native.Button(press ? 2u : 4u), 0, 0, 0, UIntPtr.Zero);
    }

    static void MoveTo(int x, int y)
    {
        IntPtr was = Native.Exact(); Native.SetCursorPos(x, y); Native.Usual(was);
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
        Native.mouse_event(Native.Button(8), 0, 0, 0, UIntPtr.Zero); Thread.Sleep(15); Native.mouse_event(Native.Button(16), 0, 0, 0, UIntPtr.Zero);
    }

    // The power meter only shows with a rod in hand. When presses bring up none for a while, the rod is not out: press its hotbar key.
    // That key also puts a rod away, so a press too many is put right by the next one.
    // Before the first cast there is no catch to wait for, so the first press comes sooner.
    public static bool RodMissing(int slot, bool castBefore, int equips, int tries, double stuck, int equipSec)
    {
        return slot > 0 && tries >= 3 && stuck >= (castBefore ? equipSec : equips == 0 ? 1 : 3);
    }
    // With the panel gone, still scenery can pass for a bar and a fish. In a real reel at least the progress keeps moving.
    // Real progress never stands still. After a jump the new value has to move too, or it is an edge in the scenery behind.
    double jump = -1;
    bool Moves(double p, bool known)
    {
        if (!known || Math.Abs(p - Fill) < 0.1) { jump = -1; return true; }
        if (jump < 0 || Math.Abs(p - jump) > 0.2) { jump = p; return false; }
        return Math.Abs(p - jump) > 0.008;
    }
    double stillAt; string stillWas = "";
    bool Frozen(Seen s) { string now = s.BarL.ToString("0.000") + s.BarR.ToString("0.000") + s.FishX.ToString("0.000") + Fill.ToString("0.000"); if (now != stillWas) { stillWas = now; stillAt = Now; } return Now - stillAt > 2; }

    double meterAt = -99; public int Equips; // when the power meter was last seen; how often the rod was taken out

    // False when the hotbar holds a rod this app must never fish with.
    bool Equip(Rectangle game)
    {
        Mouse(false); Status = "Taking out your rod"; int r = CheckRod(game); if (r < 0) return false;
        if (r > 0) { Key((byte)(0x30 + Cfg.RodSlot)); Equips++; Wait(700); } // time for the rod to come out
        return true;
    }

    // While a reel hides the hotbar, the version number in the corner of the screen can turn up in its place.
    static bool IsName(string text) { int letters = 0, digits = 0; foreach (char c in text) if (char.IsLetter(c)) letters++; else if (char.IsDigit(c)) digits++; return letters >= 3 && letters > digits; }

    // Reads which rod is in the hotbar. 1: fine, 0: could not be read, -1: a rod this app must never fish with.
    string oddName = ""; double oddAt;
    int CheckRod(Rectangle game)
    {
        string before = "";
        for (int look = 0; look < 4; look++) // a name that differs from the last known one has to be seen twice: captions can cover the hotbar
        {
            string name, kind; int filled; if (!RodName.Look(Frame.Shot, game, out name, out kind, out filled)) return -1;
            if (IsName(name) && !reeling && filled >= 0.6 * slotsSeen && name.IndexOf("ogres", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("rogr", StringComparison.OrdinalIgnoreCase) < 0) // "Progress Speed" is a caption
            {
                if (name == Rod || name == before || kind != "" && kind == special)
                {
                    // Captions pass over the hotbar for a few seconds. A special rod is only given up for a plain one when that is still there later on.
                    if (kind == "" && special != "" && slotsSeen > 0 && (name != oddName || Now - oddAt < 6)) { if (name != oddName) { oddName = name; oddAt = Now; } return 1; }
                    oddName = ""; Rod = name; special = kind; slotsSeen = filled; return 1;
                }
                before = name;
            }
            Thread.Sleep(before == "" ? 60 : 150);
        }
        return 0;
    }
    // Rods with a sovereign enchant show a power bar above the hotbar. Every catch uses some of it up, and below half the enchant gets weaker.
    // With the Enchant Anywhere gamepass an Enchant Relic from the inventory gives 5% back.
    const string RelicSearch = "mutation:no enchant relic"; const double PerRelic = 5; public static double LowPower = 50;
    public double Power = -1; public volatile string PowerSaid = "-"; public static volatile bool Pasting; public Action<string> PeekRefill; // testing only: every step
    double powerAt = -99; bool refillOff; int refillFails;
    void Say(string s) { if (PeekRefill != null) PeekRefill(s); }

    public static double PowerIn(string text)
    {
        Match m = Regex.Match(text, @"(\d{1,3})\s*[.,]\s*(\d)\s*\S{0,4}\s*P[o0O]w"); double p;
        if (m.Success) p = double.Parse(m.Groups[1].Value + "." + m.Groups[2].Value, CultureInfo.InvariantCulture);
        else { m = Regex.Match(text, @"(\d{1,3})\s*%\s*P[o0O]w"); if (!m.Success) return -1; p = int.Parse(m.Groups[1].Value); }
        return p <= 100 ? p : -1;
    }
    static string Join(List<KeyValuePair<string, RectangleF>> words) { StringBuilder b = new StringBuilder(); foreach (KeyValuePair<string, RectangleF> w in words) b.Append(w.Key).Append(' '); return b.ToString(); }
    static bool Violet(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return b > 225 && r > 95 && g < 150 && b > g + 95; }
    // How full the rod's power bar is, 0 to 100, or -1 when there is none. It only shows with the rod in hand.
    public static double ReadPower(Rectangle game)
    {
        double k = RodName.SlotSize / 69.3; int half = Math.Min(game.Width / 2 - 1, (int)(480 * k)), wide = 2 * half, h = (int)(62 * k); Rectangle a = new Rectangle(game.X + game.Width / 2 - half, game.Bottom - (int)(128 * k), wide, h); if (!game.Contains(a)) return -1;
        using (Bitmap b = Frame.Shot(a))
        {
            // The bar has a violet frame, and is violet as far as it is full and nearly black beyond. The writing keeps its size while the bar grows with the window.
            Frame f = Frame.FromBitmap(b); int top = -1, l = 0, w = 0, right = 0;
            for (int y = 0; y + 8 * k < h && top < 0; y++)
            {
                int x0 = half - (int)(55 * k), x1 = half + (int)(55 * k); while (x0 > 0 && Violet(f.Px[y * wide + x0 - 1])) x0--; while (x1 < wide - 1 && Violet(f.Px[y * wide + x1 + 1])) x1++;
                if (x1 - x0 > 220 * k && x0 > 0 && x1 < wide - 1 && Math.Abs(x0 + x1 - wide) <= 6) { top = y; l = x0; w = x1 - x0 + 1; }
            }
            if (top < 0) return -1;
            int inner = (top + (int)Math.Round(5 * k)) * wide + l; bool[] full = new bool[101]; int dark = 0; for (int i = 2; i <= 98; i++) { int c = f.Px[inner + i * w / 100]; full[i] = Violet(c); if ((c & 255) < 90 && ((c >> 16) & 255) < 60) dark++; }
            for (int i = 2; i <= 98; i++) if (full[i]) right = i; /* where the violet ends */ double hid = 58 * k * 100 / w, lo = 50 - hid, hi = 50 + hid; // the letters hide the middle
            Rectangle t = Rectangle.Intersect(new Rectangle(half - (int)(75 * k), top - (int)(6 * k), (int)(150 * k), (int)(21 * k)), new Rectangle(0, 0, wide, h)); double seen = -1;
            using (Bitmap clean = new Bitmap(t.Width + 60, t.Height + 40, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(clean)) g.Clear(Color.White); // only the light letters, dark on white
                for (int y = 0; y < t.Height; y++) for (int x = 0; x < t.Width; x++) { int v = 255 - Math.Max(0, Math.Min(255, (View.Low(f.Px[(t.Y + y) * wide + t.X + x]) - 110) * 255 / 135)); clean.SetPixel(x + 30, y + 20, Color.FromArgb(v, v, v)); }
                for (int scale = 3; scale <= 5 && seen < 0; scale++) { seen = PowerIn(Join(RodName.Read(clean, scale))); for (int i = 4; i <= 96 && seen >= 0; i++) if ((i < lo || i > hi) && full[i] != i < seen && Math.Abs(i - seen) > 3) seen = -1; }
            }
            if (seen >= 0) return seen; for (int i = 4; i < lo && i < right - 2; i++) if (!full[i]) return -1; // something lies across the bar
            if (right > lo - 1 && right < hi + 1 || dark == 0 && right < 95) return -1; return right;
        }
    }

    // The inventory's words, placed on the screen. tall: also the messages above it.
    static List<KeyValuePair<string, RectangleF>> Bag(Rectangle game, bool messages, int larger = 0)
    {
        double k = RodName.SlotSize / 69.3; Rectangle a = Rectangle.Intersect(game, new Rectangle(game.X + game.Width / 2 - (int)(360 * k), game.Bottom - (int)((messages ? 560 : 400) * k), (int)(720 * k), (int)((messages ? 190 : 400) * k)));
        List<KeyValuePair<string, RectangleF>> all = new List<KeyValuePair<string, RectangleF>>();
        using (Bitmap b = Frame.Shot(a)) foreach (KeyValuePair<string, RectangleF> w in RodName.Read(b, (k < 0.95 ? 3 : 2) + larger)) all.Add(new KeyValuePair<string, RectangleF>(w.Key, new RectangleF(w.Value.X + a.X, w.Value.Y + a.Y, w.Value.Width, w.Value.Height)));
        return all;
    }
    static bool Same(string a, string b) { if (b == "Enchant") return a.IndexOf("nchant", StringComparison.OrdinalIgnoreCase) >= 0; /* its first letter is often misread */ return string.Equals(a.Trim('.', ',', '?', '(', ')', ':'), b, StringComparison.OrdinalIgnoreCase); }
    // Where two words stand next to each other, or one word alone.
    static bool Find(List<KeyValuePair<string, RectangleF>> words, string first, string second, out Point at)
    {
        at = Point.Empty;
        foreach (KeyValuePair<string, RectangleF> a in words)
        {
            if (!Same(a.Key, first)) continue; RectangleF r = a.Value; if (second == "") { at = new Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)); return true; }
            foreach (KeyValuePair<string, RectangleF> b in words)
                if (Same(b.Key, second) && b.Value.X > r.X && b.Value.X - r.Right < 1.5 * r.Height && Math.Abs(b.Value.Y - r.Y) < r.Height * 0.7) { at = new Point((int)((r.X + b.Value.Right) / 2), (int)(r.Y + r.Height / 2)); return true; }
        }
        return false;
    }
    bool Aside(int x, int y) { MoveTo(x + 3, y + 2); if (!Wait(70)) return false; MoveTo(x, y); return Wait(160); } // the game notices the cursor leaving only at a second move
    bool Press(Point p) // the game only takes a click where the cursor has been for a moment
    {
        MoveTo(p.X + 3, p.Y + 2); if (!Wait(120)) return false; MoveTo(p.X, p.Y); if (!Wait(180)) return false;
        Mouse(true); Thread.Sleep(40); Mouse(false); return Wait(120);
    }

    // A stack of plain Enchant Relics if there is one, else any without a rare look. Other relics would do something else, so those never count.
    public static bool FindRelic(List<KeyValuePair<string, RectangleF>> words, int below, double k, out Point at)
    {
        at = Point.Empty; int best = 0;
        foreach (KeyValuePair<string, RectangleF> w in words)
        {
            if (!Same(w.Key, "Relic") || w.Value.Y < below || w.Value.Y > below + 250 * k) continue; /* not the hotbar */ RectangleF r = w.Value; float mid = r.X + r.Width / 2; bool enchant = false, other = false, rare = false;
            foreach (KeyValuePair<string, RectangleF> q in words)
            {
                float x = q.Value.X + q.Value.Width / 2; if (Math.Abs(x - mid) > 30 * k || q.Value.Y > r.Y + 6 * k || q.Value.Y < r.Y - 40 * k || q.Value.Y < below) continue;
                if (Same(q.Key, "Relic")) continue; if (Same(q.Key, "Enchant")) { enchant = true; continue; }
                string t = q.Key.ToLowerInvariant(); int letters = 0; foreach (char c in t) if (char.IsLetter(c)) letters++; if (letters < 3) continue;
                if (t == "big" || t == "giant" || t == "small" || t == "tiny") other = true; else rare = true;
            }
            int worth = !enchant ? 0 : rare ? 0 : other ? 1 : 2; if (worth > best) { best = worth; at = new Point((int)mid, (int)(r.Y - 4 * k)); }
        }
        return best > 0;
    }

    // Puts a text into the box that was just clicked. Pasted, because typed letters would steer the angler if the box had missed the click.
    bool Paste(string text)
    {
        bool ok = false; Thread t = new Thread(delegate()
        {
            IDataObject had = null; try { had = Clipboard.GetDataObject(); string words = had != null && had.GetDataPresent(DataFormats.UnicodeText) ? (string)had.GetData(DataFormats.UnicodeText) : null; if (words != null) had = new DataObject(DataFormats.UnicodeText, words); } catch (Exception) { }
            try
            {
                Clipboard.SetDataObject(text, true, 5, 50); byte ctrl = 0xA2; KeyEdge(ctrl, true); Thread.Sleep(30); Key(0x41); Thread.Sleep(50); Key(0x56); Thread.Sleep(50); KeyEdge(ctrl, false); Thread.Sleep(300);
                ok = true; if (had != null) Clipboard.SetDataObject(had, true, 5, 50); else Clipboard.Clear();
            }
            catch (Exception) { KeyEdge(0xA2, false); }
        });
        Pasting = true; try { t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(4000); Thread.Sleep(60); } finally { Pasting = false; } return ok;
    }

    // Whether the inventory is open, told by its count of items and stacks. Its buttons are see-through, so a fish's name behind them can make
    // them unreadable, but they always sit in the same place.
    static bool IsOpen(List<KeyValuePair<string, RectangleF>> words, Rectangle game, out Point enchant)
    {
        double k = RodName.SlotSize / 69.3; Point p; enchant = Point.Empty; if (!Find(words, "Items", "", out p) && !Find(words, "Stacks", "", out p)) return false;
        enchant = new Point(game.X + game.Width / 2 - (int)(118 * k), p.Y - (int)(41 * k)); return true;
    }
    bool Inventory(Rectangle game, bool open, out Point enchant)
    {
        enchant = Point.Empty;
        for (int i = 0; i < 3; i++)
        {
            if (!Aside(game.X + game.Width / 2, game.Y + game.Height / 3)) return false; // the label of the item under the cursor can cover the count
            for (int look = 0; look < 3; look++)
            {
                List<KeyValuePair<string, RectangleF>> w = Bag(game, false, look % 2); Point p; if (IsOpen(w, game, out enchant)) { if (open) return true; break; }
                if (!open && (Find(w, "Sell", "All", out p) || Find(w, "Appraise", "Fish", out p))) break; if (!open && (look > 1 || Find(w, "To", "Open", out p))) return true; /* the game says how to open it; else three looks, as one can miss the writing */ if (!Wait(200)) return false;
            }
            Say("G, to " + (open ? "open" : "close")); Key(0x47); if (!Wait(900)) return false;
        }
        return IsOpen(Bag(game, false), game, out enchant) == open;
    }
    // A note with nothing but an Okay button. What it says, or empty.
    static string Notice(List<KeyValuePair<string, RectangleF>> words, out Point okay)
    {
        if (!Find(words, "Okay", "", out okay)) return ""; string said = "";
        foreach (KeyValuePair<string, RectangleF> w in words) if (w.Value.Y < okay.Y && okay.Y - w.Value.Y < 4.5 * w.Value.Height) said += w.Key + " "; return said == "" ? "?" : said;
    }

    // Fills the rod up. False: the macro has to stop, and Status says why.
    bool Refill(Rectangle game, double from)
    {
        double k = RodName.SlotSize / 69.3; Point enchant, at; int want = Math.Max(1, (int)Math.Floor((100 - from) / PerRelic + 0.02)), used = 0; string why = ""; double usedAt = -99; bool full = false; int odd = 0; double restAt = -1;
        Mouse(false); Status = "Recharging the rod"; Say("from " + from + ", wants " + want);
        if (!Inventory(game, true, out enchant)) { why = "could not open the inventory"; goto done; }
        List<KeyValuePair<string, RectangleF>> bag = Bag(game, false); int line = enchant.Y + (int)(41 * k);
        for (int i = 0; i < 3; i++)
        {
            string has = ""; foreach (KeyValuePair<string, RectangleF> w in bag) if (Math.Abs(w.Value.Y + w.Value.Height / 2 - line) < 14 * k && w.Value.X > game.X + game.Width / 2 - 30 * k) has += w.Key.ToLowerInvariant();
            has = has.Replace(" ", ""); Say("search says " + has); if (has.Contains("mutation") && has.Contains("noenchantrelic")) { why = ""; break; }
            why = "could not use the inventory's search"; if (i == 2) goto done;
            if (!Press(new Point(game.X + game.Width / 2 + (int)(105 * k), line)) || !Paste(RelicSearch)) goto done; Key(0x0D); if (!Wait(700)) goto done; bag = Bag(game, false);
        }
        if (!Aside(game.X + game.Width / 2 - (int)(250 * k), line) || !Wait(250)) goto done; bag = Bag(game, false); // the cursor's own label would cover the relics
        while (used < want)
        {
            if (ReadPower(game) >= 0 || used == 0) // the rod is still in hand: take a relic
            {
                bool held = false;
                for (int i = 0; i < 3 && !held; i++)
                {
                    if (!FindRelic(bag, line + (int)(14 * k), k, out at)) { why = "no Enchant Relics left"; break; }
                    Say("relic at " + at); if (!Press(at) || !Wait(500)) goto done; held = ReadPower(game) < 0; if (!held) bag = Bag(game, false);
                }
                if (!held) { if (why == "") why = "could not take a relic"; break; }
            }
            while (Now - usedAt < 2.6) if (!Wait(100)) goto done; // the altar takes about four seconds between two relics
            // Only ever confirm the question about the rod: the button for selling everything asks one too.
            bool asked = false; string notice = ""; Point yes = Point.Empty, okay = Point.Empty;
            for (int i = 0; i < 2 && !asked && notice == ""; i++)
            {
                if (i > 0 && !IsOpen(Bag(game, false), game, out enchant)) break; if (!Press(enchant)) goto done;
                for (double until = Now + 2; Now < until && !asked && notice == ""; ) { if (!Wait(100)) goto done; List<KeyValuePair<string, RectangleF>> q = Bag(game, false); notice = Notice(q, out okay); asked = (Find(q, "Enchant", "your", out at) || Find(q, "your", "Rod", out at)) && Find(q, "Confirm", "", out yes); }
            }
            if (!asked && notice == "") { Say("no question"); Status = "Stopped: the recharge needs the Enchant Anywhere gamepass, and the game did not offer to enchant. Close what is open there."; return false; } // clicking on could buy something
            bool done = false; double confirmed = Now; if (asked && !Press(yes)) goto done;
            while (asked && !done && notice == "" && Now < confirmed + 4)
            {
                if (!Wait(150)) goto done; List<KeyValuePair<string, RectangleF>> q = Bag(game, false); Point p; notice = Notice(q, out okay);
                if (notice == "" && Now > confirmed + 0.8 && !Find(q, "Confirm", "", out p) && IsOpen(q, game, out p)) { string said = Join(Bag(game, true)).ToLowerInvariant(); done = said.Contains("refilled") || said.Contains("power level"); }
            }
            if (notice != "")
            {
                Say("note: " + notice + (Now - usedAt).ToString("0.0", CultureInfo.InvariantCulture) + " s after the last"); if (!Press(okay)) goto done; if (notice.IndexOf("maximum", StringComparison.OrdinalIgnoreCase) >= 0) { full = true; break; }
                if (notice.IndexOf("Altar", StringComparison.OrdinalIgnoreCase) < 0 && notice.IndexOf("rechargin", StringComparison.OrdinalIgnoreCase) < 0 && ++odd > 1) { why = "the game refused the relic"; break; }
                if (restAt < 0) restAt = Now; if (Now - restAt > 60) { why = "the altar did not recharge"; break; } if (!Wait(1000)) goto done; continue;
            }
            Say("used one, confirmed " + done + ", " + (Now - usedAt).ToString("0.0", CultureInfo.InvariantCulture) + " s after the last"); if (!done) { why = "the game did not confirm the refill"; break; }
            used++; usedAt = Now; restAt = -1; Status = "Recharging the rod: " + used + " of " + want; if (!Wait(350)) goto done;
        }
    done:
        Rectangle r; if (!Running || !Focused(out r)) return true; // the loop looks at everything afresh
        for (int i = 0; i < 2; i++) { List<KeyValuePair<string, RectangleF>> q = Bag(game, false); if (Notice(q, out at) != "" || Find(q, "Confirm", "", out at) && Find(q, "Cancel", "", out at)) { Press(at); Wait(500); } else break; } // leave no question open
        bool closed = Inventory(game, false, out enchant); double now = -1;
        for (int i = 0; i < 4 && now < 0; i++) { now = ReadPower(game); if (now < 0) { Key((byte)(0x30 + Cfg.RodSlot)); if (!Wait(800)) return true; now = ReadPower(game); } }
        if (!closed || now < 0) { Say("not back"); if (!Running || !Focused(out r)) return true; Status = "Stopped: could not get back to fishing after the recharge" + (why == "" ? "." : ": " + why + "."); return false; }
        Say("now " + now + (why == "" ? "" : ", " + why)); if (now >= 0) Power = now;
        if (why != "" || !full && now < Math.Min(from + 2, 99)) { if (why.StartsWith("no Enchant") || ++refillFails >= 3) refillOff = true; PowerSaid = (now >= 0 ? now.ToString("0.0", CultureInfo.InvariantCulture) + "%, " : "") + (why == "" ? "refill did not work" : why); powerAt = Now + 45; return true; } // later once more, but not for ever
        refillFails = 0; PowerSaid = Percent(Power); powerAt = Now; return true;
    }
    static string Percent(double p) { return p.ToString("0.0", CultureInfo.InvariantCulture) + "%"; }

    // Between two casts: looks at the power now and then, and fills it up when it is low.
    bool CheckPower(Rectangle game)
    {
        if (Cfg.Recharge != "On" || refillOff || Cfg.RodSlot == 0 || Now - powerAt < 15) return true;
        double p = ReadPower(game); powerAt = p < 0 ? Now - 9 : Now; if (p < 0) return true;
        Power = p; PowerSaid = Percent(p); if (p > LowPower) return true;
        if (!Wait(300)) return true; double again = ReadPower(game); if (again < 0 || Math.Abs(again - p) > 1) { powerAt = -99; return true; } // act on two readings that agree
        return Refill(game, again);
    }

    void Run()
    {
        try { if (Cfg.Harpoon == "Passive" || Cfg.Harpoon == "Active") HarpoonLoop(); else if (Cfg.Harpoon == "Spear") SpearLoop(); else Loop(); }
        catch (Exception e) { Status = "Stopped by an error: " + e.Message; }
        finally
        {
            Running = false; Mouse(false);
            RightMouse(false);
        }
    }

    void Loop()
    {
        string state = "cast"; double nearlyAt = 0, fishAt = 0, since = 0, lastShake = 0, fillAt = 0, began = Now, openAt = 0, hintAt = 0, tick = Now;
        int shakes = 0, failedCasts = 0, extraHold = 0, tries = 0, equips = 0; double stuckAt = Now; bool sure = false; Point lastClick = Point.Empty;
        RodEye eye = null, scout = new RodEye(); ReelBrain brain = null; bool plain = true, lostSight = false, filled = false; // plain: the usual panel with its text
        double lastFishX = 0.5, rodAt = -99, unread = -1, redAt = -9, fullAt = -99; int redSeen = 0; System.Threading.Tasks.Task<int> reading = null; double readAt = -99, artAt = -1, firstFish = -1, firstFill = -1; bool stirred = false; string kindNow = null, openerFor = ""; MiniGame opener = null; System.Threading.Tasks.Task<List<Point>> asking = null; List<Point> spots = null; double askAt = 0; int picked = 0, slideY = -1;
        while (Running)
        {
            Rectangle game;
            bool passive = Cfg.Passive == "On" && !WatchOnly; // the player casts and shakes, only the reeling is done here
            if (!WatchOnly && !passive && Cfg.AutoStop == "On" && Now - began > Cfg.AutoStopMin * 60)
            { Status = "Stopped: reached the auto-stop time"; return; }
            if (!Focused(out game))
            {
                Mouse(false); state = "cast"; eye = null; Last = new Seen(); tick = Now; rodAt = -99; slotsSeen = 0;
                Status = "Paused: click into Roblox to continue";
                Thread.Sleep(150); continue;
            }
            if (!passive || eye != null) BusySeconds += Now - tick; tick = Now; reeling = eye != null;
            if (passive && state == "cast") { state = "shake"; since = Now; tries = retries = failedCasts = 0; Mouse(false); }

            double seenAt = Now; 
            if (game.Size != nudgeFor) { nudgeFor = game.Size; nudge = goodNudge = Point.Empty; badAt = -99; }
            Rectangle track = Cfg.Reel(game); if (!Cfg.ByHand) track.Offset(nudge); Rectangle region = RodEye.Region(track), wide = region; Frame f; View view = null;
            if (eye != null && Game != null && !Game.Area(track).IsEmpty) wide = Rectangle.Intersect(game, Rectangle.Union(region, Game.Area(track)));
            bool sways = eye != null && plain && !(Game != null && Game.Blushes); int mx = 40, my = 24; if /* a companion's bite throws the panel around with any rod */ (!sways) shoved = Point.Empty;
            if (sways) { wide = Rectangle.Union(wide, Rectangle.Inflate(region, mx, my)); if (Rectangle.Intersect(wide, game) != wide) { sways = false; wide = Rectangle.Intersect(wide, game); } }
            f = Frame.Grab(wide); Frame whole = f;
            if (wide != region) { view = new View(f, wide.X, wide.Y, track); f = f.Cut(region.X - wide.X, region.Y - wide.Y, region.Width, region.Height); }
            bool text = RodEye.HintShown(f), hint = text;
            if (sways && !text)
            {
                // Something shoved the whole panel aside for a moment: follow it, to keep steering.
                Rectangle big = Rectangle.Inflate(region, mx, my); Point off;
                if (RodEye.Follow(whole.Cut(big.X - wide.X, big.Y - wide.Y, big.Width, big.Height), mx, my, shoved, out off))
                {
                    if (off != offWas || offAt < 0) { offWas = off; offAt = Now; }
                    else if (Now - offAt > 0.6 && off != Point.Empty && !Cfg.ByHand && Math.Abs(off.X) <= 10 && Math.Abs(off.Y) <= 10) { nudge.Offset(off); offAt = -1; shoved = Point.Empty; continue; } // not shoved for a moment: that is where it sits
                    shoved = off; text = hint = true; f = whole.Cut(region.X + off.X - wide.X, region.Y + off.Y - wide.Y, region.Width, region.Height);
                    if (Game == null || !Game.Falls) { Rectangle there = track; there.Offset(off); view = new View(whole, wide.X, wide.Y, there); }
                }
            }
            else shoved = Point.Empty;
            if (!text && (eye == null || Now - openAt < 1.5) && !Cfg.ByHand && ++searches % 4 == 0) // the panel can sit a few pixels off, depending on the window: find it and remember
            {
                Point off; if (!RodEye.FindHint(Frame.Grab(Rectangle.Inflate(region, 10, 10)), 10, out off) || off == Point.Empty) offAt = -1;
                else if (offAt < 0 || off != offWas) { offWas = off; offAt = Now; } // a reel slides into place as it opens: only a spot it stays at counts
                else if (Now - badAt < 60 && nudge.X + off.X == badNudge.X && nudge.Y + off.Y == badNudge.Y) offAt = -1;
                else if (Now - offAt > 0.25) { nudge.Offset(off); offAt = -1; eye = null; continue; } // a reel that was already open is looked at afresh
            }
            if (eye == null && !text && special == Twins) { } // its two reels stand left and right of the usual place, where this look would only see halves of them
            else if (eye == null && !text && state != "cast")
            {
                if (special != openerFor) { openerFor = special; opener = MiniGame.For(special); }
                hint = opener != null && opener.Opens(f) || scout.Opening(f); plain = !hint; if (hint) openerFor = "";
                // With no cast to go by, scenery could pass for such a panel. A real one sits still for about a second first.
                if (!hint) artAt = -1; else if (passive) { if (artAt < 0) artAt = Now; hint = Now - artAt > 0.2; }
            }
            else if (eye != null && !text && Game != null && Game.Own) { double a, b, c; hint = Game.Blushes ? Game.Bar(f, out a, out b) | Game.Fish(f, out c) : Game.Bar(f, out a, out b) && Game.Fish(f, out c); if (hint && (!Game.There(view) || Frozen(Last))) hint = false; } // the text may bob along with the panel, or be missing
            else if (eye != null && !plain) hint = !lostSight && (!filled || Now - fillAt < (Fill > 0.95 ? 0.35 : Fill > 0.85 && Now - fullAt < 4 ? 0.6 : 3)); // a caption may cover a bar that was full a moment ago
            if (text && eye != null && !filled && Last.Bar && Now - openAt > 1.5 && Frozen(Last)) { hint = false; if (nudge != goodNudge) { badNudge = nudge; badAt = Now; nudge = goodNudge; } } // nothing at all moves: some other writing looked like the text of a reel
            bool calm = passive && eye != null && !plain && !stirred; // a panel without the usual text, in which nothing has moved yet: it may still be scenery
            if (calm && text) { eye = null; plain = true; continue; } // that was scenery, and now a real reel is there
            if (calm && Now - openAt > 4) hint = false;
            if (text) plain = true;

            if (!WatchOnly && !passive && state == "cast" && !hint && special == Fork.Rod && tries >= 2)
            {
                // The line may have gone out unnoticed, and the question which fish to take is already up: no cast works until it is answered.
                Mouse(false); Rectangle at = Fork.Area(game); List<Point> seen; using (Bitmap b = Frame.Shot(at)) seen = Fork.Find(b, game.Height);
                if (seen.Count > 0) { state = "shake"; since = Now; shakes = tries = retries = equips = picked = 0; askAt = 0; lastClick = Point.Empty; continue; }
            }
            if (!WatchOnly && state == "cast" && !hint && tries >= 3)
            {
                // The cast seems stuck. The line may have gone out unnoticed, with a fish already on it: look for a reel for a moment.
                scout = new RodEye(); Mouse(false);
                if (special == Twins && PlayTwins(game, 0.25)) { tries = retries = failedCasts = 0; continue; }
                if (special == "Tranquility Rod" && PlayLanes(game)) { tries = retries = failedCasts = 0; if (Running) Reels++; continue; }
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
                readAt = Now; if (r < 0) { Mouse(false); Status = BannedText; return; }
                if (r > 0) { rodAt = Now; unread = -1; }
            }
            if (!WatchOnly && !passive && eye == null && rodAt < 0 && !hint)
            {
                Mouse(false); if (unread < 0) unread = Now; Status = "Reading the rod's name";
                int r = CheckRod(game);
                if (r < 0) { Status = BannedText; return; }
                if (r > 0) { rodAt = Now; unread = -1; }
                else if (Now - unread > 40) /* a reel with two fish covers the hotbar until it is over */ { Status = "Stopped: cannot read your rod's name in the hotbar." + (RodName.Error != "" ? " " + RodName.Error : ""); return; }
                else Thread.Sleep(100);
                continue;
            }

            if (!WatchOnly && state == "cast" && !hint)
            {
                if (Now - rodAt > 90) { rodAt = -99; slotsSeen = 0; continue; } // not confirmed for a while: look again before casting
                if (tries == 0 && !down) { double was = powerAt; if (!CheckPower(game)) return; if (powerAt != was && PowerSaid != "-" && Now - tick > 1.5) continue; }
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
                state = "shake"; since = Now; shakes = tries = retries = equips = 0; lastClick = Point.Empty; sure = !blind; continue;
            }

            if (!hint) noReelAt = Now;
            if (passive && eye == null)
            {
                bool known = rodAt > 0 && Now - rodAt < 30;
                if (!hint)
                {
                    // The rod may be swapped at any time, so its name is read over and over, beside the wait.
                    if (!known) slotsSeen = 0;
                    if (reading == null && Now - readAt > 1.5) { Rectangle g = game; reading = System.Threading.Tasks.Task.Factory.StartNew(() => CheckRod(g)); }
                    Status = known ? "Passive: cast whenever you like" : "Passive: reading your rod";
                    if (known && (special == Twins && PlayTwins(game, 0) || special == "Tranquility Rod" && PlayLanes(game))) { if (special != Twins) Reels++; continue; }
                    Thread.Sleep(5); continue;
                }
                if (!known) { Status = "Passive: this reel is yours, the rod could not be read"; Thread.Sleep(30); continue; } // it may be one this app must never fish with
            }
            if (eye == null) // no reel open yet
            {
                if (hint)
                {
                    fresh = state == "shake" && Now - noReelAt < 0.2;
                    if (special != kindNow) { brain = null; kindNow = special; } // another rod moves differently
                    Game = MiniGame.For(special); redAt = -9; fullAt = -99; redSeen = 0;
                    state = "shake"; tries = retries = equips = 0; eye = new RodEye(); eye.Art = !plain; eye.Patterned = Game != null && Game.Patterned; scout = new RodEye(); lostSight = filled = resumed = resumedOnce = false; fillAt = Now; brain = new ReelBrain(brain); openAt = hintAt = Now; Meter.Fresh(); Fill = 0; Last = new Seen(); artAt = firstFish = firstFill = -1; stirred = false;
                    Status = "Reel open: learning this rod"; continue;
                }
                if (WatchOnly) { Status = "Watching: waiting for a reel"; Thread.Sleep(15); continue; }
                Status = "Shaking / waiting for a bite";
                if (reading == null && Now - since > 0.3 && rodAt < since) { Rectangle g = game; rodAt = Math.Max(rodAt, 0); reading = System.Threading.Tasks.Task.Factory.StartNew(() => CheckRod(g)); }
                if (special == Twins && PlayTwins(game, 0))
                {
                    if (!Running) continue;
                    failedCasts = 0; Wait(Cfg.RecastMs); state = "cast"; continue;
                }
                if (special == "Tranquility Rod" && PlayLanes(game))
                {
                    if (!Running) continue;
                    Reels++; failedCasts = 0; Wait(Cfg.RecastMs); state = "cast"; continue;
                }
                if (special == Fork.Rod)
                {
                    if (asking != null && asking.IsCompleted) { spots = asking.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? asking.Result : null; asking = null; if (spots == null || spots.Count == 0) { picked = 0; slideY = -1; } else if (picked == 0 && Math.Abs(spots[0].Y - slideY) > 3) { slideY = spots[0].Y; askAt = Now + 0.06; /* still sliding into place: the names cannot be told yet */ } else if (picked < 12) { since = Now; Status = "Choosing a fish"; Point p = spots[picked++ % spots.Count]; if (Press(p)) askAt = Now + 0.25; continue; } }
                    if (asking == null && Now > askAt) { askAt = Now + 0.3; Rectangle g = game; asking = System.Threading.Tasks.Task.Factory.StartNew(() => { Rectangle at = Fork.Area(g); List<Point> found; using (Bitmap b = Frame.Shot(at)) found = Fork.Find(b, g.Height); for (int i = 0; i < found.Count; i++) found[i] = new Point(found[i].X + at.X, found[i].Y + at.Y); return found; }); }
                    if (picked > 0) { Thread.Sleep(5); continue; } // no shaking while the question is open
                }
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
                    if (Cfg.ShakeMode == "Navigation") NavShake();
                    else if (ClickShake(game, ref lastClick, ref lastShake)) { shakes++; Shakes++; }
                }
                Thread.Sleep(1);
                continue;
            }

            if (hint) hintAt = Now;
            double age = Now - openAt;
            Seen s = new Seen();
            if (age < 0.25) { Thread.Sleep(1); continue; } // still sliding into place
            if (Game != null && Game.Blushes && !Game.Own) { double a, b; Game.Bar(f, out a, out b); } if ((Game is Slasher || Game is Dark || Game is Bat || Game is Truck || Game is Lumen || Game is Purr || Game is Volley) && !Game.Own) { double a, b; Game.Fish(f, out a); if (!(Game is Slasher)) Game.Bar(f, out a, out b); } // it may still turn out to know this panel by itself
            bool own = Game != null && Game.Own;
            if (!own && eye.Learned == 0 && plain && goodEyeRod == Rod && eye.Resume(f, goodEye)) resumed = resumedOnce = true;
            if (!own && eye.Learned < 10 && age < 1.5) { eye.Learn(f); Thread.Sleep(1); continue; }
            if (own || eye.Learned > 0)
            {
                Status = "Reeling"; if (!own) LastWidth = eye.Width;
                if (!own) s = eye.Track(f, WatchOnly || resumed ? -1 : brain.Expect(seenAt, Steer)); if (s.Bar) resumed = false; if (!own && plain && (fresh || resumedOnce) && s.Fish && s.Bar && eye.FishCost < 8 && eye.FishRest > 20) { goodEye = eye; goodEyeRod = Rod; } double gl, gr; if (Game != null && Game.Bar(f, out gl, out gr)) { s.Bar = true; s.BarL = gl; s.BarR = gr; LastWidth = gr - gl; } if (Game != null && Game.Fish(f, out gl)) { s.Fish = true; s.FishX = gl; } Last = s; lostSight = !s.Fish;
                double p = Game == null ? double.NaN : Game.Progress(f), gone = Now - fillAt; // one that moves faster than it ever really does is a misreading
                if (double.IsNaN(p)) p = RodEye.Progress(f, !plain);
                if (p >= 0 && hint && !(filled && (Fill > 0.85 && p < Fill - 0.25 && !(Game != null && Game.Resets && gone > 0.7) || p < Fill - 0.1 - 0.6 * gone || p > Fill + 0.15 + 1.5 * gone)) && Moves(p, filled)) {
                    if (!filled && Continued(p, openAt - endAt) && endKind != 0) { Reels--; if (endKind > 0) Caught--; else Lost--; endKind = 0; } // the last reel was only out of sight for a moment
                    Fill = p; fillAt = Now; filled = true; if (p > 0.95) fullAt = Now; goodNudge = nudge;
                }
                if (s.Fish) { fishAt = Now; lastFishX = s.FishX; if (firstFish < 0) firstFish = s.FishX; else if (Math.Abs(s.FishX - firstFish) > 0.01) stirred = true; }
                if (filled) { if (firstFill < 0) firstFill = Fill; else if (Math.Abs(Fill - firstFill) > 0.01) stirred = true; }
                if (!WatchOnly && !(calm && !stirred) && hint && (Now - fishAt < 0.6 || own && Game.Blushes)) // with notes to catch, never let go of the controls just because the fish is covered
                {
                    if (!s.Fish) { s.Fish = true; s.FishX = lastFishX; } // covered for a moment: it is most likely still there
                    if (Game != null)
                    {
                        Game.FishAt = s.FishX; if (view != null) Game.See(view, seenAt, Now + (Game.Wish.Notes || Game.Wish.Targets.Count > 0 ? Steer : Taps) / 1000.0);
                        if (PeekGame != null) PeekGame(seenAt, Game.Tap ? "tap" : "see");
                        if (Game.Tap) { Action(); Game.Tap = false; }
                        GameHits = Game.Hits;
                    }
                    if (Fill > StallAt && age < 25) s.FishX = s.FishX > 0.5 ? s.FishX - LastWidth * 0.62 : s.FishX + LastWidth * 0.62;
                    bool hold = brain.Hold(s, seenAt, Now, Game != null && Game.Wish.Beats != null ? Taps : Steer, Game == null ? null : Game.Wish, Game != null && Game.Flips(Fill));
                    // Letting go just as the fish lands would send out a weak cast, so for perfect casts keep a pressed button down at the very end.
                    if (Fill < (passive ? 0.985 : 0.93)) nearlyAt = Now;
                    if (passive && !(own && Game.Blushes) && Fill >= 0.985 && Now - nearlyAt < 0.35) hold = false; // a button still down as the fish lands would cast again
                    if (!passive && Cfg.CastMode == "Perfect" && !(own && Game.Blushes) && down && Fill >= 0.93 && Now - nearlyAt < 0.5) hold = true;
                    Mouse(hold); bool plainBar = Game == null || !Game.Blushes; if (plainBar) { if (s.Bar) Meter.Look(seenAt, s.BarMid, (s.BarR - s.BarL) / 2); Meter.Sent(Now, down != (Game != null && Game.Flips(Fill))); }
                    if (Peek != null) Peek(new double[] { seenAt, Now, s.Bar ? s.BarL : -1, s.Bar ? s.BarR : -1, s.FishX, down ? 1 : 0, Fill, brain.Accel }, view, Game == null ? null : Game.Wish);
                    if (!hold && brain.PressAt > 0 && brain.PressAt - Now < 0.048) // the next beat comes before another look would be done: wait for its exact moment
                    {
                        double left; while ((left = brain.PressAt - Now) > 0.0003) if (left > 0.002) Thread.Sleep(1);
                        Mouse(true); if (PeekGame != null) PeekGame(Now, "beat"); if (down) { brain.Pressed(Now, Game != null && Game.Flips(Fill)); Meter.Sent(Now, !(Game != null && Game.Flips(Fill))); if (Game != null) GameHits = ++Game.Hits; }
                    }
                    if (Trace != null) Trace.Add(new double[] { seenAt, s.FishX, s.Bar ? s.BarL : -1, s.Bar ? s.BarR : -1, down ? 1 : 0, Now, Fill, eye.FishCost, eye.BarScore });
                }
            }
            else
            {
                Status = "Cannot make out this rod's reel"; // started in the middle of one, most likely: get it over with, the next one goes well
                if (!WatchOnly && !calm) Mouse((int)((Now - openAt) / 4) % 2 == 0);
            }

            if (hint && !(own && Game.Blushes) && !(Game is Riposte) && Red(f, Fill)) { if (age < 1.2) redSeen++; redAt = Now; }
            double shaky = Game == null ? 0 : Game.Shaky;
            if (Now - hintAt > 0.6 + shaky || Now - hintAt > (plain ? 0.08 : 0.35) + shaky && !s.Fish)
            {
                if (calm && !stirred) { Mouse(false); eye = null; Last = new Seen(); scout = new RodEye(); continue; } // no reel after all
                if (WatchOnly || passive || Cfg.RecastMs > 0 || thin) Mouse(false); // otherwise a held button goes straight on into the next cast
                Reels++; failedCasts = 0; eye = null; Last = new Seen(); if (Meter.Known) Cfg.Lag = (int)Math.Round(Meter.Seconds * 1000);
                endAt = Now; endKind = 0; int caught = Caught, lost = Lost;
                if (!filled) Status = "Reel over"; // could not tell how it went, so not counted
                else if (Now - redAt < 0.9 + shaky && redSeen < 4 && Fill < 0.88) { Lost++; Status = "The line snapped"; }
                else if (Fill > 0.3) { Caught++; Status = "Caught one"; } // a lost fish always empties the bar first
                else { Lost++; Status = "It got away"; }
                endKind = Caught > caught ? 1 : Lost > lost ? -1 : 0;
                if (!WatchOnly && !passive) { Wait(Cfg.RecastMs); state = "cast"; }
            }
            Thread.Sleep(1);
        }
        Status = "Stopped";
    }

    const string Twins = "Bellona's Waraxe";
    Point offWas; double offAt = -1; Point shoved; public Point nudge; Point goodNudge, badNudge; double badAt = -99; Size nudgeFor; int searches; // automatic calibration: how far the reel panel sits from its usual place in this window
    RodEye goodEye; string goodEyeRod; double noReelAt = -99; bool resumed, resumedOnce, fresh /* seen from its very start: only such a reel is learned right for sure */; // what the last well read reel looked like, and whether this one was joined halfway with it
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
    // Bellona's Waraxe hooks two fish at once. Each gets its own full-size reel, one left and one right of the middle of the game:
    // the left mouse button moves the left bar, the right one the right bar. When one is done, the other stays where it is.
    class Twin
    {
        public int Side, Same; public double Mid, Off, Half; // while waiting for it: how long the bar has been sitting still, and where
        public Rectangle Region; public RodEye Eye; public ReelBrain Brain; public bool Open, Done, Filled, Seen; public double OpenAt, FishAt, FillAt, Fill, FishX = 0.5; public Seen Last = new Seen();
    }
    Twin[] twins; ReelBrain[] twinBrains = new ReelBrain[2]; bool rightDown; double twinLook = -9; public Action<double[]> PeekTwin; // testing only
    const int Slack = 14; // the panels may sit this many pixels higher or lower than usual

    void RightMouse(bool press)
    {
        Rectangle r; if (press == rightDown || press && !Focused(out r)) return;
        rightDown = press; Native.mouse_event(Native.Button(press ? 8u : 16u), 0, 0, 0, UIntPtr.Zero);
    }

    static Rectangle TwinTrack(Rectangle game, Rectangle track, int side) { return new Rectangle(track.X + (side == 0 ? -1 : 1) * (int)Math.Round(0.2232 * game.Width), track.Y, track.Width, track.Height); }

    // The bar of a reel that is just opening: a white box, crossed only by the fish, near the middle of its track.
    static bool WhiteBar(Frame f, double k, out double mid, out double half, out double centerY)
    {
        mid = half = centerY = 0; int c = f.W / 2, a = -1, best = -1, bestA = 0; int[] at = { c - (int)(35 * k), c - (int)(24 * k), c + (int)(24 * k), c + (int)(35 * k) };
        for (int y = 0; y <= f.H; y++)
        {
            bool on = y < f.H; if (on) foreach (int x in at) if (View.Low(f.Px[y * f.W + x]) < 200) { on = false; break; }
            if (on && a < 0) a = y; else if (!on && a >= 0) { if (y - a > best) { best = y - a; bestA = a; } a = -1; }
        }
        if (best < 33 * k || best > 47 * k) return false;
        int row = (bestA + Math.Max(2, (int)(3 * k))) * f.W, l = at[0], r = at[3]; while (l > 0 && View.Low(f.Px[row + l - 1]) >= 200) l--; while (r < f.W - 1 && View.Low(f.Px[row + r + 1]) >= 200) r++;
        mid = (l + r) / 2.0; half = (r - l) / 2.0; centerY = bestA + best / 2.0; return half > 40 * k;
    }

    // Looks for the two reels, and plays them to the end once they are there. False when there is nothing to play. look: how long to wait for them.
    bool PlayTwins(Rectangle game, double look)
    {
        Rectangle track = Cfg.Reel(game), all, r; double k = track.Width / (double)RodEye.BaseW, start = Now; int slack = (int)(Slack * k); Rectangle one = RodEye.Region(track); one.Inflate(0, slack);
        Rectangle[] full = { TwinTrack(game, one, 0), TwinTrack(game, one, 1) }; all = Rectangle.Intersect(game, Rectangle.Union(full[0], full[1]));
        if (twins == null || Now - twinLook > 0.3) twins = new Twin[] { new Twin { Side = 0 }, new Twin { Side = 1 } };
        do
        {
            Frame f = Frame.Grab(all); twinLook = Now;
            foreach (Twin t in twins) Await(t, f.Cut(full[t.Side].X - all.X, full[t.Side].Y - all.Y, one.Width, one.Height), full[t.Side], k);
        } while (!twins[0].Open && !twins[1].Open && Now - start < look && Focused(out r));
        if (!twins[0].Open && !twins[1].Open) return false;

        Mouse(false); double began = Now, tick = Now; Status = "Two reels open: learning this rod"; Fill = 0; Game = null; bool stopped = true;
        try
        {
            while (Running && Focused(out r))
            {
                double seenAt = Now; Frame f = Frame.Grab(all);
                System.Threading.Tasks.Parallel.ForEach(twins, t =>
                {
                    if (!t.Open) { if (Now - began < 1) Await(t, f.Cut(full[t.Side].X - all.X, full[t.Side].Y - all.Y, one.Width, one.Height), full[t.Side], k); return; }
                    if (!t.Done) Watch(t, f.Cut(t.Region.X - all.X, t.Region.Y - all.Y, t.Region.Width, t.Region.Height), seenAt);
                });
                foreach (Twin t in twins)
                {
                    bool hold = false; if (t.Open && !t.Done && t.Last.Fish) hold = t.Brain.Hold(t.Last, seenAt, Now, Steer);
                    if (WatchOnly) hold = false; if (t.Side == 0) Mouse(hold); else RightMouse(hold);
                    if (PeekTwin != null && t.Open && !t.Done) PeekTwin(new double[] { t.Side, seenAt, Now, t.Last.Bar ? t.Last.BarL : -1, t.Last.Bar ? t.Last.BarR : -1, t.Last.FishX, hold ? 1 : 0, t.Fill, t.Brain.Accel, t.Seen ? 1 : 0, Now - t.FillAt });
                    if (t.Open && !t.Done && Now - t.OpenAt > 0.6 && Closed(t))
                    {
                        t.Done = true; Reels++; if (t.Side == 0) Mouse(false); else RightMouse(false); twinBrains[t.Side] = t.Brain;
                        if (!t.Filled) { } else if (t.Fill > 0.5) Caught++; else Lost++; // a lost fish always empties its bar first
                    }
                }
                Twin shown = twins[0].Open && !twins[0].Done ? twins[0] : twins[1]; Last = shown.Last; Fill = shown.Fill; if (shown.Eye != null) LastWidth = shown.Eye.Width;
                int left = 0; foreach (Twin t in twins) if (t.Open && !t.Done) left++;
                if (left > 0) Status = left == 2 ? "Reeling two fish" : "Reeling"; else if (Now - began > 1 || twins[0].Done && twins[1].Done) { stopped = false; break; }
                Thread.Sleep(1);
            }
        }
        finally { Mouse(false); RightMouse(false); Last = new Seen(); }
        BusySeconds += Now - tick; twins = null; Status = "Reel over"; return !stopped;
    }

    // Waits until a panel has slid into place. Its bar then sits still for about a second, which is the time to learn what it looks like.
    void Await(Twin t, Frame f, Rectangle region, double k)
    {
        double mid, half, y; if (!WhiteBar(f, k, out mid, out half, out y)) { t.Same = 0; return; }
        bool still = Math.Abs(mid - t.Mid) < 1.5 && Math.Abs(half - t.Half) < 2 && Math.Abs(y - t.Off) < 1.5; t.Same = still ? t.Same + 1 : 0; t.Mid = mid; t.Half = half; t.Off = y;
        if (t.Same < 5 || Math.Abs(mid - f.W / 2.0) > 8 * k) return;
        int slack = (int)(Slack * k), down = (int)Math.Round(y - slack - 105.5 * k); down = Math.Max(-slack, Math.Min(slack, down));
        t.Region = new Rectangle(region.X + (int)Math.Round(mid - f.W / 2.0), region.Y + slack + down, region.Width, region.Height - 2 * slack);
        t.Eye = new RodEye(); t.Brain = new ReelBrain(twinBrains[t.Side]); t.Open = true; t.OpenAt = t.FishAt = t.FillAt = Now;
    }

    // Scenery behind a closed panel can pass for the fish, but not for the progress bar.
    bool Closed(Twin t)
    {
        double unread = t.Filled ? Now - t.FillAt : 0;
        return Now - t.FishAt > 0.4 || unread > 0.5 && (t.Fill > 0.9 || t.Fill < 0.1) || unread > 1.5;
    }

    void Watch(Twin t, Frame f, double seenAt)
    {
        if (t.Eye.Learned < 10) { t.Eye.Learn(f); t.FishAt = t.FillAt = Now; if (Now - t.OpenAt < 1.2) return; if (t.Eye.Learned == 0) { t.FishAt = -9; return; } }
        Seen s = t.Eye.Track(f, WatchOnly ? -1 : t.Brain.Expect(seenAt, Steer)); t.Seen = s.Fish; if (s.Fish) { t.FishAt = Now; t.FishX = s.FishX; } else { s.Fish = true; s.FishX = t.FishX; } t.Last = s;
        double p = RodEye.Progress(f, false), gone = Now - t.FillAt;
        if (p >= 0 && t.Seen && !(t.Filled && (p < t.Fill - 0.1 - 0.6 * gone || p > t.Fill + 0.15 + 1.5 * gone))) { t.Fill = p; t.FillAt = Now; t.Filled = true; }
    }

    public Lanes LanesNow; public Action<double, double, double[][], List<int>, bool> PeekLanes; // testing only
    // Tranquility Rod: true once its four lanes were on screen and have been played to the end.
    bool PlayLanes(Rectangle game)
    {
        Rectangle area = Lanes.Area(game), r; if (!Lanes.Shown(new View(Frame.Grab(area), area.X, area.Y, Cfg.Reel(game)), game)) return false;
        Lanes lanes = LanesNow = new Lanes(); double shown = Now, full = 0, tick = Now; double[] upAt = new double[4]; Status = "Reeling: playing the notes"; GameHits = 0;
        try
        {
            while (Running && Focused(out r) && Now - shown < 0.5)
            {
                double seenAt = Now; View v = new View(Frame.Grab(area), area.X, area.Y, Cfg.Reel(game));
                bool open = Lanes.Shown(v, game); if (open) { shown = Now; double p = Lanes.Progress(v, game); if (p > 0) full = p; }
                List<int> due = lanes.See(v, game, seenAt, Now + Taps / 1000.0); if (PeekLanes != null) PeekLanes(seenAt, lanes.Speed, lanes.NotesNow, due, open);
                foreach (int i in due)
                {
                    if (!open || lanes.Speed < 300 || lanes.Speed > 2500) continue; // the panel is closing: these keys would move the angler
                    if (upAt[i] > 0) KeyEdge(Lanes.Keys[i], false);
                    KeyEdge(Lanes.Keys[i], true); upAt[i] = Now + 0.05; GameHits++;
                }
                for (int i = 0; i < 4; i++) if (upAt[i] > 0 && Now >= upAt[i]) { KeyEdge(Lanes.Keys[i], false); upAt[i] = 0; }
                if (Trace != null) Trace.Add(new double[] { seenAt, lanes.Speed, full, GameHits });
                Thread.Sleep(1);
            }
        }
        finally { for (int i = 0; i < 4; i++) if (upAt[i] > 0) KeyEdge(Lanes.Keys[i], false); }
        BusySeconds += Now - tick; if (Now - shown < 0.5) return false; // stopped or paused in the middle: nothing to count
        Fill = full;
        if (full > 0.5) { Caught++; Status = "Caught one"; } else { Lost++; Status = "It got away"; }
        return true;
    }
    static void KeyEdge(byte vk, bool press) { Native.keybd_event(vk, (byte)Native.MapVirtualKey(vk, 0), press ? 0u : 2u, UIntPtr.Zero); }

    public string CastInfo = ""; // testing only: how the last cast went
    bool thin; // the meter is too small here to be more than a stripe
    int retries; bool meterWorks; // the power meter has been read at least once since Start

    static Frame Look(Rectangle area, bool widen) { return Frame.Grab(area); }
    // Returns 0 if interrupted, 1 if the line was cast, 2 if the game ignored the press.
    int Cast(Rectangle game, int extraHold, bool blind)
    {
        const double usual = 0.95; double noShow = 0.2 + 0.03 * retries; // seconds: a perfect hold when the meter cannot be read; how soon it must appear
        bool perfect = Cfg.CastMode == "Perfect"; double k = game.Height / 1009.0; Rectangle r;
        Rectangle area = new Rectangle(game.X + game.Width / 2 - (int)(330 * k), game.Y + (int)(game.Height * 0.25), (int)(660 * k), (int)(game.Height * 0.55));
        MoveTo(game.X + game.Width / 2, game.Y + game.Height / 2);
        int scenery = -99, found, thinAt = -99, thinSeen = 0; Frame before = null; // the meter stands on either side of the angler, depending on the camera
        if (!down) // a button still held from the last reel has already started this cast
        {
            Detector.Meter(Look(area, true), k, -99, out scenery);
            if (scenery >= 0)
            {
                // Either scenery that looks like a meter, which stays, or the fading meter of a line that is already on its way.
                double until = Now + 0.7;
                while (Now < until)
                {
                    if (!Wait(15)) return 0;
                    Detector.Meter(Look(area, true), k, -99, out found);
                    if (Math.Abs(found - scenery) > 60 * k) { meterWorks = true; CastInfo = "went out by itself"; return 1; }
                }
            }
            if (!Wait(12)) return 0;
            before = Frame.Grab(area); Mouse(true);
        }
        try
        {
            double start = Now, release = start + usual, slope = 0, from = 0; bool seen = false; List<double[]> climb = new List<double[]>();
            if (blind) return Wait(perfect ? (int)(usual * 1000) : 200 + Cfg.FastExtraMs + extraHold) ? 1 : 0;
            while (Now < release - 0.02)
            {
                if (!Running || !Focused(out r)) return 0;
                Frame look = Look(area, true); double t = Now - start, fill = Detector.Meter(look, k, scenery, out found); int stripe;
                if (fill < 0 && !seen && scenery < 0 && Detector.Thin(before, look, k, out stripe)) // twice in the same place, to be sure
                {
                    if (Math.Abs(stripe - thinAt) > 2) { thinAt = stripe; thinSeen = 1; }
                    else if (++thinSeen >= 2)
                    {
                        thin = meterWorks = true; meterAt = Now; CastInfo = "thin meter";
                        if (!perfect) return Wait(Cfg.FastExtraMs + extraHold) ? 1 : 0;
                        seen = true; // let go by time alone, unless the meter can still be read after all
                    }
                }
                if (fill >= 0)
                {
                    seen = meterWorks = true; thin = false; meterAt = Now;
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
                        if (rate > 0.25 && rate < 8 && full > t) { slope = rate; from = at; release = start + full - Taps / 1000.0; }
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
    // The game selects the shake button by itself now, so Enter alone presses it. Any other key would only take the selection away.
    void NavShake() { Key(0x0D); }

    bool ClickShake(Rectangle game, ref Point lastClick, ref double lastShake)
    {
        Rectangle area = Cfg.Shake(game); Point p;
        if (!Detector.Shake(Look(area, false), game.Height, out p)) return false;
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

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Native.SetProcessDPIAware(); Native.timeBeginPeriod(1);
        if ("i".ToUpper() != "I") CultureInfo.DefaultThreadCurrentCulture = Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture; // Turkish has another capital i, which would keep words from being recognized
        if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
        bool first;
        using (Mutex one = new Mutex(true, "FischMacroSingleInstance", out first))
        {
            if (!first && args.Length == 1 && args[0] == "--updated") try { first = one.WaitOne(15000); } catch (AbandonedMutexException) { first = true; } // the old version is still closing
            if (!first) { MessageBox.Show("Coconet is already open."); return 1; }
            Updater.Clean();
            Application.EnableVisualStyles();
            new MainForm().ShowDialog();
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
        MainForm m = new MainForm(); m.ShowInTaskbar = false; m.Show(); MainForm.Pump(700); m.Save(Path.Combine(dir, "ui.png")); m.Close();
        bool same = Worker.Continued(0.73, 0.7) && Worker.Continued(0.99, 0.3), fresh = !Worker.Continued(0.2, 0.7) && !Worker.Continued(0.35, 1.5) && !Worker.Continued(0.8, 3);
        pass &= same && fresh; log.AppendLine((same && fresh ? "PASS" : "FAIL") + " a reel that was out of sight for a moment counts once"); pass &= SpearTest.Run(log); pass &= RiposteTest.Run(log); pass &= SlasherTest.Run(log); pass &= RodsTest.Run(log); pass &= SetupTest.Run(log);
        log.AppendLine(pass ? "ALL PASSED" : "SOME FAILED");
        File.WriteAllText(Path.Combine(dir, "selftest.txt"), log.ToString());
        return pass ? 0 : 1;
    }
}
