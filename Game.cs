using System;
using System.Diagnostics;
using System.Drawing;

internal enum LumiProp { Plush, Bowls }

internal interface ILumiProps : IDisposable
{
    void Paint(LumiProp kind, Point center, float scale, int angle, int food, int ripples, bool mirror, int tugCue);
    void Clear();
}

internal sealed class LumiGame : IDisposable
{
    enum Stage { Off, Ready, Held, Watch, Chase, Catch, Return, Offer, Tug, Victory, Back, Bow,
        Dinner, Approach, Sniff, Eat, Drink, Lick, Refuse, Tired }
    readonly Action<string> tell;
    readonly ILumiProps props;
    readonly Stopwatch inputClock = Stopwatch.StartNew();
    PointF lowNose = new PointF(42, -21), mealNose = new PointF(42, -21);
    Stage stage;
    Rectangle area;
    PointF foot, item, station, hand, press, gripOffset, origin, velocity, target, lapStart, lapCenter;
    float scale = 1, energy = 100, fullness = 21, food = 100, mealStart, portion, angle, floor;
    float lapRadiusX, lapRadiusY;
    long last = -1, stamp, entered, lastPointer, lastMove, gripCycle, emptyBowlTapAt = -10000;
    bool left, inFlight, bounced, drinking, captured, won, gripLoose;
    PointF looseStart;
    PointF dinnerWaypoint;
    bool circleStand, faceLeftAtWell, autoDismissDinner;
    long autoDismissAt = -1;
    // Stand at the near side of the opening so her forepaws stay on the floor.
    const float WellCenterOffset = 33, MouthOffsetTowardEdge = 10;

    public LumiGame(System.Windows.Forms.Form pet, Action<string> hint)
    {
        tell = hint ?? delegate { };
        props = new LumiPropWindow(pet, delegate(Point p) { Press(p, InputTime()); },
            delegate(Point p) { Drag(p, InputTime()); }, delegate(Point p) { Release(p, InputTime()); },
            delegate { Cancel(); tell("道具收好啦。"); });
        MouthOffset = new PointF(43, -69);
    }

    internal LumiGame(Action<string> hint, ILumiProps view)
    {
        tell = hint ?? delegate { };
        props = view;
        MouthOffset = new PointF(43, -69);
    }

    public Action<string> Milestone { get; set; }
    public Action<SoundCue> Sound { get; set; }
    public PointF MouthOffset { get; set; }
    public PointF LowNoseOffset { get { return lowNose; } set { lowNose = value; } }
    public PointF MealNoseOffset { get { return mealNose; } set { mealNose = value; } }
    public bool Active { get { return stage != Stage.Off; } }
    public bool FacingLeft { get { return left; } }
    public int Energy { get { return (int)Math.Round(energy); } }
    public int Fullness { get { return (int)Math.Round(fullness); } }
    public float EnergyExact { get { return energy; } }
    public float FullnessExact { get { return fullness; } }
    public bool GripLoose { get { return stage == Stage.Tug && gripLoose; } }
    public int FoodLevel { get { return (int)Math.Round(food); } }

    public void RestoreState(float savedFullness, float savedEnergy)
    {
        fullness = Limit(savedFullness, 0f, 100f);
        energy = Limit(savedEnergy, 0f, 100f);
    }

    internal void SetFoodForTest(float level) { food = Limit(level, 0f, 100f); }

    public string Description
    {
        get
        {
            switch (stage)
            {
                case Stage.Ready: case Stage.Held: return "等你抛出小布偶";
                case Stage.Watch: return "盯住了飞出去的布偶";
                case Stage.Chase: return "追着布偶跑";
                case Stage.Catch: return "低头咬住布偶";
                case Stage.Return: return "叼着布偶跑回来";
                case Stage.Offer: return "叼着布偶等你接";
                case Stage.Tug: return gripLoose ? "松口换个位置咬" : "咬着布偶和你拔河";
                case Stage.Victory: return "叼着战利品兜圈子";
                case Stage.Back: return "放下布偶，退后两步";
                case Stage.Bow: return "翘着尾巴邀你再玩";
                case Stage.Dinner: return "守着她的小饭桌";
                case Stage.Approach: return drinking ? "朝水碗走去" : "朝粮碗走去";
                case Stage.Sniff: return drinking ? "低头闻闻水碗" : "低头闻闻狗粮";
                case Stage.Eat: return "嚼着碗里的狗粮";
                case Stage.Drink: return "小口喝着水";
                case Stage.Lick: return "舔了舔鼻尖";
                case Stage.Refuse: return "肚子饱饱，闻一下就好";
                case Stage.Tired: return "歇口气，再陪你玩";
                default: return "坐在你身边";
            }
        }
    }
    public string Pose
    {
        get
        {
            switch (stage)
            {
                case Stage.Watch: case Stage.Held: case Stage.Ready: return "watch";
                case Stage.Chase: case Stage.Approach: return "run";
                case Stage.Catch: case Stage.Sniff: return "sniff";
                case Stage.Return: case Stage.Victory: case Stage.Offer: return "carry";
                case Stage.Tug: return "tug";
                case Stage.Back: return "walk";
                case Stage.Bow: return "bow";
                case Stage.Eat: return "eat";
                case Stage.Drink: return "drink";
                case Stage.Lick: return "lick";
                case Stage.Refuse: return "watch";
                case Stage.Tired: return "tired";
                default: return "idle";
            }
        }
    }

    bool Carries { get { return stage == Stage.Return || stage == Stage.Offer || stage == Stage.Tug || stage == Stage.Victory; } }
    bool AtDinner { get { return stage >= Stage.Dinner && stage <= Stage.Refuse; } }
    long InputTime() { return Math.Max(0, last) + Math.Min(250, inputClock.ElapsedMilliseconds - stamp); }
    static float Limit(float x, float lo, float hi) { return Math.Max(lo, Math.Min(hi, x)); }
    static PointF Add(PointF p, float dx, float dy) { return new PointF(p.X + dx, p.Y + dy); }
    static float Dist(PointF a, PointF b)
    {
        float x = a.X - b.X, y = a.Y - b.Y;
        return (float)Math.Sqrt(x * x + y * y);
    }
    float Direction { get { return left ? -1f : 1f; } }
    float FitAxis(float point, float start, float extent, float a, float b)
    {
        return a + b >= extent ? start + extent / 2 : Limit(point, start + a, start + extent - b);
    }
    PointF FitFoot(PointF p)
    {
        return new PointF(FitAxis(p.X, area.Left, area.Width, 106 * scale, 106 * scale),
            FitAxis(p.Y, area.Top, area.Height, 163 * scale, 8 * scale));
    }
    PointF FitItem(PointF p, bool bowl)
    {
        float halfX = (bowl ? 74 : 36) * scale, halfY = (bowl ? 34 : 29) * scale;
        return new PointF(FitAxis(p.X, area.Left, area.Width, halfX, halfX),
            FitAxis(p.Y, area.Top, area.Height, halfY, halfY));
    }
    void Set(Stage next, long now) { stage = next; entered = now; }
    void FireMilestone(string name) { if (Milestone != null) Milestone(name); }
    void PlaySound(SoundCue cue) { if (Sound != null) Sound(cue); }
    void Context(long now, Point dogFoot, Rectangle bounds, float s)
    {
        last = now;
        stamp = inputClock.ElapsedMilliseconds;
        area = bounds; scale = Math.Max(.5f, s); foot = dogFoot;
    }

    public void ShowToy(long now, Point dogFoot, Rectangle bounds, float s)
    {
        Cancel();
        Context(now, dogFoot, bounds, s);
        float side = area.Right - foot.X > foot.X - area.Left ? 1 : -1;
        item = FitItem(Add(foot, side * 115 * scale, -27 * scale), false);
        item.Y = ReachHeight(item.Y, lowNose.Y, lowNose.Y);
        left = item.X < foot.X;
        angle = -8;
        Set(Stage.Ready, now);
        Display();
        tell("拖住粉色布偶，往远处一甩再松手。");
    }
    public void ShowDinner(long now, Point dogFoot, Rectangle bounds, float s)
    {
        Cancel();
        Context(now, dogFoot, bounds, s);
        float side = area.Right - foot.X > foot.X - area.Left ? 1 : -1;
        station = FitItem(Add(foot, side * 150 * scale, -24 * scale), true);
        // Leave standing room beyond both ends of the double bowl whenever the screen allows it.
        float margin = (106 + WellCenterOffset + MouthOffsetTowardEdge + Math.Max(Math.Abs(lowNose.X), Math.Abs(mealNose.X))) * scale;
        station.X = FitAxis(station.X, area.Left, area.Width, margin, margin);
        station.Y = ReachHeight(station.Y - 5 * scale, lowNose.Y, mealNose.Y) + 5 * scale;
        station = FitItem(station, true);
        left = station.X < foot.X;
        item = station;
        food = 100;
        emptyBowlTapAt = -10000;
        autoDismissDinner = false;
        autoDismissAt = -1;
        Set(Stage.Dinner, now);
        Display();
        tell("点左边的粮碗吃饭，点右边的水碗喝水。");
    }
    public void ShowAutoWaterDrink(long now, Point dogFoot, Rectangle bounds, float s)
    {
        ShowDinner(now, dogFoot, bounds, s);
        autoDismissDinner = true;
        autoDismissAt = -1;
        drinking = true;
        left = true;
        target = GroundTarget(MealContact(true), lowNose);
        faceLeftAtWell = left;
        circleStand = (foot.X < station.X) != (target.X < station.X);
        if (circleStand)
        {
            float detour = 62 * scale;
            PointF back = Add(station, 0, -detour);
            dinnerWaypoint = FitFoot(back.Y >= area.Top + 163 * scale ? back : Add(station, 0, detour));
        }
        Set(Stage.Approach, now);
        tell("Lumi 去喝水啦，咕噜咕噜……你也记得喝一口水哦～");
    }

    public void Cancel()
    {
        stage = Stage.Off;
        captured = inFlight = won = gripLoose = autoDismissDinner = false;
        autoDismissAt = -1;
        emptyBowlTapAt = -10000;
        props.Clear();
    }
    public void Dispose() { Cancel(); props.Dispose(); }

    public void AlignMouth(Point actualScreenMouth)
    {
        if (!Carries) return;
        float pop = (stage == Stage.Tug && gripLoose) ? 4f : 0f;
        item = Add(actualScreenMouth, Direction * (13 + pop) * scale, 6 * scale);
        Display();
    }
    PointF GripSite()
    {
        float pop = (stage == Stage.Tug && gripLoose) ? 4f : 0f;
        return Add(foot, Direction * (Math.Abs(MouthOffset.X) + 13 + pop) * scale, (MouthOffset.Y + 6) * scale);
    }
    void Display()
    {
        if (!Active) return;
        LumiPropWindow window = props as LumiPropWindow;
        if (window != null) window.Interactive = !inFlight;
        int ripple = stage == Stage.Drink ? (int)(Math.Max(0, last - entered) / 130) % 6 + 1 : 0;
        int tugCue = (stage == Stage.Tug && gripLoose) ? (left ? -1 : 1) : 0;
        props.Paint(AtDinner ? LumiProp.Bowls : LumiProp.Plush, Point.Round(AtDinner ? station : item),
            scale, (int)Math.Round(angle / 3) * 3, (int)food / 5 * 5, ripple, Carries && left, tugCue);
    }
    bool MoveTo(PointF p, float speed, float dt, bool turn)
    {
        p = FitFoot(p);
        float dx = p.X - foot.X, dy = p.Y - foot.Y, d = Dist(p, foot), step = speed * scale * dt;
        if (turn && Math.Abs(dx) > 2 * scale) left = dx < 0;
        if (d <= step + .01f) { foot = p; return true; }
        foot = Add(foot, dx / d * step, dy / d * step);
        return false;
    }
    float ReachHeight(float y, float nose1, float nose2)
    {
        PointF top = FitFoot(new PointF(0, area.Top));
        PointF bottom = FitFoot(new PointF(0, area.Bottom));
        float min = top.Y + Math.Max(nose1, nose2) * scale, max = bottom.Y + Math.Min(nose1, nose2) * scale;
        return min <= max ? Limit(y, min, max) : (min + max) / 2;
    }
    PointF GroundTarget(PointF prop, PointF nose)
    {
        float reach = Math.Abs(nose.X) * scale;
        PointF preferred = Add(prop, -Direction * reach, -nose.Y * scale);
        PointF other = Add(prop, Direction * reach, -nose.Y * scale);
        if (Math.Abs(FitFoot(other).X - other.X) + .1f < Math.Abs(FitFoot(preferred).X - preferred.X))
        {
            left = !left;
            preferred = other;
        }
        return FitFoot(preferred);
    }
    PointF Well(bool water) { return Add(station, (water ? WellCenterOffset : -WellCenterOffset) * scale, -5 * scale); }
    PointF MealContact(bool water)
    {
        return Add(Well(water), (water ? MouthOffsetTowardEdge : -MouthOffsetTowardEdge) * scale, 0);
    }

    internal bool TryChooseWell(Point p, long now)
    {
        if (!AtDinner) return false;
        bool water = p.X >= station.X;
        PointF well = Well(water);
        float x = (p.X - well.X) / (30 * scale), y = (p.Y - well.Y) / (16 * scale);
        if (x * x + y * y > 1.16f) return false;
        autoDismissDinner = false;
        autoDismissAt = -1;
        if (stage != Stage.Dinner) return true;
        bool refilled = false;
        if (!water && food < 1)
        {
            if (now - emptyBowlTapAt <= 1200)
            {
                food = 100;
                emptyBowlTapAt = -10000;
                refilled = true;
                PlaySound(SoundCue.Refill);
                Display();
                if (fullness >= 78)
                {
                    tell("哗啦——狗粮添满啦，等她饿了再来吃。");
                    return true;
                }
            }
            else
            {
                emptyBowlTapAt = now;
                tell("粮碗空啦，双击粮碗就能直接添满狗粮。");
                return true;
            }
        }
        drinking = water;
        // Face inward from the outer side, keeping her paws clear of the other well.
        left = water;
        target = GroundTarget(MealContact(water), lowNose);
        faceLeftAtWell = left;
        circleStand = (foot.X < station.X) != (target.X < station.X);
        if (circleStand)
        {
            float detour = 62 * scale;
            PointF back = Add(station, 0, -detour);
            dinnerWaypoint = FitFoot(back.Y >= area.Top + 163 * scale ? back : Add(station, 0, detour));
        }
        Set(Stage.Approach, now);
        if (refilled) tell("哗啦——添满狗粮啦，Lumi 闻到香味跑过来了！");
        else tell(water ? "Lumi 听见了水声。" : "Lumi 闻到狗粮的香味了。");
        return true;
    }

    internal void Press(Point p, long now)
    {
        if (!Active) return;
        if (AtDinner)
        {
            TryChooseWell(p, now);
            return;
        }
        if (stage == Stage.Tired || stage == Stage.Catch) return;
        hand = press = p;
        gripOffset = new PointF(item.X - p.X, item.Y - p.Y);
        velocity = PointF.Empty;
        lastPointer = lastMove = now;
        captured = true;
        inFlight = false;
        won = false;
        if (Carries)
        {
            gripLoose = false;
            gripCycle = -1;
            Set(Stage.Tug, now);
            PlaySound(SoundCue.Squeak);
            tell("抓紧！看到金色箭头提示她换嘴时，往外一拉。");
        }
        else
        {
            origin = item;
            left = item.X < foot.X;
            Set(Stage.Held, now);
        }
    }
    internal void Drag(Point p, long now)
    {
        if (!captured || !Active) return;
        float dx = p.X - hand.X, dy = p.Y - hand.Y;
        if (dx == 0 && dy == 0) return;
        float dt = Math.Max(.009f, (now - lastPointer) / 1000f);
        float weight = dt > .12f ? 1 : .72f;
        float vmax = 940 * scale;
        velocity.X = Limit(velocity.X * (1 - weight) + dx / dt * weight, -vmax, vmax);
        velocity.Y = Limit(velocity.Y * (1 - weight) + dy / dt * weight, -vmax, vmax);
        hand = p; lastPointer = lastMove = now;
        if (stage == Stage.Tug)
        {
            CheckGrip(now);
            float pull = (hand.X - looseStart.X) * Direction;
            if (gripLoose && pull > 13 * scale)
            {
                Set(Stage.Held, now);
                won = true;
                gripLoose = false;
                energy = Math.Max(0, energy - 3);
                press = origin = p;
                gripOffset = new PointF(Limit(item.X - p.X, -15 * scale, 15 * scale), 0);
                velocity = PointF.Empty;
                FireMilestone("tugUserWin");
                PlaySound(SoundCue.Squeak);
                tell("你赢啦！再甩一次，或者松手放下布偶。");
            }
        }
        if (stage == Stage.Held)
        {
            item = FitItem(Add(p, gripOffset.X, gripOffset.Y), false);
            left = item.X < foot.X;
            angle = Limit(velocity.X / scale / 28, -28, 28);
            Display();
        }
    }
    internal void Release(Point p, long now)
    {
        if (!captured) return;
        Drag(p, now);
        captured = false;
        if (stage == Stage.Tug)
        {
            gripLoose = false;
            StartLap(now);
            return;
        }
        if (stage != Stage.Held) return;
        if (Dist(press, p) < 5 * scale)
        {
            angle = -6;
            Set(Stage.Ready, now);
            if (!won) tell("按住布偶，拖远一些再松手。");
            Display(); return;
        }
        float freshness = Limit(1 - (now - lastMove) / 160f, 0, 1);
        velocity.X *= freshness * .72f;
        velocity.Y *= freshness * .67f;
        floor = ReachHeight(FitItem(new PointF(item.X, Math.Max(foot.Y + lowNose.Y * scale, item.Y)), false).Y,
            lowNose.Y, lowNose.Y);
        inFlight = true;
        bounced = false;
        if (energy < 22)
        {
            Set(Stage.Tired, now);
            tell("她趴下喘了口气，想歇一会儿。");
        }
        else
        {
            energy = Math.Max(0, energy - 15);
            Set(Stage.Watch, now);
            left = item.X < foot.X;
            tell("Lumi 盯住布偶，准备出发。");
        }
    }
    void Fly(float dt)
    {
        if (!inFlight) return;
        velocity.Y += 715 * scale * dt;
        PointF next = Add(item, velocity.X * dt, velocity.Y * dt);
        PointF bound = FitItem(next, false);
        if (Math.Abs(next.X - bound.X) > .5f) velocity.X *= -.32f;
        if (next.Y < bound.Y) velocity.Y = Math.Abs(velocity.Y) * .45f;
        item = bound;
        if (next.Y >= floor && velocity.Y >= 0)
        {
            item.Y = floor;
            if (!bounced && velocity.Y > 120 * scale)
            {
                velocity.Y *= -.27f; velocity.X *= .62f; bounced = true;
            }
            else { inFlight = false; angle = -7; }
        }
        if (inFlight) angle = (angle + velocity.X * dt / scale * .48f) % 360;
    }
    void CheckGrip(long now)
    {
        long age = Math.Max(0, now - entered);
        long cycle = age / 2100;
        bool loose = age % 2100 >= 1140 && age % 2100 <= 1850;
        if (loose && (gripCycle != cycle || !gripLoose))
        {
            looseStart = hand;
            gripCycle = cycle;
            tell("她在换嘴，现在往外拉！");
        }
        gripLoose = loose;
    }
    void StartLap(long now)
    {
        lapStart = foot;
        float side = foot.X < area.Left + area.Width / 2f ? 1 : -1;
        lapRadiusX = Math.Min(65 * scale, Math.Max(0, (area.Width - 212 * scale) / 4f));
        lapRadiusY = Math.Min(24 * scale, Math.Max(0, (area.Height - 171 * scale) / 4f));
        lapCenter = FitFoot(Add(foot, side * lapRadiusX, 0));
        lapRadiusX = lapStart.X - lapCenter.X;
        energy = Math.Max(0, energy - 5);
        Set(Stage.Victory, now);
        FireMilestone("tugLumiWin");
        tell("Lumi 赢啦！她叼着战利品跑了一圈。");
    }

    public Point Tick(long now, Point dogFoot, Rectangle bounds, float s)
    {
        long elapsed = last < 0 ? 0 : Math.Max(0, now - last);
        float dt = Math.Min(140, elapsed) / 1000f;
        // Preserve fractional pixels between ticks while honoring externally repositioned windows.
        if (Point.Round(foot) != dogFoot) foot = dogFoot;
        last = now; stamp = inputClock.ElapsedMilliseconds;
        area = bounds; scale = Math.Max(.5f, s);
        float quiet = Math.Min(3600000, elapsed) / 1000f;
        fullness = Math.Max(0, fullness - quiet * .063f);
        if (!Active || AtDinner || stage == Stage.Ready || stage == Stage.Bow || stage == Stage.Tired)
            energy = Math.Min(100, energy + quiet * (stage == Stage.Tired ? 2.7f : .55f));
        if (!Active) return dogFoot;
        long age = Math.Max(0, now - entered);
        Fly(dt);
        // Once the head lowers, reposition from the sniff pose to the food pose.
        if (stage == Stage.Sniff || stage == Stage.Eat || stage == Stage.Drink)
        {
            PointF contact = GroundTarget(MealContact(drinking), stage == Stage.Sniff ? lowNose : mealNose);
            MoveTo(contact, 115, dt, false);
        }
        switch (stage)
        {
            case Stage.Watch:
                left = item.X < foot.X;
                if (age >= 330) Set(Stage.Chase, now);
                break;
            case Stage.Chase:
                if (Math.Abs(item.X - foot.X) > 65 * scale) left = item.X < foot.X;
                target = GroundTarget(item, lowNose);
                if (MoveTo(target, 278, dt, false) && !inFlight)
                {
                    Set(Stage.Catch, now);
                    PlaySound(SoundCue.Squeak);
                }
                break;
            case Stage.Catch:
                if (age >= 410)
                {
                    left = origin.X < foot.X;
                    target = GroundTarget(origin, new PointF(49, -17));
                    Set(Stage.Return, now);
                    tell("她叼回来了！按住布偶的另一头就能拔河。");
                }
                break;
            case Stage.Return:
                if (MoveTo(target, 225, dt, false)) Set(Stage.Offer, now);
                break;
            case Stage.Offer:
                if (age >= 2400)
                {
                    item = FitItem(Add(foot, Direction * 48 * scale, -17 * scale), false);
                    target = FitFoot(Add(foot, -Direction * 31 * scale, 0));
                    angle = -7;
                    Set(Stage.Back, now);
                }
                break;
            case Stage.Back:
                if (MoveTo(target, 73, dt, false)) Set(Stage.Bow, now);
                break;
            case Stage.Bow:
                if (age >= 1900) Set(Stage.Ready, now);
                break;
            case Stage.Tug:
                CheckGrip(now);
                // A restrained physical pull leaves room for the player to yank outward.
                if (dt > 0)
                {
                    PointF anchor = Add(hand, -Direction * (Math.Abs(MouthOffset.X) + 20) * scale, -MouthOffset.Y * scale);
                    anchor.X -= Direction * (gripLoose ? 0 : 6 * (float)Math.Sin(age / 140.0)) * scale;
                    MoveTo(anchor, 70, dt, false);
                }
                angle = Direction * (gripLoose ? 4 : 15 * (float)Math.Sin(age / 120.0));
                break;
            case Stage.Victory:
                double t = Math.Min(1, age / 1780.0) * 2 * Math.PI;
                PointF next = FitFoot(Add(lapCenter, lapRadiusX * (float)Math.Cos(t), -lapRadiusY * (float)Math.Sin(t)));
                if (Math.Abs(next.X - foot.X) > .3f) left = next.X < foot.X;
                foot = next;
                if (age >= 1780)
                {
                    left = origin.X < foot.X;
                    target = GroundTarget(origin, new PointF(49, -17));
                    Set(Stage.Return, now);
                }
                break;
            case Stage.Tired:
                if (age >= 4600) Set(Stage.Ready, now);
                break;
            case Stage.Approach:
                if (circleStand)
                {
                    if (MoveTo(dinnerWaypoint, 123, dt, true)) circleStand = false;
                }
                else if (MoveTo(target, 123, dt, true))
                {
                    left = faceLeftAtWell;
                    Set(Stage.Sniff, now);
                }
                break;
            case Stage.Sniff:
                if (age >= 880)
                {
                    if (!drinking && fullness >= 78)
                    {
                        Set(Stage.Refuse, now); tell("刚吃饱，只闻一闻就抬起了头。");
                    }
                    else if (drinking) { Set(Stage.Drink, now); PlaySound(SoundCue.Water); tell("咕噜，咕噜……"); }
                    else
                    {
                        mealStart = food; portion = Math.Min(food, Math.Min(86, 100 - fullness));
                        Set(Stage.Eat, now); PlaySound(SoundCue.Crunch); tell("咔嚓，咔嚓……");
                    }
                }
                break;
            case Stage.Eat:
                if (age >= 1350 && age < 1550) PlaySound(SoundCue.Crunch);
                float remaining = Math.Max(0, mealStart - portion * Math.Min(1f, age / 3000f));
                fullness = Math.Min(100, fullness + Math.Max(0, food - remaining));
                food = remaining;
                if (age >= 3000)
                {
                    FireMilestone("feed");
                    Set(Stage.Lick, now);
                }
                break;
            case Stage.Drink:
                if (age >= 1050 && age < 1250) PlaySound(SoundCue.Water);
                if (age >= 2250)
                {
                    FireMilestone("drink");
                    Set(Stage.Lick, now);
                }
                break;
            case Stage.Lick: case Stage.Refuse:
                if (age >= 1000)
                {
                    Set(Stage.Dinner, now);
                    if (autoDismissDinner) autoDismissAt = now + 3500;
                }
                break;
            case Stage.Dinner:
                if (autoDismissDinner && autoDismissAt >= 0 && now >= autoDismissAt)
                {
                    Cancel();
                    return Point.Round(foot);
                }
                break;
        }
        if (Carries)
        {
            item = GripSite();
            if (stage != Stage.Tug) angle = Direction * (7 + 3 * (float)Math.Sin(now / 130.0));
        }
        Display();
        return Point.Round(foot);
    }
}
