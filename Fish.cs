using System; using System.Collections.Generic; using System.Drawing;

// A fish in reach of the harpoon: where to aim, how thick it is there, and the name on it.
class Target { public double X, Y, Thick; public Rectangle Name; public int Color; }

// Finds the fish the game marks for the harpoon. Each has an outline and a name in one flat colour, the colour of its rarity, and a light tint of it inside.
static class FishEye
{
    public static int Loose = 20; // how far a colour may be off. (Testing on JPG pictures needs more.)
    // Trash, common, uncommon, unusual, rare, legendary and mythical, measured in the game. Exotic and secret ones keep changing, so theirs is worked out from the screen each time.
    static readonly int[] Usual = { 0x919191, 0x8EBBBF, 0xA1FFA9, 0xC087C6, 0x776CB5, 0xF0B56D, 0xFF3E78 };

    // Colours that make up many thin lines, exactly the same all along. Only drawn things are like that, never water, sand or rock.
    static readonly int[] counts = new int[1 << 18], owner = new int[1 << 18];
    public static List<int> Lines(Frame f, double k)
    {
        Array.Clear(counts, 0, counts.Length); int d = Math.Max(3, (int)Math.Round(4 * k)), top = (int)(0.04 * f.H) + d, low = (int)(0.93 * f.H) - d; List<int> found = new List<int>(), many = new List<int>(); int need = (int)(70 * k);
        for (int y = top; y < low; y += 2) for (int x = d; x < f.W - d; x++)
        {
            int i = y * f.W + x, p = f.Px[i]; if (Gap(p, f.Px[i - d]) <= 22 || Gap(p, f.Px[i + d]) <= 22) if (Gap(p, f.Px[i - d * f.W]) <= 22 || Gap(p, f.Px[i + d * f.W]) <= 22) continue;
            int c = p & 0xFFFFFF, h = (int)((uint)(c * 0x9E3779B1L) >> 14); if (counts[h] == 0) owner[h] = c; else if (owner[h] != c) { counts[h]--; continue; } if (++counts[h] == need) many.Add(h);
        }
        many.Sort((a, b) => counts[b].CompareTo(counts[a])); foreach (int h in many) { int o = owner[h]; if (counts[h] < need || found.Count >= 5 || Math.Min((o >> 16) & 255, (o >> 8) & 255) > 249) continue; /* glowing things are plain white or yellow */ bool have = false; foreach (int c in Usual) if (Gap(c, owner[h]) <= Loose) have = true; foreach (int c in found) if (Gap(c, owner[h]) <= Loose) have = true; if (!have) found.Add(owner[h]); }
        return found;
    }
    static int Gap(int p, int q) { return Math.Max(Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255)), Math.Max(Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255)), Math.Abs((p & 255) - (q & 255)))); }
    static int Light(int p) { return 2 * ((p >> 16) & 255) + 5 * ((p >> 8) & 255) + (p & 255); }
    static double Off(int p, int q) { int r = ((p >> 16) & 255) - ((q >> 16) & 255), g = ((p >> 8) & 255) - ((q >> 8) & 255), b = (p & 255) - (q & 255); return Math.Sqrt(r * r + g * g + b * b); }

    const int N = 6; // how many colours one small square may hold: the letters, the water between them, and the blends at their edges
    class Cell { public int Color, Count; public bool Done; }
    // Names: letters of one flat colour with a dark rim, in a row. The colour may change slowly along the name, as it does on the rarest fish.
    public static List<KeyValuePair<Rectangle, int>> Names(Frame f, double k)
    {
        int s = Math.Max(5, (int)Math.Round(8 * k)), cw = f.W / s, ch = f.H / s, rim = Math.Max(3, (int)Math.Round(6 * k)), flat = Loose / 2; Cell[] cells = new Cell[cw * ch * N]; int[] col = new int[N], num = new int[N];
        for (int cy = 1; cy < ch - 1; cy++) for (int cx = 1; cx < cw - 1; cx++)
        {
            Array.Clear(num, 0, N);
            for (int y = cy * s; y < cy * s + s; y += 2) for (int x = cx * s; x < cx * s + s; x++)
            {
                int i = y * f.W + x, p = f.Px[i]; if (Gap(p, f.Px[i + 1]) > flat && Gap(p, f.Px[i - 1]) > flat) continue;
                int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; if (Math.Max(r, Math.Max(g, b)) < 100) continue;
                int l = Light(p) * 19 / 20; bool left = false, right = false; for (int d = 1; d <= rim; d++) { if (Light(f.Px[i - d]) < l) left = true; if (Light(f.Px[i + d]) < l) right = true; } if (!left || !right) continue;
                int at = -1; for (int j = 0; j < N; j++) if (num[j] > 0 && Gap(col[j], p) <= Loose) { at = j; break; } if (at < 0) for (int j = 0; j < N; j++) if (num[j] == 0) { at = j; col[j] = p; break; } if (at >= 0) num[at]++;
            }
            for (int j = 0; j < N; j++) if (num[j] >= Math.Max(2, s * s / 28)) { Cell c = new Cell(); c.Color = col[j]; c.Count = num[j]; cells[(cy * cw + cx) * N + j] = c; }
        }
        List<KeyValuePair<Rectangle, int>> found = new List<KeyValuePair<Rectangle, int>>(); Stack<int> todo = new Stack<int>();
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == null || cells[i].Done) continue; int x0 = cw, x1 = 0, y0 = ch, y1 = 0, n = 0; Dictionary<int, int> votes = new Dictionary<int, int>(); cells[i].Done = true; todo.Push(i);
            while (todo.Count > 0)
            {
                int at = todo.Pop(), x = at / N % cw, y = at / N / cw; Cell c = cells[at]; n++; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); int v; votes.TryGetValue(c.Color, out v); votes[c.Color] = v + c.Count;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -3; dx <= 3; dx++) { int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= cw || yy >= ch) continue; for (int j = 0; j < N; j++) { int q = (yy * cw + xx) * N + j; Cell o = cells[q]; if (o != null && !o.Done && Gap(o.Color, c.Color) <= Loose) { o.Done = true; todo.Push(q); } } }
            }
            int w = (x1 - x0 + 1) * s, h = (y1 - y0 + 1) * s; if (w < 60 * k || w > 620 * k || h > 80 * k || w < 1.5 * h || n < 6 || n * s * s < 0.3 * w * h) continue;
            int best = 0, most = 0; foreach (KeyValuePair<int, int> v in votes) if (v.Value > most) { most = v.Value; best = v.Key; }
            // The water between the letters has a dark rim as well, but it goes on around the name.
            int same = 0, all = 0; for (int x = x0 * s; x <= x1 * s + s; x += 3) foreach (int y in new int[] { y0 * s - s, y1 * s + 2 * s }) if (y >= 0 && y < f.H && x < f.W) { all++; if (Gap(f.Px[y * f.W + x], best) <= Loose + 8) same++; } if (all == 0 || same > 0.3 * all) continue;
            found.Add(new KeyValuePair<Rectangle, int>(new Rectangle(x0 * s - 2, y0 * s - 2, w + 4, h + 4), best & 0xFFFFFF));
        }
        return found;
    }
    class Body { public int X0, X1, LastX; public double LastMid, Thick, X, Y; public int Columns; }
    public static List<Target> Find(Frame f, double k)
    {
        List<KeyValuePair<Rectangle, int>> names = Names(f, k); List<int> colors = new List<int>(Usual); colors.AddRange(Lines(f, k));
        List<Target> all = new List<Target>(); int step = Math.Max(3, (int)Math.Round(4 * k)), inside = Math.Max(3, (int)Math.Round(4 * k)), top = (int)(0.04 * f.H), low = (int)(0.93 * f.H);
        foreach (int color in colors)
        {
            List<Body> bodies = new List<Body>(); List<int> cross = new List<int>();
            for (int x = step; x < f.W - step; x += step)
            {
                cross.Clear(); for (int y = top; y < low; y++) if (Gap(f.Px[y * f.W + x], color) <= Loose && !InName(names, x, y)) { int from = y; while (y < low && Gap(f.Px[y * f.W + x], color) <= Loose) y++; if (y - from <= 14 * k + 2) cross.Add((from + y) / 2); }
                for (int i = 0; i + 1 < cross.Count; i++)
                {
                    int a = cross[i], b = cross[i + 1]; if (b - a < 9 * k || b - a > 420 * k) continue; if (!Tinted(f, x, a, inside, color) || !Tinted(f, x, b, -inside, color)) continue; if (Off(f.Px[(a + inside) * f.W + x], f.Px[(b - inside) * f.W + x]) > 120) continue; // the tint is between the two lines, so this is the fish and not a gap
                    double mid = (a + b) / 2.0; Body into = null; foreach (Body o in bodies) if (x - o.LastX <= 3 * step && Math.Abs(o.LastMid - mid) < 16 * k) into = o; if (into == null) { into = new Body(); into.X0 = x; bodies.Add(into); }
                    into.X1 = into.LastX = x; into.LastMid = mid; into.Columns++; if (b - a > into.Thick) { into.Thick = b - a; into.X = x; into.Y = mid; }
                }
            }
            foreach (Body b in bodies) if (b.Columns >= 2 && b.Thick >= 9 * k) { Target t = new Target(); t.X = b.X; t.Y = b.Y; t.Thick = b.Thick; t.Color = color; foreach (KeyValuePair<Rectangle, int> n in names) if (Gap(n.Value, color) <= Loose && Rectangle.Inflate(n.Key, (int)(110 * k), (int)(70 * k)).Contains((int)b.X, (int)b.Y)) { t.Name = n.Key; break; } all.Add(t); }
        }
        // The name sits on the middle of its fish. A small one hides behind it, so the name is a place to aim at as well.
        foreach (KeyValuePair<Rectangle, int> n in names) { if (n.Key.Bottom < top || n.Key.Y > low) continue; Target t = new Target(); t.X = n.Key.X + n.Key.Width / 2.0; t.Y = n.Key.Y + n.Key.Height / 2.0; t.Thick = 0.8 * n.Key.Height; t.Name = n.Key; t.Color = n.Value & 0xFFFFFF; all.Add(t); }
        all.Sort((a, b) => (Worth(b) * (0.5 + b.Y / f.H)).CompareTo(Worth(a) * (0.5 + a.Y / f.H))); /* lower on the screen is nearer, so the harpoon gets there sooner */ List<Target> kept = new List<Target>(); foreach (Target t in all) { bool near = false; foreach (Target o in kept) if (Math.Abs(o.X - t.X) < Math.Max(70 * k, 1.1 * o.Thick) && Math.Abs(o.Y - t.Y) < Math.Max(24 * k, 0.6 * o.Thick)) near = true; if (!near && kept.Count < 14) kept.Add(t); } return kept;
    }
    // Thick ones first, since they are near and easy to hit; those with a name on them before the rest; and white texts, which are mostly the game's own, last.
    static double Worth(Target t) { int c = t.Color; bool white = Math.Min((c >> 16) & 255, Math.Min((c >> 8) & 255, c & 255)) > 185; return t.Thick * (t.Name.IsEmpty ? 0.6 : 1) * (white ? 0.25 : 1); }
    static bool InName(List<KeyValuePair<Rectangle, int>> names, int x, int y) { foreach (KeyValuePair<Rectangle, int> n in names) if (n.Key.Contains(x, y)) return true; return false; }
    static bool Tinted(Frame f, int x, int y, int d, int color) { int a = y + d, b = y - d; if (a < 0 || b < 0 || a >= f.H || b >= f.H) return false; return Off(f.Px[a * f.W + x], color) < Off(f.Px[b * f.W + x], color) - 8; }
}