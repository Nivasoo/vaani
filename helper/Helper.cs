// Vaani Helper - runs as administrator for a moment and can do exactly three things to one visible window:
// close it, minimize it or maximize it. It cannot type, click, run programs or read files other than its request.
// It lives in Program Files, where only an administrator can replace it.
using System;
using System.IO;
using System.Runtime.InteropServices;

[assembly: System.Reflection.AssemblyTitle("Vaani Helper")]
static class VaaniHelper
{
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    static int Main()
    {
        try
        {
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vaani", "helper.request");
            var info = new FileInfo(f); if (!info.Exists || info.Length > 100 || (DateTime.UtcNow - info.LastWriteTimeUtc).TotalSeconds > 30) return 1;
            string[] p = File.ReadAllText(f).Split(' '); long n; if (p.Length != 2 || !long.TryParse(p[1], out n)) return 1;
            var h = new IntPtr(n); if (!IsWindow(h) || !IsWindowVisible(h)) return 2;
            if (p[0] == "close") PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
            else if (p[0] == "minimize") ShowWindow(h, 6);
            else if (p[0] == "maximize") ShowWindow(h, 3);
            else return 1;
            return 0;
        }
        catch (Exception) { return 3; }
    }
}
