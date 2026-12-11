using System.Drawing.Drawing2D;

namespace CapsLockViewer;

/// <summary>Shared look for the settings window: palette, DPI scale and fonts. Controls read it when they paint.</summary>
internal sealed class Ui : IDisposable
{
    public Palette P { get; private set; } = Theme.App;
    public float Scale { get; private set; } = 1f;
    public Font Body { get; private set; } = null!;
    public Font Caption { get; private set; } = null!;
    public Font Strong { get; private set; } = null!;
    public Font Section { get; private set; } = null!;
    public Font Title { get; private set; } = null!;

    public Ui(float scale) { Rebuild(scale); }

    public int S(float v) => (int)Math.Round(v * Scale);

    public void Rebuild(float scale)
    {
        Scale = scale;
        P = Theme.App;
        DisposeFonts();
        Body = Theme.Font(14 * scale);
        Caption = Theme.Font(12 * scale);
        Strong = Theme.Font(14 * scale, semibold: true);
        Section = Theme.Font(14 * scale, semibold: true);
        Title = Theme.Font(20 * scale, display: true);
    }

    private void DisposeFonts()
    {
        Body?.Dispose(); Caption?.Dispose(); Strong?.Dispose(); Section?.Dispose(); Title?.Dispose();
    }

    public void Dispose() => DisposeFonts();
}

internal abstract class UiControl : Control
{
    protected readonly Ui Ui;

    protected UiControl(Ui ui)
    {
        Ui = ui;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
               | ControlStyles.ResizeRedraw, true);
    }

    protected Palette P => Ui.P;

    protected static void DrawText(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags extra = 0) =>
        TextRenderer.DrawText(g, text, font, r, color,
            TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | extra);

    protected Graphics Begin(PaintEventArgs e, Color bg)
    {
        var g = e.Graphics;
        g.Clear(bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        return g;
    }

    protected void Card(Graphics g, Rectangle r, Color fill, bool stroke = true)
    {
        var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
        using var path = IconFactory.RoundedRect(rf, Ui.S(6));
        using var b = new SolidBrush(fill);
        g.FillPath(b, path);
        if (stroke)
        {
            using var pen = new Pen(P.Stroke, 1f);
            g.DrawPath(pen, path);
        }
    }
}

/// <summary>A Windows 11 style toggle with its On / Off label.</summary>
internal sealed class ToggleSwitch : UiControl
{
    private bool _checked;
    private float _knob;              // 0 = off, 1 = on, animated
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    private bool _hover, _down;

    public event EventHandler? CheckedChanged;

    public ToggleSwitch(Ui ui) : base(ui)
    {
        Cursor = Cursors.Hand;
        _anim.Tick += (_, _) =>
        {
            float target = _checked ? 1 : 0;
            _knob += (target - _knob) * 0.45f;
            if (Math.Abs(target - _knob) < 0.02f) { _knob = target; _anim.Stop(); }
            Invalidate();
        };
        TabStop = true;
    }

    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; _anim.Start(); Invalidate(); }
    }

    public void SetSilently(bool value) { _checked = value; _knob = value ? 1 : 0; Invalidate(); }

    public void Toggle()
    {
        Checked = !Checked;
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }

    public Size Preferred => new(Ui.S(90), Ui.S(24));

    protected override void OnClick(EventArgs e) { base.OnClick(e); Toggle(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter) Toggle(); base.OnKeyDown(e); }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, BackColor);
        float w = Ui.S(40), h = Ui.S(20);
        var track = new RectangleF(Width - w - 1, (Height - h) / 2f, w, h);

        DrawText(g, _checked ? "On" : "Off", Ui.Body, P.Text,
            new Rectangle(0, 0, (int)track.X - Ui.S(10), Height), TextFormatFlags.Right);

        using var path = IconFactory.RoundedRect(track, h / 2f);
        if (_checked)
        {
            var fill = _hover ? ControlPaint.Light(P.Accent, 0.12f) : P.Accent;
            using var b = new SolidBrush(fill);
            g.FillPath(b, path);
        }
        else
        {
            using var b = new SolidBrush(_hover ? Shade(BackColor, P.Light ? -0.04f : 0.05f) : BackColor);
            g.FillPath(b, path);
            using var pen = new Pen(P.ControlStroke, Math.Max(1f, Ui.Scale));
            g.DrawPath(pen, path);
        }

        float knobD = (_down ? 14 : _hover ? 14 : 12) * Ui.Scale;
        float left = track.X + h / 2f, right = track.Right - h / 2f;
        float cx = left + (right - left) * _knob;
        float cy = track.Y + h / 2f;
        var knobColor = _checked ? P.OnAccent : P.ControlStroke;
        using var kb = new SolidBrush(knobColor);
        g.FillEllipse(kb, cx - knobD / 2f, cy - knobD / 2f, knobD, knobD);

        if (Focused && ShowFocusCues)
        {
            using var fp = new Pen(P.Text, Math.Max(1f, Ui.Scale));
            using var fpath = IconFactory.RoundedRect(RectangleF.Inflate(track, Ui.S(3), Ui.S(3)), h / 2f + Ui.S(3));
            g.DrawPath(fp, fpath);
        }
    }

    internal static Color Shade(Color c, float amount)
    {
        int Adj(int v) => Math.Clamp((int)(v + 255 * amount), 0, 255);
        return Color.FromArgb(c.A, Adj(c.R), Adj(c.G), Adj(c.B));
    }

    protected override void Dispose(bool disposing) { if (disposing) _anim.Dispose(); base.Dispose(disposing); }
}

/// <summary>Pick one of a few options, like Bottom / Center / Top.</summary>
internal sealed class Segmented : UiControl
{
    private readonly string[] _items;
    private int _selected, _hover = -1;
    public event EventHandler? SelectedChanged;

    public Segmented(Ui ui, params string[] items) : base(ui) { _items = items; Cursor = Cursors.Hand; }

    public int Selected { get => _selected; set { _selected = value; Invalidate(); } }

    public Size Preferred
    {
        get
        {
            int w = _items.Sum(i => TextRenderer.MeasureText(i, Ui.Body).Width + Ui.S(22));
            return new Size(w + Ui.S(8), Ui.S(32));
        }
    }

    private Rectangle[] Cells()
    {
        var widths = _items.Select(i => TextRenderer.MeasureText(i, Ui.Body).Width + Ui.S(22)).ToArray();
        float scale = (Width - Ui.S(8)) / (float)widths.Sum();
        var cells = new Rectangle[_items.Length];
        float x = Ui.S(4);
        for (int i = 0; i < cells.Length; i++)
        {
            float w = widths[i] * scale;
            cells[i] = new Rectangle((int)x, Ui.S(4), (int)w, Height - Ui.S(8));
            x += w;
        }
        return cells;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = Array.FindIndex(Cells(), c => c.Contains(e.Location));
        if (h != _hover) { _hover = h; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int i = Array.FindIndex(Cells(), c => c.Contains(e.Location));
        if (i >= 0) { _selected = i; Invalidate(); SelectedChanged?.Invoke(this, EventArgs.Empty); }
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, BackColor);
        var outer = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = IconFactory.RoundedRect(outer, Ui.S(6)))
        using (var b = new SolidBrush(P.Light ? Color.FromArgb(236, 236, 236) : Color.FromArgb(32, 32, 32)))
        using (var pen = new Pen(P.Stroke))
        {
            g.FillPath(b, path);
            g.DrawPath(pen, path);
        }
        var cells = Cells();
        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            bool sel = i == _selected;
            if (sel || i == _hover)
            {
                using var path = IconFactory.RoundedRect(c, Ui.S(4));
                var fill = sel ? P.Accent : (P.Light ? Color.FromArgb(226, 226, 226) : Color.FromArgb(48, 48, 48));
                using var b = new SolidBrush(fill);
                g.FillPath(b, path);
            }
            DrawText(g, _items[i], sel ? Ui.Strong : Ui.Body, sel ? P.OnAccent : P.Text, c, TextFormatFlags.HorizontalCenter);
        }
    }
}

/// <summary>A flat rounded button. Primary uses the accent colour.</summary>
internal sealed class FlatButton : UiControl
{
    public bool Primary { get; set; }
    private bool _hover, _down;

    public FlatButton(Ui ui, string text, bool primary = false) : base(ui)
    {
        Text = text;
        Primary = primary;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public Size Preferred => new(TextRenderer.MeasureText(Text, Ui.Body).Width + Ui.S(32), Ui.S(32));

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, BackColor);
        Color fill, fg;
        if (Primary)
        {
            fill = _down ? ControlPaint.Dark(P.Accent, 0.08f) : _hover ? ControlPaint.Light(P.Accent, 0.12f) : P.Accent;
            fg = P.OnAccent;
        }
        else
        {
            var baseFill = P.Light ? Color.FromArgb(251, 251, 251) : Color.FromArgb(55, 55, 55);
            fill = _down ? ToggleSwitch.Shade(baseFill, -0.03f) : _hover ? ToggleSwitch.Shade(baseFill, P.Light ? -0.02f : 0.03f) : baseFill;
            fg = P.Text;
        }
        var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = IconFactory.RoundedRect(r, Ui.S(4));
        using var b = new SolidBrush(fill);
        g.FillPath(b, path);
        if (!Primary)
        {
            using var pen = new Pen(P.Light ? Color.FromArgb(220, 220, 220) : Color.FromArgb(70, 70, 70));
            g.DrawPath(pen, path);
        }
        DrawText(g, Text, Primary ? Ui.Strong : Ui.Body, fg, ClientRectangle, TextFormatFlags.HorizontalCenter);
        if (Focused && ShowFocusCues)
        {
            using var fp = new Pen(P.Text, Math.Max(1f, Ui.Scale));
            using var fpath = IconFactory.RoundedRect(RectangleF.Inflate(r, -2, -2), Ui.S(3));
            g.DrawPath(fp, fpath);
        }
    }
}

/// <summary>One setting card: title, a line of description, and a control on the right.</summary>
internal sealed class SettingRow : UiControl
{
    public string Title { get; set; }
    public string Description { get; set; }
    public Control? Trailing { get; }
    private bool _hover, _down;

    public SettingRow(Ui ui, string title, string description, Control? trailing) : base(ui)
    {
        Title = title;
        Description = description;
        Trailing = trailing;
        if (trailing != null)
        {
            Controls.Add(trailing);
            trailing.MouseEnter += (_, _) => SetHover(true);
            trailing.MouseLeave += (_, _) => SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position)));
        }
        if (trailing is ToggleSwitch) Cursor = Cursors.Hand;
    }

    private Color Fill => _down && Trailing is ToggleSwitch ? P.CardPressed : _hover ? P.CardHover : P.Card;

    private void SetHover(bool v) { if (_hover == v) return; _hover = v; if (Trailing != null) Trailing.BackColor = Fill; Invalidate(); }

    public int PreferredHeight => Ui.S(string.IsNullOrEmpty(Description) ? 52 : 66);

    protected override void OnMouseEnter(EventArgs e) { SetHover(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _down = false; SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position))); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; if (Trailing != null) Trailing.BackColor = Fill; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; if (Trailing != null) Trailing.BackColor = Fill; Invalidate(); base.OnMouseUp(e); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); if (Trailing is ToggleSwitch t) t.Toggle(); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Trailing == null) return;
        Size pref = Trailing switch
        {
            ToggleSwitch t => t.Preferred,
            Segmented s => s.Preferred,
            FlatButton b => b.Preferred,
            _ => Trailing.Size,
        };
        Trailing.Bounds = new Rectangle(Width - Ui.S(16) - pref.Width, (Height - pref.Height) / 2, pref.Width, pref.Height);
        Trailing.BackColor = Fill;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, P.Bg);
        Card(g, ClientRectangle, Fill);
        int left = Ui.S(16);
        int right = (Trailing?.Left ?? Width) - Ui.S(16);
        if (string.IsNullOrEmpty(Description))
        {
            DrawText(g, Title, Ui.Body, P.Text, new Rectangle(left, 0, right - left, Height));
            return;
        }
        int mid = Height / 2;
        DrawText(g, Title, Ui.Body, P.Text, new Rectangle(left, mid - Ui.S(21), right - left, Ui.S(22)));
        DrawText(g, Description, Ui.Caption, P.SubText, new Rectangle(left, mid + Ui.S(1), right - left, Ui.S(18)));
    }
}

/// <summary>Live state of one lock key. Clicking it presses the key.</summary>
internal sealed class StatusTile : UiControl
{
    public LockKey Key { get; }
    private bool _on, _hover, _down;

    public StatusTile(Ui ui, LockKey key) : base(ui)
    {
        Key = key;
        Cursor = Cursors.Hand;
        _on = LockKeys.IsOn(key);
    }

    public bool On { get => _on; set { if (_on == value) return; _on = value; Invalidate(); } }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); LockKeys.Toggle(Key); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, P.Bg);
        var fill = _down ? P.CardPressed : _hover ? P.CardHover : P.Card;
        Card(g, ClientRectangle, fill);

        if (_on)
        {
            // A thin brand-coloured line along the top marks the keys that are on.
            using var clip = IconFactory.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Ui.S(6));
            var state = g.Save();
            g.SetClip(clip);
            using var b = new SolidBrush(Theme.Brand);
            g.FillRectangle(b, 0, 0, Width, Ui.S(3));
            g.Restore(state);
        }

        int icon = Ui.S(32);
        int pad = Ui.S(14);
        var iconRect = new RectangleF(pad, (Height - icon) / 2f, icon, icon);
        IconFactory.Draw(g, iconRect, Key, _on, P.Light);

        int tx = pad + icon + Ui.S(12);
        int mid = Height / 2;
        DrawText(g, LockKeys.Name(Key), Ui.Caption, P.SubText, new Rectangle(tx, mid - Ui.S(19), Width - tx - Ui.S(6), Ui.S(18)));
        DrawText(g, _hover ? (_on ? "Turn off" : "Turn on") : (_on ? "On" : "Off"),
            Ui.Strong, _on && !_hover ? P.Accent : P.Text, new Rectangle(tx, mid - Ui.S(1), Width - tx - Ui.S(6), Ui.S(22)));
    }
}

/// <summary>Warning card shown when Windows hides the tray icon, with the button that fixes it.</summary>
internal sealed class Banner : UiControl
{
    public string Title { get; }
    public string Body { get; }
    public FlatButton Action { get; }

    public Banner(Ui ui, string title, string body, string action) : base(ui)
    {
        Title = title;
        Body = body;
        Action = new FlatButton(ui, action, primary: true);
        Controls.Add(Action);
    }

    private Color Fill => P.Light ? Color.FromArgb(255, 244, 206) : Color.FromArgb(67, 53, 25);

    public int MeasureHeight(int width)
    {
        int textW = width - Ui.S(16 + 28 + 16);
        var size = TextRenderer.MeasureText(Body, Ui.Caption, new Size(textW, int.MaxValue), TextFormatFlags.WordBreak);
        return Ui.S(16 + 20 + 4) + size.Height + Ui.S(12 + 32 + 16);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var pref = Action.Preferred;
        Action.Bounds = new Rectangle(Ui.S(44), Height - Ui.S(16) - pref.Height, pref.Width, pref.Height);
        Action.BackColor = Fill;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, P.Bg);
        Card(g, ClientRectangle, Fill);

        // Info glyph: a filled circle with an exclamation mark.
        float d = Ui.S(18);
        var c = new RectangleF(Ui.S(16), Ui.S(17), d, d);
        using (var b = new SolidBrush(P.Warn)) g.FillEllipse(b, c);
        DrawText(g, "!", Ui.Strong, P.Light ? Color.White : Color.Black, Rectangle.Round(c), TextFormatFlags.HorizontalCenter);

        int x = Ui.S(44);
        DrawText(g, Title, Ui.Strong, P.Text, new Rectangle(x, Ui.S(14), Width - x - Ui.S(16), Ui.S(22)));
        TextRenderer.DrawText(g, Body, Ui.Caption,
            new Rectangle(x, Ui.S(40), Width - x - Ui.S(16), Height - Ui.S(40 + 60)), P.Text,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }
}

/// <summary>App icon, name and a one-line status under it.</summary>
internal sealed class Header : UiControl
{
    public string Status { get; set; } = "";
    public Header(Ui ui) : base(ui) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, P.Bg);
        int icon = Ui.S(44);
        IconFactory.Draw(g, new RectangleF(0, (Height - icon) / 2f, icon, icon), LockKey.Caps, true, P.Light);
        int x = icon + Ui.S(14);
        DrawText(g, "Caps Lock Viewer", Ui.Title, P.Text, new Rectangle(x, Height / 2 - Ui.S(25), Width - x, Ui.S(28)));
        DrawText(g, Status, Ui.Caption, P.SubText, new Rectangle(x, Height / 2 + Ui.S(3), Width - x, Ui.S(20)));
    }
}

internal sealed class SectionLabel : UiControl
{
    public SectionLabel(Ui ui, string text) : base(ui) { Text = text; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, P.Bg);
        DrawText(g, Text, Ui.Section, P.Text, new Rectangle(Ui.S(2), 0, Width, Height), TextFormatFlags.Bottom);
    }
}

internal sealed class LinkLabelLite : UiControl
{
    private bool _hover;
    public LinkLabelLite(Ui ui, string text) : base(ui) { Text = text; Cursor = Cursors.Hand; }
    public Size Preferred => new(TextRenderer.MeasureText(Text, Ui.Caption).Width + Ui.S(4), Ui.S(20));
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e, BackColor);
        using var f = new Font(Ui.Caption, _hover ? FontStyle.Underline : FontStyle.Regular);
        DrawText(g, Text, f, P.Accent, ClientRectangle);
    }
}
