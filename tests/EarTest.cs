// Hears the test sentences with the Hindi model and counts the right commands. Arguments: model, tokens, folder with NN.pcm and list.txt
using System; using System.IO; using System.Linq; using Vaani;
class EarTest
{
    static string Do(string t) { var s = Local.Parse(t); return s == null ? "-" : string.Join("+", s.Select(x => x.Tool + ":" + string.Join(",", x.Args.Values.Select(v => v.ToString()).ToArray())).ToArray()); }
    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; var t = System.Diagnostics.Stopwatch.StartNew(); int same = 0, wrong = 0;
        using (var e = new Ear(a[0], a[1]))
        {
            Console.WriteLine("load " + t.ElapsedMilliseconds + " ms"); string[] l = File.ReadAllLines(a[2] + "/list.txt"); long spent = 0;
            for (int i = 0; i < l.Length; i++) { byte[] p = File.ReadAllBytes(a[2] + "/" + i.ToString("00") + ".pcm"); t.Restart(); string got = e.Hear(p); spent += t.ElapsedMilliseconds; string w = Do(l[i]), g = Do(got); if (w.StartsWith("play_youtube") && g.StartsWith("play_youtube")) g = w; // a song name may be spelled another way
                if (w == g) same++; else if (g != "-") wrong++; Console.WriteLine((w == g ? "ok   " : g == "-" ? "miss " : "BAD  ") + l[i] + " => " + got + " [" + g + "]"); }
            if (a.Length > 3) // how well is each woman's voice understood?
                using (var n = new Natural(a[3])) for (int v = 0; v < 5; v++) { int good = 0; long made = 0, sound = 0; for (int i = 0; i < l.Length / 2; i++) { t.Restart(); byte[] b = n.Say(l[i], v, "hi"); made += t.ElapsedMilliseconds; sound += b.Length / 48; var p = new byte[b.Length / 6 * 4]; for (int k = 0; k < p.Length / 2; k++) { short q = BitConverter.ToInt16(b, Math.Min(b.Length - 2, k * 3 / 2 * 2)); p[k * 2] = (byte)q; p[k * 2 + 1] = (byte)(q >> 8); } string got = e.Hear(p); if (Do(got) == Do(l[i])) good++; else Console.WriteLine("  voice " + (v + 1) + ": " + l[i] + " => " + got); } Console.WriteLine("voice " + (v + 1) + ": " + good + " of " + l.Length / 2 + " understood, " + made + " ms for " + sound + " ms of speech"); }
            Console.WriteLine(same + " of " + l.Length + " give the same command, " + wrong + " a wrong one, " + spent / l.Length + " ms each, " + System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576 + " MB");
            return wrong == 0 && same * 100 >= l.Length * 75 ? 0 : 1;
        }
    }
}
