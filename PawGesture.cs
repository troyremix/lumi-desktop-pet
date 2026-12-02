using System;
using System.Drawing;

internal static class PawGesture
{
    // One front leg rises, brushes down and lifts back to the offered position.
    static readonly int[] Stroke = { 1, 2, 2, 1, 0, 3, 4, 5, 5, 4, 3, 0 };
    static readonly int[] Starts = { 240, 800, 1740 };
    internal const int LastStrokeEnd = 2280;
    internal const int InvitationEnd = 6500;

    internal static int FrameAt(long age)
    {
        foreach (int start in Starts)
        {
            long elapsed = age - start;
            if (elapsed >= 0 && elapsed < Stroke.Length * 45) return Stroke[elapsed / 45];
        }
        if (age >= 1400 && age < 1700) return 6;
        return age >= LastStrokeEnd ? 6 : 0;
    }

    // Underside of the offered toes, measured in the reach atlas. The held
    // frames move the head while the supporting paw stays at this same point.
    internal static PointF PadIn(RectangleF bounds, bool left)
    {
        const float padX = .91285f, padY = .55867f;
        return new PointF(bounds.X + bounds.Width * (left ? 1 - padX : padX),
                          bounds.Y + bounds.Height * padY);
    }

    internal static bool UnderPad(float x, float y, bool left, bool holding)
    {
        PointF pad = PadIn(Artwork.BoundsAtFeet, left);
        float dx = (x - pad.X) / (holding ? 23 : 14);
        float dy = (y - pad.Y - 3) / (holding ? 18 : 10);
        return dx * dx + dy * dy <= 1;
    }
}
