using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal sealed class Handbook : Form
{
    internal static readonly Color Paper = Color.FromArgb(251, 247, 238);
    internal static readonly Color Ink = Color.FromArgb(50, 44, 39);
    internal static readonly Color Muted = Color.FromArgb(107, 96, 82);
    private readonly Dictionary<string, ActionTile> buttons = new Dictionary<string, ActionTile>();
    private readonly Action<string> command;
    private readonly float scale;
    private readonly Label state;
    private readonly Image portrait;
    private readonly Font nameFont, stateFont, buttonFont, smallFont;

    public Handbook(float scale, Action<string> command)
    {
        this.scale = scale; this.command = command;
        Text = AccessibleName = "Lumi 的互动手册";
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true; BackColor = Paper;
        ClientSize = new Size(S(328), S(432));
        using (GraphicsPath p = Rounded(new RectangleF(0, 0, Width, Height), S(17))) Region = new Region(p);
        nameFont = new Font("Georgia", 34 * scale, FontStyle.Italic, GraphicsUnit.Pixel);
        stateFont = new Font("Microsoft YaHei UI", 12 * scale, GraphicsUnit.Pixel);
        buttonFont = new Font("Microsoft YaHei UI", 15 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        smallFont = new Font("Microsoft YaHei UI", 12 * scale, GraphicsUnit.Pixel);
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("lumi.portrait.jpg"))
        using (Image loaded = Image.FromStream(s)) portrait = new Bitmap(loaded);
        Label title = new Label { Text = "Lumi", Font = nameFont, ForeColor = Ink, BackColor = Paper,
            TextAlign = ContentAlignment.MiddleLeft, UseCompatibleTextRendering = true };
        title.Bounds = Box(99, 10, 157, 48); Controls.Add(title);
        state = new Label { Text = "坐在你身边", Font = stateFont, ForeColor = Muted, BackColor = Paper,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        state.Bounds = Box(113, 58, 162, 21); Controls.Add(state);
        Tile("sound", "轻柔音效", null, 248, 12, 31, 31, Paper, 17, false);
        Tile("close", "收起", null, 284, 12, 31, 31, Paper, 18, true);
        Tile("toy", "粉色布偶", "扔接 · 拔河", 16, 98, 144, 65, Color.FromArgb(246, 223, 216), 0, true);
        Tile("dinner", "开饭", "狗粮 · 清水", 168, 98, 144, 65, Color.FromArgb(233, 233, 213), 1, true);
        Tile("pet", "摸摸她", null, 16, 172, 144, 36, Color.FromArgb(245, 238, 227), 2, true);
        Tile("paw", "接爪爪", null, 168, 172, 144, 36, Color.FromArgb(244, 229, 211), 3, true);
        Tile("sleep", "哄她睡觉", null, 16, 212, 144, 36, Color.FromArgb(245, 238, 227), 4, true);
        Tile("bee", "戴上蜜蜂圈", null, 168, 212, 144, 36, Color.FromArgb(245, 238, 227), 5, true);
        Tile("pee", "尿尿", null, 16, 252, 144, 36, Color.FromArgb(245, 238, 227), 6, true);
        Tile("poop", "拉屎", null, 168, 252, 144, 36, Color.FromArgb(245, 238, 227), 7, true);

        Label sizeLabel = new Label { Text = "体型", Font = stateFont, ForeColor = Muted, BackColor = Paper,
            TextAlign = ContentAlignment.MiddleLeft };
        sizeLabel.Bounds = Box(20, 296, 44, 28); Controls.Add(sizeLabel);
        Tile("size:0", "小", null, 72, 296, 76, 28, Color.FromArgb(245, 238, 227), 8, false);
        Tile("size:1", "标准", null, 154, 296, 76, 28, Color.FromArgb(245, 238, 227), 9, false);
        Tile("size:2", "大", null, 236, 296, 76, 28, Color.FromArgb(245, 238, 227), 10, false);

        Label focusLabel = new Label { Text = "陪跑", Font = stateFont, ForeColor = Muted, BackColor = Paper,
            TextAlign = ContentAlignment.MiddleLeft };
        focusLabel.Bounds = Box(20, 330, 44, 28); Controls.Add(focusLabel);
        Tile("focus:25", "25分", null, 72, 330, 68, 28, Color.FromArgb(245, 238, 227), 11, true);
        Tile("focus:45", "45分", null, 146, 330, 68, 28, Color.FromArgb(245, 238, 227), 12, true);
        Tile("water:toggle", "一起喝水", null, 220, 330, 92, 28, Color.FromArgb(245, 238, 227), 13, false);

        Tile("work", "工作模式", null, 16, 378, 110, 40, Paper, 14, true);
        Tile("stop", "结束游戏", null, 130, 378, 88, 40, Paper, 15, true);
        Tile("exit", "退出 Lumi", null, 222, 378, 90, 40, Paper, 16, true);
    }
    private int S(float n) { return (int)Math.Round(n * scale); }
    private Rectangle Box(int x, int y, int w, int h) { return new Rectangle(S(x), S(y), S(w), S(h)); }
    internal static GraphicsPath Rounded(RectangleF r, float radius)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    private void Tile(string id, string label, string detail, int x, int y, int w, int h, Color fill, int tab, bool hideOnClick)
    {
        ActionTile b = new ActionTile(id, detail, fill, scale, smallFont);
        b.Bounds = Box(x, y, w, h); b.Font = buttonFont; b.Text = b.AccessibleName = label; b.TabIndex = tab;
        b.Click += delegate { if (hideOnClick) Hide(); if (id != "close") command(id); };
        buttons.Add(id, b); Controls.Add(b);
    }
    public void Synchronize(string description, bool sleeping, bool work, bool game, int sizePreset, int focusMinutes, bool waterOn, bool soundOn)
    {
        if (state.Text != description) state.Text = description;
        NameButton("sleep", sleeping ? "叫醒 Lumi" : "哄她睡觉");
        NameButton("work", work ? "关闭工作模式" : "工作模式");
        NameButton("sound", soundOn ? "轻柔音效：开" : "轻柔音效：关");
        buttons["work"].Checked = work;
        buttons["stop"].Enabled = game;
        buttons["paw"].Enabled = !sleeping;
        buttons["pee"].Enabled = buttons["poop"].Enabled = !sleeping;
        buttons["size:0"].Checked = sizePreset == 0;
        buttons["size:1"].Checked = sizePreset == 1;
        buttons["size:2"].Checked = sizePreset == 2;
        buttons["focus:25"].Checked = focusMinutes == 25;
        buttons["focus:45"].Checked = focusMinutes == 45;
        buttons["water:toggle"].Checked = waterOn;
        buttons["sound"].Checked = soundOn;
    }
    private void NameButton(string key, string name)
    {
        if (buttons[key].Text != name) buttons[key].Text = buttons[key].AccessibleName = name;
    }
    public void ShowNear(Rectangle dog)
    {
        Rectangle area = Screen.FromRectangle(dog).WorkingArea;
        int x = dog.Right + S(6); if (x + Width > area.Right) x = dog.Left - Width - S(6);
        int y = dog.Bottom - Height;
        Location = new Point(Math.Max(area.Left, Math.Min(x, area.Right - Width)),
            Math.Max(area.Top, Math.Min(y, area.Bottom - Height)));
        if (!Visible) Show();
        Activate();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Hide(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath p = Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), S(17)))
        using (Pen border = new Pen(Color.FromArgb(174, 157, 132), Math.Max(1, scale))) g.DrawPath(border, p);
        Rectangle avatar = Box(19, 16, 67, 67);
        GraphicsState save = g.Save();
        using (GraphicsPath p = Rounded(avatar, S(15))) g.SetClip(p);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(portrait, avatar); g.Restore(save);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(107, 130, 96))) g.FillEllipse(b, Box(101, 66, 6, 6));
        using (Pen line = new Pen(Color.FromArgb(219, 208, 190), Math.Max(1, scale))) g.DrawLine(line, S(19), S(368), S(309), S(368));
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { portrait.Dispose(); nameFont.Dispose(); stateFont.Dispose(); buttonFont.Dispose(); smallFont.Dispose(); }
    }
    private sealed class ActionTile : Button
    {
        readonly string id, detail; readonly Color fill; readonly float k; readonly Font fine;
        bool hover, down, check;
        public bool Checked { set { if (check != value) { check = value; Invalidate(); } } }
        public ActionTile(string id, string detail, Color fill, float k, Font fine)
        {
            this.id = id; this.detail = detail; this.fill = fill; this.k = k; this.fine = fine;
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) { down = false; Invalidate(); } base.OnMouseCaptureChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Width / k, h = Height / k; g.ScaleTransform(k, k);
            Color face = (check && id != "sound") ? Color.FromArgb(215, 228, 211) : fill;
            if (down) face = ControlPaint.Dark(face, .08f); else if (hover) face = ControlPaint.Light(face, .24f);
            bool footer = id == "exit" || id == "work" || id == "stop";
            bool pill = id.StartsWith("size:") || id.StartsWith("focus:") || id == "water:toggle";
            using (GraphicsPath path = Rounded(new RectangleF(1, 1, w - 2, h - 2), detail == null ? 9 : 13))
            using (SolidBrush b = new SolidBrush(face)) g.FillPath(b, path);
            Color c = Enabled ? Ink : Color.FromArgb(176, 165, 149);
            if (id == "close")
            {
                using (Pen p = new Pen(Muted, 1.6f)) { g.DrawLine(p, 11, 11, 20, 20); g.DrawLine(p, 20, 11, 11, 20); }
            }
            else if (id == "sound")
            {
                Color iconColor = check ? Ink : Color.FromArgb(165, 154, 139);
                using (Pen p = new Pen(iconColor, 1.55f))
                {
                    p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawPolygon(p, new PointF[] {
                        new PointF(9, 13), new PointF(12.5f, 13), new PointF(16.5f, 9.5f),
                        new PointF(16.5f, 21.5f), new PointF(12.5f, 18), new PointF(9, 18)
                    });
                    if (check)
                    {
                        g.DrawArc(p, 16.5f, 12.2f, 4.2f, 6.6f, -55, 110);
                        g.DrawArc(p, 18.2f, 10.0f, 6.2f, 11.0f, -55, 110);
                    }
                    else
                    {
                        g.DrawLine(p, 19.2f, 12.5f, 24.0f, 18.5f);
                        g.DrawLine(p, 24.0f, 12.5f, 19.2f, 18.5f);
                    }
                }
            }
            else if (pill)
            {
                g.ResetTransform();
                var centerFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, Text, fine, ClientRectangle, c, centerFlags);
            }
            else
            {
                float x = detail != null ? 11 : footer ? 7 : 12, cy = detail != null ? 20 : h / 2;
                using (Pen p = new Pen(c, 1.65f))
                {
                    p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    GraphicsState saved = g.Save(); g.TranslateTransform(x, cy - 9);
                    DrawGlyph(g, p, id); g.Restore(saved);
                }
                g.ResetTransform();
                var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                Rectangle title = detail != null ? new Rectangle((int)(39 * k), (int)(6 * k), Width - (int)(41 * k), (int)(29 * k)) :
                    new Rectangle((int)((x + 26) * k), 0, Width - (int)((x + 27) * k), Height);
                TextRenderer.DrawText(g, Text, footer ? fine : Font, title, c, flags);
                if (detail != null) TextRenderer.DrawText(g, detail, fine, new Rectangle((int)(15 * k), (int)(39 * k), Width - (int)(23 * k), (int)(25 * k)), Muted, flags);
            }
            g.ResetTransform();
            if (Focused && ShowFocusCues) { Rectangle r = ClientRectangle; r.Inflate(-(int)(4 * k), -(int)(4 * k)); ControlPaint.DrawFocusRectangle(g, r, Muted, face); }
        }
        static void DrawGlyph(Graphics g, Pen p, string id)
        {
            switch (id)
            {
                case "toy":
                    g.DrawEllipse(p, 2, 5, 15, 11); g.DrawEllipse(p, 3, 1, 4, 6); g.DrawEllipse(p, 11, 1, 4, 6);
                    g.DrawLine(p, 5, 14, 4, 17); g.DrawLine(p, 14, 14, 15, 17); break;
                case "dinner":
                    g.DrawArc(p, 1, 4, 17, 12, 0, 180); g.DrawEllipse(p, 1, 5, 17, 4); g.DrawLine(p, 5, 16, 14, 16); break;
                case "pet":
                    g.DrawEllipse(p, 5, 8, 9, 8); g.DrawEllipse(p, 1, 5, 3, 4); g.DrawEllipse(p, 6, 1, 3, 4); g.DrawEllipse(p, 12, 2, 3, 4); g.DrawEllipse(p, 16, 6, 2.5f, 3.5f); break;
                case "paw":
                    g.DrawEllipse(p, 7, 5, 6, 4); g.DrawEllipse(p, 6, 2, 2, 2); g.DrawEllipse(p, 10, 1, 2, 2); g.DrawEllipse(p, 14, 2, 2, 2);
                    g.DrawBezier(p, 1, 13, 5, 10, 7, 14, 11, 13); g.DrawBezier(p, 11, 13, 14, 13, 16, 9, 18, 10);
                    g.DrawBezier(p, 18, 10, 17, 15, 10, 18, 5, 16); break;
                case "sleep":
                    g.DrawArc(p, 1, 1, 15, 15, 70, 236); g.DrawBezier(p, 13, 2, 7, 9, 12, 14, 18, 12); g.DrawLine(p, 18, 12, 13, 16); break;
                case "pee":
                    g.DrawBezier(p, 9, 1, 8, 5, 3, 8, 3, 12); g.DrawBezier(p, 3, 12, 3, 19, 15, 19, 15, 12);
                    g.DrawBezier(p, 15, 12, 15, 8, 10, 4, 9, 1); g.DrawArc(p, 6, 9, 6, 5, 85, 85); break;
                case "poop":
                    g.DrawBezier(p, 8, 8, 12, 6, 11, 4, 10, 2); g.DrawBezier(p, 10, 2, 15, 4, 16, 7, 14, 9);
                    g.DrawBezier(p, 14, 9, 18, 10, 17, 13, 16, 13); g.DrawBezier(p, 16, 13, 20, 15, 17, 17, 15, 17);
                    g.DrawLine(p, 15, 17, 4, 17); g.DrawBezier(p, 4, 17, 0, 16, 1, 13, 4, 12);
                    g.DrawBezier(p, 4, 12, 3, 9, 5, 8, 8, 8); break;
                case "bee":
                    g.DrawEllipse(p, 2, 7, 15, 9); g.DrawEllipse(p, 4, 2, 6, 6); g.DrawEllipse(p, 9, 2, 6, 6); g.DrawLine(p, 7, 8, 7, 14); g.DrawLine(p, 11, 8, 11, 15); break;
                case "stop": g.DrawRectangle(p, 4, 4, 11, 11); break;
                case "exit": g.DrawLine(p, 3, 2, 3, 16); g.DrawLine(p, 3, 2, 9, 2); g.DrawLine(p, 3, 16, 9, 16); g.DrawLine(p, 8, 9, 18, 9); g.DrawLine(p, 14, 5, 18, 9); g.DrawLine(p, 14, 13, 18, 9); break;
                case "work": g.DrawRectangle(p, 1, 3, 17, 11); g.DrawLine(p, 9, 14, 9, 17); g.DrawLine(p, 6, 17, 13, 17); break;
            }
        }
    }
}
