// Generates symbiote-morph.ani: the arrow is swallowed by black symbiote ooze,
// writhes into an original ooze creature with glowing green eyes, then recedes
// back into a normal white arrow so the hand-off to the real cursor is seamless.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class SymbioteGen
{
    const int S = 64;          // canvas size (Windows scales to the user's cursor size)
    const int N = 200;         // contour samples
    public const int Frames = 32;
    public const int RateJiffies = 3; // 3/60 s = 50 ms per frame -> 1.6 s total
    static readonly PointF Hot = new PointF(3, 3);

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

    static PointF[] ArrowShape()
    {
        float[,] p = { { 0, 0 }, { 0, 17 }, { 4, 13 }, { 7, 20 }, { 9.3f, 19 }, { 6.4f, 12.3f }, { 12, 12.3f } };
        var l = new List<PointF>();
        for (int i = 0; i < p.GetLength(0); i++) l.Add(new PointF(Hot.X + p[i, 0] * 2.2f, Hot.Y + p[i, 1] * 2.2f));
        return Resample(l, N);
    }

    static readonly PointF HeadC = new PointF(27, 33);
    const float HeadR = 19;

    static PointF[] HeadShape()
    {
        double dx = Hot.X - HeadC.X, dy = Hot.Y - HeadC.Y, d = Math.Sqrt(dx * dx + dy * dy);
        double beta = Math.Atan2(dy, dx), delta = Math.Acos(HeadR / d);
        var arc = new List<PointF>();
        double a0 = beta + delta, a1 = beta - delta + 2 * Math.PI;
        for (int i = 0; i <= 80; i++)
        {
            double a = a0 + (a1 - a0) * i / 80.0;
            // slightly squashed jaw on the bottom for a more skull-like silhouette
            double r = HeadR * (1 + 0.08 * Math.Sin(2 * (a - beta)));
            arc.Add(new PointF((float)(HeadC.X + r * Math.Cos(a)), (float)(HeadC.Y + r * Math.Sin(a))));
        }
        arc.Reverse(); // go down the left side first, like the arrow
        var l = new List<PointF> { Hot }; l.AddRange(arc);
        return Resample(l, N);
    }

    static float SignedArea(PointF[] p)
    {
        float a = 0;
        for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; a += p[i].X * q.Y - q.X * p[i].Y; }
        return a;
    }

    // Spikes (s position on contour, height, width, speed, phase)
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

    static Bitmap DrawFrame(int f) { float t = f / (float)(Frames - 1); return DrawAt(t, t * 6.2832f); }

    static Bitmap DrawAt(float t, float ph)
    {
        float m = SS(0.12f, 0.38f, t) * (1 - SS(0.66f, 0.92f, t));            // arrow -> head morph
        float ooze = SS(0.0f, 0.16f, t) * (1 - SS(0.86f, 1.0f, t));           // black coverage
        float tend = Math.Min(1.2f, Bump(t, 0.27f, 0.12f) + Bump(t, 0.79f, 0.11f) + 0.35f * m);
        float eyes = SS(0.33f, 0.46f, t) * (1 - SS(0.64f, 0.75f, t));

        var A = ArrowShape(); var V = HeadShape();
        var basePts = new PointF[N];
        for (int k = 0; k < N; k++) basePts[k] = Lerp(A[k], V[k], m);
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
                float g = (float)Math.Exp(-(ds / Spikes[j, 2]) * (ds / Spikes[j, 2]));
                float wob = 0.55f + 0.45f * (float)Math.Sin(ph * Spikes[j, 3] * 0.5f + Spikes[j, 4]);
                disp += tend * Spikes[j, 1] * g * wob * 0.8f;
            }
            disp *= mask;
            body[k] = new PointF(basePts[k].X + nrm.X * disp, basePts[k].Y + nrm.Y * disp);
        }

        // tendril strands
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
            var oc = new PointF(14, 40);
            oozeClip.AddEllipse(oc.X - r, oc.Y - r, 2 * r, 2 * r);

            // 1) outline layer
            using (var pb = new Pen(Color.Black, 3.2f) { LineJoin = LineJoin.Round })
                g.DrawPath(pb, bodyPath);
            if (ooze > 0)
            {
                g.SetClip(oozeClip);
                using (var pw = new Pen(Color.FromArgb(235, 240, 255), 3.2f) { LineJoin = LineJoin.Round })
                    g.DrawPath(pw, bodyPath);
                g.ResetClip();
            }
            foreach (var st in strands) DrawStrand(g, st, Color.FromArgb(235, 240, 255), 2.2f);

            // 2) fill layer
            g.FillPath(Brushes.White, bodyPath);
            var black = Color.FromArgb(10, 10, 16);
            if (ooze > 0)
            {
                g.SetClip(oozeClip);
                using (var bb = new SolidBrush(black)) g.FillPath(bb, bodyPath);
                g.ResetClip();
            }
            foreach (var st in strands) DrawStrand(g, st, black, 0);

            // 3) glossy sheen on the symbiote
            if (ooze > 0.3f)
            {
                var sheen = new List<PointF>();
                for (int k = (int)(0.06f * N); k < (int)(0.30f * N); k++)
                    sheen.Add(new PointF(body[k].X - normals[k].X * 3.2f, body[k].Y - normals[k].Y * 3.2f));
                using (var ps = new Pen(Color.FromArgb((int)(110 * ooze), 120, 140, 190), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawCurve(ps, sheen.ToArray());
            }

            // 4) the creature's face
            if (eyes > 0.01f) DrawFace(g, eyes, m, ph);
        }
        return bmp;
    }

    static void DrawStrand(Graphics g, PointF[] pts, Color c, float extra)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            float u = i / (float)(pts.Length - 1);
            float w = 4.2f * (1 - u) + 0.9f + extra;
            using (var p = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(p, pts[i], pts[i + 1]);
        }
    }

    static void DrawFace(Graphics g, float a, float m, float ph)
    {
        // face frame: "up" points from head centre toward the cursor tip
        float ux = Hot.X - HeadC.X, uy = Hot.Y - HeadC.Y; float ul = (float)Math.Sqrt(ux * ux + uy * uy);
        ux /= ul; uy /= ul;
        float rx = -uy, ry = ux; // right-hand axis
        var st = g.Save();
        g.TranslateTransform(HeadC.X, HeadC.Y);
        g.Transform = new Matrix(rx, ry, -ux, -uy, HeadC.X, HeadC.Y); // x -> right, y -> down (away from tip)
        float sc = 0.6f + 0.4f * a;
        g.ScaleTransform(sc, sc);
        int alpha = (int)(255 * a);
        // original look: three glowing green slit eyes that blink open as the ooze settles
        var glow = Color.FromArgb(57, 255, 106);
        float open = SS(0.15f, 1f, a);
        float[,] eyes = { { 0, -4, 3.2f, 9f }, { -9, 1, 2.2f, 5.5f }, { 9, 1, 2.2f, 5.5f } }; // x, y, halfWidth, halfHeight
        for (int i = 0; i < 3; i++)
        {
            float ex = eyes[i, 0], ey = eyes[i, 1], hw = eyes[i, 2], hh = eyes[i, 3] * open + 0.6f;
            using (var halo = new SolidBrush(Color.FromArgb((int)(70 * a), glow)))
                g.FillEllipse(halo, ex - hw - 2.5f, ey - hh - 2.5f, 2 * hw + 5, 2 * hh + 5);
            using (var eb = new SolidBrush(Color.FromArgb(alpha, glow)))
                g.FillEllipse(eb, ex - hw, ey - hh, 2 * hw, 2 * hh);
            using (var pupil = new SolidBrush(Color.FromArgb(alpha, 6, 30, 12)))
                g.FillEllipse(pupil, ex - hw * 0.28f, ey - hh * 0.8f, hw * 0.56f, hh * 1.6f);
        }        g.Restore(st);
    }

    // ---- file writers ----
    static byte[] CurBytes(Bitmap b)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            int xor = S * S * 4, and = S * (S / 8);
            int imgSize = 40 + xor + and;
            w.Write((short)0); w.Write((short)2); w.Write((short)1);           // ICONDIR (type 2 = cursor)
            w.Write((byte)S); w.Write((byte)S); w.Write((byte)0); w.Write((byte)0);
            w.Write((short)Hot.X); w.Write((short)Hot.Y);
            w.Write(imgSize); w.Write(22);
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

    public static void Build(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var frames = new List<Bitmap>();
        for (int f = 0; f < Frames; f++) frames.Add(DrawFrame(f));

        byte[] anih;
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        {
            w.Write(36); w.Write(Frames); w.Write(Frames); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            w.Write(RateJiffies); w.Write(1); anih = ms.ToArray();
        }
        byte[] fram;
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        {
            w.Write(System.Text.Encoding.ASCII.GetBytes("fram"));
            foreach (var fb in frames) Chunk(w, "icon", CurBytes(fb));
            fram = ms.ToArray();
        }
        byte[] body;
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        {
            w.Write(System.Text.Encoding.ASCII.GetBytes("ACON"));
            Chunk(w, "anih", anih);
            Chunk(w, "LIST", fram);
            body = ms.ToArray();
        }
        using (var fs = File.Create(Path.Combine(outDir, "symbiote-morph.ani")))
        using (var w = new BinaryWriter(fs)) Chunk(w, "RIFF", body);

        // preview sheet (2x, light + dark rows) for checking the animation
        int sc = 2, cols = 8, rows = (Frames + cols - 1) / cols;
        using (var sheet = new Bitmap(cols * S * sc, rows * S * sc * 2))
        using (var g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.Clear(Color.FromArgb(200, 200, 205));
            g.FillRectangle(new SolidBrush(Color.FromArgb(30, 34, 40)), 0, rows * S * sc, sheet.Width, rows * S * sc);
            for (int f = 0; f < Frames; f++)
            {
                int cx = (f % cols) * S * sc, cy = (f / cols) * S * sc;
                g.DrawImage(frames[f], cx, cy, S * sc, S * sc);
                g.DrawImage(frames[f], cx, cy + rows * S * sc, S * sc, S * sc);
            }
            sheet.Save(Path.Combine(outDir, "preview.png"), ImageFormat.Png);
        }
        foreach (var fb in frames) fb.Dispose();

        // "stay" mode: morph in (first half), idle loop as the creature, morph out (second half)
        var inF = new List<Bitmap>(); var idleF = new List<Bitmap>(); var outF = new List<Bitmap>();
        for (int i = 0; i < 16; i++) { float t = i * 0.5f / 15; inF.Add(DrawAt(t, t * 6.2832f)); }
        for (int i = 0; i < 24; i++) idleF.Add(DrawAt(0.5f, 3.1416f + 0.9f * (float)Math.Sin(6.2832 * i / 24)));
        for (int i = 0; i < 16; i++) { float t = 0.5f + i * 0.5f / 15; outF.Add(DrawAt(t, t * 6.2832f)); }
        WriteAni(Path.Combine(outDir, "symbiote-in.ani"), inF, RateJiffies);
        WriteAni(Path.Combine(outDir, "symbiote-idle.ani"), idleF, 5);
        WriteAni(Path.Combine(outDir, "symbiote-out.ani"), outF, RateJiffies);
        using (var sheet = new Bitmap(12 * S * 2, 2 * S * 2))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(30, 34, 40));
            for (int i = 0; i < 24; i++) g.DrawImage(idleF[i], (i % 12) * S * 2, (i / 12) * S * 2, S * 2, S * 2);
            sheet.Save(Path.Combine(outDir, "preview-idle.png"), ImageFormat.Png);
        }
        foreach (var b in inF) b.Dispose(); foreach (var b in idleF) b.Dispose(); foreach (var b in outF) b.Dispose();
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
}
