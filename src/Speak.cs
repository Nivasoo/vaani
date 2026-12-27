// Vaani - speaks with a Hindi voice that is already part of Windows. No internet, no key.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace Vaani
{
    // A natural woman's voice that runs on this laptop: Supertonic 3 by Supertone, through sherpa-onnx.
    public class Natural : IDisposable
    {
        const string D = "sherpa-onnx-c-api";
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxCreateOfflineTts(IntPtr c);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyOfflineTts(IntPtr t);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxOfflineTtsGenerateWithConfig(IntPtr t, byte[] text, IntPtr g, IntPtr callback, IntPtr arg);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyOfflineTtsGeneratedAudio(IntPtr a);
        public static readonly string[] Files = { "duration_predictor.int8.onnx", "text_encoder.int8.onnx", "vector_estimator.int8.onnx", "vocoder.int8.onnx", "tts.json", "unicode_indexer.bin", "voice.bin" };
        public static bool Ready(string dir) { return Files.All(f => File.Exists(Path.Combine(dir, f))); }
        IntPtr t; readonly object gate = new object();
        static byte[] Utf(string s) { return System.Text.Encoding.UTF8.GetBytes(s + "\0"); }
        public Natural(string dir)
        {
            // Places of the fields in SherpaOnnxOfflineTtsConfig of sherpa-onnx 2.0.4 (64-bit). The rest stays zero.
            var mem = new List<IntPtr>(); IntPtr c = Marshal.AllocHGlobal(456);
            try
            {
                for (int i = 0; i < 456; i++) Marshal.WriteByte(c, i, 0); Action<int, string> set = (at, s) => { IntPtr p = Marshal.StringToHGlobalAnsi(s); mem.Add(p); Marshal.WriteIntPtr(c, at, p); };
                Marshal.WriteInt32(c, 56, Math.Max(2, Math.Min(4, Environment.ProcessorCount / 2))); set(64, "cpu"); for (int i = 0; i < Files.Length; i++) set(368 + i * 8, Path.Combine(dir, Files[i])); Marshal.WriteInt32(c, 432, 1);
                t = SherpaOnnxCreateOfflineTts(c);
            }
            finally { foreach (IntPtr p in mem) Marshal.FreeHGlobal(p); Marshal.FreeHGlobal(c); }
            if (t == IntPtr.Zero) throw new InvalidOperationException("the voice did not load");
        }
        public byte[] Say(string text, int voice, string lang)
        {
            lock (gate)
            {
                text = text.Trim(); if (text != "" && "।.!?".IndexOf(text[text.Length - 1]) < 0) text += lang == "hi" ? "।" : "."; // without an end mark the last word gets cut
                if (t == IntPtr.Zero) return null; IntPtr g = Marshal.AllocHGlobal(104), x = Marshal.StringToHGlobalAnsi("{\"lang\":\"" + lang + "\"}"), a = IntPtr.Zero;
                try
                {
                    for (int i = 0; i < 104; i++) Marshal.WriteByte(g, i, 0); Marshal.Copy(new[] { 0.2f, 1.08f }, 0, g, 2); Marshal.WriteInt32(g, 8, voice); Marshal.WriteInt32(g, 40, 5); Marshal.WriteIntPtr(g, 48, x);
                    a = SherpaOnnxOfflineTtsGenerateWithConfig(t, Utf(text), g, IntPtr.Zero, IntPtr.Zero); if (a == IntPtr.Zero) return null;
                    IntPtr p = Marshal.ReadIntPtr(a, 0); int n = Marshal.ReadInt32(a, 8), rate = Marshal.ReadInt32(a, 12); if (p == IntPtr.Zero || n < 1) return null; var f = new float[n]; Marshal.Copy(p, f, 0, n);
                    int want = (int)((long)n * 24000 / rate); var r = new byte[want * 2]; double step = (double)rate / 24000;
                    for (int i = 0; i < want; i++) { int from = (int)(i * step), to = Math.Min(n, Math.Max(from + 1, (int)((i + 1) * step))); double v = 0; for (int k = from; k < to; k++) v += f[k]; short o = (short)(Math.Max(-1, Math.Min(1, v / (to - from))) * 32000); r[i * 2] = (byte)o; r[i * 2 + 1] = (byte)(o >> 8); }
                    return r;
                }
                finally { if (a != IntPtr.Zero) SherpaOnnxDestroyOfflineTtsGeneratedAudio(a); Marshal.FreeHGlobal(g); Marshal.FreeHGlobal(x); }
            }
        }
        public void Dispose() { lock (gate) { if (t != IntPtr.Zero) SherpaOnnxDestroyOfflineTts(t); t = IntPtr.Zero; } }
    }

    // Speaks one sentence at a time. Sentences said before are kept as sound, so everyday answers start at once and need no model in memory.
    public static class Mouth
    {
        static Natural voice; static int usedAt; static readonly object gate = new object();
        static string Dir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "voice"); } }
        static string Kept { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vaani", "said"); } }
        public static bool HasNatural { get { return Natural.Ready(Dir); } }
        public static string[] Sentences(string text)
        {
            var l = new List<string>(); foreach (string p in System.Text.RegularExpressions.Regex.Split((text ?? "").Trim(), "(?<=[।.!?\n])\\s+")) if (p.Trim() != "") l.Add(p.Trim());
            for (int i = 0; i + 1 < l.Count; i++) if (l[i].Length < 12) { l[i + 1] = l[i] + " " + l[i + 1]; l.RemoveAt(i--); } return l.ToArray();
        }
        static string Lang(string s) { foreach (char c in s) if (c >= '\u0900' && c <= '\u097F') return "hi"; return "en"; }
        // Loads the voice while something else is still being worked out.
        public static void Warm() { lock (gate) { try { if (voice == null && HasNatural) voice = new Natural(Dir); usedAt = Environment.TickCount; } catch (Exception e) { Log.Line("voice: " + e.Message); } } }
        public static void Rest(bool now) { lock (gate) if (voice != null && (now || unchecked(Environment.TickCount - usedAt) > 90000)) { voice.Dispose(); voice = null; } }
        // who: 0 to 4 for the natural voices, anything else for the voice of Windows.
        public static byte[] Pcm(string sentence, int who)
        {
            if (who < 0 || who > 4 || !HasNatural) return Speak.Pcm(sentence);
            string name; using (var h = System.Security.Cryptography.SHA1.Create()) name = BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(who + "|" + sentence))).Replace("-", "") + ".pcm"; string f = Path.Combine(Kept, name);
            try { if (File.Exists(f)) { File.SetLastWriteTimeUtc(f, DateTime.UtcNow); return File.ReadAllBytes(f); } } catch (IOException) { }
            byte[] p = null; lock (gate) { Warm(); if (voice != null) p = voice.Say(sentence, who, Lang(sentence)); usedAt = Environment.TickCount; }
            if (p == null) return Speak.Pcm(sentence);
            // Only short everyday sentences are kept, never long answers.
            if (sentence.Length <= 60) try { Directory.CreateDirectory(Kept); File.WriteAllBytes(f, p); var all = new DirectoryInfo(Kept).GetFiles(); if (all.Length > 200) foreach (var old in all.OrderBy(x => x.LastWriteTimeUtc).Take(50)) old.Delete(); } catch (IOException) { }
            return p;
        }
        // The answers she gives most, made ready once in the background.
        public static readonly string[] Everyday = { "ठीक है, कर रही हूँ", "ठीक है, देखती हूँ", "खोल दिया", "बंद कर दिया", "हो गया", "लिख दिया", "चला रही हूँ", "यह रहा", "स्क्रीनशॉट ले लिया", "आवाज़ कम कर दी", "आवाज़ बढ़ा दी", "यह नहीं हो पाया", "वह खुला नहीं है", "जी प्रशिक बॉस" };
        public static void Prepare(int who) { if (!HasNatural) return; foreach (string s in Everyday) Pcm(s, who); }
    }

    public static class Speak
    {
        const string Rt = ", ContentType=WindowsRuntime";
        public static string Lang = "hi"; static object synth; static string voiceName; static readonly object gate = new object();
        static object Get(object o, string p) { return o.GetType().GetProperty(p).GetValue(o, null); }

        // The name of the Hindi voice in use, a woman's voice if there is one; null if Windows has none.
        public static string Voice
        {
            get
            {
                lock (gate)
                {
                    if (voiceName != null) return voiceName == "" ? null : voiceName; voiceName = "";
                    try
                    {
                        Type t = Type.GetType("Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media" + Rt, true); object best = null;
                        foreach (object v in (IEnumerable)t.GetProperty("AllVoices").GetValue(null, null))
                            if (Convert.ToString(Get(v, "Language")).StartsWith(Lang, StringComparison.OrdinalIgnoreCase) && (best == null || Convert.ToString(Get(v, "Gender")) == "Female")) best = v;
                        if (best == null) return null;
                        synth = Activator.CreateInstance(t); t.GetProperty("Voice").SetValue(synth, best, null); voiceName = Convert.ToString(Get(best, "DisplayName"));
                    }
                    catch (Exception e) { Log.Line("windows voice: " + e.Message); }
                    return voiceName == "" ? null : voiceName;
                }
            }
        }
        public static void Forget() { lock (gate) if (voiceName == "") voiceName = null; } // look again, a voice may have been added

        // Sound for the speaker: 24 kHz, 16 bit, one channel. Null when there is no Hindi voice.
        public static byte[] Pcm(string text)
        {
            if (string.IsNullOrEmpty(text) || Voice == null) return null;
            lock (gate)
            {
                object op = synth.GetType().GetMethod("SynthesizeTextToStreamAsync").Invoke(synth, new object[] { text.Length > 700 ? text.Substring(0, 700) : text });
                Assembly bridge = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                Type st = Type.GetType("Windows.Media.SpeechSynthesis.SpeechSynthesisStream, Windows.Media" + Rt, true);
                MethodInfo wait = bridge.GetType("System.WindowsRuntimeSystemExtensions").GetMethods().First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
                var task = (System.Threading.Tasks.Task)wait.MakeGenericMethod(st).Invoke(null, new[] { op }); if (!task.Wait(15000)) return null;
                object made = task.GetType().GetProperty("Result").GetValue(task, null);
                MethodInfo read = bridge.GetType("System.IO.WindowsRuntimeStreamExtensions").GetMethods().First(m => m.Name == "AsStreamForRead" && m.GetParameters().Length == 1);
                using (var s = (Stream)read.Invoke(null, new[] { made })) using (var b = new MemoryStream()) { s.CopyTo(b); return FromWav(b.ToArray()); }
            }
        }
        public static byte[] FromWav(byte[] w)
        {
            if (w.Length < 44 || w[0] != 'R') return null; int rate = 0, ch = 1, at = 12;
            while (at + 8 <= w.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(w, at, 4); int n = BitConverter.ToInt32(w, at + 4); at += 8; if (n < 0 || at + n > w.Length) n = w.Length - at;
                if (id == "fmt ") { ch = BitConverter.ToInt16(w, at + 2); rate = BitConverter.ToInt32(w, at + 4); if (BitConverter.ToInt16(w, at + 14) != 16) return null; }
                if (id == "data")
                {
                    if (rate < 8000 || ch < 1) return null; int have = n / 2 / ch, want = (int)((long)have * 24000 / rate); var r = new byte[want * 2];
                    for (int i = 0; i < want; i++)
                    {
                        double p = (double)i * rate / 24000; int a = (int)p; double f = p - a; int b = Math.Min(a + 1, have - 1);
                        double v = BitConverter.ToInt16(w, at + a * 2 * ch) * (1 - f) + BitConverter.ToInt16(w, at + b * 2 * ch) * f; short o = (short)v; r[i * 2] = (byte)o; r[i * 2 + 1] = (byte)(o >> 8);
                    }
                    return r;
                }
                at += n + (n & 1);
            }
            return null;
        }
    }
}
