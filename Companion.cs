using System;
using System.Drawing;

internal enum RubState { None, Started, Continuing }

// Only the current visit is remembered. Times are monotonic milliseconds.
internal sealed class Companion
{
    private readonly Random random = new Random();
    private DayPhase phase = DayPhase.Daytime;
    private string activity = "welcome";
    private long started, nextRest, nextWalk, nearSince = -1, lookAgain, departed = -1;
    private long nextPaw, padSince = -1, awaySince = -1;
    private long lastPetTapAt = -10000, rubUntil = -1, lastRubSampleAt = -10000;
    private int recentPetCount, rubTurns;
    private float rubDistance, rubDirX, rubDirY;
    private bool hasRubDir;
    private PointF rubPrev;
    private Point dwellPoint, invitePointer, padPointer;
    private int idleSeconds;
    private bool autoSleep, offeredHere, calledForPaw;
    private double walkX;
    private int targetX;
    public bool ManualSleep { get; private set; }
    public bool Left { get; private set; }
    public string Pose { get; private set; }
    public string Caption { get; private set; }
    public bool Sleeping { get { return ManualSleep || autoSleep; } }
    public bool OfferingPaw { get { return activity == "pawAsk" || activity == "pawHold"; } }
    public bool TakingToiletBreak { get { return activity == "pee" || activity == "poop"; } }
    public bool Rubbing { get { return activity == "rub"; } }
    internal ScentSearch Search { get; private set; }
    public int PawFrame { get; private set; }

    public Companion() { SetPose("gaze", "抬眼看你"); Schedule(0); }

    public void SetPhase(DayPhase current) { phase = current; }

    public void GentleNudge(long now, bool hungry)
    {
        if (Sleeping || TakingToiletBreak || OfferingPaw || Rubbing) return;
        if (hungry)
        {
            Begin("nudge", now);
            SetPose("gaze", "歪着头看你，有点饿了");
        }
        else
        {
            Begin("stretch", now);
            SetPose("yawn", "打了个小哈欠，陪你早点休息");
        }
    }

    private void SetPose(string pose, string caption)
    {
        Pose = pose;
        Caption = caption;
    }
    private void Schedule(long now)
    {
        int rMin, rMax, wMin, wMax;
        Circadian.RestRange(phase, out rMin, out rMax);
        Circadian.WalkRange(phase, out wMin, out wMax);
        nextRest = now + random.Next(rMin, rMax);
        nextWalk = now + random.Next(wMin, wMax);
    }
    private void Begin(string action, long now)
    {
        activity = action; started = now;
        if (action != "poop") Search = null;
        if (action == "idle") { Schedule(now); SetPose("sit", phase == DayPhase.LateNight ? "夜深安静陪着你" : "坐在你身边"); }
    }
    public void Reset(long now)
    {
        ManualSleep = autoSleep = false;
        nearSince = -1; lookAgain = now + 2200;
        ResetRubAccumulator();
        Begin("idle", now);
    }
    public void ResetRubAccumulator()
    {
        rubDistance = 0;
        rubTurns = 0;
        hasRubDir = false;
        lastRubSampleAt = -10000;
    }

    public void Pet(long now) { PetAt(now, PetZone.Back, Point.Empty, Point.Empty); }

    public string PetAt(long now, PetZone zone, Point foot, Point mouse)
    {
        bool asleep = Sleeping;
        bool wasOfferingPaw = OfferingPaw;
        if (asleep)
        {
            recentPetCount = 0;
            Reset(now);
            Begin("wake", now);
            return "被你轻轻摸醒啦。";
        }
        if (now - lastPetTapAt <= 2200) recentPetCount++;
        else recentPetCount = 1;
        lastPetTapAt = now;

        if (recentPetCount >= 3)
        {
            recentPetCount = 0;
            Reset(now);
            Begin("excited", now);
            SetPose("bow", "开心得尾巴摇个不停！");
            return "Lumi 开心得摇起尾巴啦！";
        }

        if (zone == PetZone.Paw)
        {
            if (wasOfferingPaw)
            {
                Reset(now);
                Begin("pawShake", now);
                SetPose("lick", "握住小爪啦，真乖");
                return "握住 Lumi 的小爪啦！";
            }
            if (foot != Point.Empty && mouse != Point.Empty)
            {
                InvitePaw(now, foot, mouse, true);
                return "她伸出小爪要和你握手～";
            }
        }

        Reset(now);
        switch (zone)
        {
            case PetZone.Head:
                Begin("petHead", now);
                SetPose("close", "眯起眼睛享受摸头");
                return null;
            case PetZone.Chin:
                Begin("petChin", now);
                SetPose("close", "挠下巴最舒服了");
                return null;
            case PetZone.Tail:
                if (foot != Point.Empty && mouse != Point.Empty && Math.Abs(mouse.X - foot.X) > 4)
                    Left = mouse.X < foot.X;
                Begin("petTail", now);
                SetPose("gaze", "咦，谁碰了我的尾巴？");
                return "咦，谁偷偷碰了她的尾巴？";
            default:
                Begin("pet", now);
                SetPose("close", "舒服得眯起了眼");
                return null;
        }
    }

    public RubState TrackRub(long now, PointF logicalPoint, PetZone zone)
    {
        if (Sleeping || TakingToiletBreak || OfferingPaw)
        {
            ResetRubAccumulator();
            return RubState.None;
        }
        if (zone != PetZone.Head && zone != PetZone.Chin && zone != PetZone.Back)
            return RubState.None;

        if (now - lastRubSampleAt > 550)
        {
            rubPrev = logicalPoint;
            lastRubSampleAt = now;
            rubDistance = 0;
            rubTurns = 0;
            hasRubDir = false;
            return RubState.None;
        }

        float dx = logicalPoint.X - rubPrev.X, dy = logicalPoint.Y - rubPrev.Y;
        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
        if (dist < 2.2f) return RubState.None;
        if (dist > 60f)
        {
            rubPrev = logicalPoint;
            lastRubSampleAt = now;
            return RubState.None;
        }

        float nx = dx / dist, ny = dy / dist;
        if (!hasRubDir)
        {
            rubDirX = nx; rubDirY = ny; hasRubDir = true;
        }
        else
        {
            float dot = nx * rubDirX + ny * rubDirY;
            if (dot < 0.35f)
            {
                rubTurns++;
                rubDirX = nx; rubDirY = ny;
            }
        }
        rubPrev = logicalPoint;
        lastRubSampleAt = now;
        rubDistance += dist;

        if (activity == "rub")
        {
            rubUntil = now + 720;
            return RubState.Continuing;
        }
        if (rubTurns >= 2 && rubDistance >= 52f)
        {
            rubDistance = 0;
            rubTurns = 0;
            hasRubDir = false;
            rubUntil = now + 850;
            nearSince = -1;
            Begin("rub", now);
            SetPose("close", "眯着眼享受你的顺毛～");
            return RubState.Started;
        }
        return RubState.None;
    }

    public void Rest(long now)
    {
        if (Sleeping) { Reset(now); Begin("wake", now); }
        else { Reset(now); ManualSleep = true; Begin("nap", now); }
    }
    public void FocusCompleteCelebrate(long now)
    {
        Reset(now);
        Begin("focusDone", now);
        SetPose("bow", "专注完成啦，起身伸个懒腰！");
    }

    public void Bee(long now) { Reset(now); Begin("bee", now); }
    public void StartToiletBreak(long now, bool poop)
    {
        if (Sleeping) return;
        Reset(now);
        Begin(poop ? "poop" : "pee", now);
        if (poop) Search = new ScentSearch(random, Left);
        SetPose("sniff", "低头嗅嗅地面");
    }
    public void RecordIdle(int seconds) { idleSeconds = seconds; }

    public void InvitePaw(long now, Point foot, Point mouse, bool called)
    {
        if (Sleeping) return;
        Left = mouse.X < foot.X;
        calledForPaw = called; offeredHere = true; nextPaw = now + 45000;
        invitePointer = mouse; padSince = awaySince = -1; PawFrame = 0;
        ResetRubAccumulator();
        Begin("pawAsk", now);
        SetPose("reach", "抬起前爪等你");
    }

    public void PauseAttention(long now)
    {
        nearSince = -1;
        ResetRubAccumulator();
        if (OfferingPaw || activity == "rub") Begin("idle", now);
    }

    static bool Moved(Point a, Point b, float distance)
    {
        return Math.Abs(a.X - b.X) > distance || Math.Abs(a.Y - b.Y) > distance;
    }

    bool ContinuePaw(long now, Point foot, float scale, Point mouse, bool near)
    {
        long age = now - started;
        float x = (mouse.X - foot.X) / scale, y = (mouse.Y - foot.Y) / scale;
        if (activity == "pawHold")
        {
            if (!PawGesture.UnderPad(x, y, Left, true)) return false;
            PawFrame = age < 450 ? 6 : 7;
            SetPose("reach", "把小爪搭在你手上");
            return true;
        }
        if (near || calledForPaw) awaySince = -1;
        else if (awaySince < 0) awaySince = now;
        if (awaySince >= 0 && now - awaySince >= 350) return false;
        if (age >= PawGesture.InvitationEnd) return false;
        PawFrame = PawGesture.FrameAt(age);
        SetPose("reach", age < PawGesture.LastStrokeEnd ? "用前爪连着扒拉你" : "伸着小爪等你接");
        // A cursor that originally summoned her can watch all three strokes.
        // Moving under her paw deliberately can catch it earlier.
        bool responding = age >= PawGesture.LastStrokeEnd || Moved(mouse, invitePointer, 5 * scale);
        if (responding && PawGesture.UnderPad(x, y, Left, false))
        {
            if (padSince < 0 || Moved(mouse, padPointer, 5 * scale)) { padSince = now; padPointer = mouse; }
            if (age >= 600 && now - padSince >= 170 && (PawFrame == 0 || PawFrame == 6))
            {
                Begin("pawHold", now); PawFrame = 6; awaySince = -1;
                SetPose("reach", "把小爪搭在你手上");
            }
        }
        else padSince = -1;
        return true;
    }

    public Point Tick(long now, int dt, Point foot, Rectangle area, float scale, Point mouse, bool mayRoam)
    {
        int sleepThreshold = Circadian.IdleSleepSeconds(phase);
        if (autoSleep && idleSeconds < sleepThreshold)
        {
            autoSleep = false; Begin("wake", now);
        }
        else if (!Sleeping && idleSeconds >= sleepThreshold && activity != "wake")
        {
            autoSleep = true; Begin("nap", now);
        }
        long age = now - started;
        float dx = (mouse.X - foot.X) / scale, dy = (mouse.Y - foot.Y) / scale + 78;
        bool near = dx * dx + dy * dy < 165 * 165;
        if (!near || !mayRoam || Sleeping)
        {
            nearSince = -1;
            if (!near) offeredHere = false;
        }
        else if (nearSince < 0 || Moved(mouse, dwellPoint, 12 * scale))
        {
            nearSince = now; dwellPoint = mouse;
        }
        if (Sleeping)
        {
            if (age < 1450) SetPose("yawn", "打了个大哈欠");
            else if (age < 2350) SetPose("close", "困得眯起了眼");
            else if (age < 3400) SetPose("lie", "把前爪伸好");
            else SetPose("sleep", "下巴搁在爪爪上");
            return foot;
        }
        switch (activity)
        {
            case "pee": case "poop":
                if (Search != null)
                {
                    foot = Search.Position(age, foot, area, scale);
                    Left = Search.FacingLeft;
                    if (age < Search.BraceAt)
                    {
                        if (Search.Walking(age)) SetPose("scent", "转着圈，边走边闻");
                        else SetPose("sniff", age >= Search.FoundAt ? "选好地方了，再闻闻" : "低头嗅嗅地面");
                        return foot;
                    }
                    age = age - Search.BraceAt + ToiletMotion.SniffEnds;
                }
                long riseAt = ToiletMotion.SquatStarts + ToiletMotion.RiseAt(activity == "poop");
                long standAt = riseAt + ToiletMotion.RiseDuration;
                if (age < ToiletMotion.SniffEnds) SetPose("sniff", "低头嗅嗅地面");
                else if (age < ToiletMotion.SquatStarts) SetPose("stand", "站稳前爪");
                else if (age < standAt) SetPose(activity, age >= riseAt ? "慢慢站起来" :
                    activity == "pee" ? "低低蹲着尿尿" : "弓起背拉屎");
                else if (age < standAt + ToiletMotion.StandAfter) SetPose("stand", "重新站稳了");
                else Reset(now);
                return foot;
            case "pawAsk": case "pawHold":
                if (mayRoam && ContinuePaw(now, foot, scale, mouse, near)) return foot;
                break;
            case "rub":
                if (now <= rubUntil)
                {
                    if (age < 2400) SetPose("close", "眯着眼享受你的顺毛～");
                    else SetPose("lie", "舒服得快融化啦～");
                    return foot;
                }
                if (now - rubUntil < 950)
                {
                    SetPose("lick", "满足地舔了舔嘴角");
                    return foot;
                }
                break;
            case "welcome":
                if (phase == DayPhase.Morning)
                {
                    if (age < 3100)
                    {
                        SetPose(age < 950 ? "yawn" : age < 2100 ? "bow" : "gaze",
                            age < 950 ? "早安，伸个大懒腰" : age < 2100 ? "元气满满迎接你" : "早安，今天也要一起哦");
                        return foot;
                    }
                }
                else if (phase == DayPhase.LateNight)
                {
                    if (age < 2600)
                    {
                        SetPose(age < 950 ? "lie" : "gaze", age < 950 ? "夜深啦，趴在你身旁" : "安静陪着你");
                        return foot;
                    }
                }
                else if (age < 2600) { SetPose(age < 700 ? "sit" : "gaze", "抬眼看你"); return foot; }
                break;
            case "nudge":
                if (age < 2800)
                {
                    SetPose(age < 1600 ? "gaze" : "sniff", age < 1600 ? "歪着头看你，有点饿了" : "闻了闻空气里的香味");
                    return foot;
                }
                break;
            case "wake":
                if (age < 3300) { SetPose(age < 850 ? "wake" : age < 2100 ? "stand" : "gaze", "醒来迎接你"); return foot; }
                break;
            case "pet":
                if (age < 5100) { SetPose(age < 650 ? "close" : age < 1550 ? "lie" : "paw", age < 650 ? "舒服得眯起了眼" : age < 1550 ? "顺着背毛趴下来" : "把小爪搭给你"); return foot; }
                break;
            case "petHead":
                if (age < 4800) { SetPose(age < 1400 ? "close" : age < 3400 ? "lie" : "gaze", age < 1400 ? "眯起眼睛享受摸头" : age < 3400 ? "舒服地侧躺下来" : "抬眼蹭蹭你"); return foot; }
                break;
            case "petChin":
                if (age < 3800) { SetPose(age < 1600 ? "close" : age < 2700 ? "lick" : "gaze", age < 1600 ? "挠下巴最舒服了" : age < 2700 ? "满足地舔了舔鼻尖" : "还想再挠一下"); return foot; }
                break;
            case "petTail":
                if (age < 2800) { SetPose(age < 1200 ? "gaze" : "bow", age < 1200 ? "咦，谁碰了我的尾巴？" : "翘着尾巴邀你玩！"); return foot; }
                break;
            case "pawShake":
                if (age < 2400) { SetPose(age < 1100 ? "lick" : "gaze", age < 1100 ? "握住小爪啦，真乖" : "歪头等你夸夸"); return foot; }
                break;
            case "excited":
                if (age < 3500) { SetPose(age < 1300 ? "bow" : age < 2500 ? "lick" : "gaze", age < 1300 ? "开心得尾巴摇个不停！" : age < 2500 ? "忍不住舔了舔鼻尖" : "眼睛亮晶晶地看着你"); return foot; }
                break;
            case "focusDone":
                if (age < 3600) { SetPose(age < 1500 ? "bow" : "gaze", age < 1500 ? "专注完成啦，起身伸个懒腰！" : "辛苦啦，休息一下吧～"); return foot; }
                break;
            case "bee":
                if (age < 13000) { SetPose("bee", "下巴靠着蜜蜂软圈"); return foot; }
                break;
            case "stretch":
                if (age < 5400) { SetPose(age < 1300 ? "yawn" : age < 2000 ? "close" : "lie", "伸了个懒腰"); return foot; }
                break;
            case "look":
                if (departed < 0 && !near) departed = now;
                if (mayRoam && age < 2300 && (departed < 0 || now - departed < 550))
                {
                    if (Math.Abs(dx) > 20) Left = dx < 0;
                    bool follow = departed >= 0 || age < 1350;
                    SetPose(follow ? "gaze" : "sniff", follow ? "目光跟着你" : "好奇地闻一闻");
                    return foot;
                }
                break;
            case "walk":
                if (mayRoam && age < 6000 && Math.Abs(foot.X - targetX) > 2)
                {
                    Left = targetX < foot.X;
                    double distance = Math.Min(Math.Abs(walkX - targetX), 0.034 * dt * scale);
                    walkX += Math.Sign(targetX - walkX) * distance;
                    SetPose("walk", "在附近走走");
                    return new Point((int)Math.Round(walkX), foot.Y);
                }
                break;
        }
        if (activity != "idle")
        {
            long pendingWalk = nextWalk;
            bool keepWalk = activity == "stretch" || activity == "look";
            Begin("idle", now);
            if (keepWalk) nextWalk = pendingWalk;
        }
        if (nearSince >= 0 && now - nearSince >= 3100 && !offeredHere && now >= nextPaw &&
            Math.Abs(dx) <= 105 && Math.Abs(dy) <= 85)
        {
            InvitePaw(now, foot, mouse, false);
        }
        else if (nearSince >= 0 && now - nearSince >= 550 && now >= lookAgain)
        {
            Left = dx < 0; departed = -1; lookAgain = now + 14000; Begin("look", now);
            SetPose("gaze", "耳朵朝向你");
        }
        else if (mayRoam && !near && now >= nextWalk)
        {
            int move = (int)(random.Next(36, 90) * scale);
            int left = area.Left + (int)(106 * scale), right = area.Right - (int)(106 * scale);
            targetX = Math.Max(left, Math.Min(right, foot.X + (random.Next(2) == 0 ? -move : move)));
            if (Math.Abs(foot.X - targetX) < move / 3)
                targetX = Math.Max(left, Math.Min(right, foot.X + (foot.X > (left + right) / 2 ? -move : move)));
            walkX = foot.X; Begin("walk", now);
        }
        else if (now >= nextRest) { Begin("stretch", now); }
        return foot;
    }
}
