using System;

internal sealed class FocusCompanion
{
    private long focusEndsAt = -1;
    private long nextWaterAt = -1;
    private int focusMinutes;
    private int waterIntervalMinutes;

    public bool FocusActive { get { return focusEndsAt >= 0; } }
    public int FocusMinutes { get { return FocusActive ? focusMinutes : 0; } }
    public int WaterIntervalMinutes { get { return waterIntervalMinutes; } }
    public bool WaterEnabled { get { return waterIntervalMinutes > 0; } }

    public void StartFocus(long nowMs, int minutes)
    {
        focusMinutes = Math.Max(1, minutes);
        focusEndsAt = nowMs + (long)focusMinutes * 60L * 1000L;
    }

    internal void StartFocusMsForTest(long nowMs, long durationMs, int labelMinutes)
    {
        focusMinutes = Math.Max(1, labelMinutes);
        focusEndsAt = nowMs + Math.Max(1, durationMs);
    }

    public void CancelFocus()
    {
        focusEndsAt = -1;
        focusMinutes = 0;
    }

    public int RemainingSeconds(long nowMs)
    {
        if (!FocusActive) return 0;
        long left = focusEndsAt - nowMs;
        if (left <= 0) return 0;
        return (int)((left + 999) / 1000);
    }

    public string RemainingText(long nowMs)
    {
        int sec = RemainingSeconds(nowMs);
        return string.Format("{0:D2}:{1:D2}", sec / 60, sec % 60);
    }

    public bool PollFocusCompleted(long nowMs, out int completedMinutes)
    {
        completedMinutes = 0;
        if (!FocusActive || nowMs < focusEndsAt) return false;
        completedMinutes = focusMinutes;
        focusEndsAt = -1;
        focusMinutes = 0;
        return true;
    }

    public void ConfigureWater(long nowMs, int intervalMinutes)
    {
        waterIntervalMinutes = Math.Max(0, intervalMinutes);
        nextWaterAt = waterIntervalMinutes > 0
            ? nowMs + (long)waterIntervalMinutes * 60L * 1000L
            : -1;
    }

    internal void ScheduleWaterMsForTest(long nowMs, long delayMs, int intervalMinutes)
    {
        waterIntervalMinutes = Math.Max(1, intervalMinutes);
        nextWaterAt = nowMs + Math.Max(1, delayMs);
    }

    public void SnoozeWaterAfterDrink(long nowMs)
    {
        if (waterIntervalMinutes > 0)
            nextWaterAt = nowMs + (long)waterIntervalMinutes * 60L * 1000L;
    }

    public bool PollWaterDue(long nowMs, bool canInterrupt)
    {
        if (waterIntervalMinutes <= 0 || nextWaterAt < 0) return false;
        if (nowMs < nextWaterAt || !canInterrupt) return false;
        nextWaterAt = nowMs + (long)waterIntervalMinutes * 60L * 1000L;
        return true;
    }
}
