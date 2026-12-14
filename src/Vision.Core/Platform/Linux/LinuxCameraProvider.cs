using System.Runtime.Versioning;

using OpenCvSharp;

using Vision.Core.Sources;

namespace Vision.Core.Platform.Linux;

/// <summary>Lists V4L2 capture devices (built-in and USB webcams), skipping metadata nodes and v4l2loopback devices.</summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxCameraProvider : ICameraProvider
{
    public const string LoopbackDriver = "v4l2 loopback";

    public Task<IReadOnlyList<CameraInfo>> FindAllAsync() => Task.Run<IReadOnlyList<CameraInfo>>(() =>
    {
        var cameras = new List<CameraInfo>();
        foreach (var device in LinuxNative.VideoDevices())
        {
            if (LinuxNative.QueryCapabilities(device) is not { } caps) continue;
            if ((caps.DeviceCaps & LinuxNative.V4L2_CAP_VIDEO_CAPTURE) == 0) continue;

            // Never offer our own (or anyone's) virtual camera as an input — that would feed the output back in.
            if (caps.Driver == LoopbackDriver) continue;

            cameras.Add(new CameraInfo(device, $"{caps.Card} ({Path.GetFileName(device)})"));
        }
        return cameras;
    });

    public ICameraSource Create() => new OpenCvCamera(VideoCaptureAPIs.V4L2);
}
