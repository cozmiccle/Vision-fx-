using System.Runtime.Versioning;
using System.Security;

namespace Vision.Core.Platform.MacOS;

/// <summary>Start at login through a per-user LaunchAgent.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacStartupService : IStartupService
{
    private const string Label = "io.github.vision.app";

    private static string PlistPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", Label + ".plist");

    public bool IsSupported => true;

    public bool IsEnabled => File.Exists(PlistPath);

    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(PlistPath);
            return;
        }

        var executable = SecurityElement.Escape(Environment.ProcessPath ?? "/Applications/Vision.app/Contents/MacOS/Vision");
        Directory.CreateDirectory(Path.GetDirectoryName(PlistPath)!);
        File.WriteAllText(PlistPath, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>Label</key><string>{Label}</string>
                <key>ProgramArguments</key><array><string>{executable}</string></array>
                <key>RunAtLoad</key><true/>
            </dict>
            </plist>

            """);
    }
}
