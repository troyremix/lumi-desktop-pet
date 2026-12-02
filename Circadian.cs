using System;

internal enum DayPhase
{
    Morning,
    Daytime,
    AfternoonNap,
    Evening,
    LateNight
}

internal static class Circadian
{
    internal static DayPhase PhaseOf(DateTime localTime)
    {
        int mins = localTime.Hour * 60 + localTime.Minute;
        if (mins >= 360 && mins < 660) return DayPhase.Morning;       // 06:00 - 10:59
        if (mins >= 780 && mins < 930) return DayPhase.AfternoonNap;  // 13:00 - 15:29
        if (mins >= 1080 && mins < 1380) return DayPhase.Evening;     // 18:00 - 22:59
        if (mins >= 1380 || mins < 360) return DayPhase.LateNight;    // 23:00 - 05:59
        return DayPhase.Daytime;                                      // 11:00 - 12:59, 15:30 - 17:59
    }

    // 1: breakfast (07:30-09:00), 2: lunch (12:00-13:15), 3: dinner (18:00-19:45)
    internal static int MealSlotOf(DateTime localTime)
    {
        int mins = localTime.Hour * 60 + localTime.Minute;
        if (mins >= 450 && mins <= 540) return 1;
        if (mins >= 720 && mins <= 795) return 2;
        if (mins >= 1080 && mins <= 1185) return 3;
        return 0;
    }

    internal static int IdleSleepSeconds(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.LateNight: return 95;
            case DayPhase.AfternoonNap: return 115;
            default: return 180;
        }
    }

    internal static void RestRange(DayPhase phase, out int minMs, out int maxMs)
    {
        switch (phase)
        {
            case DayPhase.Morning: minMs = 18000; maxMs = 30000; break;
            case DayPhase.AfternoonNap: minMs = 10000; maxMs = 18000; break;
            case DayPhase.LateNight: minMs = 11000; maxMs = 20000; break;
            default: minMs = 12000; maxMs = 24000; break;
        }
    }

    internal static void WalkRange(DayPhase phase, out int minMs, out int maxMs)
    {
        switch (phase)
        {
            case DayPhase.Morning: minMs = 20000; maxMs = 36000; break;
            case DayPhase.AfternoonNap: minMs = 36000; maxMs = 58000; break;
            case DayPhase.LateNight: minMs = 50000; maxMs = 85000; break;
            default: minMs = 25000; maxMs = 45000; break;
        }
    }

    internal static string StartupGreeting(DateTime localTime, bool returningUser)
    {
        switch (PhaseOf(localTime))
        {
            case DayPhase.Morning: return "早安！伸个懒腰，今天也要和 Lumi 一起哦。";
            case DayPhase.AfternoonNap: return "午后阳光暖暖的，Lumi 有点犯困啦。";
            case DayPhase.Evening: return "晚上好，辛苦啦！摸摸头或丢个布偶吧。";
            case DayPhase.LateNight: return "夜深啦，Lumi 安静陪着你，记得早点休息哦。";
            default: return returningUser ? "Lumi 又见到你啦 · 点我摸摸或画圈顺毛" : "点我摸摸 · 画圈顺毛 · 右键一起玩";
        }
    }

    internal static string MealHint(int slot)
    {
        switch (slot)
        {
            case 1: return "早饭时间到啦，Lumi 歪着头看你，有点饿了～";
            case 2: return "到午饭点啦，Lumi 闻了闻空气，想吃口狗粮～";
            case 3: return "晚饭时间到啦，要给 Lumi 摆上小饭桌吗？";
            default: return null;
        }
    }
}

// Tracks gentle, once-per-slot reminders so Lumi never nags.
internal sealed class CircadianTracker
{
    private string lastMealKey = "";
    private string lastLateNightDate = "";
    private long lateNightSince = -1;
    private long awakeSince = -1;

    internal string PollReminder(DateTime localTime, long nowMs, float fullness, bool canNudge)
    {
        if (!canNudge) return null;
        if (awakeSince < 0) awakeSince = nowMs;

        // 1. Mealtime gentle nudge (once per meal slot per day, only when hungry & settled for >= 25s).
        int slot = Circadian.MealSlotOf(localTime);
        if (slot > 0 && fullness < 45f && nowMs - awakeSince >= 25000)
        {
            string key = localTime.ToString("yyyyMMdd") + "-" + slot;
            if (key != lastMealKey)
            {
                lastMealKey = key;
                return Circadian.MealHint(slot);
            }
        }

        // 2. Late-night caring rest reminder (once per night after 35 minutes of active late-night work).
        if (Circadian.PhaseOf(localTime) == DayPhase.LateNight)
        {
            if (lateNightSince < 0) lateNightSince = nowMs;
            string dateKey = localTime.ToString("yyyyMMdd");
            if (dateKey != lastLateNightDate && nowMs - lateNightSince >= 35L * 60L * 1000L)
            {
                lastLateNightDate = dateKey;
                return "已经很晚啦，忙完这点就和 Lumi 一起早点休息吧～";
            }
        }
        else
        {
            lateNightSince = -1;
        }
        return null;
    }

    internal void MarkFed(DateTime localTime)
    {
        int slot = Circadian.MealSlotOf(localTime);
        if (slot > 0) lastMealKey = localTime.ToString("yyyyMMdd") + "-" + slot;
    }
}
