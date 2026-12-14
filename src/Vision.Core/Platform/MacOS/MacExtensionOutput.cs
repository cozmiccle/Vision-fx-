using System.Runtime.Versioning;

using Vision.Core.Localization;

namespace Vision.Core.Platform.MacOS;

/// <summary>
/// macOS virtual camera status. The Vision Camera system extension (macos/VisionCamera) reads the app's
/// MJPEG stream itself, so there is nothing to send here; this only reports whether the extension is installed.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MacExtensionOutput : IVideoOutput
{
    private long _checkedAt = long.MinValue;
    private bool _installed;

    public string Id => "macext";

    public string DisplayName => Loc.T("Output.MacExtension.Name");

    public OutputState State => Installed ? OutputState.Ready : OutputState.Unavailable;

    public string Detail => Installed ? "Vision Camera" : Loc.T("Output.MacExtension.Missing");

    private bool Installed
    {
        get
        {
            var now = Environment.TickCount64;
            if (now - _checkedAt > 5000)
            {
                _checkedAt = now;
                _installed = MacCameraProvider.IsVisionCameraInstalled();
            }
            return _installed;
        }
    }

    public void Send(byte[] bgr24)
    {
    }

    public void Dispose()
    {
    }
}
