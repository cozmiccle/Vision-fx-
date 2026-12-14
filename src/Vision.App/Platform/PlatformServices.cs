using OpenCvSharp;

using Vision.Core.Localization;
using Vision.Core.Outputs;
using Vision.Core.Platform;
using Vision.Core.Platform.Linux;
using Vision.Core.Platform.MacOS;
using Vision.Core.Sources;

namespace Vision.App.Platform;

/// <summary>Picks the camera, virtual-camera and startup implementations for the running OS.</summary>
public static class PlatformServices
{
    public static ICameraProvider CreateCameraProvider()
    {
#if WINDOWS
        return new Windows.WinRtCameraProvider();
#else
        if (OperatingSystem.IsLinux()) return new LinuxCameraProvider();
        if (OperatingSystem.IsMacOS()) return new MacCameraProvider();
        return new ProbingCameraProvider(VideoCaptureAPIs.ANY);
#endif
    }

    public static IStartupService CreateStartupService()
    {
        if (OperatingSystem.IsWindows()) return new WindowsStartupService();
        if (OperatingSystem.IsLinux()) return new LinuxStartupService();
        if (OperatingSystem.IsMacOS()) return new MacStartupService();
        return new UnsupportedStartupService();
    }

    /// <summary>The OS-level virtual camera, or an explanation of why there isn't one.</summary>
    public static IVideoOutput CreateVirtualCamera()
    {
#if WINDOWS
        return Windows.SoftcamOutput.TryCreate();
#else
        if (OperatingSystem.IsLinux()) return new V4l2LoopbackOutput();
        if (OperatingSystem.IsMacOS()) return new MacExtensionOutput();
        return new MissingOutput("virtualcam", Loc.T("Output.MacExtension.Name"), Loc.T("Output.MacExtension.Missing"));
#endif
    }

    /// <summary>Name the virtual camera has in Zoom/Teams/Meet.</summary>
    public static string VirtualCameraDeviceName =>
        OperatingSystem.IsWindows() ? "DirectShow Softcam" : "Vision Camera";

    private sealed class UnsupportedStartupService : IStartupService
    {
        public bool IsSupported => false;
        public bool IsEnabled => false;
        public void SetEnabled(bool enabled) { }
    }
}

/// <summary>Placeholder output that only reports why it isn't available.</summary>
public sealed class MissingOutput(string id, string name, string reason) : IVideoOutput
{
    public string Id => id;
    public string DisplayName => name;
    public OutputState State => OutputState.Unavailable;
    public string Detail => reason;
    public void Send(byte[] bgr24) { }
    public void Dispose() { }
}
