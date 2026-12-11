using System.Diagnostics;

namespace CapsLockViewer;

/// <summary>The app's window: live key status, tray and alert options, and startup.</summary>
internal sealed class SettingsForm : Form
{
    private const string IssuesUrl = "https://github.com/RemielDev/CapsLockViewer/issues";

    private readonly TrayApp? _app;
    private readonly AppSettings _s;
    private readonly Ui _ui;

    private readonly Panel _content;
    private readonly Panel _footer;
    private readonly Header _header;
    private readonly Banner _banner;
    private readonly StatusTile[] _tiles;
    private readonly List<Control> _flow = new();

    private readonly ToggleSwitch _trayCaps, _trayNum, _trayScroll, _hideOff, _alert, _alertOthers, _sound, _startup;
    private readonly Segmented _position;
    private readonly SettingRow _startupRow;
    private readonly FlatButton _done, _quit;
    private readonly LinkLabelLite _report;
    private readonly System.Windows.Forms.Timer _bannerCheck = new() { Interval = 1500 };
    private bool _bannerVisible;
    /// <summary>Set by --render to draw the window with or without the banner, whatever the tray state.</summary>
    public bool? BannerOverride { get; set; }

    /// <summary>Set by --soak: show off screen without taking focus.</summary>
    public bool Quiet { get; set; }
    protected override bool ShowWithoutActivation => Quiet;
    private StartupState _startupState = StartupState.Off;

    public SettingsForm(TrayApp? app, AppSettings settings)
    {
        _app = app;
        _s = settings;
        AutoScaleMode = AutoScaleMode.None;
        _ui = new Ui(DeviceDpi / 96f);

        Text = "Caps Lock Viewer";
        Icon = IconFactory.App();
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        KeyPreview = true;
        ShowInTaskbar = true;

        _content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        _footer = new FooterPanel(_ui) { Dock = DockStyle.Bottom };
        Controls.Add(_content);
        Controls.Add(_footer);

        _header = new Header(_ui);
        _banner = new Banner(_ui, "Windows is hiding the tray icon",
            "Windows 11 tucks new tray icons into the ^ overflow menu. Open taskbar settings, expand \"Other system tray icons\" and turn on Caps Lock Viewer so the icon sits next to the clock.",
            "Open taskbar settings");
        _banner.Action.Click += (_, _) => Open("ms-settings:taskbar");

        _tiles = LockKeys.All.Select(k => new StatusTile(_ui, k)).ToArray();

        _trayCaps = Toggle(_s.TrayCaps, v => { _s.TrayCaps = v; Changed(); });
        _trayNum = Toggle(_s.TrayNum, v => { _s.TrayNum = v; Changed(); });
        _trayScroll = Toggle(_s.TrayScroll, v => { _s.TrayScroll = v; Changed(); });
        _hideOff = Toggle(_s.HideWhenOff, v => { _s.HideWhenOff = v; Changed(); });
        _alert = Toggle(_s.AlertEnabled, v => { _s.AlertEnabled = v; Changed(); if (v) _app?.PreviewAlert(); });
        _alertOthers = Toggle(_s.AlertOtherKeys, v => { _s.AlertOtherKeys = v; Changed(); });
        _sound = Toggle(_s.Sound, v => { _s.Sound = v; Changed(); if (v) Sounds.Play(true); });
        _startup = Toggle(false, async v => await SetStartup(v));
        _position = new Segmented(_ui, "Bottom", "Center", "Top") { Selected = (int)_s.AlertPosition };
        _position.SelectedChanged += (_, _) => { _s.AlertPosition = (AlertPosition)_position.Selected; Changed(); _app?.PreviewAlert(); };

        _startupRow = new SettingRow(_ui, "Start with Windows", "Opens quietly in the tray when you sign in", _startup);
        _startupRow.Click += (_, _) => { if (_startupState is StartupState.BlockedByUser) Open("ms-settings:startupapps"); };

        _flow.Add(_header);
        _flow.Add(_banner);
        _flow.Add(new SectionLabel(_ui, "Right now"));
        _flow.AddRange(_tiles);
        _flow.Add(new SectionLabel(_ui, "Tray icons"));
        _flow.Add(new SettingRow(_ui, "Caps Lock", "Cyan A when on, outline when off", _trayCaps));
        _flow.Add(new SettingRow(_ui, "Num Lock", "Shows a 1", _trayNum));
        _flow.Add(new SettingRow(_ui, "Scroll Lock", "Shows an S", _trayScroll));
        _flow.Add(new SettingRow(_ui, "Only show while on", "Hide an icon while its key is off", _hideOff));
        _flow.Add(new SectionLabel(_ui, "On-screen alert"));
        _flow.Add(new SettingRow(_ui, "Show an alert when Caps Lock changes", "A short popup on the screen you're using", _alert));
        _flow.Add(new SettingRow(_ui, "Also for Num Lock and Scroll Lock", "", _alertOthers));
        _flow.Add(new SettingRow(_ui, "Position", "Changing it shows a preview", _position));
        _flow.Add(new SettingRow(_ui, "Play a sound", "A soft tick on each change", _sound));
        _flow.Add(new SectionLabel(_ui, "General"));
        _flow.Add(_startupRow);
        foreach (var c in _flow) _content.Controls.Add(c);

        _done = new FlatButton(_ui, "Done", primary: true);
        _done.Click += (_, _) => Close();
        _quit = new FlatButton(_ui, "Quit app");
        _quit.Click += (_, _) => _app?.Quit();
        _report = new LinkLabelLite(_ui, "Report a problem");
        _report.Click += (_, _) => Open(IssuesUrl);
        _footer.Controls.AddRange(new Control[] { _done, _quit, _report });
        _footer.Layout += (_, _) => LayoutFooter();

        _content.Resize += (_, _) => LayoutContent();
        _bannerCheck.Tick += (_, _) => RefreshBanner();

        ApplyTheme();
        RefreshStates();
        RefreshBanner(force: true);
        SizeToScreen();
    }

    private ToggleSwitch Toggle(bool value, Action<bool> onChange)
    {
        var t = new ToggleSwitch(_ui);
        t.SetSilently(value);
        t.CheckedChanged += (_, _) => onChange(t.Checked);
        return t;
    }

    private void Changed()
    {
        _s.Save();
        _app?.ApplySettings();
        RefreshBanner();
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (Quiet) Location = new Point(-30000, -30000);
        _bannerCheck.Start();
        _startupState = await Startup.GetAsync();
        ShowStartup();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.UseDarkFrame(Handle, !_ui.P.Light, _ui.P.Bg);
    }

    protected override void OnActivated(EventArgs e) { base.OnActivated(e); RefreshBanner(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    private async Task SetStartup(bool on)
    {
        _startupState = await Startup.SetAsync(on);
        ShowStartup();
    }

    private void ShowStartup()
    {
        _startup.SetSilently(_startupState == StartupState.On);
        _startupRow.Description = _startupState switch
        {
            StartupState.BlockedByUser => "Turned off in Startup apps. Click here to turn it back on there.",
            StartupState.BlockedByPolicy => "Your organization manages this setting.",
            _ => "Opens quietly in the tray when you sign in",
        };
        _startupRow.Invalidate();
    }

    public void SyncStartupFromMenu(StartupState state) { _startupState = state; ShowStartup(); }

    public void SyncFromSettings()
    {
        _alert.SetSilently(_s.AlertEnabled);
    }

    public void RefreshStates()
    {
        bool caps = false;
        foreach (var t in _tiles)
        {
            t.On = _app?.State(t.Key) ?? LockKeys.IsOn(t.Key);
            if (t.Key == LockKey.Caps) caps = t.On;
        }
        _header.Status = caps ? "Running in your tray. Caps Lock is on." : "Running in your tray. Caps Lock is off.";
        _header.Invalidate();
    }

    private void RefreshBanner(bool force = false)
    {
        bool show = BannerOverride ?? ((_s.TrayCaps || _s.TrayNum || _s.TrayScroll) && Theme.TrayIconHidden() == true);
        if (show == _bannerVisible && !force) return;
        _bannerVisible = show;
        LayoutContent();
    }

    public void ApplyTheme()
    {
        _ui.Rebuild(DeviceDpi / 96f);
        BackColor = _ui.P.Bg;
        _content.BackColor = _ui.P.Bg;
        _footer.BackColor = _ui.P.Bg;
        _report.BackColor = _ui.P.Bg;
        if (IsHandleCreated) Native.UseDarkFrame(Handle, !_ui.P.Light, _ui.P.Bg);
        if (_content.IsHandleCreated) Native.SetWindowTheme(_content.Handle, _ui.P.Light ? "Explorer" : "DarkMode_Explorer", null);
        else _content.HandleCreated += (_, _) => Native.SetWindowTheme(_content.Handle, _ui.P.Light ? "Explorer" : "DarkMode_Explorer", null);
        LayoutContent();
        LayoutFooter();
        InvalidateAll(this);
    }

    private static void InvalidateAll(Control c)
    {
        c.Invalidate();
        foreach (Control child in c.Controls) InvalidateAll(child);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyTheme();
    }

    private int ContentHeight(int width)
    {
        int h = 0;
        LayoutRows(width, ref h, measureOnly: true);
        return h;
    }

    private void LayoutContent()
    {
        if (_content.ClientSize.Width <= 0) return;
        _content.SuspendLayout();
        int y = 0;
        LayoutRows(_content.ClientSize.Width, ref y, measureOnly: false);
        _content.ResumeLayout();
    }

    /// <summary>Stacks the cards top to bottom. Tiles share one row.</summary>
    private void LayoutRows(int width, ref int y, bool measureOnly)
    {
        int pad = _ui.S(24);
        int w = width - pad * 2;
        int top = measureOnly ? 0 : _content.AutoScrollPosition.Y;
        y = _ui.S(20);
        int tileIndex = 0;
        int tileGap = _ui.S(8);
        int tileW = (w - tileGap * 2) / 3;
        int tileH = _ui.S(68);

        foreach (var c in _flow)
        {
            int h;
            switch (c)
            {
                case Header:
                    h = _ui.S(56);
                    if (!measureOnly) c.Bounds = new Rectangle(pad, top + y, w, h);
                    y += h + _ui.S(8);
                    break;
                case Banner b:
                    if (!measureOnly) b.Visible = _bannerVisible;
                    if (!_bannerVisible) break;
                    y += _ui.S(8);
                    h = b.MeasureHeight(w);
                    if (!measureOnly) { b.Bounds = new Rectangle(pad, top + y, w, h); b.PerformLayout(); }
                    y += h;
                    break;
                case SectionLabel:
                    h = _ui.S(32);
                    y += _ui.S(14);
                    if (!measureOnly) c.Bounds = new Rectangle(pad, top + y, w, h);
                    y += h + _ui.S(8);
                    break;
                case StatusTile:
                    if (!measureOnly)
                    {
                        int x = pad + tileIndex * (tileW + tileGap);
                        int tw = tileIndex == 2 ? w - 2 * (tileW + tileGap) : tileW;
                        c.Bounds = new Rectangle(x, top + y, tw, tileH);
                    }
                    if (++tileIndex == 3) y += tileH;
                    break;
                case SettingRow r:
                    h = r.PreferredHeight;
                    if (!measureOnly) { r.Bounds = new Rectangle(pad, top + y, w, h); r.PerformLayout(); }
                    y += h + _ui.S(4);
                    break;
            }
        }
        y += _ui.S(16);
        if (!measureOnly) _content.AutoScrollMinSize = new Size(0, y);
    }

    private void LayoutFooter()
    {
        int pad = _ui.S(24);
        _footer.Height = _ui.S(68);
        var d = _done.Preferred; d.Width = Math.Max(d.Width, _ui.S(96));
        var q = _quit.Preferred; q.Width = Math.Max(q.Width, _ui.S(96));
        int y = (_footer.Height - d.Height) / 2;
        _done.Bounds = new Rectangle(_footer.Width - pad - d.Width, y, d.Width, d.Height);
        _quit.Bounds = new Rectangle(_done.Left - _ui.S(8) - q.Width, y, q.Width, q.Height);
        var r = _report.Preferred;
        _report.Bounds = new Rectangle(pad, (_footer.Height - r.Height) / 2, r.Width, r.Height);
        _done.BackColor = _quit.BackColor = _report.BackColor = _ui.P.Bg;
    }

    private void SizeToScreen()
    {
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        int clientW = _ui.S(580);
        // Size the window to its content, as long as it fits the screen.
        int clientH = Math.Min(ContentHeight(clientW) + _ui.S(68), work.Height - _ui.S(80));
        ClientSize = new Size(clientW, clientH);
        MinimumSize = new Size(Width, Math.Min(Height, _ui.S(420)));
        MaximumSize = new Size(Width, int.MaxValue);
        Location = new Point(work.Left + (work.Width - Width) / 2, work.Top + (work.Height - Height) / 2);
    }

    /// <summary>Draws the whole window, unscrolled, to a bitmap. Used by --render for docs and Store screenshots.</summary>
    public Bitmap RenderClient()
    {
        RefreshBanner(force: true);
        int contentH = ContentHeight(ClientSize.Width);
        ClientSize = new Size(ClientSize.Width, contentH + _footer.Height);
        MaximumSize = Size.Empty;
        PerformLayout();
        LayoutContent();
        LayoutFooter();
        var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
        _content.DrawToBitmap(bmp, new Rectangle(0, 0, _content.Width, _content.Height));
        using (var footer = new Bitmap(_footer.Width, _footer.Height))
        {
            _footer.DrawToBitmap(footer, new Rectangle(0, 0, _footer.Width, _footer.Height));
            using var g = Graphics.FromImage(bmp);
            g.DrawImage(footer, 0, _content.Height);
        }
        return bmp;
    }

    private static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _bannerCheck.Dispose(); _ui.Dispose(); Icon?.Dispose(); }
        base.Dispose(disposing);
    }

    private sealed class FooterPanel : Panel
    {
        private readonly Ui _ui;
        public FooterPanel(Ui ui) { _ui = ui; DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_ui.P.Bg);
            using var pen = new Pen(_ui.P.Light ? Color.FromArgb(229, 229, 229) : Color.FromArgb(48, 48, 48));
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }
}
