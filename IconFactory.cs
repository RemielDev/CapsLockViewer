using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace CapsLockViewer;

/// <summary>Draws every icon in memory: tray icons, window icons, in-app glyphs and the Store tiles.</summary>
internal static class IconFactory
{
    private static readonly int[] TraySizes = { 16, 20, 24, 32, 40, 48, 64 };
    private static readonly int[] AppSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    /// <summary>The off-state outline has to contrast with the taskbar, so it is white on a dark taskbar and near-black on a light one.</summary>
    public static Color OffInk(bool lightSurface) => lightSurface ? Color.FromArgb(255, 30, 30, 30) : Color.FromArgb(240, 255, 255, 255);

    public static Icon Tray(LockKey key, bool on, bool lightTaskbar) =>
        BuildIco(TraySizes, TraySizes.Select(s => Png(Glyph(s, key, on, lightTaskbar))).ToArray());

    public static Icon App() => BuildIco(AppSizes, AppSizes.Select(s => Png(Glyph(s, LockKey.Caps, true, false))).ToArray());

    public static Bitmap Glyph(int size, LockKey key, bool on, bool lightSurface)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        Configure(g);
        g.Clear(Color.Transparent);
        Draw(g, new RectangleF(0, 0, size, size), key, on, lightSurface);
        return bmp;
    }

    /// <summary>Rounded square with a letter. On: filled brand cyan with a white letter. Off: outline in the surface's ink.</summary>
    public static void Draw(Graphics g, RectangleF box, LockKey key, bool on, bool lightSurface)
    {
        float size = Math.Min(box.Width, box.Height);
        float pad = MathF.Max(1f, size * 0.06f);
        float radius = size * 0.22f;
        var rect = new RectangleF(box.X + pad, box.Y + pad, size - 2 * pad, size - 2 * pad);
        var ink = OffInk(lightSurface);

        if (on)
        {
            using var path = RoundedRect(rect, radius);
            using var bg = new SolidBrush(Theme.Brand);
            g.FillPath(bg, path);
        }
        else
        {
            float stroke = MathF.Max(1.25f, size * 0.075f);
            var inset = RectangleF.Inflate(rect, -stroke / 2f, -stroke / 2f);
            using var path = RoundedRect(inset, MathF.Max(1f, radius - stroke / 2f));
            using var pen = new Pen(ink, stroke) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, path);
        }

        using var letter = LetterPath(LockKeys.Glyph(key), rect, size);
        using var fg = new SolidBrush(on ? Color.White : ink);
        g.FillPath(fg, letter);
    }

    /// <summary>The letter, scaled to a fixed cap height and centred on its real outline, not the font's line box.</summary>
    private static GraphicsPath LetterPath(string text, RectangleF rect, float size)
    {
        var path = new GraphicsPath();
        using var family = new FontFamily("Segoe UI");
        path.AddString(text, family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
        var b = path.GetBounds();
        float targetH = size * 0.52f;
        float scale = targetH / b.Height;
        float cx = rect.X + rect.Width / 2f, cy = rect.Y + rect.Height / 2f;
        using var m = new Matrix();
        m.Translate(cx, cy);
        m.Scale(scale, scale);
        m.Translate(-(b.X + b.Width / 2f), -(b.Y + b.Height / 2f));
        path.Transform(m);
        return path;
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Configure(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.CompositingQuality = CompositingQuality.HighQuality;
    }

    private static Icon BuildIco(int[] sizes, byte[][] pngs)
    {
        var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            bw.Write((short)0); bw.Write((short)1); bw.Write((short)pngs.Length);
            int offset = 6 + 16 * pngs.Length;
            for (int i = 0; i < pngs.Length; i++)
            {
                int s = sizes[i];
                bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0); bw.Write((byte)0);
                bw.Write((short)1); bw.Write((short)32);
                bw.Write(pngs[i].Length); bw.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (var p in pngs) bw.Write(p);
        }
        ms.Position = 0;
        return new Icon(ms);
    }

    private static byte[] Png(Bitmap bmp)
    {
        using (bmp)
        using (var ms = new MemoryStream())
        {
            bmp.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
    }

    // ---- Command-line exports for the README previews, the Store tiles and the exe icon ----

    public static int ExportPreview(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            foreach (var s in new[] { 16, 24, 32, 64, 128 })
            {
                File.WriteAllBytes(Path.Combine(dir, $"on-{s}.png"), Png(Glyph(s, LockKey.Caps, true, false)));
                File.WriteAllBytes(Path.Combine(dir, $"off-{s}.png"), Png(Glyph(s, LockKey.Caps, false, false)));
                File.WriteAllBytes(Path.Combine(dir, $"off-light-{s}.png"), Png(Glyph(s, LockKey.Caps, false, true)));
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    public static int ExportIco(string file)
    {
        try
        {
            using var icon = App();
            using var fs = File.Create(file);
            icon.Save(fs);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    public static int ExportStoreAssets(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            (string name, int w, int h)[] tiles =
            {
                ("StoreLogo.png", 50, 50), ("Square44x44Logo.png", 44, 44), ("Square71x71Logo.png", 71, 71),
                ("Square150x150Logo.png", 150, 150), ("Square310x310Logo.png", 310, 310),
                ("Wide310x150Logo.png", 310, 150), ("SplashScreen.png", 620, 300),
            };
            foreach (var (name, w, h) in tiles)
            {
                using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    Configure(g);
                    g.Clear(Color.Transparent);
                    float side = Math.Min(w, h) * 0.78f;
                    Draw(g, new RectangleF((w - side) / 2f, (h - side) / 2f, side, side), LockKey.Caps, true, false);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
