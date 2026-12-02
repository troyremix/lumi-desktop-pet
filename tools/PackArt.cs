using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

internal static class PackArt
{
    private static ImageCodecInfo GetJpegEncoder()
    {
        foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
            if (c.MimeType == "image/jpeg") return c;
        throw new InvalidOperationException("JPEG encoder unavailable.");
    }

    private static void EncodeLimg(string pngPath, string outPath, long quality)
    {
        using (Bitmap src = new Bitmap(pngPath))
        {
            int w = src.Width, h = src.Height;
            Rectangle rect = new Rectangle(0, 0, w, h);
            byte[] rgba = new byte[w * h * 4];
            using (Bitmap argb = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(argb))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImageUnscaled(src, 0, 0);
                }
                BitmapData bd = argb.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(bd.Scan0, rgba, 0, rgba.Length); }
                finally { argb.UnlockBits(bd); }
            }

            byte[] alpha = new byte[w * h];
            byte[] mask = new byte[w * h];
            byte[] rgb = new byte[w * h * 3];
            for (int i = 0; i < w * h; i++)
            {
                byte a = rgba[i * 4 + 3];
                alpha[i] = a;
                mask[i] = a > 0 ? (byte)1 : (byte)0;
                rgb[i * 3 + 0] = rgba[i * 4 + 0];
                rgb[i * 3 + 1] = rgba[i * 4 + 1];
                rgb[i * 3 + 2] = rgba[i * 4 + 2];
            }

            // Bleed foreground RGB into adjacent transparent pixels so JPEG blocks never fringe fur edges.
            byte[] nextMask = new byte[w * h];
            byte[] nextRgb = new byte[w * h * 3];
            for (int pass = 0; pass < 6; pass++)
            {
                Buffer.BlockCopy(mask, 0, nextMask, 0, mask.Length);
                Buffer.BlockCopy(rgb, 0, nextRgb, 0, rgb.Length);
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x;
                        if (mask[idx] != 0) continue;
                        int b = 0, g = 0, r = 0, c = 0;
                        int y0 = y > 0 ? y - 1 : 0, y1 = y + 1 < h ? y + 1 : h - 1;
                        int x0 = x > 0 ? x - 1 : 0, x1 = x + 1 < w ? x + 1 : w - 1;
                        for (int ny = y0; ny <= y1; ny++)
                        {
                            int nrow = ny * w;
                            for (int nx = x0; nx <= x1; nx++)
                            {
                                int ni = nrow + nx;
                                if (mask[ni] != 0)
                                {
                                    int n3 = ni * 3;
                                    b += rgb[n3 + 0]; g += rgb[n3 + 1]; r += rgb[n3 + 2]; c++;
                                }
                            }
                        }
                        if (c > 0)
                        {
                            int o3 = idx * 3;
                            nextRgb[o3 + 0] = (byte)(b / c);
                            nextRgb[o3 + 1] = (byte)(g / c);
                            nextRgb[o3 + 2] = (byte)(r / c);
                            nextMask[idx] = 1;
                        }
                    }
                }
                Buffer.BlockCopy(nextMask, 0, mask, 0, mask.Length);
                Buffer.BlockCopy(nextRgb, 0, rgb, 0, rgb.Length);
            }

            byte[] jpegBytes;
            using (Bitmap rgbBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                BitmapData bd = rgbBmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    int stride = bd.Stride;
                    byte[] rowBuf = new byte[stride];
                    for (int y = 0; y < h; y++)
                    {
                        Buffer.BlockCopy(rgb, y * w * 3, rowBuf, 0, w * 3);
                        Marshal.Copy(rowBuf, 0, IntPtr.Add(bd.Scan0, y * stride), stride);
                    }
                }
                finally { rgbBmp.UnlockBits(bd); }
                using (MemoryStream ms = new MemoryStream())
                using (EncoderParameters ep = new EncoderParameters(1))
                {
                    ep.Param[0] = new EncoderParameter(Encoder.Quality, quality);
                    rgbBmp.Save(ms, GetJpegEncoder(), ep);
                    jpegBytes = ms.ToArray();
                }
            }

            byte[] alphaDeflate;
            using (MemoryStream ms = new MemoryStream())
            {
                using (DeflateStream ds = new DeflateStream(ms, CompressionLevel.Optimal, true))
                    ds.Write(alpha, 0, alpha.Length);
                alphaDeflate = ms.ToArray();
            }

            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            using (FileStream fs = File.Create(outPath))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(0x474D494C); // 'LIMG'
                bw.Write(w);
                bw.Write(h);
                bw.Write(jpegBytes.Length);
                bw.Write(alphaDeflate.Length);
                bw.Write(jpegBytes);
                bw.Write(alphaDeflate);
            }
        }
    }

    private static string ResourceNameFor(string fileName)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
        if (stem == "stand-pee") return "lumi.bridge.pee.limg";
        if (stem == "stand-poop") return "lumi.bridge.poop.limg";
        if (stem.StartsWith("scent-")) return "lumi.scent." + stem.Substring(6) + ".limg";
        return "lumi.art." + stem + ".limg";
    }

    public static int Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : Environment.CurrentDirectory;
        string artDir = Path.Combine(root, "art");
        string packedDir = Path.Combine(root, "art-packed");
        Directory.CreateDirectory(packedDir);

        List<string> rsp = new List<string>();
        rsp.Add("/resource:portrait.jpg,lumi.portrait.jpg");

        long origTotal = 0, packedTotal = 0;
        int encoded = 0;

        // Pack prop-plush.png
        string plushSrc = Path.Combine(root, "prop-plush.png");
        string plushOut = Path.Combine(packedDir, "prop-plush.limg");
        if (File.Exists(plushSrc))
        {
            origTotal += new FileInfo(plushSrc).Length;
            if (!File.Exists(plushOut) || File.GetLastWriteTimeUtc(plushOut) < File.GetLastWriteTimeUtc(plushSrc))
            {
                EncodeLimg(plushSrc, plushOut, 92);
                encoded++;
            }
            packedTotal += new FileInfo(plushOut).Length;
            rsp.Add("/resource:art-packed\\prop-plush.limg,lumi.plush.limg");
        }

        string[] pngs = Directory.GetFiles(artDir, "*.png");
        Array.Sort(pngs, StringComparer.OrdinalIgnoreCase);
        foreach (string src in pngs)
        {
            string name = Path.GetFileName(src);
            // carry.png is byte-identical to walk.png; Artwork.cs maps carry -> walk directly.
            if (string.Equals(name, "carry.png", StringComparison.OrdinalIgnoreCase)) continue;
            string stem = Path.GetFileNameWithoutExtension(name);
            string outPath = Path.Combine(packedDir, stem + ".limg");
            long quality = stem.StartsWith("scent-", StringComparison.OrdinalIgnoreCase) ? 88 : 92;
            origTotal += new FileInfo(src).Length;
            if (!File.Exists(outPath) || File.GetLastWriteTimeUtc(outPath) < File.GetLastWriteTimeUtc(src))
            {
                EncodeLimg(src, outPath, quality);
                encoded++;
            }
            packedTotal += new FileInfo(outPath).Length;
            rsp.Add("/resource:art-packed\\" + stem + ".limg," + ResourceNameFor(name));
        }

        File.WriteAllLines(Path.Combine(root, "art.rsp"), rsp.ToArray());
        Console.WriteLine("PackArt: {0} updated, {1:0.00} MB -> {2:0.00} MB (-{3:0.0}%)",
            encoded, origTotal / 1048576.0, packedTotal / 1048576.0,
            origTotal > 0 ? (1.0 - (double)packedTotal / origTotal) * 100.0 : 0.0);
        return 0;
    }
}
