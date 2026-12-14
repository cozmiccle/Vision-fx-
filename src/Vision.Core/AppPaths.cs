namespace Vision.Core;

public static class AppPaths
{
    private static string Assets { get; } = FindAssets();

    public static string MattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32.onnx");

    public static string BuiltInBackgrounds => Path.Combine(Assets, "Backgrounds");

    /// <summary>
    /// Per-user data: %AppData%\Vision on Windows, ~/Library/Application Support/Vision on macOS,
    /// $XDG_CONFIG_HOME/Vision (usually ~/.config/Vision) on Linux.
    /// </summary>
    public static string UserData { get; } = FindUserData();

    public static string UserBackgrounds => Path.Combine(UserData, "Backgrounds");

    public static string SettingsFile => Path.Combine(UserData, "settings.json");

    private static string FindAssets()
    {
        var baseDir = AppContext.BaseDirectory;

        // Inside a macOS .app bundle the executable lives in Contents/MacOS, data files in Contents/Resources
        // (code signing rejects non-code files next to the executable).
        var bundled = Path.GetFullPath(Path.Combine(baseDir, "..", "Resources", "Assets"));
        if (OperatingSystem.IsMacOS() && Directory.Exists(bundled))
            return bundled;

        return Path.Combine(baseDir, "Assets");
    }

    private static string FindUserData()
    {
        if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "Library", "Application Support", "Vision");
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vision");
    }
}
