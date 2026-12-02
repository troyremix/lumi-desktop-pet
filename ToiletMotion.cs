internal static class ToiletMotion
{
    internal const int SniffEnds = 650, SquatStarts = 1080, RiseDuration = 580, StandAfter = 710;
    static readonly int[] Breathing = { 4, 5, 6, 5, 4, 7, 4 };

    // Relative to the beginning of the squat filmstrip.
    internal static int RiseAt(bool poop) { return poop ? 2780 : 2070; }

    internal static int Frame(bool poop, long age)
    {
        if (age < 240) return 0;
        if (age < 620) return 1 + (int)((age - 240) / 95);
        long rising = age - RiseAt(poop);
        if (rising >= 0) return 4 - (int)System.Math.Min(4, rising / 110);
        return Breathing[((age - 620) / 160) % Breathing.Length];
    }
}
