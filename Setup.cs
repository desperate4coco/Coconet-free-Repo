// "Do it for me" on the Setup page: gets the game ready for the macro. It opens the game's own menus, reads what they say, changes only
// what is wrong, and closes them again. It never clicks an Equip button, buys or sells.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Where things are in the game's menus. Everything is found by its writing, so it does not depend on the size of the window.
static class SetupEyes
{
    // The companions that tug or ram the player, by the game's wiki, all 29 looked at on 2027-01-01.
    public static readonly string[] Movers = { "Nico", "Little Meg", "Rudolph the Reindeer", "Hail Husky", "Him" };

    static readonly string[] Harmless = { "Gary 'Gator", "Tropical Toucan", "Silly Seal", "Beak Bill", "Flopping Salmon", "Plunderbeak", "Penguin Pal", "Mutated Sharky", "Smudge", "Relic Construct", "Mosswaddler", "Sunhat Starfish", "Terroscuttler", "Ollie Otter", "Scrap-Bot", "Comet", "Idol Taiga", "Budling", "Miso", "Witch Kitty", "Giddy Ghost", "Baby Nessie", "Gus the Gobbler", "Sammy Snowman" };
    // Whether it is surely one of the others.
    public static bool Calm(List<string> card) { for (int i = 0; i < card.Count && i < 3; i++) foreach (string m in Harmless) if (Plain(card[i]).Length < m.Length + 4 && RodName.Near(card[i], m)) return true; return false; }

    public static int Scale(int wide) { return Math.Max(1, Math.Min(2, 2600 / Math.Max(1, wide))); } // Windows reads pictures up to 2600 wide
    // Roblox's own menu: a column at the left, and a panel in the middle of what is left over.
    public static Rectangle Column(Rectangle game) { return new Rectangle(game.X, game.Y, Math.Min(game.Width, Math.Max(460, game.Width / 5)), game.Height); }
    public static Rectangle Panel(Rectangle game) { int side = Math.Min(330, game.Width / 3), wide = Math.Min(game.Width - side, Math.Max(1000, game.Width / 2)); return new Rectangle(game.X + side + (game.Width - side - wide) / 2, game.Y, wide, game.Height); }
    // Where Fisch shows its windows, and the buttons at the top.
    public static Rectangle Middle(Rectangle game) { int wide = Math.Min(game.Width, Math.Max(1240, game.Width * 2 / 3)); return new Rectangle(game.X + (game.Width - wide) / 2, game.Y, wide, game.Height); }
    public static Rectangle Top(Rectangle game) { int wide = Math.Min(game.Width, Math.Max(700, game.Width / 2)); return new Rectangle(game.X + (game.Width - wide) / 2, game.Y, wide, Math.Min(game.Height, Math.Max(80, game.Height / 12))); }

    static string Plain(string s) { return Regex.Replace(s, "[^A-Za-z]", "").ToLowerInvariant(); }
    public static Point Mid(RectangleF r) { return new Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)); }
    static bool Level(RectangleF a, RectangleF b) { return Math.Abs(a.Y + a.Height / 2 - b.Y - b.Height / 2) < Math.Max(a.Height, b.Height) * 0.7; }
    public static bool Is(string word, string name) { string a = Plain(word); return a == name.ToLowerInvariant() || name.Length > 4 && Math.Abs(a.Length - name.Length) < 2 && RodName.Wrong(a, name) <= 3; }
    public static bool Word(List<KeyValuePair<string, RectangleF>> words, string name, out RectangleF at) { foreach (KeyValuePair<string, RectangleF> w in words) if (Is(w.Key, name)) { at = w.Value; return true; } at = RectangleF.Empty; return false; }
    // Two words on one line, the second to the right of the first.
    public static bool Row(List<KeyValuePair<string, RectangleF>> words, string first, string second, out RectangleF a, out RectangleF b)
    {
        foreach (KeyValuePair<string, RectangleF> w in words) if (Is(w.Key, first)) foreach (KeyValuePair<string, RectangleF> q in words) if (Is(q.Key, second) && q.Value.X > w.Value.X && Level(w.Value, q.Value)) { a = w.Value; b = q.Value; return true; }
        a = b = RectangleF.Empty; return false;
    }
    public static string After(List<KeyValuePair<string, RectangleF>> words, RectangleF row, float from, out RectangleF where)
    {
        List<KeyValuePair<string, RectangleF>> on = words.FindAll(delegate(KeyValuePair<string, RectangleF> w) { return w.Value.X > from && Level(w.Value, row) && Plain(w.Key) != ""; }); on.Sort(delegate(KeyValuePair<string, RectangleF> a, KeyValuePair<string, RectangleF> b) { return a.Value.X.CompareTo(b.Value.X); });
        where = RectangleF.Empty; string s = ""; foreach (KeyValuePair<string, RectangleF> w in on) { if (!where.IsEmpty && w.Value.X - where.Right > 2.5 * Math.Max(12, row.Height)) break; /* something else that lies beside it */ where = where.IsEmpty ? w.Value : RectangleF.Union(where, w.Value); s += w.Key + " "; } return s.Trim();
    }

    // --- Roblox's menu
    public static bool RobloxMenu(List<KeyValuePair<string, RectangleF>> column) { RectangleF a, b; return Word(column, "Leave", out a) && Word(column, "Respawn", out b) && b.Y > a.Y; }
    // 1: on, 0: off, -1: the line is not in sight or not readable.
    public static int ShiftLock(List<KeyValuePair<string, RectangleF>> panel, out RectangleF value)
    {
        RectangleF a, b; value = RectangleF.Empty; if (!Row(panel, "Shift", "Lock", out a, out b)) return -1; RectangleF c, d; if (Row(panel, "Lock", "Switch", out c, out d)) b = d; string says = Plain(After(panel, a, b.Right + 20, out value).Replace('0', 'O'));
        return says.StartsWith("of") ? 0 : says == "on" ? 1 : -1;
    }
    // The light arrow to the right of a value.
    public static bool Arrow(Func<Rectangle, Bitmap> shot, Rectangle game, RectangleF value, out Point at)
    {
        at = Point.Empty; int y = (int)(value.Y + value.Height / 2), from = (int)value.Right + 30; Rectangle a = Rectangle.Intersect(game, new Rectangle(from, y - 9, 420, 19)); if (a.Width < 30 || a.Height < 10) return false;
        using (Bitmap b = shot(a)) { Frame f = Frame.FromBitmap(b); int first = -1, last = -1; for (int x = 0; x < f.W; x++) { int lit = 0; for (int r = 0; r < f.H; r++) if (View.Low(f.Px[r * f.W + x]) > 170) lit++; if (lit >= 2) { if (first < 0) first = x; last = x; } else if (first >= 0 && x - last > 4) break; } if (first < 0 || last - first < 4 || last - first > 40) return false; at = new Point(a.X + (first + last) / 2, y); return true; }
    }

    // --- the companions
    public static bool Satchel(List<KeyValuePair<string, RectangleF>> words, out RectangleF title) { RectangleF b; return Row(words, "Companions", "Unlocked", out title, out b); }
    public static Point SatchelSearch(RectangleF title) { return new Point((int)(title.X + 4.4 * title.Width), (int)(title.Y + title.Height / 2)); }
    public static string SatchelSays(List<KeyValuePair<string, RectangleF>> words, RectangleF title) { RectangleF r; return After(words, title, title.X + 3.5f * title.Width, out r).Replace(" ", "").ToLowerInvariant(); }
    // The red button under the companion that is out.
    public static bool Unequip(Func<Rectangle, Bitmap> shot, List<KeyValuePair<string, RectangleF>> words, RectangleF title, out Point at)
    {
        foreach (KeyValuePair<string, RectangleF> w in words)
        {
            if (w.Value.Y < title.Bottom || Plain(w.Key).IndexOf("nequip") < 0 && !Is(w.Key, "Unequip")) continue; int red = 0, green = 0; Rectangle a = Rectangle.Round(w.Value); if (a.Width < 8 || a.Height < 4) continue;
            using (Bitmap b = shot(a)) { Frame f = Frame.FromBitmap(b); foreach (int p in f.Px) { int r = (p >> 16) & 255, g = (p >> 8) & 255; if (r > 130 && r > g + 50) red++; else if (g > 130 && g > r + 40) green++; } }
            if (red > 12 && red > 3 * green) { at = Mid(w.Value); return true; }
        }
        at = Point.Empty; return false;
    }
    // The first lines of writing on the card above a button: the name, and then what it does.
    public static List<string> Card(List<KeyValuePair<string, RectangleF>> words, RectangleF title, Point button)
    {
        float half = title.Width * 0.72f; List<KeyValuePair<string, RectangleF>> on = words.FindAll(delegate(KeyValuePair<string, RectangleF> w) { Point m = Mid(w.Value); return Math.Abs(m.X - button.X) < half && m.Y > title.Bottom + title.Height && m.Y < button.Y - title.Height * 0.5 && Plain(w.Key) != ""; });
        on.Sort(delegate(KeyValuePair<string, RectangleF> a, KeyValuePair<string, RectangleF> b) { return Mid(a.Value).Y.CompareTo(Mid(b.Value).Y); }); List<string> lines = new List<string>();
        while (on.Count > 0) { RectangleF top = on[0].Value; List<KeyValuePair<string, RectangleF>> row = on.FindAll(delegate(KeyValuePair<string, RectangleF> w) { return Level(w.Value, top); }); on.RemoveAll(delegate(KeyValuePair<string, RectangleF> w) { return Level(w.Value, top); }); row.Sort(delegate(KeyValuePair<string, RectangleF> a, KeyValuePair<string, RectangleF> b) { return a.Value.X.CompareTo(b.Value.X); }); string s = ""; foreach (KeyValuePair<string, RectangleF> w in row) s += w.Key + " "; if (Plain(s).Length > 2) lines.Add(s.Trim()); }
        return lines;
    }
    // Which of the companions that move you it is, or "". The short names have to be the whole line, as the text below may hold such a word too.
    public static string Mover(List<string> card)
    {
        for (int i = 0; i < card.Count && i < 3; i++) foreach (string m in Movers) { string l = Plain(card[i]), n = m.ToLowerInvariant(); /* the brackets around a name can pass for an l or an i */ if (m.Length < 5 ? Regex.IsMatch(l, "^[lijt]?" + n + "[lijt]?$") || l.Length == n.Length && RodName.Wrong(l, n) <= 1 : l.Length < m.Length + 4 && RodName.Wrong(l, m) <= 4) return m; } return "";
    }

    // --- the game's settings
    public static bool Menu(List<KeyValuePair<string, RectangleF>> words, out RectangleF head) { RectangleF a, b; head = RectangleF.Empty; if (!Row(words, "Select", "Settings", out a, out b) || b.X - a.Right > 3 * a.Width) return false; head = RectangleF.Union(a, b); return true; }
    public static Point MenuSearch(RectangleF head) { return new Point((int)(head.X - 0.4 * head.Width), (int)(head.Y + head.Height / 2 + 0.21 * head.Width)); }
    // What the special action key is set to, or "" when its line is not in sight.
    public static string ActionKey(List<KeyValuePair<string, RectangleF>> words, out RectangleF value)
    {
        RectangleF a, b; value = RectangleF.Empty; return Row(words, "Special", "Keybind", out a, out b) ? After(words, b, b.Right + 20, out value) : "";
    }
    public static bool ShiftChoice(List<KeyValuePair<string, RectangleF>> words, RectangleF value, out Point at)
    {
        foreach (KeyValuePair<string, RectangleF> w in words) if (w.Value.Y > value.Bottom && w.Value.Y < value.Bottom + 14 * value.Height && Math.Abs(Mid(w.Value).X - Mid(value).X) < 110 && Is(w.Key, "Shift")) { at = Mid(w.Value); return true; }
        at = Point.Empty; return false;
    }
    // The red cross at the corner of the menu.
    public static bool Cross(Func<Rectangle, Bitmap> shot, Rectangle game, RectangleF head, out Point at)
    {
        at = Point.Empty; double u = head.Width; Rectangle a = Rectangle.Intersect(game, new Rectangle((int)(head.X - 1.82 * u), (int)(head.Y + head.Height / 2 - 0.23 * u), (int)(0.3 * u), (int)(0.24 * u))); if (a.Width < 8 || a.Height < 8) return false; long sx = 0, sy = 0; int n = 0;
        using (Bitmap b = shot(a)) { Frame f = Frame.FromBitmap(b); for (int i = 0; i < f.Px.Length; i++) { int p = f.Px[i]; if (((p >> 16) & 255) > 190 && ((p >> 8) & 255) < 50 && (p & 255) < 50) { n++; sx += i % f.W; sy += i / f.W; } } }
        if (n < 20) return false; at = new Point(a.X + (int)(sx / n), a.Y + (int)(sy / n)); return true;
    }
}

static class SetupTest
{
    public static bool Run(StringBuilder log)
    {
        string[][] cards = { new string[] { "Nico", "[Nicol", "A curious little wanderer" }, new string[] { "Nico", "Blessed", "[Nico]" }, new string[] { "Little Meg", "[Little Meg]", "A tiny terror" }, new string[] { "Rudolph the Reindeer", "[Rudolph the ReindeerJ", "nose" }, new string[] { "Hail Husky", "[Hail Husky]" }, new string[] { "Him", "[Him]", "wat da heck" }, new string[] { "", "[Mutated SharkyJ", "Something unstable lurks beneath it" }, new string[] { "", "[Miso]", "He follows him" }, new string[] { "", "[Comet]" }, new string[] { "", "[Silly Seal]", "him" + " and his fish" } };
        bool ok = true; foreach (string[] c in cards) { List<string> card = new List<string>(c); card.RemoveAt(0); string m = SetupEyes.Mover(card); bool good = m == c[0] && SetupEyes.Calm(card) == (c[0] == ""); ok &= good; if (!good) log.AppendLine("     " + c[1] + " -> " + m); }
        log.AppendLine((ok ? "PASS" : "FAIL") + " the setup knows the companions that move you from the others"); return ok;
    }
}

partial class Worker
{
    public volatile string LockSaid = "", PetSaid = "", KeySaid = ""; public volatile bool Preparing; public volatile int Prepared; // Prepared: 1 when it is through, 2 when the key in the game is surely Shift
    string why = "";

    public void Prepare()
    {
        if (Running || thread != null && thread.IsAlive) return; WatchOnly = false; LockSaid = PetSaid = KeySaid = ""; Prepared = 0; Preparing = Running = true;
        thread = new Thread(delegate() { int end = 1; try { end = GetReady(); } catch (Exception e) { Status = "Stopped by an error: " + e.Message; } finally { Mouse(false); Running = Preparing = false; Prepared = end; } }); thread.IsBackground = true; thread.Start();
    }

    // The words in a part of the screen, placed on the screen. ink: 0 as it is, 1 only light letters, 2 letters of any bright colour on a dark ground.
    static List<KeyValuePair<string, RectangleF>> Text(Rectangle game, Rectangle a, int ink, int scale)
    {
        List<KeyValuePair<string, RectangleF>> all = new List<KeyValuePair<string, RectangleF>>(); a = Rectangle.Intersect(game, a); if (a.Width < 20 || a.Height < 8) return all;
        using (Bitmap b = Frame.Shot(a))
        {
            Bitmap use = b;
            if (ink > 0)
            {
                Frame f = Frame.FromBitmap(b); use = new Bitmap(a.Width, a.Height, PixelFormat.Format32bppRgb);
                for (int i = 0; i < f.Px.Length; i++) { int p = f.Px[i], r = (p >> 16) & 255, g = (p >> 8) & 255, c = p & 255, m = ink == 1 ? Math.Min(r, Math.Min(g, c)) - 110 : Math.Max(r, Math.Max(g, c)) - 90, v = 255 - Math.Max(0, Math.Min(255, m * 255 / 120)); f.Px[i] = (v << 16) | (v << 8) | v; }
                BitmapData d = use.LockBits(new Rectangle(0, 0, a.Width, a.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); System.Runtime.InteropServices.Marshal.Copy(f.Px, 0, d.Scan0, f.Px.Length); use.UnlockBits(d);
            }
            foreach (KeyValuePair<string, RectangleF> w in RodName.Read(use, scale)) all.Add(new KeyValuePair<string, RectangleF>(w.Key, new RectangleF(w.Value.X + a.X, w.Value.Y + a.Y, w.Value.Width, w.Value.Height)));
            if (use != b) use.Dispose();
        }
        return all;
    }
    List<KeyValuePair<string, RectangleF>> See(Rectangle game, Rectangle a, int ink = 0, int scale = 0) { return Text(game, a, ink, scale > 0 ? scale : SetupEyes.Scale(a.Width)); }
    static void Scroll(int notches) { for (int i = 0; i < Math.Abs(notches); i++) { Native.mouse_event(0x800, 0, 0, unchecked((uint)(notches > 0 ? 120 : -120)), UIntPtr.Zero); Thread.Sleep(25); } }

    int GetReady()
    {
        Status = "Setting up the game"; Rectangle game; IntPtr h = Native.FindWindow(null, "Roblox"); if (h == IntPtr.Zero) { Status = "Stopped: open Fisch first, then click the button again."; return 1; }
        if (Native.IsIconic(h)) Native.ShowWindow(h, 9); Native.SetForegroundWindow(h); double until = Now + 20;
        while (!Focused(out game)) { if (!Running) { Status = "Stopped"; return 1; } if (Now > until) { Status = "Stopped: Roblox was not in front."; return 1; } if (until - Now < 18) Status = "Paused: click into Roblox to continue"; Thread.Sleep(50); }
        Status = "Setting up the game"; int end = 1; if (!Wait(500)) goto cut;
        if (!SetLock(game)) goto cut;
        string name, kind; int filled; if (!RodName.Look(Frame.Shot, game, out name, out kind, out filled)) { Status = "Stopped: " + RodName.Banned + " is in your hotbar. Take it out first."; return 1; }
        if (!SetPet(game)) goto cut; if (!SetKey(game)) goto cut; if (KeySaid.StartsWith("Shift")) end = 2;
        Status = "Stopped: the setup is done."; return end;
    cut:
        Status = !Running ? "Stopped" : why != "" ? "Stopped: " + why : "Stopped: Roblox was no longer in front."; return KeySaid.StartsWith("Shift") ? 2 : 1;
    }

    bool RobloxMenu(Rectangle game, bool open)
    {
        for (int i = 0; i < 4; i++) { bool now = SetupEyes.RobloxMenu(See(game, SetupEyes.Column(game))); Say("Roblox menu open: " + now); if (now == open) return true; if (i == 3) break; Key(0x1B); if (!Wait(1100)) return false; }
        return false;
    }
    // Each of these is false when the whole thing has to stop. What could not be done is only said.
    bool SetLock(Rectangle game)
    {
        why = ""; Status = "Setting up: Shift Lock"; if (!RobloxMenu(game, true)) { Rectangle r; LockSaid = "Could not open the menu"; return Running && Focused(out r); }
        RectangleF tab, value; Rectangle panel = SetupEyes.Panel(game); string was = ""; int state = -1, same = 0, pressed = 0; LockSaid = "Not found";
        if (SetupEyes.Word(See(game, SetupEyes.Column(game)), "Settings", out tab))
        {
            if (!Press(SetupEyes.Mid(tab)) || !Wait(800)) return false; if (!Aside(panel.X + panel.Width * 3 / 10, panel.Y + panel.Height / 2)) return false;
            for (int i = 0; i < 24 && same < 2; i++)
            {
                List<KeyValuePair<string, RectangleF>> w = See(game, panel); int now = SetupEyes.ShiftLock(w, out value); Say("Shift Lock: " + now + " at " + value);
                if (now == 0) { LockSaid = pressed > 0 ? "Turned off" : "Off already"; break; }
                if (now == 1) { Point arrow; if (pressed > 2 || !SetupEyes.Arrow(Frame.Shot, game, value, out arrow)) { LockSaid = "Could not turn it off"; break; } pressed++; if (!Press(arrow) || !Wait(500)) return false; if (!Aside(panel.X + panel.Width * 3 / 10, panel.Y + panel.Height / 2)) return false; continue; }
                string all = Join(w); same = all == was ? same + 1 : 0; was = all; Scroll(-3); if (!Wait(450)) return false;
            }
        }
        if (RobloxMenu(game, false)) return true; why = "could not close the Roblox menu."; return false;
    }

    // Puts a text into a menu's search box. An empty one clears it.
    bool Search(Point box, string text) { if (!Press(box) || !Wait(150) || !Paste(text == "" ? " " : text)) return false; if (text == "") { Key(0x08); Thread.Sleep(60); } Key(0x0D); return Wait(900); }

    bool Satchel(Rectangle game, bool open, out RectangleF title)
    {
        title = RectangleF.Empty; for (int i = 0; i < 4; i++) { bool now = SetupEyes.Satchel(See(game, SetupEyes.Middle(game)), out title); Say("Companions open: " + now); if (now == open) return true; if (i == 3) break; Key(0x43); if (!Wait(1100)) return false; }
        return false;
    }
    bool SetPet(Rectangle game)
    {
        why = ""; Status = "Setting up: companions"; RectangleF title; Rectangle a = SetupEyes.Middle(game), r; if (!Satchel(game, true, out title)) { PetSaid = "No Companion Satchel"; return Running && Focused(out r); }
        PetSaid = "Could not check"; const string query = "equipped:yes";
        for (int go = 0; go < 3; go++)
        {
            if (!Search(SetupEyes.SatchelSearch(title), query)) return false; if (!Aside((int)(title.X + 3 * title.Width), (int)(title.Bottom + 3 * title.Height))) return false;
            List<KeyValuePair<string, RectangleF>> w = See(game, a); string says = SetupEyes.SatchelSays(w, title); Say("search says " + says); if (RodName.Wrong(says, "equipped") > 4) continue;
            Point at; bool found = false, calm = false; string mover = ""; List<string> card = new List<string>();
            for (int look = 0; look < 4 && mover == "" && !calm; look++) { if (look > 0) { if (!Wait(150)) return false; w = See(game, a, look == 1 ? 2 : look == 2 ? 1 : 0); } if (SetupEyes.Unequip(Frame.Shot, w, title, out at)) { found = true; card = SetupEyes.Card(w, title, at); if (look > 0) { Rectangle near = new Rectangle((int)(at.X - 0.72 * title.Width), (int)(title.Bottom + title.Height), (int)(1.44 * title.Width), at.Y - (int)(title.Bottom + title.Height)); List<string> big = SetupEyes.Card(See(game, near, look == 3 ? 0 : look, 3 + look % 2), title, at); if (big.Count > 0) card = big; } mover = SetupEyes.Mover(card); calm = mover == "" && SetupEyes.Calm(card); Say("out: " + string.Join(" / ", card.ToArray()) + " -> " + mover); } }
            if (!found) { PetSaid = go > 0 && PetSaid.StartsWith("Put") ? PetSaid : "None is out"; break; }
            // A name that cannot be read: the game can tell too, when it is asked for each of them.
            if (mover == "" && !calm) { foreach (string m in SetupEyes.Movers) { if (!Search(SetupEyes.SatchelSearch(title), query + ", " + m)) return false; if (!Aside((int)(title.X + 3 * title.Width), (int)(title.Bottom + 3 * title.Height))) return false; w = See(game, a); if (RodName.Wrong(SetupEyes.SatchelSays(w, title), m) <= m.Length / 2 && SetupEyes.Unequip(Frame.Shot, w, title, out at)) { mover = m; break; } } Say("asked the game: " + mover); }
            if (mover == "") { if (!PetSaid.StartsWith("Put")) PetSaid = calm ? "Yours does not move you" : "Not one that moves you"; break; }
            w = See(game, a); if (!SetupEyes.Unequip(Frame.Shot, w, title, out at)) continue; if (!Press(at) || !Wait(900)) return false; PetSaid = "Put away " + mover; // looked at once more in the next round
            if (go == 2) PetSaid = "Could not put away " + mover;
        }
        if (!Search(SetupEyes.SatchelSearch(title), "")) return false; RectangleF t; if (Satchel(game, false, out t)) return true; why = "could not close the Companion Satchel."; return false;
    }

    bool GameMenu(Rectangle game, bool open, out RectangleF head)
    {
        head = RectangleF.Empty;
        for (int i = 0; i < 4; i++)
        {
            bool now = SetupEyes.Menu(See(game, SetupEyes.Middle(game)), out head); Say("menu open: " + now); if (now == open) return true; if (i == 3) break; Point x; RectangleF at;
            if (now && SetupEyes.Cross(Frame.Shot, game, head, out x)) { if (!Press(x)) return false; }
            else { bool seen = false; for (int look = 0; look < 3 && !seen; look++) { seen = SetupEyes.Word(See(game, SetupEyes.Top(game), look, 3), "Menu", out at); if (seen && !Press(SetupEyes.Mid(at))) return false; } }
            if (!Wait(1100) || !Aside(game.X + game.Width / 2, game.Y + game.Height - 12)) return false;
        }
        return false;
    }
    bool SetKey(Rectangle game)
    {
        why = ""; Status = "Setting up: the special action key"; RectangleF head, value; Rectangle a = SetupEyes.Middle(game), r; if (!GameMenu(game, true, out head)) { KeySaid = "Could not open the menu"; return Running && Focused(out r); }
        KeySaid = "Not found"; bool changed = false;
        for (int go = 0; go < 4; go++)
        {
            if (!changed && !Search(SetupEyes.MenuSearch(head), "special action")) return false; if (!Aside((int)(head.X + head.Width / 2), (int)(head.Y + head.Height / 2))) return false;
            List<KeyValuePair<string, RectangleF>> w = See(game, a); string now = SetupEyes.ActionKey(w, out value); Say("action key: " + now); if (now == "") { w = See(game, a, 1); now = SetupEyes.ActionKey(w, out value); } if (now == "") { changed = false; continue; }
            if (SetupEyes.Is(now.Split(' ')[0], "Shift")) { KeySaid = changed ? "Shift now" : "Shift already"; break; }
            KeySaid = "Could not change it"; if (!Press(SetupEyes.Mid(value)) || !Wait(500)) return false; Point shift; bool seen = false; for (int look = 0; look < 3 && !seen; look++) { seen = SetupEyes.ShiftChoice(See(game, a, look), value, out shift); if (seen && (!Press(shift) || !Wait(600))) return false; } changed = seen;
        }
        if (!Search(SetupEyes.MenuSearch(head), "")) return false; RectangleF t; if (GameMenu(game, false, out t)) return true; why = "could not close the menu."; return false;
    }
}
