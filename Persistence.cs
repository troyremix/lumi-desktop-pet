using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

internal sealed class LumiProfile
{
    public bool HasPosition;
    public int FootX;
    public int FootY;
    public string MonitorDevice = "";
    public int SizePreset = 1; // 0: 小(80%), 1: 标准(100%), 2: 大(125%)
    public float Fullness = 21f;
    public float Energy = 100f;
    public long SavedUtcTicks;
    public long FirstMetUtcTicks;
    public int PetCount;
    public int FeedCount;
    public int TugUserWins;
    public int TugLumiWins;
    public int FocusCount;
    public int WaterRemindMinutes; // 0: off, 45 / 60 / 90: interval in minutes
    public bool SoundEnabled = true;

    public static float SizeFactor(int preset)
    {
        switch (preset)
        {
            case 0: return 0.80f;
            case 2: return 1.25f;
            default: return 1.00f;
        }
    }

    public static string SizeLabel(int preset)
    {
        switch (preset)
        {
            case 0: return "小";
            case 2: return "大";
            default: return "标准";
        }
    }
}

internal static class Persistence
{
    internal static string DefaultPath
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Lumi");
            return Path.Combine(dir, "state.txt");
        }
    }

    internal static LumiProfile Load()
    {
        return LoadFrom(DefaultPath, DateTime.UtcNow.Ticks);
    }

    internal static LumiProfile LoadFrom(string path, long nowUtcTicks)
    {
        LumiProfile profile = new LumiProfile { FirstMetUtcTicks = nowUtcTicks };
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return profile;
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string key = raw.Substring(0, eq).Trim();
                string val = raw.Substring(eq + 1).Trim();
                map[key] = val;
            }
            int x, y;
            if (TryInt(map, "footX", out x) && TryInt(map, "footY", out y))
            {
                profile.HasPosition = true;
                profile.FootX = x;
                profile.FootY = y;
            }
            string mon;
            if (map.TryGetValue("monitor", out mon)) profile.MonitorDevice = mon ?? "";
            int preset;
            if (TryInt(map, "sizePreset", out preset) && preset >= 0 && preset <= 2)
                profile.SizePreset = preset;
            float fullness;
            if (TryFloat(map, "fullness", out fullness))
                profile.Fullness = Clamp(fullness, 0f, 100f);
            float energy;
            if (TryFloat(map, "energy", out energy))
                profile.Energy = Clamp(energy, 0f, 100f);
            long savedTicks;
            if (TryLong(map, "savedUtcTicks", out savedTicks) && savedTicks > 0)
            {
                profile.SavedUtcTicks = savedTicks;
                double elapsedSec = Math.Max(0, Math.Min(7 * 86400.0, (nowUtcTicks - savedTicks) / 10000000.0));
                // Gentle offline rhythm: fullness fades slowly (never drops below 12), energy restores.
                profile.Fullness = Math.Max(Math.Min(profile.Fullness, 12f),
                    profile.Fullness - (float)(elapsedSec * 0.015));
                profile.Energy = Math.Min(100f, profile.Energy + (float)(elapsedSec * 0.25));
            }
            long firstMet;
            if (TryLong(map, "firstMetUtcTicks", out firstMet) && firstMet > 0)
                profile.FirstMetUtcTicks = firstMet;
            int n;
            if (TryInt(map, "petCount", out n) && n >= 0) profile.PetCount = n;
            if (TryInt(map, "feedCount", out n) && n >= 0) profile.FeedCount = n;
            if (TryInt(map, "tugUserWins", out n) && n >= 0) profile.TugUserWins = n;
            if (TryInt(map, "tugLumiWins", out n) && n >= 0) profile.TugLumiWins = n;
            if (TryInt(map, "focusCount", out n) && n >= 0) profile.FocusCount = n;
            if (TryInt(map, "waterRemindMinutes", out n) && n >= 0 && n <= 240) profile.WaterRemindMinutes = n;
            if (TryInt(map, "soundEnabled", out n)) profile.SoundEnabled = n != 0;
        }
        catch
        {
            // Never let a corrupt state file block launching Lumi.
        }
        return profile;
    }

    internal static void Save(LumiProfile profile)
    {
        SaveTo(DefaultPath, profile, DateTime.UtcNow.Ticks);
    }

    internal static void SaveTo(string path, LumiProfile profile, long nowUtcTicks)
    {
        if (profile == null || string.IsNullOrEmpty(path)) return;
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            profile.SavedUtcTicks = nowUtcTicks;
            if (profile.FirstMetUtcTicks <= 0) profile.FirstMetUtcTicks = nowUtcTicks;
            string[] lines = {
                "version=1",
                "footX=" + profile.FootX.ToString(CultureInfo.InvariantCulture),
                "footY=" + profile.FootY.ToString(CultureInfo.InvariantCulture),
                "monitor=" + (profile.MonitorDevice ?? "").Replace("\r", "").Replace("\n", ""),
                "sizePreset=" + profile.SizePreset.ToString(CultureInfo.InvariantCulture),
                "fullness=" + Clamp(profile.Fullness, 0f, 100f).ToString("0.###", CultureInfo.InvariantCulture),
                "energy=" + Clamp(profile.Energy, 0f, 100f).ToString("0.###", CultureInfo.InvariantCulture),
                "savedUtcTicks=" + profile.SavedUtcTicks.ToString(CultureInfo.InvariantCulture),
                "firstMetUtcTicks=" + profile.FirstMetUtcTicks.ToString(CultureInfo.InvariantCulture),
                "petCount=" + profile.PetCount.ToString(CultureInfo.InvariantCulture),
                "feedCount=" + profile.FeedCount.ToString(CultureInfo.InvariantCulture),
                "tugUserWins=" + profile.TugUserWins.ToString(CultureInfo.InvariantCulture),
                "tugLumiWins=" + profile.TugLumiWins.ToString(CultureInfo.InvariantCulture),
                "focusCount=" + profile.FocusCount.ToString(CultureInfo.InvariantCulture),
                "waterRemindMinutes=" + profile.WaterRemindMinutes.ToString(CultureInfo.InvariantCulture),
                "soundEnabled=" + (profile.SoundEnabled ? "1" : "0")
            };
            string temp = path + ".tmp";
            File.WriteAllLines(temp, lines);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
        catch
        {
            // Ignore transient filesystem lock errors on shutdown.
        }
    }

    private static float Clamp(float v, float lo, float hi) { return Math.Max(lo, Math.Min(hi, v)); }
    private static bool TryInt(Dictionary<string, string> m, string k, out int v)
    {
        string s; v = 0;
        return m.TryGetValue(k, out s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
    }
    private static bool TryLong(Dictionary<string, string> m, string k, out long v)
    {
        string s; v = 0;
        return m.TryGetValue(k, out s) && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
    }
    private static bool TryFloat(Dictionary<string, string> m, string k, out float v)
    {
        string s; v = 0;
        return m.TryGetValue(k, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
}
