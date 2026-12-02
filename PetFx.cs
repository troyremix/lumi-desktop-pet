using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

internal enum PetZone { Head, Chin, Paw, Back, Tail }

// Lightweight, tasteful warm particles drawn on Lumi's own layered canvas during petting/rubbing.
internal sealed class PetFx
{
    private struct Particle
    {
        public float X, Y, Vx, Vy, Size;
        public long Born, Life;
        public bool Sparkle;
        public Color Color;
    }

    private readonly List<Particle> items = new List<Particle>();
    private readonly Random rng = new Random();
    private long lastRubEmit = -1000;

    internal bool Active { get { return items.Count > 0; } }

    internal long RenderHash(long now)
    {
        if (items.Count == 0) return 0;
        // Quantize to ~30ms buckets so particles animate smoothly while active.
        return (items.Count * 397L) ^ (now / 30L);
    }

    internal void EmitHeart(PointF logicalPos, long now, int count)
    {
        Color[] palette = {
            Color.FromArgb(232, 134, 118), // warm coral-rose
            Color.FromArgb(240, 173, 122), // soft apricot
            Color.FromArgb(219, 122, 132)  // dusty rose
        };
        for (int i = 0; i < count; i++)
        {
            float spread = (float)(rng.NextDouble() * 22 - 11);
            float startY = Math.Max(18f, logicalPos.Y - 6f - i * 4f);
            float startX = Math.Max(16f, Math.Min(202f, logicalPos.X + spread));
            items.Add(new Particle {
                X = startX,
                Y = startY,
                Vx = (float)(rng.NextDouble() * 14 - 7),
                Vy = -(14f + (float)rng.NextDouble() * 10f),
                Size = 5.5f + (float)rng.NextDouble() * 2.5f,
                Born = now + i * 70,
                Life = 850 + rng.Next(250),
                Sparkle = (i == 2),
                Color = palette[rng.Next(palette.Length)]
            });
        }
        if (items.Count > 12) items.RemoveRange(0, items.Count - 12);
    }

    internal void EmitRub(PointF logicalPos, long now)
    {
        if (now - lastRubEmit < 360) return;
        lastRubEmit = now;
        EmitHeart(logicalPos, now, 1);
    }

    internal void Clear() { items.Clear(); }

    internal void Draw(Graphics g, long now)
    {
        if (items.Count == 0) return;
        GraphicsState saved = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                Particle p = items[i];
                long age = now - p.Born;
                if (age < 0) continue;
                if (age >= p.Life) { items.RemoveAt(i); continue; }
                float t = age / (float)p.Life;
                float x = p.X + p.Vx * t + (float)Math.Sin(t * Math.PI * 2.0) * 2.5f;
                float y = Math.Max(6f, p.Y + p.Vy * t);
                float fade = t < 0.18f ? t / 0.18f : (1f - t) / 0.82f;
                int alpha = Math.Max(0, Math.Min(215, (int)(fade * 215)));
                float s = p.Size * (0.75f + 0.35f * (float)Math.Sin(t * Math.PI));
                if (p.Sparkle) DrawSparkle(g, x, y, s, Color.FromArgb(alpha, p.Color));
                else DrawHeart(g, x, y, s, Color.FromArgb(alpha, p.Color));
            }
        }
        finally { g.Restore(saved); }
    }

    private static void DrawHeart(Graphics g, float cx, float cy, float size, Color color)
    {
        float r = size * 0.5f;
        using (GraphicsPath path = new GraphicsPath())
        {
            path.AddBezier(cx, cy + r * 0.95f,
                cx - r * 1.45f, cy + r * 0.1f,
                cx - r * 1.15f, cy - r * 1.05f,
                cx, cy - r * 0.3f);
            path.AddBezier(cx, cy - r * 0.3f,
                cx + r * 1.15f, cy - r * 1.05f,
                cx + r * 1.45f, cy + r * 0.1f,
                cx, cy + r * 0.95f);
            path.CloseFigure();
            using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, path);
        }
    }

    private static void DrawSparkle(Graphics g, float cx, float cy, float size, Color color)
    {
        float r = size * 0.7f, inner = r * 0.28f;
        PointF[] pts = {
            new PointF(cx, cy - r), new PointF(cx + inner, cy - inner),
            new PointF(cx + r, cy), new PointF(cx + inner, cy + inner),
            new PointF(cx, cy + r), new PointF(cx - inner, cy + inner),
            new PointF(cx - r, cy), new PointF(cx - inner, cy - inner)
        };
        using (SolidBrush b = new SolidBrush(color)) g.FillPolygon(b, pts);
    }
}
