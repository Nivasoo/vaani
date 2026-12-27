// Vaani - everything that touches Windows: screen, mouse, keyboard, windows, sound.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace Vaani
{
    public static class N
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public int data; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] public struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public UNION u; }
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] i, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int t, bool paint);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr t, int c, out int v, int n, out int got);
        // Windows does not let an ordinary app touch a program that runs as administrator, such as Task Manager.
        public static bool RunsAsAdmin(uint pid)
        {
            IntPtr p = OpenProcess(0x1000, false, pid), t; if (p == IntPtr.Zero) return true;
            try { if (!OpenProcessToken(p, 8, out t)) return true; try { int v, n; return GetTokenInformation(t, 20, out v, 4, out n) && v != 0; } finally { CloseHandle(t); } }
            finally { CloseHandle(p); }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileOp { public IntPtr h; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr map; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref FileOp f);
        public static bool Recycle(string path) { var f = new FileOp { func = 3, from = path + "\0\0", flags = 0x40 | 0x10 | 0x400 | 0x4 }; return SHFileOperation(ref f) == 0 && !f.aborted; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte op, flags, alpha, format; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref SIZE at, ref SIZE size, IntPtr src, ref SIZE from, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        public static void Paint(IntPtr window, Bitmap b, Point at)
        {
            IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bmp = b.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bmp);
            var pos = new SIZE { X = at.X, Y = at.Y }; var size = new SIZE { X = b.Width, Y = b.Height }; var zero = new SIZE(); var bl = new BLEND { alpha = 255, format = 1 };
            UpdateLayeredWindow(window, screen, ref pos, ref size, dc, ref zero, 0, ref bl, 2);
            SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen);
        }
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint f, bool i, uint a);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
        // True on the lock screen and on Windows' own permission screen.
        public static bool Locked() { IntPtr d = OpenInputDesktop(0, false, 0x100); if (d == IntPtr.Zero) return true; CloseDesktop(d); return false; }
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int size);
    }

    public class Win
    {
        public string Title = "", Process = "";
        public IntPtr Handle; public uint Pid;
        public Rectangle Box;
        public bool Minimized;

        public static Win Of(IntPtr h)
        {
            var w = new Win { Handle = h };
            var s = new StringBuilder(512);
            N.GetWindowText(h, s, 512);
            w.Title = s.ToString();
            uint pid; N.GetWindowThreadProcessId(h, out pid); w.Pid = pid;
            try { using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) w.Process = p.ProcessName; } catch (Exception) { }
            N.RECT r;
            if (N.DwmGetWindowAttribute(h, 9, out r, 16) != 0) N.GetWindowRect(h, out r);
            w.Box = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
            w.Minimized = N.IsIconic(h);
            return w;
        }
        public static Win Front() { return Of(N.GetForegroundWindow()); }

        // Real windows, front to back.
        public static List<Win> All()
        {
            var list = new List<Win>();
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            N.EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                if (!N.IsWindowVisible(h)) return true;
                int cloaked;
                if (N.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                uint pid; N.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                Win w = Of(h);
                if (w.Title != "") list.Add(w);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        // Titles change with the Windows language; these program names do not.
        static readonly Dictionary<string, string> Known = new Dictionary<string, string>
        { {"task manager","Taskmgr"},{"taskmanager","Taskmgr"},{"chrome","chrome"},{"google chrome","chrome"},{"edge","msedge"},{"microsoft edge","msedge"},{"notepad","Notepad"},{"calculator","CalculatorApp"},{"word","WINWORD"},{"excel","EXCEL"},{"powerpoint","POWERPNT"},{"vs code","Code"},{"registry editor","regedit"} };
        public bool Gone { get { return !N.IsWindow(Handle) || !N.IsWindowVisible(Handle); } }
        public bool Admin { get { return N.RunsAsAdmin(Pid); } }
        public bool WaitGone(int ms) { for (int i = 0; i < ms; i += 100) { if (Gone) return true; Thread.Sleep(100); } return Gone; }

        // Closes a window and tells the truth about it.
        public static string Close(string name, bool force)
        {
            Win w = Find(name); if (w == null) return "not found: no open window like \"" + name + "\"";
            if (w.Process.Equals("explorer", StringComparison.OrdinalIgnoreCase) && w.Title == "Program Manager") return "refused: that is the desktop itself";
            string label = w.Title == "" ? w.Process : w.Title;
            if (w.Admin && !N.RunsAsAdmin((uint)System.Diagnostics.Process.GetCurrentProcess().Id))
            {
                if (!Helper.Installed) return "failed: \"" + label + "\" runs as administrator and Windows does not let Vaani touch it. Tell the person to choose \"एडमिन ऐप भी संभालो\" in Vaani's menu once.";
                Helper.Ask("close", w.Handle); return w.WaitGone(6000) ? "closed: " + label : "failed: \"" + label + "\" is still open";
            }
            N.PostMessage(w.Handle, 0x10, IntPtr.Zero, IntPtr.Zero);
            if (w.WaitGone(3000)) return "closed: " + label;
            if (!force) return "still open: \"" + label + "\" is probably asking about unsaved work. Look at the screen and ask the person what to do.";
            try { using (var p = System.Diagnostics.Process.GetProcessById((int)w.Pid)) { if (Rules.IsSystem(p.ProcessName)) return "refused: Windows needs this program"; p.Kill(); p.WaitForExit(4000); } } catch (Exception e) { return "failed: " + e.Message; }
            return w.WaitGone(1500) ? "closed by force: " + label : "failed: still open";
        }

        // Opens a file and waits for the window that shows it, then brings that window to the front.
        public static Win OpenAndShow(string path, System.Threading.CancellationToken stop)
        {
            var before = new Dictionary<IntPtr, string>(); foreach (Win w in All()) before[w.Handle] = w.Title;
            string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant(); Win got = null;
            // Windows can keep the caller waiting while a slow program starts, so this happens on its own thread.
            Exception bad = null; var t = new System.Threading.Thread(() => { try { using (System.Diagnostics.Process.Start(path)) { } } catch (Exception e) { bad = e; } }) { IsBackground = true }; t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); t.Join(3000); if (bad != null) throw bad;
            for (int i = 0; i < 40 && got == null; i++)
            {
                if (stop.WaitHandle.WaitOne(400)) throw new OperationCanceledException(); string old;
                foreach (Win w in All()) if (!Rules.IsClaudeApp(w.Process) && w.Title != "" && (!before.TryGetValue(w.Handle, out old) || (old != w.Title && (Rules.IsBrowser(w.Process) || w.Title.ToLowerInvariant().Contains(name))))) { got = w; break; }
            }
            if (got == null) foreach (Win w in All()) if (!Rules.IsClaudeApp(w.Process) && w.Title.ToLowerInvariant().Contains(name)) { got = w; break; }
            if (got != null) { System.Threading.Thread.Sleep(500); got.Show(); System.Threading.Thread.Sleep(300); } return got;
        }
        public static Win Find(string text)
        {
            string t = (text ?? "").Trim().ToLowerInvariant();
            if (t == "") return Front();
            string known; if (Known.TryGetValue(t, out known)) foreach (Win w in All()) if (w.Process.Equals(known, StringComparison.OrdinalIgnoreCase)) return w;
            foreach (Win w in All())
                if (w.Title.ToLowerInvariant().Contains(t) || w.Process.ToLowerInvariant() == t.Replace(" ", "")) return w;
            return null;
        }

        public void Show()
        {
            if (N.IsIconic(Handle)) N.ShowWindow(Handle, 9);
            if (N.GetForegroundWindow() == Handle) return;
            // Windows only lets a program change the front window right after input. This key does nothing in any app; Alt would open the menu bar.
            Hand.Key(0xE8, false); Hand.Key(0xE8, true);
            N.SetForegroundWindow(Handle);
            for (int i = 0; i < 10 && N.GetForegroundWindow() != Handle; i++) Thread.Sleep(50);
        }
    }

    public static class Hand
    {
        static readonly int Size = Marshal.SizeOf(typeof(N.INPUT));
        static void Send(params N.INPUT[] i)
        {
            if (N.SendInput((uint)i.Length, i, Size) != i.Length)
                throw new InvalidOperationException("Windows refused the input. The front window may be running as administrator.");
        }
        static N.INPUT Mouse(uint flags, int x, int y, int data)
        {
            var i = new N.INPUT { type = 0 };
            i.u.mi = new N.MOUSEINPUT { dx = x, dy = y, data = data, flags = flags };
            return i;
        }
        static N.INPUT Kb(ushort vk, ushort scan, uint flags)
        {
            var i = new N.INPUT { type = 1 };
            i.u.ki = new N.KEYBDINPUT { vk = vk, scan = scan, flags = flags };
            return i;
        }
        static bool Extended(ushort vk) { return (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk >= 0xA6 && vk <= 0xB7; }
        public static void Key(ushort vk, bool up) { Send(Kb(vk, 0, (up ? 2u : 0u) | (Extended(vk) ? 1u : 0u))); }

        public static void Move(int x, int y)
        {
            Size s = Screen.PrimaryScreen.Bounds.Size;
            Send(Mouse(0x8001, (int)((x * 65535L + s.Width / 2) / Math.Max(1, s.Width - 1)), (int)((y * 65535L + s.Height / 2) / Math.Max(1, s.Height - 1)), 0));
        }
        public static void Click(int x, int y, string kind)
        {
            Move(x, y); Thread.Sleep(60);
            uint down = kind == "right" ? 8u : 2u, up = kind == "right" ? 16u : 4u;
            int times = kind == "double" ? 2 : 1;
            for (int i = 0; i < times; i++) { Send(Mouse(down, 0, 0, 0), Mouse(up, 0, 0, 0)); Thread.Sleep(50); }
        }
        public static void Scroll(bool up, int steps, CancellationToken stop)
        {
            for (int i = 0; i < steps; i++) { stop.ThrowIfCancellationRequested(); Send(Mouse(0x800, 0, 0, up ? 120 : -120)); Thread.Sleep(25); }
        }
        public static void Combo(ushort[] keys)
        {
            int down = 0;
            try { for (; down < keys.Length; down++) { Key(keys[down], false); Thread.Sleep(15); } }
            finally { while (down-- > 0) Key(keys[down], true); }
        }
        public static void Type(string text, IntPtr window, CancellationToken stop)
        {
            foreach (char c in text.Replace("\r\n", "\n").Replace('\r', '\n'))
            {
                stop.ThrowIfCancellationRequested();
                if (N.GetForegroundWindow() != window) throw new InvalidOperationException("The front window changed while typing. Look at the screen before typing again.");
                if (c == '\n') Combo(new ushort[] { 0x10, 0x0D }); // Shift+Enter: a new line that does not send a chat message
                else Send(Kb(0, c, 4), Kb(0, c, 6));
                Thread.Sleep(4);
            }
        }
    }

    public static class Eye
    {
        static ulong last;
        public static byte[] Shot(bool onlyIfChanged)
        {
            Rectangle s = Screen.PrimaryScreen.Bounds;
            double k = Math.Min(1.0, 1280.0 / Math.Max(s.Width, s.Height));
            int w = (int)(s.Width * k), h = (int)(s.Height * k);
            using (var full = new Bitmap(s.Width, s.Height, PixelFormat.Format24bppRgb))
            using (var small = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                // Read the window list before and after the picture, so a private window that is just opening is covered too.
                using (Region hide = PrivateArea())
                {
                    using (Graphics g = Graphics.FromImage(full)) g.CopyFromScreen(s.Location, Point.Empty, s.Size);
                    using (Region later = PrivateArea()) hide.Union(later);
                    using (Graphics g = Graphics.FromImage(full)) { hide.Translate(-s.X, -s.Y); g.FillRegion(Brushes.Black, hide); }
                }
                using (Graphics g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(full, 0, 0, w, h); }
                ulong now = Print(small);
                if (onlyIfChanged && now == last) return null;
                last = now;
                using (var m = new MemoryStream())
                using (var p = new EncoderParameters(1))
                {
                    p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 65L);
                    foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                        if (c.MimeType == "image/jpeg") { small.Save(m, c, p); break; }
                    return m.ToArray();
                }
            }
        }
        // The part of each private window that is actually visible.
        static Region PrivateArea()
        {
            var hide = new Region(); hide.MakeEmpty();
            using (var above = new Region())
            {
                above.MakeEmpty();
                foreach (Win w in Win.All())
                {
                    if (w.Minimized || w.Box.Width < 2) continue;
                    if (Rules.IsPrivate(w.Title)) using (var r = new Region(w.Box)) { r.Exclude(above); hide.Union(r); }
                    above.Union(w.Box);
                }
            }
            return hide;
        }
        static ulong Print(Bitmap b)
        {
            ulong x = 1469598103934665603;
            for (int j = 0; j < 54; j++) for (int i = 0; i < 96; i++)
            {
                Color c = b.GetPixel(i * b.Width / 96, j * b.Height / 54);
                x = unchecked((x ^ (ulong)((c.R >> 3 << 10) | (c.G >> 3 << 5) | (c.B >> 3))) * 1099511628211);
            }
            return x;
        }
    }

    public static class Names
    {
        static T Within<T>(int ms, Func<T> f, T fallback)
        {
            T result = fallback;
            var t = new Thread(delegate() { try { result = f(); } catch (Exception) { } }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            return t.Join(ms) ? result : fallback;
        }
        public static string At(int x, int y)
        {
            return Within(700, delegate { return AutomationElement.FromPoint(new System.Windows.Point(x, y)).Current.Name ?? ""; }, "");
        }
        static List<KeyValuePair<Point, string>> seen = new List<KeyValuePair<Point, string>>(); static IntPtr seenIn;
        // Numbered text and controls of a window; the numbers stay valid until the next read.
        public static string Read(IntPtr window)
        {
            var list = Within<List<KeyValuePair<Point, string>>>(7000, delegate
            {
                var l = new List<KeyValuePair<Point, string>>(); var ask = new CacheRequest();
                ask.Add(AutomationElement.NameProperty); ask.Add(AutomationElement.BoundingRectangleProperty); ask.Add(AutomationElement.ControlTypeProperty);
                AutomationElementCollection all;
                using (ask.Activate()) all = AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
                string before = "";
                foreach (AutomationElement e in all)
                {
                    string n = (e.Cached.Name ?? "").Trim().Replace('\n', ' '); System.Windows.Rect b = e.Cached.BoundingRectangle;
                    if (n == "" || n == before || b.IsEmpty || b.Width < 2) continue; before = n;
                    string k = (e.Cached.ControlType == null ? "" : e.Cached.ControlType.ProgrammaticName ?? "").Replace("ControlType.", "");
                    if (k == "Pane" || k == "Group" || k == "Window") continue;
                    l.Add(new KeyValuePair<Point, string>(new Point((int)(b.X + b.Width / 2), (int)(b.Y + b.Height / 2)), k + ": " + (n.Length > 160 ? n.Substring(0, 160) + "…" : n)));
                    if (l.Count == 150) break;
                }
                return l;
            }, null);
            if (list == null || list.Count == 0) return "nothing readable in this window; use the picture";
            seen = list; seenIn = window; var s = new StringBuilder();
            for (int i = 0; i < list.Count && s.Length < 7000; i++) s.Append('#').Append(i + 1).Append(' ').Append(list[i].Value).Append('\n');
            return s.ToString();
        }
        // Text of the field that has the cursor, or null when the app does not tell.
        public static string FocusedText()
        {
            return Within<string>(900, delegate
            {
                AutomationElement e = AutomationElement.FocusedElement; if (e == null || e.Current.IsPassword) return null; object p;
                if (e.TryGetCurrentPattern(ValuePattern.Pattern, out p)) return ((ValuePattern)p).Current.Value ?? "";
                if (e.TryGetCurrentPattern(TextPattern.Pattern, out p)) return ((TextPattern)p).DocumentRange.GetText(20000);
                return null;
            }, null);
        }
        public static bool PasswordFocused()
        {
            return Within(700, delegate { return AutomationElement.FocusedElement.Current.IsPassword; }, false);
        }
        // Best visible match for a name in the window. Returns false if nothing or if two are equally good.
        public static bool Find(IntPtr window, string name, out Point at, out string label, out string why)
        {
            int num; if (name.StartsWith("#") && int.TryParse(name.Substring(1), out num))
            {
                at = Point.Empty; label = ""; why = "not found: read the window again";
                if (window != seenIn || num < 1 || num > seen.Count) return false;
                at = seen[num - 1].Key; label = seen[num - 1].Value; label = label.Substring(label.IndexOf(": ") + 2); return true;
            }
            string want = name.Trim().ToLowerInvariant();
            object[] hit = Within<object[]>(5000, delegate
            {
                var root = AutomationElement.FromHandle(window);
                var ask = new CacheRequest();
                ask.Add(AutomationElement.NameProperty); ask.Add(AutomationElement.BoundingRectangleProperty); ask.Add(AutomationElement.ControlTypeProperty);
                var cond = new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.IsEnabledProperty, true));
                AutomationElementCollection all;
                using (ask.Activate()) all = root.FindAll(TreeScope.Descendants, cond);
                int best = 0; int ties = 0; System.Windows.Rect box = System.Windows.Rect.Empty; string found = "";
                foreach (AutomationElement e in all)
                {
                    string n = (e.Cached.Name ?? "").Trim(); string l = n.ToLowerInvariant();
                    System.Windows.Rect r = e.Cached.BoundingRectangle;
                    if (l == "" || r.IsEmpty || r.Width < 2 || r.Height < 2) continue;
                    int score = l == want ? 60 : l.StartsWith(want) ? 40 : l.Contains(want) ? 20 : 0;
                    if (score == 0) continue;
                    ControlType c = e.Cached.ControlType;
                    if (c == ControlType.Button || c == ControlType.Hyperlink || c == ControlType.MenuItem || c == ControlType.TabItem || c == ControlType.Edit ||
                        c == ControlType.ListItem || c == ControlType.CheckBox || c == ControlType.RadioButton || c == ControlType.ComboBox || c == ControlType.TreeItem) score += 10;
                    if (score > best) { best = score; ties = 1; box = r; found = n; }
                    else if (score == best && !box.Contains(r) && !r.Contains(box)) ties++;
                }
                return new object[] { best, ties, box, found };
            }, null);
            at = Point.Empty; label = ""; why = "not found: no control with that name. Use click with x and y.";
            if (hit == null || (int)hit[0] == 0) return false;
            label = (string)hit[3];
            if ((int)hit[1] > 1) { why = "unclear: " + hit[1] + " controls match \"" + name + "\". Use click with x and y."; return false; }
            var b = (System.Windows.Rect)hit[2];
            at = new Point((int)(b.X + b.Width / 2), (int)(b.Y + b.Height / 2));
            return true;
        }
    }

    public static class Apps
    {
        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>
        { {"chrome","google chrome"},{"edge","microsoft edge"},{"files","file explorer"},{"explorer","file explorer"},{"vs code","visual studio code"} };

        static object Call(object o, string name, BindingFlags kind, params object[] a) { return o.GetType().InvokeMember(name, kind, null, o, a); }

        // Looks through the Start menu's own list, which has both classic and Store apps.
        public static bool Lookup(string name, out string title, out string id)
        {
            string want = name.Trim().ToLowerInvariant(), t = "", d = "";
            if (Alias.ContainsKey(want)) want = Alias[want];
            var th = new Thread(delegate()
            {
                try
                {
                    object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    object items = Call(Call(shell, "NameSpace", BindingFlags.InvokeMethod, "shell:AppsFolder"), "Items", BindingFlags.InvokeMethod);
                    int n = (int)Call(items, "Count", BindingFlags.GetProperty), best = 0;
                    for (int i = 0; i < n; i++)
                    {
                        object it = Call(items, "Item", BindingFlags.InvokeMethod, i);
                        string nm = (string)Call(it, "Name", BindingFlags.GetProperty), l = nm.ToLowerInvariant();
                        int s = l == want ? 100 : l.StartsWith(want) ? 60 - Math.Min(30, l.Length - want.Length) : l.Contains(want) ? 25 : 0;
                        if (l.Contains("uninstall")) s = 0;
                        if (s > best) { best = s; t = nm; d = (string)Call(it, "Path", BindingFlags.GetProperty); }
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA); th.Start(); th.Join(8000);
            title = t; id = d;
            return id != "";
        }
        public static void Launch(string id) { Process.Start("explorer.exe", "\"shell:AppsFolder\\" + id + "\""); }
    }

    // Notices the person's own mouse and keyboard, never the input Vaani sends.
    public class Watch : IDisposable
    {
        public event Action Escape, Took;
        readonly N.HookProc mouse, keys; IntPtr hm, hk;
        int x = -1, y = -1, moved; long lastMove;
        public Watch()
        {
            mouse = OnMouse; keys = OnKeys;
            IntPtr mod = N.GetModuleHandle(null);
            hm = N.SetWindowsHookEx(14, mouse, mod, 0); hk = N.SetWindowsHookEx(13, keys, mod, 0);
        }
        public bool Works { get { return hm != IntPtr.Zero && hk != IntPtr.Zero; } }
        IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && (Marshal.ReadInt32(l, 12) & 3) == 0)
            {
                if ((int)w == 0x200)
                {
                    int nx = Marshal.ReadInt32(l, 0), ny = Marshal.ReadInt32(l, 4); long now = Environment.TickCount;
                    if (now - lastMove > 400 || x < 0) moved = 0; else moved += Math.Abs(nx - x) + Math.Abs(ny - y);
                    x = nx; y = ny; lastMove = now;
                    if (moved > 40 && Took != null) { moved = 0; Took(); }
                }
                else if (Took != null) Took();
            }
            return N.CallNextHookEx(hm, code, w, l);
        }
        IntPtr OnKeys(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && ((int)w == 0x100 || (int)w == 0x104) && (Marshal.ReadInt32(l, 8) & 0x12) == 0)
            {
                if (Marshal.ReadInt32(l, 0) == 0x1B) { if (Escape != null) Escape(); }
                else if (Took != null) Took();
            }
            return N.CallNextHookEx(hk, code, w, l);
        }
        public void Dispose() { N.UnhookWindowsHookEx(hm); N.UnhookWindowsHookEx(hk); }
    }

    static class Wave
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Format { public short tag, channels; public int rate, bytes; public short align, bits, extra; }
        [StructLayout(LayoutKind.Sequential)] public struct Header { public IntPtr data; public int length, recorded; public IntPtr user; public int flags, loops; public IntPtr next, reserved; }
        public static Format Pcm(int rate) { return new Format { tag = 1, channels = 1, rate = rate, bytes = rate * 2, align = 2, bits = 16 }; }
        public static readonly int Size = Marshal.SizeOf(typeof(Header));
        const string W = "winmm.dll";
        [DllImport(W)] public static extern int waveInOpen(out IntPtr h, int dev, ref Format f, IntPtr cb, IntPtr inst, int flags);
        [DllImport(W)] public static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport(W)] public static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport(W)] public static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport(W)] public static extern int waveInStart(IntPtr h);
        [DllImport(W)] public static extern int waveInReset(IntPtr h);
        [DllImport(W)] public static extern int waveInClose(IntPtr h);
        [DllImport(W)] public static extern int waveOutOpen(out IntPtr h, int dev, ref Format f, IntPtr cb, IntPtr inst, int flags);
        [DllImport(W)] public static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport(W)] public static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport(W)] public static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport(W)] public static extern int waveOutReset(IntPtr h);
        [DllImport(W)] public static extern int waveOutClose(IntPtr h);

        public static IntPtr Buffer(int bytes)
        {
            IntPtr p = Marshal.AllocHGlobal(Size + bytes);
            Marshal.StructureToPtr(new Header { data = p + Size, length = bytes }, p, false);
            return p;
        }
        public static Header Read(IntPtr p) { return (Header)Marshal.PtrToStructure(p, typeof(Header)); }
    }

    public class Mic : IDisposable
    {
        const int Bytes = 2560; // 80 ms at 16 kHz
        readonly Action<byte[]> heard; readonly Thread thread; volatile bool stop;
        public string Error = "";
        public Mic(Action<byte[]> heard) { this.heard = heard; thread = new Thread(Loop) { IsBackground = true }; thread.Start(); }
        void Loop()
        {
            using (var bell = new AutoResetEvent(false))
            {
                IntPtr h; var f = Wave.Pcm(16000);
                int e = Wave.waveInOpen(out h, -1, ref f, bell.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);
                if (e != 0) { Error = "माइक नहीं खुला। Settings > Privacy > Microphone में डेस्कटॉप ऐप की अनुमति देखिए।"; return; }
                var ring = new Queue<IntPtr>();
                for (int i = 0; i < 6; i++) { IntPtr b = Wave.Buffer(Bytes); Wave.waveInPrepareHeader(h, b, Wave.Size); Wave.waveInAddBuffer(h, b, Wave.Size); ring.Enqueue(b); }
                Wave.waveInStart(h);
                while (!stop)
                {
                    bell.WaitOne(200);
                    while (!stop && (Wave.Read(ring.Peek()).flags & 1) != 0)
                    {
                        IntPtr b = ring.Dequeue(); var head = Wave.Read(b);
                        var data = new byte[head.recorded]; Marshal.Copy(head.data, data, 0, data.Length);
                        Wave.waveInAddBuffer(h, b, Wave.Size); ring.Enqueue(b);
                        if (data.Length > 0) heard(data);
                    }
                }
                Wave.waveInReset(h);
                foreach (IntPtr b in ring) { Wave.waveInUnprepareHeader(h, b, Wave.Size); Marshal.FreeHGlobal(b); }
                Wave.waveInClose(h);
            }
        }
        public void Dispose() { stop = true; if (Thread.CurrentThread != thread) thread.Join(1500); }
    }

    public class Speaker : IDisposable
    {
        readonly ConcurrentQueue<byte[]> todo = new ConcurrentQueue<byte[]>();
        readonly AutoResetEvent bell = new AutoResetEvent(false);
        readonly Thread thread; volatile bool stop, clear, busy; long quietAt;
        public Speaker() { thread = new Thread(Loop) { IsBackground = true }; thread.Start(); }
        public void Play(byte[] pcm) { if (pcm.Length > 1) { busy = true; todo.Enqueue(pcm); bell.Set(); } }
        public void Hush() { byte[] x; while (todo.TryDequeue(out x)) { } clear = true; bell.Set(); }
        // Also true for a moment after the sound ends, while the room still echoes.
        public bool Talking { get { return busy || !todo.IsEmpty || Environment.TickCount - Interlocked.Read(ref quietAt) < 350; } }
        void Loop()
        {
            quietAt = Environment.TickCount - 10000;
            IntPtr h; var f = Wave.Pcm(24000);
            if (Wave.waveOutOpen(out h, -1, ref f, bell.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) h = IntPtr.Zero;
            var live = new Queue<IntPtr>();
            while (!stop)
            {
                bell.WaitOne(100);
                if (clear) { clear = false; if (h != IntPtr.Zero) Wave.waveOutReset(h); }
                byte[] pcm;
                while (todo.TryDequeue(out pcm))
                {
                    if (h == IntPtr.Zero) continue;
                    int n = pcm.Length & ~1; IntPtr b = Wave.Buffer(n);
                    Marshal.Copy(pcm, 0, b + Wave.Size, n);
                    Wave.waveOutPrepareHeader(h, b, Wave.Size); Wave.waveOutWrite(h, b, Wave.Size); live.Enqueue(b);
                }
                while (live.Count > 0 && (Wave.Read(live.Peek()).flags & 1) != 0) { IntPtr b = live.Dequeue(); Wave.waveOutUnprepareHeader(h, b, Wave.Size); Marshal.FreeHGlobal(b); }
                bool now = live.Count > 0 || !todo.IsEmpty;
                if (busy && !now) Interlocked.Exchange(ref quietAt, Environment.TickCount);
                busy = now;
            }
            if (h != IntPtr.Zero)
            {
                Wave.waveOutReset(h);
                foreach (IntPtr b in live) { Wave.waveOutUnprepareHeader(h, b, Wave.Size); Marshal.FreeHGlobal(b); }
                Wave.waveOutClose(h);
            }
        }
        public void Dispose() { stop = true; bell.Set(); thread.Join(1500); }
    }
}
