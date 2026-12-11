using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace CapsLockViewer;

/// <summary>
/// The on-screen alert: a rounded pill that fades in on the monitor you are using, holds, and fades out.
/// It never takes focus and clicks pass straight through it.
/// </summary>
internal sealed class AlertWindow : Form
{
    private const int FadeInMs = 110, HoldMs = 1300, FadeOutMs = 260;

    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    private Bitmap? _frame;
    private Point _location;
    private DateTime _start;
    private bool _holdOnly;

    public AlertWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(1, 1);
        _anim.Tick += (_, _) => Step();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW
                        | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    public void Flash(LockKey key, bool on, AlertPosition position)
    {
        var (screen, scale) = Native.ActiveScreen();
        var palette = Theme.System;

        _frame?.Dispose();
        _frame = Render(key, on, scale, palette);

        var work = screen.WorkingArea;
        int x = work.Left + (work.Width - _frame.Width) / 2;
        int margin = (int)(56 * scale);
        int y = position switch
        {
            AlertPosition.Top => work.Top + margin - (int)(16 * scale),
            AlertPosition.Center => work.Top + (work.Height - _frame.Height) / 2,
            _ => work.Bottom - _frame.Height - margin + (int)(16 * scale),
        };
        _location = Soak.Quiet ? new Point(-30000, -30000) : new Point(x, y);

        bool alreadyShowing = Visible && _anim.Enabled;
        if (!Visible) Show();
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);

        // A second press while the pill is up swaps its content in place instead of fading again.
        _holdOnly = alreadyShowing;
        _start = DateTime.UtcNow;
        _anim.Start();
        Step();
    }

    private void Step()
    {
        double t = (DateTime.UtcNow - _start).TotalMilliseconds;
        double alpha;
        if (_holdOnly) t += FadeInMs;
        if (t < FadeInMs) alpha = EaseOut(t / FadeInMs);
        else if (t < FadeInMs + HoldMs) alpha = 1;
        else if (t < FadeInMs + HoldMs + FadeOutMs) alpha = 1 - EaseIn((t - FadeInMs - HoldMs) / FadeOutMs);
        else
        {
            _anim.Stop();
            Hide();
            _frame?.Dispose();
            _frame = null;
            return;
        }
        // Slide 6 px toward its resting place while fading in.
        int rise = t < FadeInMs ? (int)((1 - alpha) * 6) : 0;
        Present((byte)(alpha * 255), rise);
    }

    private static double EaseOut(double x) => 1 - Math.Pow(1 - Math.Clamp(x, 0, 1), 3);
    private static double EaseIn(double x) => Math.Pow(Math.Clamp(x, 0, 1), 2);

    private void Present(byte alpha, int dy)
    {
        if (_frame == null || !IsHandleCreated) return;
        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        IntPtr memDc = Native.CreateCompatibleDC(screenDc);
        IntPtr hBmp = _frame.GetHbitmap(Color.FromArgb(0));
        IntPtr old = Native.SelectObject(memDc, hBmp);
        try
        {
            var size = new Native.SIZE(_frame.Width, _frame.Height);
            var src = new Native.POINT(0, 0);
            var dst = new Native.POINT(_location.X, _location.Y + dy);
            var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
        }
        finally
        {
            Native.SelectObject(memDc, old);
            Native.DeleteObject(hBmp);
            Native.DeleteDC(memDc);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>Icon, key name, and an ON or OFF chip, on a pill with a soft shadow.</summary>
    public static Bitmap Render(LockKey key, bool on, float s, Palette p)
    {
        int shadow = (int)(18 * s);
        using var nameFont = Theme.Font(15 * s, semibold: true);
        using var chipFont = Theme.Font(12 * s, semibold: true);
        string name = LockKeys.Name(key);
        string chip = on ? "ON" : "OFF";

        SizeF nameSize, chipSize;
        using (var probe = new Bitmap(1, 1))
        using (var pg = Graphics.FromImage(probe))
        {
            nameSize = pg.MeasureString(name, nameFont, PointF.Empty, StringFormat.GenericTypographic);
            chipSize = pg.MeasureString(chip, chipFont, PointF.Empty, StringFormat.GenericTypographic);
        }

        float h = 56 * s, icon = 30 * s, padL = 13 * s, gap = 12 * s;
        float chipW = Math.Max(chipSize.Width + 20 * s, 46 * s), chipH = 24 * s;
        float w = padL + icon + gap + nameSize.Width + 28 * s + chipW + 14 * s;
        w = Math.Max(w, 250 * s);

        var bmp = new Bitmap((int)Math.Ceiling(w) + shadow * 2, (int)Math.Ceiling(h) + shadow * 2, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        IconFactory.Configure(g);
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.Clear(Color.Transparent);

        var body = new RectangleF(shadow, shadow, w, h);
        float radius = h / 2f;

        // Soft shadow: stacked translucent pills, offset down a little.
        for (int i = 10; i >= 1; i--)
        {
            float grow = i * 1.6f * s;
            var r = RectangleF.Inflate(body, grow, grow);
            r.Offset(0, 4 * s);
            using var sp = IconFactory.RoundedRect(r, radius + grow);
            using var sb = new SolidBrush(Color.FromArgb(p.Light ? 5 : 9, 0, 0, 0));
            g.FillPath(sb, sp);
        }

        var fill = p.Light ? Color.FromArgb(250, 252, 252, 252) : Color.FromArgb(246, 38, 38, 40);
        using (var path = IconFactory.RoundedRect(body, radius))
        using (var b = new SolidBrush(fill))
        using (var pen = new Pen(p.Light ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255), Math.Max(1, s)))
        {
            g.FillPath(b, path);
            g.DrawPath(pen, path);
        }

        float cy = body.Y + h / 2f;
        IconFactory.Draw(g, new RectangleF(body.X + padL, cy - icon / 2f, icon, icon), key, on, p.Light);

        using (var tb = new SolidBrush(p.Text))
            g.DrawString(name, nameFont, tb, body.X + padL + icon + gap, cy - nameSize.Height / 2f, StringFormat.GenericTypographic);

        var chipRect = new RectangleF(body.Right - 14 * s - chipW, cy - chipH / 2f, chipW, chipH);
        using (var cp = IconFactory.RoundedRect(chipRect, chipH / 2f))
        {
            if (on)
            {
                using var cb = new SolidBrush(Theme.Brand);
                g.FillPath(cb, cp);
            }
            else
            {
                using var cb = new SolidBrush(p.Light ? Color.FromArgb(232, 232, 232) : Color.FromArgb(62, 62, 64));
                g.FillPath(cb, cp);
            }
        }
        using (var ct = new SolidBrush(on ? Color.White : p.SubText))
        {
            var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var tr = chipRect;
            tr.Offset(0, 0.5f * s);
            g.DrawString(chip, chipFont, ct, tr, sf);
        }
        return bmp;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _anim.Dispose(); _frame?.Dispose(); }
        base.Dispose(disposing);
    }
}
