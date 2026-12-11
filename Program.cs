using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace CapsLockViewer;

internal static class Program
{
    private const string AppName = "CapsLockViewer";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "--export-preview")
            return IconFactory.ExportPreview(args.Length >= 2 ? args[1] : "preview");
        if (args.Length >= 1 && args[0] == "--export-store-assets")
            return IconFactory.ExportStoreAssets(args.Length >= 2 ? args[1] : "Assets");
        if (args.Length >= 1 && args[0] == "--export-ico")
            return IconFactory.ExportIco(args.Length >= 2 ? args[1] : "app.ico");

        if (args.Length >= 1 && args[0] == "--render")
            return Shots.Render(args.Length >= 2 ? args[1] : "shots");

        int soak = 0;
        int si = Array.IndexOf(args, "--soak");
        if (si >= 0 && si + 1 < args.Length) int.TryParse(args[si + 1], out soak);
        bool atSignIn = soak > 0 || LaunchedAtSignIn(args);

        // Same mutex name as version 1, so the two never run side by side.
        using var mutex = new Mutex(true, $"Local\\{AppName}.SingleInstance.v1", out bool first);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, $"Local\\{AppName}.ShowWindow.v2");
        if (!first)
        {
            // Opening the app again shows the window of the copy already running, instead of doing nothing.
            if (!atSignIn)
            {
                Native.AllowSetForegroundWindow(-1);
                showSignal.Set();
            }
            return 0;
        }

        ApplicationConfiguration.Initialize();
        var app = new TrayApp(openWindow: !atSignIn, showSignal);
        if (soak > 0) app.RunSoak(soak);
        Application.Run(app);
        GC.KeepAlive(mutex);
        return 0;
    }

    /// <summary>True when Windows started us at sign-in, where we stay quietly in the tray.</summary>
    private static bool LaunchedAtSignIn(string[] args)
    {
        if (args.Contains("--startup", StringComparer.OrdinalIgnoreCase)) return true;
        if (!IsPackaged) return false;
        try { return AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask; }
        catch { return false; }
    }

    public static readonly bool IsPackaged = DetectPackaged();
    private static bool DetectPackaged()
    {
        try { _ = Package.Current.Id; return true; }
        catch { return false; }
    }
}
