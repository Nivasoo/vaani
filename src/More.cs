// Vaani - files, levels, reminders, memory, computer status and the small administrator helper.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Vaani
{
    public static class Helper
    {
        const string Task = "Vaani Helper";
        static string Exe { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Vaani", "VaaniHelper.exe"); } }
        public static bool Installed { get { return File.Exists(Exe); } }
        public static void Ask(string what, IntPtr window)
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vaani"); Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d, "helper.request"), what + " " + window.ToInt64());
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/run /tn \"" + Task + "\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(5000);
        }
        // Shows Windows' own permission question once.
        public static bool Install()
        {
            string bat = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ADMIN-HELPER.bat");
            try { using (var p = Process.Start(new ProcessStartInfo(bat) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) p.WaitForExit(30000); } catch (Exception) { }
            return Installed;
        }
    }

    public static class Log
    {
        static readonly object gate = new object();
        static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log.txt"); } }
        // Never records what was typed, copied or remembered.
        public static void Action(string tool, Dictionary<string, object> a, string result)
        {
            var s = new StringBuilder(); foreach (var k in a) s.Append(' ').Append(k.Key).Append('=').Append(k.Key == "text" || k.Key == "question" ? "[" + Convert.ToString(k.Value).Length + "]" : Convert.ToString(k.Value));
            string r = tool == "clipboard" || tool == "read_window" || tool == "memory" || tool == "think" ? "[" + result.Length + "]" : result; Line(tool + s + " -> " + r);
        }
        public static void Line(string t)
        {
            try { lock (gate) { var f = new FileInfo(FilePath); if (f.Exists && f.Length > 500000) f.Delete(); File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t.Replace('\n', ' ') + "\r\n", new UTF8Encoding(false)); } } catch (Exception) { }
        }
    }

    public static class Files
    {
        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static bool Mine(string p)
        {
            try { string f = Path.GetFullPath(p), h = Home.TrimEnd('\\') + "\\"; return f.StartsWith(h, StringComparison.OrdinalIgnoreCase) && !f.StartsWith(h + "AppData\\", StringComparison.OrdinalIgnoreCase) && f.IndexOf("\\.", StringComparison.Ordinal) < 0; } catch (Exception) { return false; }
        }
        static IEnumerable<string> Roots() { foreach (var k in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic }) yield return Environment.GetFolderPath(k); yield return Path.Combine(Home, "Downloads"); }
        public static List<string> Find(string name)
        {
            string[] w = Regex.Split(name.ToLowerInvariant().Trim(), @"[\s_\-]+"); var hit = new List<string>(); var t = Stopwatch.StartNew(); var q = new Queue<KeyValuePair<string, int>>();
            foreach (string r in Roots().Distinct()) q.Enqueue(new KeyValuePair<string, int>(r, 0));
            while (q.Count > 0 && t.ElapsedMilliseconds < 5000 && hit.Count < 60)
            {
                var d = q.Dequeue();
                try
                {
                    foreach (string e in Directory.EnumerateFileSystemEntries(d.Key))
                    {
                        string n = Path.GetFileName(e).ToLowerInvariant(); if (n.StartsWith(".") || n == "node_modules") continue;
                        if (w.All(x => n.Contains(x)) && !Rules.IsPrivate(n)) hit.Add(e);
                        if (d.Value < 5 && Directory.Exists(e) && (File.GetAttributes(e) & FileAttributes.ReparsePoint) == 0) q.Enqueue(new KeyValuePair<string, int>(e, d.Value + 1));
                    }
                }
                catch (Exception) { }
            }
            return hit.OrderByDescending(f => File.GetLastWriteTimeUtc(f)).Take(12).ToList();
        }
        static string Clean(string n) { foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, ' '); n = n.Trim(' ', '.'); return n.Length > 80 ? n.Substring(0, 80) : n; }
        static string Free(string p) { string d = Path.GetDirectoryName(p), n = Path.GetFileNameWithoutExtension(p), x = Path.GetExtension(p); for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(d, n + " " + i + x); return p; }
        public static string Do(string act, string name, string text, Func<string, bool> ask)
        {
            if (act == "find") { if (name == "") return "failed: no name"; var l = Find(name); return l.Count == 0 ? "not found in Desktop, Documents, Downloads, Pictures, Videos or Music" : string.Join("\n", l.ToArray()); }
            if (act == "new_folder") { string n = Clean(name); if (n == "") return "failed: no name"; string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), n); if (Directory.Exists(p)) return "already there: " + p; Directory.CreateDirectory(p); return "created: " + p; }
            if (act == "save_note") { string n = Clean(name == "" ? "Vaani note" : name), d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Vaani"); if (text == "") return "failed: no text"; Directory.CreateDirectory(d); string p = Free(Path.Combine(d, n + ".txt")); File.WriteAllText(p, text, new UTF8Encoding(true)); return "saved: " + p; }
            string path = name; if (!Path.IsPathRooted(path)) { var l = Find(name); if (l.Count == 0) return "not found"; if (l.Count > 1 && act == "recycle") return "unclear, give the full path: \n" + string.Join("\n", l.ToArray()); path = l[0]; }
            if (!Mine(path) || !(File.Exists(path) || Directory.Exists(path))) return "refused: only the person's own files that exist";
            if (Rules.IsPrivate(Path.GetFileName(path))) return "refused: this file looks private";
            if (act == "open") { if (Rules.IsProgramFile(path) && !ask("यह प्रोग्राम चलाऊँ?\n" + Path.GetFileName(path))) return "refused: the person said no"; Win w = Win.OpenAndShow(path, CancellationToken.None); return "opened: " + path + (w == null ? "; no window for it is visible yet, use list_windows" : "; it is in front now, window title: " + w.Title); }
            if (act == "recycle") { if (Roots().Any(r => string.Equals(r.TrimEnd('\\'), Path.GetFullPath(path).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return "refused: that is a main folder"; return N.Recycle(path) && !File.Exists(path) && !Directory.Exists(path) ? "moved to Recycle Bin: " + path : "failed: could not move it"; }
            return "failed: unknown action";
        }
    }

    public static class Level
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceList { }
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceList { int Skip(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); }
        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume { int a(); int b(); int c(); int d(); [PreserveSig] int Set(float v, IntPtr ctx); int e(); [PreserveSig] int Get(out float v); int f(); int g(); int h(); int i(); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr ctx); }
        static IVolume Open() { IDevice d; object o; var id = typeof(IVolume).GUID; ((IDeviceList)new DeviceList()).GetDefaultAudioEndpoint(0, 1, out d); d.Activate(ref id, 23, IntPtr.Zero, out o); return (IVolume)o; }
        public static int Volume { get { float v; Open().Get(out v); return (int)Math.Round(v * 100); } }
        public static int Brightness { get { try { using (var s = new System.Management.ManagementObjectSearcher("root\\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (System.Management.ManagementObject m in s.Get()) return Convert.ToInt32(m["CurrentBrightness"]); } catch (Exception) { } return 50; } }
        public static string Set(string kind, int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            if (kind == "volume") { var v = Open(); v.Set(percent / 100f, IntPtr.Zero); v.SetMute(percent == 0, IntPtr.Zero); return "volume is " + Volume + "%"; }
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("root\\wmi", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (System.Management.ManagementObject m in s.Get()) { m.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent }); return "brightness is " + percent + "%"; }
            }
            catch (Exception) { }
            return "failed: this screen does not allow brightness changes";
        }
    }

    public static class Pc
    {
        public static readonly Dictionary<string, string> Folders = new Dictionary<string, string> { { "downloads", "shell:Downloads" }, { "documents", "shell:Personal" }, { "pictures", "shell:My Pictures" }, { "desktop", "shell:Desktop" }, { "music", "shell:My Music" }, { "videos", "shell:My Video" }, { "this_pc", "shell:MyComputerFolder" } };
        [StructLayout(LayoutKind.Sequential)] class Mem { public int size = 64, load; public ulong total, free, a, b, c, d, e; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Mem m);
        public static int MemoryLoad { get { var m = new Mem(); GlobalMemoryStatusEx(m); return m.load; } }
        public static string Status()
        {
            var s = new StringBuilder(); var p = System.Windows.Forms.SystemInformation.PowerStatus; var m = new Mem(); GlobalMemoryStatusEx(m); var c = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            s.Append("battery ").Append((int)(p.BatteryLifePercent * 100)).Append("% ").Append(p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "charging" : "not charging");
            s.Append("; memory ").Append(m.load).Append("% of ").Append(m.total / 1073741824).Append(" GB used; disk ").Append(c.AvailableFreeSpace / 1073741824).Append(" GB free; volume ");
            try { s.Append(Level.Volume).Append('%'); } catch (Exception) { s.Append('?'); }
            s.Append("; time ").Append(DateTime.Now.ToString("HH:mm")).Append("; most memory: ");
            var use = new Dictionary<string, long>(); foreach (Process q in Process.GetProcesses()) using (q) try { long v; use.TryGetValue(q.ProcessName, out v); use[q.ProcessName] = v + q.WorkingSet64; } catch (Exception) { }
            s.Append(string.Join(", ", use.OrderByDescending(x => x.Value).Take(6).Select(x => x.Key + " " + x.Value / 1048576 + " MB").ToArray())); return s.ToString();
        }
        public static readonly Dictionary<string, string> Pages = new Dictionary<string, string> { {"home",""},{"network","network-status"},{"bluetooth","bluetooth"},{"display","display"},{"sound","sound"},{"battery","batterysaver"},{"storage","storagesense"},{"apps","appsfeatures"},{"update","windowsupdate"},{"privacy","privacy"},{"mouse","mousetouchpad"},{"language","regionlanguage"} };
        public static string YouTube(string query)
        {
            string search = "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(query);
            try
            {
                var q = (HttpWebRequest)WebRequest.Create(search); q.Timeout = 7000; q.UserAgent = "Mozilla/5.0"; q.Headers["Accept-Language"] = "en";
                using (var r = new StreamReader(q.GetResponse().GetResponseStream(), Encoding.UTF8)) { string id = FirstVideo(r.ReadToEnd()); if (id != "") return "https://www.youtube.com/watch?v=" + id; }
            }
            catch (Exception) { }
            return search;
        }
        public static string FirstVideo(string page) { Match m = Regex.Match(page, "\"videoRenderer\":\\{\"videoId\":\"([A-Za-z0-9_-]{11})\""); return m.Success ? m.Groups[1].Value : ""; }
    }

    // Facts and routines the owner asked to keep. Stored encrypted for this Windows account.
    public class Memory
    {
        readonly Func<string> load; readonly Action<string> save;
        public Memory(Func<string> load, Action<string> save) { this.load = load; this.save = save; }
        public List<string> All { get { return load().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList(); } }
        public string Text { get { return string.Join("\n", All.Select(x => "- " + x).ToArray()); } }
        public string Do(string act, string text)
        {
            var l = All; text = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            if (act == "list") return l.Count == 0 ? "nothing saved" : string.Join("\n", l.ToArray());
            if (text == "") return "failed: no text";
            if (act == "save")
            {
                if (Rules.IsSecret(text)) return "refused: passwords, codes and card numbers are never saved";
                if (text.Length > 400) return "failed: too long, make it shorter"; if (l.Contains(text)) return "already saved";
                if (l.Count >= 60) return "failed: memory is full, forget something first"; l.Add(text); save(string.Join("\n", l.ToArray())); return "saved";
            }
            string[] w = text.ToLowerInvariant().Split(' '); var hit = l.Where(x => w.All(y => x.ToLowerInvariant().Contains(y))).ToList();
            if (hit.Count == 0) return "not found"; if (hit.Count > 1) return "unclear, matches: " + string.Join(" | ", hit.ToArray());
            l.Remove(hit[0]); save(string.Join("\n", l.ToArray())); return "forgotten: " + hit[0];
        }
    }

    public class Reminders
    {
        readonly Func<string> load; readonly Action<string> save; readonly object gate = new object();
        public Reminders(Func<string> load, Action<string> save) { this.load = load; this.save = save; }
        List<KeyValuePair<DateTime, string>> All
        {
            get { var l = new List<KeyValuePair<DateTime, string>>(); foreach (string s in load().Split('\n')) { int i = s.IndexOf('|'); long t; if (i > 0 && long.TryParse(s.Substring(0, i), out t)) l.Add(new KeyValuePair<DateTime, string>(new DateTime(t, DateTimeKind.Utc), s.Substring(i + 1))); } return l; }
            set { save(string.Join("\n", value.Select(x => x.Key.Ticks + "|" + x.Value).ToArray())); }
        }
        public string Do(string act, double minutes, string text, DateTime now)
        {
            lock (gate)
            {
                var l = All; text = Regex.Replace(text ?? "", @"[\r\n|]+", " ").Trim();
                if (act == "list") return l.Count == 0 ? "no reminders" : string.Join("\n", l.OrderBy(x => x.Key).Select(x => x.Key.ToLocalTime().ToString("d MMM HH:mm") + ": " + x.Value).ToArray());
                if (act == "clear") { All = new List<KeyValuePair<DateTime, string>>(); return "cleared"; }
                if (text == "" || double.IsNaN(minutes) || minutes <= 0 || minutes > 60 * 24 * 60) return "failed: give the text and the minutes from now";
                DateTime at = now.AddMinutes(minutes); l.Add(new KeyValuePair<DateTime, string>(at, text)); All = l; return "will remind at " + at.ToLocalTime().ToString("d MMM HH:mm");
            }
        }
        public List<string> Due(DateTime now)
        {
            lock (gate) { var l = All; var due = l.Where(x => x.Key <= now).Select(x => x.Value).ToList(); if (due.Count > 0) All = l.Where(x => x.Key > now).ToList(); return due; }
        }
    }
}
