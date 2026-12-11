using System.Text.Json;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Storage;

namespace CapsLockViewer;

internal enum AlertPosition { Bottom = 0, Center = 1, Top = 2 }

internal sealed class AppSettings
{
    public bool TrayCaps { get; set; } = true;
    public bool TrayNum { get; set; }
    public bool TrayScroll { get; set; }
    public bool HideWhenOff { get; set; }

    public bool AlertEnabled { get; set; } = true;
    public bool AlertOtherKeys { get; set; }
    public AlertPosition AlertPosition { get; set; } = AlertPosition.Bottom;
    public bool Sound { get; set; }

    public bool StartupDefaulted { get; set; }
    public int SeenVersion { get; set; }

    public bool Tray(LockKey k) => k switch { LockKey.Caps => TrayCaps, LockKey.Num => TrayNum, _ => TrayScroll };
    public void SetTray(LockKey k, bool v)
    {
        if (k == LockKey.Caps) TrayCaps = v; else if (k == LockKey.Num) TrayNum = v; else TrayScroll = v;
    }
    public bool Alerts(LockKey k) => AlertEnabled && (k == LockKey.Caps || AlertOtherKeys);

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CapsLockViewer", "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json) ?? new AppSettings();
        }
        catch { }
        var s = new AppSettings();
        MigrateFromV1(s);
        s.Save();
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch { }
    }

    /// <summary>Version 1 kept two flags in package settings or the registry. Carry them over once.</summary>
    private static void MigrateFromV1(AppSettings s)
    {
        try
        {
            if (Program.IsPackaged)
            {
                var v = ApplicationData.Current.LocalSettings.Values;
                s.HideWhenOff = v["HideWhenOff"] as string == "1";
                s.StartupDefaulted = v["FirstRunCompleted"] as string == "1";
            }
            else
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\CapsLockViewer");
                s.HideWhenOff = k?.GetValue("HideWhenOff") as string == "1";
                s.StartupDefaulted = k?.GetValue("FirstRunCompleted") as string == "1";
            }
        }
        catch { }
    }
}

internal enum StartupState { On, Off, BlockedByUser, BlockedByPolicy }

internal static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "CapsLockViewer";
    private const string TaskId = "CapsLockViewer";

    public static async Task<StartupState> GetAsync()
    {
        if (Program.IsPackaged)
        {
            try
            {
                var t = await StartupTask.GetAsync(TaskId);
                return t.State switch
                {
                    StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy => StartupState.On,
                    StartupTaskState.DisabledByUser => StartupState.BlockedByUser,
                    StartupTaskState.DisabledByPolicy => StartupState.BlockedByPolicy,
                    _ => StartupState.Off,
                };
            }
            catch { return StartupState.Off; }
        }
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(ValueName) is string s && !string.IsNullOrWhiteSpace(s) ? StartupState.On : StartupState.Off;
    }

    public static async Task<StartupState> SetAsync(bool enabled)
    {
        if (Program.IsPackaged)
        {
            try
            {
                var t = await StartupTask.GetAsync(TaskId);
                if (enabled) await t.RequestEnableAsync(); else t.Disable();
            }
            catch { }
            return await GetAsync();
        }
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey, true)!;
            string exe = Environment.ProcessPath ?? Application.ExecutablePath;
            if (enabled) k.SetValue(ValueName, $"\"{exe}\" --startup", RegistryValueKind.String);
            else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName, false);
        }
        catch { }
        return await GetAsync();
    }

    /// <summary>Start with Windows is on by default the first time the app runs. After that it is the user's call.</summary>
    public static async Task EnsureDefaultAsync(AppSettings s)
    {
        if (s.StartupDefaulted)
        {
            // Version 1 registered the exe without --startup, which would now open the window at every sign-in.
            if (!Program.IsPackaged && await GetAsync() == StartupState.On) await SetAsync(true);
            return;
        }
        await SetAsync(true);
        s.StartupDefaulted = true;
        s.Save();
    }
}
