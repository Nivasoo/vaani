// Vaani - everyday commands understood on this computer, without any AI service or limit.
// Works on what the ear hears, on typed text and on phone messages, in Hindi, Marathi, English and Hinglish.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Vaani
{
    public class Step { public string Tool; public Dictionary<string, object> Args; public string Done; }

    public static class Local
    {
        static readonly string[] Tens = { "शून्य","एक","दो","तीन","चार","पांच","छह","सात","आठ","नौ","दस","ग्यारह","बारह","तेरह","चौदह","पंद्रह","सोलह","सत्रह","अठारह","उन्नीस","बीस","इक्कीस","बाईस","तेईस","चौबीस","पच्चीस","छब्बीस","सत्ताईस","अट्ठाईस","उनतीस","तीस","इकतीस","बत्तीस","तैंतीस","चौंतीस","पैंतीस","छत्तीस","सैंतीस","अड़तीस","उनतालीस","चालीस","इकतालीस","बयालीस","तैंतालीस","चवालीस","पैंतालीस","छियालीस","सैंतालीस","अड़तालीस","उनचास","पचास","इक्यावन","बावन","तिरपन","चौवन","पचपन","छप्पन","सत्तावन","अट्ठावन","उनसठ","साठ","इकसठ","बासठ","तिरसठ","चौंसठ","पैंसठ","छियासठ","सड़सठ","अड़सठ","उनहत्तर","सत्तर","इकहत्तर","बहत्तर","तिहत्तर","चौहत्तर","पचहत्तर","छिहत्तर","सतहत्तर","अठहत्तर","उन्यासी","अस्सी","इक्यासी","बयासी","तिरासी","चौरासी","पचासी","छियासी","सत्तासी","अट्ठासी","नवासी","नब्बे","इक्यानवे","बानवे","तिरानवे","चौरानवे","पंचानवे","छियानवे","सत्तानवे","अट्ठानवे","निन्यानवे","सौ" };
        static readonly Dictionary<string, int> Number = Build();
        static Dictionary<string, int> Build()
        {
            var d = new Dictionary<string, int>(); for (int i = 0; i < Tens.Length; i++) d[Clean(Tens[i])] = i;
            string[] more = { "छः=6","छे=6","पाँच=5","दहा=10","वीस=20","तीस=30","चाळीस=40","पन्नास=50","साठ=60","ऐंशी=80","नव्वद=90","शंभर=100","दोन=2","पाच=5","half=50","आधा=50","आधी=50","पूरा=100","पूरी=100","full=100","one=1","two=2","three=3","five=5","ten=10","twenty=20","thirty=30","forty=40","fifty=50","sixty=60","seventy=70","eighty=80","ninety=90","hundred=100" };
            foreach (string m in more) { int i = m.IndexOf('='); d[Clean(m.Substring(0, i))] = int.Parse(m.Substring(i + 1)); }
            return d;
        }

        // Same spelling for the same sound: no dots below, no candrabindu, no punctuation, Latin digits.
        public static string Clean(string s)
        {
            s = (s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD); var b = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '\u093C' || c == '\u200D' || c == '\u200C' || (c >= '\u0300' && c <= '\u036F')) continue;
                if (c == '\u0901') { b.Append('\u0902'); continue; }
                if (c >= '\u0966' && c <= '\u096F') { b.Append((char)('0' + c - '\u0966')); continue; }
                b.Append(char.IsLetterOrDigit(c) || (c >= '\u0900' && c <= '\u0963') ? c : ' ');
            }
            return Regex.Replace(Regex.Replace(b.ToString(), "([\u093E-\u094C])[\u093E-\u094C]+", "$1"), " +", " ").Trim();
        }

        // Rough sound of a word in Latin consonants, so that "नोट पैड", "notepad" and "note pad" are the same.
        const string Dev = "कखगघचछजझटठडढतथदधनणपफबभमयरलळवशषसहङञ", Lat = "kkggccjjttddttddnnppbbmyrllvsssxnn";
        public static string Sound(string s)
        {
            var b = new StringBuilder(); string t = Clean(s).Replace("ph", "p").Replace("sh", "s").Replace("ch", "c").Replace("th", "t").Replace("ck", "k").Replace("क्ष", "kss");
            foreach (char c in t)
            {
                char o; int i = Dev.IndexOf(c);
                if (i >= 0) o = Lat[i]; else if (c == '\u0902') o = 'n';
                else if (c >= 'a' && c <= 'z') { if ("aeiouhy".IndexOf(c) >= 0) continue; o = c == 'q' ? 'k' : c == 'w' ? 'v' : c == 'z' ? 'j' : c == 'f' ? 'p' : c; if (c == 'x') { b.Append('k'); o = 's'; } }
                else if (char.IsDigit(c)) o = c; else continue;
                if (o == 'x' || o == 'y' || o == 'h') continue; if (b.Length == 0 || b[b.Length - 1] != o) b.Append(o);
            }
            return b.ToString();
        }
        static int Distance(string a, string b)
        {
            var p = new int[b.Length + 1]; for (int j = 0; j <= b.Length; j++) p[j] = j;
            for (int i = 1; i <= a.Length; i++) { int d = p[0]; p[0] = i; for (int j = 1; j <= b.Length; j++) { int k = p[j]; p[j] = Math.Min(Math.Min(p[j] + 1, p[j - 1] + 1), d + (a[i - 1] == b[j - 1] ? 0 : 1)); d = k; } }
            return p[b.Length];
        }

        static readonly string[,] AppNames = {
            {"task manager","टास्क मैनेजर|टास्क मेनेजर|टास्क मॅनेजर"},{"notepad","नोटपैड|नोट पैड|नोटपॅड"},{"chrome","क्रोम|गूगल क्रोम|google chrome"},{"whatsapp","व्हाट्सएप|वाट्सअप|व्हाट्सऐप|वाट्सैप"},
            {"calculator","कैलकुलेटर|कॅल्क्युलेटर"},{"microsoft edge","एज|edge"},{"excel","एक्सेल"},{"word","वर्ड|ms word"},{"powerpoint","पावरपॉइंट|पावर पॉइंट"},{"file explorer","फाइल एक्सप्लोरर|फाइल मैनेजर|फाइल्स|my computer"},
            {"settings","सेटिंग|सेटिंग्स"},{"camera","कैमरा|कॅमेरा"},{"paint","पेंट"},{"telegram","टेलीग्राम|टेलिग्राम"},{"spotify","स्पॉटिफाई"},{"vlc media player","वीएलसी|vlc"},{"zoom","जूम"},{"visual studio code","वीएस कोड|vs code"},
            {"microsoft store","स्टोर|माइक्रोसॉफ्ट स्टोर"},{"photos","फोटो|फोटोज"},{"clock","घड़ी"},{"command prompt","कमांड प्रॉम्प्ट|cmd"},{"claude","क्लॉड|क्लाउड"},{"obs studio","ओबीएस"},{"android studio","एंड्रॉइड स्टूडियो"} };
        static readonly string[,] Sites = {
            {"https://www.youtube.com","यूट्यूब|youtube"},{"https://mail.google.com","जीमेल|ईमेल|मेल|gmail|email"},{"https://www.google.com","गूगल|google"},{"https://www.facebook.com","फेसबुक|facebook"},{"https://www.instagram.com","इंस्टाग्राम|इंस्टा|instagram|insta"},
            {"https://www.linkedin.com","लिंक्डइन|linkedin"},{"https://x.com","ट्विटर|twitter"},{"https://github.com","गिटहब|github"},{"https://chatgpt.com","चैट जीपीटी|चैटजीपीटी|chatgpt|chat gpt"},{"https://drive.google.com","गूगल ड्राइव|ड्राइव|google drive"},
            {"https://calendar.google.com","कैलेंडर|calendar"},{"https://www.google.com/maps","मैप|मैप्स|नक्शा|maps|google maps"},{"https://www.canva.com","कैनवा|canva"},{"https://www.nirvanabnb.com","निर्वाणा|निर्वाणा बीएनबी|nirvana bnb"},{"https://www.amazon.in","अमेजन|amazon"},{"https://www.flipkart.com","फ्लिपकार्ट|flipkart"} };

        // Finds the best known name by sound. A near miss is allowed only for longer names.
        static string Known(string[,] list, string said)
        {
            string s = Sound(said); if (s == "") return null; string best = null; int least = 99; bool tie = false;
            for (int i = 0; i < list.GetLength(0); i++) foreach (string n in (list[i, 0] + "|" + list[i, 1]).Split('|'))
            {
                if (n.StartsWith("http")) continue; if (Clean(n) == Clean(said)) return list[i, 0];
                string k = Sound(n); int d = Distance(s, k), ok = Math.Min(k.Length, s.Length) >= 5 ? 1 : 0; if (d > ok) continue;
                if (d < least) { least = d; best = list[i, 0]; tie = false; } else if (d == least && best != list[i, 0]) tie = true;
            }
            return tie ? null : best;
        }

        const string Open = "(?:खोलो|खोल ?दो|खोल ?दे|खोलना|खोल|ओपन कर ?दो|ओपन करो|चालू कर ?दो|चालू करो|स्टार्ट करो|उघडा|उघड|सुरू करा|सुरू कर|kholo|khol ?do|khol|open karo|open kar ?do|chalu karo|chalu kar ?do)";
        const string Shut = "(?:बंद कर ?दो|बंद कर ?दे|बंद करो|बंद करा|बंद करना|बंद कर|बन्द करो|बन्द कर ?दो|क्लोज करो|क्लोज कर ?दो|band kar ?do|band karo|band kar|close karo|close kar ?do)";
        const string Do = "(?: कर ?दो| कर ?दे| करो| करा| कर| ले ?लो| लो| लेना| घे| घ्या| kar ?do| karo| kar| le ?lo| lo)?";
        const string Vol = "(?:आवाज|वॉल्यूम|वाल्यूम|साउंड|volume|sound|awaz|awaaz|avaz)", Bright = "(?:रोशनी|ब्राइटनेस|ब्राईटनेस|चमक|प्रकाश|brightness|roshni)";
        const string Less = "(?:कम|कमी|धीमी|धीमा|घटा|down|less|kam|low)", More = "(?:ज्यादा|जादा|बढ़ा|बढा|बढाओ|तेज|वाढव|up|more|zyada|jyada|badha|tez|high)";

        static Step S(string done, string tool, params object[] args) { return new Step { Tool = tool, Args = Json.Obj(args), Done = done }; }
        static bool Is(string t, string p) { return Regex.IsMatch(t, "^(?:" + p + ")$"); }
        static int Num(string t)
        {
            Match m = Regex.Match(t, @"\d+"); if (m.Success && m.Length < 5) return int.Parse(m.Value);
            foreach (string w in t.Split(' ')) { int n; if (Number.TryGetValue(w, out n) && !(w == "दो" && t.IndexOf(" दो", StringComparison.Ordinal) == t.Length - 3)) return n; } return -1;
        }

        // True when the sentence starts with her name, however the ear spelled it.
        public static bool Called(string said) { string[] w = Clean(said).Split(' '); for (int i = 0; i < w.Length && i < 2; i++) { string k = Sound(w[i]); if ((k == "vn" || k == "bn") && w[i].Length >= 3) return true; } return false; }

        // Null means: not an everyday command, ask the thinker.
        public static List<Step> Parse(string said)
        {
            string raw = (said ?? "").Trim(); string t = Clean(raw);
            t = Regex.Replace(t, "^(?:(?:हे|अरे|ओ|हेलो|hey|ok|hello) )?(?:वाणी|वानी|बानी|vaani|vani)(?: जी)? ", ""); t = Regex.Replace(t, "^(?:अब|जरा|प्लीज|कृपया|please|ab|zara) ", ""); t = Regex.Replace(t, " (?:प्लीज|please|ना|जरा|यार|अभी|जल्दी)$", "");
            if (t == "" || t.Length > 160) return null;
            Step one = One(t, raw) ?? Near(t); if (one != null) return new List<Step> { one };
            foreach (string cut in new[] { " और फिर ", " और ", " फिर ", " आणि ", " aur ", " and then ", " and ", " then " })
            {
                int at = t.IndexOf(cut, StringComparison.Ordinal); if (at < 1) continue;
                string a = t.Substring(0, at), b = t.Substring(at + cut.Length);
                // "Chrome और Notepad खोलो": the verb belongs to both.
                Match v = Regex.Match(b, " (" + Open + "|" + Shut + ")$"); var left = One(a, a) ?? (v.Success ? One(a + v.Value, a) : null); var right = Parse(b);
                if (left != null && right != null) { right.Insert(0, left); return right.Count <= 4 ? right : null; }
            }
            return null;
        }

        // The ear sometimes slips on a short English word. A sentence that sounds almost exactly like one harmless command, and like no other, counts as it.
        static string Full(string s)
        {
            const string v = "ािीुूृेैोौॉॅअआइईउऊएऐओऔऑ", u = "aiiuureeooooaaiiuueeooo"; var b = new StringBuilder();
            foreach (char c in Clean(s)) { int i = Dev.IndexOf(c); char o; if (i >= 0) o = c == 'ह' ? 'h' : c == 'य' ? 'y' : Lat[i]; else if ((i = v.IndexOf(c)) >= 0) o = u[i]; else if (c == '\u0902') o = 'n'; else if (c >= 'a' && c <= 'z') o = c; else continue; if (b.Length == 0 || b[b.Length - 1] != o) b.Append(o); }
            return b.ToString();
        }
        static List<KeyValuePair<string, string>> harmless; // sound, sentence
        static Step Near(string t)
        {
            if (harmless == null)
            {
                var l = new List<KeyValuePair<string, string>>(); Action<string> add = x => l.Add(new KeyValuePair<string, string>(Full(x), x));
                foreach (string[,] a in new[] { AppNames, Sites }) for (int i = 0; i < a.GetLength(0); i++) foreach (string n in a[i, 1].Split('|')) if (n[0] > 'z') { add(n + " खोलो"); add(n + " खोल दो"); }
                foreach (string x in "स्क्रीनशॉट लो|स्क्रीनशॉट ले लो|डेस्कटॉप दिखाओ|नीचे स्क्रॉल करो|ऊपर स्क्रॉल करो|गाना रोको|नया टैब खोलो|आवाज़ कम करो|आवाज़ ज्यादा करो|आवाज़ बढ़ाओ".Split('|')) add(x); harmless = l;
            }
            // For "open something" only the name counts, or the shared word "open" would make everything look alike.
            Match m = Regex.Match(t, "^(.+?)(?: को)? " + Open + "$"); string s = Full(m.Success ? m.Groups[1].Value : t); if (s.Length < (m.Success ? 5 : 7)) return null; double best = 9, next = 9; string say = null; string act = null;
            foreach (var h in harmless)
            {
                string k0 = h.Key; if (m.Success) { if (!h.Value.EndsWith(" खोलो")) continue; k0 = Full(h.Value.Substring(0, h.Value.Length - 5)); } double d = (double)Distance(s, k0) / Math.Max(s.Length, k0.Length); if (d > 0.45) continue; Step x = One(Clean(h.Value), h.Value); if (x == null) continue; string k = x.Tool + Json.Write(x.Args);
                if (k == act) { best = Math.Min(best, d); continue; } if (d < best) { next = best; best = d; act = k; say = h.Value; } else if (d < next) next = d;
            }
            return say != null && best <= (m.Success ? 0.3 : 0.25) && next - best >= 0.08 ? One(Clean(say), say) : null;
        }

        static Step One(string t, string raw)
        {
            Match m; int n = Num(t);
            if (Is(t, "(?:रुको|रुक जाओ|रुक|बस|बस करो|थांब|थांबा|ruko|bas|stop)")) return S("", "stop");
            if (Is(t, "(?:सो जाओ|चुप|चुप हो जाओ|चुप रहो|बंद हो जाओ|माइक बंद करो|झोप|so jao|chup|chup ho jao|go to sleep|sleep)")) return S("", "sleep");
            if (Is(t, "(?:स्क्रीन ?शॉट|स्क्रीन ?शोट|screen ?shot|take a screenshot)" + Do)) return S("स्क्रीनशॉट ले लिया", "screenshot");
            if (Is(t, "(?:डेस्कटॉप|डेस्क टॉप|desktop)(?: पर जाओ| दिखाओ| दिखा दो| दाखवा| dikhao| par jao)|(?:सब|सारी|सभी) (?:विंडो |विंडोज )?(?:छोटी|मिनिमाइज)" + Do + "|show desktop")) return S("डेस्कटॉप सामने है", "window", "action", "show_desktop");
            if (Is(t, "(?:लैपटॉप|लैप ?टॉप|स्क्रीन|कंप्यूटर|लॅपटॉप|laptop|screen|computer) (?:लॉक|लॉ|lock)" + Do + "|lock the (?:laptop|screen)|(?:लॉक|lock)" + Do)) return S("लॉक कर दिया", "system", "action", "lock");
            if (Is(t, "(?:लैपटॉप|कंप्यूटर|लॅपटॉप|laptop|computer) (?:को )?(?:रीस्टार्ट|रिस्टार्ट|restart)" + Do)) return S("रीस्टार्ट हो रहा है", "system", "action", "restart");
            if (Is(t, "(?:लैपटॉप|कंप्यूटर|लॅपटॉप|laptop|computer|सिस्टम) (?:को )?(?:" + Shut + "|शट ?डाउन" + Do + "|shut ?down" + Do + ")|shut ?down")) return S("बंद हो रहा है", "system", "action", "shutdown");

            if (Regex.IsMatch(t, "^" + Vol + "(?: |$)|^(?:म्यूट|mute|unmute)"))
            {
                if (Regex.IsMatch(t, "^(?:unmute)|अनम्यूट|unmute")) return S("आवाज़ चालू है", "level", "kind", "volume", "percent", 40);
                if (Regex.IsMatch(t, "म्यूट|mute|" + Shut)) return S("आवाज़ बंद कर दी", "level", "kind", "volume", "percent", 0);
                if (n >= 0 && n <= 100) return S("आवाज़ " + n + " पर है", "level", "kind", "volume", "percent", n);
                if (Regex.IsMatch(t, Less)) return S("आवाज़ कम कर दी", "level", "kind", "volume", "change", -15);
                if (Regex.IsMatch(t, More)) return S("आवाज़ बढ़ा दी", "level", "kind", "volume", "change", 15);
                return null;
            }
            if (Regex.IsMatch(t, "^(?:स्क्रीन की )?" + Bright + "(?: |$)"))
            {
                if (n >= 0 && n <= 100) return S("रोशनी " + n + " पर है", "level", "kind", "brightness", "percent", n);
                if (Regex.IsMatch(t, Less)) return S("रोशनी कम कर दी", "level", "kind", "brightness", "change", -20);
                if (Regex.IsMatch(t, More)) return S("रोशनी बढ़ा दी", "level", "kind", "brightness", "change", 20);
                return null;
            }
            if ((m = Regex.Match(t, @"^(?:मुझे )?(.+?) (?:मिनट|मिनिट|घंटे|घंटा|तास|minute|minutes|hour|hours|min) (?:बाद|में|के बाद|नंतर|later|baad|mein) (.+?)(?: (?:की|का|के लिए|ki|ka))? (?:याद दिलाना|याद दिला देना|याद दिलाओ|याद दिला दो|आठवण कर|आठवण करून दे|yaad dilana|yaad dila dena|yaad dilao|remind me)$")).Success)
            {
                int w = Num(m.Groups[1].Value + " "); if (w <= 0) return null; if (Regex.IsMatch(t, "घंटे|घंटा|तास|hour")) w *= 60;
                return S("ठीक है, " + w + " मिनट बाद याद दिला दूँगी", "reminder", "action", "add", "minutes", w, "text", m.Groups[2].Value);
            }
            if (Is(t, "(?:बैटरी|बॅटरी|battery) (?:कितनी (?:है|बची है|बाकी है)|किती आहे|kitni hai|status)|(?:how much )?battery(?: left)?")) return S("@battery", "status");
            if (Is(t, "(?:टाइम|समय|वक्त|time) (?:क्या (?:हुआ है|हो रहा है|है)|बताओ|kya hua hai|batao)|कितने बजे हैं|कितने बजे है|कितना बजा है|किती वाजले|kitne baje hain?|what time is it|what is the time")) return S("@time", "status");
            if (Is(t, "(?:लैपटॉप|कंप्यूटर|laptop) (?:धीमा|स्लो|slow|हैंग)(?: क्यों)?(?: है| चल रहा है| हो गया है| क्यों है)*")) return S("@slow", "status");
            if (Is(t, "(?:कौन सा |कौन से )?(?:वाई ?फाई|वाईफाई|वायफाय|wi ?fi|इंटरनेट)(?: से)?(?: जुड़ा| लगा| connected)?(?: है| चल रहा है| status)+")) return S("@wifi", "wifi", "action", "status");
            if ((m = Regex.Match(t, "^(.+?) (?:वाई ?फाई|वायफाय|wi ?fi)(?: से| पर| को| ला)? (?:जोड़ो|जोड दो|जोडो|जाओ|कनेक्ट" + Do + "|लगाओ|लगा दो|connect" + Do + "|jodo)$")).Success && !Is(m.Groups[1].Value, "दूसर[ेाी]|किसी (?:और|दूसरे)|कोई और|नए|नया|dusr[aei]|another|new")) return S("@wifi", "wifi", "action", "connect", "name", m.Groups[1].Value);

            if (Is(t, "(?:नीचे|निचे|खाली|neeche|niche)(?: (?:स्क्रॉल|scroll|जाओ|करो|जा|jao))*" + Do + "|(?:स्क्रॉल|scroll) (?:डाउन|नीचे|down)" + Do + "|(?:स्क्रॉल|scroll)" + Do)) return S("", "scroll", "direction", "down", "amount", 6);
            if (Is(t, "(?:ऊपर|उपर|वर|upar)(?: (?:स्क्रॉल|scroll|जाओ|करो|जा|jao))*" + Do + "|(?:स्क्रॉल|scroll) (?:अप|ऊपर|up)" + Do)) return S("", "scroll", "direction", "up", "amount", 6);
            if (Is(t, "(?:गाना|वीडियो|म्यूजिक|music|song|video|gana)? ?(?:रोक|रोको|रोक दो|रुको|पॉज|पॉज करो|pause|pause karo|roko|rok do)|(?:गाना|वीडियो|म्यूजिक|gana|music) " + Shut)) return S("", "press_keys", "keys", "playpause");
            if (Is(t, "(?:फिर से |दोबारा )?(?:गाना |वीडियो )?(?:फिर से |दोबारा )(?:चलाओ|चालू करो)|resume")) return S("", "press_keys", "keys", "playpause");
            if (Is(t, "(?:एंटर|इंटर|enter)(?: दबाओ| मारो| दबा दो| dabao)?" + Do)) return S("", "press_keys", "keys", "enter");
            if (Is(t, "(?:पीछे|वापस|back|मागे)(?: जाओ| जा| jao)?")) return S("", "press_keys", "keys", "alt+left");
            if (Is(t, "(?:नया|नई|new|naya|नवीन) (?:टैब|टॅब|tab)(?: " + Open + ")?")) return S("", "press_keys", "keys", "ctrl+t");
            if (Is(t, "(?:यह |ये |हा |this )?(?:टैब|टॅब|tab) " + Shut + "|close (?:this |the )?tab")) return S("", "press_keys", "keys", "ctrl+w");
            if (Is(t, "(?:सेव|save)" + Do)) return S("", "press_keys", "keys", "ctrl+s");
            if (Is(t, "(?:कॉपी|copy)" + Do)) return S("", "press_keys", "keys", "ctrl+c");
            if (Is(t, "(?:पेस्ट|paste)" + Do)) return S("", "press_keys", "keys", "ctrl+v");
            if (Is(t, "(?:अनडू|अन डू|undo)" + Do)) return S("", "press_keys", "keys", "ctrl+z");
            if (Is(t, "(?:सब |सारा |पूरा )?(?:सेलेक्ट|select)(?: ऑल| all)?" + Do)) return S("", "press_keys", "keys", "ctrl+a");

            if ((m = Regex.Match(t, "^(?:यूट्यूब|youtube)(?: पर| पे| वर| par| pe| on)? (.+?) (?:चलाओ|चला दो|लगाओ|लगा दो|बजाओ|प्ले करो|लाव|लावा|chalao|chala do|lagao|play karo)$")).Success || (m = Regex.Match(t, "^((?:.+ )?(?:गाना|गाने|भजन|सॉन्ग|गाणे|गाणं|gana|gaana|song|bhajan)) (?:चलाओ|चला दो|लगाओ|लगा दो|बजाओ|सुनाओ|प्ले करो|लाव|लावा|chalao|chala do|lagao|bajao|play karo)$")).Success || (m = Regex.Match(t, "^play (.+)$")).Success)
                return S("चला रही हूँ", "play_youtube", "query", m.Groups[1].Value);
            if ((m = Regex.Match(t, "^(?:गूगल|google|इंटरनेट)(?: पर| पे| वर| par| pe)? (.+?) (?:सर्च|खोजो|ढूंढो|ढूंढ|शोध|search|khojo|dhundo)" + Do + "$")).Success || (m = Regex.Match(t, "^(.+?) (?:सर्च करो|सर्च कर दो|गूगल करो|search karo)$")).Success || (m = Regex.Match(t, "^(?:search|google)(?: for)? (.+)$")).Success)
                return S("यह रहा", "open_url", "url", "https://www.google.com/search?q=" + Uri.EscapeDataString(m.Groups[1].Value));
            if ((m = Regex.Match(raw, @"^\s*(?:लिखो|टाइप करो|लिहा|likho|type)\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)).Success) return S("लिख दिया", "type_text", "text", m.Groups[1].Value.Trim());

            // windows and apps
            if (Is(t, "(?:यह |ये |इस |ही |this )?(?:विंडो|विन्डो|विडो|window|ऐप|एप|app)(?: को)? " + Shut + "|(?:इसे|इसको|यह|ये|ise|isko) " + Shut + "|close (?:this|the window|this window)")) return S("@closed", "close_app", "name", "");
            if ((m = Regex.Match(t, "^(?:(.+?) )?(?:को )?(?:मिनिमाइज|मिनीमाइज|छोटा|छोटी|minimize|chhota|chota)" + Do + "$")).Success) return Win("minimize", m.Groups[1].Value, "छोटा कर दिया");
            if ((m = Regex.Match(t, "^(?:(.+?) )?(?:को )?(?:मैक्सिमाइज|मॅक्सिमाइज|बड़ा|बडा|बडी|फुल स्क्रीन|maximize|bada|full screen)" + Do + "$")).Success) return Win("maximize", m.Groups[1].Value, "बड़ा कर दिया");
            if ((m = Regex.Match(t, "^(.+?)(?: को| ला| ko)? (?:(?:बाएं|बायीं तरफ|लेफ्ट|डावीकडे|left)(?: में| साइड)?) (?:लगाओ|करो|कर दो|लाव|lagao|karo)$")).Success) return Win("left", m.Groups[1].Value, "बाईं तरफ लगा दिया");
            if ((m = Regex.Match(t, "^(.+?)(?: को| ला| ko)? (?:(?:दाएं|दायीं तरफ|राइट|उजवीकडे|right)(?: में| साइड)?) (?:लगाओ|करो|कर दो|लाव|lagao|karo)$")).Success) return Win("right", m.Groups[1].Value, "दाईं तरफ लगा दिया");
            if ((m = Regex.Match(t, "^(.+?)(?: को| ला| ko)? " + Shut + "$")).Success || (m = Regex.Match(t, "^(?:close|quit)(?: the)? (.+)$")).Success)
            {
                string a = Known(AppNames, m.Groups[1].Value); if (a == null) { string site = Known(Sites, m.Groups[1].Value); if (site == null) return null; a = SiteName(site); }
                return S("@closed", "close_app", "name", a);
            }
            if ((m = Regex.Match(t, "^(.+?)(?: को| ला| ko)? " + Open + "$")).Success || (m = Regex.Match(t, "^(?:open|start|launch|ओपन)(?: the)? (.+)$")).Success)
            {
                string w = m.Groups[1].Value; string site = Known(Sites, w), a = Known(AppNames, w);
                if (a != null && (site == null || a != "chrome")) return S("खोल दिया", "open_app", "name", a); if (site != null) return S("खोल दिया", "open_url", "url", site);
                if (Is(w, "(?:डाउनलोड|डाउनलोड्स|downloads?)(?: फोल्डर| folder)?")) return S("खोल दिया", "folder", "name", "downloads"); if (Is(w, "(?:डॉक्यूमेंट|डॉक्यूमेंट्स|documents?)(?: फोल्डर| folder)?")) return S("खोल दिया", "folder", "name", "documents");
                return Regex.IsMatch(w, "^[a-z0-9 ]{3,30}$") ? S("खोल दिया", "open_app", "name", w) : null;
            }
            return null;
        }
        static Step Win(string action, string who, string done)
        {
            who = Regex.Replace(who, "^(?:यह|ये|इस|this|the|इसको|इसे)(?: विंडो| window)?$|^(?:विंडो|window)$", ""); string a = ""; if (who != "") { a = Known(AppNames, who); if (a == null) return null; }
            return S(done, "window", "action", action, "title", a);
        }
        static string SiteName(string url) { return url.Contains("youtube") ? "youtube" : url.Contains("mail.google") ? "gmail" : new Uri(url).Host.Replace("www.", "").Split('.')[0]; }

        public static bool Failed(string r) { return r.StartsWith("failed") || r.StartsWith("not found") || r.StartsWith("still open") || r.StartsWith("refused") || r.StartsWith("stopped") || r.StartsWith("unclear"); }
        // One short sentence for the person about what a step gave.
        public static string Reply(Step s, string result)
        {
            Match m;
            if (Failed(result))
            {
                if (result.StartsWith("stopped")) return ""; if (result.Contains("said no")) return "ठीक है, नहीं किया"; if (result.StartsWith("still open")) return "बंद नहीं हुआ, शायद सेव करने का पूछ रहा है";
                if (result.Contains("administrator")) return "यह एडमिन वाला ऐप है। मेनू में एडमिन ऐप भी संभालो चालू कीजिए"; if (result.Contains("lock screen")) return "लैपटॉप लॉक है"; if (result.Contains("private")) return "यह निजी विंडो है, इसे आप ही कीजिए";
                if (s.Tool == "close_app") return "वह खुला नहीं है"; if (s.Tool == "open_app") return "यह ऐप नहीं मिला"; if (s.Tool == "wifi") return result.Contains("Went back") ? "वहाँ इंटरनेट नहीं था, पुराने वाई-फाई पर लौट आई" : "वह वाई-फाई सेव किए हुए नेटवर्क में नहीं मिला"; return "यह नहीं हो पाया";
            }
            switch (s.Done)
            {
                case "@closed": return "बंद कर दिया";
                case "@battery": m = Regex.Match(result, @"battery (\d+)% (not )?"); return m.Success ? "बैटरी " + m.Groups[1].Value + " प्रतिशत है" + (m.Groups[2].Success ? "" : ", चार्ज हो रही है") : "पता नहीं चला";
                case "@time": return DateTime.Now.Hour % 12 == 0 ? "12 बजकर " + DateTime.Now.Minute + " मिनट हुए हैं" : DateTime.Now.Hour % 12 + " बजकर " + DateTime.Now.Minute + " मिनट हुए हैं";
                case "@slow": m = Regex.Match(result, @"memory (\d+)%.*most memory: (.+?) (\d+) MB, (.+?) (\d+) MB"); return m.Success ? "मेमोरी " + m.Groups[1].Value + " प्रतिशत भरी है। सबसे ज्यादा " + m.Groups[2].Value + " और " + m.Groups[4].Value + " ले रहे हैं" : "पता नहीं चला";
                case "@wifi": m = Regex.Match(result, @"connected to:? ([^;]+)"); return m.Success ? (m.Groups[1].Value == "none" ? "वाई-फाई से नहीं जुड़ा है" : m.Groups[1].Value + " से जुड़ा है") : "पता नहीं चला";
            }
            return s.Done;
        }
    }
}
