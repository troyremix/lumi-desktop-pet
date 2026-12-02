using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Lumi 桌面伙伴")]
[assembly: AssemblyDescription("Lumi 的离线桌宠，摸摸、喂食、扔接和拔河")]
[assembly: AssemblyProduct("Lumi 桌面伙伴")]
[assembly: AssemblyVersion("1.3.0.0")]

internal static class Lumi
{
    [STAThread]
    private static void Main()
    {
        bool first;
        using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LumiCompanion_1186bd76", out first))
        {
            if (!first) { activate.Set(); return; }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new DogWindow(activate)) Application.Run(form);
        }
    }
}

internal sealed class DogWindow : Form
{
    const int FootX = 109, FootY = 163;
    internal static readonly RectangleF ArtBox = RectangleF.FromLTRB(FootX + Artwork.BoundsAtFeet.Left,
        FootY + Artwork.BoundsAtFeet.Top, FootX + Artwork.BoundsAtFeet.Right, FootY + Artwork.BoundsAtFeet.Bottom);
    readonly EventWaitHandle activate;
    readonly Stopwatch time = new Stopwatch();
    readonly Companion dog = new Companion();
    readonly Artwork art = new Artwork();
    readonly PetFx petFx = new PetFx();
    readonly CircadianTracker circadian = new CircadianTracker();
    readonly FocusCompanion focus = new FocusCompanion();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly LumiProfile profile;
    readonly SoundPack sounds;
    readonly LumiGame game;
    readonly NotifyIcon tray;
    readonly Icon icon;
    readonly ContextMenuStrip menu;
    readonly ToolStripMenuItem workItem, soundItem;
    readonly ToolStripMenuItem[] sizeItems = new ToolStripMenuItem[3];
    readonly ToolStripMenuItem focus25Item, focus45Item, focusStopItem;
    readonly ToolStripMenuItem[] waterItems = new ToolStripMenuItem[4];
    static readonly int[] WaterIntervals = { 0, 45, 60, 90 };
    LayeredSurface surface;
    Handbook panel;
    Notice notice;
    Point foot, pressedAt, dragStart, lastPresentOrigin;
    Screen screen;
    Rectangle area;
    float dpiScale, petScale;
    long lastTick, nextEnvironment, artSince, lastAction, lastRenderKey = long.MinValue;
    bool workMode, full, holding, dragging, started, closing, hasPresented;
    string artPose, status = "抬眼看你";
    bool facing;

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    static float MonitorScale(Point point)
    {
        uint x, y;
        if (GetDpiForMonitor(MonitorFromPoint(point, 2), 0, out x, out y) == 0 && x > 0) return Math.Max(.75f, x / 96f);
        using (Graphics dc = Graphics.FromHwnd(IntPtr.Zero)) return dc.DpiX / 96f;
    }

    static Screen FindSavedScreen(LumiProfile saved, Point fallbackMouse)
    {
        if (saved.HasPosition)
        {
            if (!string.IsNullOrEmpty(saved.MonitorDevice))
            {
                foreach (Screen s in Screen.AllScreens)
                    if (s.DeviceName == saved.MonitorDevice) return s;
            }
            return Screen.FromPoint(new Point(saved.FootX, saved.FootY));
        }
        return Screen.FromPoint(fallbackMouse);
    }

    public DogWindow(EventWaitHandle activate)
    {
        this.activate = activate;
        profile = Persistence.Load();
        sounds = new SoundPack(profile.SoundEnabled);
        Text = AccessibleName = "Lumi 桌面伙伴";
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false; TopMost = true; AutoScaleMode = AutoScaleMode.None; Cursor = Cursors.Hand;
        icon = Icon.ExtractAssociatedIcon(typeof(Lumi).Assembly.Location); Icon = icon;
        Point mouse = Cursor.Position;
        screen = FindSavedScreen(profile, mouse);
        area = screen.WorkingArea;
        Point samplePt = profile.HasPosition ? new Point(profile.FootX, profile.FootY) : new Point(area.Right - 40, area.Bottom - 40);
        RebuildDpi(MonitorScale(samplePt));
        foot = profile.HasPosition
            ? Fit(new Point(profile.FootX, profile.FootY))
            : Fit(new Point(area.Right - Px(143), area.Bottom - Px(22)));
        Location = Origin(foot);
        game = new LumiGame(this, delegate(string message) { Say(message, 4200); });
        game.RestoreState(profile.Fullness, profile.Energy);
        game.Milestone = OnGameMilestone;
        game.Sound = delegate(SoundCue cue) { PlayCue(cue, cue == SoundCue.Crunch || cue == SoundCue.Water ? 900 : 260, false); };
        game.LowNoseOffset = Offset("sniff", 0); game.MealNoseOffset = Offset("eat", 0);
        menu = new ContextMenuStrip();
        menu.Items.Add("打开互动手册", null, delegate { OpenPanel(); });
        menu.Items.Add("把 Lumi 带到这块屏幕", null, delegate { BringHere(); });
        ToolStripMenuItem sizeMenu = new ToolStripMenuItem("体型大小");
        string[] labels = { "小 (80%)", "标准 (100%)", "大 (125%)" };
        for (int i = 0; i < 3; i++)
        {
            int preset = i;
            sizeItems[i] = new ToolStripMenuItem(labels[i], null, delegate { Command("size:" + preset); });
            sizeMenu.DropDownItems.Add(sizeItems[i]);
        }
        SyncSizeChecks();
        menu.Items.Add(sizeMenu);
        ToolStripMenuItem focusMenu = new ToolStripMenuItem("专注陪跑");
        focus25Item = new ToolStripMenuItem("25 分钟专注", null, delegate { Command("focus:25"); });
        focus45Item = new ToolStripMenuItem("45 分钟专注", null, delegate { Command("focus:45"); });
        focusStopItem = new ToolStripMenuItem("结束专注", null, delegate { Command("focus:stop"); });
        focusMenu.DropDownItems.Add(focus25Item);
        focusMenu.DropDownItems.Add(focus45Item);
        focusMenu.DropDownItems.Add(focusStopItem);
        menu.Items.Add(focusMenu);
        ToolStripMenuItem waterMenu = new ToolStripMenuItem("一起喝水提醒");
        string[] waterLabels = { "关闭", "每 45 分钟", "每 60 分钟", "每 90 分钟" };
        for (int i = 0; i < WaterIntervals.Length; i++)
        {
            int mins = WaterIntervals[i];
            waterItems[i] = new ToolStripMenuItem(waterLabels[i], null, delegate { Command("water:" + mins); });
            waterMenu.DropDownItems.Add(waterItems[i]);
        }
        menu.Items.Add(waterMenu);
        focus.ConfigureWater(0, profile.WaterRemindMinutes);
        soundItem = new ToolStripMenuItem("轻柔音效", null, delegate { Command("sound"); });
        menu.Items.Add(soundItem);
        SyncCompanionMenus();
        workItem = new ToolStripMenuItem("工作模式", null, delegate { Command("work"); }); menu.Items.Add(workItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("结束游戏", null, delegate { Command("stop"); });
        menu.Items.Add("退出 Lumi", null, delegate { Close(); });
        tray = new NotifyIcon { Icon = icon, Text = "Lumi · 点我互动", ContextMenuStrip = menu };
        tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenPanel(); };
        timer.Interval = 53; timer.Tick += delegate { TickDog(); };
    }

    int Px(float n) { return (int)Math.Round(n * petScale); }
    Point Origin(Point p) { return new Point(p.X - Px(FootX), p.Y - Px(FootY)); }
    Point Fit(Point p) { return PetGround.Fit(p, area, petScale); }

    void SyncSizeChecks()
    {
        for (int i = 0; i < sizeItems.Length; i++)
            if (sizeItems[i] != null) sizeItems[i].Checked = profile.SizePreset == i;
    }

    void SyncCompanionMenus()
    {
        if (focus25Item != null) focus25Item.Checked = focus.FocusMinutes == 25;
        if (focus45Item != null) focus45Item.Checked = focus.FocusMinutes == 45;
        if (focusStopItem != null) focusStopItem.Enabled = focus.FocusActive;
        for (int i = 0; i < waterItems.Length; i++)
            if (waterItems[i] != null) waterItems[i].Checked = focus.WaterIntervalMinutes == WaterIntervals[i];
        if (soundItem != null) soundItem.Checked = profile.SoundEnabled;
    }

    void PlayCue(SoundCue cue, int minIntervalMs, bool allowDuringWork)
    {
        if (closing) return;
        bool muted = full || (!allowDuringWork && (workMode || focus.FocusActive));
        sounds.Play(cue, time.ElapsedMilliseconds, muted, minIntervalMs);
    }

    void SyncTrayTitle(long now)
    {
        string target = focus.FocusActive
            ? "Lumi · 专注陪跑 " + focus.RemainingText(now)
            : "Lumi · 点我互动";
        if (tray != null && tray.Text != target) tray.Text = target;
    }

    void SaveProfile()
    {
        if (profile == null) return;
        profile.HasPosition = true;
        profile.FootX = foot.X;
        profile.FootY = foot.Y;
        profile.MonitorDevice = screen != null ? screen.DeviceName : "";
        if (game != null)
        {
            profile.Fullness = game.FullnessExact;
            profile.Energy = game.EnergyExact;
        }
        Persistence.Save(profile);
    }

    void OnGameMilestone(string kind)
    {
        if (kind == "feed") { profile.FeedCount++; circadian.MarkFed(DateTime.Now); }
        else if (kind == "drink") { focus.SnoozeWaterAfterDrink(time.ElapsedMilliseconds); return; }
        else if (kind == "tugUserWin") profile.TugUserWins++;
        else if (kind == "tugLumiWin") profile.TugLumiWins++;
        SaveProfile();
    }

    void RebuildPetSurface()
    {
        if (surface != null) surface.Dispose();
        petScale = dpiScale * LumiProfile.SizeFactor(profile.SizePreset);
        ClientSize = new Size(Px(218), Px(171));
        surface = new LayeredSurface(ClientSize);
        InvalidateRenderCache();
    }

    void RebuildDpi(float nextDpi)
    {
        bool reopen = panel != null && panel.Visible;
        if (panel != null) panel.Dispose(); if (notice != null) notice.Dispose();
        dpiScale = nextDpi;
        RebuildPetSurface();
        panel = new Handbook(dpiScale, Command);
        notice = new Notice(dpiScale);
        if (reopen) OpenPanel();
    }

    void InvalidateRenderCache()
    {
        hasPresented = false;
        lastRenderKey = long.MinValue;
    }

    void SelectScreen(Point position)
    {
        Screen next = Screen.FromPoint(position);
        bool changed = next.DeviceName != screen.DeviceName;
        float dpi = MonitorScale(position);
        if (changed || next.WorkingArea != area || Math.Abs(dpi - dpiScale) > .01f)
        {
            if (game != null && game.Active) game.Cancel();
            if (dog.Search != null) dog.Reset(time.ElapsedMilliseconds);
        }
        area = next.WorkingArea; screen = next;
        if (Math.Abs(dpi - dpiScale) > .01f) RebuildDpi(dpi);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x80 | 0x08000000; return p; }
    }
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void WndProc(ref Message m)
    {
        // Layout and all art surfaces use the monitor containing the dog's paws.
        if (m.Msg == 0x02e0 && started) { m.Result = IntPtr.Zero; return; }
        base.WndProc(ref m);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e); if (started) return; started = true; time.Start();
        DateTime localNow = DateTime.Now;
        dog.SetPhase(Circadian.PhaseOf(localNow));
        Say(Circadian.StartupGreeting(localNow, profile.HasPosition), 6800);
        tray.Visible = true; TickDog(); timer.Start();
    }
    void Say(string words, int duration)
    {
        if (!full && !workMode) notice.Say(words, time.ElapsedMilliseconds, duration);
    }
    void SayNotice(string words, int duration)
    {
        if (!full) notice.Say(words, time.ElapsedMilliseconds, duration);
    }
    void ResetGame(long now)
    {
        if (game.Active) game.Cancel();
        dog.Reset(now);
    }

    void ApplySizePreset(int preset, long now)
    {
        if (preset < 0 || preset > 2 || profile.SizePreset == preset) return;
        profile.SizePreset = preset;
        SyncSizeChecks();
        if (game.Active) game.Cancel();
        if (dog.Search != null) dog.Reset(now);
        RebuildPetSurface();
        foot = Fit(foot);
        Location = Origin(foot);
        SaveProfile();
        if (panel.Visible) panel.Synchronize(status, dog.Sleeping, workMode, game.Active, profile.SizePreset, focus.FocusMinutes, focus.WaterEnabled, profile.SoundEnabled);
        Say("体型已切换为「" + LumiProfile.SizeLabel(preset) + "」。", 2200);
    }

    void StartOrToggleFocus(int minutes, long now)
    {
        if (focus.FocusActive && focus.FocusMinutes == minutes)
        {
            StopFocus(now, true);
            return;
        }
        focus.StartFocus(now, minutes);
        workMode = true; workItem.Checked = true;
        if (game.Active) game.Cancel();
        if (!dog.Sleeping) dog.Rest(now);
        holding = dragging = false; Capture = false;
        petFx.Clear();
        Ambient.ClickThrough(this, true);
        SyncCompanionMenus();
        SyncTrayTitle(now);
        SayNotice("开始 " + minutes + " 分钟专注陪跑，期间我会安静趴着不打扰你。", 3600);
    }

    void StopFocus(long now, bool announce)
    {
        focus.CancelFocus();
        if (workMode)
        {
            workMode = false; workItem.Checked = false;
            Ambient.ClickThrough(this, false);
        }
        if (dog.Sleeping) dog.Rest(now);
        SyncCompanionMenus();
        SyncTrayTitle(now);
        if (announce) Say("专注已结束，Lumi 回来陪你啦。", 2600);
    }

    void ApplyWaterInterval(int minutes, long now)
    {
        profile.WaterRemindMinutes = minutes;
        focus.ConfigureWater(now, minutes);
        SyncCompanionMenus();
        SaveProfile();
        if (panel.Visible) panel.Synchronize(status, dog.Sleeping, workMode, game.Active, profile.SizePreset, focus.FocusMinutes, focus.WaterEnabled, profile.SoundEnabled);
        if (minutes > 0) SayNotice("已开启「一起喝水」，每 " + minutes + " 分钟 Lumi 会去喝水并提醒你哦。", 3600);
        else SayNotice("已关闭喝水提醒。", 2200);
    }

    void ToggleSound()
    {
        profile.SoundEnabled = !profile.SoundEnabled;
        sounds.Enabled = profile.SoundEnabled;
        SyncCompanionMenus();
        SaveProfile();
        if (panel.Visible) panel.Synchronize(status, dog.Sleeping, workMode, game.Active, profile.SizePreset, focus.FocusMinutes, focus.WaterEnabled, profile.SoundEnabled);
        if (profile.SoundEnabled)
        {
            PlayCue(SoundCue.Paw, 0, true);
            SayNotice("轻柔音效已开启（工作模式下自动静音）。", 2800);
        }
        else SayNotice("轻柔音效已关闭。", 2000);
    }

    void Command(string id)
    {
        if (closing) return;
        if ((id == "pee" || id == "poop") && dog.Sleeping) return;
        long now = time.ElapsedMilliseconds; lastAction = now;
        dog.RecordIdle(0);
        if (id == "exit") { Close(); return; }
        if (id == "sound") { ToggleSound(); return; }
        if (id.StartsWith("size:"))
        {
            int preset;
            if (int.TryParse(id.Substring(5), out preset)) ApplySizePreset(preset, now);
            if (!full) UpdateFrame(now, 0);
            return;
        }
        if (id == "focus:25") { StartOrToggleFocus(25, now); InvalidateRenderCache(); if (!full) UpdateFrame(now, 0); return; }
        if (id == "focus:45") { StartOrToggleFocus(45, now); InvalidateRenderCache(); if (!full) UpdateFrame(now, 0); return; }
        if (id == "focus:stop") { StopFocus(now, true); InvalidateRenderCache(); if (!full) UpdateFrame(now, 0); return; }
        if (id == "water:toggle") { ApplyWaterInterval(focus.WaterEnabled ? 0 : 60, now); return; }
        if (id.StartsWith("water:"))
        {
            int mins;
            if (int.TryParse(id.Substring(6), out mins)) ApplyWaterInterval(mins, now);
            return;
        }
        if (id == "work")
        {
            workMode = !workMode; workItem.Checked = workMode;
            if (!workMode && focus.FocusActive) { focus.CancelFocus(); SyncCompanionMenus(); SyncTrayTitle(now); }
            if (game.Active) game.Cancel();
            if (!dog.ManualSleep) dog.Reset(now);
            holding = dragging = false; Capture = false;
            Ambient.ClickThrough(this, workMode); notice.ClearNotice();
            if (workMode) petFx.Clear();
            if (!workMode) Say("我在这里。", 2000);
        }
        else if (id == "stop") { ResetGame(now); Say("道具收好啦。", 2300); }
        else
        {
            // An explicit play or care action from the tray rejoins the pet.
            if (focus.FocusActive) { focus.CancelFocus(); SyncCompanionMenus(); SyncTrayTitle(now); }
            if (workMode) { workMode = false; workItem.Checked = false; Ambient.ClickThrough(this, false); }
            switch (id)
            {
                case "pet":
                    if (game.Active) game.Cancel();
                    dog.Pet(now); profile.PetCount++;
                    PlayCue(SoundCue.Paw, 420, false);
                    petFx.EmitHeart(art.ZoneAnchor(ArtBox, string.IsNullOrEmpty(artPose) ? "sit" : artPose, facing, PetZone.Head), now, 1);
                    break;
                case "paw":
                    if (game.Active) game.Cancel();
                    dog.InvitePaw(now, foot, Cursor.Position, true); break;
                case "pee": case "poop":
                    if (game.Active) game.Cancel();
                    dog.StartToiletBreak(now, id == "poop"); break;
                case "sleep":
                    if (game.Active) game.Cancel(); dog.Rest(now); break;
                case "bee": ResetGame(now); dog.Bee(now); break;
                case "toy": ResetGame(now); game.ShowToy(now, foot, area, petScale); break;
                case "dinner": ResetGame(now); game.ShowDinner(now, foot, area, petScale); break;
            }
        }
        InvalidateRenderCache();
        if (!full) UpdateFrame(now, 0);
    }

    void OpenPanel()
    {
        if (full || closing) return;
        lastAction = time.ElapsedMilliseconds;
        dog.PauseAttention(lastAction);
        panel.Synchronize(status, dog.Sleeping, workMode, game != null && game.Active, profile.SizePreset, focus.FocusMinutes, focus.WaterEnabled, profile.SoundEnabled);
        notice.ClearNotice(); panel.ShowNear(Bounds);
    }
    void BringHere()
    {
        long now = time.ElapsedMilliseconds;
        ResetGame(now); lastAction = now;
        Point mouse = Cursor.Position; SelectScreen(mouse); foot = Fit(new Point(mouse.X, mouse.Y + Px(70)));
        SaveProfile();
        InvalidateRenderCache();
        nextEnvironment = 0; TickDog();
        if (panel.Visible) OpenPanel();
    }
    void TickDog()
    {
        if (closing) return;
        long now = time.ElapsedMilliseconds;
        int elapsed = (int)Math.Min(140, Math.Max(0, now - lastTick)); lastTick = now;
        if (now >= nextEnvironment)
        {
            SelectScreen(foot); foot = Fit(foot);
            DateTime localNow = DateTime.Now;
            dog.SetPhase(Circadian.PhaseOf(localNow));
            int idle = (int)Math.Min(Ambient.IdleSeconds(), (now - lastAction) / 1000);
            dog.RecordIdle(idle);
            if (idle >= 180 && game.Active) game.Cancel();
            SetFullscreen(Ambient.FullscreenOn(screen));
            int completedMins;
            if (focus.PollFocusCompleted(now, out completedMins))
            {
                workMode = false; workItem.Checked = false;
                Ambient.ClickThrough(this, false);
                dog.FocusCompleteCelebrate(now);
                profile.FocusCount++;
                SaveProfile();
                SyncCompanionMenus();
                SyncTrayTitle(now);
                petFx.EmitHeart(art.ZoneAnchor(ArtBox, "bow", facing, PetZone.Head), now, 3);
                PlayCue(SoundCue.Chime, 500, true);
                SayNotice("恭喜完成 " + completedMins + " 分钟专注！起身喝口水，和 Lumi 玩会儿吧～", 6200);
                InvalidateRenderCache();
            }
            else if (focus.FocusActive)
            {
                SyncTrayTitle(now);
            }
            bool canAutoAction = !full && !workMode && !focus.FocusActive && !game.Active && !dog.Sleeping && !dog.OfferingPaw &&
                !dog.TakingToiletBreak && !dog.Rubbing && !holding && !panel.Visible && !menu.Visible;
            if (focus.PollWaterDue(now, canAutoAction))
            {
                dog.Reset(now);
                game.ShowAutoWaterDrink(now, foot, area, petScale);
                InvalidateRenderCache();
            }
            else if (canAutoAction && dog.Pose == "sit")
            {
                string reminder = circadian.PollReminder(localNow, now, game.FullnessExact, true);
                if (!string.IsNullOrEmpty(reminder))
                {
                    dog.GentleNudge(now, reminder.IndexOf("饭") >= 0);
                    Say(reminder, 5400);
                    InvalidateRenderCache();
                }
            }
            nextEnvironment = now + 570;
        }
        if (activate.WaitOne(0)) OpenPanel();
        if (full) { timer.Interval = 400; return; }
        UpdateFrame(now, elapsed);
        bool lively = game.Active || dog.OfferingPaw || dog.TakingToiletBreak || dog.Rubbing || petFx.Active || dragging ||
            art.InTransition(now) || now - artSince < 320 || artPose == "walk";
        if (lively) timer.Interval = 30;
        else if (dog.Sleeping || workMode) timer.Interval = 200;
        else timer.Interval = 85;
    }
    void SetFullscreen(bool hide)
    {
        if (hide == full) return;
        full = hide;
        if (full)
        {
            holding = dragging = false; Capture = false; game.Cancel(); dog.PauseAttention(time.ElapsedMilliseconds);
            petFx.Clear();
            if (dog.TakingToiletBreak) dog.Reset(time.ElapsedMilliseconds);
            panel.Hide(); notice.ClearNotice(); Hide();
        }
        else
        {
            InvalidateRenderCache();
            Location = Origin(foot); Show(); Ambient.ClickThrough(this, workMode);
        }
    }
    static string Picture(string pose)
    {
        switch (pose) { case "idle": return "sit"; case "watch": return "gaze"; case "tired": return "lie"; case "drink": return "eat"; default: return pose; }
    }
    PointF Offset(string pose, long now)
    {
        PointF p = art.Muzzle(ArtBox, pose, false, 500, now);
        return new PointF(p.X - FootX, p.Y - FootY);
    }
    void UpdateFrame(long now, int dt)
    {
        if (game.Active) game.MouthOffset = Offset(Picture(game.Pose), now);
        foot = game.Tick(now, foot, area, petScale);
        string pose; bool left;
        if (game.Active) { pose = Picture(game.Pose); left = game.FacingLeft; status = game.Description; }
        else
        {
            if (!holding) foot = dog.Tick(now, dt, foot, area, petScale, Cursor.Position, !workMode && !panel.Visible && !menu.Visible);
            pose = dog.Pose; left = dog.Left;
            status = focus.FocusActive ? ("专注陪跑 · 剩余 " + focus.RemainingText(now))
                : workMode ? "工作模式 · 安静陪你" : dog.Caption;
        }
        foot = Fit(foot);
        if (pose == "reach" && artPose != "reach") Say("把鼠标停在小爪下面，或点点她的头。", 3800);
        if (pose != artPose || left != facing) { artPose = pose; artSince = now; facing = left; }
        Point origin = Origin(foot);
        if (Location != origin) Location = origin;

        long renderKey;
        if (pose == "scent" && dog.Search != null)
            renderKey = (9L << 56) | ((long)dog.Search.Heading << 24) | ((long)dog.Search.Step << 8) | (left ? 1L : 0L);
        else
            renderKey = art.RenderKey(pose, left, now - artSince, now, pose == "reach" ? dog.PawFrame : -1);
        long fxHash = petFx.RenderHash(now);
        if (renderKey != long.MinValue) renderKey ^= fxHash;

        bool needPresent = !hasPresented || renderKey == long.MinValue || renderKey != lastRenderKey || origin != lastPresentOrigin;
        if (needPresent)
        {
            using (Graphics g = Graphics.FromImage(surface.Canvas))
            {
                g.Clear(Color.Transparent); g.ScaleTransform(petScale, petScale);
                art.DrawGroundShadow(g, ArtBox, pose, left, now - artSince, now);
                if (pose == "reach") art.DrawRaisedPaw(g, ArtBox, left, dog.PawFrame, now);
                else if (pose == "scent" && dog.Search != null) art.DrawScent(g, ArtBox, dog.Search.Heading, dog.Search.Step, left, now);
                else art.Draw(g, ArtBox, pose, left, now - artSince, now);
                petFx.Draw(g, now);
            }
            surface.Present(Handle, origin);
            hasPresented = true;
            lastPresentOrigin = origin;
            long postKey = (pose == "scent" && dog.Search != null)
                ? ((9L << 56) | ((long)dog.Search.Heading << 24) | ((long)dog.Search.Step << 8) | (left ? 1L : 0L))
                : art.RenderKey(pose, left, now - artSince, now, pose == "reach" ? dog.PawFrame : -1);
            lastRenderKey = postKey == long.MinValue ? long.MinValue : (postKey ^ petFx.RenderHash(now));
        }
        if (game.Active)
        {
            PointF bite = art.Muzzle(ArtBox, pose, left, now - artSince, now);
            game.AlignMouth(new Point(origin.X + Px(bite.X), origin.Y + Px(bite.Y)));
        }
        int head = (pose == "paw" || pose == "sleep" || pose == "bow") ? 56 : 3;
        if (!panel.Visible) notice.Sync(new Point(foot.X, origin.Y + Px(head)), area, now);
        if (panel.Visible) panel.Synchronize(status, dog.Sleeping, workMode, game.Active, profile.SizePreset, focus.FocusMinutes, focus.WaterEnabled, profile.SoundEnabled);
    }
    void PetAtZone(PetZone zone, PointF logicalPos, Point screenMouse)
    {
        if (closing || workMode || full) return;
        long now = time.ElapsedMilliseconds; lastAction = now;
        dog.RecordIdle(0);
        if (game.Active) game.Cancel();
        string hint = dog.PetAt(now, zone, foot, screenMouse);
        profile.PetCount++;
        int hearts = (hint != null && hint.IndexOf("摇起尾巴") >= 0) ? 3 : 1;
        PlayCue(hearts >= 3 ? SoundCue.Chime : SoundCue.Paw, 420, false);
        petFx.EmitHeart(logicalPos, now, hearts);
        if (!string.IsNullOrEmpty(hint)) Say(hint, 2800);
        InvalidateRenderCache();
        if (!full) UpdateFrame(now, 0);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); if (e.Button != MouseButtons.Left || workMode) return;
        if (panel.Visible) panel.Hide(); lastAction = time.ElapsedMilliseconds;
        if (game.TryChooseWell(PointToScreen(e.Location), lastAction)) return;
        holding = true; dragging = false; pressedAt = Cursor.Position; dragStart = foot; Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!holding)
        {
            if (workMode || full || game.Active || panel.Visible || menu.Visible) return;
            long now = time.ElapsedMilliseconds;
            PointF logical = new PointF(e.X / petScale, e.Y / petScale);
            PetZone zone = art.DetectZone(ArtBox, string.IsNullOrEmpty(artPose) ? "sit" : artPose, facing, logical);
            RubState rub = dog.TrackRub(now, logical, zone);
            if (rub == RubState.Started)
            {
                lastAction = now; dog.RecordIdle(0); profile.PetCount++;
                PlayCue(SoundCue.Paw, 420, false);
                petFx.EmitHeart(logical, now, 2);
                Say("眯着眼享受你的顺毛～", 2600);
                InvalidateRenderCache();
                UpdateFrame(now, 0);
            }
            else if (rub == RubState.Continuing)
            {
                lastAction = now; dog.RecordIdle(0);
                petFx.EmitRub(logical, now);
            }
            return;
        }
        Point p = Cursor.Position; int dx = p.X - pressedAt.X, dy = p.Y - pressedAt.Y;
        if (!dragging)
        {
            if (Math.Abs(dx) <= SystemInformation.DragSize.Width / 2 && Math.Abs(dy) <= SystemInformation.DragSize.Height / 2) return;
            dragging = true;
            if (game.Active) game.Cancel();
            if (!dog.ManualSleep) dog.Reset(time.ElapsedMilliseconds);
            notice.ClearNotice();
        }
        SelectScreen(p); foot = Fit(new Point(dragStart.X + dx, dragStart.Y + dy));
        Location = Origin(foot);
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        dog.ResetRubAccumulator();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right && !workMode) { if (panel.Visible) panel.Hide(); else OpenPanel(); return; }
        if (e.Button != MouseButtons.Left || !holding) return;
        bool moved = dragging; holding = dragging = false; Capture = false;
        if (!moved)
        {
            PointF logical = new PointF(e.X / petScale, e.Y / petScale);
            PetZone zone = art.DetectZone(ArtBox, string.IsNullOrEmpty(artPose) ? "sit" : artPose, facing, logical);
            PetAtZone(zone, logical, Cursor.Position);
        }
        else SaveProfile();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    { base.OnMouseCaptureChanged(e); if (!Capture) holding = dragging = false; }
    protected override void Dispose(bool disposing)
    {
        if (disposing && !closing)
        {
            closing = true;
            SaveProfile();
            timer.Stop(); timer.Dispose(); tray.Visible = false; tray.Dispose(); menu.Dispose();
            game.Dispose(); panel.Dispose(); notice.Dispose(); surface.Dispose(); art.Dispose(); sounds.Dispose(); icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
