// Vaani - the turning orb. Pure drawing, no Windows calls.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Vaani
{
    public enum State { Off, Standby, Joining, Listening, Working, Speaking }

    public static class Orb
    {
        const int Count = 190;
        static readonly double[] X = new double[Count], Y = new double[Count], Z = new double[Count];
        static Orb() { for (int i = 0; i < Count; i++) { double y = 1 - 2 * (i + 0.5) / Count, r = Math.Sqrt(1 - y * y), a = i * 2.399963229728653; X[i] = Math.Cos(a) * r; Y[i] = y; Z[i] = Math.Sin(a) * r; } }

        static Color Mix(Color a, Color b, double t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        public static void Colors(State s, out Color near, out Color far)
        {
            switch (s)
            {
                case State.Listening: near = Color.FromArgb(120, 255, 214); far = Color.FromArgb(0, 128, 140); break;
                case State.Speaking: near = Color.FromArgb(255, 214, 120); far = Color.FromArgb(214, 84, 40); break;
                case State.Working: near = Color.FromArgb(255, 160, 220); far = Color.FromArgb(128, 50, 200); break;
                case State.Joining: near = Color.FromArgb(190, 210, 255); far = Color.FromArgb(70, 90, 180); break;
                case State.Standby: near = Color.FromArgb(130, 200, 230); far = Color.FromArgb(30, 80, 130); break;
                default: near = Color.FromArgb(150, 158, 178); far = Color.FromArgb(70, 76, 96); break;
            }
        }

        // t: seconds; level: 0 to 1, how loud the voice is right now.
        public static void Draw(Graphics g, RectangleF box, double t, double level, State state)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color near, far; Colors(state, out near, out far);
            float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2, half = box.Width / 2;
            double speed = state == State.Off ? 0.25 : state == State.Standby ? 0.45 : state == State.Working ? 2.4 : 0.9;
            double breath = 1 + 0.025 * Math.Sin(t * 1.7), size = half * 0.62 * breath * (1 + 0.16 * level);

            using (var p = new GraphicsPath())
            {
                p.AddEllipse(box);
                using (var b = new PathGradientBrush(p)) { b.CenterPoint = new PointF(cx, cy); b.CenterColor = Color.FromArgb((int)(state == State.Off ? 60 : 120 + 90 * level), far); b.SurroundColors = new[] { Color.FromArgb(0, far) }; g.FillPath(b, p); }
            }
            float d = (float)(size * 1.06);
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(cx - d, cy - d, 2 * d, 2 * d);
                using (var b = new PathGradientBrush(p)) { b.CenterPoint = new PointF(cx - d * 0.3f, cy - d * 0.35f); b.CenterColor = Color.FromArgb(235, Mix(Color.FromArgb(18, 22, 36), far, 0.55)); b.SurroundColors = new[] { Color.FromArgb(235, 10, 13, 24) }; g.FillPath(b, p); }
            }
            double ay = t * speed, sy = Math.Sin(ay), cyy = Math.Cos(ay), sx = Math.Sin(0.42), cxx = Math.Cos(0.42);
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < Count; i++)
            {
                double x = X[i] * cyy + Z[i] * sy, z = -X[i] * sy + Z[i] * cyy, y = Y[i] * cxx - z * sx; z = Y[i] * sx + z * cxx;
                if ((z > 0) != (pass == 1)) continue; // far side first
                double wave = 1 + level * 0.22 * Math.Sin(6 * Y[i] + t * 9 + i * 0.05), k = (z + 1) / 2, q = half / 60.0;
                float r = (float)((0.55 + 1.15 * k) * q * (1 + 0.5 * level)), px = (float)(cx + x * size * wave), py = (float)(cy + y * size * wave);
                using (var b = new SolidBrush(Color.FromArgb((int)(50 + 205 * k), Mix(far, near, k)))) g.FillEllipse(b, px - r, py - r, 2 * r, 2 * r);
            }
            if (state == State.Off) return;
            for (int i = 0; i < 2; i++)
            {
                double turn = t * speed * 57 * (i == 0 ? 1 : -0.7); float rx = half * (0.80f + 0.05f * i), ry = rx * (0.30f + 0.08f * i);
                GraphicsState keep = g.Save(); g.TranslateTransform(cx, cy); g.RotateTransform(i == 0 ? -24 : 38);
                using (var pen = new Pen(Color.FromArgb(state == State.Standby ? 90 : 190, near), Math.Max(1f, half / 48f)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, -rx, -ry, 2 * rx, 2 * ry, (float)(turn % 360), state == State.Working ? 210 : 120);
                g.Restore(keep);
            }
        }
    }
}
