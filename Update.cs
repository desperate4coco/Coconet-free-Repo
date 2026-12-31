// Looks on GitHub and on the website for a newer version and installs it when the user says so.
// Both hold a small text file: name, version, size and SHA-256 of the zip, what is new, and a signature over all of that.
// Only the maker's private key can make that signature, so nobody who changes either place can hand out a different app.
// Nothing about the user or the PC is sent. The maker's own build has no updater.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class Release { public List<string> From = new List<string>(); /* the places that have it */ public Version Number; public int Size; public string Hash = "", News = ""; }

static class Updater
{
    public const string List = "update-free.txt", Zip = "Coconet-Free.zip";
    const int Most = 20 * 1024 * 1024; // nothing this app downloads is ever bigger
    public static Version Now { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
    public static string Say(Version v) { return v.ToString(v.Build > 0 ? 3 : 2); }
    static string Exe { get { return Application.ExecutablePath; } }

    public static byte[] Get(string address, int most, Action<int> got)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        HttpWebRequest q = (HttpWebRequest)WebRequest.Create(address); q.UserAgent = "Coconet"; q.Timeout = q.ReadWriteTimeout = 15000; q.MaximumAutomaticRedirections = 6;
        using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) using (Stream s = r.GetResponseStream()) using (MemoryStream m = new MemoryStream())
        {
            if (r.StatusCode != HttpStatusCode.OK || r.ResponseUri.Scheme != "https" && !r.ResponseUri.IsLoopback) throw new IOException("The server gave an unexpected answer.");
            byte[] part = new byte[16384]; int n;
            while ((n = s.Read(part, 0, part.Length)) > 0) { m.Write(part, 0, n); if (m.Length > most) throw new IOException("The file is bigger than it should be."); if (got != null) got((int)m.Length); }
            return m.ToArray();
        }
    }

    // Whether the maker's private key signed this text.
    public static bool Genuine(string text, string sign)
    {
        using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider()) { rsa.PersistKeyInCsp = false; rsa.FromXmlString(Shop.UpdateKey); return rsa.VerifyData(Encoding.UTF8.GetBytes(text), "SHA256", Convert.FromBase64String(sign)); }
    }

    // The release a signed list describes, or null when it is damaged, not signed by the maker, or meant for another version of the app.
    public static Release Read(string text)
    {
        try
        {
            string[] t = text.Replace("\r", "").TrimEnd('\n').Split('\n'); if (t.Length != 6 || t[0] != MainForm.Title) return null;
            if (!Genuine(string.Join("\n", t, 0, 5), t[5])) return null;
            Release r = new Release(); r.Number = new Version(t[1]); r.Size = int.Parse(t[2], CultureInfo.InvariantCulture); r.Hash = t[3]; r.News = t[4]; return r;
        }
        catch (Exception) { return null; }
    }

    // A newer version, or null. Being offline is no reason to bother anyone.
    public static Release Find() { return Newest(Shop.Updates, Now); }
    // The newest genuine release above this version. A place that does not answer, or has something the maker did not sign, does not count.
    public static Release Newest(string[] places, Version than)
    {
        Release best = null; foreach (string place in places)
        {
            Release r; try { r = Read(Encoding.UTF8.GetString(Get(place + List, 16384, null))); } catch (Exception) { continue; } if (r == null || r.Number <= than) continue;
            if (best == null || r.Number > best.Number) { r.From.Add(place); best = r; } else if (r.Number == best.Number && r.Hash.Equals(best.Hash, StringComparison.OrdinalIgnoreCase)) best.From.Add(place);
        }
        return best;
    }
    // Its zip, from the first place that gives the real one.
    public static byte[] Fetch(Release r, Action<int> percent)
    {
        for (int i = 0; ; i++) try
        {
            byte[] zip = Get(r.From[i] + Zip, Math.Min(Most, r.Size), delegate(int n) { percent((int)(100L * n / Math.Max(1, r.Size))); });
            using (SHA256 h = SHA256.Create()) if (zip.Length != r.Size || !BitConverter.ToString(h.ComputeHash(zip)).Replace("-", "").Equals(r.Hash, StringComparison.OrdinalIgnoreCase)) throw new IOException("The download was damaged or is not the real one."); return zip;
        }
        catch (Exception) { if (i + 1 >= r.From.Count) throw; }
    }

    // Downloads and checks the new version, then puts it in this one's place. Windows lets a running app be renamed, not overwritten.
    public static void Install(Release r, Action<int> percent)
    {
        byte[] zip = Fetch(r, percent);
        string fresh = Exe + ".new", old = Exe + ".old"; Clean();
        using (ZipArchive z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
        {
            ZipArchiveEntry e = z.GetEntry(MainForm.Title + ".exe"); if (e == null || e.Length > Most) throw new IOException("The download has no app in it.");
            using (Stream from = e.Open()) using (FileStream to = File.Create(fresh)) from.CopyTo(to);
        }
        try { File.Move(Exe, old); } catch (Exception) { try { File.Delete(fresh); } catch (Exception) { } throw; }
        try { File.Move(fresh, Exe); Process.Start(new ProcessStartInfo(Exe, "--updated") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) }); }
        catch (Exception) { try { if (File.Exists(Exe)) File.Delete(Exe); File.Move(old, Exe); if (File.Exists(fresh)) File.Delete(fresh); } catch (Exception) { } throw; }
    }

    // Removes what an update left behind.
    public static void Clean() { foreach (string f in new string[] { Exe + ".old", Exe + ".new" }) for (int i = 0; i < 10 && File.Exists(f); i++) try { File.Delete(f); } catch (Exception) { Thread.Sleep(100); } }
}

// The popup that offers the new version.
class UpdateForm : Form
{
    readonly FlatButton go = new FlatButton(), later = new FlatButton(); readonly Label said = new Label(); readonly Release release; bool busy, failed; const int Wide = 400;
    public UpdateForm(Release r)
    {
        release = r; Text = MainForm.Title; Icon = Art.AppIcon(); BackColor = Art.Back; ForeColor = Art.Bright; Font = Art.Text(14, false); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(Wide, 204);
        Buddy fish = new Buddy(); fish.BackColor = Art.Back; fish.Mood = Mood.Happy; fish.SetBounds(20, 18, 32, 32); Controls.Add(fish);
        Label title = new Label(); title.Text = "Update available"; title.Font = Art.Text(23, true); title.TextAlign = ContentAlignment.MiddleLeft; title.SetBounds(58, 16, Wide - 78, 36); Controls.Add(title);
        said.Text = "Version " + Updater.Say(r.Number) + " is ready. You have " + Updater.Say(Updater.Now) + "." + (r.News == "" ? "" : "\nNew: " + r.News); said.ForeColor = Art.Muted; said.UseMnemonic = false; said.AccessibleRole = AccessibleRole.Alert; said.SetBounds(20, 64, Wide - 40, 74); Controls.Add(said);
        go.Text = "Update now"; go.Fill = Art.Coral; go.Ink = Art.Ink; go.SetBounds(20, 146, Wide - 40 - 130, 38); later.Text = "Later"; later.SetBounds(Wide - 20 - 120, 146, 120, 38); Controls.Add(go); Controls.Add(later);
        go.Click += delegate { if (failed) { Web.Open(Shop.Downloads); DialogResult = DialogResult.Cancel; } else Begin(); }; later.Click += delegate { DialogResult = DialogResult.Cancel; }; AcceptButton = go; CancelButton = later;
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.PaintTitle(Handle, Art.Back, Art.Bright); }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; base.OnFormClosing(e); } // the files are being swapped

    void On(MethodInvoker what) { try { BeginInvoke(what); } catch (InvalidOperationException) { } }
    void Begin()
    {
        if (busy) return; busy = true; go.Enabled = later.Enabled = false; go.Text = "Downloading..."; int had = -1;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string wrong = "";
            try { Updater.Install(release, delegate(int p) { if (p == had) return; had = p; On(delegate { if (busy) go.Text = "Downloading... " + Math.Min(100, p) + "%"; }); }); }
            catch (UnauthorizedAccessException) { wrong = "Windows does not allow changes in this folder."; }
            catch (WebException) { wrong = "The download could not be reached."; }
            catch (Exception e) { wrong = e.Message; }
            On(delegate
            {
                busy = false; if (wrong == "") { DialogResult = DialogResult.OK; return; }
                failed = true; said.Text = "The update did not work, so nothing changed. " + wrong + "\nYou can also download it by hand."; go.Text = "Open downloads"; go.Enabled = later.Enabled = true;
            });
        });
    }
}
