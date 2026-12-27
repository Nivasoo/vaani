// Vaani - lets only the owner's voice through. Runs fully on this computer.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Vaani
{
    public class VoicePrint : IDisposable
    {
        const string D = "sherpa-onnx-c-api";
        [StructLayout(LayoutKind.Sequential)] struct Config { public IntPtr model; public int threads, debug; public IntPtr provider; }
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxCreateSpeakerEmbeddingExtractor(ref Config c);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroySpeakerEmbeddingExtractor(IntPtr p);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int SherpaOnnxSpeakerEmbeddingExtractorDim(IntPtr p);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxSpeakerEmbeddingExtractorCreateStream(IntPtr p);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int SherpaOnnxSpeakerEmbeddingExtractorIsReady(IntPtr p, IntPtr s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxSpeakerEmbeddingExtractorComputeEmbedding(IntPtr p, IntPtr s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxSpeakerEmbeddingExtractorDestroyEmbedding(IntPtr v);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxOnlineStreamAcceptWaveform(IntPtr s, int rate, float[] samples, int n);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxOnlineStreamInputFinished(IntPtr s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyOnlineStream(IntPtr s);

        IntPtr p; readonly int dim; readonly object gate = new object();

        public VoicePrint(string modelFile)
        {
            if (!File.Exists(modelFile)) throw new FileNotFoundException("voice model missing", modelFile);
            IntPtr m = Marshal.StringToHGlobalAnsi(modelFile), c = Marshal.StringToHGlobalAnsi("cpu");
            try { var cfg = new Config { model = m, threads = 2, debug = 0, provider = c }; p = SherpaOnnxCreateSpeakerEmbeddingExtractor(ref cfg); }
            finally { Marshal.FreeHGlobal(m); Marshal.FreeHGlobal(c); }
            if (p == IntPtr.Zero) throw new InvalidOperationException("voice model did not load");
            dim = SherpaOnnxSpeakerEmbeddingExtractorDim(p);
        }
        // Unit-length voice print, or null if there is too little sound.
        public float[] Of(byte[] pcm16k)
        {
            lock (gate)
            {
                if (p == IntPtr.Zero || pcm16k.Length < 8000) return null;
                var f = new float[pcm16k.Length / 2];
                for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(pcm16k, i * 2) / 32768f;
                IntPtr s = SherpaOnnxSpeakerEmbeddingExtractorCreateStream(p);
                try
                {
                    SherpaOnnxOnlineStreamAcceptWaveform(s, 16000, f, f.Length); SherpaOnnxOnlineStreamInputFinished(s);
                    if (SherpaOnnxSpeakerEmbeddingExtractorIsReady(p, s) == 0) return null;
                    IntPtr v = SherpaOnnxSpeakerEmbeddingExtractorComputeEmbedding(p, s);
                    if (v == IntPtr.Zero) return null;
                    var r = new float[dim]; Marshal.Copy(v, r, 0, dim); SherpaOnnxSpeakerEmbeddingExtractorDestroyEmbedding(v);
                    return Unit(r);
                }
                finally { SherpaOnnxDestroyOnlineStream(s); }
            }
        }
        public static float[] Unit(float[] v)
        {
            double n = 0; foreach (float x in v) n += x * x; n = Math.Sqrt(n);
            if (n < 1e-9) return null;
            var r = new float[v.Length]; for (int i = 0; i < v.Length; i++) r[i] = (float)(v[i] / n); return r;
        }
        public static double Match(float[] a, float[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return -1;
            double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return s;
        }
        // Best match against everything the owner has taught: the first lesson and later corrections.
        public static double Best(List<float[]> many, float[] b) { double m = -1; for (int i = 0; i < many.Count; i++) m = Math.Max(m, Match(many[i], b) - (i == 0 ? 0 : 0.04)); return m; }
        public static float[] Average(IEnumerable<float[]> many)
        {
            float[] sum = null;
            foreach (float[] v in many) { if (v == null) continue; if (sum == null) sum = new float[v.Length]; for (int i = 0; i < v.Length; i++) sum[i] += v[i]; }
            return sum == null ? null : Unit(sum);
        }
        public void Dispose() { lock (gate) { if (p != IntPtr.Zero) SherpaOnnxDestroySpeakerEmbeddingExtractor(p); p = IntPtr.Zero; } }
    }

    // Tells speech from fans, typing and traffic (Silero VAD).
    public class VadModel : IDisposable
    {
        const string D = "sherpa-onnx-c-api";
        [StructLayout(LayoutKind.Sequential)] struct Part { public IntPtr model; public float threshold, silence, speech; public int window; public float longest; }
        [StructLayout(LayoutKind.Sequential)] struct Config { public Part silero; public int rate, threads; public IntPtr provider; public int debug; public Part ten; }
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxCreateVoiceActivityDetector(ref Config c, float seconds);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyVoiceActivityDetector(IntPtr p);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxVoiceActivityDetectorAcceptWaveform(IntPtr p, float[] s, int n);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int SherpaOnnxVoiceActivityDetectorDetected(IntPtr p);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxVoiceActivityDetectorClear(IntPtr p);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxVoiceActivityDetectorReset(IntPtr p);
        IntPtr p; readonly object gate = new object();
        public VadModel(string file)
        {
            if (!File.Exists(file)) throw new FileNotFoundException("speech model missing", file);
            IntPtr m = Marshal.StringToHGlobalAnsi(file), c = Marshal.StringToHGlobalAnsi("cpu");
            try { var cfg = new Config { silero = new Part { model = m, threshold = 0.5f, silence = 0.25f, speech = 0.1f, window = 512, longest = 30f }, rate = 16000, threads = 1, provider = c }; p = SherpaOnnxCreateVoiceActivityDetector(ref cfg, 10f); }
            finally { Marshal.FreeHGlobal(m); Marshal.FreeHGlobal(c); }
            if (p == IntPtr.Zero) throw new InvalidOperationException("speech model did not load");
        }
        public bool Speech(byte[] pcm)
        {
            lock (gate)
            {
                if (p == IntPtr.Zero) return false; var f = new float[pcm.Length / 2]; for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(pcm, i * 2) / 32768f;
                SherpaOnnxVoiceActivityDetectorAcceptWaveform(p, f, f.Length); bool yes = SherpaOnnxVoiceActivityDetectorDetected(p) != 0; SherpaOnnxVoiceActivityDetectorClear(p); return yes;
            }
        }
        public void Reset() { lock (gate) if (p != IntPtr.Zero) SherpaOnnxVoiceActivityDetectorReset(p); }
        public void Dispose() { lock (gate) { if (p != IntPtr.Zero) SherpaOnnxDestroyVoiceActivityDetector(p); p = IntPtr.Zero; } }
    }

    // Holds new speech back until it matches the owner, then lets it through from its first word.
    public class VoiceGate
    {
        public const int Rate = 32000; // bytes per second
        const int CheckMs = 1200, ShortMs = 480, EndMs = 560, PrerollMs = 400, WindowMs = 2000;
        public double Threshold = 0.35, ShortThreshold = 0.28; // measured: see README
        // Right after the owner has been heard, a slightly weaker match is enough: the same person usually goes on talking.
        public double WarmThreshold = 0.20; public int WarmMs = 45000; int ownerAt = -10000000;
        public double LastScore; public byte[] LastRefused; // sound of the last refused voice, so that the owner can say "that was me"
        public bool Busy { get { return mode != Mode.Quiet; } }
        public event Action<bool, double> Decided;
        public Func<byte[], bool> IsSpeech; // a trained speech detector; without it loudness alone decides

        enum Mode { Quiet, Checking, Open, Shut }
        readonly Func<byte[], double> score;
        Mode mode = Mode.Quiet; double noise = 120; int speechMs, quietMs, sinceMs, misses;
        readonly List<byte[]> held = new List<byte[]>(), voiced = new List<byte[]>();

        public VoiceGate(Func<byte[], double> score) { this.score = score; }

        public static double Loudness(byte[] pcm)
        {
            double s = 0; int n = pcm.Length / 2; if (n == 0) return 0;
            for (int i = 0; i < n; i++) { double v = BitConverter.ToInt16(pcm, i * 2); s += v * v; }
            return Math.Sqrt(s / n);
        }
        public static byte[] Join(List<byte[]> l)
        {
            int n = 0; foreach (var b in l) n += b.Length; var r = new byte[n]; n = 0;
            foreach (var b in l) { Buffer.BlockCopy(b, 0, r, n, b.Length); n += b.Length; } return r;
        }
        static int Ms(byte[] b) { return b.Length * 1000 / Rate; }
        void Keep(byte[] c) { voiced.Add(c); int t = 0; foreach (var b in voiced) t += Ms(b); while (t > WindowMs) { t -= Ms(voiced[0]); voiced.RemoveAt(0); } }
        bool Pass()
        {
            LastScore = score(Join(voiced)); int t = 0; foreach (var b in voiced) t += Ms(b);
            bool ok = LastScore >= (t < 1000 ? ShortThreshold : Threshold) || (LastScore >= WarmThreshold && unchecked(Environment.TickCount - ownerAt) < WarmMs);
            if (ok && LastScore >= ShortThreshold) ownerAt = Environment.TickCount; if (!ok) LastRefused = Join(voiced);
            return ok;
        }
        void Tell(bool ok) { if (Decided != null) Decided(ok, LastScore); }
        public void Reset() { mode = Mode.Quiet; held.Clear(); voiced.Clear(); speechMs = quietMs = sinceMs = misses = 0; }

        // One piece of mic sound in; the sound that may go to the AI out. Blocked sound becomes silence.
        public List<byte[]> Push(byte[] c)
        {
            var send = new List<byte[]>(); int ms = Ms(c);
            double loud = Loudness(c); bool heard = IsSpeech != null && IsSpeech(c), speech = IsSpeech != null ? heard && loud > 90 : loud > Math.Max(260, noise * 2.8);
            if (!speech) noise = noise * 0.95 + loud * 0.05;
            quietMs = speech ? 0 : quietMs + ms;

            if (mode == Mode.Quiet)
            {
                held.Add(c); 
                if (!speech)
                {
                    int t = 0; foreach (var b in held) t += Ms(b);
                    while (t > PrerollMs) { t -= Ms(held[0]); held.RemoveAt(0); }
                    send.Add(new byte[c.Length]); return send;
                }
                mode = Mode.Checking; voiced.Clear(); Keep(c); speechMs = ms; return send;
            }
            if (mode == Mode.Checking)
            {
                held.Add(c); if (speech) { Keep(c); speechMs += ms; }
                bool over = quietMs >= EndMs;
                int waited = 0; foreach (var b in held) waited += Ms(b);
                if (speechMs < CheckMs && !over && waited < 2600) return send; // never hold a word longer than this
                bool ok = speechMs >= ShortMs && Pass();
                if (speechMs >= ShortMs) Tell(ok);
                if (ok) { send.AddRange(held); mode = Mode.Open; misses = 0; }
                else { foreach (var b in held) send.Add(new byte[b.Length]); mode = Mode.Shut; }
                held.Clear(); sinceMs = 0;
                if (over) { voiced.Clear(); mode = Mode.Quiet; }
                return send;
            }
            if (speech) { Keep(c); sinceMs += ms; }
            if (mode == Mode.Open)
            {
                // Someone else may start talking right after the owner, so keep checking.
                if (sinceMs >= 1000) { sinceMs = 0; if (Pass()) misses = 0; else if (++misses >= 2) { mode = Mode.Shut; Tell(false); } }
                send.Add(mode == Mode.Open ? c : new byte[c.Length]);
            }
            else
            {
                if (sinceMs >= 1000) { sinceMs = 0; if (Pass()) { mode = Mode.Open; misses = 0; Tell(true); } }
                send.Add(mode == Mode.Open ? c : new byte[c.Length]);
            }
            if (quietMs >= EndMs) { mode = Mode.Quiet; voiced.Clear(); held.Clear(); }
            return send;
        }
    }
}
