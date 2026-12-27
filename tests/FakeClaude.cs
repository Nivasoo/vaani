// Stands in for the claude program: checks the options and really calls Vaani's tools through --mcp.
using System; using System.Diagnostics; using System.IO; using System.Text; using Vaani;
class Fake
{
    static int Main(string[] a)
    {
        string all = string.Join(" ", a), line; var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); int turn = 0; if (all.IndexOf("--input-format stream-json") < 0) return 4;
        if (Array.IndexOf(a, "dontAsk") < 0 || Array.IndexOf(a, "--strict-mcp-config") < 0) return 3;
        var cfg = Json.Read(File.ReadAllText(a[Array.IndexOf(a, "--mcp-config") + 1])); string exe = Json.Str(cfg, "mcpServers", "vaani", "command"), pipe = "";
        foreach (object o in Json.List(cfg, "mcpServers", "vaani", "args")) pipe = o.ToString();
        while ((line = input.ReadLine()) != null)
        {
        var p = Process.Start(new ProcessStartInfo(exe, "--mcp " + pipe) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true });
        Func<string, string> send = x => { p.StandardInput.WriteLine(x); p.StandardInput.Flush(); return p.StandardOutput.ReadLine(); };
        send("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\"}}");
        p.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");
        string tools = send("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}"), done = send("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"click\",\"arguments\":{\"x\":5,\"y\":6}}}"), no = send("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"sleep\"}}");
        p.StandardInput.Close(); p.WaitForExit(5000);
        bool ok = tools.Contains("\"inputSchema\"") && tools.Contains("\"object\"") && !tools.Contains("OBJECT") && done.Contains("did click") && done.Contains("image/jpeg") && no.Contains("unknown tool");
        string ask = Json.Str(System.Linq.Enumerable.First(System.Linq.Enumerable.Cast<object>(Json.List(Json.Read(line), "message", "content"))), "text"); turn++;
        var o2 = new UTF8Encoding(false).GetBytes(Json.Write(Json.Obj("type", "result", "is_error", false, "session_id", "s1", "result", (ok ? "ठीक: " : "BAD: " + tools + done + no) + ask + (all.Contains("--resume s1") ? " resumed" : "") + (turn > 1 ? " turn " + turn : ""))) + "\n"); Console.OpenStandardOutput().Write(o2, 0, o2.Length);
        }
        return 0;
    }
}
