using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using OpenCvSharp;

using Vision.Core.Localization;
using Vision.Core.Sources;

namespace Vision.Core.Platform.MacOS;

/// <summary>
/// Lists cameras through AVFoundation (built-in FaceTime camera, USB webcams, Continuity Camera iPhones) using the
/// Objective-C runtime directly. OpenCV's AVFoundation backend opens cameras by index in the same order
/// ([AVCaptureDevice devicesWithMediaType:] for video, then muxed), so the index is the camera id.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed partial class MacCameraProvider : ICameraProvider
{
    private const string AVFoundation = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    public Task<IReadOnlyList<CameraInfo>> FindAllAsync() => Task.Run<IReadOnlyList<CameraInfo>>(() =>
    {
        try
        {
            return ListDevices();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
        {
            // Fall back to probing indices if the Objective-C route fails for any reason.
            return new ProbingCameraProvider(VideoCaptureAPIs.AVFOUNDATION).FindAllAsync().GetAwaiter().GetResult();
        }
    });

    public ICameraSource Create() => new OpenCvCamera(VideoCaptureAPIs.AVFOUNDATION);

    /// <summary>Whether the Vision Camera system extension (macos/VisionCamera) is installed and active.</summary>
    public static bool IsVisionCameraInstalled()
    {
        try
        {
            return ListDevices(includeVision: true).Any(c => c.Name == "Vision Camera");
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
        {
            return false;
        }
    }

    private static List<CameraInfo> ListDevices(bool includeVision = false)
    {
        if (NativeLibrary.Load(AVFoundation) == 0)
            throw new InvalidOperationException("AVFoundation not available");

        var deviceClass = objc_getClass("AVCaptureDevice");
        var stringClass = objc_getClass("NSString");
        if (deviceClass == 0 || stringClass == 0)
            throw new InvalidOperationException("AVCaptureDevice not available");

        var cameras = new List<CameraInfo>();
        int index = 0;
        foreach (var mediaType in new[] { "vide", "muxx" }) // AVMediaTypeVideo, AVMediaTypeMuxed
        {
            var type = SendPtr(stringClass, Sel("stringWithUTF8String:"), mediaType);
            var devices = SendPtr(deviceClass, Sel("devicesWithMediaType:"), type);
            if (devices == 0) continue;

            var count = (long)SendNUInt(devices, Sel("count"));
            for (long i = 0; i < count; i++, index++)
            {
                var device = SendPtr(devices, Sel("objectAtIndex:"), (nuint)i);
                var name = ToManaged(SendPtr(device, Sel("localizedName")));
                if (!includeVision && name.Contains("Vision", StringComparison.OrdinalIgnoreCase)) continue; // our own virtual camera
                cameras.Add(new CameraInfo(index.ToString(), string.IsNullOrEmpty(name) ? Loc.T("Camera.Numbered", index + 1) : name));
            }
        }
        return cameras;
    }

    private static nint Sel(string name) => sel_registerName(name);

    private static string ToManaged(nint nsString) =>
        nsString == 0 ? string.Empty : Marshal.PtrToStringUTF8(SendPtr(nsString, Sel("UTF8String"))) ?? string.Empty;

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendPtr(nint receiver, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendPtr(nint receiver, nint selector, nint arg);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendPtr(nint receiver, nint selector, nuint arg);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendPtr(nint receiver, nint selector, string arg);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nuint SendNUInt(nint receiver, nint selector);
}
