using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Vision.Core.Platform.Linux;

/// <summary>Minimal libc + V4L2 bindings (Video4Linux2, linux/videodev2.h).</summary>
[SupportedOSPlatform("linux")]
public static unsafe partial class LinuxNative
{
    public const int O_RDONLY = 0;
    public const int O_RDWR = 2;
    public const int O_NONBLOCK = 0x800;

    // _IOR('V', 0, struct v4l2_capability) — sizeof == 104
    public const nuint VIDIOC_QUERYCAP = 0x80685600;

    // _IOWR('V', 5, struct v4l2_format) — sizeof == 208 on 64-bit
    public const nuint VIDIOC_S_FMT = 0xC0D05605;

    // _IOWR('V', 4, struct v4l2_format)
    public const nuint VIDIOC_G_FMT = 0xC0D05604;

    public const uint V4L2_BUF_TYPE_VIDEO_CAPTURE = 1;
    public const uint V4L2_BUF_TYPE_VIDEO_OUTPUT = 2;
    public const uint V4L2_FIELD_NONE = 1;
    public const uint V4L2_COLORSPACE_SRGB = 8;

    public const uint V4L2_CAP_VIDEO_CAPTURE = 0x00000001;
    public const uint V4L2_CAP_VIDEO_OUTPUT = 0x00000002;
    public const uint V4L2_CAP_DEVICE_CAPS = 0x80000000;

    /// <summary>'YU12' — planar YUV 4:2:0 (I420), understood by browsers, Zoom, OBS...</summary>
    public const uint V4L2_PIX_FMT_YUV420 = 0x32315559;

    [StructLayout(LayoutKind.Sequential)]
    public struct V4l2Capability
    {
        public fixed byte Driver[16];
        public fixed byte Card[32];
        public fixed byte BusInfo[32];
        public uint Version;
        public uint Capabilities;
        public uint DeviceCaps;
        public fixed uint Reserved[3];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct V4l2PixFormat
    {
        public uint Width;
        public uint Height;
        public uint PixelFormat;
        public uint Field;
        public uint BytesPerLine;
        public uint SizeImage;
        public uint Colorspace;
        public uint Priv;
        public uint Flags;
        public uint YcbcrEnc;
        public uint Quantization;
        public uint XferFunc;
    }

    /// <summary>struct v4l2_format: u32 type, then a 200-byte union aligned to 8.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 208)]
    public struct V4l2Format
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public V4l2PixFormat Pix;
    }

    [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Open(string path, int flags);

    [LibraryImport("libc", EntryPoint = "close", SetLastError = true)]
    public static partial int Close(int fd);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static partial int Ioctl(int fd, nuint request, void* arg);

    [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
    public static partial nint Write(int fd, byte* buffer, nuint count);

    public static string ReadCString(byte* bytes, int max)
    {
        int length = 0;
        while (length < max && bytes[length] != 0) length++;
        return System.Text.Encoding.UTF8.GetString(bytes, length);
    }

    /// <summary>Queries a /dev/videoN node; null if it can't be opened (e.g. permissions).</summary>
    public static (string Driver, string Card, uint DeviceCaps)? QueryCapabilities(string device)
    {
        int fd = Open(device, O_RDONLY | O_NONBLOCK);
        if (fd < 0) return null;
        try
        {
            V4l2Capability cap;
            if (Ioctl(fd, VIDIOC_QUERYCAP, &cap) < 0) return null;
            uint caps = (cap.Capabilities & V4L2_CAP_DEVICE_CAPS) != 0 ? cap.DeviceCaps : cap.Capabilities;
            return (ReadCString(cap.Driver, 16), ReadCString(cap.Card, 32), caps);
        }
        finally
        {
            Close(fd);
        }
    }

    /// <summary>All /dev/videoN nodes, in numeric order.</summary>
    public static IEnumerable<string> VideoDevices()
    {
        const string sys = "/sys/class/video4linux";
        if (!Directory.Exists(sys)) return [];

        return Directory.EnumerateDirectories(sys)
            .Select(Path.GetFileName)
            .Where(n => n is not null && n.StartsWith("video", StringComparison.Ordinal))
            .Select(n => (Name: n!, Number: int.TryParse(n!.AsSpan(5), out var k) ? k : int.MaxValue))
            .OrderBy(n => n.Number)
            .Select(n => "/dev/" + n.Name);
    }
}
