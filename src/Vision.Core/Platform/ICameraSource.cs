namespace Vision.Core.Platform;

public sealed record CameraInfo(string Id, string Name);

/// <summary>Raw frame from a camera. The buffer is only valid for the duration of the callback.</summary>
public delegate void CameraFrameHandler(byte[] pixels, int width, int height, PixelLayout layout);

/// <summary>A running local camera (built-in, USB or Continuity Camera).</summary>
public interface ICameraSource : IAsyncDisposable
{
    event CameraFrameHandler? FrameArrived;

    /// <summary>Raised when the camera stops unexpectedly (unplugged, taken by another app...).</summary>
    event Action<string>? Failed;

    Task StartAsync(string cameraId);
}

/// <summary>Finds cameras and creates sources for them; one implementation per OS.</summary>
public interface ICameraProvider
{
    Task<IReadOnlyList<CameraInfo>> FindAllAsync();

    ICameraSource Create();
}
