namespace Vision.Core.Platform;

/// <summary>Memory layout of a raw camera frame handed to the pipeline.</summary>
public enum PixelLayout
{
    /// <summary>4 bytes per pixel, B G R A (WinRT MediaCapture).</summary>
    Bgra32,

    /// <summary>3 bytes per pixel, B G R (OpenCV VideoCapture).</summary>
    Bgr24,
}
