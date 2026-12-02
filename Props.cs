using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Independent per-pixel-alpha windows keep the desktop between Lumi and her toys usable.
internal sealed class LumiPropWindow : Form, ILumiProps
{
    readonly Action<Point> press, drag, release;
    readonly Action dismiss;
    readonly Form pet;
    LayeredSurface surface;
    Bitmap sprite;
    LumiProp shown;
    float factor;
    int oldFood = -1, oldRipple = -1, oldAngle = Int32.MinValue, oldTugCue = 0;
    bool oldMirror, pressed;
    bool interactive = true;

    internal bool Interactive
    {
        set
        {
            if (interactive == value) return;
            interactive = value;
            if (IsHandleCreated) Ambient.ClickThrough(this, !interactive);
        }
    }

    public LumiPropWindow(Form pet, Action<Point> press, Action<Point> drag, Action<Point> release, Action dismiss)
    {
        this.pet = pet;
        this.press = press; this.drag = drag; this.release = release; this.dismiss = dismiss;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Cursor = Cursors.Hand;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x80 | 0x08000000;
            if (!interactive) p.ExStyle |= 0x20;
            return p;
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void WndProc(ref Message message)
    {
        // Selecting a bowl must not raise the stand over Lumi's muzzle.
        if (message.Msg == 0x0021 && shown == LumiProp.Bowls) // WM_MOUSEACTIVATE
        {
            message.Result = new IntPtr(3); // MA_NOACTIVATE, still deliver the click.
            return;
        }
        base.WndProc(ref message);
    }

    void ILumiProps.Paint(LumiProp kind, Point center, float scale, int angle, int food, int ripples, bool mirror, int tugCue)
    {
        bool bowls = kind == LumiProp.Bowls;
        bool rebuild = surface == null || shown != kind || Math.Abs(factor - scale) > .001f;
        if (rebuild)
        {
            if (surface != null) surface.Dispose();
            if (sprite != null) { sprite.Dispose(); sprite = null; }
            factor = scale;
            shown = kind;
            Text = bowls ? "双碗 · Lumi" : "布偶 · Lumi";
            AccessibleName = Text;
            ClientSize = new Size((int)Math.Ceiling((bowls ? 148 : 96) * scale),
                (int)Math.Ceiling((bowls ? 68 : 76) * scale));
            surface = new LayeredSurface(ClientSize);
        }
        bool refresh = sprite == null || (bowls && (food != oldFood || oldRipple != ripples));
        if (refresh)
        {
            if (sprite != null) sprite.Dispose();
            sprite = LumiPropArt.Sprite(kind, scale, food, ripples);
            oldFood = food; oldRipple = ripples;
        }
        Point corner = new Point(center.X - ClientSize.Width / 2, center.Y - ClientSize.Height / 2);
        if (bowls) { angle = 0; mirror = false; tugCue = 0; }
        if (refresh || angle != oldAngle || oldMirror != mirror || tugCue != oldTugCue || !Visible)
        {
            using (Graphics g = Graphics.FromImage(surface.Canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                float cx = ClientSize.Width / 2f, cy = ClientSize.Height / 2f;
                if (!bowls && tugCue != 0)
                {
                    DrawTugCue(g, cx, cy, scale, tugCue);
                }
                GraphicsState saved = g.Save();
                g.TranslateTransform(cx, cy);
                g.RotateTransform(angle);
                if (mirror) g.ScaleTransform(-1, 1);
                g.DrawImage(sprite, -sprite.Width / 2f, -sprite.Height / 2f, sprite.Width, sprite.Height);
                g.Restore(saved);
            }
            surface.Present(Handle, corner);
            oldAngle = angle; oldMirror = mirror; oldTugCue = tugCue;
        }
        if (Location != corner) Location = corner;
        if (!Visible)
        {
            Show();
            if (bowls) Ambient.PlaceBehind(this, pet);
        }
    }

    private static void DrawTugCue(Graphics g, float cx, float cy, float scale, int dir)
    {
        // Soft golden glow around the plush + crisp outward double chevron when Lumi loosens her grip.
        float rw = 34 * scale, rh = 24 * scale;
        using (GraphicsPath halo = new GraphicsPath())
        {
            halo.AddEllipse(cx - rw, cy - rh, rw * 2, rh * 2);
            using (PathGradientBrush brush = new PathGradientBrush(halo))
            {
                brush.CenterColor = Color.FromArgb(125, 250, 206, 102);
                brush.SurroundColors = new Color[] { Color.FromArgb(0, 250, 206, 102) };
                g.FillPath(brush, halo);
            }
        }
        float tip1 = cx + dir * 34 * scale;
        float tip2 = cx + dir * 42 * scale;
        float arm = 5.5f * scale;
        using (Pen outline = new Pen(Color.FromArgb(235, 251, 247, 238), Math.Max(3.2f, 3.8f * scale)))
        using (Pen arrow = new Pen(Color.FromArgb(245, 214, 114, 58), Math.Max(1.8f, 2.2f * scale)))
        {
            outline.StartCap = outline.EndCap = arrow.StartCap = arrow.EndCap = LineCap.Round;
            outline.LineJoin = arrow.LineJoin = LineJoin.Round;
            PointF[] c1 = { new PointF(tip1 - dir * arm, cy - arm), new PointF(tip1, cy), new PointF(tip1 - dir * arm, cy + arm) };
            PointF[] c2 = { new PointF(tip2 - dir * arm, cy - arm), new PointF(tip2, cy), new PointF(tip2 - dir * arm, cy + arm) };
            g.DrawLines(outline, c1); g.DrawLines(outline, c2);
            g.DrawLines(arrow, c1); g.DrawLines(arrow, c2);
        }
    }

    public void Clear()
    {
        pressed = false;
        oldTugCue = 0;
        if (Capture) Capture = false;
        if (Visible) Hide();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (shown == LumiProp.Plush) { pressed = true; Capture = true; }
        press(PointToScreen(e.Location));
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (pressed) drag(PointToScreen(e.Location));
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right) { dismiss(); return; }
        if (e.Button != MouseButtons.Left || !pressed) return;
        Point p = PointToScreen(e.Location);
        pressed = false; Capture = false;
        release(p);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (pressed && !Capture) { pressed = false; dismiss(); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (sprite != null) { sprite.Dispose(); sprite = null; }
            if (surface != null) { surface.Dispose(); surface = null; }
        }
        base.Dispose(disposing);
    }
}

internal static class LumiPropArt
{
    static Color C(int value) { return Color.FromArgb(255, (value >> 16) & 255, (value >> 8) & 255, value & 255); }
    static void Oval(Graphics g, int color, float x, float y, float w, float h)
    {
        using (SolidBrush b = new SolidBrush(C(color))) g.FillEllipse(b, x, y, w, h);
    }
    static void Stroke(Graphics g, int color, float width, params PointF[] pts)
    {
        using (Pen p = new Pen(C(color), width))
        {
            p.StartCap = p.EndCap = LineCap.Round;
            g.DrawCurve(p, pts);
        }
    }
    static PointF P(float x, float y) { return new PointF(x, y); }
    static GraphicsPath OvalPath(float x, float y, float w, float h)
    {
        GraphicsPath path = new GraphicsPath(); path.AddEllipse(x, y, w, h); return path;
    }
    static void Shade(Graphics g, GraphicsPath path, int light, int dark, float angle)
    {
        RectangleF box = path.GetBounds();
        using (LinearGradientBrush gradient = new LinearGradientBrush(box, C(light), C(dark), angle))
            g.FillPath(gradient, path);
    }
    public static Bitmap Sprite(LumiProp kind, float scale, int food, int ripples)
    {
        bool bowl = kind == LumiProp.Bowls;
        int width = Math.Max(1, (int)Math.Ceiling((bowl ? 148 : 63) * scale));
        int height = Math.Max(1, (int)Math.Ceiling((bowl ? 68 : 43) * scale));
        Bitmap image = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (bowl)
            {
                g.ScaleTransform(width / 148f, height / 68f);
                DrawBowls(g, food, ripples);
            }
            else
            {
                using (Bitmap original = Artwork.DecodeEmbeddedImage("lumi.plush"))
                {
                    float fit = Math.Min(width / (float)original.Width, height / (float)original.Height);
                    float w = fit * original.Width, h = fit * original.Height;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(original, (width - w) / 2, (height - h) / 2, w, h);
                }
            }
        }
        return image;
    }
    static void DrawBowls(Graphics g, int food, int ripple)
    {
        // The little oak stand in the photo has rounded feet and a thick, beveled slab.
        DrawWoodFoot(g, 15); DrawWoodFoot(g, 121);
        using (GraphicsPath rail = new GraphicsPath())
        {
            rail.AddPolygon(new PointF[] { P(8, 36), P(139, 36), P(139, 47), P(133, 52), P(14, 51), P(8, 46) });
            Shade(g, rail, 0xc99f79, 0x896548, 88);
        }
        using (GraphicsPath face = new GraphicsPath())
        {
            face.AddBezier(15, 16, 16, 13, 20, 12, 24, 12);
            face.AddLine(24, 12, 127, 12);
            face.AddBezier(127, 12, 131, 12, 133, 13, 135, 17);
            face.AddLine(135, 17, 142, 36);
            face.AddBezier(142, 36, 144, 42, 140, 45, 134, 45);
            face.AddLine(134, 45, 15, 45);
            face.AddBezier(15, 45, 8, 45, 4, 41, 7, 36);
            face.CloseFigure();
            Shade(g, face, 0xe6c89e, 0xbf9366, 82);
            GraphicsState s = g.Save(); g.SetClip(face);
            using (Pen grain = new Pen(Color.FromArgb(87, 156, 104, 68), .73f))
            {
                for (int k = 0; k < 10; k++)
                {
                    float y = 13 + k * 3.2f;
                    g.DrawBezier(grain, 5, y, 35, y - 1.5f + k % 3, 60, y + 2.5f - k % 4, 88, y);
                    g.DrawBezier(grain, 88, y, 107, y - 2.6f, 130, y + .8f, 145, y - .2f);
                }
            }
            Random wood = new Random(49);
            using (Pen fiber = new Pen(Color.FromArgb(58, 255, 229, 187), .42f))
            {
                for (int i = 0; i < 210; i++)
                {
                    float x = (float)wood.NextDouble() * 143, y = 12 + (float)wood.NextDouble() * 34;
                    g.DrawLine(fiber, x, y, x + 1.5f + (float)wood.NextDouble() * 9, y + .25f);
                }
            }
            g.Restore(s);
            using (Pen edge = new Pen(C(0xad7a53), .9f)) g.DrawPath(edge, face);
        }
        Stroke(g, 0xd2a67e, .8f, P(17, 46.7f), P(62, 47.5f), P(129, 47.3f));
        Oval(g, 0x856451, 15.7f, 46.4f, 2, 1.8f); Oval(g, 0x856451, 130.2f, 46.2f, 2, 1.8f);
        DrawWell(g, 41, false, food, 0);
        DrawWell(g, 107, true, 100, ripple);
    }
    static void DrawWoodFoot(Graphics g, float x)
    {
        using (GraphicsPath foot = OvalPath(x, 43, 14, 14))
        using (PathGradientBrush turned = new PathGradientBrush(foot))
        {
            turned.CenterPoint = P(x + 6, 52);
            turned.CenterColor = C(0xe1c29a);
            turned.SurroundColors = new Color[] { C(0x99734f) };
            g.FillPath(turned, foot);
        }
    }
    static void DrawWell(Graphics g, float x, bool water, int food, int ripple)
    {
        Oval(g, 0x946d54, x - 29.8f, 15.3f, 60.1f, 26.8f);
        using (GraphicsPath lip = OvalPath(x - 29.6f, 13.3f, 59.2f, 27.4f))
            Shade(g, lip, water ? 0xe8d9e6 : 0xe9d0e2, water ? 0xa28ba7 : 0xac91aa, 82);
        using (GraphicsPath inside = OvalPath(x - 25.7f, 16.2f, 51.4f, 21.4f))
            Shade(g, inside, water ? 0x82778e : 0x8a7289, water ? 0xcdbdc8 : 0xdabbd0, 80);
        using (Pen rim = new Pen(C(water ? 0xf0dfe9 : 0xf9d2df), .95f))
            g.DrawArc(rim, x - 28, 13.9f, 56, 25, 190, 143);
        if (water)
        {
            using (GraphicsPath surface = OvalPath(x - 24, 20.7f, 48, 15))
                Shade(g, surface, 0xaaa8b5, 0xded8de, 70);
            // The maker's paw mark is faintly visible through the water.
            Oval(g, 0xa5a0ad, x - 1.9f, 28, 4.6f, 1.8f);
            Oval(g, 0xa7a2b0, x - 3.5f, 26.8f, 1.7f, 1.2f);
            Oval(g, 0xa7a2b0, x - .7f, 26.2f, 1.5f, 1.2f);
            Oval(g, 0xa7a2b0, x + 1.6f, 26.7f, 1.5f, 1.1f);
            Stroke(g, 0xf6eaf1, 1f, P(x - 18, 25.5f), P(x - 13, 24), P(x - 7, 23.5f));
            Stroke(g, 0xe9e6e9, .8f, P(x + 8, 33), P(x + 13, 32.3f), P(x + 16, 31));
            if (ripple > 0)
                using (Pen p = new Pen(Color.FromArgb(155 - ripple * 12, 251, 245, 251), 1))
                    g.DrawEllipse(p, x - ripple * 2.5f, 27 - ripple * .72f, ripple * 5, ripple * 1.44f);
        }
        else
        {
            GraphicsState s = g.Save();
            using (GraphicsPath opening = OvalPath(x - 25, 16.6f, 50, 20.5f)) g.SetClip(opening);
            Random r = new Random(823);
            int[] beans = { 0x855736, 0xb58351, 0x92623e, 0x9b754d, 0xb48961, 0x835b44 };
            int count = Math.Max(0, Math.Min(100, food)) * 128 / 100;
            for (int i = 0; i < count; i++)
            {
                double a = r.NextDouble() * 2 * Math.PI, rad = Math.Sqrt(r.NextDouble());
                float fx = x + (float)(Math.Cos(a) * rad * 22);
                float fy = 27.9f + (float)(Math.Sin(a) * rad * 8) - i * .016f;
                float w = 2.9f + (float)r.NextDouble() * 2.1f, h = 1.9f + (float)r.NextDouble() * 1.8f;
                Oval(g, 0x744d37, fx - w / 2, fy - h / 2 + .7f, w, h);
                Oval(g, beans[r.Next(beans.Length)], fx - w / 2, fy - h / 2, w, h);
                Oval(g, 0xbd976d, fx - w * .23f, fy - h * .27f, w * .31f, h * .16f);
            }
            g.Restore(s);
        }
    }
}
