// Draws the Symbiote Cursor animations.
// The ooze has several original forms. Every form is an outline of N points that
// starts at the cursor tip, so any form can morph smoothly into any other, and
// the tip (the click hotspot) never moves.
//
// Output:
//   trans-<from>-<to>.ani   16 frames x 50 ms   one form morphing into another
//   idle-<form>.ani         24 frames, looping  a form holding its shape and writhing
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class SymbioteGen
{
    const int S = 64;          // canvas size (Windows scales to the user's cursor size)
    const int N = 200;         // outline samples
    public const int RateJiffies = 3; // 3/60 s = 50 ms per frame
    const int TransFrames = 16, IdleFrames = 24, IdleRate = 5;
    static readonly PointF Hot = new PointF(3, 3);
    const float PI = (float)Math.PI;

    // The order Alt+C cycles through. "arrow" is the normal cursor at both ends.
    public static readonly string[] Cycle = { "creature", "claw", "crawler", "blade" };

    // ---------- helpers ----------
    static float SS(float a, float b, float x) { float t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
    static float Bump(float x, float c, float w) { float d = (x - c) / w; return (float)Math.Exp(-d * d); }
    static float Dist(PointF a, PointF b) { float dx = a.X - b.X, dy = a.Y - b.Y; return (float)Math.Sqrt(dx * dx + dy * dy); }
    static PointF Lerp(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

    static PointF[] Resample(List<PointF> poly, int n)
    {
        var pts = new List<PointF>(poly); pts.Add(poly[0]);
        var seg = new float[pts.Count - 1]; float total = 0;
        for (int i = 0; i < seg.Length; i++) { seg[i] = Dist(pts[i], pts[i + 1]); total += seg[i]; }
        var res = new PointF[n]; int j = 0; float acc = 0;
        for (int k = 0; k < n; k++)
        {
            float target = total * k / n;
            while (j < seg.Length - 1 && acc + seg[j] < target) { acc += seg[j]; j++; }
            float f = seg[j] > 0 ? (target - acc) / seg[j] : 0;
            res[k] = Lerp(pts[j], pts[j + 1], f);
        }
        return res;
    }

    // Outline from x,y pairs. Start at the tip, go down the left side first.
    static PointF[] Poly(params float[] xy)
    {
        var l = new List<PointF>();
        for (int i = 0; i < xy.Length; i += 2) l.Add(new PointF(xy[i], xy[i + 1]));
        return Resample(l, N);
    }

    static float SignedArea(PointF[] p)
    {
        float a = 0;
        for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; a += p[i].X * q.Y - q.X * p[i].Y; }
        return a;
    }

    // ---------- forms ----------
    class Form
    {
        public string Name;
        public PointF[] Pts;
        public bool IsArrow;
        public float Tend = 0.35f;                 // how much it writhes while idle
        public Action<Graphics, float, float> Deco; // (graphics, alpha 0..1, phase)
    }

    static readonly Dictionary<string, Form> Forms = BuildForms();

    static Dictionary<string, Form> BuildForms()
    {
        var d = new Dictionary<string, Form>();

        // normal arrow
        var arrow = new List<PointF>();
        float[,] a = { { 0, 0 }, { 0, 17 }, { 4, 13 }, { 7, 20 }, { 9.3f, 19 }, { 6.4f, 12.3f }, { 12, 12.3f } };
        for (int i = 0; i < a.GetLength(0); i++) arrow.Add(new PointF(Hot.X + a[i, 0] * 2.2f, Hot.Y + a[i, 1] * 2.2f));
        d["arrow"] = new Form { Name = "arrow", Pts = Resample(arrow, N), IsArrow = true, Tend = 0 };

        // creature: a teardrop head with three glowing eyes
        var headC = new PointF(27, 33);
        d["creature"] = new Form { Name = "creature", Pts = Teardrop(headC, 19), Deco = (g, al, ph) => CreatureEyes(g, al, headC) };

        // claw: three talons, the middle one is the tip, with one eye on the back of the hand
        d["claw"] = new Form
        {
            Name = "claw", Tend = 0.28f,
            Pts = Poly(3, 3, 8, 13, 16, 22, 20, 26, 12, 28, 5, 31, 14, 35, 21, 38, 22, 46, 28, 53, 38, 57, 48, 53, 54, 44,
                       53, 34, 47, 26, 40, 20, 33, 12, 27, 5, 28, 13, 26, 19, 22, 19, 13, 9),
            Deco = (g, al, ph) => ClawEye(g, al, ph)
        };

        // crawler: a round body on pointed legs, the front leg is the tip, with a cluster of small eyes
        var bodyC = new PointF(31, 37);
        d["crawler"] = new Form { Name = "crawler", Tend = 0.22f, Pts = Crawler(bodyC, 12), Deco = (g, al, ph) => CrawlerEyes(g, al, bodyC) };

        // blade: a long serrated blade with a glowing vein
        d["blade"] = new Form
        {
            Name = "blade", Tend = 0.25f,
            Pts = Poly(3, 3, 6, 16, 10, 28, 16, 39, 24, 48, 33, 55, 42, 59, 48, 60, 53, 56,
                       48, 50, 44, 48, 42, 41, 37, 40, 35, 33, 30, 32, 27, 25, 22, 24, 19, 17, 14, 16, 11, 9),
            Deco = (g, al, ph) => BladeVein(g, al, ph)
        };
        return d;
    }

    static PointF[] Teardrop(PointF c, float R)
    {
        double dx = Hot.X - c.X, dy = Hot.Y - c.Y, dd = Math.Sqrt(dx * dx + dy * dy);
        double beta = Math.Atan2(dy, dx), delta = Math.Acos(R / dd);
        var arc = new List<PointF>();
        double a0 = beta + delta, a1 = beta - delta + 2 * Math.PI;
        for (int i = 0; i <= 80; i++)
        {
            double ang = a0 + (a1 - a0) * i / 80.0;
            double r = R * (1 + 0.08 * Math.Sin(2 * (ang - beta)));
            arc.Add(new PointF((float)(c.X + r * Math.Cos(ang)), (float)(c.Y + r * Math.Sin(ang))));
        }
        arc.Reverse();
        var l = new List<PointF> { Hot }; l.AddRange(arc);
        return Resample(l, N);
    }

    static PointF[] Crawler(PointF c, float R)
    {
        double a0 = Math.Atan2(Hot.Y - c.Y, Hot.X - c.X);
        double reach = Dist(Hot, c) - R;
        // legs: angle offset (deg), length, half-width (rad)
        double[,] legs = { { 0, reach, 0.13 }, { 52, 15, 0.16 }, { -52, 15, 0.16 }, { 98, 14, 0.15 }, { -98, 14, 0.15 }, { 145, 12, 0.15 }, { -145, 12, 0.15 } };
        var l = new List<PointF>();
        int M = 720;
        for (int i = 0; i < M; i++)
        {
            double ang = a0 - 2 * Math.PI * i / M; // decreasing angle = down the left side first
            double r = R * (1 + 0.05 * Math.Sin(3 * ang));
            for (int j = 0; j < legs.GetLength(0); j++)
            {
                double da = Math.IEEERemainder(ang - (a0 + legs[j, 0] * Math.PI / 180), 2 * Math.PI);
                double f = Math.Max(0, 1 - Math.Abs(da) / legs[j, 2]);
                r += legs[j, 1] * f * f * (3 - 2 * f) * (j == 0 ? 1 : 1);
            }
            l.Add(new PointF((float)(c.X + r * Math.Cos(ang)), (float)(c.Y + r * Math.Sin(ang))));
        }
        l[0] = Hot;
        return Resample(l, N);
    }

    // ---------- decorations ----------
    static readonly Color Glow = Color.FromArgb(57, 255, 106);
    static readonly Color Pupil = Color.FromArgb(6, 30, 12);

    static void Eye(Graphics g, float x, float y, float hw, float hh, float a)
    {
        using (var halo = new SolidBrush(Color.FromArgb((int)(70 * a), Glow)))
            g.FillEllipse(halo, x - hw - 2.5f, y - hh - 2.5f, 2 * hw + 5, 2 * hh + 5);
        using (var eb = new SolidBrush(Color.FromArgb((int)(255 * a), Glow)))
            g.FillEllipse(eb, x - hw, y - hh, 2 * hw, 2 * hh);
        using (var pb = new SolidBrush(Color.FromArgb((int)(255 * a), Pupil)))
            g.FillEllipse(pb, x - hw * 0.28f, y - hh * 0.8f, hw * 0.56f, hh * 1.6f);
    }

    // rotate the drawing so "up" points from c toward the cursor tip
    static GraphicsState FaceFrame(Graphics g, PointF c, float scale)
    {
        float ux = Hot.X - c.X, uy = Hot.Y - c.Y, ul = (float)Math.Sqrt(ux * ux + uy * uy);
        ux /= ul; uy /= ul;
        var st = g.Save();
        g.Transform = new Matrix(-uy, ux, -ux, -uy, c.X, c.Y);
        g.ScaleTransform(scale, scale);
        return st;
    }

    static void CreatureEyes(Graphics g, float a, PointF c)
    {
        var st = FaceFrame(g, c, 0.6f + 0.4f * a);
        float open = SS(0.15f, 1f, a);
        float[,] e = { { 0, -4, 3.2f, 9f }, { -9, 1, 2.2f, 5.5f }, { 9, 1, 2.2f, 5.5f } };
        for (int i = 0; i < 3; i++) Eye(g, e[i, 0], e[i, 1], e[i, 2], e[i, 3] * open + 0.6f, a);
        g.Restore(st);
    }

    static void ClawEye(Graphics g, float a, float ph)
    {
        var c = new PointF(38, 42);
        var st = FaceFrame(g, c, 0.6f + 0.4f * a);
        float open = SS(0.15f, 1f, a);
        Eye(g, 0, 0, 3.6f, 7.5f * open + 0.6f, a);
        g.Restore(st);
        // glowing knuckle veins running up the talons
        using (var p = new Pen(Color.FromArgb((int)(150 * a), Glow), 1.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawCurve(p, new[] { new PointF(33, 37), new PointF(22, 26), new PointF(12, 14) });
            g.DrawCurve(p, new[] { new PointF(31, 43), new PointF(21, 36), new PointF(12, 31) });
            g.DrawCurve(p, new[] { new PointF(40, 35), new PointF(34, 22), new PointF(29, 11) });
        }
    }

    static void CrawlerEyes(Graphics g, float a, PointF c)
    {
        var st = FaceFrame(g, c, 0.6f + 0.4f * a);
        float open = SS(0.15f, 1f, a);
        float[,] e = { { -3.6f, -4, 2.4f, 3.4f }, { 3.6f, -4, 2.4f, 3.4f }, { -6.5f, 1.5f, 1.5f, 2.2f }, { 6.5f, 1.5f, 1.5f, 2.2f } };
        for (int i = 0; i < 4; i++) Eye(g, e[i, 0], e[i, 1], e[i, 2], e[i, 3] * open + 0.4f, a);
        g.Restore(st);
    }

    static void BladeVein(Graphics g, float a, float ph)
    {
        float pulse = 0.75f + 0.25f * (float)Math.Sin(ph * 2);
        var vein = new[] { new PointF(7, 9), new PointF(13, 24), new PointF(22, 38), new PointF(34, 50), new PointF(46, 56) };
        using (var halo = new Pen(Color.FromArgb((int)(60 * a * pulse), Glow), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawCurve(halo, vein);
        using (var p = new Pen(Color.FromArgb((int)(255 * a * pulse), Glow), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawCurve(p, vein);
    }

    // ---------- rendering ----------
    // Spikes (s position on outline, height, width, speed, phase)
    static readonly float[,] Spikes = {
        {0.18f, 9, 0.020f, 9, 0.0f}, {0.30f, 13, 0.024f, 7, 1.3f}, {0.41f, 7, 0.016f, 11, 2.1f},
        {0.52f, 12, 0.022f, 8, 0.7f}, {0.63f, 8, 0.018f, 10, 2.8f}, {0.74f, 11, 0.022f, 7, 1.9f},
        {0.85f, 6, 0.016f, 12, 0.4f}
    };
    // Free tendrils (s anchor, length, curl, speed, phase)
    static readonly float[,] Strands = {
        {0.24f, 15, 1.0f, 10, 0.5f}, {0.47f, 13, -1.2f, 8, 2.0f}, {0.58f, 16, 1.4f, 9, 1.1f},
        {0.79f, 12, -1.0f, 11, 2.7f}, {0.36f, 10, 0.8f, 12, 3.3f}
    };

    static Bitmap Render(PointF[] basePts, float ooze, float tend, float ph, Action<Graphics> deco)
    {
        float sign = Math.Sign(SignedArea(basePts));
        var body = new PointF[N]; var normals = new PointF[N];
        for (int k = 0; k < N; k++)
        {
            var a = basePts[(k + N - 1) % N]; var b = basePts[(k + 1) % N];
            float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy) + 1e-4f;
            var nrm = new PointF(dy / len * sign, -dx / len * sign); normals[k] = nrm;
            float s = k / (float)N;
            float mask = SS(0.0f, 0.10f, s) * SS(0.0f, 0.10f, 1 - s); // keep the tip (hotspot) still
            float disp = 1.3f * (float)Math.Sin(s * 47 + ph * 3) * Math.Min(1, tend);
            for (int j = 0; j < Spikes.GetLength(0); j++)
            {
                float ds = Math.Abs(s - Spikes[j, 0]); ds = Math.Min(ds, 1 - ds);
                float gg = (float)Math.Exp(-(ds / Spikes[j, 2]) * (ds / Spikes[j, 2]));
                float wob = 0.55f + 0.45f * (float)Math.Sin(ph * Spikes[j, 3] * 0.5f + Spikes[j, 4]);
                disp += tend * Spikes[j, 1] * gg * wob * 0.8f;
            }
            disp *= mask;
            body[k] = new PointF(basePts[k].X + nrm.X * disp, basePts[k].Y + nrm.Y * disp);
        }

        var strands = new List<PointF[]>();
        if (tend > 0.05f)
        {
            for (int j = 0; j < Strands.GetLength(0); j++)
            {
                int k = (int)(Strands[j, 0] * N);
                var n0 = normals[k]; var p0 = body[k];
                float L = Strands[j, 1] * tend * (0.7f + 0.3f * (float)Math.Sin(ph * 2 + Strands[j, 4]));
                var pts = new PointF[12];
                for (int i = 0; i < 12; i++)
                {
                    float u = i / 11f;
                    float curl = Strands[j, 2] * u * u * 1.4f + 0.5f * (float)Math.Sin(u * 4 + ph * Strands[j, 3] * 0.4f + Strands[j, 4]);
                    float cx = (float)(n0.X * Math.Cos(curl) - n0.Y * Math.Sin(curl));
                    float cy = (float)(n0.X * Math.Sin(curl) + n0.Y * Math.Cos(curl));
                    p0 = i == 0 ? body[k] : new PointF(p0.X + cx * L / 11f, p0.Y + cy * L / 11f);
                    pts[i] = p0;
                }
                strands.Add(pts);
            }
        }

        var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var bodyPath = new GraphicsPath(); bodyPath.AddPolygon(body);
            var oozeClip = new GraphicsPath();
            float r = ooze * 80;
            oozeClip.AddEllipse(14 - r, 40 - r, 2 * r, 2 * r);
            var white = Color.FromArgb(235, 240, 255);
            var black = Color.FromArgb(10, 10, 16);

            // 1) outline layer: black around the white arrow, white around the ooze
            using (var pb = new Pen(Color.Black, 3.2f) { LineJoin = LineJoin.Round }) g.DrawPath(pb, bodyPath);
            if (ooze > 0)
            {
                g.SetClip(oozeClip);
                using (var pw = new Pen(white, 3.2f) { LineJoin = LineJoin.Round }) g.DrawPath(pw, bodyPath);
                g.ResetClip();
            }
            foreach (var st in strands) DrawStrand(g, st, white, 2.2f);

            // 2) fill layer
            g.FillPath(Brushes.White, bodyPath);
            if (ooze > 0)
            {
                g.SetClip(oozeClip);
                using (var bb = new SolidBrush(black)) g.FillPath(bb, bodyPath);
                g.ResetClip();
            }
            foreach (var st in strands) DrawStrand(g, st, black, 0);

            // 3) glossy sheen
            if (ooze > 0.3f)
            {
                var sheen = new List<PointF>();
                for (int k = (int)(0.06f * N); k < (int)(0.30f * N); k++)
                    sheen.Add(new PointF(body[k].X - normals[k].X * 3.2f, body[k].Y - normals[k].Y * 3.2f));
                using (var ps = new Pen(Color.FromArgb((int)(110 * ooze), 120, 140, 190), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawCurve(ps, sheen.ToArray());
            }

            // 4) eyes / veins
            if (deco != null) deco(g);
        }
        return bmp;
    }

    static void DrawStrand(Graphics g, PointF[] pts, Color c, float extra)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            float u = i / (float)(pts.Length - 1);
            using (var p = new Pen(c, 4.2f * (1 - u) + 0.9f + extra) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(p, pts[i], pts[i + 1]);
        }
    }

    // One frame of form A morphing into form B, u from 0 to 1.
    static Bitmap TransFrame(Form A, Form B, float u)
    {
        float m, ooze;
        if (A.IsArrow) { m = SS(0.24f, 0.76f, u); ooze = SS(0f, 0.32f, u); }        // ooze swallows the arrow first
        else if (B.IsArrow) { m = SS(0.32f, 0.84f, u); ooze = 1 - SS(0.72f, 1f, u); } // ooze leaves last
        else { m = SS(0.15f, 0.85f, u); ooze = 1; }
        var pts = new PointF[N];
        for (int k = 0; k < N; k++) pts[k] = Lerp(A.Pts[k], B.Pts[k], m);
        float tend = Math.Min(1.2f, Bump(u, 0.5f, 0.24f) + A.Tend * (1 - m) + B.Tend * m);
        float ph = PI + 2.5f * (float)Math.Sin(PI * u); // starts and ends where the idle loop starts
        float aA = A.Deco == null ? 0 : 1 - SS(0.08f, 0.3f, u);
        float aB = B.Deco == null ? 0 : SS(0.66f, 0.92f, u);
        return Render(pts, ooze, tend, ph, g =>
        {
            if (aA > 0.01f) A.Deco(g, aA, ph);
            if (aB > 0.01f) B.Deco(g, aB, ph);
        });
    }

    static Bitmap IdleFrame(Form F, int i)
    {
        float ph = PI + 0.9f * (float)Math.Sin(2 * Math.PI * i / IdleFrames); // swings back and forth: seamless loop
        return Render(F.Pts, 1, F.Tend, ph, g => F.Deco(g, 1, ph));
    }

    // ---------- file writers ----------
    static byte[] CurBytes(Bitmap b)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            int xor = S * S * 4, and = S * (S / 8);
            w.Write((short)0); w.Write((short)2); w.Write((short)1);           // ICONDIR (type 2 = cursor)
            w.Write((byte)S); w.Write((byte)S); w.Write((byte)0); w.Write((byte)0);
            w.Write((short)Hot.X); w.Write((short)Hot.Y);
            w.Write(40 + xor + and); w.Write(22);
            w.Write(40); w.Write(S); w.Write(S * 2); w.Write((short)1); w.Write((short)32); // BITMAPINFOHEADER
            w.Write(0); w.Write(xor + and); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = S - 1; y >= 0; y--)
                for (int x = 0; x < S; x++)
                {
                    var c = b.GetPixel(x, y);
                    w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A);
                }
            w.Write(new byte[and]);
            return ms.ToArray();
        }
    }

    static void Chunk(BinaryWriter w, string id, byte[] data)
    {
        w.Write(System.Text.Encoding.ASCII.GetBytes(id)); w.Write(data.Length); w.Write(data);
        if ((data.Length & 1) == 1) w.Write((byte)0);
    }

    static void WriteAni(string path, List<Bitmap> frames, int rate)
    {
        byte[] anih, fram, body;
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        { w.Write(36); w.Write(frames.Count); w.Write(frames.Count); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(rate); w.Write(1); anih = ms.ToArray(); }
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        { w.Write(System.Text.Encoding.ASCII.GetBytes("fram")); foreach (var fb in frames) Chunk(w, "icon", CurBytes(fb)); fram = ms.ToArray(); }
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        { w.Write(System.Text.Encoding.ASCII.GetBytes("ACON")); Chunk(w, "anih", anih); Chunk(w, "LIST", fram); body = ms.ToArray(); }
        using (var fs = File.Create(path)) using (var w = new BinaryWriter(fs)) Chunk(w, "RIFF", body);
    }

    static List<Bitmap> Trans(string from, string to)
    {
        var l = new List<Bitmap>();
        for (int i = 0; i < TransFrames; i++) l.Add(TransFrame(Forms[from], Forms[to], i / (float)(TransFrames - 1)));
        return l;
    }

    // ---------- build ----------
    public static void Build(string outDir)
    {
        Directory.CreateDirectory(outDir);
        foreach (var old in Directory.GetFiles(outDir, "*.ani")) File.Delete(old);

        // transitions: arrow -> first form, each form -> next, last form -> arrow,
        // and every form -> arrow (for the "back to arrow" shortcut)
        var pairs = new List<string[]>();
        pairs.Add(new[] { "arrow", Cycle[0] });
        for (int i = 0; i < Cycle.Length - 1; i++) pairs.Add(new[] { Cycle[i], Cycle[i + 1] });
        foreach (var f in Cycle) pairs.Add(new[] { f, "arrow" });

        var sheetRows = new List<List<Bitmap>>();
        foreach (var p in pairs)
        {
            var frames = Trans(p[0], p[1]);
            WriteAni(Path.Combine(outDir, "trans-" + p[0] + "-" + p[1] + ".ani"), frames, RateJiffies);
            bool inCycle = p[1] != "arrow" || p[0] == Cycle[Cycle.Length - 1];
            if (inCycle) sheetRows.Add(frames); else foreach (var b in frames) b.Dispose();
        }

        var idleFirst = new List<Bitmap>();
        foreach (var f in Cycle)
        {
            var frames = new List<Bitmap>();
            for (int i = 0; i < IdleFrames; i++) frames.Add(IdleFrame(Forms[f], i));
            WriteAni(Path.Combine(outDir, "idle-" + f + ".ani"), frames, IdleRate);
            idleFirst.Add(frames[0]);
            for (int i = 1; i < frames.Count; i++) frames[i].Dispose();
        }

        // preview: the four forms, then the whole Alt+C cycle row by row
        var bg = Color.FromArgb(30, 34, 40);
        using (var sheet = new Bitmap(Cycle.Length * S * 3, S * 3))
        using (var g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.Clear(bg);
            for (int i = 0; i < idleFirst.Count; i++) g.DrawImage(idleFirst[i], i * S * 3, 0, S * 3, S * 3);
            sheet.Save(Path.Combine(outDir, "preview-forms.png"), ImageFormat.Png);
        }
        using (var sheet = new Bitmap(TransFrames * S, sheetRows.Count * S))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(bg);
            for (int r = 0; r < sheetRows.Count; r++)
                for (int i = 0; i < TransFrames; i++) g.DrawImage(sheetRows[r][i], i * S, r * S, S, S);
            sheet.Save(Path.Combine(outDir, "preview-cycle.png"), ImageFormat.Png);
        }
        foreach (var row in sheetRows) foreach (var b in row) b.Dispose();
        foreach (var b in idleFirst) b.Dispose();
    }
}
