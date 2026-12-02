using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

internal sealed class Artwork : IDisposable
{
    internal static readonly RectangleF BoundsAtFeet = new RectangleF(-102, -160, 204, 160);
    private const int AtlasCacheLimit = 16;
    private const int PlateCacheLimit = 16;

    // Mouth coordinates use the shared composition of the generated filmstrips.
    private sealed class Mark
    {
        internal readonly string Name;
        internal readonly PointF Mouth;
        internal readonly PointF[] Pins;
        internal Mark(string name, params float[] coordinates)
        {
            Name = name;
            Pins = new PointF[coordinates.Length / 2];
            for (int i = 0; i < Pins.Length; i++)
                Pins[i] = new PointF(coordinates[2 * i], coordinates[2 * i + 1]);
            Mouth = Pins[0];
        }
    }
    private static readonly Mark[] Marks = {
        new Mark("sit", 0.6729f, 0.3324f, 0.6242f, 0.2045f, 0.5886f, 0.1148f, 0.5612f, 0.4931f, 0.4076f, 0.6623f, 0.6063f, 0.9349f, 0.4639f, 0.8936f, 0.3615f, 0.9161f),
        new Mark("gaze", 0.6993f, 0.2349f, 0.6210f, 0.1598f, 0.5511f, 0.1052f, 0.5569f, 0.4885f, 0.4190f, 0.6595f, 0.5973f, 0.9350f, 0.4696f, 0.8932f, 0.3662f, 0.9227f),
        new Mark("reach", 0.7126f, 0.2812f, 0.6387f, 0.1940f, 0.5938f, 0.1296f, 0.5818f, 0.4632f, 0.4277f, 0.6929f, 0.9129f, 0.5534f, 0.4757f, 0.9218f, 0.3013f, 0.9233f),
        new Mark("lie", 0.7205f, 0.4721f, 0.6166f, 0.3712f, 0.5748f, 0.2999f, 0.5999f, 0.7253f, 0.2664f, 0.7141f, 0.8208f, 0.9045f, 0.3412f, 0.8567f, 0.2558f, 0.9299f),
        new Mark("paw", 0.6107f, 0.7520f, 0.6738f, 0.5606f, 0.7194f, 0.4030f, 0.5886f, 0.6152f, 0.3106f, 0.5343f, 0.5730f, 0.9145f, 0.2630f, 0.6477f, 0.2934f, 0.6553f),
        new Mark("yawn", 0.6868f, 0.3333f, 0.6501f, 0.2440f, 0.5902f, 0.0983f, 0.5620f, 0.4931f, 0.4067f, 0.6623f, 0.6076f, 0.9349f, 0.4636f, 0.8936f, 0.3508f, 0.9142f),
        new Mark("close", 0.7219f, 0.2967f, 0.6668f, 0.2233f, 0.5769f, 0.1035f, 0.5597f, 0.4931f, 0.4095f, 0.6623f, 0.6037f, 0.9349f, 0.4646f, 0.8936f, 0.3690f, 0.9208f),
        new Mark("stand", 0.8395f, 0.3474f, 0.7586f, 0.2632f, 0.7077f, 0.1854f, 0.6755f, 0.5174f, 0.3612f, 0.4868f, 0.6501f, 0.9220f, 0.2556f, 0.9203f, 0.1553f, 0.7630f),
        new Mark("pee", 0.8497f, 0.5999f, 0.8064f, 0.5132f, 0.7547f, 0.4264f, 0.5964f, 0.6548f, 0.3415f, 0.6839f, 0.6054f, 0.9590f, 0.3916f, 0.9597f, 0.1267f, 0.7868f),
        new Mark("poop", 0.9325f, 0.5929f, 0.8790f, 0.5047f, 0.8067f, 0.4061f, 0.6541f, 0.5928f, 0.4092f, 0.5454f, 0.6370f, 0.9551f, 0.4183f, 0.9544f, 0.2566f, 0.3476f),
        new Mark("walk", 0.8929f, 0.4263f, 0.8206f, 0.3210f, 0.7755f, 0.2311f, 0.6314f, 0.5170f, 0.3510f, 0.4458f, 0.7135f, 0.8994f, 0.2645f, 0.9139f, 0.2279f, 0.1825f),
        new Mark("run", 0.8738f, 0.5707f, 0.8127f, 0.4933f, 0.7613f, 0.4274f, 0.6576f, 0.6818f, 0.3067f, 0.6653f, 0.9426f, 0.8605f, 0.0769f, 0.9026f, 0.2010f, 0.3847f),
        new Mark("bow", 0.7234f, 0.7236f, 0.6720f, 0.5935f, 0.5949f, 0.5132f, 0.6635f, 0.6445f, 0.2720f, 0.4329f, 0.7920f, 0.9055f, 0.2737f, 0.8876f, 0.2146f, 0.1915f),
        new Mark("sniff", 0.8182f, 0.9348f, 0.8138f, 0.7916f, 0.8186f, 0.6466f, 0.5586f, 0.5840f, 0.3377f, 0.4601f, 0.5594f, 0.9341f, 0.2242f, 0.9148f, 0.0754f, 0.7164f),
        new Mark("eat", 0.8190f, 0.9423f, 0.8173f, 0.8010f, 0.8226f, 0.6582f, 0.5586f, 0.5914f, 0.3377f, 0.4698f, 0.5594f, 0.9353f, 0.2242f, 0.9163f, 0.0754f, 0.7229f),
        new Mark("carry", 0.8929f, 0.4263f, 0.8206f, 0.3210f, 0.7755f, 0.2311f, 0.6314f, 0.5170f, 0.3510f, 0.4458f, 0.7135f, 0.8994f, 0.2645f, 0.9139f, 0.2279f, 0.1825f),
        new Mark("tug", 0.8641f, 0.4657f, 0.7663f, 0.4120f, 0.6715f, 0.3780f, 0.6676f, 0.6687f, 0.2684f, 0.4720f, 0.7986f, 0.9113f, 0.2701f, 0.8947f, 0.2186f, 0.2050f),
        new Mark("sleep", 0.8652f, 0.9037f, 0.7976f, 0.8123f, 0.6872f, 0.6632f, 0.5978f, 0.8467f, 0.2718f, 0.8409f, 0.8136f, 0.9385f, 0.3449f, 0.9140f, 0.2443f, 0.9377f),
        new Mark("wake", 0.7909f, 0.5594f, 0.7095f, 0.4270f, 0.6153f, 0.3431f, 0.5999f, 0.7301f, 0.2664f, 0.7190f, 0.8208f, 0.9075f, 0.3412f, 0.8602f, 0.2558f, 0.8957f),
        new Mark("bee", 0.4652f, 0.3897f, 0.4808f, 0.2360f, 0.5178f, 0.1298f, 0.5728f, 0.4931f, 0.3894f, 0.6623f, 0.6266f, 0.9349f, 0.4567f, 0.8936f, 0.3160f, 0.8936f),
        new Mark("lick", 0.7249f, 0.2760f, 0.6375f, 0.1829f, 0.5562f, 0.1129f, 0.5597f, 0.4931f, 0.4095f, 0.6623f, 0.6037f, 0.9349f, 0.4646f, 0.8936f, 0.3494f, 0.9095f),
    };

    private const int TransitionTime = 210;
    private const int SquatTransitionTime = 240;
    private readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();
    private readonly LinkedList<string> recent = new LinkedList<string>();
    private readonly Dictionary<string, MorphPlate> plates = new Dictionary<string, MorphPlate>();
    private readonly LinkedList<string> recentPlates = new LinkedList<string>();
    private readonly ImageAttributes sampling = new ImageAttributes();
    private readonly MorphRenderer morpher = new MorphRenderer();
    private bool morphActive;
    private string squatBridge;
    private bool standingUp;
    private Mark current;
    private bool direction;
    private long changedAt;
    private PointF oldMouth;

    internal Artwork() { sampling.SetWrapMode(WrapMode.TileFlipXY); }

    internal bool InTransition(long now)
    {
        if (!morphActive && squatBridge == null) return false;
        int duration = squatBridge == null ? TransitionTime : SquatTransitionTime;
        return now >= changedAt && now - changedAt < duration;
    }

    internal long RenderKey(string pose, bool left, long poseAge, long now, int explicitFrame)
    {
        Mark mark = Find(pose);
        if (current != mark || direction != left) return long.MinValue;
        long age = Math.Max(0, now - changedAt);
        if (squatBridge != null && age < SquatTransitionTime)
        {
            int phase = (int)Math.Round(7 * Ease((double)age / SquatTransitionTime));
            return (1L << 56) | ((long)(standingUp ? 7 - phase : phase) << 40) | (left ? 1L : 0L);
        }
        if (morphActive && age < TransitionTime)
        {
            int step = Math.Max(0, Math.Min(16, (int)Math.Round(Ease((double)age / TransitionTime) * 16)));
            return (2L << 56) | ((long)step << 40) | (left ? 1L : 0L);
        }
        int frame = explicitFrame >= 0 ? explicitFrame : Detail(mark, poseAge, now);
        RectangleF dest = Position(BoundsAtFeet, mark.Name, poseAge, now, left);
        // Quantize subtle sub-pixel breathing so sleeping/idle poses skip redundant presents.
        int qx = (int)Math.Round(dest.X * 6f);
        int qy = (int)Math.Round(dest.Y * 6f);
        int qw = (int)Math.Round(dest.Width * 6f);
        int qh = (int)Math.Round(dest.Height * 6f);
        long key = 3L;
        key = key * 31 + mark.Name.GetHashCode();
        key = key * 31 + (left ? 1 : 0);
        key = key * 31 + frame;
        key = key * 31 + qx;
        key = key * 31 + qy;
        key = key * 31 + qw;
        key = key * 31 + qh;
        return key;
    }

    private static Mark Find(string name)
    {
        for (int i = 0; i < Marks.Length; i++)
            if (Marks[i].Name == name) return Marks[i];
        return Marks[0];
    }

    internal static Bitmap DecodeEmbeddedImage(string baseResourceName)
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        Stream limg = asm.GetManifestResourceStream(baseResourceName + ".limg");
        if (limg != null)
        {
            using (limg) return DecodeLimg(limg);
        }
        Stream pngStream = asm.GetManifestResourceStream(baseResourceName + ".png");
        if (pngStream == null)
            throw new InvalidDataException("Missing embedded artwork " + baseResourceName);
        using (pngStream)
        using (Bitmap png = new Bitmap(pngStream))
        {
            Bitmap value = new Bitmap(png.Width, png.Height, PixelFormat.Format32bppPArgb);
            using (Graphics copy = Graphics.FromImage(value))
            {
                copy.CompositingMode = CompositingMode.SourceCopy;
                copy.DrawImageUnscaled(png, 0, 0);
            }
            return value;
        }
    }

    private static Bitmap DecodeLimg(Stream stream)
    {
        using (BinaryReader br = new BinaryReader(stream))
        {
            int magic = br.ReadInt32();
            if (magic != 0x474D494C) throw new InvalidDataException("Invalid LIMG header");
            int w = br.ReadInt32(), h = br.ReadInt32();
            int jpgLen = br.ReadInt32(), aLen = br.ReadInt32();
            byte[] jpg = br.ReadBytes(jpgLen);
            byte[] aComp = br.ReadBytes(aLen);
            byte[] alpha = new byte[w * h];
            using (MemoryStream ams = new MemoryStream(aComp))
            using (DeflateStream ds = new DeflateStream(ams, CompressionMode.Decompress))
            {
                int off = 0;
                while (off < alpha.Length)
                {
                    int read = ds.Read(alpha, off, alpha.Length - off);
                    if (read <= 0) break;
                    off += read;
                }
            }
            using (MemoryStream jms = new MemoryStream(jpg))
            using (Bitmap rgbBmp = new Bitmap(jms))
            {
                Rectangle rect = new Rectangle(0, 0, w, h);
                Bitmap result = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                BitmapData sbd = rgbBmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                BitmapData dbd = result.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    byte[] srcBuf = new byte[sbd.Stride * h];
                    byte[] dstBuf = new byte[dbd.Stride * h];
                    Marshal.Copy(sbd.Scan0, srcBuf, 0, srcBuf.Length);
                    for (int y = 0; y < h; y++)
                    {
                        int si = y * sbd.Stride, di = y * dbd.Stride, ai = y * w;
                        for (int x = 0; x < w; x++)
                        {
                            int a = alpha[ai + x];
                            if (a == 0) { di += 4; si += 3; continue; }
                            if (a == 255)
                            {
                                dstBuf[di + 0] = srcBuf[si + 0];
                                dstBuf[di + 1] = srcBuf[si + 1];
                                dstBuf[di + 2] = srcBuf[si + 2];
                                dstBuf[di + 3] = 255;
                            }
                            else
                            {
                                dstBuf[di + 0] = (byte)((srcBuf[si + 0] * a + 127) / 255);
                                dstBuf[di + 1] = (byte)((srcBuf[si + 1] * a + 127) / 255);
                                dstBuf[di + 2] = (byte)((srcBuf[si + 2] * a + 127) / 255);
                                dstBuf[di + 3] = (byte)a;
                            }
                            di += 4; si += 3;
                        }
                    }
                    Marshal.Copy(dstBuf, 0, dbd.Scan0, dstBuf.Length);
                }
                finally
                {
                    rgbBmp.UnlockBits(sbd);
                    result.UnlockBits(dbd);
                }
                return result;
            }
        }
    }

    private Bitmap Atlas(string baseResource)
    {
        Bitmap value;
        if (!images.TryGetValue(baseResource, out value))
        {
            value = DecodeEmbeddedImage(baseResource);
            images.Add(baseResource, value);
            if (recent.Count >= AtlasCacheLimit)
            {
                string oldest = recent.First.Value;
                images[oldest].Dispose();
                images.Remove(oldest);
                recent.RemoveFirst();
            }
        }
        else recent.Remove(baseResource);
        recent.AddLast(baseResource);
        return value;
    }

    private Bitmap Atlas(Mark mark)
    {
        // carry shares the exact same filmstrip as walk, avoiding a duplicate asset.
        string name = mark.Name == "carry" ? "walk" : mark.Name;
        return Atlas("lumi.art." + name);
    }

    private MorphPlate GetPlate(Mark mark, bool flip)
    {
        string key = (mark.Name == "carry" ? "walk" : mark.Name) + (flip ? ":L" : ":R");
        MorphPlate plate;
        if (!plates.TryGetValue(key, out plate))
        {
            plate = new MorphPlate(Atlas(mark), flip, mark);
            plates.Add(key, plate);
            if (recentPlates.Count >= PlateCacheLimit)
            {
                string oldest = recentPlates.First.Value;
                plates.Remove(oldest);
                recentPlates.RemoveFirst();
            }
        }
        else recentPlates.Remove(key);
        recentPlates.AddLast(key);
        return plate;
    }

    private static string SquatBridge(string from, string to)
    {
        string action = from == "stand" ? to : to == "stand" ? from : "";
        return action == "pee" || action == "poop" ? "lumi.bridge." + action : null;
    }

    private static double Wave(long t, double period) { return Math.Sin(2 * Math.PI * t / period); }
    private static double Ease(double t) { return t * t * (3 - 2 * t); }
    private static int Detail(Mark mark, long age, long now)
    {
        string p = mark.Name;
        if (p == "reach") return PawGesture.FrameAt(age);
        if (p == "pee" || p == "poop") return ToiletMotion.Frame(p == "poop", age);
        if (p == "run") return (int)((age % 496) / 62);
        long blink = (now + 417) % 4680;
        if (p != "sleep" && p != "yawn" && p != "close" && p != "run" && p != "walk" &&
            blink < 178 && age > 370)
            return blink < 44 || blink > 132 ? 6 : 7;

        double v;
        if (p == "walk" || p == "carry") v = Wave(age, 838);
        else if (p == "stand") v = Wave(age, 720) * (.68 + .32 * Wave(age, 3250));
        else if (p == "tug" || p == "bow" || p == "lick") v = Wave(age, p == "tug" ? 710 : 1160);
        else
        {
            // Widely spaced ear flicks leave the resting poses quiet between movements.
            long beat = (now + 2250) % 6220;
            v = beat < 1160 ? Math.Sin(beat * Math.PI * 2 / 1160) * Math.Sin(beat * Math.PI / 1160)
                : .27 * Wave(now, p == "sleep" ? 4200 : 2590);
        }
        return v < -.48 ? 5 : v < -.16 ? 4 : v < .16 ? 0 : v < .51 ? 1 : v < .84 ? 2 : 3;
    }

    private static RectangleF Position(RectangleF box, string p, long age, long now, bool left)
    {
        if (p == "reach" || p == "pee" || p == "poop") return box;
        float breathe = (float)(.5 + .5 * Wave(now, p == "sleep" ? 4460 : 3330));
        float sx = 1 + .0024f * breathe, sy = 1 - .0052f * breathe, dx = 0, dy = 0;
        if (p == "run" || p == "walk" || p == "carry")
        {
            double stride = Wave(age, p == "run" ? 493 : 838);
            double bounce = stride * stride;
            dy = (float)(-bounce * (p == "run" ? .024 : .009));
            sx += (float)(.006 * stride);
        }
        else if (p == "eat" || p == "sniff" || p == "lick" || p == "tug")
        {
            double nod = Wave(age, p == "tug" ? 710 : p == "eat" ? 760 : 1060);
            sy -= (float)(.009 * nod);
            dx = (float)((left ? -1 : 1) * nod * (p == "tug" ? .010 : .003));
        }
        else if (p == "paw") dx = (float)(.0018 * Wave(age, 2330));
        return new RectangleF(box.X + box.Width * ((1 - sx) * .5f + dx),
            box.Y + box.Height * (1 - sy + dy), box.Width * sx, box.Height * sy);
    }

    private static PointF NormalMouth(Mark mark, bool left)
    {
        return new PointF(left ? 1 - mark.Mouth.X : mark.Mouth.X, mark.Mouth.Y);
    }

    internal PointF ZoneAnchor(RectangleF bounds, string pose, bool left, PetZone zone)
    {
        Mark mark = Find(pose);
        int pinIndex = 2;
        switch (zone)
        {
            case PetZone.Head: pinIndex = 2; break;
            case PetZone.Chin: pinIndex = 0; break;
            case PetZone.Paw: pinIndex = 5; break;
            case PetZone.Back: pinIndex = 4; break;
            case PetZone.Tail: pinIndex = 7; break;
        }
        PointF p = mark.Pins[pinIndex];
        return new PointF(bounds.X + (left ? 1f - p.X : p.X) * bounds.Width,
            bounds.Y + p.Y * bounds.Height);
    }

    internal PetZone DetectZone(RectangleF bounds, string pose, bool left, PointF logicalPoint)
    {
        Mark mark = Find(pose);
        PointF[] pts = new PointF[mark.Pins.Length];
        for (int i = 0; i < mark.Pins.Length; i++)
        {
            float nx = left ? 1f - mark.Pins[i].X : mark.Pins[i].X;
            pts[i] = new PointF(bounds.X + nx * bounds.Width, bounds.Y + mark.Pins[i].Y * bounds.Height);
        }
        float dMouth = DistSq(logicalPoint, pts[0]);
        float dEyes = DistSq(logicalPoint, pts[1]);
        float dEar = DistSq(logicalPoint, pts[2]);
        float dChest = DistSq(logicalPoint, pts[3]);
        float dHip = DistSq(logicalPoint, pts[4]);
        float dFrontPaw = DistSq(logicalPoint, pts[5]);
        float dBackPaw = DistSq(logicalPoint, pts[6]);
        float dTail = DistSq(logicalPoint, pts[7]);

        // Specific high-affinity zones first: front paw & tail tip.
        if (dFrontPaw <= 26f * 26f && dFrontPaw < dMouth && dFrontPaw < dChest)
            return PetZone.Paw;
        if (dTail <= 24f * 24f && dTail < dHip && dTail < dBackPaw)
            return PetZone.Tail;

        float headScore = Math.Min(dEyes, dEar);
        float chinScore = Math.Min(dMouth, dChest);
        float backScore = Math.Min(dHip, dBackPaw);
        if (headScore <= chinScore && headScore <= backScore) return PetZone.Head;
        if (chinScore <= backScore) return PetZone.Chin;
        return PetZone.Back;
    }

    private static float DistSq(PointF a, PointF b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    public PointF Muzzle(RectangleF bounds, string pose, bool left, long poseAge, long now)
    {
        Mark mark = Find(pose);
        PointF point = NormalMouth(mark, left);
        int duration = squatBridge == null ? TransitionTime : SquatTransitionTime;
        if (current == mark && direction == left && (morphActive || squatBridge != null) && now >= changedAt && now - changedAt < duration)
        {
            float mix = (float)Ease((double)(now - changedAt) / duration);
            point = new PointF(oldMouth.X + (point.X - oldMouth.X) * mix, oldMouth.Y + (point.Y - oldMouth.Y) * mix);
            if (morphActive) point.Y += morpher.FootShift;
        }
        RectangleF dest = Position(bounds, mark.Name, poseAge, now, left);
        return new PointF(dest.Left + point.X * dest.Width, dest.Top + point.Y * dest.Height);
    }

    private void Frame(Graphics g, Bitmap atlas, RectangleF box, int frame, bool left)
    {
        int w = atlas.Width / 4, h = atlas.Height / 2;
        PointF[] destination = {
            new PointF(left ? box.Right : box.Left, box.Top),
            new PointF(left ? box.Left : box.Right, box.Top),
            new PointF(left ? box.Right : box.Left, box.Bottom)
        };
        g.DrawImage(atlas, destination, new RectangleF((frame % 4) * w, (frame / 4) * h, w, h),
                    GraphicsUnit.Pixel, sampling);
    }

    internal void DrawGroundShadow(Graphics g, RectangleF bounds, string pose, bool left, long poseAge, long now)
    {
        Mark mark = Find(pose == "scent" ? "sniff" : pose);
        string p = mark.Name;
        float cx, w, h, groundY;
        float alphaScale = 1f;

        if (p == "lie" || p == "sleep" || p == "paw" || p == "wake")
        {
            cx = 0.52f; w = 0.62f; h = 0.088f; groundY = 0.94f;
        }
        else if (p == "run")
        {
            double stride = Wave(poseAge, 493);
            double lift = stride * stride; // 0..1 jump phase
            cx = 0.50f; w = 0.58f - (float)(0.07 * lift); h = 0.076f; groundY = 0.93f;
            alphaScale = 1f - (float)(0.34 * lift);
        }
        else if (p == "stand" || p == "walk" || p == "carry" || p == "sniff" || p == "eat" ||
                 p == "bow" || p == "tug" || p == "pee" || p == "poop" || pose == "scent")
        {
            cx = 0.50f; w = 0.56f; h = 0.082f; groundY = 0.945f;
        }
        else
        {
            // Seated poses: sit, gaze, yawn, close, bee, lick, reach
            cx = 0.51f; w = 0.44f; h = 0.082f; groundY = 0.945f;
        }

        if (left) cx = 1f - cx;
        float sw = bounds.Width * w;
        float sh = bounds.Height * h;
        float sx = bounds.X + bounds.Width * cx - sw * 0.5f;
        float sy = bounds.Y + bounds.Height * groundY - sh * 0.42f;
        // Clamp cleanly inside the 218x171 layered canvas so the bottom never clips.
        if (sy + sh > bounds.Bottom + 5f) sy = bounds.Bottom + 5f - sh;

        int centerAlpha = Math.Max(14, Math.Min(54, (int)Math.Round(46 * alphaScale)));
        GraphicsState saved = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath oval = new GraphicsPath())
            {
                oval.AddEllipse(sx, sy, sw, sh);
                using (PathGradientBrush brush = new PathGradientBrush(oval))
                {
                    brush.CenterPoint = new PointF(sx + sw * 0.5f, sy + sh * 0.5f);
                    brush.CenterColor = Color.FromArgb(centerAlpha, 34, 28, 22);
                    brush.SurroundColors = new Color[] { Color.FromArgb(0, 34, 28, 22) };
                    brush.FocusScales = new PointF(0.45f, 0.35f);
                    g.FillPath(brush, oval);
                }
            }
        }
        finally { g.Restore(saved); }
    }

    public void Draw(Graphics g, RectangleF bounds, string pose, bool left, long poseAge, long now)
    {
        DrawPose(g, bounds, pose, left, poseAge, now, -1);
    }

    internal void DrawRaisedPaw(Graphics g, RectangleF bounds, bool left, int frame, long now)
    {
        DrawPose(g, bounds, "reach", left, 0, now, frame);
    }

    // Each sector holds six viewing angles and eight walking phases.
    // Front and rear are full photographs shared by the two sides of the turn.
    private static readonly string[] ScentSheets = {
        "lumi.scent.0","lumi.scent.1","lumi.scent.2","lumi.scent.3",
        "lumi.scent.4","lumi.scent.5","lumi.scent.6","lumi.scent.7"
    };
    internal void DrawScent(Graphics g, RectangleF bounds, int heading, int step, bool left, long now)
    {
        int angles = ScentSearch.Headings / ScentSheets.Length;
        Bitmap sheet = Atlas(ScentSheets[heading / angles]);
        int w = sheet.Width / angles, h = sheet.Height / 8;
        GraphicsState saved = g.Save();
        try
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(sheet, bounds, new RectangleF((heading % angles) * w, step * h, w, h), GraphicsUnit.Pixel);
        }
        finally { g.Restore(saved); }
        morphActive = false;
        squatBridge = null; current = Find("sniff"); direction = left; changedAt = now;
    }

    private void DrawPose(Graphics g, RectangleF bounds, string pose, bool left, long poseAge, long now, int frame)
    {
        Mark mark = Find(pose);
        Bitmap atlas = Atlas(mark);
        if (current != mark || direction != left)
        {
            morphActive = false;
            squatBridge = null;
            if (current != null)
            {
                oldMouth = NormalMouth(current, direction);
                if (direction == left) squatBridge = SquatBridge(current.Name, mark.Name);
                standingUp = mark.Name == "stand";
                if (squatBridge == null)
                {
                    morpher.Prepare(GetPlate(current, direction), GetPlate(mark, left));
                    morphActive = true;
                }
            }
            changedAt = now;
            current = mark;
            direction = left;
        }
        RectangleF dest = Position(bounds, mark.Name, poseAge, now, left);
        GraphicsState saved = g.Save();
        try
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            long age = Math.Max(0, now - changedAt);
            if (squatBridge != null && age < SquatTransitionTime)
            {
                int phase = (int)Math.Round(7 * Ease((double)age / SquatTransitionTime));
                Frame(g, Atlas(squatBridge), dest, standingUp ? 7 - phase : phase, left);
            }
            else if (morphActive && age < TransitionTime)
                g.DrawImage(morpher.At(Ease((double)age / TransitionTime)), dest);
            else
            {
                squatBridge = null;
                morphActive = false;
                Frame(g, atlas, dest, frame >= 0 ? frame : Detail(mark, poseAge, now), left);
            }
        }
        finally { g.Restore(saved); }
    }

    public void Dispose()
    {
        morpher.Dispose();
        foreach (Bitmap image in images.Values) image.Dispose();
        images.Clear();
        recent.Clear();
        plates.Clear();
        recentPlates.Clear();
        sampling.Dispose();
    }

    // Cached anatomy plate (pixels + signed edge distance) reused across transitions.
    private sealed class MorphPlate
    {
        internal const int W = 240, H = 200;
        internal readonly byte[] Pixels = new byte[W * H * 4];
        internal readonly PointF[] Pins;
        internal readonly float[] Edge = new float[W * H];
        internal int Floor;

        internal MorphPlate(Bitmap atlas, bool flip, Mark mark)
        {
            Pins = new PointF[mark.Pins.Length + 4];
            for (int i = 0; i < mark.Pins.Length; i++)
                Pins[i] = new PointF((flip ? 1 - mark.Pins[i].X : mark.Pins[i].X) * W, mark.Pins[i].Y * H);
            Pins[Pins.Length - 4] = PointF.Empty; Pins[Pins.Length - 3] = new PointF(W, 0);
            Pins[Pins.Length - 2] = new PointF(W, H); Pins[Pins.Length - 1] = new PointF(0, H);
            using (Bitmap flat = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(flat))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    Point[] dst = { new Point(flip ? W : 0, 0), new Point(flip ? 0 : W, 0),
                                    new Point(flip ? W : 0, H) };
                    g.DrawImage(atlas, dst, new Rectangle(0, 0, atlas.Width / 4, atlas.Height / 2), GraphicsUnit.Pixel);
                }
                BitmapData bits = flat.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try { Marshal.Copy(bits.Scan0, Pixels, 0, Pixels.Length); }
                finally { flat.UnlockBits(bits); }
            }
            MeasureEdges();
        }

        private bool Inside(int pixel) { return Pixels[4 * pixel + 3] >= 128; }
        private void MeasureEdges()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int k = y * W + x;
                    bool inside = Inside(k);
                    if (inside) Floor = y;
                    Edge[k] = x == 0 || x == W - 1 || y == 0 || y == H - 1 ||
                        inside != Inside(k - 1) || inside != Inside(k + 1) ||
                        inside != Inside(k - W) || inside != Inside(k + W) ? .4f : W;
                }
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int k = y * W + x;
                    Edge[k] = Math.Min(Edge[k], Math.Min(Math.Min(Edge[k - 1], Edge[k - W]) + 1,
                        Math.Min(Edge[k - W - 1], Edge[k - W + 1]) + 1.4142f));
                }
            for (int y = H - 2; y > 0; y--)
                for (int x = W - 2; x > 0; x--)
                {
                    int k = y * W + x;
                    Edge[k] = Math.Min(Edge[k], Math.Min(Math.Min(Edge[k + 1], Edge[k + W]) + 1,
                        Math.Min(Edge[k + W - 1], Edge[k + W + 1]) + 1.4142f));
                }
            for (int k = 0; k < Edge.Length; k++) if (!Inside(k)) Edge[k] = -Edge[k];
        }
    }

    // Pooled renderer avoids allocating a 240x200 Bitmap and byte[] on every posture change.
    private sealed class MorphRenderer : IDisposable
    {
        private const int W = MorphPlate.W, H = MorphPlate.H;
        private const int Spacing = 6, Columns = W / Spacing + 2, Rows = H / Spacing + 2;
        private readonly byte[] buffer = new byte[W * H * 4];
        private readonly PointF[] field = new PointF[Rows * Columns];
        private readonly Bitmap output = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        private MorphPlate a, b;
        private int previous = -1;
        internal float FootShift { get; private set; }

        internal void Prepare(MorphPlate from, MorphPlate to)
        {
            a = from;
            b = to;
            previous = -1;
            FootShift = 0;
        }

        private static float Lerp(float x, float y, float t) { return x + (y - x) * t; }

        private void Map(float t)
        {
            for (int row = 0; row < Rows; row++)
                for (int col = 0; col < Columns; col++)
                {
                    float wx = 0, wy = 0, total = 0;
                    for (int i = 0; i < a.Pins.Length; i++)
                    {
                        PointF p = a.Pins[i], q = b.Pins[i];
                        float dx = col * Spacing - Lerp(p.X, q.X, t), dy = row * Spacing - Lerp(p.Y, q.Y, t);
                        float dist = 5 + dx * dx + dy * dy;
                        float weight = 1 / (dist * dist);
                        wx += (q.X - p.X) * weight; wy += (q.Y - p.Y) * weight;
                        total += weight;
                    }
                    field[row * Columns + col] = new PointF(wx / total, wy / total);
                }
        }

        internal Bitmap At(double fraction)
        {
            int step = Math.Max(0, Math.Min(16, (int)Math.Round(fraction * 16)));
            if (step == previous) return output;
            previous = step;
            float t = step / 16f;
            float blend = (float)Ease(Math.Min(1f, Math.Max(0f, (t - .22f) / .56f)));
            Map(t);
            int bottom = 0;
            byte[] aPix = a.Pixels, bPix = b.Pixels;
            float[] aEdge = a.Edge, bEdge = b.Edge;
            for (int y = 0; y < H; y++)
            {
                int row = y / Spacing * Columns;
                float v = (y % Spacing) / (float)Spacing;
                for (int x = 0; x < W; x++)
                {
                    float u = (x % Spacing) / (float)Spacing;
                    int cell = row + x / Spacing;
                    PointF p = field[cell], q = field[cell + 1], r = field[cell + Columns], s = field[cell + Columns + 1];
                    float dx = Lerp(Lerp(p.X, q.X, u), Lerp(r.X, s.X, u), v);
                    float dy = Lerp(Lerp(p.Y, q.Y, u), Lerp(r.Y, s.Y, u), v);
                    int ax = Math.Max(0, Math.Min(W - 1, (int)(x - t * dx + .5f)));
                    int ay = Math.Max(0, Math.Min(H - 1, (int)(y - t * dy + .5f)));
                    int bx = Math.Max(0, Math.Min(W - 1, (int)(x + (1 - t) * dx + .5f)));
                    int by = Math.Max(0, Math.Min(H - 1, (int)(y + (1 - t) * dy + .5f)));
                    int ai = (ay * W + ax) * 4, bi = (by * W + bx) * 4;
                    int dest = (y * W + x) * 4;
                    float aa = aPix[ai + 3], ba = bPix[bi + 3];
                    float linear = Lerp(aa, ba, blend);
                    float distance = Lerp(aEdge[ai >> 2], bEdge[bi >> 2], t);
                    float solid = 255 * Math.Min(1, Math.Max(0, .5f + distance * .78f));
                    float alpha = Lerp(linear, solid, 4 * t * (1 - t));
                    float weightA = aa * (1 - blend), weightB = ba * blend;
                    if (linear < 1)
                    {
                        if (aa > ba && aa > 0) { weightA = aa; weightB = 0; }
                        else if (ba > 0) { weightB = ba; weightA = 0; }
                        else alpha = 0;
                    }
                    float total = Math.Max(1, weightA + weightB);
                    float wa = alpha * weightA / (Math.Max(1, aa) * total);
                    float wb = alpha * weightB / (Math.Max(1, ba) * total);
                    buffer[dest + 0] = (byte)Math.Min(255, aPix[ai + 0] * wa + bPix[bi + 0] * wb);
                    buffer[dest + 1] = (byte)Math.Min(255, aPix[ai + 1] * wa + bPix[bi + 1] * wb);
                    buffer[dest + 2] = (byte)Math.Min(255, aPix[ai + 2] * wa + bPix[bi + 2] * wb);
                    buffer[dest + 3] = (byte)alpha;
                    if (alpha >= 128) bottom = y;
                }
            }
            int shift = Math.Max(0, Math.Min(H / 10, (int)Math.Round(Lerp(a.Floor, b.Floor, t)) - bottom));
            FootShift = shift / (float)H;
            if (shift > 0)
            {
                Buffer.BlockCopy(buffer, 0, buffer, shift * W * 4, (H - shift) * W * 4);
                Array.Clear(buffer, 0, shift * W * 4);
            }
            BitmapData data = output.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(buffer, 0, data.Scan0, buffer.Length); }
            finally { output.UnlockBits(data); }
            return output;
        }

        public void Dispose() { output.Dispose(); }
    }
}
