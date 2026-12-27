// Windows only: the tool bridge with a stand-in claude, the Windows voice, and (if installed) the real claude without a sign-in.
using System; using System.Collections.Generic; using System.IO; using System.Threading; using Vaani;
class ClaudeTests : IHost
{
    public void Ready() { } public void Audio(byte[] p) { } public void Interrupted() { } public void Heard(string t) { } public void Said(string t) { } public void TurnDone() { }
    public string Act(string n, Dictionary<string, object> a, CancellationToken s) { return "did " + n + " " + Json.Str(a, "x"); } public byte[] Picture(bool c) { return new byte[] { 1, 2, 3 }; }
    static int bad; static void Is(string what, bool ok, string got) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : ": " + got)); if (!ok) bad++; }
    static int Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "--mcp") { Bridge.Talk(args[1], Console.OpenStandardInput(), Console.OpenStandardOutput()); return 0; }
        Console.OutputEncoding = System.Text.Encoding.UTF8; var h = new ClaudeTests(); string path = Environment.GetEnvironmentVariable("PATH"), none = "";
        if (args.Length > 0 && args[0] == "real") { string r = ClaudeCode.Run("hi", "Test", "", h, CancellationToken.None); Is("the real claude takes our options and says it is not signed in", r == "problem: login", r + " " + ClaudeCode.Find()); return bad; }
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fake dir"); Environment.SetEnvironmentVariable("PATH", dir + ";" + path);
        foreach (string f in new[] { "claude.exe", "claude.cmd" })
        {
            ClaudeCode.Fresh(); Directory.CreateDirectory(dir); foreach (string old in Directory.GetFiles(dir)) File.Delete(old);
            string fake = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FakeClaude.exe"); if (f == "claude.exe") File.Copy(fake, Path.Combine(dir, f)); else File.WriteAllText(Path.Combine(dir, f), "@\"" + fake + "\" %*\r\n");
            if (ClaudeCode.Find() != Path.Combine(dir, f)) { Console.WriteLine("skip " + f + ": " + ClaudeCode.Find()); continue; }
            string a = ClaudeCode.Run("मौसम \"कैसा\" & है %PATH%", "Test", "likes tea", h, CancellationToken.None), b = ClaudeCode.Run("फिर", "Test", "", h, CancellationToken.None);
            Is(f + " talks to the tools", a == "ठीक: मौसम \"कैसा\" & है %PATH%", a); Is(f + " keeps the conversation", b == "ठीक: फिर turn 2", b);
            var slow = new CancellationTokenSource(); slow.Cancel(); bool stopped = false; try { ClaudeCode.Run("रुको", "Test", "", h, slow.Token); } catch (OperationCanceledException) { stopped = true; } string c = ClaudeCode.Run("अब", "Test", "", h, CancellationToken.None); Is(f + " can be stopped and comes back to the same conversation", stopped && c == "ठीक: अब resumed", stopped + " " + c); ClaudeCode.Fresh();
        }
        using (var stop = new CancellationTokenSource())
        {
            System.Threading.Tasks.Task.Run(() => Bridge.Serve(Bridge.AppPipe, q => Bridge.Call(q, h, stop.Token), stop.Token)); string me = System.Reflection.Assembly.GetExecutingAssembly().Location, got = "";
            var ps = new System.Diagnostics.Process[2]; for (int i = 0; i < 2; i++) ps[i] = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(me, "--mcp app") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true });
            for (int k = 0; k < 6; k++) { var p = ps[k % 2]; p.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"open_url\",\"arguments\":{\"x\":" + k + "}}}"); p.StandardInput.Flush(); if (p.StandardOutput.ReadLine().Contains("did open_url " + k)) got += k; }
            foreach (var p in ps) p.StandardInput.Close(); Is("two Claude windows take turns", got == "012345", got); stop.Cancel();
        }
        string ext = Bridge.Extension(AppDomain.CurrentDomain.BaseDirectory); Is("extension file", new FileInfo(ext).Length > 10000, ext);
        string id; Is("limit is told apart", ClaudeCode.Read("{\"is_error\":true,\"result\":\"You've hit your limit\"}", "", false, out id) == "problem: limit", none);
        Is("silent", ClaudeCode.Read("{\"is_error\":false,\"result\":\"SILENT\",\"session_id\":\"x\"}", "", false, out id) == "", none);
        Speak.Lang = "en"; byte[] pcm = Speak.Pcm("Task Manager closed"); Is("Windows voice gives sound: " + Speak.Voice, pcm != null && pcm.Length > 24000, pcm == null ? "null" : pcm.Length + "");
        return bad;
    }
}
