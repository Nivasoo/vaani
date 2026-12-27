// Vaani - the floating bar, settings and the loop that ties everything together.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Vaani")]
[assembly: AssemblyProduct("Vaani")]
[assembly: AssemblyCompany("KK15 AI Technology Pvt. Ltd.")]
[assembly: AssemblyVersion("0.5.0.0")]

namespace Vaani
{
    static class Store
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vaani");
        static string SettingsFile { get { return Path.Combine(Folder, "settings.json"); } }
        static Dictionary<string, object> all;

        // Secrets are locked to this Windows account, so the files are useless on another computer.
        public static string Secret(string name)
        {
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(Folder, name + ".dat")), null, DataProtectionScope.CurrentUser)); }
            catch (Exception) { return ""; }
        }
        public static void Secret(string name, string value)
        {
            Directory.CreateDirectory(Folder); string f = Path.Combine(Folder, name + ".dat");
            if (value == "") File.Delete(f); else File.WriteAllBytes(f, ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
        }
        public static string Key { get { return Secret("key"); } set { Secret("key", value); } }
        public static float[] Owner
        {
            get { string t = Secret("voice"); if (t == "") return null; try { return Array.ConvertAll(t.Split(' '), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)); } catch (Exception) { return null; } }
            set { Secret("voice", string.Join(" ", Array.ConvertAll(value, x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))); }
        }
        // The first lesson, then up to eight corrections ("that was me").
        public static List<float[]> OwnerAll
        {
            get { var l = new List<float[]>(); float[] me = Owner; if (me != null) l.Add(me); string t = Secret("voice-more"); foreach (string line in t.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) try { l.Add(Array.ConvertAll(line.Split(' '), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture))); } catch (FormatException) { } return l; }
        }
        public static void OwnerAdd(float[] v)
        {
            var lines = new List<string>(Secret("voice-more").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)); lines.Add(string.Join(" ", Array.ConvertAll(v, x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))); while (lines.Count > 8) lines.RemoveAt(0); Secret("voice-more", string.Join("\n", lines.ToArray()));
        }
        public static string Get(string name, string fallback)
        {
            if (all == null) { try { all = Json.Read(File.ReadAllText(SettingsFile)); } catch (Exception) { } if (all == null) all = new Dictionary<string, object>(); }
            string v = Json.Str(all, name); return v == "" ? fallback : v;
        }
        public static void Set(string name, string value)
        {
            Get(name, ""); all[name] = value;
            Directory.CreateDirectory(Folder); File.WriteAllText(SettingsFile, Json.Write(all));
        }
    }

    class Bar : Form, IHost
    {
        static readonly string[] Models = { "gemini-4-live", "gemini-3.8-live", "gemini-live-1" };
        static readonly string[,] Voices = { { "Achernar", "मुलायम" }, { "Aoede", "हल्की" }, { "Leda", "युवा" }, { "Kore", "साफ़ और दृढ़" }, { "Sulafat", "गर्मजोशी वाली" } };
        const int IdleMinutes = 3;

        State state = State.Off; string caption = "", heardText = "", spoken = ""; long captionAt;
        bool freshTurn = true; Point drag; bool dragging, moved, hover;
        CancellationTokenSource running; volatile Session session; bool on; // on: the mic is open
        Speaker speaker; Mic mic; Watch watch;
        volatile bool acting, asking; long tookAt = -100000, askedAt = -100000, lastVoice;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 1000 }, spin = new System.Windows.Forms.Timer { Interval = 40 };
        readonly ContextMenuStrip menu = new ContextMenuStrip(); readonly NotifyIcon tray = new NotifyIcon();
        readonly Font font, small;
        int frameBusy;
        VoicePrint print; VoiceGate gate; VadModel vad; // only the owner's voice
        readonly List<byte[]> wake = new List<byte[]>(); // the owner's words while the line to the AI is still opening
        Remote remote; bool fromPhone, phoneDone; string phoneSaid = ""; long phoneAt; readonly Queue<string> toSend = new Queue<string>();
        readonly Memory memory = new Memory(() => Store.Secret("memory"), v => Store.Secret("memory", v));
        readonly Reminders reminders = new Reminders(() => Store.Secret("reminders"), v => Store.Secret("reminders", v));
        // Without a key the laptop listens and speaks by itself, and the person's own Claude Code thinks. With Gemini chosen, Gemini does all three.
        static bool UseGemini { get { return Store.Get("engine", "claude") == "gemini" && Store.Key != "" && !geminiFull; } }
        static volatile bool geminiFull; Ear ear; long earAt; readonly object earLock = new object(); Sentence sentence; CancellationTokenSource job; readonly SemaphoreSlim jobs = new SemaphoreSlim(1); int waiting; long talkAt = -100000; volatile string held = ""; volatile List<float[]> owners = new List<float[]>(); long refusedAt = -100000; byte[] refused;
        static int Who { get { int n; return int.TryParse(Store.Get("mouth", "2"), out n) ? n : 2; } }
        bool Awake { get { return running != null || on || job != null || handJob != null; } }
        static bool OwnerOnly { get { return Store.Get("ownerOnly", "yes") == "yes"; } }
        static string Here(string f) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, f); }
        readonly float dpi = 1f; double level; Point orbAt; readonly Stopwatch clock = Stopwatch.StartNew(); double lastDraw; Bitmap canvas;

        int S(int v) { return (int)Math.Round(v * dpi); }

        public Bar()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
            font = new Font("Nirmala UI", S(14), FontStyle.Regular, GraphicsUnit.Pixel); small = new Font("Nirmala UI", S(12), FontStyle.Regular, GraphicsUnit.Pixel);
            AutoScaleMode = AutoScaleMode.None; Text = "Vaani"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            Size = new Size(S(420), S(128)); // the bubble on the left, the orb on the right
            Rectangle a = Screen.PrimaryScreen.WorkingArea; int ox, oy;
            if (!int.TryParse(Store.Get("x", ""), out ox) || !int.TryParse(Store.Get("y", ""), out oy)) { ox = a.Right - S(140); oy = a.Bottom - S(150); }
            orbAt = new Point(Math.Max(a.Left, Math.Min(ox, a.Right - S(128))), Math.Max(a.Top, Math.Min(oy, a.Bottom - S(128)))); Place();
            tick.Tick += delegate { Tick(); }; spin.Tick += delegate { Draw(false); };
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            tray.Icon = Icon ?? SystemIcons.Application; tray.Text = "वाणी"; tray.Visible = true; tray.ContextMenuStrip = menu; tray.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
            menu.Opening += (o, e) => { BuildMenu(); e.Cancel = false; };
            BuildMenu();
        }
        // The bubble goes to whichever side has room.
        bool BubbleLeft { get { return orbAt.X > Screen.PrimaryScreen.Bounds.Width / 2; } }
        void Place() { Location = new Point(BubbleLeft ? orbAt.X - (Width - S(128)) : orbAt.X, orbAt.Y); }

        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x8; return c; } } // never takes the keyboard from your app
        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            N.SetWindowDisplayAffinity(Handle, 0x11); // keep the bar out of the pictures
            bool a = N.RegisterHotKey(Handle, 1, 0x4003, 0x20), b = N.RegisterHotKey(Handle, 2, 0x4003, 0x51);
            spin.Start(); Say(a ? "गोले पर क्लिक करके या Ctrl+Alt+Space दबाकर बोलिए" : "गोले पर क्लिक करके बोलिए"); Log.Line("start 0.5");
            watch = new Watch();
            watch.Escape += delegate { Halt("रुक गई"); };
            watch.Took += delegate { if (acting && !asking && Environment.TickCount - Interlocked.Read(ref askedAt) > 1200) { Interlocked.Exchange(ref tookAt, Environment.TickCount); StopJob(); Session s = session; if (s != null) s.StopAction(); } };
            tick.Start();
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); BeginInvoke(new Action(delegate { if (Store.Get("hands", "no") == "yes") HandsOn(); if (OwnerOnly && Store.Owner == null) Learn(); PhoneOn(); Task.Run(() => { try { Mouth.Prepare(Who); } catch (Exception x) { Log.Line("speak: " + x.Message); } }); if ((!OwnerOnly || Store.Owner != null) && Store.Get("autoListen", "no") == "yes") TurnOn(); })); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312) { if ((int)m.WParam == 1) Toggle(); else Close(); return; }
            base.WndProc(ref m);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            tick.Stop(); spin.Stop(); Stop(""); tray.Visible = false; if (vad != null) vad.Dispose(); if (remote != null) remote.Dispose(); if (print != null) print.Dispose(); StopJob(); Task.Run(() => { ClaudeCode.Fresh(); Mouth.Rest(true); }).Wait(3000); if (hands != null) hands.Cancel(); lock (earLock) if (ear != null) { ear.Dispose(); ear = null; }
            N.UnregisterHotKey(Handle, 1); N.UnregisterHotKey(Handle, 2);
            if (watch != null) watch.Dispose();
            base.OnFormClosing(e);
        }

        // ---------- turning on and off ----------
        void Toggle() { if (on) Stop("माइक बंद। गोले पर क्लिक करके जगाइए"); else TurnOn(); }

        void TurnOn() { geminiFull = false; TurnOnLocal(); }
        void TurnOnLocal()
        {
            bool gemini = UseGemini;
            if (OwnerOnly)
            {
                float[] me = Store.Owner; if (me == null) { Learn(); me = Store.Owner; if (me == null) return; }
                // If the voice check cannot run, stay deaf rather than listen to everyone.
                try { LoadVoice(); } catch (Exception e) { Log.Line("voice: " + e.Message); Set(State.Off, "आवाज़ पहचान नहीं चली। INSTALL दोबारा चलाइए"); return; }
                var vp = print; var v = vad; v.Reset(); owners = Store.OwnerAll; gate = new VoiceGate(x => VoicePrint.Best(owners, vp.Of(x))) { IsSpeech = v.Speech, Threshold = 0.28, ShortThreshold = 0.25 }; var gt = gate;
                gate.Decided += delegate(bool ok, double score) { Log.Line("voice " + (ok ? "owner " : "other ") + score.ToString("0.00")); if (ok) { if (UseGemini) Glance(); } else { byte[] was = gt.LastRefused; Ui(delegate { refused = was; Interlocked.Exchange(ref refusedAt, Environment.TickCount); if (state == State.Listening || state == State.Standby) Say("दूसरी आवाज़ लगी। आप ही थे तो यहाँ क्लिक कीजिए"); if (held != "") { string h = held; held = ""; Order(h); } }); } };
            }
            else if (gemini) gate = null;
            else
            {
                try { LoadVoice(); } catch (Exception e) { Log.Line("voice: " + e.Message); Set(State.Off, "सुनने वाली फाइल नहीं मिली। INSTALL दोबारा चलाइए"); return; }
                vad.Reset(); gate = new VoiceGate(x => 1) { IsSpeech = vad.Speech };
            }
            if (!gemini)
            {
                if (!File.Exists(Here("hindi.onnx"))) { Set(State.Off, "हिंदी सुनने वाली फाइल नहीं है। INSTALL दोबारा चलाइए"); return; }
                sentence = new Sentence(); sentence.Began += delegate { Interlocked.Exchange(ref lastVoice, Environment.TickCount); if (Environment.TickCount - talkAt < 30000) Task.Run(() => ClaudeCode.Warm(Store.Get("name", "प्रशिक बॉस"), memory.Text, this)); Task.Run(() => { try { LoadEar(); } catch (Exception e) { Log.Line("ear: " + e.Message); } }); Ui(delegate { if (state == State.Standby) Set(State.Listening, "सुन रही हूँ"); }); };
                sentence.Ended += pcm => Task.Run(() => Understand(pcm));
                if (speaker == null) speaker = new Speaker(); on = true; Interlocked.Exchange(ref lastVoice, Environment.TickCount); talkAt = Environment.TickCount; mic = new Mic(OnMic); Set(State.Listening, "सुन रही हूँ, बोलिए");
                Task.Run(() => { try { LoadEar(); } catch (Exception e) { Log.Line("ear: " + e.Message); } ClaudeCode.Warm(Store.Get("name", "प्रशिक बॉस"), memory.Text, this); }); return;
            }
            sentence = null;
            lock (wake) wake.Clear();
            on = true; mic = new Mic(OnMic); if (running == null) Connect(); else Set(State.Listening, "सुन रही हूँ, बोलिए");
        }
        Ear LoadEar() { lock (earLock) { earAt = Environment.TickCount; if (ear == null) ear = new Ear(Here("hindi.onnx"), Here("hindi-tokens.txt")); return ear; } }
        void Understand(byte[] pcm)
        {
            string t; try { lock (earLock) { t = LoadEar().Hear(pcm); } } catch (Exception e) { Log.Line("ear: " + e.Message); Ui(delegate { Say("सुनने में दिक्कत आई, मेमोरी कम हो सकती है"); }); return; }
            if (t.Replace(" ", "").Length < 2 && held == "") return;
            t = (held + " " + t).Trim(); held = "";
            // An everyday command runs at once. For anything else wait a moment: a short pause is often not the end of the sentence.
            if (Local.Parse(t) == null) { VoiceGate g = gate; for (int i = 0; i < 6; i++) { if (g != null && g.Busy) { held = t; return; } Thread.Sleep(100); } }
            Ui(delegate
            {
                // Everyday commands always work. Anything else goes to Claude only when she is spoken to, so that ordinary talk in the room is not sent out.
                if (Local.Parse(t) != null || Local.Called(t) || Environment.TickCount - talkAt < 30000) Order(t); else Say("मुझसे कहना हो तो पहले \"वाणी\" बोलिए");
            });
        }

        // One request from voice, keyboard or phone: first the commands Vaani knows by herself, then Claude.
        async void Work(string text)
        {
            List<Step> steps = Local.Parse(text); Log.Line("order " + (steps == null ? "for claude" : string.Join("+", steps.Select(x => x.Tool).ToArray())));
            if (steps != null && steps[0].Tool == "stop") { StopJob(); if (speaker != null) speaker.Hush(); Set(on ? State.Listening : State.Off, "रुक गई"); PhoneSay("रुक गई"); return; }
            if (steps != null && steps[0].Tool == "sleep") { StopJob(); Stop("सो रही हूँ। Ctrl+Alt+Space दबाकर जगाइए"); return; }
            if (waiting >= 3) { Say("पहले के काम पूरे होने दीजिए"); return; }
            waiting++; await jobs.WaitAsync(); var mine = job = new CancellationTokenSource(); string say = "";
            try
            {
                Set(State.Working, null); bool phone = fromPhone;
                if (steps == null && on && !phone) { var _ = Task.Run(() => { Talk("ठीक है, देखती हूँ", mine.Token); Mouth.Warm(); }); }
                say = await Task.Run(() =>
                {
                    if (steps == null) { string c = ClaudeCode.Run(text, Store.Get("name", "प्रशिक बॉस"), memory.Text, this, mine.Token); return c.StartsWith("problem:") ? ClaudeCode.Explain(c) : c; }
                    var said = new List<string>();
                    foreach (Step x in steps) { mine.Token.ThrowIfCancellationRequested(); string res = Act(x.Tool, x.Args, mine.Token), one = Local.Reply(x, res); if (one != "" && !said.Contains(one)) said.Add(one); if (Local.Failed(res)) break; if (steps.Count > 1) Thread.Sleep(400); }
                    return string.Join(", ", said.ToArray());
                });
            }
            catch (OperationCanceledException) { say = ""; }
            catch (Exception e) { Log.Line("work: " + e.Message); say = "यह नहीं हो पाया"; }
            finally { job = null; waiting--; jobs.Release(); }
            Interlocked.Exchange(ref lastVoice, Environment.TickCount); if (IsDisposed) return;
            Set(on ? State.Listening : State.Off, say == "" ? null : say); if (say == "" && !mine.IsCancellationRequested && fromPhone) say = "हो गया"; PhoneSay(say);
            if (on && say != "" && !mine.IsCancellationRequested) { Set(State.Speaking, null); await Task.Run(() => Talk(say, mine.Token)); Speaker sp = speaker; while (on && sp != null && sp.Talking) await Task.Delay(100); if (on && state == State.Speaking) Set(State.Listening, null); }
            if (steps == null) talkAt = Environment.TickCount;
        }
        // Sentence by sentence, so the first words come out while the rest is still being made.
        void Talk(string text, CancellationToken stop)
        {
            foreach (string s in Mouth.Sentences(text)) { Speaker sp = speaker; if (!on || sp == null || stop.IsCancellationRequested) return; byte[] v = null; try { v = Mouth.Pcm(s, Who); } catch (Exception e) { Log.Line("speak: " + e.Message); } if (v != null && on && !stop.IsCancellationRequested) sp.Play(v); }
        }
        // "That was me": the refused voice is added to what she knows of the owner. Needs a hand on this laptop's mouse.
        void ItWasMe()
        {
            byte[] p = refused; refused = null; refusedAt = -100000; if (p == null || print == null) { Say("अभी कोई आवाज़ नहीं है, पहले कुछ बोलिए"); return; }
            var vp = print; Task.Run(() => { float[] v = vp.Of(p); if (v == null) { Ui(() => Say("आवाज़ बहुत छोटी थी, एक पूरा वाक्य बोलिए")); return; } Store.OwnerAdd(v); owners = Store.OwnerAll; Log.Line("owner corrected"); Ui(() => Say("याद रखूँगी। अब दोबारा बोलिए")); });
        }
        void PhoneSay(string t) { if (!fromPhone || UseGemini && running != null) return; phoneSaid = t; PhoneAnswer(); }
        void StopJob() { foreach (var j in new[] { job, handJob }) if (j != null) try { j.Cancel(); } catch (ObjectDisposedException) { } }

        // ---------- the Claude app working through Vaani ----------
        CancellationTokenSource hands, handJob;
        void HandsOn()
        {
            if (hands != null) return; var h = hands = new CancellationTokenSource();
            Task.Run(() => Bridge.Serve(Bridge.AppPipe, q =>
            {
                jobs.Wait(h.Token); var mine = handJob = new CancellationTokenSource();
                try { Ui(delegate { Set(State.Working, "Claude ऐप काम कर रहा है"); }); return Bridge.Call(q, this, mine.Token); }
                finally { handJob = null; jobs.Release(); Ui(delegate { Set(running != null || on ? State.Listening : State.Off, null); }); }
            }, h.Token));
        }
        void Hands()
        {
            if (hands != null) { Store.Set("hands", "no"); StopJob(); hands.Cancel(); hands = null; Say("Claude ऐप का हाथ हटा दिया"); return; }
            if (MessageBox.Show(this, "इससे आपके लैपटॉप का Claude ऐप मेरे ज़रिए लैपटॉप चला सकेगा: ब्राउज़र और ऐप खोलना, क्लिक, लिखना, फाइल, वाई-फाई। स्क्रीन की तस्वीर Claude को जाएगी।\n\nपैसे, डिलीट और पासवर्ड के नियम वही रहेंगे, और Esc से काम रुकेगा। चालू करूँ?", "वाणी", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            Store.Set("hands", "yes"); HandsOn();
            try
            {
                string f = Bridge.Extension(ClaudeCode.Work); Process.Start("explorer.exe", "/select,\"" + f + "\"");
                MessageBox.Show(this, "एक बार का काम: खुले हुए फोल्डर में \"Vaani.mcpb\" पर डबल क्लिक कीजिए और Claude ऐप में Install दबाइए।\n\nन खुले तो Claude ऐप > Settings > Extensions खोलकर इस फाइल को वहाँ खींच दीजिए।", "वाणी");
            }
            catch (Exception e) { Log.Line("extension: " + e.Message); Say("Claude वाली फाइल नहीं बन पाई"); }
        }

        void LoadVoice() { if (print == null) print = new VoicePrint(Here("voice.onnx")); if (vad == null) vad = new VadModel(Here("silero_vad.onnx")); }

        async void Connect()
        {
            string key = Store.Key; if (key == "") { Stop("Gemini key नहीं डली है।"); return; }
            var mine = running = new CancellationTokenSource();
            if (state != State.Listening) Set(State.Joining, null);
            Interlocked.Exchange(ref lastVoice, Environment.TickCount);
            if (speaker == null) speaker = new Speaker();
            bool keep; string resume = null, message = ""; int fails = 0, model = 0; bool search = true;
            while (!mine.IsCancellationRequested)
            {
                var s = new Session(this); session = s; string facts = memory.Text;
                SessionEnd end = await Task.Run(() => s.Run(Session.Endpoint, key, Models[model], Store.Get("voice", "Achernar"), Store.Get("name", "प्रशिक बॉस"), resume, facts, search, mine.Token));
                if (mine.IsCancellationRequested) return;
                resume = end.Resume;
                if (end.Reason == "goAway") { fails = 0; continue; }
                Log.Line("line ended: " + end.Reason);
                bool retry, other; message = Session.Explain(end.Reason, out retry, out other);
                bool full = end.Reason.IndexOf("quota", StringComparison.OrdinalIgnoreCase) >= 0 || end.Reason.IndexOf("exhausted", StringComparison.OrdinalIgnoreCase) >= 0;
                if (other && (full || !end.WasReady)) { if (search && !full) { search = false; resume = null; continue; } if (model + 1 < Models.Length) { model++; search = true; resume = null; continue; } }
                if (end.WasReady) fails = 0;
                if (!retry || ++fails > 5) break;
                if (fails > 1) resume = null;
                Set(State.Joining, "दोबारा जुड़ रही हूँ…");
                try { await Task.Delay(1000 * fails, mine.Token); } catch (OperationCanceledException) { return; }
            }
            if (running != mine) return;
            if (message == Session.Explain("quota exceeded", out keep, out keep)) { bool was = on; Stop(""); geminiFull = true; Say("Gemini की आज की लिमिट पूरी हो गई, अब बिना key के चल रही हूँ"); if (was) TurnOnLocal(); return; }
            Stop(message);
        }

        // Closes the line to the AI but keeps listening on this laptop only; the owner's voice opens it again.
        void Rest()
        {
            var r = running; running = null; session = null; if (r != null) r.Cancel();
            acting = false; lock (wake) wake.Clear();
            if (on && gate != null) Set(State.Standby, "पास में हूँ, बस बोलिए"); else Stop("काफ़ी देर से चुप्पी थी, इसलिए सो गई");
        }
        void Stop(string why)
        {
            var r = running; running = null; session = null; on = false; lock (wake) wake.Clear();
            if (r != null) r.Cancel();
            if (mic != null) { var m = mic; mic = null; Task.Run(() => m.Dispose()); }
            if (speaker != null) { var s = speaker; speaker = null; s.Hush(); Task.Run(() => s.Dispose()); }
            acting = false; Set(State.Off, why);
            if (fromPhone) { fromPhone = false; toSend.Clear(); if (remote != null) { var ph = remote; string say = (phoneSaid + "\n" + why).Trim(); Task.Run(() => ph.Say(say == "" ? "रुक गई।" : say)); } }
        }
        void Halt(string why)
        {
            Session s = session; if (s == null && job == null && handJob == null) return;
            StopJob(); if (s != null) s.StopAction(); if (speaker != null) speaker.Hush();
            Interlocked.Exchange(ref tookAt, Environment.TickCount);
            Set(on || s != null ? State.Listening : State.Off, why);
        }

        void OnMic(byte[] pcm)
        {
            Session s = session; Speaker sp = speaker; VoiceGate g = gate; bool live = s != null && s.IsReady;
            // Without headphones the mic hears Vaani herself and she would interrupt herself, so she gets silence while she talks.
            if (sp != null && sp.Talking && Store.Get("headphones", "no") != "yes") { if (g != null) g.Reset(); if (sentence != null) sentence.Reset(); if (live) s.SendAudio(new byte[pcm.Length]); return; }
            if (state == State.Listening) level = Math.Max(level, Math.Min(1, VoiceGate.Loudness(pcm) / 5000));
            List<byte[]> pass = g == null ? new List<byte[]> { pcm } : g.Push(pcm);
            Sentence q = sentence; if (q != null) { foreach (byte[] p in pass) q.Push(p); return; }
            if (live) { lock (wake) { foreach (byte[] w in wake) s.SendAudio(w); wake.Clear(); } foreach (byte[] p in pass) s.SendAudio(p); return; }
            bool first;
            lock (wake)
            {
                int had = wake.Count;
                foreach (byte[] p in pass) if (wake.Count > 0 || g == null || VoiceGate.Loudness(p) > 1) wake.Add(p); // blocked sound is pure silence
                while (wake.Count > 220) wake.RemoveAt(0);
                first = had == 0 && wake.Count > 0;
            }
            if (first && g != null) Ui(delegate { if (on && running == null) Connect(); });
        }

        void Tick()
        {
            // While phone commands are on, the laptop must not fall asleep by itself.
            if (remote != null && remote.IsPaired) N.SetThreadExecutionState(1);
            foreach (string t in reminders.Due(DateTime.UtcNow)) Remind(t);
            if (on && mic != null && mic.Error != "") { Stop(mic.Error); return; }
            // The listening model takes memory, so it leaves when nobody has spoken for a while.
            if (ear != null && job == null && Environment.TickCount - Interlocked.Read(ref earAt) > (Pc.MemoryLoad > 93 ? 2 : 20) * 60000) { Task.Run(() => { lock (earLock) if (ear != null) { ear.Dispose(); ear = null; } }); if (on && sentence != null) Set(State.Standby, "पास में हूँ, बस बोलिए"); }
            if (job == null) { Task.Run(() => { Mouth.Rest(false); ClaudeCode.Rest(Pc.MemoryLoad > 93 ? 90000 : 6 * 60000); }); }
            if (running == null) return;
            if (fromPhone && phoneDone && !acting && Environment.TickCount - phoneAt > 3000) PhoneAnswer();
            if (!acting && !fromPhone && Environment.TickCount - Interlocked.Read(ref lastVoice) > IdleMinutes * 60000) { Rest(); return; }
        }
        // A picture is sent when the owner starts to speak and after each action, not all the time: pictures use up the free limit.
        void Glance()
        {
            Session s = session;
            if (s != null && s.IsReady && !acting && Interlocked.CompareExchange(ref frameBusy, 1, 0) == 0)
                Task.Run(() => { try { s.SendFrame(Eye.Shot(true)); } catch (Exception) { } finally { Interlocked.Exchange(ref frameBusy, 0); } });
        }
        void Remind(string t)
        {
            System.Media.SystemSounds.Exclamation.Play(); tray.ShowBalloonTip(15000, "याद दिला रही हूँ", t, ToolTipIcon.Info); Say("याद दिला रही हूँ: " + t);
            Session s = session; if (s != null && s.IsReady && on) s.SendText("(समय हो गया। उन्हें एक छोटे वाक्य में यह याद दिलाओ, और कुछ मत करो: " + t + ")");
            Remote r = remote; if (r != null && r.IsPaired) Task.Run(() => r.Say("⏰ " + t));
        }

        // ---------- what the session tells us ----------
        void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Set(State s, string text) { state = s; if (text != null) Say(text); }
        void Say(string t) { caption = t; captionAt = Environment.TickCount; }
        public void Ready() { Ui(delegate { if (running != null) Set(State.Listening, on ? "सुन रही हूँ, बोलिए" : "मोबाइल से कमांड आया"); while (toSend.Count > 0 && session != null) session.SendText(toSend.Dequeue()); }); }
        public void Audio(byte[] pcm) { Speaker s = on ? speaker : null; if (s != null) { s.Play(pcm); level = Math.Max(level, Math.Min(1, VoiceGate.Loudness(pcm) / 6000)); Ui(delegate { if (state == State.Listening) Set(State.Speaking, null); }); } }
        public void Interrupted() { Speaker s = speaker; if (s != null) s.Hush(); }
        public void Heard(string t)
        {
            Interlocked.Exchange(ref lastVoice, Environment.TickCount);
            Ui(delegate { if (freshTurn) { if (gate == null) Glance(); heardText = ""; spoken = ""; freshTurn = false; } heardText += t; Say(heardText.Trim()); });
        }
        public void Said(string t) { Interlocked.Exchange(ref lastVoice, Environment.TickCount); Ui(delegate { spoken += t; if (fromPhone) { phoneSaid += t; phoneAt = Environment.TickCount; } Say(spoken.Trim()); }); }
        public void TurnDone() { Ui(delegate { freshTurn = true; spoken = ""; phoneDone = true; phoneAt = Environment.TickCount; if (running != null && !acting) Set(State.Listening, null); }); }
        public byte[] Picture(bool onlyIfChanged) { try { return Eye.Shot(onlyIfChanged); } catch (Exception) { return null; } }

        // ---------- doing things ----------
        public string Act(string name, Dictionary<string, object> a, CancellationToken stop)
        {
            if (Environment.TickCount - Interlocked.Read(ref tookAt) < 1500) return "stopped: the person is using the mouse or keyboard. Wait for a new request.";
            acting = true; Interlocked.Exchange(ref lastVoice, Environment.TickCount);
            Ui(delegate { if (Awake) Set(State.Working, null); phoneDone = false; });
            try { if (N.Locked() && name != "wifi" && name != "sleep" && name != "status" && name != "reminder" && name != "memory") return "failed: the laptop is on the lock screen or a Windows permission screen. The person must unlock it."; string done; try { done = Do(name, a, stop); } catch (OperationCanceledException) { Log.Action(name, a, "stopped"); throw; } catch (Exception e) { done = "failed: " + e.Message; } Log.Action(name, a, done); return done; }
            finally { acting = false; Ui(delegate { if (running != null) Set(State.Listening, null); }); }
        }

        const string Refused = "refused: the person said no. Do not try another way.";
        const string Hidden = "refused: this window is private (password, bank or keys). The person must do this part.";

        const string NeedsHelper = "failed: this program runs as administrator and Windows does not let Vaani touch it. Tell the person to choose \"एडमिन ऐप भी संभालो\" in Vaani's menu once.";
        const string ClaudeApp = "refused: the Claude app is in front there and Vaani never clicks or types in it. Bring the window you need to the front first (open_app, or window restore), then look again.";
        static void Browse(string url) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }

        string Do(string name, Dictionary<string, object> a, CancellationToken stop)
        {
            bool risky = Json.Str(a, "risky") == "True";
            Win front = Win.Front();
            switch (name)
            {
                case "look": return "ok";
                case "sleep": Ui(delegate { Stop("सो रही हूँ। Ctrl+Alt+Space दबाकर जगाइए"); }); return "ok";
                case "close_app":
                {
                    // "Close YouTube" means that tab, not the whole browser with all its other tabs.
                    Win b = Win.Find(Json.Str(a, "name")); string n = Json.Str(a, "name").Trim().ToLowerInvariant();
                    if (b != null && n != "" && Rules.IsBrowser(b.Process) && b.Title.ToLowerInvariant().Contains(n) && !n.Contains("chrome") && !n.Contains("edge") && !n.Contains("firefox") && !n.Contains("brave") && !n.Contains("opera"))
                    { string was = b.Title; b.Show(); Wait(400, stop); Again(b); Hand.Combo(Rules.ParseCombo("ctrl+w")); Wait(900, stop); Win now = Win.Find(n); return now != null && now.Title == was ? "still open: the tab may be asking something" : "closed the tab"; }
                }
                return Win.Close(Json.Str(a, "name"), Json.Str(a, "force") == "True");
                case "list_windows": return string.Join("\n", Win.All().Where(w => w.Title != "Program Manager").Select(w => (Rules.IsPrivate(w.Title) ? "(private window)" : w.Title) + " [" + w.Process + "]" + (w.Minimized ? " minimized" : "")).ToArray());
                case "play_youtube": { string q = Json.Str(a, "query"); if (q == "") return "failed: nothing to play"; string u = Pc.YouTube(q); Browse(u); Wait(3000, stop); return u.Contains("/watch") ? "playing the first result" : "opened the search results; click a video"; }
                case "whatsapp":
                {
                    string n = System.Text.RegularExpressions.Regex.Replace(Json.Str(a, "phone"), "[^0-9]", ""); if (n.Length == 10) n = "91" + n; if (n.Length < 11 || n.Length > 15) return "failed: the number needs a country code";
                    Browse("whatsapp://send?phone=" + n + "&text=" + Uri.EscapeDataString(Json.Str(a, "text"))); Wait(3500, stop); return "chat opened with the message written, not sent yet";
                }
                case "file": return Files.Do(Json.Str(a, "action"), Json.Str(a, "name"), Json.Str(a, "text"), Confirm);
                case "clipboard":
                {
                    string t = Json.Str(a, "text"), got = "";
                    if (Json.Str(a, "action") == "set") { if (t == "") return "failed: no text"; Invoke(new Action(delegate { Clipboard.SetText(t); })); return "copied"; }
                    Invoke(new Action(delegate { got = Clipboard.ContainsText() ? Clipboard.GetText() : ""; })); if (got == "") return "the clipboard has no text"; if (Rules.IsSecret(got)) return "refused: the clipboard looks like a password or card number"; return got.Length > 4000 ? got.Substring(0, 4000) : got;
                }
                case "level": { string k = Json.Str(a, "kind"); double by = Json.Num(a, "change", 0); return Level.Set(k, by != 0 ? (k == "volume" ? Level.Volume : Level.Brightness) + (int)by : (int)Json.Num(a, "percent", 50)); }
                case "folder": { string f; if (!Pc.Folders.TryGetValue(Json.Str(a, "name"), out f)) return "failed: unknown folder"; Process.Start("explorer.exe", f); Wait(1200, stop); return "opened"; }
                case "reminder": return reminders.Do(Json.Str(a, "action"), Json.Num(a, "minutes", double.NaN), Json.Str(a, "text"), DateTime.UtcNow);
                case "memory": return memory.Do(Json.Str(a, "action"), Json.Str(a, "text"));
                case "status": return Pc.Status();
                case "skill": return Skills.Read(Json.Str(a, "name"));
                case "settings": { string pg; if (!Pc.Pages.TryGetValue(Json.Str(a, "page"), out pg)) return "failed: unknown page"; Process.Start("ms-settings:" + pg); Wait(1500, stop); return "opened"; }
                case "screenshot": { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Vaani"); Directory.CreateDirectory(d); string f = Path.Combine(d, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".jpg"); File.WriteAllBytes(f, Eye.Shot(false)); return "saved: " + f; }
                case "think": return Brain.Think(Json.Str(a, "question"), Store.Key, Picture(false), memory.Text, stop);
                case "wifi": return Wifi.Do(Json.Str(a, "action"), Json.Str(a, "name"));
                case "system":
                {
                    string act = Json.Str(a, "action");
                    if (act == "lock") { N.LockWorkStation(); return "locked"; }
                    if (act != "restart" && act != "shutdown") return "failed: unknown action";
                    if (!Confirm(act == "restart" ? "लैपटॉप रीस्टार्ट करूँ?" : "लैपटॉप बंद करूँ?")) return Refused;
                    Process.Start(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), (act == "restart" ? "/r" : "/s") + " /t 20"); return "will happen in 20 seconds";
                }
                case "open_url":
                {
                    string url = Rules.SafeUrl(Json.Str(a, "url"));
                    if (url == null) return "failed: only http and https web addresses can be opened";
                    Browse(url); Wait(1800, stop); return "opened";
                }
                case "open_app":
                {
                    string want = Json.Str(a, "name").Trim(), title, id;
                    if (want == "") return "failed: no app name";
                    if (!Apps.Lookup(want, out title, out id)) return "not found: no installed app with that name";
                    bool shell = Rules.IsShell(want.Replace(" ", "")) || title.ToLowerInvariant().Contains("powershell") || title.ToLowerInvariant().Contains("command prompt") || title.ToLowerInvariant().Contains("terminal") || title.ToLowerInvariant().Contains("registry");
                    if (shell && !Confirm("\"" + title + "\" खोलूँ?")) return Refused;
                    Win open = Win.Find(title);
                    if (open != null) { open.Show(); Wait(500, stop); return "brought to front: " + open.Title; }
                    Apps.Launch(id); for (int i = 0; i < 20; i++) { Wait(400, stop); Win now = Win.Find(title); if (now != null) { Wait(500, stop); return "opened: " + now.Title; } } return "started " + title + ", but no window with that name is visible yet; look at the picture";
                }
                case "window":
                {
                    string act = Json.Str(a, "action");
                    if (act == "show_desktop") { Hand.Combo(new ushort[] { 0x5B, 0x44 }); Wait(500, stop); return "ok"; }
                    Win w = Win.Find(Json.Str(a, "title"));
                    if (w == null) return "not found: no open window with that title";
                    Rectangle area = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                    if (w.Admin && (act == "minimize" || act == "maximize")) { if (!Helper.Installed) return NeedsHelper; Helper.Ask(act, w.Handle); Wait(1200, stop); return "asked Windows to do it; check the picture"; }
                    if (w.Admin) return "failed: this program runs as administrator and cannot be moved";
                    switch (act)
                    {
                        case "minimize": N.ShowWindow(w.Handle, 6); break;
                        case "maximize": w.Show(); N.ShowWindow(w.Handle, 3); break;
                        case "restore": w.Show(); break;
                        case "left": w.Show(); N.ShowWindow(w.Handle, 9); N.MoveWindow(w.Handle, area.Left, area.Top, area.Width / 2, area.Height, true); break;
                        case "right": w.Show(); N.ShowWindow(w.Handle, 9); N.MoveWindow(w.Handle, area.Left + area.Width / 2, area.Top, area.Width / 2, area.Height, true); break;
                        default: return "failed: unknown window action";
                    }
                    Wait(500, stop); return "ok";
                }
            }

            // Everything below acts inside the front window.
            if (Rules.IsPrivate(front.Title)) return Hidden;
            if (Rules.IsClaudeApp(front.Process) && name != "read_window" && name != "scroll") return ClaudeApp;
            if (name == "read_window") return Names.Read(front.Handle);
            if (front.Admin) return NeedsHelper + " Closing it with close_app may still work.";
            switch (name)
            {
                case "click_name":
                {
                    Point at; string label, why;
                    if (!Names.Find(front.Handle, Json.Str(a, "name"), out at, out label, out why)) return why;
                    return Press(at.X, at.Y, "left", label, risky, front, stop);
                }
                case "click":
                {
                    Size s = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Size; int x, y;
                    if (!Rules.MapPoint(Json.Num(a, "x", -1), Json.Num(a, "y", -1), s.Width, s.Height, out x, out y)) return "failed: x and y must be from 0 to 1000";
                    return Press(x, y, Json.Str(a, "kind"), Names.At(x, y), risky, front, stop);
                }
                case "scroll":
                    Hand.Scroll(Json.Str(a, "direction") == "up", Math.Max(1, Math.Min(20, (int)Json.Num(a, "amount", 5))), stop);
                    Wait(400, stop); return "ok";
                case "type_text":
                {
                    string text = Json.Str(a, "text");
                    if (text == "" || text.Length > 5000) return "failed: text must be 1 to 5000 characters";
                    if (Names.PasswordFocused() || Rules.HasCardNumber(text)) return "refused: passwords and card numbers are typed by the person only";
                    if (Rules.IsShell(front.Process) && !Confirm("कमांड विंडो में यह लिखूँ?\n" + Short(text))) return Refused;
                    string before = Names.FocusedText(); Hand.Type(text, Again(front).Handle, stop); Wait(350, stop); string after = Names.FocusedText();
                    if (before != null && after != null && before == after) return "failed: nothing appeared. Click the text field first, then type again.";
                    return after == null ? "typed; check the picture" : "typed and checked";
                }
                case "press_keys":
                {
                    string keys = Json.Str(a, "keys"); ushort[] vk = Rules.ParseCombo(keys);
                    if (vk == null) return "failed: unknown key " + keys;
                    string why = AskAll ? Rules.RiskyKeys(keys, front.Process, front.Title) : Rules.GraveKeys(keys, front.Process, front.Title);
                    if (why != null || risky)
                        if (!Confirm((why ?? "यह कदम") + ": " + Rules.NormalizeCombo(keys) + " दबाऊँ?\n" + Short(front.Title))) return Refused;
                    Again(front); stop.ThrowIfCancellationRequested(); Hand.Combo(vk); Wait(600, stop); return "pressed";
                }
            }
            return "failed: unknown tool";
        }

        string Press(int x, int y, string kind, string label, bool risky, Win front, CancellationToken stop)
        {
            if (risky || (AskAll ? Rules.IsRiskyLabel(label) : Rules.IsGraveLabel(label)) && label.Length < 60 || Rules.IsShell(front.Process))
                if (!Confirm("\"" + (label == "" ? "इस जगह" : Short(label)) + "\" पर क्लिक करूँ?\n" + Short(front.Title))) return Refused;
            foreach (Win w in Win.All()) // the click may land on a different window than the front one
                if (!w.Minimized && w.Box.Contains(x, y)) { if (Rules.IsPrivate(w.Title)) return Hidden; if (Rules.IsClaudeApp(w.Process)) return ClaudeApp; break; }
            stop.ThrowIfCancellationRequested();
            Hand.Click(x, y, kind); Wait(700, stop);
            return "clicked" + (label == "" ? "" : ": " + Short(label));
        }
        static string Short(string s) { s = (s ?? "").Replace('\n', ' '); return s.Length > 90 ? s.Substring(0, 90) + "…" : s; }
        static void Wait(int ms, CancellationToken stop) { if (stop.WaitHandle.WaitOne(ms)) throw new OperationCanceledException(); }

        // After a question the keyboard may be elsewhere; bring the same window back or stop.
        static Win Again(Win w)
        {
            if (N.GetForegroundWindow() != w.Handle) { w.Show(); Thread.Sleep(200); }
            if (N.GetForegroundWindow() != w.Handle) throw new InvalidOperationException("the window changed; look again");
            return w;
        }

        bool Confirm(string question)
        {
            if (fromPhone && remote != null) return remote.Ask(question, running == null ? CancellationToken.None : running.Token);
            asking = true;
            try { return (bool)Invoke(new Func<bool>(delegate { using (var f = new Ask(question, dpi)) return f.ShowDialog(this) == DialogResult.Yes; })); }
            catch (Exception) { return false; }
            finally { Interlocked.Exchange(ref askedAt, Environment.TickCount); asking = false; }
        }

        static bool AskAll { get { return Store.Get("ask", "few") == "all"; } }

        // ---------- phone ----------
        void PhoneOn()
        {
            string token = Store.Secret("telegram"); if (token == "" || remote != null) return;
            long id; long.TryParse(Store.Get("phone", "0"), out id);
            var r = remote = new Remote(token, id, Remote.Api);
            r.Paired += n => Ui(delegate { Store.Set("phone", n.ToString()); Set(state, "मोबाइल जुड़ गया"); });
            r.Problem += t => Ui(delegate { if (remote == r) { remote = null; r.Dispose(); } Set(state, t); });
            r.Command += t => Ui(delegate { PhoneCommand(t); });
            r.Halt += () => Ui(delegate { toSend.Clear(); fromPhone = false; Halt("मोबाइल से रोका गया"); });
            r.Picture += () => { byte[] p = N.Locked() ? null : Picture(false); if (p == null) r.Say("लैपटॉप लॉक है, तस्वीर नहीं ले सकती।"); else r.Photo(p); };
            r.Voice += async ogg =>
            {
                if (Store.Key == "" || !UseGemini) { await r.Say("अभी वॉइस नोट नहीं सुन सकती, लिखकर भेजिए।"); return; }
                string t = ""; try { t = await r.Words(ogg, Store.Key, "https://generativelanguage.googleapis.com"); } catch (Exception) { }
                if (t == "") await r.Say("वॉइस नोट समझ नहीं आया। लिखकर भेजिए।"); else { await r.Say("सुना: " + t); Ui(delegate { PhoneCommand(t); }); }
            };
            r.Begin();
        }
        void PhoneCommand(string text)
        {
            fromPhone = true; phoneDone = false; phoneSaid = ""; phoneAt = Environment.TickCount; Interlocked.Exchange(ref lastVoice, Environment.TickCount); Interlocked.Exchange(ref tookAt, Environment.TickCount - 100000);
            Order(text);
        }
        void Order(string text)
        {
            Heard(text); if (!UseGemini || Local.Parse(text) != null) { freshTurn = true; Work(text); return; }
            Session s = session; if (s != null && s.IsReady) { Glance(); s.SendText(text); return; }
            toSend.Enqueue(text); if (running == null) Connect();
        }
        void PhoneAnswer()
        {
            fromPhone = false; string t = phoneSaid.Trim(); Remote r = remote; if (r == null) return;
            Task.Run(async () => { await r.Say(t == "" ? "हो गया।" : t); if (!N.Locked()) await r.Photo(Picture(false)); });
        }
        void PhoneSetup()
        {
            using (var f = new Entry("मोबाइल से जोड़िए", "Telegram में @BotFather खोलिए, /newbot भेजिए और जो token मिले उसे यहाँ डालिए। कमांड, जवाब और स्क्रीन की तस्वीर Telegram से होकर जाएगी।", "जोड़ो", true, dpi, "Telegram के BotFather को खोलिए", "https://t.me/BotFather"))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.Value == "") return;
                if (remote != null) { remote.Dispose(); remote = null; }
                Store.Secret("telegram", f.Value); Store.Set("phone", "0"); PhoneOn();
                MessageBox.Show(this, "अब मोबाइल पर अपने नए bot को खोलिए और यह नंबर भेजिए:\n\n" + remote.NewCode() + "\n\nयह 10 मिनट चलेगा। इसके बाद सिर्फ़ आपका मोबाइल ही कमांड दे सकेगा।", "वाणी");
            }
        }
        void Learn()
        {
            try { LoadVoice(); } catch (Exception) { Set(State.Off, "आवाज़ पहचान नहीं चली। INSTALL दोबारा चलाइए"); return; }
            using (var f = new Teach(print, dpi)) if (f.ShowDialog(this) == DialogResult.OK) { Store.Owner = f.Result; Store.Secret("voice-more", ""); Set(state, "आपकी आवाज़ याद कर ली। गोले पर क्लिक करके बोलिए"); }
        }
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static bool AutoStart
        {
            get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Vaani") != null; }
            set { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue("Vaani", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("Vaani", false); }
        }

        // ---------- looks ----------
        static GraphicsPath Round(RectangleF r, float d)
        {
            var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        void Draw(bool now)
        {
            if (!IsHandleCreated || IsDisposed) return;
            double t = clock.Elapsed.TotalSeconds, gap = state == State.Off ? 0.12 : state == State.Standby ? 0.08 : 0.04; // slower when idle, to save battery
            if (!now && t - lastDraw < gap * 0.9) return; lastDraw = t; level *= 0.86;
            bool bubble = caption != "" && (hover || state == State.Working || Environment.TickCount - captionAt < 6000);
            if (canvas == null) canvas = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent); int o = S(128); bool left = BubbleLeft;
                Orb.Draw(g, new RectangleF(left ? Width - o : 0, 0, o, o), t, level, state);
                if (bubble)
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.SmoothingMode = SmoothingMode.AntiAlias;
                    string head = state == State.Working ? "काम कर रही हूँ · रोकने के लिए Esc" : ""; float max = Width - o - S(28);
                    string text = caption; using (var f = new StringFormat { Trimming = StringTrimming.EllipsisCharacter })
                    {
                        SizeF size = g.MeasureString(text, font, new SizeF(max, S(64)), f), hs = head == "" ? SizeF.Empty : g.MeasureString(head, small);
                        float w = Math.Min(max, Math.Max(size.Width, hs.Width)) + S(22), h = size.Height + hs.Height + S(14), x = left ? Width - o - w + S(8) : o - S(8), y = (Height - h) / 2;
                        using (var p = Round(new RectangleF(x, y, w, h), S(20))) using (var b = new SolidBrush(Color.FromArgb(238, 18, 21, 32))) g.FillPath(b, p);
                        if (head != "") using (var b = new SolidBrush(Color.FromArgb(255, 176, 226))) g.DrawString(head, small, b, x + S(11), y + S(7));
                        g.DrawString(text, font, Brushes.White, new RectangleF(x + S(11), y + S(7) + hs.Height, w - S(20), size.Height + 2), f);
                    }
                }
            }
            N.Paint(Handle, canvas, Location);
        }
        Rectangle OrbBox { get { int o = S(128); return new Rectangle(BubbleLeft ? Width - o : 0, 0, o, o); } }
        protected override void OnPaint(PaintEventArgs e) { }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnMouseEnter(EventArgs e) { hover = true; }
        protected override void OnMouseLeave(EventArgs e) { hover = false; }
        protected override void OnMouseDown(MouseEventArgs e) { drag = Cursor.Position; dragging = e.Button == MouseButtons.Left; moved = false; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = Cursors.Hand; if (!dragging) return; Point c = Cursor.Position;
            if (Math.Abs(c.X - drag.X) + Math.Abs(c.Y - drag.Y) > 5 || moved) { moved = true; orbAt = new Point(orbAt.X + c.X - drag.X, orbAt.Y + c.Y - drag.Y); drag = c; Place(); Draw(true); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false; if (moved) { Store.Set("x", orbAt.X.ToString()); Store.Set("y", orbAt.Y.ToString()); return; }
            if (e.Button == MouseButtons.Right) menu.Show(Cursor.Position); else if (OrbBox.Contains(e.Location)) Toggle(); else if (Environment.TickCount - Interlocked.Read(ref refusedAt) < 12000) ItWasMe();
        }

        void BuildMenu()
        {
            menu.Items.Clear(); menu.Font = font;
            menu.Items.Add(on ? "माइक बंद करो" : "माइक चालू करो", null, delegate { Toggle(); });
            menu.Items.Add("लिखकर बताइए…", null, delegate { WriteCommand(); });
            menu.Items.Add("वाणी क्या-क्या कर सकती है", null, delegate { try { Process.Start(Here("README.txt")); } catch (Exception) { } });
            menu.Items.Add(new ToolStripSeparator());
            var v = new ToolStripMenuItem("आवाज़ चुनिए");
            if (!UseGemini)
            {
                for (int i = 0; i < 5; i++) { int n = i; v.DropDownItems.Add(new ToolStripMenuItem("आवाज़ " + (i + 1), null, delegate { SetMouth(n); }) { Checked = Who == i, Enabled = Mouth.HasNatural }); }
                v.DropDownItems.Add(new ToolStripMenuItem("Windows की आवाज़", null, delegate { SetMouth(9); }) { Checked = Who > 4 });
            }
            else for (int i = 0; i < Voices.GetLength(0); i++)
            {
                string id = Voices[i, 0];
                v.DropDownItems.Add(new ToolStripMenuItem(id + " · " + Voices[i, 1], null, delegate { Store.Set("voice", id); if (running != null) { Rest(); Say("आवाज़ बदल गई, अब बोलिए"); } }) { Checked = Store.Get("voice", "Achernar") == id });
            }
            menu.Items.Add(v);
            Switch("सिर्फ़ मेरी आवाज़ सुनो", OwnerOnly, () => { Store.Set("ownerOnly", OwnerOnly ? "no" : "yes"); if (on) Stop("सेटिंग बदल गई, गोले पर फिर क्लिक कीजिए"); });
            if (refused != null) menu.Items.Add("अभी मैं ही बोला था, पहचान सुधारो", null, delegate { ItWasMe(); });
            menu.Items.Add("मेरी आवाज़ दोबारा सिखाओ…", null, delegate { Stop(""); Learn(); });
            Switch("हेडफोन लगा है (बीच में टोक सकता हूँ)", Store.Get("headphones", "no") == "yes", () => Store.Set("headphones", Store.Get("headphones", "no") == "yes" ? "no" : "yes"));
            Switch("भेजने और पोस्ट करने से पहले भी पूछो", AskAll, () => Store.Set("ask", AskAll ? "few" : "all"));
            Switch("एडमिन ऐप भी संभालो (Task Manager जैसे)", Helper.Installed, () => { if (Helper.Installed) Say("यह पहले से चालू है"); else Task.Run(() => { bool ok = Helper.Install(); Ui(() => Say(ok ? "अब Task Manager जैसे ऐप भी बंद कर सकती हूँ" : "अनुमति नहीं मिली, इसलिए चालू नहीं हुआ")); }); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(remote != null && remote.IsPaired ? "मोबाइल जुड़ा है · बदलिए…" : "मोबाइल से जोड़िए…", null, delegate { PhoneSetup(); });
            if (remote != null) menu.Items.Add("मोबाइल हटाओ", null, delegate { remote.Dispose(); remote = null; Store.Secret("telegram", ""); Store.Set("phone", "0"); Say("मोबाइल हटा दिया"); });
            Switch("Windows के साथ चालू हो", AutoStart, () => AutoStart = !AutoStart);
            Switch("खुलते ही सुनना शुरू करो", Store.Get("autoListen", "no") == "yes", () => Store.Set("autoListen", Store.Get("autoListen", "no") == "yes" ? "no" : "yes"));
            menu.Items.Add(new ToolStripSeparator());
            bool gem = Store.Get("engine", "claude") == "gemini";
            menu.Items.Add(new ToolStripMenuItem("दिमाग़: Claude (key नहीं चाहिए)", null, delegate { Pick("claude"); }) { Checked = !gem });
            menu.Items.Add(new ToolStripMenuItem("दिमाग़: Gemini Live (key चाहिए)", null, delegate { if (Store.Key == "") AskKey(); if (Store.Key != "") Pick("gemini"); }) { Checked = gem });
            Switch("Claude ऐप को मेरे हाथ दो", hands != null, () => Hands());
            menu.Items.Add("Claude से जोड़िए…", null, delegate { JoinClaude(); });
            if (Speak.Voice == null && !Mouth.HasNatural) menu.Items.Add("बोलने के लिए हिंदी आवाज़ लगाइए…", null, delegate { Speak.Forget(); MessageBox.Show(this, "Windows की सेटिंग खुलेगी। \"Add voices\" दबाकर Hindi (India) चुनिए। लगने के बाद वाणी को बंद करके दोबारा खोलिए।", "वाणी"); Process.Start("ms-settings:speech"); });
            if (gem) menu.Items.Add("Gemini key बदलिए…", null, delegate { AskKey(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("पूरी तरह बंद (Ctrl+Alt+Q)", null, delegate { Close(); });
        }
        void Switch(string text, bool value, Action flip) { menu.Items.Add(new ToolStripMenuItem(text, null, delegate { flip(); }) { Checked = value }); }
        void SetMouth(int n)
        {
            Store.Set("mouth", n.ToString()); Say("आवाज़ बदल गई");
            Task.Run(() => { try { using (var s = new Speaker()) { s.Play(Mouth.Pcm("जी प्रशिक बॉस", n)); Thread.Sleep(300); while (s.Talking) Thread.Sleep(100); } Mouth.Prepare(n); } catch (Exception e) { Log.Line("speak: " + e.Message); } });
        }
        void Pick(string engine) { bool was = on; Stop(""); Store.Set("engine", engine); geminiFull = false; Say(engine == "gemini" ? "अब Gemini से चल रही हूँ" : "अब बिना Gemini key के चल रही हूँ"); if (was) TurnOn(); }
        void JoinClaude()
        {
            string exe = ClaudeCode.Find();
            if (exe == null)
            {
                if (MessageBox.Show(this, "इस लैपटॉप पर Claude Code नहीं मिला। यह Anthropic का अपना प्रोग्राम है और इसमें आपका Claude Pro या Max प्लान चलता है।\n\nइसकी साइट खोलूँ? उसे लगाने के बाद यही बटन दोबारा दबाइए।", "वाणी", MessageBoxButtons.YesNo) == DialogResult.Yes) Browse("https://code.claude.com/docs/en/setup");
                return;
            }
            Say("Claude को जाँच रही हूँ…");
            Task.Run(() =>
            {
                string r; try { r = ClaudeCode.Run("Reply with only the word READY. Use no tools.", Store.Get("name", "प्रशिक बॉस"), "", this, CancellationToken.None); } catch (Exception e) { Log.Line("claude: " + e.Message); r = "problem: failed"; }
                ClaudeCode.Fresh();
                Ui(delegate
                {
                    if (!r.StartsWith("problem:")) { Say("Claude जुड़ा है, अब कुछ भी कहिए"); return; } Say(ClaudeCode.Explain(r));
                    if (r == "problem: login" && MessageBox.Show(this, "Claude Code लगा है, पर उसमें लॉगिन नहीं है। उसकी अपनी विंडो खोलूँ? लॉगिन आप उसी में कीजिए, वाणी उसे नहीं देखती।", "वाणी", MessageBoxButtons.YesNo) == DialogResult.Yes) { ClaudeCode.SignIn(); Say("ब्राउज़र में अपने Claude खाते से लॉगिन कीजिए"); }
                });
            });
        }
        void WriteCommand()
        {
                        Win back = Win.Front();
            using (var f = new Entry("क्या करूँ?", "जैसे: Notepad खोलो और नमस्ते लिखो", "करो", false, dpi, "", ""))
                if (f.ShowDialog(this) == DialogResult.OK && f.Value != "")
                {
                    if (back.Handle != IntPtr.Zero && back.Title != "") back.Show();
                    if (Environment.TickCount - Interlocked.Read(ref tookAt) < 1500) Interlocked.Exchange(ref tookAt, Environment.TickCount - 100000); Order(f.Value);
                }
        }
        void AskKey()
        {
            using (var f = new Entry("अपनी Gemini key यहाँ डालिए",
                "key मुफ्त है और इसी लैपटॉप पर ताला लगाकर रखी जाती है। माइक चालू रहने पर आपकी आवाज़ और स्क्रीन Google को जाती है, और फ्री प्लान में Google उसे अपने मॉडल सुधारने में इस्तेमाल कर सकता है।", "सेव करो", true, dpi, "मुफ्त key यहाँ बनाइए: aistudio.google.com/apikey", "https://aistudio.google.com/apikey"))
                if (f.ShowDialog(this) == DialogResult.OK && f.Value != "") { Store.Key = f.Value; Set(state, "key सेव हो गई। गोले पर क्लिक कीजिए"); }
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") { N.SetProcessDPIAware(); SelfTest.Run(); return; }
            if (args.Length > 1 && args[0] == "--mcp") { Bridge.Talk(args[1], Console.OpenStandardInput(), Console.OpenStandardOutput()); return; }
            bool first;
            using (new Mutex(true, "Vaani.KK15", out first))
            {
                if (!first) return; // one Vaani at a time
                N.SetProcessDPIAware();
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Bar());
            }
        }
    }

    class Dialog : Form
    {
        protected readonly float k;
        protected int S(int v) { return (int)Math.Round(v * k); }
        protected Dialog(float dpi, int height)
        {
            k = dpi; AutoScaleMode = AutoScaleMode.None; Text = "वाणी"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; TopMost = true; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(S(460), S(height)); BackColor = Color.White; Font = new Font("Nirmala UI", 10.5f);
        }
        protected Button Add(string text, DialogResult r, int x, bool main)
        {
            var b = new Button { Text = text, DialogResult = r, Bounds = new Rectangle(S(x), ClientSize.Height - S(52), S(130), S(36)), FlatStyle = FlatStyle.Flat, BackColor = main ? Color.FromArgb(28, 100, 200) : Color.White, ForeColor = main ? Color.White : Color.FromArgb(30, 34, 44) };
            b.FlatAppearance.BorderColor = Color.FromArgb(170, 178, 192); Controls.Add(b); return b;
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); }
    }

    // Vaani waits while this is open, so she can never press the button herself. No answer means no.
    class Ask : Dialog
    {
        readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 25000 };
        public Ask(string question, float dpi) : base(dpi, 170)
        {
            Controls.Add(new Label { Text = question, Bounds = new Rectangle(S(20), S(18), S(420), S(90)), Font = new Font("Nirmala UI", 11.5f), UseMnemonic = false });
            Add("हाँ, करो", DialogResult.Yes, 166, true); Button no = Add("नहीं", DialogResult.No, 310, false);
            CancelButton = no; ActiveControl = no; t.Tick += delegate { DialogResult = DialogResult.No; }; t.Start();
        }
        protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
    }

    class Entry : Dialog
    {
        readonly TextBox box;
        public string Value { get { return box.Text.Trim(); } }
        public Entry(string title, string note, string yes, bool secret, float dpi, string linkText, string linkTo) : base(dpi, secret ? 262 : 180)
        {
            Controls.Add(new Label { Text = title, Bounds = new Rectangle(S(20), S(14), S(420), S(26)), Font = new Font("Nirmala UI", 12f, FontStyle.Bold) });
            box = new TextBox { Bounds = new Rectangle(S(20), S(46), S(420), S(30)), UseSystemPasswordChar = secret }; Controls.Add(box);
            Controls.Add(new Label { Text = note, Bounds = new Rectangle(S(20), S(82), S(420), S(secret ? 88 : 34)), ForeColor = Color.FromArgb(84, 92, 108), Font = new Font("Nirmala UI", 9f) });
            if (secret)
            {
                var link = new LinkLabel { Text = linkText, Bounds = new Rectangle(S(20), S(172), S(420), S(24)), Font = new Font("Nirmala UI", 9.5f) };
                link.LinkClicked += delegate { Process.Start(linkTo); }; Controls.Add(link);
            }
            AcceptButton = Add(yes, DialogResult.OK, 166, true); CancelButton = Add("रहने दो", DialogResult.Cancel, 310, false); ActiveControl = box;
        }
    }

    // Learns the owner's voice from five short sentences. The recording is not kept, only its number print.
    class Teach : Dialog
    {
        static readonly string[] Lines = { "वाणी, मेरा लैपटॉप खोलो और आज का काम दिखाओ", "यूट्यूब पर नया गाना चलाओ और आवाज़ थोड़ी कम करो", "नोटपैड खोलकर मेरी कल की मीटिंग का समय लिखो", "माझा लॅपटॉप चालू कर आणि मेल दाखव", "Open Chrome and search for hotels near Nagpur" };
        readonly VoicePrint print; readonly Label line, note; readonly ProgressBar bar; readonly Button go; Mic mic; int at = -1; readonly List<byte[]> talk = new List<byte[]>(); readonly List<float[]> got = new List<float[]>(); bool busy;
        public float[] Result;
        const int Need = 80000; // 2.5 seconds of real speech
        public Teach(VoicePrint print, float dpi) : base(dpi, 236)
        {
            this.print = print;
            Controls.Add(new Label { Text = "मुझे अपनी आवाज़ सिखाइए", Bounds = new Rectangle(S(20), S(14), S(420), S(26)), Font = new Font("Nirmala UI", 12f, FontStyle.Bold) });
            line = new Label { Text = "शांत जगह पर रोज़ वाली आवाज़ में 5 छोटे वाक्य पढ़ने हैं।", Bounds = new Rectangle(S(20), S(48), S(420), S(58)), Font = new Font("Nirmala UI", 12.5f) }; Controls.Add(line);
            bar = new ProgressBar { Bounds = new Rectangle(S(20), S(112), S(420), S(10)), Maximum = 100 }; Controls.Add(bar);
            note = new Label { Text = "रिकॉर्डिंग सेव नहीं होती, सिर्फ़ आवाज़ की पहचान इसी लैपटॉप पर रहती है।", Bounds = new Rectangle(S(20), S(130), S(420), S(44)), ForeColor = Color.FromArgb(84, 92, 108), Font = new Font("Nirmala UI", 9f) }; Controls.Add(note);
            go = Add("शुरू करो", DialogResult.None, 166, true); go.Click += delegate { go.Enabled = false; got.Clear(); if (mic == null) mic = new Mic(Hear); Next(0); }; CancelButton = Add("बाद में", DialogResult.Cancel, 310, false);
        }
        void Next(int i) { at = i; lock (talk) talk.Clear(); bar.Value = 0; line.Text = (i + 1) + ". " + Lines[i]; note.Text = "ज़ोर से पढ़िए। पट्टी भरने तक दोहराते रहिए।"; busy = false; }
        void Hear(byte[] c)
        {
            if (busy || VoiceGate.Loudness(c) < 320) return; int n = 0;
            lock (talk) { talk.Add(c); foreach (var b in talk) n += b.Length; }
            float[] v = null; bool full = n >= Need;
            if (full) { busy = true; byte[] all; lock (talk) all = VoiceGate.Join(talk); v = print.Of(all); }
            try { BeginInvoke(new Action(delegate { bar.Value = Math.Min(100, n * 100 / Need); if (full) Took(v); })); } catch (InvalidOperationException) { }
        }
        void Took(float[] v)
        {
            if (v != null) got.Add(v); else { Next(at); return; }
            if (at + 1 < Lines.Length) { Next(at + 1); return; }
            float[] me = VoicePrint.Average(got); double worst = 1; foreach (var g in got) worst = Math.Min(worst, VoicePrint.Match(me, g));
            if (worst < 0.55) { line.Text = "आवाज़ साफ़ नहीं मिली। शांत जगह पर दोबारा करते हैं।"; note.Text = "टीवी या पंखे का शोर कम कर दीजिए।"; go.Text = "दोबारा"; go.Enabled = true; return; }
            Result = me; DialogResult = DialogResult.OK;
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); var t = new System.Windows.Forms.Timer { Interval = 1000 }; t.Tick += delegate { if (IsDisposed) t.Dispose(); else if (mic != null && mic.Error != "") { note.Text = mic.Error; go.Enabled = true; mic.Dispose(); mic = null; } }; t.Start(); }
        protected override void Dispose(bool d) { if (d && mic != null) { busy = true; mic.Dispose(); } base.Dispose(d); }
    }
}
