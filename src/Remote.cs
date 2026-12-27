// Vaani - commands from the owner's phone through a private Telegram bot, and Wi-Fi switching.
// The laptop only calls out to Telegram; no port is opened and nobody can connect in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Vaani
{
    public class Remote : IDisposable
    {
        public const string Api = "https://api.telegram.org";
        readonly string api, token; readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(75) };
        readonly CancellationTokenSource quit = new CancellationTokenSource();
        readonly object gate = new object();
        long owner; string code = ""; DateTime codeUntil; int wrong;
        TaskCompletionSource<bool> question;

        public event Action<string> Command;   // a typed command from the owner
        public event Action<byte[]> Voice;     // a voice note (ogg) from the owner
        public event Action Picture, Halt;
        public event Action<long> Paired;
        public event Action<string> Problem;

        public Remote(string token, long owner, string api) { this.token = token; this.owner = owner; this.api = api; }
        public bool IsPaired { get { return Interlocked.Read(ref owner) != 0; } }
        public void Begin() { Task.Run((Func<Task>)Loop); }

        public string NewCode()
        {
            var b = new byte[4]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b);
            lock (gate) { code = (BitConverter.ToUInt32(b, 0) % 1000000).ToString("000000"); codeUntil = DateTime.UtcNow.AddMinutes(10); wrong = 0; return code; }
        }

        async Task<Dictionary<string, object>> Call(string method, object body)
        {
            using (var c = new StringContent(Json.Write(body), Encoding.UTF8, "application/json"))
            using (var r = await http.PostAsync(api + "/bot" + token + "/" + method, c, quit.Token).ConfigureAwait(false))
                return Json.Read(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
        }

        async Task Loop()
        {
            long next = 0;
            while (!quit.IsCancellationRequested)
            {
                bool wait = false;
                try
                {
                    var r = await Call("getUpdates", Json.Obj("offset", next, "timeout", 50, "allowed_updates", new[] { "message" })).ConfigureAwait(false);
                    if (Json.Str(r, "ok") != "True")
                    {
                        string c = Json.Str(r, "error_code");
                        if (c == "401" || c == "404") { if (Problem != null) Problem("Telegram token सही नहीं है"); return; }
                        wait = true;
                    }
                    else foreach (object u in Json.List(r, "result"))
                    {
                        next = Convert.ToInt64(Json.Get(u, "update_id")) + 1;
                        await One(Json.Get(u, "message")).ConfigureAwait(false);
                    }
                }
                catch (Exception) { wait = true; } // offline, for example while Wi-Fi is changing
                if (wait) try { await Task.Delay(4000, quit.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
            }
        }

        async Task One(object m)
        {
            if (m == null || Json.Str(m, "chat", "type") != "private") return;
            long from = Convert.ToInt64(Json.Get(m, "from", "id") ?? 0L), chat = Convert.ToInt64(Json.Get(m, "chat", "id") ?? 0L);
            string text = Json.Str(m, "text").Trim();
            if (from == 0 || chat != from) return;
            if (Interlocked.Read(ref owner) == 0)
            {
                bool ok;
                lock (gate) { ok = code != "" && DateTime.UtcNow < codeUntil && wrong < 5 && text == code; if (ok) code = ""; else if (text != "/start") wrong++; }
                if (!ok) return;
                Interlocked.Exchange(ref owner, from); if (Paired != null) Paired(from);
                await Say("जुड़ गई। अब यहाँ लिखकर या वॉइस नोट से कमांड दीजिए।\n/screen = लैपटॉप की तस्वीर\n/stop = काम रोको").ConfigureAwait(false);
                return;
            }
            if (from != Interlocked.Read(ref owner)) return; // strangers get no answer at all

            double age = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds - Json.Num(m, "date", 0);
            TaskCompletionSource<bool> q; lock (gate) q = question;
            if (text == "/stop") { if (q != null) q.TrySetResult(false); if (Halt != null) Halt(); await Say("रोक दिया।").ConfigureAwait(false); return; }
            if (age > 300) { await Say("यह कमांड लैपटॉप बंद रहते आया था, इसलिए नहीं चलाया। चाहिए तो दोबारा भेजिए।").ConfigureAwait(false); return; }
            if (q != null && text != "") { q.TrySetResult(Regex.IsMatch(text, @"^(हाँ|हां|हा|ha+n?|yes|ok|हो|ho)[.! ]*$", RegexOptions.IgnoreCase)); return; }
            if (text == "/screen") { if (Picture != null) Picture(); return; }
            if (text == "/start") { await Say("मैं तैयार हूँ। कमांड दीजिए।").ConfigureAwait(false); return; }
            string voice = Json.Str(m, "voice", "file_id");
            if (voice != "")
            {
                if (Json.Num(Json.Get(m, "voice"), "duration", 0) > 120) { await Say("वॉइस नोट 2 मिनट से छोटा भेजिए।").ConfigureAwait(false); return; }
                var f = await Call("getFile", Json.Obj("file_id", voice)).ConfigureAwait(false);
                string path = Json.Str(f, "result", "file_path");
                if (path != "" && Voice != null) Voice(await http.GetByteArrayAsync(api + "/file/bot" + token + "/" + path).ConfigureAwait(false));
                return;
            }
            if (text != "" && Command != null) Command(text.Length > 2000 ? text.Substring(0, 2000) : text);
        }

        // Asks on the phone and waits. No answer in time means no.
        public bool Ask(string text, CancellationToken stop)
        {
            var q = new TaskCompletionSource<bool>(); lock (gate) question = q;
            try { Say(text + "\n\nकरना है तो \"हाँ\" लिखिए।").Wait(15000); return q.Task.Wait(90000, stop) && q.Task.Result; }
            catch (AggregateException) { return false; }
            finally { lock (gate) question = null; }
        }
        public async Task Say(string text)
        {
            for (int i = 0; i < 6 && !quit.IsCancellationRequested; i++) // keep trying while the network changes
            {
                try { await Call("sendMessage", Json.Obj("chat_id", Interlocked.Read(ref owner), "text", text)).ConfigureAwait(false); return; }
                catch (Exception) { }
                await Task.Delay(3000).ConfigureAwait(false);
            }
        }
        public async Task Photo(byte[] jpeg)
        {
            if (jpeg == null) return;
            try
            {
                using (var form = new MultipartFormDataContent())
                {
                    form.Add(new StringContent(Interlocked.Read(ref owner).ToString()), "chat_id");
                    var p = new ByteArrayContent(jpeg); p.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg"); form.Add(p, "photo", "screen.jpg");
                    using (await http.PostAsync(api + "/bot" + token + "/sendPhoto", form, quit.Token).ConfigureAwait(false)) { }
                }
            }
            catch (Exception) { }
        }
        // Turns a phone voice note into words with the same Gemini key.
        public async Task<string> Words(byte[] ogg, string key, string endpoint)
        {
            var body = Json.Obj("contents", new object[] { Json.Obj("parts", new object[] {
                Json.Obj("text", "इस ऑडियो में जो बोला गया है, सिर्फ़ वही शब्द लिखो। और कुछ मत लिखो।"),
                Json.Obj("inlineData", Json.Obj("mimeType", "audio/ogg", "data", Convert.ToBase64String(ogg))) }) });
            using (var q = new HttpRequestMessage(HttpMethod.Post, endpoint + "/v1beta/models/gemini-3.8-flash:generateContent"))
            {
                q.Headers.Add("x-goog-api-key", key); q.Content = new StringContent(Json.Write(body), Encoding.UTF8, "application/json");
                using (var r = await http.SendAsync(q, quit.Token).ConfigureAwait(false))
                {
                    var d = Json.Read(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                    foreach (object c in Json.List(d, "candidates")) foreach (object p in Json.List(c, "content", "parts")) { string t = Json.Str(p, "text").Trim(); if (t != "") return t; }
                    return "";
                }
            }
        }
        public void Dispose() { quit.Cancel(); }
    }

    public static class Wifi
    {
        static string Netsh(string args)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = System.Diagnostics.Process.Start(i)) { string s = p.StandardOutput.ReadToEnd(); p.WaitForExit(8000); return s; }
        }
        public static List<string> Names(string profiles)
        {
            var l = new List<string>();
            foreach (Match m in Regex.Matches(profiles, @"^ {2,}[^:\r\n]+? : ([^\r\n]+)", RegexOptions.Multiline)) { string n = m.Groups[1].Value.Trim(); if (n != "" && !l.Contains(n)) l.Add(n); }
            return l;
        }
        public static string Current(string interfaces) { Match m = Regex.Match(interfaces, @"^\s+(?:SSID|Profile)\s+: ([^\r\n]+)", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : ""; }
        public static string Pick(List<string> saved, string want)
        {
            string w = Regex.Replace(want.ToLowerInvariant(), @"[\s_\-]", ""); if (w == "") return null; string part = null; int n = 0;
            foreach (string s in saved) { string k = Regex.Replace(s.ToLowerInvariant(), @"[\s_\-]", ""); if (k == w) return s; if (k.Contains(w) || w.Contains(k)) { part = s; n++; } }
            return n == 1 ? part : null;
        }
        static bool Online()
        {
            try { var q = (HttpWebRequest)WebRequest.Create("http://www.msftconnecttest.com/connecttest.txt"); q.Timeout = 4000; q.Proxy = null; using (var r = new StreamReader(q.GetResponse().GetResponseStream())) return r.ReadToEnd().Contains("Microsoft Connect Test"); }
            catch (Exception) { return false; }
        }
        public static string Do(string action, string name)
        {
            var saved = Names(Netsh("wlan show profiles")); string now = Current(Netsh("wlan show interfaces"));
            if (action != "connect") return "connected to: " + (now == "" ? "none" : now) + "; saved networks: " + string.Join(", ", saved.ToArray());
            string to = Pick(saved, name ?? "");
            if (to == null) return "not found: no single saved network matches. Saved: " + string.Join(", ", saved.ToArray()) + ". A new network needs its password typed once by the person.";
            if (to == now) return "already connected to " + to;
            if (to.Contains("\"")) return "failed: unusual network name";
            Netsh("wlan connect name=\"" + to + "\"");
            for (int i = 0; i < 10; i++) { Thread.Sleep(1500); if (Current(Netsh("wlan show interfaces")) == to && Online()) return "connected to " + to; }
            if (now == "" || now.Contains("\"")) return "failed: " + to + " has no internet or is out of range";
            Netsh("wlan connect name=\"" + now + "\""); // never leave the laptop cut off, above all when the owner is away
            for (int i = 0; i < 10; i++) { Thread.Sleep(1500); if (Online()) break; }
            return "failed: " + to + " has no internet or is out of range. Went back to " + now;
        }
    }
}
