namespace Vision.Core.Platform;

public enum OutputState
{
    /// <summary>The output could not be started (driver missing, port taken...).</summary>
    Unavailable,

    /// <summary>Running, but nobody is reading frames yet.</summary>
    Ready,

    /// <summary>At least one app (Zoom, OBS, a browser...) is reading frames.</summary>
    InUse,
}

/// <summary>
/// Somewhere finished 1280×720 BGR frames go: a virtual camera driver, a local stream for OBS, etc.
/// <see cref="Send"/> is called from the pipeline thread for every frame and must not block for long.
/// </summary>
public interface IVideoOutput : IDisposable
{
    /// <summary>Short stable id used in settings ("softcam", "v4l2", "mjpeg"...).</summary>
    string Id { get; }

    /// <summary>Human-readable name shown in the UI.</summary>
    string DisplayName { get; }

    OutputState State { get; }

    /// <summary>One line describing where to find the output (device path, URL, error...).</summary>
    string Detail { get; }

    void Send(byte[] bgr24);
}
