using OpenCvSharp;

namespace UvCameraTest;

/// <summary>
/// Wraps OpenCvSharp4 camera access for WinForms use.
/// </summary>
internal sealed class CameraHelper : IDisposable
{
    private VideoCapture? _capture;
    private bool _disposed;

    // -----------------------------------------------------------------------
    // Scan
    // -----------------------------------------------------------------------

    /// <summary>
    /// Scans camera indices 0..maxIndex and returns info for each accessible one.
    /// </summary>
    public static List<CameraInfo> ScanCameras(int maxIndex = 9)
    {
        var results = new List<CameraInfo>();
        for (int i = 0; i <= maxIndex; i++)
        {
            // Prefer DirectShow on Windows
            using var cap = new VideoCapture(i, VideoCaptureAPIs.DSHOW);
            if (!cap.IsOpened())
            {
                cap.Open(i); // generic fallback
                if (!cap.IsOpened())
                    continue;
            }

            results.Add(new CameraInfo
            {
                Index  = i,
                Width  = (int)cap.Get(VideoCaptureProperties.FrameWidth),
                Height = (int)cap.Get(VideoCaptureProperties.FrameHeight),
                Fps    = cap.Get(VideoCaptureProperties.Fps),
            });
        }
        return results;
    }

    // -----------------------------------------------------------------------
    // Open / Close
    // -----------------------------------------------------------------------

    /// <summary>
    /// Opens the camera at <paramref name="index"/> with the requested resolution.
    /// Throws <see cref="InvalidOperationException"/> if the device cannot be opened.
    /// </summary>
    public void Open(int index, int width, int height)
    {
        Close();
        _capture = new VideoCapture(index, VideoCaptureAPIs.DSHOW);
        if (!_capture.IsOpened())
        {
            _capture.Open(index);
            if (!_capture.IsOpened())
                throw new InvalidOperationException(
                    $"カメラ インデックス {index} を開けませんでした。\n" +
                    "UVlook mini は UVC カメラではない可能性があります。\n" +
                    "「スキャン」ボタンで利用可能なインデックスを確認してください。");
        }

        _capture.Set(VideoCaptureProperties.FrameWidth,  width);
        _capture.Set(VideoCaptureProperties.FrameHeight, height);
    }

    public bool IsOpened => _capture?.IsOpened() ?? false;

    /// <summary>
    /// Closes and releases the capture device.
    /// </summary>
    public void Close()
    {
        _capture?.Release();
        _capture?.Dispose();
        _capture = null;
    }

    // -----------------------------------------------------------------------
    // Frame capture
    // -----------------------------------------------------------------------

    /// <summary>
    /// Grabs one frame and returns it as a <see cref="System.Drawing.Bitmap"/>,
    /// or <c>null</c> if reading failed.
    /// </summary>
    public System.Drawing.Bitmap? GrabFrame()
    {
        if (_capture is null || !_capture.IsOpened())
            return null;

        using var mat = new Mat();
        if (!_capture.Read(mat) || mat.Empty())
            return null;

        return OpenCvSharp.Extensions.BitmapConverter.ToBitmap(mat);
    }

    // -----------------------------------------------------------------------
    // IDisposable
    // -----------------------------------------------------------------------

    public void Dispose()
    {
        if (_disposed) return;
        Close();
        _disposed = true;
    }
}

/// <summary>Camera index / resolution metadata returned by <see cref="CameraHelper.ScanCameras"/>.</summary>
internal sealed class CameraInfo
{
    public int    Index  { get; init; }
    public int    Width  { get; init; }
    public int    Height { get; init; }
    public double Fps    { get; init; }

    public override string ToString() =>
        $"Index {Index}: {Width}x{Height} @ {Fps:F0} fps";
}
