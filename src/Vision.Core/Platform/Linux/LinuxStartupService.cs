using System.Runtime.Versioning;

namespace Vision.Core.Platform.Linux;

/// <summary>Start at login through an XDG autostart entry (~/.config/autostart/vision.desktop).</summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxStartupService : IStartupService
{
    private static string EntryPath
    {
        get
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrEmpty(config))
                config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            return Path.Combine(config, "autostart", "vision.desktop");
        }
    }

    // An AppImage runs from a temporary mount; $APPIMAGE points at the real file.
    private static string Executable => Environment.GetEnvironmentVariable("APPIMAGE") ?? Environment.ProcessPath ?? "vision";

    public bool IsSupported => true;

    public bool IsEnabled => File.Exists(EntryPath);

    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(EntryPath);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(EntryPath)!);
        File.WriteAllText(EntryPath, $"""
            [Desktop Entry]
            Type=Application
            Name=Vision
            Comment=Webcam backgrounds and teleport effects
            Exec="{Executable}"
            Terminal=false
            X-GNOME-Autostart-enabled=true

            """);
    }
}
