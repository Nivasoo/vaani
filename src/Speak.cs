// Vaani - speaks with a Hindi voice that is already part of Windows. No internet, no key.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Vaani
{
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
