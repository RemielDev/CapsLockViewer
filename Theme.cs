using Microsoft.Win32;

namespace CapsLockViewer;

internal sealed record Palette(
    bool Light, Color Bg, Color Card, Color CardHover, Color CardPressed, Color Stroke,
    Color Text, Color SubText, Color Accent, Color OnAccent, Color ControlStroke, Color Warn)
{
    public static readonly Palette Dark = new(false,
        Bg: Color.FromArgb(32, 32, 32),
        Card: Color.FromArgb(43, 43, 43),
        CardHover: Color.FromArgb(50, 50, 50),
        CardPressed: Color.FromArgb(39, 39, 39),
        Stroke: Color.FromArgb(28, 28, 28),
        Text: Color.FromArgb(255, 255, 255),
        SubText: Color.FromArgb(178, 178, 178),
        Accent: Color.FromArgb(0, 168, 255),
        OnAccent: Color.FromArgb(0, 0, 0),
        ControlStroke: Color.FromArgb(160, 160, 160),
        Warn: Color.FromArgb(252, 185, 0));

    public static readonly Palette LightTheme = new(true,
        Bg: Color.FromArgb(243, 243, 243),
        Card: Color.FromArgb(251, 251, 251),
        CardHover: Color.FromArgb(246, 246, 246),
        CardPressed: Color.FromArgb(240, 240, 240),
        Stroke: Color.FromArgb(229, 229, 229),
        Text: Color.FromArgb(27, 27, 27),
        SubText: Color.FromArgb(96, 96, 96),
        Accent: Color.FromArgb(0, 120, 200),
        OnAccent: Color.FromArgb(255, 255, 255),
        ControlStroke: Color.FromArgb(120, 120, 120),
        Warn: Color.FromArgb(157, 93, 0));
}

internal static class Theme
{
    /// <summary>The cyan of the tray icon. Same in both themes so the icon reads as one brand.</summary>
    public static readonly Color Brand = Color.FromArgb(0, 168, 255);

    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Set only by --render, to draw both themes without touching the user's settings.</summary>
    public static bool? ForceLight;

    public static bool AppsLight => ForceLight ?? ReadDword("AppsUseLightTheme", 1) == 1;
    public static bool TaskbarLight => ForceLight ?? ReadDword("SystemUsesLightTheme", 0) == 1;

    public static Palette App => AppsLight ? Palette.LightTheme : Palette.Dark;
    public static Palette System => TaskbarLight ? Palette.LightTheme : Palette.Dark;

    private static int ReadDword(string name, int fallback)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(Personalize);
            return k?.GetValue(name) is int v ? v : fallback;
        }
        catch { return fallback; }
    }

    private static string? _family;
    private static string Family => _family ??= Pick("Segoe UI Variable Text", "Segoe UI");
    private static string? _semibold;
    private static string Semibold => _semibold ??= Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
    private static string? _display;
    private static string DisplaySemibold => _display ??= Pick("Segoe UI Variable Display Semibold", "Segoe UI Semibold");

    private static string Pick(params string[] names)
    {
        using var fonts = new System.Drawing.Text.InstalledFontCollection();
        var have = fonts.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return names.FirstOrDefault(have.Contains) ?? "Segoe UI";
    }

    public static Font Font(float px, bool semibold = false, bool display = false) =>
        new(display ? DisplaySemibold : semibold ? Semibold : Family, px, FontStyle.Regular, GraphicsUnit.Pixel);

    /// <summary>
    /// Windows 11 parks new tray icons in the overflow menu. True when our icon is known and not pinned to the taskbar.
    /// Null when Windows keeps no record we can read (Windows 10, or the icon has not been registered yet).
    /// </summary>
    public static bool? TrayIconHidden()
    {
        if (Environment.OSVersion.Version.Build < 22000) return null;
        string? me = Environment.ProcessPath;
        if (me == null) return null;
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
            if (root == null) return null;
            foreach (var name in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(name);
                if (k?.GetValue("ExecutablePath") is not string path) continue;
                if (!string.Equals(ExpandKnownFolder(path), me, StringComparison.OrdinalIgnoreCase)) continue;
                return !(k.GetValue("IsPromoted") is int p && p == 1);
            }
            return null;
        }
        catch { return null; }
    }

    /// <summary>Windows stores tray paths with a known-folder GUID in place of the folder, e.g. {6D809377-...}\WindowsApps\...</summary>
    private static string ExpandKnownFolder(string path)
    {
        if (!path.StartsWith('{')) return path;
        int end = path.IndexOf('}');
        if (end < 0) return path;
        var folder = path[1..end].ToUpperInvariant() switch
        {
            "6D809377-6AF0-444B-8957-A3773F02200E" => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E" => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "F38BF404-1D43-42F2-9305-67DE0B28FC23" => Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "1AC14E77-02E7-4E5D-B744-2EB1AE5198B7" => Environment.GetFolderPath(Environment.SpecialFolder.System),
            _ => null,
        };
        return folder == null ? path : folder + path[(end + 1)..];
    }
}

/// <summary>A short soft tick: higher when a lock turns on, lower when it turns off.</summary>
internal static class Sounds
{
    // One player per tone, made on first use and reused, so playing never allocates.
    private static System.Media.SoundPlayer? _on, _off;

    public static void Play(bool on)
    {
        try
        {
            var player = on
                ? (_on ??= Load(Tone(1320, 0.07)))
                : (_off ??= Load(Tone(880, 0.07)));
            player.Play();
        }
        catch { }
    }

    private static System.Media.SoundPlayer Load(byte[] wav)
    {
        var p = new System.Media.SoundPlayer(new MemoryStream(wav));
        p.Load();
        return p;
    }

    private static byte[] Tone(double freq, double seconds)
    {
        const int rate = 44100;
        int n = (int)(rate * seconds);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + n * 2); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(n * 2);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / rate;
            double attack = Math.Min(1, i / (rate * 0.004));
            double env = attack * Math.Exp(-t * 55);
            w.Write((short)(Math.Sin(2 * Math.PI * freq * t) * env * 0.22 * short.MaxValue));
        }
        return ms.ToArray();
    }
}
