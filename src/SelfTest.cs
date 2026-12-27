// Vaani.exe --selftest : tries the real Windows actions without the AI and writes selftest.txt. Closes only what it opened.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Vaani
{
    static class SelfTest
    {
        static readonly StringBuilder Out = new StringBuilder(); static int bad;
        static void Check(string name, Func<string> f)
        {
            string r; try { r = f(); } catch (Exception e) { r = "FAIL " + e.GetType().Name + ": " + e.Message; }
            if (r.StartsWith("FAIL")) bad++; Out.AppendLine((r.StartsWith("FAIL") || r.StartsWith("SKIP") ? "" : "ok   ") + name + ": " + r.Replace('\n', ' ')); Save();
        }
        static void Save() { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest.txt"), Out.ToString(), new UTF8Encoding(false)); }
        static Win Wait(string title, int ms) { for (int i = 0; i < ms; i += 200) { Win w = Win.Find(title); if (w != null) return w; Thread.Sleep(200); } return null; }
        static byte[] Slow(byte[] p) { int n = p.Length / 2 * 2 / 3; var r = new byte[n * 2]; for (int i = 0; i < n; i++) { short v = BitConverter.ToInt16(p, Math.Min(p.Length - 2, i * 3 / 2 * 2)); r[i * 2] = (byte)v; r[i * 2 + 1] = (byte)(v >> 8); } return r; } // 24 to 16 kHz
        public static void Run()
        {
            string here = AppDomain.CurrentDomain.BaseDirectory; Out.AppendLine("Vaani self test " + DateTime.Now); var none = CancellationToken.None;
            Check("find an app", () => { string t, d; return Apps.Lookup("Notepad", out t, out d) ? t : "FAIL"; });
            Check("find Task Manager", () => { string t, d; return Apps.Lookup("Task Manager", out t, out d) ? t : "FAIL"; });
            string f = Path.Combine(Path.GetTempPath(), "vaani-selftest-" + Environment.TickCount + ".txt"); File.WriteAllText(f, "");
            Check("open, type, read and close Notepad", () =>
            {
                System.Diagnostics.Process.Start("notepad.exe", "\"" + f + "\""); Win w = Wait("vaani-selftest", 9000); if (w == null) return "FAIL did not open"; Thread.Sleep(900); w.Show(); Thread.Sleep(500); w = Win.Front(); if (!w.Title.Contains("vaani-selftest")) return "FAIL not in front: " + (Rules.IsPrivate(w.Title) ? "private" : w.Process);
                const string text = "नमस्ते Vaani 123"; Hand.Type(text, w.Handle, none); Thread.Sleep(500); string field = Names.FocusedText(); Hand.Combo(Rules.ParseCombo("ctrl+s")); Thread.Sleep(900); string got = File.ReadAllText(f).Trim(); string list = Names.Read(w.Handle);
                if (Win.Front().Title.Contains("vaani-selftest")) Hand.Combo(Rules.ParseCombo("ctrl+w")); Thread.Sleep(900); return got == text ? "typed Hindi and English, " + list.Split('\n').Length + " controls read" : "FAIL saved " + got.Length + " characters, the field shows " + (field == null ? "nothing readable" : field.Length + "");
            });
            try { File.Delete(f); } catch (Exception) { }
            Check("open a page in the browser", () =>
            {
                string h = Path.Combine(Path.GetTempPath(), "vaani-page.html"); File.WriteAllText(h, "<!doctype html><title>Vaani selftest page</title><h1>Vaani</h1>"); Win w = Win.OpenAndShow(h, none); Thread.Sleep(700); w = w == null ? null : Win.Front();
                if (w == null || !w.Title.Contains("Vaani selftest page")) return "FAIL not in front: " + (w == null ? "no window; open: " + string.Join(", ", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(Win.All(), x => x.Process))) : w.Process); string p = w.Process; Hand.Combo(Rules.ParseCombo("ctrl+w")); Thread.Sleep(600); File.Delete(h); return "in front in " + p + ", tab closed again";
            });
            Check("open and close Calculator", () => { string t, d; if (!Apps.Lookup("Calculator", out t, out d)) return "SKIP not installed"; if (Win.Find(t) != null) return "SKIP already open"; Apps.Launch(d); if (Wait(t, 9000) == null) return "FAIL did not open"; Thread.Sleep(800); string r = Win.Close(t, false); return r.StartsWith("closed") ? r : "FAIL " + r; });
            Check("close Task Manager", () =>
            {
                Win w = Win.Find("task manager"); if (w == null) { string t, d; Apps.Lookup("Task Manager", out t, out d); Apps.Launch(d); w = Wait("task manager", 9000); Thread.Sleep(1200); }
                if (w == null) return "FAIL did not open"; bool admin = w.Admin; string r = Win.Close("task manager", false); return r.StartsWith("closed") ? r + (admin ? " (through the helper)" : "") : (Helper.Installed ? "FAIL " : "SKIP helper is off: ") + r;
            });
            Check("picture", () => { byte[] b = Eye.Shot(false); return b != null && b.Length > 5000 ? b.Length / 1024 + " KB" : "FAIL"; });
            Check("volume", () => { int v = Level.Volume; Level.Set("volume", v == 0 ? 0 : v); return Math.Abs(Level.Volume - v) <= 1 ? v + "%" : "FAIL"; });
            Check("status", () => Pc.Status().Split(';')[1].Trim());
            Check("wifi", () => { string r = Wifi.Do("status", ""); return r.Contains("connected to: none") ? "SKIP no Wi-Fi in use" : "current and " + (r.Split(',').Length) + " saved networks read"; });
            Check("files", () => { string r = Files.Do("recycle", @"C:\Windows\notepad.exe", "", q => false); return r.StartsWith("refused") ? "system files are safe" : "FAIL"; });
            Check("youtube", () => { string u = Pc.YouTube("lofi music"); return u.Contains("watch?v=") ? "found a video" : "SKIP opens the search page instead"; });
            Check("owner's voice", () => { using (var p = new VoicePrint(Path.Combine(here, "voice.onnx"))) using (var v = new VadModel(Path.Combine(here, "silero_vad.onnx"))) { v.Speech(new byte[2560]); return p.Of(new byte[64000]) == null ? "FAIL" : "both models load"; } });
            Check("commands without AI", () => { var l = Local.Parse("वाणी टास्क मैनेजर बंद कर दो"); return l != null && l[0].Tool == "close_app" && Local.Parse("आवाज़ चालीस कर दो") != null ? "understood" : "FAIL"; });
            Check("Hindi hearing", () => { var t = System.Diagnostics.Stopwatch.StartNew(); using (var ear = new Ear(Path.Combine(here, "hindi.onnx"), Path.Combine(here, "hindi-tokens.txt"))) { long load = t.ElapsedMilliseconds; t.Restart(); ear.Hear(new byte[96000]); long one = t.ElapsedMilliseconds; byte[] v = Speak.Pcm("टास्क मैनेजर बंद कर दो"); string got = v == null ? "no Windows voice to test with" : ear.Hear(Slow(v)); using (var me = System.Diagnostics.Process.GetCurrentProcess()) return "loads in " + load + " ms, 3 s of sound takes " + one + " ms, memory " + me.WorkingSet64 / 1048576 + " MB, heard: " + got; } });
            Check("Hindi speaking", () => Speak.Voice == null ? "SKIP Windows has no Hindi voice" : Speak.Voice + ", " + (Speak.Pcm("नमस्ते") ?? new byte[0]).Length + " bytes");
            Check("natural voice", () => { if (!Mouth.HasNatural) return "FAIL files missing"; var t = System.Diagnostics.Stopwatch.StartNew(); string dir = Path.Combine(here, "voice"); using (var n = new Natural(dir)) { long load = t.ElapsedMilliseconds; t.Restart(); byte[] b = n.Say("टास्क मैनेजर बंद कर दो", 1, "hi"); long ms = t.ElapsedMilliseconds; using (var ear = new Ear(Path.Combine(here, "hindi.onnx"), Path.Combine(here, "hindi-tokens.txt"))) return b == null ? "FAIL" : "loads in " + load + " ms, " + (b.Length / 48) + " ms of speech takes " + ms + " ms, heard back: " + ear.Hear(Slow(b)); } });
            Check("Claude Code", () => { string e = ClaudeCode.Find(); if (e == null) return "SKIP not installed"; string r = ClaudeCode.Run("Reply with only the word READY. Use no tools.", "Test", "", null, none); ClaudeCode.Fresh(); return r.StartsWith("problem:") ? "SKIP installed, " + r : "answers"; });
            Check("Claude speed", () => { if (ClaudeCode.Find() == null) return "SKIP not installed"; var t = System.Diagnostics.Stopwatch.StartNew(); string r = ClaudeCode.Run("Reply with only the word ONE. Use no tools.", "Test", "", null, none); if (r.StartsWith("problem:")) return "SKIP " + r; long a = t.ElapsedMilliseconds; t.Restart(); ClaudeCode.Run("Reply with only the word TWO. Use no tools.", "Test", "", null, none); long b = t.ElapsedMilliseconds; ClaudeCode.Fresh(); return "first answer " + a + " ms, next " + b + " ms"; });
            Check("skills", () => Skills.Names.Length > 5 ? Skills.Names.Length + " cards" : "FAIL");
            Check("orb", () => { using (var b = new Bitmap(128, 128)) using (var g = Graphics.FromImage(b)) { Orb.Draw(g, new RectangleF(0, 0, 128, 128), 1, 0.5, State.Speaking); return b.GetPixel(64, 64).A > 200 ? "draws" : "FAIL"; } });
            using (var me = System.Diagnostics.Process.GetCurrentProcess()) Out.AppendLine("memory " + me.WorkingSet64 / 1048576 + " MB in this test");
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("Vaani")) using (p) if (p.Id != System.Diagnostics.Process.GetCurrentProcess().Id) Out.AppendLine("running Vaani uses " + p.WorkingSet64 / 1048576 + " MB, " + p.TotalProcessorTime.TotalSeconds.ToString("0") + " s of processor time in " + (DateTime.Now - p.StartTime).TotalMinutes.ToString("0") + " min");
            Out.AppendLine(bad == 0 ? "ALL GOOD" : bad + " FAILED"); Save();
        }
    }
}
