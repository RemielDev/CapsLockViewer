using System.Drawing.Imaging;

namespace CapsLockViewer;

/// <summary>--render DIR: draws the window and the alert in both themes to PNGs, for the README and the Store.</summary>
internal static class Shots
{
    public static int Render(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            ApplicationConfiguration.Initialize();
            var settings = new AppSettings { TrayNum = true };
            foreach (bool light in new[] { false, true })
            {
                Theme.ForceLight = light;
                string theme = light ? "light" : "dark";
                using (var form = new SettingsForm(null, settings) { BannerOverride = false })
                {
                    form.ShowInTaskbar = false; form.Show(); form.Location = new Point(-30000, -30000); Application.DoEvents();
                    using var bmp = form.RenderClient();
                    bmp.Save(Path.Combine(dir, $"settings-{theme}.png"), ImageFormat.Png);
                }
                using (var form = new SettingsForm(null, settings) { BannerOverride = true })
                {
                    form.ShowInTaskbar = false; form.Show(); form.Location = new Point(-30000, -30000); Application.DoEvents();
                    using var bmp = form.RenderClient();
                    bmp.Save(Path.Combine(dir, $"settings-banner-{theme}.png"), ImageFormat.Png);
                }
                foreach (bool on in new[] { true, false })
                {
                    using var alert = AlertWindow.Render(LockKey.Caps, on, 2f, Theme.System);
                    alert.Save(Path.Combine(dir, $"alert-{(on ? "on" : "off")}-{theme}.png"), ImageFormat.Png);
                }
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
