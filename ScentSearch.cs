using System;
using System.Drawing;

// The anchor is the point between Lumi's paws, in physical screen pixels.
internal static class PetGround
{
    internal static Rectangle FootRange(Rectangle area, float scale)
    {
        int left = area.Left + (int)Math.Round(106*scale), right = area.Right - (int)Math.Round(106*scale);
        int top = area.Top + (int)Math.Round(163*scale), bottom = area.Bottom - (int)Math.Round(8*scale);
        if (left > right) left = right = area.Left + area.Width/2;
        if (top > bottom) top = bottom = area.Top + area.Height/2;
        return Rectangle.FromLTRB(left, top, right, bottom);
    }
    internal static Point Fit(Point foot, Rectangle area, float scale)
    {
        Rectangle r = FootRange(area, scale);
        return new Point(Math.Max(r.Left, Math.Min(r.Right, foot.X)), Math.Max(r.Top, Math.Min(r.Bottom, foot.Y)));
    }
}

// A complete search is sampled from elapsed time. A missed timer tick cannot
// shorten a lap, and the selected spot stays put throughout the final sniff.
internal sealed class ScentSearch
{
    internal const int Headings = 48;
    private const double Tau = 2*Math.PI;
    private const int StartWalking = 840, OnCircle = 1470;
    private readonly int laps, period, inspection;
    private readonly double desiredX, desiredY, scentAt;
    private readonly bool startsLeft, preferAbove;
    private Point origin;
    private double cx, cy, rx, ry, angle, direction, turns, stridesPerLap, entryStrides;
    private long movingTime;

    internal long FoundAt { get { return OnCircle + movingTime; } }
    internal long BraceAt { get { return FoundAt + inspection; } }
    internal int Heading { get; private set; }
    internal int Step { get; private set; }
    internal bool FacingLeft { get; private set; }

    internal ScentSearch(Random random, bool left)
    {
        startsLeft = left;
        laps = random.Next(2,4);
        period = random.Next(5500,6201);
        inspection = random.Next(1400,1851);
        desiredX = random.Next(28,36);
        desiredY = random.Next(12,17);
        scentAt = random.NextDouble()*Tau;
        preferAbove = random.Next(2)==0;
    }

    private static double Limit(double x, double a, double b) { return Math.Max(a,Math.Min(b,x)); }
    private static double Smooth(double x) { x=Limit(x,0,1);return x*x*(3-2*x); }
    private void Place(Point foot, Rectangle area, float scale)
    {
        Rectangle r = PetGround.FootRange(area,scale);
        origin = PetGround.Fit(foot,area,scale);
        rx = Math.Min(desiredX*scale, r.Width/2.0);
        ry = Math.Min(desiredY*scale, r.Height/2.0);
        bool above = origin.Y+2*ry>r.Bottom || (origin.Y-2*ry>=r.Top && preferAbove);
        cx = Limit(origin.X,r.Left+rx,r.Right-rx);
        cy = Limit(origin.Y+(above?-ry:ry), r.Top+ry,r.Bottom-ry);
        double x = rx>0 ? (origin.X-cx)/rx : 0;
        double y = ry>0 ? (origin.Y-cy)/ry : (above?1:-1);
        angle = Math.Atan2(y,x);
        direction = (startsLeft?-1:1) * (Math.Sin(angle)>0?-1:1);
        // Finish on a horizontal tangent, ready to plant all four paws.
        double extra = ((direction*(Math.PI/2-angle)/Tau)%.5+.5)%.5;
        if (extra < .12) extra += .5;
        turns = laps + extra;
        movingTime = (long)Math.Round(turns*period);
        stridesPerLap = Math.Max(2,Tau*rx/(27*scale));
        double entryX=cx+rx*Math.Cos(angle)-origin.X, entryY=cy+ry*Math.Sin(angle)-origin.Y;
        entryStrides=Math.Sqrt(entryX*entryX+entryY*entryY)/(27*scale);
    }

    private double ScentPace(double lap)
    {
        return lap - .57*(Math.Sin(Tau*lap+scentAt)-Math.Sin(scentAt))/Tau;
    }
    private void Face(double yaw, double strides)
    {
        Heading = ((int)Math.Round(yaw*Headings/Tau)%Headings+Headings)%Headings;
        Step = ((int)Math.Round(strides*8)%8+8)%8;
        FacingLeft = Math.Cos(yaw)<0;
    }
    internal Point Position(long age, Point foot, Rectangle area, float scale)
    {
        if (movingTime==0) Place(foot,area,scale);
        double startYaw = startsLeft ? Math.PI : 0;
        double tangent = angle + direction*Math.PI/2;
        if (age < OnCircle)
        {
            double a = Smooth((age-StartWalking)/(double)(OnCircle-StartWalking));
            double dx = cx+rx*Math.Cos(angle)-origin.X, dy = cy+ry*Math.Sin(angle)-origin.Y;
            double turn = Math.Atan2(Math.Sin(tangent-startYaw),Math.Cos(tangent-startYaw));
            Face(startYaw+a*turn,a*entryStrides);
            return new Point(origin.X+(int)Math.Round(dx*a),origin.Y+(int)Math.Round(dy*a));
        }
        const double ramp = 720;
        double elapsed = Limit(age-OnCircle,0,movingTime), remaining = movingTime-elapsed;
        double eased = elapsed<ramp ? elapsed*elapsed/(2*ramp) :
            remaining<ramp ? movingTime-ramp-remaining*remaining/(2*ramp) : elapsed-ramp/2;
        double progress = turns*ScentPace(turns*eased/(movingTime-ramp))/ScentPace(turns);
        double phase = angle+direction*Tau*progress;
        Face(phase+direction*Math.PI/2,entryStrides+stridesPerLap*progress);
        if (remaining<240) Step=0;
        // On the last pass, draw the loop in towards the scent she picked.
        double tighter=.21*Smooth((progress-turns+.78)/.72);
        double x=(1-tighter)*Math.Cos(phase)+tighter*Math.Cos(scentAt);
        double y=(1-tighter)*Math.Sin(phase)+tighter*Math.Sin(scentAt);
        return new Point((int)Math.Round(cx+rx*x), (int)Math.Round(cy+ry*y));
    }
    internal bool Walking(long age) { return age>=StartWalking && age<FoundAt; }
}
