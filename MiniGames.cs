// The special mini games some rods add to the reel. Everything here only looks at the screen.
// Each game watches its own part of the panel and tells the reel planner what it wants: places the bar has to be
// (or must not be) at a certain moment, moments when a click is welcome, or a key to press right now.
// PLUS marks what only the full app has: playing the mini games. The free app keeps what it takes to see and steer each rod.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// What a mini game asks of the reel planner. All times are "as seen on screen".
class Wish
{
    public List<double[]> Targets = new List<double[]>(); // time, x along the track, half width, weight: + the bar must cover it, - it must stay clear
    public List<double[]> Press; // null: click any time. Otherwise the only moments a press may land: from, best, to
    public List<double> Beats;   // moments that each need exactly one press, in order; the plan only chooses how long to hold
    public double MinGap;        // shortest time between a press and a release, 0 for no limit
    public double Reward;        // how much a well-timed click is worth to the planner
    public bool Notes;           // notes can fall at any moment: wait for them near the middle
    public double LeanFrom = -1, LeanTo; // lean the bar over this stretch, but only as far as the fish stays well on it
    public double Second = -1;   // where a second fish is that should be on the bar as well, or less than 0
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
    static readonly string[] Special = { "Black Fairy", "Lullaby", "Requiem", "Dreambreaker", "Tranquility Rod", "Pinion's Aria", "Meteoric Rod", "Apollo's Sunshot", "Noiseform", "Verdant Oath", "Rod of the Singularity", "Bellona's Waraxe", "Oppressor", "Fabulous Rod", "Darkheart", "Wingripper", Fork.Rod, "Luminescent Oath", "Ruinous Oath", "Nico's Yarncaster", "Halibut Harpoon" };
    static Windows.Media.Ocr.OcrEngine engine; static readonly object gate = new object();
    public static string Error = "";

    static string Letters(string s) { char[] c = new char[s.Length]; int n = 0; foreach (char x in s.ToLowerInvariant()) if (x >= 'a' && x <= 'z') c[n++] = x; return new string(c, 0, n); }

    // Small text makes letters look alike: Lullaby is often read as Luttaby. Such a mix-up counts as a third of a wrong letter.
    static readonly string[] Alike = { "ltifj", "oeca", "rnv", "uvw", "bhk", "gqy", "mnw", "sz", "dcl" };
    static int Swap(char a, char b) { if (a == b) return 0; if (a == '?' || b == '?') return 2; foreach (string s in Alike) if (s.IndexOf(a) >= 0 && s.IndexOf(b) >= 0) return 1; return 3; }
    static string Shapes(string s) // like Letters, but a symbol or digit in the middle of a word stays as an unknown letter
    {
        StringBuilder b = new StringBuilder(); s = s.ToLowerInvariant();
        for (int i = 0; i < s.Length; i++) if (s[i] >= 'a' && s[i] <= 'z') b.Append(s[i]); else if (s[i] == '1' || s[i] == '|') b.Append('l'); else if (s[i] == '0') b.Append('o'); else if (i > 0 && i + 1 < s.Length && s[i] > ' ' && s[i] != '\'' && s[i] != ',' && char.IsLetter(s[i - 1]) && char.IsLetter(s[i + 1])) b.Append('?');
        return b.ToString();
    }

    // Fewest wrong letters between the name and any stretch of the text, in thirds of a letter.
    static int Off(string text, string name)
    {
        string t = Shapes(text), k = Letters(name); int[] row = new int[k.Length + 1]; int best = 3 * k.Length;
        for (int j = 0; j <= k.Length; j++) row[j] = 3 * j;
        foreach (char c in t)
        {
            int diag = row[0]; row[0] = 0;
            for (int j = 1; j <= k.Length; j++) { int up = row[j]; row[j] = Math.Min(diag + Swap(c, k[j - 1]), Math.Min(up, row[j - 1]) + 3); diag = up; }
            best = Math.Min(best, row[k.Length]);
        }
        return best;
    }

    public static int Wrong(string text, string name) { return Off(text, name); } // in thirds of a letter
    public static bool Near(string text, string name) { return Off(text, name) <= Math.Max(3, Letters(name).Length / 2); } // one wrong letter in six, or more letters that just look alike
    public static bool IsBanned(string text) { return Off(text, "Stellarwave") <= 9 || Off(text, "Stellarwave Melody") <= 15; }
    static readonly System.Text.RegularExpressions.Regex Dotted = new System.Text.RegularExpressions.Regex(@"(?<![A-Za-z])[DO0][., ]{0,2}R[., ]{0,2}E[., ]{0,2}[DO0](?![A-Za-z])"); // too short a name to allow for a wrong letter
    public static string Match(string text) { if (Dotted.IsMatch(text)) return "D.R.E.D."; foreach (string s in Special) if (Off(text, s) <= (s.Length > 9 ? 5 : 4) && !(s == "Requiem" && Off(text, "Equipment") <= 8) && !(s == "Halibut Harpoon" && Off(text, "Halibut Harpoon Gun") <= 5)) return s; return ""; } // the Equipment Bag nearly spells Requiem

    // The game is in English. On a PC in another language the reader for that one may not know these letters, so take the best one there is.
    static Windows.Media.Ocr.OcrEngine Reader()
    {
        Windows.Globalization.Language latin = null; foreach (Windows.Globalization.Language l in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages) { if (l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(l); if (latin == null && l.Script == "Latn") latin = l; }
        return latin != null ? Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(latin) : Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
    }

    // The words in a picture, each with its box.
    static List<KeyValuePair<string, RectangleF>> Words(Bitmap src, int scale) { return Words(src, scale, ref engine); }
    static List<KeyValuePair<string, RectangleF>> Words(Bitmap src, int scale, ref Windows.Media.Ocr.OcrEngine engine)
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
                if (engine == null) engine = Reader();
                if (engine == null) { Error = "Windows has no text reader for it. Add English under Windows Settings, Time & language, Language"; return found; }
                Windows.Foundation.IAsyncOperation<Windows.Media.Ocr.OcrResult> op = engine.RecognizeAsync(sb);
                for (int i = 0; op.Status == Windows.Foundation.AsyncStatus.Started && i < 1000; i++) Thread.Sleep(2);
                foreach (Windows.Media.Ocr.OcrLine line in op.GetResults().Lines)
                    foreach (Windows.Media.Ocr.OcrWord x in line.Words)
                        found.Add(new KeyValuePair<string, RectangleF>(x.Text, new RectangleF((float)x.BoundingRect.X / scale, (float)x.BoundingRect.Y / scale, (float)x.BoundingRect.Width / scale, (float)x.BoundingRect.Height / scale)));
            }
        }
        return found;
    }

    public static double SlotSize { get { return slotNow; } } // how wide a hotbar slot is on screen
    public static List<KeyValuePair<string, RectangleF>> Read(Bitmap b, int scale)
    {
        lock (gate) try { return Words(b, scale); } catch (Exception e) { Error = e.Message; return new List<KeyValuePair<string, RectangleF>>(); }
    }

    static string Text(Bitmap b, int scale)
    {
        List<string> s = new List<string>(); foreach (KeyValuePair<string, RectangleF> w in Words(b, scale)) if (Letters(w.Key).Length > 1) s.Add(w.Key);
        return string.Join(" ", s.ToArray());
    }

    public static Rectangle Hotbar(Rectangle game) { return Hotbar(game, 69.3 * game.Height / 1009); }
    static Rectangle Hotbar(Rectangle game, double slot) { double k = slot / 69.3; return new Rectangle(game.X + game.Width / 2 - (int)(351 * k), game.Bottom - (int)(78 * k), (int)(702 * k), (int)(77 * k)); } // room for ten slots; fewer sit in the middle

    // The game keeps its slots 69 pixels wide in nearly every window, 62 in tiny ones and more with Windows scaling. The right size is
    // the one where no word runs across the line between two slots.
    static double slotNow = 69.3; static Size slotFor;
    static double Slot(Func<Rectangle, Bitmap> shot, Rectangle game)
    {
        List<double> sizes = new List<double>(); if (slotFor == game.Size) sizes.Add(slotNow); sizes.AddRange(new double[] { 69.3, 62.5, 69.3 * game.Height / 1009, 86.6, 104, 121, 138.6 });
        double best = 1e9, pick = 69.3;
        for (int i = 0; i < sizes.Count; i++)
        {
            if (sizes[i] < 25 || 7 * sizes[i] > game.Width) continue; double from, cut; int n;
            using (Bitmap b = shot(Hotbar(game, sizes[i]))) lock (gate) cut = Grid(b, Words(b, Math.Max(1, Math.Min(5, (int)Math.Round(230.0 / b.Height)))), out from, out n);
            if (Error != "") break; if (n >= 5 && cut == 0) { pick = sizes[i]; slotFor = game.Size; slotNow = pick; return pick; }
            double score = n == 0 ? 2 : cut / n + 0.01 * i; if (score < best) { best = score; pick = sizes[i]; }
        }
        return pick;
    }
    // How many words the lines between the slots would cut, and where the slots start. An odd or an even number of slots: the grid shifts by half a slot.
    static double Grid(Bitmap bar, List<KeyValuePair<string, RectangleF>> words, out double from, out int n)
    {
        double pitch = bar.Width * 69.3 / 702, best = 1e9; from = 0; n = 0; foreach (KeyValuePair<string, RectangleF> w in words) if (Letters(w.Key).Length > 1) n++;
        for (int half = 0; half < 2; half++)
        {
            double cut = 0, at = bar.Width / 2.0 - pitch * (half == 0 ? 4.5 : 5);
            foreach (KeyValuePair<string, RectangleF> w in words) if (Letters(w.Key).Length > 1) { double a = (w.Value.Left - at) / pitch, b = (w.Value.Right - at) / pitch; if (Math.Floor(a) != Math.Floor(b)) cut++; }
            if (cut < best) { best = cut; from = at; }
        }
        return best;
    }

    // Everything along the bottom of the game, for when the hotbar is not laid out as expected.
    public static Rectangle Strip(Rectangle game) { double k = game.Height / 1009.0; int half = Math.Min(game.Width / 2, (int)Math.Max(400, 520 * k)), h = (int)Math.Max(100, 150 * k); return new Rectangle(game.X + game.Width / 2 - half, game.Bottom - h, 2 * half, h); }

    // Looks for a special or banned rod anywhere in that strip: words right above and below each other belong together.
    public static string Search(Bitmap strip)
    {
        lock (gate) try
            {
                int scale = Math.Max(3, Math.Min(6, (int)Math.Ceiling(450.0 / strip.Height))); List<KeyValuePair<string, RectangleF>> words = Words(strip, scale); string found = "";
                foreach (KeyValuePair<string, RectangleF> w in words)
                {
                    if (Letters(w.Key).Length < 3) continue; float mid = w.Value.X + w.Value.Width / 2, high = w.Value.Height; List<KeyValuePair<string, RectangleF>> near = new List<KeyValuePair<string, RectangleF>>();
                    foreach (KeyValuePair<string, RectangleF> q in words) if (Math.Abs(q.Value.X + q.Value.Width / 2 - mid) < strip.Height * 0.25f && Math.Abs(q.Value.Y - w.Value.Y) < high * 4) near.Add(q);
                    near.Sort((a, b) => Math.Abs(a.Value.Y - b.Value.Y) > high * 0.6f ? a.Value.Y.CompareTo(b.Value.Y) : a.Value.X.CompareTo(b.Value.X));
                    string all = ""; foreach (KeyValuePair<string, RectangleF> q in near) all += (all == "" ? "" : " ") + q.Key;
                    if (IsBanned(all) || IsBanned(w.Key)) return Banned; if (found == "") found = Match(all);
                }
                return found;
            }
            catch (Exception) { return ""; }
    }

    // Reads the whole hotbar: the rod's name, which mini game goes with it if any, and how many slots hold something. False: a banned rod is there.
    public static bool Look(Func<Rectangle, Bitmap> shot, Rectangle game, out string name, out string kind, out int filled)
    {
        name = kind = ""; filled = 0; List<string> slots; double slot; try { slot = Slot(shot, game); } catch (Exception e) { Error = e.Message; slot = 69.3; } using (Bitmap b = shot(Hotbar(game, slot))) slots = Slots(b);
        foreach (string t in slots) if (IsBanned(t)) return false;
        if (IsBanned(string.Join(" ", slots.ToArray()))) return false;
        foreach (string t in slots) if (Letters(t).Contains("prog") || Letters(t).Contains("ressspe")) return true; // "+50% Progress Speed" under an open reel is no rod
        foreach (string t in slots) { if (t.Length > 3) filled++; if (name == "" && t.Length > 3) name = t; if (kind == "" && Match(t) != "") { kind = Match(t); name = t; } }
        if (kind == "") // no mini-game rod in the usual places: look along the whole bottom before calling it a regular one
        {
            using (Bitmap b = shot(Strip(game))) kind = Search(b);
            if (kind == Banned) return false; if (kind != "") name = kind;
        }
        return true;
    }

    // Text in each hotbar slot from left to right. Empty when the hotbar cannot be read.
    public static List<string> Slots(Bitmap bar)
    {
        List<string> slots = new List<string>(); int more = Math.Max(0, Math.Min(4, (int)Math.Ceiling(4 * 77.0 / bar.Height) - 4)); // small windows have small letters: enlarge them more
        lock (gate) try
            {
                double pitch = bar.Width * 69.3 / 702; List<KeyValuePair<string, RectangleF>> words = Words(bar, 3 + more); if (Error != "") return slots;
                if (words.Count == 0) // the text reader skips a single short word on a wide picture: try the middle slot by itself, then the two around the middle
                {
                    foreach (double at in new double[] { -0.5, -1, 0 }) for (int scale = 4 + more; scale <= 6 + more; scale += 2)
                        {
                            Rectangle r = Rectangle.Intersect(new Rectangle((int)(bar.Width / 2.0 + at * pitch), 0, (int)pitch, bar.Height), new Rectangle(0, 0, bar.Width, bar.Height));
                            using (Bitmap one = bar.Clone(r, PixelFormat.Format32bppRgb)) { string s = Text(one, scale); if (Letters(s).Length > 3) { slots.Add(s); break; } }
                        }
                    return slots;
                }
                double phase; int some; Grid(bar, words, out phase, out some);
                for (double x = phase; x < bar.Width - pitch / 2; x += pitch)
                {
                    Rectangle r = Rectangle.Intersect(new Rectangle((int)x, 0, (int)pitch, bar.Height), new Rectangle(0, 0, bar.Width, bar.Height)); if (r.Width < pitch * 0.8) continue;
                    using (Bitmap one = bar.Clone(r, PixelFormat.Format32bppRgb)) { string s = Text(one, 4 + more); if (more > 0 && Match(s) == "") { string again = Text(one, 6 + more); if (Match(again) != "" || IsBanned(again) || Letters(again).Length > Letters(s).Length + 2) s = again; } slots.Add(s); }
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
    public double FishAt = -1;       // where the fish is, for games that have to tell its marker from something else
    public virtual bool Patterned { get { return false; } }
    public virtual double Progress(Frame reel) { return double.NaN; } // for progress bars the usual reader cannot make out
    public virtual bool Bar(Frame reel, out double left, out double right) { left = right = 0; return false; } // when the rod shows its bar more clearly than the usual reader sees it
    public virtual bool Fish(Frame reel, out double x) { x = 0; return false; }
    // The fish marker is a tall dark capsule that sticks out above and below the bar and the zones.
    // sway: how far down, at most, the rod's panel may bob.
    protected static bool Capsule(Frame f, ref double lastFish, out double at, int sway = 0, int lift = 0) { return Capsule(f, ref lastFish, out at, sway, lift, 0) || Capsule(f, ref lastFish, out at, sway, lift, 3); }
    // cut: how many of its rows may be covered, by a slash that lies across it. Then it only counts near its last place.
    static bool Capsule(Frame f, ref double lastFish, out double at, int sway, int lift, int cut)
    {
        double k = f.W / 778.0, best = 14; int w = f.W; at = -1; int[] rows = { 77, 79, 81, 83, 86, 126, 129, 131, 133 }; // zone marks can cover its middle
        for (int dy = -lift; dy <= sway; dy += 2) // lift: how far up it may sit; in a small window everything is a little higher
            for (int x = (int)(2 * k); x < w - 2 * k; x++)
            {
                if (cut > 0 && Math.Abs(x / (double)w - lastFish) > 0.06) continue;
                bool dark = true; double contrast = 0; int n = 0, covered = 0; double[] mine = new double[rows.Length];
                for (int i = 0; i < rows.Length && dark; i++)
                {
                    int y = (int)((rows[i] + dy) * k); if (y >= f.H) continue; int o = y * w, m = 0; double c = 0;
                    for (int j = -1; j <= 1; j++) { int q = x + (int)(j * 2 * k); if (q < 0 || q >= w) continue; c += View.Lum(f.Px[o + q]); m++; }
                    mine[i] = c / m; if (mine[i] >= 50) dark = ++covered <= cut;
                }
                if (!dark) continue;
                for (int i = 0; i < rows.Length; i++)
                {
                    int y = (int)((rows[i] + dy) * k); if (y >= f.H) continue; int o = y * w; double a = 0, b = 0;
                    for (int j = 5; j <= 12; j += j < 7 ? 1 : 5) { int l = x - (int)(j * k), r = x + (int)(j * k); a = Math.Max(a, l >= 0 ? View.Lum(f.Px[o + l]) : 255); b = Math.Max(b, r < w ? View.Lum(f.Px[o + r]) : 255); } // it has a bright rim
                    n++; if (mine[i] < 50 || cut == 0) contrast += Math.Min(a, b) == 255 ? 0 : Math.Min(a, b) - mine[i];
                }
                double score = contrast / Math.Max(1, n) - 25 * Math.Min(1, Math.Abs(x / (double)w - lastFish) * 2);
                if (score > best) { best = score; at = (x + 0.5) / w; }
            }
        if (at < 0) return false; lastFish = at; return true;
    }
    public virtual bool There(View v) { return true; } // proof that the panel is still open, for when its text is hidden
    public virtual bool Own { get { return false; } } // reads both the bar and the fish by itself, so there is nothing to learn as a reel opens
    public virtual bool Opens(Frame reel) { return false; } // a panel without the usual text, recognized by its own look
    public virtual bool Blushes { get { return false; } } // turns red for other reasons than a snapped line
    public virtual bool Flips(double fill) { return false; } // holding moves the bar left instead of right
    public virtual bool Resets { get { return false; } } // its progress can really fall a long way at once
    public virtual bool Shoves { get { return false; } } // the whole panel gets pushed aside at times
    public virtual bool Falls { get { return false; } }  // what it watches moves across the screen, not with the panel
    public virtual double Shaky { get { return 0; } } // seconds the panel may be unreadable without the reel being over
    public virtual Rectangle Area(Rectangle track) { return Rectangle.Empty; }
    public virtual void See(View v, double t, double land) { } // land: the moment on screen when something pressed now takes effect

    public static MiniGame For(string rod)
    {
        switch (rod)
        {
            case "Black Fairy": return new Judgement();
            case "Pinion's Aria": return new Falling(true, 0, 25, 120);
            case "Lullaby": return new Metronome();
            case "Requiem": return new Tapping();
            case "Dreambreaker": return new Inverted();
            case "Apollo's Sunshot": return new Charge();
            case "Rod of the Singularity": return new BlackHole();
            case "Verdant Oath": return new Sprout();
            case "Noiseform": return new Beams();
            case "Meteoric Rod": return new Meteors();
            case "Oppressor": return new Riposte();
            case "Fabulous Rod": return new Slasher();
            case "Darkheart": return new Dark();
            case "Wingripper": return new Bat();
            case "Luminescent Oath": case "Ruinous Oath": return new Lumen();
            case "Nico's Yarncaster": return new Purr();
            case "Halibut Harpoon": return new Volley();
            case "D.R.E.D.": return new Truck();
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
        Wish.Reward = 4; Doing = "clicking for progress, slow enough not to snap";
    }
}

// Dreambreaker: past 40% the controls are reversed.
class Inverted : MiniGame
{
    public Inverted() { Doing = "reversing the controls past 40%"; }
    public override bool Flips(double fill) { return fill > 0.405; }

    // Its marker is always the same grey blue. Black slashes cross the panel and can hide it for a moment; it stays where it was then.
    double was = -1, mid = 0.5; int hidden, reads; readonly List<double> widths = new List<double>();
    public override bool Own { get { return reads > 5; } } // a skin may look different: only once it has proven to know the panel

    // The bar is plain white. Its marker, its arrow and passing slashes make holes in it, so the outermost white counts. It keeps its width:
    // when a slash covers one end, the other end tells where it is.
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int first = -1, last = -1, start = -1, white = 0; left = right = 0;
        for (int x = 0; x <= f.W; x++)
        {
            int n = 0, rows = 0; if (x < f.W) for (double y = 92; y <= 118; y += 2, rows++) { int p = f.Px[(int)(y * k) * f.W + x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; if (Math.Min(r, Math.Min(g, b)) > 205) n++; }
            bool on = x < f.W && n >= rows * 0.5; if (on) { white++; if (start < 0) start = x; } else if (start >= 0) { if (x - start >= 5 * k) { if (first < 0) first = start; last = x; } start = -1; }
        }
        double wide = (last - first) / (double)f.W; if (first < 0 || wide < 0.12 || white < (last - first) * 0.5) return false;
        left = first / (double)f.W; right = last / (double)f.W; double usual = wide;
        if (widths.Count >= 8) { List<double> s = new List<double>(widths); s.Sort(); usual = s[s.Count / 2]; } if (widths.Count < 60) widths.Add(wide);
        if (wide > usual * 1.05) return false;
        if (wide < usual * 0.96) { if (Math.Abs(left + usual / 2 - mid) < Math.Abs(right - usual / 2 - mid)) right = left + usual; else left = right - usual; if (Math.Abs((left + right) / 2 - mid) > 0.1) return false; }
        mid = (left + right) / 2; reads++; return true;
    }

    public override bool Fish(Frame f, out double x)
    {
        double k = f.W / 778.0; int wide = Math.Max(3, (int)Math.Round(8 * k)), rows = 0, sum = 0, best = 0, at = 0; int[] n = new int[f.W];
        for (double y = 84; y <= 130; y += 2, rows++) for (int i = 0; i < f.W; i++) { int p = f.Px[(int)(y * k) * f.W + i]; if (Math.Abs(((p >> 16) & 255) - 67) < 15 && Math.Abs(((p >> 8) & 255) - 75) < 15 && Math.Abs((p & 255) - 92) < 15) n[i]++; }
        for (int i = 0; i < f.W; i++) { sum += n[i]; if (i >= wide) sum -= n[i - wide]; if (sum > best) { best = sum; at = i; } }
        double l, r0; bool open = Bar(f, out l, out r0) || RodEye.HintShown(f); // with the panel gone, only an undoubted marker counts, so the next cast does not have to wait
        if (best >= rows * wide * (open ? 0.4 : 0.8)) { was = (at - wide / 2.0 + 1) / f.W; hidden = 0; } else hidden++;
        x = was; return was >= 0 && hidden < (open ? 40 : 6);
    }
}

// Apollo's Sunshot: a charge meter rides right above the bar, as wide as the bar itself. Once it is full and yellow,
// a click with the fish on the bar is worth a big step of progress.
class Charge : MiniGame
{
    int wasFull;
    public Charge() { Doing = "firing the charge when it is full"; }
    // The fish swims over the text above the reel and hides it, so the panel itself tells whether the reel is still open.
    int reads; public override bool Own { get { return reads > 5; } } public override double Shaky { get { return 0.2; } } // a skin may look different: only once it has proven to know the panel

    static double Lum(int p) { return ((p >> 16) & 255) * 0.3 + ((p >> 8) & 255) * 0.59 + (p & 255) * 0.11; }
    // The marker is two light lines 8 or 9 pixels apart with darkness between them, reaching well above and below the track.
    public override bool Fish(Frame f, out double at)
    {
        double k = f.W / 778.0, best = 0; at = 0; int inside = Math.Max(1, (int)Math.Round(2 * k)); double need = k > 0.8 ? 45 : 25;
        for (int apart = Math.Max(3, (int)(7.5 * k)); apart <= (int)Math.Ceiling(9.5 * k); apart++)
            for (int x = 1; x + apart < f.W - 1; x++)
            {
                int rows = 0, good = 0; double sum = 0;
                for (double y = 75; y <= 134; y += 2.5, rows++)
                {
                    int row = (int)(y * k) * f.W, p = f.Px[row + x], q = f.Px[row + x + apart]; double a = Lum(p), b = Lum(q), dark = Math.Max(Lum(f.Px[row + x + apart / 2]), Math.Min(Lum(f.Px[row + x + inside]), Lum(f.Px[row + x + apart - inside])));
                    if (a - dark > need && b - dark > need && Math.Abs(a - b) < 45) { good++; sum += Math.Min(Math.Min(a, b) - dark, 90); }
                    else if (rows - good > 8) break;
                }
                if (good >= 17 && sum > best) { best = sum; at = (x + apart / 2.0 + 0.5) / f.W; }
            }
        double l, r; if (best > 0 && Bar(f, out l, out r)) reads++;
        return best > 0;
    }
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
        bool full = bestYellow > best * 0.8; if (!full) wasFull = 0; else if (wasFull++ == 0) Hits++;
        Wish.MinGap = full ? 0.034 : 0; Wish.Reward = full ? 6 : 0;
        return true;
    }
}

// Rod of the Singularity: the bar starts off to one side and sometimes goes dark, but its glowing outline stays.
class BlackHole : MiniGame
{
    double lastFish = 0.5;
    public BlackHole() { Doing = "following the glowing outline"; }

    // Its progress bar is bright orange where it is filled and dull brown where it is not, and bobs up and down with the panel.
    public override double Progress(Frame f)
    {
        double k = f.W / 778.0, best = -1; int a = (int)Math.Round(182 * k), b = (int)Math.Round(595 * k);
        for (int y = (int)(140 * k); y < f.H; y++)
        {
            int end = a, miss = 0, rest = 0, dull = 0;
            for (int x = a; x < b; x++) { int p = f.Px[y * f.W + x], r = (p >> 16) & 255, g = (p >> 8) & 255; if (r > 222 && g > 115) { end = x + 1; miss = 0; } else if (++miss > 5 * k) break; }
            if (end - a < 8 * k) continue; for (int x = end + (int)(4 * k); x < b; x += 2) { int p = f.Px[y * f.W + x], r = (p >> 16) & 255, g = (p >> 8) & 255; rest++; if (r > 85 && r < 175 && g < 150) dull++; }
            if (dull >= rest * 0.85) best = Math.Max(best, (end - a) / (double)(b - a));
        }
        return best;
    }
    public override bool Own { get { return true; } }
    public override bool Fish(Frame f, out double at) { return Capsule(f, ref lastFish, out at, 14, 8); }
    static bool Vivid(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255, top = Math.Max(r, Math.Max(g, b)); return r > 112 && r >= b - 12 && top - Math.Min(r, Math.Min(g, b)) > 56; }
    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int w = f.W, best = 0, end = 0; left = right = 0;
        for (int dy = -8; dy <= 14; dy++) // the whole panel bobs up and down, and sits higher in a small window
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

    // The filled part of its progress bar is bright green, the rest nearly black. Scenery behind the panel cannot be mistaken for that.
    public override double Progress(Frame f) { for (int up = 0; up <= 7; up++) { double p = Progress(f, up); if (p >= 0) return p; } return -1; } // in a small window it sits a little higher
    static double Progress(Frame f, int up)
    {
        double k = f.W / 778.0; int a = (int)Math.Round(181 * k), b = (int)Math.Round(597 * k), end = a; int[] rows = { (int)Math.Round((162 - up) * k), (int)Math.Round((164 - up) * k), Math.Min(f.H - 1, (int)Math.Round((165 - up) * k)) };
        Func<int, int> kind = x => { int green = 0, dark = 0; foreach (int y in rows) { int p = f.Px[y * f.W + x], r = (p >> 16) & 255, g = (p >> 8) & 255, l = p & 255; if (g > 110 && g > r + 28 && g > l + 28) green++; else if (g < 90) dark++; } return green >= 2 ? 1 : dark >= 2 ? -1 : 0; };
        int miss = 0; for (int x = a; x < b; x++) { if (kind(x) == 1) { end = x + 1; miss = 0; } else if (++miss > 5 * k) break; }
        if (end == a) return -1; int rest = 0, black = 0; for (int x = end + (int)(4 * k); x < b; x += 2) { rest++; if (kind(x) == -1) black++; }
        return black < rest * 0.8 ? -1 : Math.Min(1, (end - a) / (double)(b - a));
    }
    public Sprout() { Doing = "keeping the fish on the green"; }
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
        double at; if (!Fish(f, out at)) at = -1; int bestGap = 0;
        for (int i = 1; i < runs.Count; i++)
        {
            int a = runs[i - 1][1] + 1, b = runs[i][0]; if (at >= 0 && b - a < 16 * k && at * w > a - 2 * k && at * w < b + 2 * k) continue; // only the marker
            if (b - a > bestGap) { bestGap = b - a; left = a / (double)w; right = b / (double)w; }
        }
        if (bestGap < 4 * k)
        {
            left = WholeL; right = WholeR; // the green has not opened yet
            if (last - first < 100 * k) // at the end of the track a brown block slides out of view, but the green stays
            {
                if (first < 260 * k && first < w - last) { left = 0; right = first / (double)w; } else if (last > 518 * k) { left = (last + 1.0) / w; right = 1; } else return false;
            }
        }
        double least = 14 / 778.0; if (right - left < least) { double mid = Math.Max(least / 2, Math.Min(1 - least / 2, (left + right) / 2)); left = mid - least / 2; right = mid + least / 2; }
        return true;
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
    const double Delay = 2.21; double[] before; double lastFlash = -9, zonesAt = -1, zonesSeen = -9; int sign = -1; readonly double[] strength = new double[3];
    public readonly double[] Zones = { -1, -1, -1 }; // where the green, white and black zones are
    public int Sign { get { return sign; } }
    double Least { get { int struck = zonesAt < 0 ? 0 : lastT > zonesAt + Delay ? Hits : Hits - 1; return Math.Pow(0.72, struck) - 0.01; } } // one step smaller per strike at most
    double lastT; public override double Shaky { get { return zonesAt > 0 && lastT > zonesAt + Delay - 0.35 && lastT < zonesAt + Delay + 1 ? 0.9 : 0.2; } } // the strike shakes the panel
    public Beams() { Doing = "waiting for a sign"; }
    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0; return new Rectangle(track.X + track.Width / 2 - (int)(112 * k), track.Y - (int)(430 * k), (int)(224 * k), (int)(228 * k)); }
    public override bool Own { get { return true; } } public override bool Shoves { get { return true; } }

    // Right along its lower outline the bar darkens the scenery; the row just below that is untouched. The panel can sit a few
    // rows higher or lower than usual. The track has an outline too, but one row further up, so the lowest one is the bar's.
    int outline; // where it was last found, in rows from the usual place
    readonly List<double> widths = new List<double>(); double was = -1;
    // The bar keeps its size during a reel. When one that is cut short or run together is seen, its good end tells where the bar is.
    public override bool Bar(Frame f, out double left, out double right)
    {
        if (byEnds >= 8) // its width is known by now
        {
            double l, r; if (Ends(f, out l, out r)) foreach (double level in Levels) if (level >= Least && Math.Abs(r - l - size * level) < 2.0 / f.W) { shrunk = level; if (level == 1) usualSize = size; lost = same = 0; was = left = l; right = r; return true; }
            if (Pair(f, size * shrunk, was, out left)) { lost = 0; if (shrunk == 1) usualSize = size; was = left; right = left + size * shrunk; return true; }
            double small = shrunk * 0.72; if (++lost > 2 && shrunk > 0.4 && small >= Least && Pair(f, size * small, was, out left)) { if (++same >= 4) { shrunk = small; same = lost = 0; } was = left; right = left + size * small; return true; }
            if (lost < 60 && was < 0.03) { left = 0; right = size * shrunk; return true; } // it rests against an edge, where its outer line can hardly be told apart
            if (lost < 60 && was + size * shrunk > 0.97) { right = 1; left = 1 - size * shrunk; return true; }
            if (lost > 60) { lost = byEnds = 0; usualSize = 0; shrunk = 1; } // it may have been learned wrong
            right = 0; return false;
        }
        if (Ends(f, out left, out right))
        {
            double seen = right - left; if (Math.Abs(seen - size) < 3.0 / f.W) byEnds++; else { byEnds = 1; size = seen; }
            if (Math.Abs(seen - usualSize) < 3.0 / f.W) byEnds = 8; // the same as in the last reel
            else if (usualSize > 0 && Pair(f, usualSize, was, out left)) { right = left + usualSize; if (byEnds >= 8 && ++odd < 25) byEnds = 7; } // it takes more to believe in a new one
            was = left; return true;
        }
        if (usualSize > 0 && Pair(f, usualSize, was, out left)) { was = left; right = left + usualSize; return true; }
        if (!Lowest(f, out left, out right)) return false;
        double wide = right - left; if (widths.Count < 60) widths.Add(wide); if (widths.Count < 8) { was = left; return true; }
        double[] all = widths.ToArray(); Array.Sort(all); double usual = all[all.Length / 2];
        if (Math.Abs(wide - usual) > usual * 0.06)
        {
            double a = left, b = right - usual, at = Math.Abs(a - was) < Math.Abs(b - was) ? a : b; if (Math.Abs(at - was) > 0.12) return false;
            left = Math.Max(0, Math.Min(1 - usual, at)); right = left + usual;
        }
        was = left; return true;
    }
    static readonly double[] Levels = { 1, 0.72, 0.72 * 0.72, 0.72 * 0.72 * 0.72 }; // every hit on a wrong zone makes the bar 28% smaller
    // Both ends of the track carry a cap: two white columns with two black ones outside. The scenery never looks like that.
    public override bool There(View v)
    {
        if (v == null) return true; int reach = 26;
        for (int dy = 0; dy <= 12; dy += 4) for (int up = -1; up <= (dy == 0 ? -1 : 1); up += 2) for (int side = 0; side < 2; side++) for (int d = -reach; d <= reach; d++)
                    {
                        int x = (side == 0 ? v.Track.X : v.Track.Right) + d, outward = side == 0 ? -1 : 1, good = 0;
                        for (int i = 0; i < 9 && good + 9 - i >= 7; i++)
                        {
                            int y = (int)(v.Track.Y + (5 + 3 * i) * v.K) + dy * up; if (View.Low(v.At(x, y)) < 165 || View.Low(v.At(x + outward, y)) < 165) continue;
                            if (View.Lum(v.At(x + 2 * outward, y)) < 60 && View.Lum(v.At(x + 3 * outward, y)) < 60 && View.Lum(v.At(x - 2 * outward, y)) < 130) good++;
                        }
                        if (good >= 7) return true;
                    }
        return false;
    }
    static double usualSize; double shrunk = 1; int same; int lost, odd; // the size it had in the last reel
    int byEnds; double size; // how often in a row the two ends were seen equally far apart, and how far that is
    // The bar gets dim while the fish is outside of it, and then only the thin dark lines at its ends give it away: two of them, exactly one bar apart.
    static bool Pair(Frame f, double size, double was, out double left)
    {
        double k = f.W / 778.0; int w = f.W, n = (int)Math.Round(size * w) - 1, off = Math.Max(3, (int)Math.Round(4 * k)); double[] line = new double[w]; left = 0;
        for (int i = 0; i < 12; i++)
        {
            int o = (int)((85 + 2.9 * i) * k) * w;
            for (int x = 0; x < w; x++)
            {
                int at = View.Lum(f.Px[o + x]), a = x >= off ? View.Lum(f.Px[o + x - off]) : -1, b = x + off < w ? View.Lum(f.Px[o + x + off]) : -1; if (a < 0) a = b; if (b < 0) b = a; // at an edge only the inner side counts
                if (at < 60) line[x] += Math.Max(0, Math.Min(30, (a + b) / 2.0 - at)) * (Math.Min(a, b) > at + 4 ? 1 : 0.5) / 12;
            }
        }
        double best = 0; int found = -1;
        for (int x = 0; x + n < w; x++)
            for (int d = -1; d <= 1; d++)
            {
                if (x + n + d >= w) continue; double p = line[x], q = line[x + n + d], s = Math.Min(p, q) + 0.3 * Math.Max(p, q) - 12 * Math.Min(1, Math.Abs(x / (double)w - was) * 6) - Math.Abs(d);
                if (Math.Min(p, q) > (Math.Abs(x / (double)w - was) < 0.04 ? 2 : 4) && s > best) { best = s; found = x; }
            }
        if (found < 0) return false; left = found / (double)w; return true;
    }
    // Each end of the bar is a thin dark line over its full height, with the bright bar right beside it. The fish marker looks the same
    // but sits inside, so the outermost pair with a bright stretch in between is the bar. This works at any window size.
    static bool Ends(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0; int w = f.W, near = Math.Max(3, (int)Math.Round(4 * k)); left = right = 0; List<int> a = new List<int>(), b = new List<int>(); int[] lit = new int[w + 1], rows = new int[8];
        for (int i = 0; i < rows.Length; i++) rows[i] = (int)((91 + 3 * i) * k) * w;
        for (int x = 0; x < w; x++)
        {
            int l = 0, r = 0, on = 0;
            foreach (int o in rows)
            {
                int at = View.Lum(f.Px[o + x]); if (at > 70) on++; if (at > 55) continue;
                if (x + near < w && View.Lum(f.Px[o + x + near]) > at + 50) l++; if (x >= near && View.Lum(f.Px[o + x - near]) > at + 50) r++;
            }
            lit[x + 1] = lit[x] + (on >= 6 ? 1 : 0); if (l >= 7) a.Add(x); if (r >= 7) b.Add(x);
        }
        double best = 90 * k;
        foreach (int x in a) foreach (int y in b) if (y - x > best && y - x < 740 * k && lit[y] - lit[x] > (y - x) * 0.75) { best = y - x; left = x / (double)w; right = (y + 1.0) / w; }
        return right > 0;
    }
    bool Lowest(Frame f, out double left, out double right)
    {
        int most = Math.Max(3, (int)Math.Ceiling(5 * f.W / 778.0)); left = right = 0;
        for (int d = Math.Min(most, outline + 1); d >= outline; d--) if (BarAt(f, d, out left, out right)) { outline = d; return true; }
        for (int d = most; d >= -most; d--) if (BarAt(f, d, out left, out right)) { outline = d; return true; }
        return false;
    }
    static bool BarAt(Frame f, int down, out double left, out double right)
    {
        double k = f.W / 778.0; int a = (int)Math.Round(126 * k) + down, b = (int)Math.Round(128.5 * k) + down, run = 0, gap = 0, best = 0, end = 0, on = 0, bestOn = 0; left = right = 0; if (b >= f.H) return false;
        for (int x = 0; x <= f.W; x++)
        {
            bool dark = false; if (x < f.W) { int u = View.Lum(f.Px[a * f.W + x]), v = View.Lum(f.Px[b * f.W + x]); dark = u < v * 0.8 && v > 12; }
            if (dark) { run += gap + 1; gap = 0; on++; if (run > best) { best = run; end = x; bestOn = on; } } else if (run > 0 && ++gap > 16 * k) run = gap = on = 0;
        }
        if (best < 90 * k || best > 740 * k || bestOn < best * 0.7) return false; // nearly the whole track: control enchants can make the bar very wide
        right = Math.Min(1, (end + 2) / (double)f.W); left = Math.Max(0, right - (best + 3) / (double)f.W); return true;
    }

    public override bool Fish(Frame f, out double at) { return Capsule(f, ref lastFish, out at); }
    double lastFish = 0.5;

    // The small white mark in the middle of each zone, and the color of the zone around it.
    void FindZones(View v)
    {
        Zones[0] = Zones[1] = Zones[2] = -1; double k = v.K, y = v.Track.Y + 19 * k; double[] score = new double[3];
        for (double x = 47; x < 731; x += 2)
        {
            int white = 0, n = 0;
            for (double dy = -4; dy <= 6; dy += 2) for (double dx = -7; dx <= 7; dx += 1.75) { n++; if (View.Low(v.At(v.Track.X + (x + dx) * k, y + dy * k)) > 200) white++; }
            if (white < n * 0.45) continue;
            double r = 0, g = 0, b = 0; int m = 0, glare = 0;
            for (double dy = -10; dy <= 10; dy += 4) for (double dx = 16; dx <= 40; dx += 3) for (int side = -1; side <= 1; side += 2) { int p = v.At(v.Track.X + (x + side * dx) * k, y + dy * k); r += (p >> 16) & 255; g += (p >> 8) & 255; b += p & 255; m++; if (View.Low(p) > 200) glare++; }
            r /= m; g /= m; b /= m; if (glare > m / 6) continue;
            int kind = r < 62 && g < 70 && b < 62 ? 2 : g > r + 45 && g > b + 25 ? 0 : g < r + 32 && r > 75 ? 1 : -1;
            if (kind >= 0 && white > score[kind]) { score[kind] = white; Zones[kind] = x / 778; }
        }
    }

    public override void See(View v, double t, double land)
    {
        lastT = t; double[] now = new double[3]; int n = 0; Rectangle a = Area(v.Track);
        for (int y = a.Y; y < a.Bottom; y += 7) for (int x = a.X; x < a.Right; x += 7) { int p = v.At(x, y); if (p == -1) continue; now[0] += (p >> 16) & 255; now[1] += (p >> 8) & 255; now[2] += p & 255; n++; }
        for (int i = 0; i < 3; i++) now[i] /= Math.Max(1, n);
        if (before != null)
        {
            double r = now[0] - before[0], g = now[1] - before[1], b = now[2] - before[2], size = Math.Abs(r) + Math.Abs(g) + Math.Abs(b); int kind = -1;
            if (g > 8 && r < g * 0.45) kind = 0; else if (r > 8 && g > 8 && b > 8) kind = 1; else if (r < -8 && g < -8 && b < -8) kind = 2;
            else if (r < -20 && b < -20 && g > -10) kind = 0;
            if (kind >= 0 && size > 30 && t - zonesSeen > 0.6) // the beams flash too
            {
                if (t - lastFlash > 1.5) { strength[0] = strength[1] = strength[2] = 0; }
                lastFlash = t; strength[kind] += size; sign = strength[0] >= strength[1] && strength[0] >= strength[2] ? 0 : strength[1] >= strength[2] ? 1 : 2; Doing = "sign: " + new string[] { "green circle", "white square", "black triangle" }[sign];
            }
        }
        before = now; Wish.Targets.Clear(); double[] old = (double[])Zones.Clone(); FindZones(v); int seen = 0; for (int i = 0; i < 3; i++) if (Zones[i] >= 0) seen++;
        if (seen >= 2) { if (t - zonesSeen > 0.5 && (zonesAt < 0 || t - zonesAt > Delay + 0.4)) { zonesAt = t; Hits++; } zonesSeen = t; }
        bool coming = zonesAt > 0 && t < zonesAt + Delay + 0.2; // the plan stands until the strike, even when flashes and slashes hide the marks
        for (int i = 0; i < 3; i++) if (Zones[i] < 0 && (coming && t > zonesAt || t - zonesSeen < 0.4)) Zones[i] = old[i]; // covered by the fish for a moment
        if (sign < 0 || !coming && t - zonesSeen > 0.4) { if (t - zonesSeen > 0.4 && t - lastFlash > 3) { sign = -1; Doing = "waiting for a sign"; } return; }
        if (Zones[sign] < 0) return;
        // Planned like a falling note, with the whole zone well inside the bar. A little early and a little late count too: the moment is not known to the split second.
        for (int i = -1; i <= 1; i++) Wish.Targets.Add(new double[] { zonesAt + Delay + 0.08 * i, Zones[sign], 0.035, 60, 0.6 });
    }
}

// Black Fairy: some seconds into the reel a knife appears above the panel and a dark line sweeps across it, from either side.
// The action key has to be pressed as the line crosses the big hole in the middle.
class Judgement : MiniGame
{
    // The knife hangs a fixed way above the panel, whatever the shape of the window. The sign with the key name is still looked for a bit
    // above and below that, as the panel's own place is only known to a few pixels, and the knife is found from there.
    const double Middle = 960, Left = 733, Right = 1185, High = -179, Reach = 34, Top = -136, Low1 = -66; // across: on a 1920 wide game; High: the middle of the sign from the top of the track; the rest: from the middle of the sign
    public double Cursor, Sign = double.NaN; double since = -1, lastBadge = -1, tapped = -9; double[] most; readonly List<double[]> line = new List<double[]>();
    public Judgement() { Doing = "waiting for the knife"; }
    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0, y = High; return new Rectangle(track.X + (int)(140 * k), track.Y + (int)((y + Top - Reach - 4) * k), (int)(500 * k), (int)((Reach * 2 - Top + 30) * k)); }

    static double X(View v, double x) { return v.Track.X + (x - 571) * v.K; }
    static double Y(View v, double y) { return v.Track.Y + y * v.K; }

    // The key name under the knife: a white label with dark letters on a dark diamond. y: its middle. Returns how white it is, or 0.
    static double Badge(View v, double y0)
    {
        int white = 0, dark = 0, n = 0, side = 0, sides = 0;
        for (double y = y0 - 7; y <= y0 + 7; y += 1.75) for (double x = 930; x <= 992; x += 2) { int p = v.At(X(v, x), Y(v, y)); if (p == -1) return 0; int l = View.Lum(p); n++; if (l > (v.K < 0.8 ? 175 : 200)) white++; else if (l < (v.K < 0.8 ? 140 : 90)) dark++; } // tiny letters blur into their label
        if (white <= n * 0.35 || dark <= n * 0.1) return 0;
        for (double y = y0 - 3; y <= y0 + 8; y += 2) for (double x = 906; x <= 916; x += 2) { sides += 2; if (View.Lum(v.At(X(v, x), Y(v, y))) < 110) side++; if (View.Lum(v.At(X(v, 1920 - x), Y(v, y))) < 110) side++; }
        for (double y = 15; y <= 19; y += 2) for (double x = 945; x <= 975; x += 3) { sides += 2; if (View.Lum(v.At(X(v, x), Y(v, y0 - y))) < 110) side++; if (View.Lum(v.At(X(v, x), Y(v, y0 + y))) < 110) side++; }
        return side > sides * 0.75 ? white / (double)n : 0;
    }
    bool Badge(View v)
    {
        double mid = High, best = 0, at = 0, sum = 0; if (since >= 0 && Badge(v, Sign) > 0) return true;
        for (double y = mid - Reach; y <= mid + Reach; y += 1.5) { double b = Badge(v, y); if (b <= 0) continue; double q = b * b * b * b; best += q; sum += q * y; }
        if (best <= 0) return false; at = sum / best; Sign = at; return true;
    }
    public override void See(View v, double t, double land)
    {
        Tap = false;
        if (!Badge(v)) { if (t - lastBadge > 0.15) { since = -1; most = null; line.Clear(); Doing = "waiting for the knife"; } return; }
        lastBadge = t; if (since < 0) since = t; Doing = "timing the knife";
        if (t - since < 0.08) return; // still sliding in
        int w = (int)((Right - Left) / 2); double[] now = new double[w];
        for (int i = 0; i < w; i++) { double s = 0; int n = 0; for (double y = Sign + Top; y <= Sign + Low1; y += 4) { s += View.Lum(v.At(X(v, Left + 2 * i), Y(v, y))); n++; } now[i] = s / n; }
        if (most == null) most = (double[])now.Clone();
        double best = 0; int at = -1;
        for (int i = 2; i < w - 2; i++) { double s = 0; for (int j = -2; j <= 2; j++) s += most[i + j] - now[i + j]; if (s > best) { best = s; at = i; } }
        for (int i = 0; i < w; i++) most[i] = Math.Max(most[i], now[i]);
        Cursor = at >= 0 && best > 5 * 14 ? Left + 2 * at : -1;
        if (Cursor > 0) line.Add(new double[] { t, Cursor });
        while (line.Count > 8) line.RemoveAt(0);
        double cross = since + 0.70, at0, slope; // roughly right even when the line cannot be followed
        if (line.Count >= 5 && Line(line, 1, out at0, out slope) && Math.Abs(slope) > 150 && Math.Abs(slope) < 900)
        {
            double worst = 0; foreach (double[] p in line) worst = Math.Max(worst, Math.Abs(at0 + slope * p[0] - p[1]));
            if (worst < 14) cross = (Middle - at0) / slope;
        }
        if (land >= cross + 0.018 && land < cross + 0.08 && t - tapped > 1) { Tap = true; tapped = t; Hits++; }
    }
}

// Lullaby: a needle swings over a half ring with a bright section at the top and at both ends. A click while it is over
// a section helps; a click anywhere else costs progress. The swing is perfectly steady, so everything seen of it during the
// last few seconds goes into one estimate of its rhythm, and every beat gets one press at its exact moment.
class Metronome : MiniGame
{
    const int N = 181; const double Swing = 64, Keep = 4.5; // -90 to 90 degrees from straight up; the needle's path is close to this sine up to 55 degrees
    public static double Shift = 0; // seconds a press should land after the needle is seen on the middle of a section
    static double lastHalf = 0.75;  // measured: one swing from side to side takes 0.750 s
    readonly double[] floor = new double[N]; double began = -1, lastT, lastGood = -9, searched = -9; readonly double[] bright = { -9, -9 }; // when the top and end sections were last seen
    readonly List<double[]> seen = new List<double[]>(); // time, angle
    public double Angle = double.NaN, Phase, Half = lastHalf, Fits; bool other; public bool Locked; // Phase: a moment the needle is straight up, moving right
    public Metronome() { for (int i = 0; i < N; i++) floor[i] = 255; Wish.Press = new List<double[]>(); Wish.MinGap = 0.034; Doing = "learning the beat"; }
    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0; return new Rectangle(track.X + track.Width / 2 - (int)(172 * k), track.Y - (int)(172 * k), (int)(344 * k), (int)(172 * k)); }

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
    double Miss(double phase, double half, double stop)
    {
        double sum = 0; for (int i = seen.Count - 1; i >= 0 && sum < stop; i--) { double d = seen[i][1] - Swing * Math.Sin(Math.PI * (seen[i][0] - phase) / half); sum += Math.Min(d * d, 150); }
        return sum;
    }
    // Finds the rhythm from nothing: tries every phase for each swing time.
    void Search(double from, double to)
    {
        double best = double.MaxValue, t0 = seen[seen.Count - 1][0];
        for (double h = from; h <= to; h += 0.01) for (double o = 0; o < 2 * h; o += 0.012) { double e = Miss(t0 - o, h, best); if (e < best) { best = e; Phase = t0 - o; Half = h; } }
    }
    void Refine(double t)
    {
        Phase += 2 * Half * Math.Round((t - Phase) / (2 * Half)); // the newest upright moment, so that changing the swing time hardly moves it
        double span = seen[seen.Count - 1][0] - seen[0][0], best = Miss(Phase, Half, double.MaxValue), sp = 0.012, sh = other && span > 1.2 ? 0.004 : 0;
        while (sp > 0.0004)
        {
            bool better = false;
            for (int i = 0; i < 8; i++)
            {
                double p = Phase + (i < 2 ? (i == 0 ? sp : -sp) : i < 4 ? 0 : ((i & 1) == 0 ? sp : -sp)), h = Half + (i < 2 ? 0 : i < 4 ? (i == 2 ? sh : -sh) : i < 6 ? sh : -sh);
                if (sh == 0 && i >= 2) break; double e = Miss(p, h, best); if (e < best) { best = e; Phase = p; Half = h; better = true; }
            }
            if (!better) { sp /= 2; sh /= 2; }
        }
        int good = 0; foreach (double[] q in seen) if (Math.Abs(q[1] - Swing * Math.Sin(Math.PI * (q[0] - Phase) / Half)) < 11) good++;
        Fits = good / (double)seen.Count;
    }

    public override void See(View v, double t, double land)
    {
        if (began < 0) { began = lastT = t; }
        double cx = v.Track.X + v.Track.Width / 2.0 - 0.5, cy = v.Track.Y + 7 * v.K, dt = t - lastT; lastT = t; double[] now = new double[N];
        for (int i = 0; i < N; i++)
        {
            double a = (i - 90) * Math.PI / 180, s = 0; int n = 0;
            for (double r = 134; r <= 158; r += 3) { int p = v.At(cx + r * v.K * Math.Sin(a), cy - r * v.K * Math.Cos(a)); if (p == -1) continue; s += View.Low(p); n++; }
            now[i] = n > 0 ? s / n : 0; floor[i] = Math.Min(floor[i] + 15 * dt, now[i]);
        }
        if (floor[90] >= 50 && floor[86] >= 50) bright[0] = t; if (floor[14] >= 50 || floor[166] >= 50) bright[1] = t;
        // The needle shows up white on the black parts of the ring.
        Angle = double.NaN; double best = 60 * 11; int at = -1;
        for (int i = 32; i < N - 32; i++) // the ends glow when a click misses, so stay away from them
        {
            if (floor[i - 8] > 35 || floor[i] > 35 || floor[i + 8] > 35) continue;
            double s = 0; for (int j = -5; j <= 5; j++) s += now[i + j] - floor[i + j]; if (s > best) { best = s; at = i; }
        }
        if (at >= 0)
        {
            double m = 0, w = 0; for (int j = -8; j <= 8; j++) { double g = now[at + j] - floor[at + j]; m += g * (at + j - 90); w += g; }
            Angle = m / w;
            if (Math.Abs(Angle) < 56)
            {
                if (Locked && Math.Abs(Angle - Swing * Math.Sin(Math.PI * (t - Phase) / Half)) < 11) lastGood = t;
                seen.Add(new double[] { t, Angle }); while (t - seen[0][0] > Keep) seen.RemoveAt(0);
                if (seen.Count >= 5 && seen[seen.Count - 1][0] - seen[0][0] > 0.09)
                {
                    if (!Locked) Search(lastHalf, lastHalf + 0.001);
                    Refine(t);
                    if (Fits < 0.6 && seen.Count >= 24 && t - searched > 1) { searched = t; other = true; Search(0.4, 1.6); Refine(t); } // a different tempo after all
                    if (Fits >= 0.7) { if (!Locked) lastGood = t; Locked = true; if (other && seen.Count > 60) lastHalf = Half; } else if (Fits < 0.5) Locked = false;
                }
            }
        }
        if (!Locked || t - lastGood > 4) { Wish.Beats = null; Wish.Press = t - began > 4 ? null : new List<double[]>(); Doing = "learning the beat"; return; }
        Wish.Press = null; List<double> beats = new List<double>(); double beat = Half / 2;
        for (int k = (int)Math.Floor((land - Phase - Shift) / beat); beats.Count < 5; k++)
        {
            if (t - bright[k & 1] > 1.5 && t - began > 1.5) { if (t - bright[1 - (k & 1)] > 1.5) { beats = null; break; } continue; } // no such section on this ring
            double b = Phase + Shift + k * beat; if (b > land - 0.03) beats.Add(b);
        }
        Wish.Beats = beats; Doing = "clicking on every beat";
    }
}
// Pinion's Aria drops notes the bar must catch.
// Things that fall are found by what changed since the last picture, then followed until their landing spot is known.
class Falling : MiniGame
{
    readonly bool wanted; readonly double wide, radius, weight; int[] before; int bw, bh; double beforeT; int S = 3; readonly List<KeyValuePair<double, int[]>> looks = new List<KeyValuePair<double, int[]>>();
    class Path { public List<double[]> P = new List<double[]>(), Said = new List<double[]>(); public double Land, X, Trust; public bool Sure; } // Said: the last few answers, to see whether they agree
    readonly List<Path> paths = new List<Path>(); double began = -1;
    public Falling(bool wanted, double wide, double radius, double weight) { this.wanted = wanted; this.wide = wide; this.radius = radius; this.weight = weight; Doing = wanted ? "catching the notes" : "dodging the meteors"; }
    public override double Shaky { get { return wanted ? 0.3 : 0.7; } }
    public override bool Blushes { get { return wanted; } }

    // Aria draws its own panel, without the usual text. The bar turns red when the fish is outside it, glows white or red with every
    // note and changes size, but two things always look the same: the thin outline along the bar's top and bottom, which reach past
    // the track, and the fish's line, light blue at the top and violet at the bottom.
    Frame seen; bool okBar, okFish; double barL, barR, fishX, wide0, prevMid, barV, fill = double.NaN; int drop, both, odd, blind; double oddWide;
    public override bool Own { get { return wanted && both >= 3; } }
    public override bool Bar(Frame f, out double l, out double r) { Read(f); l = barL; r = barR; return wanted && okBar; }
    public override bool Fish(Frame f, out double x) { Read(f); x = fishX; return wanted && okFish; }
    public override bool Opens(Frame f) { Read(f); return wanted && okBar && okFish && both >= 4 && Math.Abs((barL + barR) / 2 - 0.5) < 0.06; }
    public override double Progress(Frame f) { return wanted ? fill : double.NaN; }

    void Read(Frame f)
    {
        if (!wanted || f == seen) return; seen = f; double k = f.W / 778.0, best = 0; int bl = 0, br = -1, bd = drop, bn = 1, from = both > 0 && blind < 3 ? drop - 2 : -12, to = both > 0 && blind < 3 ? drop + 2 : 12;
        for (int d = from; d <= to; d += 2)
        {
            double cur = 0, top = 0; int st = 0, l = 0, r = -1;
            for (int x = 0; x < f.W; x++)
            {
                if (Tooth(f, x, d, k)) continue; // hidden there: speaks neither for nor against the bar
                double a = Step(f, x, (85 + d) * k, -5 * k, k), b = Step(f, x, (129 + d) * k, 5 * k, k); a = Math.Max(0, Math.Min(1, (a - 17) / 14)); b = Math.Max(0, Math.Min(1, (b - 17) / 14)); /* the soft glow around the track steps by less than this */ cur += 0.25 * Math.Max(a, b) + 0.5 * Math.Min(a, b) - 0.35; // both lines have to be there: the track itself only ever matches one
                if (cur < 0) { cur = 0; st = x + 1; } if (cur > top) { top = cur; l = st; r = x; }
            }
            if (top > best + 1) { best = top; bl = l; br = r; bd = d; bn = 1; }
            else if (best > 0 && top > best - 1) { bd += d; bn++; } // against a dark night several heights fit alike: their middle is the right one, always the first would creep off the bar
        }
        bd = (int)Math.Round(bd / (double)bn);
        int wide = br - bl + 1, hidden = 0; for (int x = bl; x <= br; x++) if (Tooth(f, x, bd, k)) hidden++;
        okBar = br >= 0 && wide > 40 * k && wide < 640 * k && best > 0.2 * (wide - hidden) && (hidden < 0.8 * wide || both >= 3 && best > 5 * k && Math.Abs(wide / (double)f.W - wide0) < 0.03); /* a short bar full of teeth: only at the width it had */ blind = okBar ? 0 : blind + 1; okFish = false; double least = 65;
        for (int x = (int)(4 * k); x < f.W - 4 * k; x++)
        {
            double c = Cyan(f, x, bd, k); if (c <= least || c - Math.Max(Cyan(f, x - (int)(12 * k), bd, k), Cyan(f, x + (int)(12 * k), bd, k)) < 35) continue;
            int p = Px(f, x, (134 + bd) * k), q = Px(f, x, (136 + bd) * k); if ((((p >> 16) & 255) + ((q >> 16) & 255) - ((p >> 8) & 255) - ((q >> 8) & 255)) / 2 < 15) continue; // violet at its lower end
            least = c; fishX = (x + 0.5) / f.W; okFish = true;
        }
        if (okBar)
        {
            // The glow of a note makes the bar look longer for a moment. A longer bar is believed only after it stays that way.
            double w1 = wide / (double)f.W, l1 = bl / (double)f.W; if (wide0 <= 0) { wide0 = w1; prevMid = l1 + w1 / 2; barV = 0; }
            double due = prevMid + barV; // where it should be by now: it keeps moving while a glow hides one of its ends
            if (w1 > wide0 + 0.012)
            {
                if (Math.Abs(w1 - oddWide) < 0.012) odd++; else { odd = 0; oddWide = w1; } // a glow stays in place while the bar moves on, so that length keeps changing
                if (odd >= 7) { wide0 = w1; odd = 0; } else { l1 = Math.Max(l1, Math.Min(l1 + w1 - wide0, due - wide0 / 2)); w1 = wide0; }
            }
            else if (w1 < wide0 - 0.015) // something covers a part of it, unless it stays short
            {
                odd = Math.Abs(w1 - oddWide) < 0.015 ? odd + 1 : 0; oddWide = w1; double other = l1 + w1 - wide0;
                if (odd >= 6) { wide0 = w1; odd = 0; } else { if (Math.Abs(other + wide0 / 2 - due) < Math.Abs(l1 + wide0 / 2 - due)) l1 = other; w1 = wide0; }
            }
            else { odd = 0; wide0 = w1; }
            double mid1 = l1 + w1 / 2; barV = Math.Max(-0.03, Math.Min(0.03, 0.5 * barV + 0.5 * (mid1 - prevMid)));
            barL = l1; barR = l1 + w1; prevMid = mid1;
        }
        if (okBar && okFish) { both = Math.Min(99, both + 1); drop = Math.Max(-12, Math.Min(12, bd)); } else if (both < 3) both = 0;
    }

    static int Px(Frame f, int x, double y) { int yi = (int)Math.Round(y); return x < 0 || x >= f.W || yi < 0 || yi >= f.H ? 0x808080 : f.Px[yi * f.W + x]; }
    static double Step(Frame f, int x, double y, double off, double k) // how much a thin line near this height stands out from what lies outside it
    {
        double m = 0; int reach = Math.Max(1, (int)Math.Round(2 * k)); for (int j = -reach; j <= reach; j++) m = Math.Max(m, View.Lum(Px(f, x, y + j)) - View.Lum(Px(f, x, y + j + off))); return Math.Min(60, m);
    }
    static bool Tooth(Frame f, int x, int d, double k) // Little Meg bites the bar: light grey teeth reach over its outline, and nothing else just outside it is that colour
    {
        for (int j = -3; j <= 3; j += 3) for (int i = 0; i < 4; i++)
            {
                int p = Px(f, x + (int)Math.Round(j * k), ((i < 2 ? 76 + 3 * i : 132 + 3 * i) + d) * k), low = View.Low(p); if (low > 190 && (p & 255) - low < 34) return true;
            }
        return false;
    }
    static double Cyan(Frame f, int x, int d, double k)
    {
        double s = 0; int n = 0; for (int j = -2; j <= 2; j += 2) for (int y = 79; y <= 83; y += 2) { int p = Px(f, x + (int)Math.Round(j * k), (y + d) * k); s += Math.Min((p >> 8) & 255, p & 255) - ((p >> 16) & 255); n++; } return s / n;
    }

    // The catch progress: white on violet inside a thin white frame.
    void Fill(View v)
    {
        double k = v.K; List<double> all = new List<double>(); int x0 = (int)(183 * k), n = (int)(412 * k); fill = double.NaN;
        for (int y = (int)(158 * k); y < 184 * k; y++)
        {
            int white = 0, violet = 0, lead = 0; bool on = true;
            for (int x = 0; x < n; x++) { int p = v.At(v.Track.X + x0 + x, v.Track.Y - 88 * k + y); if (p < 0) break; if (View.Low(p) > 215) { white++; if (on) lead++; } else { on = false; if ((p & 255) > 170 && ((p >> 8) & 255) < (p & 255) - 35) violet++; } }
            if (white + violet > 0.9 * n && white - lead < 0.05 * n) all.Add(lead / (double)n);
        }
        all.RemoveAll(q => q > 0.985); if (all.Count < 2) return; all.Sort(); fill = all[all.Count / 2];
    }
    public override bool Patterned { get { return !wanted; } }

    // From the top of the game, where notes come in, down to the progress bar.
    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0; return new Rectangle(track.X - (int)(40 * k), track.Y - (int)(900 * k), track.Width + (int)(80 * k), (int)(1000 * k)); }

    public override void See(View v, double t, double land)
    {
        if (wanted) { Fill(v); Wish.Notes = true; S = v.K < 0.85 ? 2 : 3; }
        int w = v.F.W / S, tall = Math.Min(v.F.H, (int)(v.Track.Y - 70 * v.K) - v.Y0), h = tall / S; int[] now = new int[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) now[y * w + x] = v.F.Px[y * S * v.F.W + x * S];
        if (wanted) // notes start out slowly: compared with a look about 50 ms ago they stand out clearly, compared with the last one they may not
        {
            if (bw != w || bh != h) looks.Clear(); looks.RemoveAll(q => t - q.Key > 0.12); before = null;
            foreach (KeyValuePair<double, int[]> q in looks) if (before == null || t - q.Key >= 0.045) { before = q.Value; beforeT = q.Key; }
            looks.Add(new KeyValuePair<double, int[]>(t, now));
        }
        if (before != null && bw == w && bh == h && t - beforeT < 0.125)
        {
            int[] cols = new int[w + 1]; bool[] on = new bool[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int a = now[y * w + x], b = before[y * w + x];
                    if (Math.Abs(((a >> 16) & 255) - ((b >> 16) & 255)) + Math.Abs(((a >> 8) & 255) - ((b >> 8) & 255)) + Math.Abs((a & 255) - (b & 255)) > 80 && (!wanted || View.Low(a) > 150 && (a & 255) > 200)) { on[y * w + x] = true; cols[x]++; }
                }
            int span = Math.Max(4, (int)(2 * radius * v.K / S)); bool[] used = new bool[w];
            for (int tries = 0; tries < 4; tries++)
            {
                int best = 0, at = -1, sum = 0;
                for (int x = 0; x < w; x++) { sum += used[x] ? -9999 : cols[x]; if (x >= span) sum -= used[x - span] ? -9999 : cols[x - span]; if (x >= span - 1 && sum > best) { best = sum; at = x - span + 1; } }
                if (best < span * span * 0.12) break;
                for (int x = Math.Max(0, at - span / 2); x < Math.Min(w, at + span * 3 / 2); x++) used[x] = true;
                // Lowest clump of changes in that column: the thing's lower edge.
                int run = 0, bottom = -1; double mx = 0, mn = 0;
                for (int y = h - 1; y >= 0 && bottom < 0; y--) { int c = 0; for (int x = at; x < at + span; x++) if (on[y * w + x]) c++; run = c >= Math.Max(2, span / 7) ? run + 1 : 0; if (run == 3) bottom = y + 2; }
                if (bottom < 0) continue;
                for (int y = Math.Max(0, bottom - span); y <= bottom; y++) for (int x = at; x < at + span; x++) if (on[y * w + x]) { mx += x; mn++; }
                Add(t, v.X0 + (mx / mn + 0.5) * S, v.Y0 + (bottom + 1) * S, v);
            }
        }
        before = now; bw = w; bh = h; beforeT = t;
        if (began < 0) began = t; Wish.Targets.Clear(); if (t - began < 0.5) { paths.Clear(); return; } double goal = v.Track.Y + v.Track.Height / 2.0 + radius * v.K; int sure = 0;
        for (int i = paths.Count - 1; i >= 0; i--)
        {
            Path p = paths[i]; double last = p.P[p.P.Count - 1][0]; if (last == t) Judge(p, goal, v);
            if (p.Sure ? t > p.Land + 0.1 : t - last > 0.15) { if (p.Sure) Hits++; paths.RemoveAt(i); continue; }
            if (p.Sure && t - last > (p.P.Count >= 8 ? 0.3 : 0.15) && p.P[p.P.Count - 1][2] < v.Y0 + tall - 90 * v.K) { paths.RemoveAt(i); continue; } // vanished half way
            if (p.Sure && p.X > -0.05 && p.X < 1.05) { sure++; Wish.Targets.Add(new double[] { p.Land, Math.Max(0, Math.Min(1, p.X)), wide, wanted ? weight * p.Trust : -weight, 0.55 }); }
        }
    }

    // How quickly a note gains speed, when that shows clearly: compares the speed in the older and the newer half of what was seen.
    static bool Rise(List<double[]> p, double now, double k, out double rise)
    {
        rise = 0; double first = p[0][0], span = now - first, a0, a1, b0, b1; if (span < 0.16 || p.Count < 8) return false;
        List<double[]> a = new List<double[]>(), b = new List<double[]>(); double ta = 0, tb = 0;
        foreach (double[] q in p) { double u = q[0] - now; if (u < -span / 2) { a.Add(new double[] { u, q[2] }); ta += u; } else { b.Add(new double[] { u, q[2] }); tb += u; } }
        if (a.Count < 3 || b.Count < 3 || !Line(a, 1, out a0, out a1) || !Line(b, 1, out b0, out b1)) return false;
        rise = Math.Min(2500 * k, (b1 - a1) / (tb / b.Count - ta / a.Count)); return (b1 - a1) > 0.1 * b1 && rise > 150 * k;
    }

    // Where and when a note lands. Only its newest stretch counts, so one that speeds up or stops drifting is not judged by how it began.
    void Judge(Path p, double goal, View v)
    {
        double k = v.K, now = p.P[p.P.Count - 1][0], y0, vy, x0, vx; int from = p.P.Count; while (from > 0 && (now - p.P[from - 1][0] < 0.24 || p.P.Count - from < 4)) from--;
        List<double[]> r = new List<double[]>(); foreach (double[] q in p.P.GetRange(from, p.P.Count - from)) r.Add(new double[] { q[0] - now, q[1], q[2] });
        double low = p.P[p.P.Count - 1][2], usual = Usual(goal - low, k), seenFor = now - p.P[0][0];
        if (wanted) // measured in the real game: every note falls straight down along the same curve, so each look at it tells when it lands
        {
            if (p.P.Count < 3 || seenFor < 0.03) return; double all = 0, mid = 0, when = 0, pace = 1; int from2 = Math.Max(0, p.P.Count - 6), whole = p.P.Count > 6 ? 3 : 0, n2 = p.P.Count - whole; // the first looks catch it only partly on screen
            for (int i = whole; i < p.P.Count; i++) mid += p.P[i][1] / n2; for (int i = whole; i < p.P.Count; i++) all = Math.Max(all, Math.Abs(p.P[i][1] - mid)); seenFor = now - p.P[whole][0];
            double went = Usual(goal - p.P[whole][2], k) - usual; if (all > 14 * k || went < 0.5 * seenFor || went > 2 * seenFor) return;
            if (seenFor > 0.25 && Math.Abs(went / seenFor - 1) > 0.1) pace = went / seenFor; // only if it clearly falls at another speed
            for (int i = from2; i < p.P.Count; i++) when += (p.P[i][0] + Usual(goal - p.P[i][2], k) / pace) / (p.P.Count - from2);
            p.X = (mid - v.Track.X) / v.Track.Width; p.Land = when; p.Trust = seenFor < 0.1 ? 0.8 : 1; p.Sure = true; return;
        }
        if (r.Count < 4 || !Line(r, 2, out y0, out vy) || !Line(r, 1, out x0, out vx) || vy < 200 * k || vy > 1900 * k) return;
        double miss = 0, noise = 0, spread = 0, mt = 0, mx = 0; foreach (double[] q in r) { miss = Math.Max(miss, Math.Abs(y0 + vy * q[0] - q[2])); mt += q[0] / r.Count; mx += q[1] / r.Count; }
        if (miss >= 26 * k) return;
        foreach (double[] q in r) { double e = x0 + vx * q[0] - q[1]; noise += e * e; spread += (q[0] - mt) * (q[0] - mt); }
        double unsure = Math.Sqrt(Math.Max(noise / (r.Count - 2), k * k) / Math.Max(1e-6, spread)), left = Math.Max(0, (goal - y0) / vy), rise; if (Rise(p.P, now, k, out rise)) { vy += rise * -mt; y0 = r[r.Count - 1][2]; left = Math.Max(0, (-vy + Math.Sqrt(Math.Max(0, vy * vy + 2 * rise * (goal - y0)))) / rise); }
        p.Land = now + left;
        // Notes come straight down. A sideways drift is believed only when it stands out clearly, and then not far ahead.
        double x = Math.Abs(vx) < Math.Max(25 * k, 3 * unsure) ? mx : x0 + vx * 0.3 * (1 - Math.Exp(-left / 0.3)); p.X = (x - v.Track.X) / v.Track.Width; p.Sure = true;
        p.Said.Add(new double[] { p.X, p.Land }); if (p.Said.Count > 5) p.Said.RemoveAt(0);
        double far = 0; foreach (double[] q in p.Said) far = Math.Max(far, Math.Abs(q[0] - p.X)); p.Trust = Math.Max(0.25, Math.Min(1, 1.2 - far / 0.12)); // answers that still jump around count for less
    }

    // Seconds until a note with this far to go lands. Measured over 40 real notes: far = 715 t - 60 t^3.
    static double Usual(double far, double k) { double d = far / k, t = d / 715; if (d <= 0) return t; for (int i = 0; i < 6; i++) t = Math.Min(1.7, t - (715 * t - 60 * t * t * t - d) / (715 - 180 * t * t)); return t; }

    void Add(double t, double x, double y, View v)
    {
        Path best = null; double near = 45 * v.K;
        foreach (Path p in paths)
        {
            double[] q = p.P[p.P.Count - 1]; double dt = t - q[0], dy = y - q[2]; if (dt <= 0 || dt > (p.P.Count >= 8 ? 0.3 : 0.15) || dy < 150 * v.K * dt || dy > 2200 * v.K * dt + 12 * v.K) continue;
            double off = Math.Abs(x - q[1]); if (off < near) { near = off; best = p; }
        }
        if (best == null) { best = new Path(); paths.Add(best); if (paths.Count > 30) paths.RemoveAt(0); }
        best.P.Add(new double[] { t, x, y }); if (best.P.Count > 40) best.P.RemoveAt(0);
    }
}

// Meteoric Rod: every few seconds a glowing rock, 13% of the track wide, crosses the screen in a straight line and lands on
// the track, sometimes straight from above and sometimes from far out at the side. Dodging it is worth 10% progress, a hit costs 15%.
class Meteors : MiniGame
{
    const int Cell = 4, Box = 17; const double Speedup = 380; // the rock is about Box cells across; measured: y = speed * t + 380 * t^2 on a 1009 pixel high game window
    double[] age; int aw, ah; double began = -1, lastT; readonly List<double[]> path = new List<double[]>(); // time, x, y of the rock's middle
    public double Land = -9, X; bool counted;
    public Meteors() { Doing = "watching for meteors"; }
    public override double Shaky { get { return 0.7; } } // a hit shakes the whole panel
    public override bool Patterned { get { return true; } } public override bool Shoves { get { return true; } } public override bool Falls { get { return true; } }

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
    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0; return new Rectangle(track.X - (int)(571 * k), track.Y - (int)(790 * k), track.Width + (int)(1142 * k), (int)(800 * k)); }

    static bool Lava(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return r > 46 && r * 4 > g * 7 && r * 4 > b * 7 && b < 90; } // black, dark red and orange

    // The spot with the most lava colors that were not there a moment ago; red scenery stays put and is ignored.
    bool Find(View v, double dt, out double x, out double y)
    {
        double k = v.K; int w = (int)(v.F.W / (Cell * k)), h = (int)(v.F.H / (Cell * k)); x = y = 0; if (w < Box || h < Box) return false;
        if (age == null || aw != w || ah != h) { age = new double[w * h]; aw = w; ah = h; dt = 0; }
        int[] sum = new int[(w + 1) * (h + 1)]; int[] cx = new int[w]; for (int i = 0; i < w; i++) cx[i] = Math.Min(v.F.W - 1, (int)((i + 0.5) * Cell * k)); bool[] on = new bool[w * h];
        for (int j = 0; j < h; j++)
        {
            int run = 0, row = Math.Min(v.F.H - 1, (int)((j + 0.5) * Cell * k)) * v.F.W;
            for (int i = 0; i < w; i++)
            {
                int o = j * w + i; bool lava = Lava(v.F.Px[row + cx[i]]); age[o] = lava ? Math.Min(1, age[o] + dt) : Math.Max(0, age[o] - dt);
                if (lava && age[o] < 0.25) { on[o] = true; run++; } sum[(j + 1) * (w + 1) + i + 1] = sum[j * (w + 1) + i + 1] + run;
            }
        }
        int best = (int)(Box * Box * 0.27), bx = -1, by = 0;
        for (int j = 0; j + Box <= h; j++) for (int i = 0; i + Box <= w; i++)
            { int s = sum[(j + Box) * (w + 1) + i + Box] - sum[j * (w + 1) + i + Box] - sum[(j + Box) * (w + 1) + i] + sum[j * (w + 1) + i]; if (s > best) { best = s; bx = i; by = j; } }
        if (bx < 0 || bx == 0 || bx + Box == w) return false; // still sliding in from the side: its middle cannot be told yet
        double mx = 0, my = 0, n = 0; for (int j = Math.Max(0, by - 3); j < Math.Min(h, by + Box + 3); j++) for (int i = Math.Max(0, bx - 3); i < Math.Min(w, bx + Box + 3); i++) if (on[j * w + i]) { mx += i; my += j; n++; }
        x = v.X0 + (mx / n + 0.5) * Cell * k; y = v.Y0 + (my / n + 0.5) * Cell * k; return true;
    }

    public override void See(View v, double t, double land)
    {
        if (began < 0) began = lastT = t; double dt = t - lastT, k = v.K, x, y; lastT = t; bool seen = Find(v, dt, out x, out y); Wish.Targets.Clear();
        if (seen && t - began > 0.3)
        {
            if (path.Count > 0)
            {
                double[] q = path[path.Count - 1]; double d = t - q[0], vx = (x - q[1]) / d, vy = (y - q[2]) / d;
                bool follows = d < 0.2 && vy > 200 * k && vy < 2000 * k && Math.Abs(vx) < 1900 * k;
                if (!follows && (path.Count < 3 || d > 0.2)) path.Clear(); else if (!follows) seen = false;
            }
            if (seen) path.Add(new double[] { t, x, y }); if (path.Count > 14) path.RemoveAt(0);
        }
        double goal = v.Track.Y + v.Track.Height / 2.0;
        if (path.Count >= 3 && t - path[path.Count - 1][0] < 0.02 && path[path.Count - 1][0] - path[0][0] > 0.05)
        {
            // Timing: with the known speeding up taken out, height against time is a straight line. Place: x against height is one too.
            double t0 = path[path.Count - 1][0], c = Speedup * k, at0, slope, x0, lean; List<double[]> flat = new List<double[]>(), side = new List<double[]>();
            foreach (double[] q in path) { double u = q[0] - t0; flat.Add(new double[] { u, q[2] - c * u * u }); side.Add(new double[] { q[2], q[1] }); }
            if (Line(flat, 1, out at0, out slope) && slope > 350 * k && slope < 1900 * k && Line(side, 1, out x0, out lean) && Math.Abs(lean) < 3)
            {
                double worst = 0; foreach (double[] q in flat) worst = Math.Max(worst, Math.Abs(at0 + slope * q[0] - q[1])); foreach (double[] q in side) worst = Math.Max(worst, Math.Abs(x0 + lean * q[0] - q[1]));
                double far = goal - at0; if (worst < 18 * k && far > -60 * k)
                {
                    if (t > Land + 1) counted = false; Land = t0 + (-slope + Math.Sqrt(Math.Max(0, slope * slope + 4 * c * far))) / (2 * c); X = (x0 + lean * goal - v.Track.X) / v.Track.Width;
                    if (!counted) { counted = true; Hits++; }
                }
            }
        }
        if (t < Land + 0.08 && counted) { Doing = "dodging a meteor"; if (X > -0.1 && X < 1.1) Wish.Targets.Add(new double[] { Land, X, path.Count < 5 ? 0.1 : path.Count < 8 ? 0.085 : 0.07, -300 }); }
        else { Doing = "watching for meteors"; if (t > Land + 0.08 && t < Land + 0.3) path.Clear(); }
    }
}
// Oppressor: a marker of four white corners closes in on a spot of the track, and then a black orb strikes it. The bar has to cover
// that spot and the action key has to go down while the box between the corners glows blue, the last quarter second before the orb strikes. It then bounces off and strikes once more, without any marker.
// A miss turns the panel red and stops the bar for two seconds. The bar is steel, and dark green while the fish is off it; the fish is a sword.
class Riposte : MiniGame
{
    const double Closing = 1.55;     // from the marker's first picture to the orb touching the track
    static readonly double[] Widths = { 130, 120, 104, 87, 72, 61, 54 }, Before = { 1.07, 1.03, 0.91, 0.76, 0.595, 0.45, 0.29 }; // how wide the marker is, that long before the orb touches
    readonly List<double> guesses = new List<double>(); double strayX; int strays, sightings; List<double[]> still = new List<double[]>();
    public double Mark = -1, Wide, Strike = -9, OrbX = -1, OrbY = -1; public bool Red, Second, Blue; double barL = -1, barR = -1, barAt = -9;
    double first = -9, lastMark = -9, pressed = -9, width = 0.43, lastSword = -1, swordAt = -9, now, parried = -9, redAt = -9; int presses; bool flash;
    readonly List<double> widths = new List<double>(); readonly List<double[]> path = new List<double[]>();
    public Riposte() { Doing = "waiting for the orb"; }
    public static double Width(double before) { if (before >= 1.14) return 141; if (before < 0.2) return 48; for (int i = 1; i < Widths.Length; i++) if (before >= Before[i] && before < Before[i - 1]) return Widths[i] + (Widths[i - 1] - Widths[i]) * (before - Before[i]) / (Before[i - 1] - Before[i]); return before > 1 ? 131 : 50; } // for the self-test
    public override bool Own { get { return true; } }
    public override double Shaky { get { return 0.7; } } // a strike throws the whole panel around

    static double Lum(Frame f, double x, double y) { int xi = (int)Math.Round(x), yi = (int)Math.Round(y); return xi < 0 || yi < 0 || xi >= f.W || yi >= f.H ? -1 : View.Lum(f.Px[yi * f.W + xi]); }
    static double Mean(Frame f, double k, double x, int from, int to) { double s = 0; int n = 0; for (int y = from; y <= to; y += 3) { double l = Lum(f, x, y * k); if (l >= 0) { s += l; n++; } } return n == 0 ? 0 : s / n; }

    // The marker's two upright sides: pure white above and below the middle of the track, with a gap between.
    static bool Side(Frame f, double k, int x) { for (int y = 87; y <= 93; y += 3) if (Lum(f, x, y * k) < 205) return false; for (int y = 115; y <= 121; y += 3) if (Lum(f, x, y * k) < 205) return false; return Lum(f, x, 104 * k) < 200; }
    static bool Corners(Frame f, out double mid, out double wide)
    {
        double k = f.W / 778.0; mid = wide = 0; List<double> at = new List<double>(); int start = -1;
        for (int x = 0; x <= f.W; x++) { bool on = x < f.W && Side(f, k, x); if (on && start < 0) start = x; else if (!on && start >= 0) { if (x - start < 9 * k) at.Add((start + x - 1) / 2.0); start = -1; } }
        double best = 0;
        for (int i = 0; i < at.Count; i++) for (int j = i + 1; j < at.Count; j++)
            {
                double w = (at[j] - at[i]) / k; if (w < 40 || w > 175) continue; int ok = 0;
                for (int n = 0; n < 2; n++) for (int d = 4; d <= 10; d += 3) { double x = n == 0 ? at[i] + d * k : at[j] - d * k; if (Math.Max(Lum(f, x, 79 * k), Lum(f, x, 80 * k)) > 190) ok++; if (Math.Max(Lum(f, x, 129 * k), Lum(f, x, 130 * k)) > 190) ok++; }
                if (ok >= 9 && ok > best) { best = ok; mid = (at[i] + at[j]) / 2 / f.W; wide = w; }
            }
        return best > 0;
    }

    public override bool Bar(Frame f, out double left, out double right)
    {
        double k = f.W / 778.0, mid, wide; int w = f.W; left = right = 0; bool mark = Corners(f, out mid, out wide); double hide = mark ? mid : now < Strike + 0.25 && now > Strike - 0.15 ? Mark : -1, reach = (mark ? wide / 2 + 4 : 42) * k;
        int a = 0, b = 0, from = 0, best = 0, sum = 0; int[] kind = new int[w];
        for (int x = 0; x < w; x++)
        {
            double l = Mean(f, k, x, 91, 100); kind[x] = hide >= 0 && Math.Abs(x - hide * w) < reach || lastSword >= 0 && Math.Abs(x - lastSword * w) < 9 * k ? 0 : l > 17 ? 1 : -2;
            sum += kind[x]; if (sum <= 0) { sum = 0; from = x + 1; } else if (sum > best) { best = sum; a = from; b = x + 1; }
        }
        if (best < 90 * k) return false;
        while (a < b && kind[a] <= 0) a++; while (b > a && kind[b - 1] <= 0) b--;
        bool openL = a > 0 && kind[a - 1] == 0, openR = b < w && kind[b] == 0; double size = width * w;
        if (openL && !openR && b - a < size) a = (int)Math.Max(0, b - size); else if (openR && !openL && b - a < size) b = (int)Math.Min(w, a + size);
        else if (!openL && !openR && !mark && hide < 0 && a > 2 && b < w - 2) { widths.Add((b - a) / (double)w); if (widths.Count > 15) widths.RemoveAt(0); List<double> q = new List<double>(widths); q.Sort(); width = q[q.Count / 2]; }
        if (b - a > (widths.Count > 4 ? Math.Min(0.62, width * 1.25) : 0.62) * w) return false; // the panel is being thrown around
        left = a / (double)w; right = b / (double)w; barL = left; barR = right; barAt = now; return true;
    }

    // The box between the corners lights up pale blue: that is when a parry counts. Without the glow there is the bar or nothing, both darker.
    bool Glows(Frame f)
    {
        double k = f.W / 778.0; int lit = 0, n = 0; if (Wide > 64) return false;
        foreach (int side in new int[] { -1, 1 }) for (int d = 13; d <= 19; d += 2) for (int y = 90; y <= 96; y += 2)
                { int xi = (int)Math.Round(Mark * f.W + side * d * k), yi = (int)Math.Round(y * k); if (xi < 0 || xi >= f.W || yi >= f.H) continue; int p = f.Px[yi * f.W + xi], r = (p >> 16) & 255, b = p & 255; n++; if (View.Lum(p) > 138 && b > r + 8) lit++; }
        return n > 8 && lit > n * 0.6;
    }

    public override bool Fish(Frame f, out double x)
    {
        double k = f.W / 778.0, best = 0; x = -1; int[] above = { 63, 67, 71, 75 }, inside = { 87, 91, 95, 99, 103 };
        for (int i = (int)(3 * k); i < f.W - 3 * k; i++)
        {
            int up = 0, on = 0; double gain = 0;
            foreach (int y in above) { int p = f.Px[(int)Math.Round(y * k) * f.W + i], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; if (b > r + 13 && g > r && r > 110 && r < 225 || r > 140 && r > g + 70) up++; }
            if (up < 3) continue;
            foreach (int y in inside) { double l = Lum(f, i, y * k), side = Math.Min(Lum(f, i - 10 * k, y * k), Lum(f, i + 10 * k, y * k)); if (l > 75 && l > side + 18) { on++; } gain += Math.Min(120, l - side); }
            if (on < 4) continue; double score = gain + up * 15 - (lastSword >= 0 && now - swordAt < 0.5 ? 200 * Math.Min(1, Math.Abs(i / (double)f.W - lastSword) * 2) : 0);
            if (score > best) { best = score; x = i; }
        }
        if (x < 0) return false;
        double l2 = 0, n2 = 0; for (int i = (int)(x - 6 * k); i <= x + 6 * k; i++) { double m = Mean(f, k, i, 87, 103), side = Math.Min(Mean(f, k, x - 11 * k, 87, 103), Mean(f, k, x + 11 * k, 87, 103)); if (m > side + 15) { l2 += i * (m - side); n2 += m - side; } }
        if (n2 > 0) x = l2 / n2; x = (x + 0.5) / f.W;
        if (lastSword >= 0 && now - swordAt < 0.6 && Math.Abs(x - lastSword) > 0.07 + 0.8 * (now - swordAt)) { strays = Math.Abs(x - strayX) < 0.03 ? strays + 1 : 0; strayX = x; if (strays < 4) return false; } // no fish jumps that far
        strays = 0; lastSword = x; swordAt = now; return true;
    }

    static bool Reddened(Frame f) { double k = f.W / 778.0; int red = 0, n = 0; foreach (int y in new int[] { 86, 117, 118 }) for (int x = 10; x < 770; x += 12) { int p = f.Px[(int)(y * k) * f.W + (int)(x * k)], r = (p >> 16) & 255, g = (p >> 8) & 255; n++; if (r > g * 1.5 && r > 60) red++; } return red > n * 0.5; }

    public override Rectangle Area(Rectangle track) { double k = track.Width / 778.0; return new Rectangle(track.X - (int)(60 * k), track.Y - (int)(520 * k), track.Width + (int)(120 * k), (int)(600 * k)); }

    // The orb: a black ball about 62 across, with something lighter around most of it.
    bool Orb(View v, double nearX, double nearY, double reach, out double x, out double y)
    {
        double k = v.K; double best = 0.6; x = y = 0; double step = 6 * k;
        double x1 = nearX, y1 = nearY, sx = 0, sy = 0; int sn = 0;
        for (double cy = Math.Max(v.Y0 + 34 * k, nearY - reach); cy <= Math.Min(v.Track.Y + 20 * k, nearY + reach); cy += step)
            for (double cx = Math.Max(v.Track.X - 20 * k, nearX - reach); cx <= Math.Min(v.Track.Right + 20 * k, nearX + reach); cx += step)
            {
                if (View.Lum(v.At(cx, cy)) > 45 || still.Exists(q => Math.Abs(q[0] - cx) < 14 * k && Math.Abs(q[1] - cy) < 14 * k)) continue; int dark = 0, n = 0, light = 0, m = 0;
                for (int i = 0; i < 16; i++) { double c = Math.Cos(i * Math.PI / 8), s = Math.Sin(i * Math.PI / 8); foreach (int r in new int[] { 10, 18, 25 }) { int p = v.At(cx + c * r * k, cy + s * r * k); if (p < 0) continue; n++; if (View.Lum(p) < 48) dark++; } int q = v.At(cx + c * 41 * k, cy + s * 41 * k); if (q >= 0) { m++; if (View.Lum(q) > 58) light++; } }
                if (n < 40 || dark < n * 0.86) continue; double score = dark / (double)n * 0.5 + light / (double)Math.Max(1, m) * 0.5 - 0.15 * Math.Min(1, Math.Sqrt((cx - x1) * (cx - x1) + (cy - y1) * (cy - y1)) / reach); if (score > best + 0.03) { best = score; sx = cx; sy = cy; sn = 1; } else if (score > best - 0.03 && sn > 0 && Math.Abs(cx - sx / sn) < 30 * k && Math.Abs(cy - sy / sn) < 30 * k) { sx += cx; sy += cy; sn++; } // several places fit about as well: their middle
            }
        if (sn > 0) { x = sx / sn; y = sy / sn; } return sn > 0;
    }

    public override void See(View v, double t, double land)
    {
        now = t; Tap = false; Wish.Targets.Clear(); double k = v.K; Rectangle r = RodEye.Region(v.Track); int dx = r.X - v.X0, dy = r.Y - v.Y0; if (dx < 0 || dy < 0 || dx + r.Width > v.F.W || dy + r.Height > v.F.H) return;
        Frame f = v.F.Cut(dx, dy, r.Width, r.Height); double mid, wide; Blue = false; Red = Reddened(f); if (Red) redAt = t;
        if (Corners(f, out mid, out wide))
        {
            if (t - lastMark > 0.5 || Math.Abs(mid - Mark) > 0.05) { first = t; presses = 0; Second = false; path.Clear(); guesses.Clear(); sightings = 0; }
            sightings++; lastMark = t; Mark = mid; Wide = wide;
            for (int i = 1; i < Widths.Length; i++) if (wide <= Widths[i - 1] && wide > Widths[i]) { guesses.Add(t + Before[i] + (Before[i - 1] - Before[i]) * (wide - Widths[i]) / (Widths[i - 1] - Widths[i])); break; }
            List<double> q = new List<double>(guesses); q.Sort(); Strike = q.Count > 3 ? q[q.Count / 2] : first + Closing; Blue = Glows(f);
        }
        bool flashes = Flash(v, f); if (flashes && !flash && t > Strike + 0.04 && presses > 0 && t - pressed < 0.6 && !Second) { Second = true; parried = t; path.Clear(); still.Clear(); presses = 0; Strike = -9; } flash = flashes;
        if (Second) Bounce(v, t);
        if (Red || t > Strike + 0.3) { if (t - lastMark > 0.3 && !Second || Red) { Strike = -9; presses = 0; Second = false; } Doing = Red ? "missed it, the bar is stuck for a moment" : "waiting for the orb"; if (!Second) return; }
        if (Strike < 0 || !Second && (sightings < 4 || Strike - lastMark > 0.25 && t - lastMark > 0.25)) return; // scenery can look like a marker for a moment, but it does not stay and close in
        Doing = Second ? "parrying the bounce" : "parrying the orb"; if (Strike > land - 0.12) foreach (double before in new double[] { 0.22, 0.11, 0 }) Wish.Targets.Add(new double[] { Strike - before, Mark, 0, 300 }); // well inside the bar for as long as the box is blue
        // The blue box says when. The clock is for the bounce, which has no box, and in case the blue cannot be seen.
        bool covered = t - barAt > 0.2 || Mark > barL + 0.01 && Mark < barR - 0.01, due = Second ? land >= Strike - 0.08 : Blue && covered || land >= Strike - 0.07;
        if (due && land < Strike + 0.1 && presses < 2 && t - pressed > 0.09) { Tap = true; pressed = t; if (presses++ == 0) Hits++; }
    }

    // A parry lights up around the spot, with white rings that reach far above and below the track.
    bool Flash(View v, Frame f)
    {
        if (Mark < 0) return false; double k = f.W / 778.0; int white = 0, n = 0;
        for (double x = Mark * f.W - 30 * k; x <= Mark * f.W + 30 * k; x += 4 * k) for (int y = 88; y <= 120; y += 4) { double l = Lum(f, x, y * k); if (l < 0) continue; n++; if (l > 165) white++; }
        return n > 0 && white > n * 0.33 && t0(lastMark) > 0.04;
    }
    double t0(double since) { return now - since; }

    // After a parry the orb flies up and comes down somewhere else. Its way is followed, and where and when it will strike worked out from that.
    void Bounce(View v, double t)
    {
        double k = v.K, goal = v.Track.Y + v.Track.Height / 2.0, x, y; if (t - parried > 2.2) { Second = false; Strike = -9; return; }
        double nx = v.Track.X + Mark * v.Track.Width, ny = goal - 90 * k, reach = (120 + 900 * Math.Min(0.3, t - parried)) * k; if (path.Count > 0) { double[] q = path[path.Count - 1]; nx = q[1]; ny = q[2]; reach = (60 + 1500 * Math.Min(0.15, t - q[0])) * k; if (t - q[0] > 0.3) path.Clear(); }
        if (!Orb(v, nx, ny, reach, out x, out y)) return; OrbX = x; OrbY = y; path.Add(new double[] { t, x, y }); if (path.Count > 12) path.RemoveAt(0); if (path.Count < 3) return;
        double[] old = path.Find(q => t - q[0] < 0.2); if (t - old[0] > 0.1 && Math.Abs(old[1] - x) + Math.Abs(old[2] - y) < 9 * k && goal - y < 130 * k) { still.Add(new double[] { x, y }); path.Clear(); Strike = -9; return; } // part of the panel, not the orb
        double t0 = path[path.Count - 1][0], at0, slope, x0, vx; List<double[]> side = new List<double[]>(), fall = new List<double[]>(); foreach (double[] q in path) if (t0 - q[0] < 0.12) { side.Add(new double[] { q[0] - t0, q[1] }); fall.Add(new double[] { q[0] - t0, q[2] }); }
        if (side.Count < 3 || !Line(side, 1, out x0, out vx) || !Line(fall, 1, out at0, out slope)) return;
        if (slope < 60 * k) { if (slope > -400 * k) Wish.Targets.Add(new double[] { t + 0.35, Math.Max(0.03, Math.Min(0.97, (x0 + vx * 0.35 - v.Track.X) / v.Track.Width)), 0.03, 40 }); return; } // still rising: only lean towards it
        double far = goal - 26 * k - at0, pull = 0, left = far / slope; // it falls faster and faster
        if (path.Count >= 6) { double[] m = path[path.Count - 4], n = path[path.Count - 6]; double v1 = (y - m[2]) / Math.Max(0.01, t - m[0]), v2 = (m[2] - n[2]) / Math.Max(0.01, m[0] - n[0]); pull = Math.Max(0, Math.Min(5000 * k, 2 * (v1 - v2) / Math.Max(0.02, t - n[0]))); }
        if (pull > 300 * k && far > 0) left = (-slope + Math.Sqrt(slope * slope + 2 * pull * far)) / pull;
        if (left < -0.2 || left > 0.8) return;
        Strike = t0 + Math.Max(0, left); Mark = Math.Max(0.02, Math.Min(0.98, (x0 + vx * left - v.Track.X) / v.Track.Width));
    }
}
// Fabulous Rod: every third slash makes the bar jump to nearly twice its width, and then it shrinks back over three seconds.
// Lit, the bar is white to purple; with the fish off it, it is a dark brown, green or red, hardly brighter than the track.
class Slasher : MiniGame
{
    double mid = 0.5, wide, usual, fish = 0.5; int lost, unseen; bool known; public double Score;
    // Reads the reel by itself as soon as it has seen this rod's own pink marker; in other colors the usual reader goes on.
    public override bool Own { get { return known; } }
    public override double Shaky { get { return 0.15; } } // a slash can lie across the marker

    // The marker is one solid pink from above the track to below it.
    static readonly int[] Marks = { 78, 80, 83, 86, 92, 98, 104, 110, 116, 122, 127, 130, 133 };
    static bool Pink(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return Math.Abs(r - 231) < 13 && Math.Abs(g - 192) < 12 && Math.Abs(b - 208) < 16; }
    public override bool Fish(Frame f, out double at)
    {
        double k = f.W / 778.0, sum = 0; int best = 0, n = 0, w = f.W; int[] hits = new int[w]; at = fish;
        foreach (int m in Marks) { int y = (int)Math.Round(m * k); if (y < f.H) for (int x = 0; x < w; x++) if (Pink(f.Px[y * w + x])) hits[x]++; }
        for (int x = 0; x < w; x++) { bool near = unseen < 12 && Math.Abs(x / (double)w - fish) < 0.06; if (hits[x] >= (near ? 4 : 9) && hits[x] + (near ? 3 : 0) > best) { best = hits[x] + (near ? 3 : 0); at = x; } }
        if (best == 0) { unseen++; at = fish; return false; }
        int c = (int)at, least = Math.Max(3, hits[c] / 2); for (int x = Math.Max(0, c - (int)(9 * k)); x <= Math.Min(w - 1, c + (int)(9 * k)); x++) if (hits[x] >= least) { sum += x; n++; }
        at = (sum / n + 0.5) / w; fish = at; unseen = 0; if (hits[c] >= 9) known = true; return true;
    }

    // A reel opens with the marker in the middle of a lit bar that sits in the middle of the track.
    public override bool Opens(Frame f)
    {
        double x, l, r; Slasher g = new Slasher(); if (!g.Fish(f, out x) || !g.known || Math.Abs(x - 0.5) > 0.012 || !g.Bar(f, out l, out r)) return false;
        return g.Score > 1.2 && Math.Abs((l + r) / 2 - 0.5) < 0.012 && Progress(f) >= 0;
    }

    // Pink to pale blue as far as it is full, nearly black from there on.
    public override double Progress(Frame f)
    {
        double k = f.W / 778.0; int a = (int)Math.Round(182 * k), b = (int)Math.Round(596 * k), end = a, bad = 0, n = 0; int[] rows = { (int)Math.Round(163 * k), Math.Min(f.H - 1, (int)Math.Round(165 * k)) };
        Func<int, bool> full = x => { foreach (int y in rows) { int p = f.Px[y * f.W + x]; if (((p >> 16) & 255) < 165 || (p & 255) < 90) return false; } return true; };
        for (int x = a; x < b; x++) if (full(x)) end = x + 1;
        for (int x = a; x < b; x += 2) { n++; if (x < end ? !full(x) : View.Lum(f.Px[rows[0] * f.W + x]) > 135) bad++; }
        return bad > n * 0.15 ? -1 : (end - a) / (double)(b - a);
    }
    public Slasher() { Doing = "following the bar as it stretches"; }

    // How much column x steps up in brightness or warmth to one side, in nearly every row of the bar, so that scenery does not count.
    static double Step(Frame f, int x, int side, int[] rows, double k)
    {
        int near = Math.Max(1, (int)Math.Round(k)), n = Math.Max(1, (int)Math.Round(3 * k)); double[] light = new double[rows.Length], warm = new double[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            double l = 0, h = 0; int o = rows[i] * f.W;
            for (int j = near; j < near + n; j++)
            {
                int a = x + side * j, b = x - side * j; if (a < 0 || b < 0 || a >= f.W || b >= f.W) return 0; int p = f.Px[o + a], q = f.Px[o + b];
                l += View.Lum(p) - View.Lum(q); h += ((p >> 16) & 255) - (p & 255) - ((q >> 16) & 255) + (q & 255);
            }
            light[i] = l / n; warm[i] = h / n;
        }
        Array.Sort(light); Array.Sort(warm); int low = rows.Length / 4; return Math.Max(Math.Min(3, light[low] / 30), Math.Min(3, warm[low] / 7));
    }
    static double[] Color(Frame f, int x, int[] rows, double k)
    {
        double[] c = new double[3]; int n = 0;
        for (int j = -(int)k; j <= (int)k; j++) { int a = x + j; if (a < 0 || a >= f.W) continue; foreach (int y in rows) { int p = f.Px[y * f.W + a]; c[0] += (p >> 16) & 255; c[1] += (p >> 8) & 255; c[2] += p & 255; n++; } }
        for (int i = 0; i < 3; i++) c[i] /= Math.Max(1, n); return c;
    }
    static double Gap(double[] a, double[] b) { return Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]) + Math.Abs(a[2] - b[2]); }

    public override bool Bar(Frame f, out double left, out double right)
    {
        left = right = 0; if (!known) return false;
        double k = f.W / 778.0; int w = f.W; int[] rows = new int[11]; for (int i = 0; i < 11; i++) rows[i] = (int)Math.Round((92 + 3 * i) * k); double[] ls = new double[w], rs = new double[w];
        System.Threading.Tasks.Parallel.For(0, w, x => { ls[x] = Step(f, x, 1, rows, k); rs[x] = Step(f, x, -1, rows, k); });
        List<int> a = Peaks(ls, k), b = Peaks(rs, k); int inset = (int)Math.Round(5 * k), wall = (int)Math.Round(7 * k); double best = 0, from = 0, to = 0;
        double least = usual > 0 ? usual * 0.93 : 0.12, most = usual > 0 ? Math.Min(0.9, usual * 2.1) : 0.7; a.Add(-1); b.Add(w);
        foreach (int l in a) foreach (int r in b)
            {
                double size = (r - l) / (double)w; if (l < 0 && r >= w || size < least || size > most) continue;
                double[] cl = Color(f, l < 0 ? inset : l + inset, rows, k), cr = Color(f, r >= w ? w - 1 - inset : r - inset, rows, k); double odd = Gap(cl, cr); if (odd > 60) continue; // the same bar at both ends
                double s = Math.Min(l < 0 ? 0.8 : ls[l], r >= w ? 0.8 : rs[r]) - odd / 60;
                s -= Math.Min(1, Math.Abs((l + r) / 2.0 / w - mid) * 4 / (1 + lost)); if (wide > 0) s -= Math.Min(0.6, Math.Abs(size - wide) * 2);
                if (s > best) { best = s; from = Math.Max(0, l); to = Math.Min(w, r); }
            }
        if (best < 0.15 && wide > 0) // only one end to be seen: the other is under the fish, a slash or a companion's bite
            foreach (int side in new int[] { 1, -1 }) foreach (int x in side == 1 ? a : b)
                {
                    if (x < 0 || x >= w) continue; double l = side == 1 ? x : x - wide * w, r = l + wide * w; if (l < -wall || r > w + wall) continue;
                    double s = 0.5 * (side == 1 ? ls[x] : rs[x]) - Math.Abs((l + r) / 2 / w - mid) * 8 / (1 + lost); if (s > Math.Max(best, 0.15)) { best = s; from = Math.Max(0, l); to = Math.Min(w, r); }
                }
        Score = best; if (best < 0.15) { lost++; return false; }
        left = from / w; right = to / w; mid = (left + right) / 2; wide = right - left; if (usual == 0) usual = wide; lost = 0; return true;
    }
    static List<int> Peaks(double[] s, double k)
    {
        List<int> to = new List<int>(); int n = Math.Max(2, (int)Math.Round(4 * k));
        for (int x = n; x < s.Length - n; x++) { if (s[x] < 0.6) continue; bool top = true; for (int j = -n; j <= n && top; j++) if (s[x + j] > s[x] || j < 0 && s[x + j] == s[x]) top = false; if (top) { int e = x; while (e + 1 < s.Length && s[e + 1] == s[x]) e++; to.Add((x + e) / 2); } }
        return to;
    }
}
// Draws a Fabulous Rod reel with pale scenery behind its text, in which the bar stretches and goes dark, for the self-test.
static class SlasherTest
{
    public static bool Run(System.Text.StringBuilder log)
    {
        Slasher g = new Slasher(); bool opens = false; int good = 0, n = 0;
        for (double t = 0; t < 6; t += 1 / 20.0)
        {
            double wide = 0.324 + (t < 1.5 ? 0 : 0.245 * Math.Max(0, 1 - (t - 1.5) / 3)), mid = t < 1 ? 0.5 : 0.5 + 0.25 * Math.Sin((t - 1) * 1.7), fish = t < 1 ? 0.5 : 0.5 + 0.2 * Math.Sin((t - 1) * 2.3), fill = 0.1 + t * 0.12;
            mid = Math.Max(wide / 2, Math.Min(1 - wide / 2, mid)); bool lit = Math.Abs(fish - mid) < wide / 2 && !(t > 2 && t < 3.2); double l, r, x;
            using (Bitmap b = new Bitmap(RodEye.BaseW, RodEye.BaseH, PixelFormat.Format32bppRgb))
            {
                using (Graphics c = Graphics.FromImage(b)) Paint(c, mid, wide, fish, fill, lit, t);
                Frame f = Frame.FromBitmap(b); if (t < 0.02) opens = new Slasher().Opens(f);
                n++; if (g.Fish(f, out x) && Math.Abs(x - fish) < 0.006 && g.Bar(f, out l, out r) && Math.Abs(l - (mid - wide / 2)) < 0.01 && Math.Abs(r - (mid + wide / 2)) < 0.01 && Math.Abs(g.Progress(f) - fill) < 0.02) good++;
            }
        }
        bool none; using (Bitmap b = new Bitmap(RodEye.BaseW, RodEye.BaseH, PixelFormat.Format32bppRgb)) { using (Graphics c = Graphics.FromImage(b)) c.Clear(Color.FromArgb(235, 240, 246)); none = !new Slasher().Opens(Frame.FromBitmap(b)); }
        bool ok = good >= n * 0.96 && opens && none && g.Own;
        log.AppendLine((ok ? "PASS" : "FAIL") + " Fabulous Rod: follows the stretching bar in " + good + " of " + n + " pictures" + (opens ? "" : ", does not notice the reel") + (none ? "" : ", sees a reel in plain scenery")); return ok;
    }
    static void Paint(Graphics c, double mid, double wide, double fish, double fill, bool lit, double t)
    {
        int w = RodEye.BaseW; Func<double, int> at = p => (int)Math.Round(p * w); Action<int, int, int, int, Color> box = (x, y, a, h, q) => { using (Brush b = new SolidBrush(q)) c.FillRectangle(b, x, y, a, h); };
        c.Clear(Color.FromArgb(132, 143, 160)); box(290, 0, 90, 60, Color.FromArgb(235, 250, 255)); for (int i = 0; i < 40; i++) box(i * 53 % w, 70 + i * 17 % 90, 9, 7, Color.FromArgb(118, 128, 146));
        int glow = t > 1.5 && t < 4 ? 30 : 0; box(0, 91, w, 32, Color.FromArgb(64 + glow, 63 + glow / 2, 69 + glow)); int l = at(mid - wide / 2), r = at(mid + wide / 2);
        box(l, 88, r - l, 20, lit ? Color.FromArgb(246, 228, 247) : Color.FromArgb(88, 68, 62)); box(l, 108, r - l, 20, lit ? Color.FromArgb(233, 243, 250) : Color.FromArgb(84, 66, 60));
        box(r - 52, 106, 24, 4, Color.FromArgb(166, 150, 163)); int m = at(fish); box(m - 5, 74, 10, 64, Color.FromArgb(231, 192, 209));
        int a0 = 182, z = 596, end = a0 + (int)Math.Round(fill * (z - a0)); box(a0, 161, end - a0, 5, Color.FromArgb(235, 213, 240)); box(end, 161, z - end, 5, Color.FromArgb(62, 62, 67));
        if ((int)(t * 20) % 9 == 4) using (Pen p = new Pen(Color.FromArgb(215, 200, 250), 3)) c.DrawLine(p, m - 45, 122, m + 45, 96);
    }
}// Draws an Oppressor reel the way it looks in the game and plays one orb on it, for the self-test.
static class RiposteTest
{
    public static bool Run(System.Text.StringBuilder log)
    {
        Rectangle track = new Rectangle(60, 520, 778, 36); Riposte g = new Riposte(); double strike = 1.9, key = -1; int good = 0, n = 0, early = 0; const double spot = 0.5, fish = 0.68, from = 0.35, to = 0.78;
        for (double t = 0; t < 2.1; t += 1 / 30.0)
        {
            double wide = t < 0.35 || t > strike ? 0 : Riposte.Width(strike - t);
            using (Bitmap b = new Bitmap(898, 640, PixelFormat.Format32bppRgb))
            {
                using (Graphics c = Graphics.FromImage(b)) Paint(c, track, t, wide, spot, fish, from, to, strike);
                Frame w = Frame.FromBitmap(b); Rectangle r = RodEye.Region(track); Frame f = w.Cut(r.X, r.Y, r.Width, r.Height); double l, h, x;
                if (t < strike - 0.1) { n++; bool sees = g.Fish(f, out x); if (sees && Math.Abs(x - fish) < 0.01 && g.Bar(f, out l, out h) && Math.Abs(l - from) < 0.015 && Math.Abs(h - to) < 0.015) good++; }
                g.See(new View(w, 0, 0, track), t, t + 0.05); if (g.Tap) { if (t < strike - 0.25) early++; if (key == -1) key = t + 0.05 - strike; }
            }
        }
        bool ok = good >= n * 0.95 && early == 0 && key > -0.25 && key < -0.1 && Math.Abs(g.Mark - spot) < 0.01;
        log.AppendLine((ok ? "PASS" : "FAIL") + " Oppressor: reads the reel in " + good + " of " + n + " pictures, key " + (key > -1 ? (-key * 1000).ToString("0") + " ms before the orb strikes, while the box is blue" : "never pressed")); return ok;
    }
    static void Paint(Graphics c, Rectangle track, double t, double wide, double spot, double fish, double from, double to, double strike)
    {
        int x0 = track.X, y0 = RodEye.Region(track).Y; Func<double, int> at = p => x0 + (int)Math.Round(p * track.Width); Action<int, int, int, int, int, int, int> box = (x, y, w, h, r, g, b) => { using (Brush q = new SolidBrush(Color.FromArgb(r, g, b))) c.FillRectangle(q, x, y, w, h); };
        box(0, 0, 898, 640, 140, 106, 104); box(x0, y0 + 84, track.Width, 42, 0, 0, 1); box(x0, y0 + 85, track.Width, 3, 72, 76, 80); box(x0, y0 + 115, track.Width, 7, 125, 135, 143);
        foreach (int tick in new int[] { 66, 132, 213, 680 }) box(x0 + tick, y0 + 85, 4, 36, 130, 140, 150);
        box(at(from), y0 + 86, at(to) - at(from), 24, 95, 110, 124); box(at(from), y0 + 110, at(to) - at(from), 13, 60, 68, 76);
        box(at(fish) - 5, y0 + 60, 11, 26, 177, 195, 214); box(at(fish) - 3, y0 + 86, 7, 68, 160, 176, 190);
        if (wide > 0)
        {
            int m = at(spot), h = (int)(wide / 2); foreach (int side in new int[] { -1, 1 }) { int x = m + side * h; box(x - 1, y0 + 78, 3, 20, 254, 254, 254); box(x - 1, y0 + 112, 3, 20, 254, 254, 254); foreach (int y in new int[] { 78, 129 }) box(side < 0 ? x : x - 12, y0 + y, 13, 3, 254, 254, 254); }
            if (strike - t <= 0.25 && t <= strike) { box(m - 23, y0 + 82, 46, 30, 168, 188, 207); box(m - 23, y0 + 112, 46, 15, 106, 119, 136); }
            c.FillPolygon(Brushes.Black, new Point[] { new Point(m, y0 + 84), new Point(m + 20, y0 + 104), new Point(m, y0 + 124), new Point(m - 20, y0 + 104) });
        }
        double away = Math.Max(0, strike - t); if (away < 0.25) using (Brush q = new SolidBrush(Color.FromArgb(14, 14, 16))) c.FillEllipse(q, at(spot) - 31, (int)(y0 + 104 - 31 - 26 - away * 1500), 62, 62);
    }
}
// Tranquility Rod: no bar at all, but notes falling down four lanes (D F J K) onto rings.
class Lanes
{
    static readonly double[] Xs = { 675, 865, 1055, 1245 }; const double RingY = 796, Top = 176, Inner = 40;
    public static readonly byte[] Keys = { 0x44, 0x46, 0x4A, 0x4B };
    readonly List<Note>[] notes = new List<Note>[4]; double speed; double[][] last = new double[4][];
    public Lanes() { for (int i = 0; i < 4; i++) { notes[i] = new List<Note>(); last[i] = new double[0]; } }

    public static Rectangle Area(Rectangle game) { double k = game.Height / 1009.0; return new Rectangle(game.X + game.Width / 2 - (int)(370 * k), game.Y + (int)(150 * k), (int)(740 * k), (int)(824 * k)); }
    static double X(Rectangle g, double x) { return g.X + g.Width / 2.0 + (x - 960) * g.Height / 1009.0; }
    static double Y(Rectangle g, double y) { return g.Y + (y - 23) * g.Height / 1009.0; }

    static bool Tint(int lane, int p)
    {
        int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        switch (lane) { case 0: return g > 200 && b > 200 && r < 170; case 1: return b > 200 && g < 150 && r < 190; case 2: return r > 200 && g > 190 && b < 210; default: return r > 180 && g < 170 && b > 130; } // a companion's bite tints the lanes blue for a while
    }

    // All four rings are in place.
    public static bool Shown(View v, Rectangle game)
    {
        double k = game.Height / 1009.0;
        for (int i = 0; i < 4; i++)
        {
            int hit = 0; for (int a = 0; a < 24; a++) { double t = a * Math.PI / 12; if (Tint(i, v.At(X(game, Xs[i]) + 47 * k * Math.Cos(t), Y(game, RingY) + 47 * k * Math.Sin(t)))) hit++; }
            if (hit < 17) return false;
        }
        return true;
    }

    public static double Progress(View v, Rectangle game)
    {
        int best = 0; double step = 1009.0 / game.Height; // it sits a little higher in a small window
        for (double y = 968; y <= 986; y += step) { int on = 0; for (double x = 678; x < 1242; x += 4) if (View.Low(v.At(X(game, x), Y(game, y))) > 200) on++; else break; best = Math.Max(best, on); }
        return best / 141.0;
    }

    // Middles of the notes in one lane. A note is a filled disc; the ring it lands on is hollow.
    double[] Notes(View v, Rectangle game, int lane)
    {
        List<double> found = new List<double>(); double k = game.Height / 1009.0, x = X(game, Xs[lane]); int n = (int)(RingY + 60 - Top); bool[] lit = new bool[n + 1];
        for (int i = 0; i <= n; i++) { int s = 0; for (int d = -24; d <= 24; d += 12) if (View.Lum(v.At(x + d * k, Y(game, Top + i))) > (lane == 1 ? 62 : 82)) s++; lit[i] = s >= 4; }
        for (int i = 0; i <= n; )
        {
            if (!lit[i]) { i++; continue; }
            int j = i; while (j <= n && (lit[j] || j + 2 <= n && lit[j + 2])) j++;
            if (j - i > 75) found.Add(j - i < 125 ? Top + (i + j) / 2.0 : Top + j - 52); // a longer run is a note running into the ring's edge or another note
            i = j + 1;
        }
        return found.ToArray();
    }

    class Note { public readonly List<double[]> At = new List<double[]>(); public double T, Y; public bool Pressed; }
    double startAt = -1;

    // Lanes whose key should go down now. Every note is followed all the way down. All of them fall equally fast, so their speed comes
    // from all sightings together, and each note's landing time from all of its own: one look can be a whole game picture old.
    // A companion's bite ("CHOMP!") stops every note in its tracks for some seconds. So notes are timed by a clock of their own,
    // which stands still while they do: it is set by how far they are behind the place they should have reached.
    double still; bool stopped; int back;
    public double Still { get { return still; } }
    void Clock(double[][] now, double t)
    {
        if (speed <= 0) return; List<double> late = new List<double>();
        for (int i = 0; i < 4; i++)
            foreach (Note n in notes[i])
            {
                if (n.At.Count < 3 || n.Y > RingY - 60) continue; double hit = Hit(n), due = RingY - (hit - (t - still)) * speed, best = 1e9;
                foreach (double y in now[i]) if (y > n.Y - 20 && y < RingY - 20 && Math.Abs(y - due) < Math.Abs(best)) best = due - y;
                if (Math.Abs(best) < 90) late.Add(best / speed);
            }
        if (late.Count == 0) { if (stopped) still += t - clockAt; return; } // nothing to go by: as it was
        late.Sort(); double by = late[late.Count / 2];
        if (!stopped && by < 0.05) return; // a game picture that came late is no stop
        stopped = true; still += by; back = Math.Abs(by) < 0.008 ? back + 1 : 0; if (back >= 6) { stopped = false; back = 0; }
    }
    double clockAt;
    double Hit(Note n) { double[] hits = new double[n.At.Count]; for (int j = 0; j < hits.Length; j++) hits[j] = n.At[j][0] + (RingY - n.At[j][1]) / speed; Array.Sort(hits); return hits[hits.Length / 2]; }

    public List<int> See(View v, Rectangle game, double t, double land)
    {
        double[][] seen = new double[4][]; for (int i = 0; i < 4; i++) seen[i] = Notes(v, game, i); return See(seen, t, land);
    }
    public List<int> See(double[][] seen, double t, double land)
    {
        if (startAt < 0) startAt = t; bool joined = t - startAt < 0.5; Clock(seen, t); clockAt = t; t -= still; land -= still;
        List<int> press = new List<int>(); double pace = speed > 0 ? speed : 850, stt = 0, sty = 0; double[][] now = new double[4][];
        for (int i = 0; i < 4; i++)
        {
            now[i] = seen[i]; List<Note> free = new List<Note>(notes[i]);
            foreach (double y in now[i])
            {
                Note n = null; double near = 48; foreach (Note q in free) { double d = Math.Abs(q.Y + pace * (t - q.T) - y); if (d < near) { near = d; n = q; } }
                if (n == null) { if (y > RingY - (joined ? 60 : 200)) continue; /* notes come from the top: this is the flash of a ring */ n = new Note(); notes[i].Add(n); } else free.Remove(n);
                n.T = t; n.Y = y; if (y < RingY - 60) n.At.Add(new double[] { t, y }); // further down it runs together with the ring
            }
            notes[i].RemoveAll(q => t - q.T > 2);
            foreach (Note q in notes[i])
            {
                if (q.At.Count < 4 || q.At[q.At.Count - 1][0] - q.At[0][0] < 0.08) continue; double mt = 0, my = 0; foreach (double[] p in q.At) { mt += p[0] / q.At.Count; my += p[1] / q.At.Count; }
                foreach (double[] p in q.At) { stt += (p[0] - mt) * (p[0] - mt); sty += (p[0] - mt) * (p[1] - my); }
            }
        }
        last = now; if (stt > 0 && sty / stt > 200) speed = sty / stt; if (speed <= 0) return press;
        for (int i = 0; i < 4; i++)
            foreach (Note n in notes[i])
            {
                if (n.Pressed || n.At.Count < 3) continue; double hit = Hit(n); if (land < hit - 0.008) continue;
                n.Pressed = true; if (land < hit + 0.12 && !press.Contains(i)) press.Add(i);
            }
        return press;
    }
    public double Speed { get { return speed; } }
    public double[][] NotesNow { get { return last; } }
}
