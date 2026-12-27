// Vaani - understands spoken Hindi on this computer, without the internet.
// Model: IndicConformer Hindi by AI4Bharat (IIT Madras), run by sherpa-onnx.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Vaani
{
    public class Ear : IDisposable
    {
        const string D = "sherpa-onnx-c-api";
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxCreateOfflineRecognizer(IntPtr c);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyOfflineRecognizer(IntPtr r);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxCreateOfflineStream(IntPtr r);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyOfflineStream(IntPtr s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxAcceptWaveformOffline(IntPtr s, int rate, float[] f, int n);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDecodeOfflineStream(IntPtr r, IntPtr s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxGetOfflineStreamResult(IntPtr s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyOfflineRecognizerResult(IntPtr r);

        // Places of the few fields we need in SherpaOnnxOfflineRecognizerConfig of sherpa-onnx 2.0.4 (64-bit). The rest stays zero.
        const int Size = 640, Rate = 0, Dim = 4, Nemo = 40, Omni = 304, Tokens = 104, Threads = 112, Provider = 120, Method = 544;
        IntPtr r; readonly object gate = new object();

        public Ear(string model, string tokens) : this(model, tokens, false) { }
        public Ear(string model, string tokens, bool omnilingual)
        {
            if (!File.Exists(model) || !File.Exists(tokens)) throw new FileNotFoundException("hearing model missing", model);
            var text = new List<IntPtr>(); IntPtr c = Marshal.AllocHGlobal(Size);
            try
            {
                for (int i = 0; i < Size; i++) Marshal.WriteByte(c, i, 0);
                Action<int, string> set = delegate(int at, string s) { IntPtr p = Marshal.StringToHGlobalAnsi(s); text.Add(p); Marshal.WriteIntPtr(c, at, p); };
                Marshal.WriteInt32(c, Rate, 16000); Marshal.WriteInt32(c, Dim, 80); Marshal.WriteInt32(c, Threads, 2);
                set(omnilingual ? Omni : Nemo, model); set(Tokens, tokens); set(Provider, "cpu"); set(Method, "greedy_search");
                r = SherpaOnnxCreateOfflineRecognizer(c);
            }
            finally { foreach (IntPtr p in text) Marshal.FreeHGlobal(p); Marshal.FreeHGlobal(c); }
            if (r == IntPtr.Zero) throw new InvalidOperationException("hearing model did not load");
        }
        public string Hear(byte[] pcm16k)
        {
            lock (gate)
            {
                if (r == IntPtr.Zero || pcm16k.Length < 3200) return "";
                var f = new float[pcm16k.Length / 2]; for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(pcm16k, i * 2) / 32768f;
                IntPtr s = SherpaOnnxCreateOfflineStream(r);
                try
                {
                    SherpaOnnxAcceptWaveformOffline(s, 16000, f, f.Length); SherpaOnnxDecodeOfflineStream(r, s);
                    IntPtr res = SherpaOnnxGetOfflineStreamResult(s); if (res == IntPtr.Zero) return "";
                    try
                    {
                        IntPtr t = Marshal.ReadIntPtr(res, 0); if (t == IntPtr.Zero) return ""; int n = 0; while (Marshal.ReadByte(t, n) != 0) n++;
                        var b = new byte[n]; Marshal.Copy(t, b, 0, n); return Encoding.UTF8.GetString(b).Trim();
                    }
                    finally { SherpaOnnxDestroyOfflineRecognizerResult(res); }
                }
                finally { SherpaOnnxDestroyOfflineStream(s); }
            }
        }
        public void Dispose() { lock (gate) { if (r != IntPtr.Zero) SherpaOnnxDestroyOfflineRecognizer(r); r = IntPtr.Zero; } }
    }
}
