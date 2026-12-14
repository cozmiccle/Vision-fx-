using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using OpenCvSharp;

using Vision.Core.Localization;
using Vision.Core.Platform;
using Vision.Core.Platform.Linux;
using Vision.Core.Video;

namespace Vision.Core.Outputs;

/// <summary>
/// Linux virtual camera: writes frames to a v4l2loopback device, which Zoom, Chrome, Firefox, OBS, Discord...
/// then list as a normal webcam. Needs the kernel module, e.g.:
/// <code>sudo modprobe v4l2loopback devices=1 video_nr=10 card_label="Vision Camera" exclusive_caps=1</code>
/// </summary>
[SupportedOSPlatform("linux")]
public sealed unsafe class V4l2LoopbackOutput : IVideoOutput
{
    public const string PreferredLabel = "Vision Camera";
    public const string SetupCommand =
        "sudo modprobe v4l2loopback devices=1 video_nr=10 card_label=\"Vision Camera\" exclusive_caps=1";

    private const int YuvSize = OutputFormat.Width * OutputFormat.Height * 3 / 2;

    private readonly Lock _lock = new();
    private readonly Mat _yuv = new();
    private readonly string _error = string.Empty;
    private int _fd = -1;
    private long _readersCheckedAt;
    private int _readers;

    public V4l2LoopbackOutput(string? devicePath = null)
    {
        var device = devicePath ?? FindDevice();
        if (device is null)
        {
            _error = Loc.T("Output.V4l2.Missing");
            return;
        }

        int fd = LinuxNative.Open(device, LinuxNative.O_RDWR);
        if (fd < 0)
        {
            _error = Loc.T("Output.V4l2.OpenFailed", device, Marshal.GetLastPInvokeErrorMessage());
            return;
        }

        var format = new LinuxNative.V4l2Format
        {
            Type = LinuxNative.V4L2_BUF_TYPE_VIDEO_OUTPUT,
            Pix = new LinuxNative.V4l2PixFormat
            {
                Width = OutputFormat.Width,
                Height = OutputFormat.Height,
                PixelFormat = LinuxNative.V4L2_PIX_FMT_YUV420,
                Field = LinuxNative.V4L2_FIELD_NONE,
                BytesPerLine = OutputFormat.Width,
                SizeImage = YuvSize,
                Colorspace = LinuxNative.V4L2_COLORSPACE_SRGB,
            },
        };

        if (LinuxNative.Ioctl(fd, LinuxNative.VIDIOC_S_FMT, &format) < 0)
        {
            _error = Loc.T("Output.V4l2.FormatFailed", device, Marshal.GetLastPInvokeErrorMessage());
            LinuxNative.Close(fd);
            return;
        }

        _fd = fd;
        DevicePath = device;
    }

    public string? DevicePath { get; }

    public string Id => "v4l2";

    public string DisplayName => Loc.T("Output.V4l2.Name");

    public OutputState State
    {
        get
        {
            if (_fd < 0) return OutputState.Unavailable;
            return CountReaders() > 0 ? OutputState.InUse : OutputState.Ready;
        }
    }

    public string Detail => _fd < 0 ? _error : $"{DevicePath} · {PreferredLabel}";

    public void Send(byte[] bgr24)
    {
        lock (_lock)
        {
            if (_fd < 0) return;

            using (var bgr = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, bgr24))
                Cv2.CvtColor(bgr, _yuv, ColorConversionCodes.BGR2YUV_I420);

            // A failed write (nobody reading with exclusive_caps, device removed...) just drops this frame.
            LinuxNative.Write(_fd, (byte*)_yuv.Data, YuvSize);
        }
    }

    /// <summary>Picks the loopback device labelled "Vision Camera", else the first v4l2loopback device.</summary>
    public static string? FindDevice()
    {
        string? firstLoopback = null;
        foreach (var device in LinuxNative.VideoDevices())
        {
            if (LinuxNative.QueryCapabilities(device) is not { } caps) continue;
            if (caps.Driver != LinuxCameraProvider.LoopbackDriver) continue;

            if (caps.Card.Equals(PreferredLabel, StringComparison.OrdinalIgnoreCase))
                return device;
            firstLoopback ??= device;
        }
        return firstLoopback;
    }

    /// <summary>
    /// Number of other processes that have the device open (v4l2loopback has no reader count of its own).
    /// Scans /proc/*/fd at most every two seconds; only processes of the same user are visible, which is
    /// exactly the set of desktop apps that could be reading the camera.
    /// </summary>
    private int CountReaders()
    {
        var now = Environment.TickCount64;
        if (now - _readersCheckedAt < 2000) return _readers;
        _readersCheckedAt = now;

        int self = Environment.ProcessId, count = 0;
        try
        {
            foreach (var proc in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(proc), out var pid) || pid == self) continue;
                try
                {
                    foreach (var fd in Directory.EnumerateFileSystemEntries(Path.Combine(proc, "fd")))
                    {
                        if (new FileInfo(fd).LinkTarget == DevicePath)
                        {
                            count++;
                            break;
                        }
                    }
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
        }

        return _readers = count;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_fd >= 0)
                LinuxNative.Close(_fd);
            _fd = -1;
            _yuv.Dispose();
        }
    }
}
