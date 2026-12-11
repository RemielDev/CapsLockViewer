using Microsoft.Win32;

namespace CapsLockViewer;

/// <summary>
/// Runs the app: polls the three lock keys, keeps one tray icon per enabled key,
/// fires the on-screen alert and sound, and owns the settings window.
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _s;
    private readonly Control _invoker;
    private readonly bool[] _state = new bool[3];
    private readonly NotifyIcon?[] _icons = new NotifyIcon?[3];
    private readonly Dictionary<(LockKey, bool), Icon> _iconCache = new();
    private readonly System.Windows.Forms.Timer _poll;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _alertsItem, _startupItem;
    private readonly RegisteredWaitHandle? _showWait;
    private bool _lightTaskbar;
    private AlertWindow? _alert;
    private SettingsForm? _form;
    private int _ticks;

    public TrayApp(bool openWindow, EventWaitHandle showSignal)
    {
        _s = AppSettings.Load();
        _invoker = new Control();
        _invoker.CreateControl();
        _lightTaskbar = Theme.TaskbarLight;
        foreach (var k in LockKeys.All) _state[(int)k] = LockKeys.IsOn(k);

        _menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        var open = new ToolStripMenuItem("Open Caps Lock Viewer", null, (_, _) => ShowSettings());
        open.Font = new Font(open.Font!, FontStyle.Bold);
        _alertsItem = new ToolStripMenuItem("On-screen alerts", null, (_, _) =>
        {
            _s.AlertEnabled = !_s.AlertEnabled;
            _s.Save();
            _form?.SyncFromSettings();
        });
        _startupItem = new ToolStripMenuItem("Start with Windows", null, async (_, _) =>
        {
            var state = await Startup.SetAsync(!_startupItem.Checked);
            _startupItem.Checked = state == StartupState.On;
            _form?.SyncStartupFromMenu(state);
        });
        _menu.Items.AddRange(new ToolStripItem[]
        {
            open, new ToolStripSeparator(), _alertsItem, _startupItem, new ToolStripSeparator(),
            new ToolStripMenuItem("Quit", null, (_, _) => Quit()),
        });
        _menu.Opening += async (_, _) =>
        {
            _alertsItem.Checked = _s.AlertEnabled;
            _startupItem.Checked = await Startup.GetAsync() == StartupState.On;
        };
        _menu.Opened += (_, _) =>
        {
            int round = 3; // small rounded corners on Windows 11
            Native.DwmSetWindowAttribute(_menu.Handle, 33, ref round, 4);
        };
        StyleMenu();

        SyncTrayIcons();

        _poll = new System.Windows.Forms.Timer { Interval = 100 };
        _poll.Tick += (_, _) => Poll();
        _poll.Start();

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _showWait = ThreadPool.RegisterWaitForSingleObject(showSignal,
            (_, _) => { try { _invoker.BeginInvoke(ShowSettings); } catch { } }, null, -1, false);

        _ = Startup.EnsureDefaultAsync(_s);

        // Version 2 adds the window, the alert and more keys. Show it once so existing users find them.
        bool firstOfThisVersion = _s.SeenVersion < 2;
        if (firstOfThisVersion) { _s.SeenVersion = 2; _s.Save(); }
        if (openWindow || firstOfThisVersion) _invoker.BeginInvoke(ShowSettings);

        var trim = new System.Windows.Forms.Timer { Interval = 2500 };
        trim.Tick += (s, _) => { Native.TrimWorkingSet(); ((System.Windows.Forms.Timer)s!).Dispose(); };
        trim.Start();
    }

    public bool State(LockKey k) => _state[(int)k];

    private void Poll()
    {
        foreach (var k in LockKeys.All)
        {
            bool on = LockKeys.IsOn(k);
            if (on == _state[(int)k]) continue;
            _state[(int)k] = on;
            UpdateIcon(k);
            if (_s.Alerts(k)) Alert(k, on);
            if (_s.Sound && (k == LockKey.Caps || _s.AlertOtherKeys)) Sounds.Play(on);
            _form?.RefreshStates();
        }
        // Trim memory about once a minute while nothing else is open.
        if (++_ticks >= 600) { _ticks = 0; if (_form == null) Native.TrimWorkingSet(); }
    }

    private void Alert(LockKey k, bool on)
    {
        _alert ??= new AlertWindow();
        _alert.Flash(k, on, _s.AlertPosition);
    }

    public void PreviewAlert() => Alert(LockKey.Caps, _state[(int)LockKey.Caps]);

    public void ApplySettings() => SyncTrayIcons();

    private Icon IconFor(LockKey k, bool on)
    {
        if (!_iconCache.TryGetValue((k, on), out var icon))
            _iconCache[(k, on)] = icon = IconFactory.Tray(k, on, _lightTaskbar);
        return icon;
    }

    private void SyncTrayIcons()
    {
        // Create icons right to left so Caps Lock ends up nearest the clock.
        foreach (var k in LockKeys.All.Reverse())
        {
            int i = (int)k;
            if (_s.Tray(k))
            {
                if (_icons[i] == null)
                {
                    var n = new NotifyIcon { ContextMenuStrip = _menu };
                    n.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };
                    _icons[i] = n;
                }
                UpdateIcon(k);
            }
            else if (_icons[i] != null)
            {
                _icons[i]!.Visible = false;
                _icons[i]!.Dispose();
                _icons[i] = null;
            }
        }
    }

    private void UpdateIcon(LockKey k)
    {
        var n = _icons[(int)k];
        if (n == null) return;
        bool on = _state[(int)k];
        n.Icon = IconFor(k, on);
        n.Text = $"{LockKeys.Name(k)} is {(on ? "on" : "off")}\nClick for settings";
        n.Visible = on || !_s.HideWhenOff;
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Color)) return;
        _invoker.BeginInvoke(() =>
        {
            bool light = Theme.TaskbarLight;
            if (light != _lightTaskbar)
            {
                _lightTaskbar = light;
                foreach (var icon in _iconCache.Values) icon.Dispose();
                _iconCache.Clear();
                foreach (var k in LockKeys.All) UpdateIcon(k);
            }
            StyleMenu();
            _form?.ApplyTheme();
        });
    }

    private void StyleMenu()
    {
        var p = Theme.System;
        _menu.Renderer = new MenuRenderer(p);
        _menu.BackColor = p.Light ? Color.FromArgb(249, 249, 249) : Color.FromArgb(44, 44, 44);
        _menu.ForeColor = p.Text;
    }

    public void ShowSettings()
    {
        if (_form == null || _form.IsDisposed)
        {
            _form = new SettingsForm(this, _s);
            _form.FormClosed += (_, _) =>
            {
                _form = null;
                _invoker.BeginInvoke(() => { GC.Collect(); Native.TrimWorkingSet(); });
            };
            _form.Quiet = Soak.Quiet;
            _form.Show();
        }
        if (Soak.Quiet) return;
        if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
        _form.Activate();
        Native.SetForegroundWindow(_form.Handle);
    }

    /// --soak N: flips the shown Caps Lock state N times through the real paths (tray icon, alert, window)
    /// and opens and closes the window every 25 flips, off screen. Writes memory and handle counts to
    /// %TEMP%\clv-soak.txt before, right after, and once things settle.
    public void RunSoak(int n)
    {
        Soak.Quiet = true;
        string log = Path.Combine(Path.GetTempPath(), "clv-soak.txt");
        File.WriteAllText(log, Soak.Snapshot("start") + Environment.NewLine);
        int i = 0;
        var t = new System.Windows.Forms.Timer { Interval = 30 };
        t.Tick += (_, _) =>
        {
            if (i >= n)
            {
                t.Stop();
                t.Dispose();
                _form?.Close();
                File.AppendAllText(log, Soak.Snapshot("after") + Environment.NewLine);
                var settle = new System.Windows.Forms.Timer { Interval = 8000 };
                settle.Tick += (_, _) =>
                {
                    settle.Dispose();
                    File.AppendAllText(log, Soak.Snapshot("settled") + Environment.NewLine + "done" + Environment.NewLine);
                };
                settle.Start();
                return;
            }
            i++;
            int c = (int)LockKey.Caps;
            _state[c] = !_state[c];
            UpdateIcon(LockKey.Caps);
            Alert(LockKey.Caps, _state[c]);
            _form?.RefreshStates();
            if (i % 25 == 0) { if (_form == null) ShowSettings(); else _form.Close(); }
        };
        t.Start();
    }

    public void Quit()
    {
        _form?.Close();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _showWait?.Unregister(null);
            _poll.Stop();
            _poll.Dispose();
            foreach (var n in _icons) { if (n == null) continue; n.Visible = false; n.Dispose(); }
            foreach (var icon in _iconCache.Values) icon.Dispose();
            _alert?.Dispose();
            _menu.Dispose();
            _invoker.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>Context menu colours that follow the Windows theme.</summary>
    private sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly Palette _p;
        public MenuRenderer(Palette p) : base(new Colors(p)) { _p = p; RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = _p.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            float s = r.Height / 16f;
            using var pen = new Pen(_p.Light ? _p.Text : Color.White, 1.6f * s)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round,
                EndCap = System.Drawing.Drawing2D.LineCap.Round,
                LineJoin = System.Drawing.Drawing2D.LineJoin.Round,
            };
            g.DrawLines(pen, new[]
            {
                new PointF(r.X + 3.5f * s, r.Y + 8.5f * s),
                new PointF(r.X + 6.5f * s, r.Y + 11.5f * s),
                new PointF(r.X + 12.5f * s, r.Y + 4.5f * s),
            });
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(_p.Light ? Color.FromArgb(229, 229, 229) : Color.FromArgb(64, 64, 64));
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }

        private sealed class Colors : ProfessionalColorTable
        {
            private readonly Color _bg, _hover, _border;
            public Colors(Palette p)
            {
                _bg = p.Light ? Color.FromArgb(249, 249, 249) : Color.FromArgb(44, 44, 44);
                _hover = p.Light ? Color.FromArgb(234, 234, 234) : Color.FromArgb(61, 61, 61);
                _border = p.Light ? Color.FromArgb(214, 214, 214) : Color.FromArgb(70, 70, 70);
                UseSystemColors = false;
            }
            public override Color ToolStripDropDownBackground => _bg;
            public override Color ImageMarginGradientBegin => _bg;
            public override Color ImageMarginGradientMiddle => _bg;
            public override Color ImageMarginGradientEnd => _bg;
            public override Color MenuBorder => _border;
            public override Color MenuItemBorder => _hover;
            public override Color MenuItemSelected => _hover;
            public override Color MenuItemSelectedGradientBegin => _hover;
            public override Color MenuItemSelectedGradientEnd => _hover;
            public override Color MenuItemPressedGradientBegin => _hover;
            public override Color MenuItemPressedGradientEnd => _hover;
            public override Color CheckBackground => _bg;
            public override Color CheckSelectedBackground => _hover;
            public override Color CheckPressedBackground => _hover;
            public override Color SeparatorDark => _border;
            public override Color SeparatorLight => _border;
        }
    }
}

internal static class Soak
{
    public static bool Quiet;

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int flags);

    public static string Snapshot(string label)
    {
        var p = System.Diagnostics.Process.GetCurrentProcess();
        p.Refresh();
        return $"{label}: private={p.PrivateMemorySize64 / 1048576.0:F1}MB ws={p.WorkingSet64 / 1048576.0:F1}MB " +
               $"handles={p.HandleCount} gdi={GetGuiResources(p.Handle, 0)} user={GetGuiResources(p.Handle, 1)} " +
               $"managed={GC.GetTotalMemory(false) / 1048576.0:F1}MB";
    }
}
