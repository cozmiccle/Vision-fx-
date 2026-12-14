using Vision.Core.Localization;
using Vision.Core.Platform;
using Vision.Core.Video;

namespace Vision.App.Platform.Windows;

/// <summary>Windows virtual camera "DirectShow Softcam" (third_party/softcam, registered by the installer).</summary>
public sealed class SoftcamOutput : IVideoOutput
{
    private readonly nint _handle;
    private readonly Lock _lock = new();
    private bool _disposed;
    private bool _canQueryConnection = true;

    private SoftcamOutput(nint handle) => _handle = handle;

    public static IVideoOutput TryCreate()
    {
        var name = Loc.T("Output.Softcam.Name");
        try
        {
            var handle = SoftcamNative.scCreateCamera(OutputFormat.Width, OutputFormat.Height, OutputFormat.FrameRate);
            return handle == 0
                ? new MissingOutput("softcam", name, Loc.T("VirtualCam.CreateFailed"))
                : new SoftcamOutput(handle);
        }
        catch (DllNotFoundException)
        {
            return new MissingOutput("softcam", name, Loc.T("VirtualCam.Missing"));
        }
    }

    public string Id => "softcam";

    public string DisplayName => Loc.T("Output.Softcam.Name");

    public string Detail => "DirectShow Softcam";

    public OutputState State => IsConnected ? OutputState.InUse : OutputState.Ready;

    public void Send(byte[] frame)
    {
        lock (_lock)
        {
            if (!_disposed)
                SoftcamNative.scSendFrame(_handle, frame);
        }
    }

    /// <summary>Whether an app (Teams, Zoom, Discord...) is pulling frames from the virtual camera.</summary>
    private bool IsConnected
    {
        get
        {
            lock (_lock)
            {
                if (_disposed || !_canQueryConnection) return false;
                try
                {
                    return SoftcamNative.scIsConnected(_handle);
                }
                catch (EntryPointNotFoundException)
                {
                    _canQueryConnection = false; // older softcam.dll without scIsConnected
                    return false;
                }
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            SoftcamNative.scDeleteCamera(_handle);
        }
    }
}
