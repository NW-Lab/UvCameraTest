using OpenCvSharp;
using System.Management;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace UvCameraTest;

/// <summary>
/// Wraps OpenCvSharp4 camera access for WinForms use.
/// </summary>
internal sealed class CameraHelper : IDisposable
{
    private VideoCapture? _capture;
    private MediaCapture? _mediaCapture;
    private MediaFrameReader? _mediaFrameReader;
    private int _mediaWidth = 1280;
    private int _mediaHeight = 720;
    private string _openedApi = "Unknown";
    private bool _disposed;

    public string LastOpenDiagnostics { get; private set; } = string.Empty;
    public string LastGrabDiagnostics { get; private set; } = string.Empty;
    public double LastFrameLumaMean { get; private set; }

    // -----------------------------------------------------------------------
    // Scan
    // -----------------------------------------------------------------------

    /// <summary>
    /// Scans camera indices 0..maxIndex and returns info for each accessible one.
    /// </summary>
    public static List<CameraInfo> ScanCameras(int maxIndex = 9)
    {
        return ScanCamerasWithDiagnostics(maxIndex).Cameras;
    }

    /// <summary>
    /// Scans camera indices and returns both camera info and scan diagnostics.
    /// </summary>
    public static (List<CameraInfo> Cameras, List<string> Diagnostics) ScanCamerasWithDiagnostics(int maxIndex = 9)
    {
        var results = new List<CameraInfo>();
        var diagnostics = new List<string>();
        var windowsCameraNames = GetWindowsCameraNames();

        for (int n = 0; n < windowsCameraNames.Count; n++)
            diagnostics.Add($"WinCamera[{n}]={windowsCameraNames[n]}");

        var apis = new[]
        {
            (Api: VideoCaptureAPIs.DSHOW, Name: "DirectShow"),
            (Api: VideoCaptureAPIs.MSMF, Name: "MediaFoundation"),
            (Api: VideoCaptureAPIs.ANY, Name: "Any"),
        };

        for (int i = 0; i <= maxIndex; i++)
        {
            VideoCapture? opened = null;
            string openedApi = "-";

            foreach (var api in apis)
            {
                var cap = api.Api == VideoCaptureAPIs.ANY
                    ? new VideoCapture(i)
                    : new VideoCapture(i, api.Api);

                bool isOpened = cap.IsOpened();
                diagnostics.Add($"Scan idx={i}, api={api.Name}, opened={isOpened}");

                if (!isOpened)
                {
                    cap.Dispose();
                    continue;
                }

                opened = cap;
                openedApi = api.Name;
                break;
            }

            if (opened is null)
                continue;

            using var capOpened = opened;

            results.Add(new CameraInfo
            {
                Index  = i,
                Width  = (int)capOpened.Get(VideoCaptureProperties.FrameWidth),
                Height = (int)capOpened.Get(VideoCaptureProperties.FrameHeight),
                Fps    = capOpened.Get(VideoCaptureProperties.Fps),
                Api    = openedApi,
                FourCc = DecodeFourCc(capOpened.Get(VideoCaptureProperties.FourCC)),
                Name   = i < windowsCameraNames.Count ? windowsCameraNames[i] : "(unknown)",
            });
        }

        return (results, diagnostics);
    }

    // -----------------------------------------------------------------------
    // Open / Close
    // -----------------------------------------------------------------------

    /// <summary>
    /// Opens the camera at <paramref name="index"/> with the requested resolution.
    /// Throws <see cref="InvalidOperationException"/> if the device cannot be opened.
    /// </summary>
    public void Open(int index, int width, int height, double? fps = null)
    {
        Close();

        var diagnostics = new List<string>();
        var windowsCameraNames = GetWindowsCameraNames();
        var apis = new[]
        {
            (Api: VideoCaptureAPIs.DSHOW, Name: "DirectShow"),
            (Api: VideoCaptureAPIs.MSMF, Name: "MediaFoundation"),
            (Api: VideoCaptureAPIs.ANY, Name: "Any"),
        };

        var resolutions = new[]
        {
            (W: width, H: height),
            (W: 640, H: 480),
            (W: 320, H: 240),
        }.Distinct().ToArray();

        foreach (var api in apis)
        {
            foreach (var res in resolutions)
            {
                var cap = api.Api == VideoCaptureAPIs.ANY
                    ? new VideoCapture(index)
                    : new VideoCapture(index, api.Api);

                bool isOpened = cap.IsOpened();
                diagnostics.Add($"Open idx={index}, api={api.Name}, opened={isOpened}, req={res.W}x{res.H}");

                if (!isOpened)
                {
                    cap.Dispose();
                    continue;
                }

                cap.Set(VideoCaptureProperties.FrameWidth,  res.W);
                cap.Set(VideoCaptureProperties.FrameHeight, res.H);
                if (fps.HasValue)
                    cap.Set(VideoCaptureProperties.Fps, fps.Value);
                cap.Set(VideoCaptureProperties.ConvertRgb, 1);

                bool warmupOk = TryWarmupRead(cap, out string warmupInfo);
                diagnostics.Add($"Warmup idx={index}, api={api.Name}, {warmupInfo}");

                if (!warmupOk)
                {
                    cap.Release();
                    cap.Dispose();
                    continue;
                }

                _capture = cap;
                _openedApi = api.Name;
                break;
            }

            if (_capture is not null)
                break;
        }

        if (_capture is null && index >= 0 && index < windowsCameraNames.Count)
        {
            string cameraName = windowsCameraNames[index];
            if (!string.IsNullOrWhiteSpace(cameraName))
            {
                var source = $"video={cameraName}";
                var capByName = new VideoCapture(source, VideoCaptureAPIs.DSHOW);
                diagnostics.Add($"Open by name source='{source}', opened={capByName.IsOpened()}");

                if (capByName.IsOpened())
                {
                    capByName.Set(VideoCaptureProperties.FrameWidth,  width);
                    capByName.Set(VideoCaptureProperties.FrameHeight, height);
                    if (fps.HasValue)
                        capByName.Set(VideoCaptureProperties.Fps, fps.Value);
                    capByName.Set(VideoCaptureProperties.ConvertRgb, 1);

                    bool warmupOk = TryWarmupRead(capByName, out string warmupInfo);
                    diagnostics.Add($"Warmup by name '{cameraName}', {warmupInfo}");

                    if (warmupOk)
                    {
                        _capture = capByName;
                        _openedApi = "DirectShow(Name)";
                    }
                    else
                    {
                        capByName.Release();
                        capByName.Dispose();
                    }
                }
                else
                {
                    capByName.Dispose();
                }
            }
        }

        if (_capture is null)
        {
            LastOpenDiagnostics = string.Join(Environment.NewLine, diagnostics);
            throw new InvalidOperationException(
                $"カメラ インデックス {index} を開けませんでした。\n" +
                "UVlook mini は UVC カメラではない可能性があります。\n" +
                "「スキャン」ボタンで利用可能なインデックスを確認してください。\n\n" +
                LastOpenDiagnostics);
        }

        diagnostics.Add($"Requested={width}x{height} (+fallback 640x480, 320x240)");
        if (fps.HasValue)
            diagnostics.Add($"RequestedFps={fps.Value:F1}");
        diagnostics.Add($"Actual={_capture.Get(VideoCaptureProperties.FrameWidth):F0}x{_capture.Get(VideoCaptureProperties.FrameHeight):F0}");
        diagnostics.Add($"FPS={_capture.Get(VideoCaptureProperties.Fps):F1}");
        diagnostics.Add($"FOURCC={DecodeFourCc(_capture.Get(VideoCaptureProperties.FourCC))}");
        diagnostics.Add($"ConvertRgb={_capture.Get(VideoCaptureProperties.ConvertRgb):F0}");
        diagnostics.Add($"Brightness={_capture.Get(VideoCaptureProperties.Brightness):F2}");
        diagnostics.Add($"Contrast={_capture.Get(VideoCaptureProperties.Contrast):F2}");
        diagnostics.Add($"Saturation={_capture.Get(VideoCaptureProperties.Saturation):F2}");
        diagnostics.Add($"Gain={_capture.Get(VideoCaptureProperties.Gain):F2}");
        diagnostics.Add($"Exposure={_capture.Get(VideoCaptureProperties.Exposure):F2}");
        diagnostics.Add($"AutoExposure={_capture.Get(VideoCaptureProperties.AutoExposure):F2}");
        diagnostics.Add($"API={_openedApi}");
        LastOpenDiagnostics = string.Join(Environment.NewLine, diagnostics);
    }

    public void OpenByName(string cameraName, int width, int height, double? fps = null)
    {
        Close();

        var diagnostics = new List<string>();
        if (string.IsNullOrWhiteSpace(cameraName))
            throw new InvalidOperationException("カメラ名が空です。/ Camera name is empty.");

        var source = $"video={cameraName}";
        var cap = new VideoCapture(source, VideoCaptureAPIs.DSHOW);
        diagnostics.Add($"OpenByName source='{source}', opened={cap.IsOpened()}");

        if (cap.IsOpened())
        {
            cap.Set(VideoCaptureProperties.FrameWidth, width);
            cap.Set(VideoCaptureProperties.FrameHeight, height);
            if (fps.HasValue)
                cap.Set(VideoCaptureProperties.Fps, fps.Value);
            cap.Set(VideoCaptureProperties.ConvertRgb, 1);

            bool warmupOk = TryWarmupRead(cap, out string warmupInfo);
            diagnostics.Add($"WarmupByName '{cameraName}', {warmupInfo}");
            if (warmupOk)
            {
                _capture = cap;
                _openedApi = "DirectShow(Name)";

                diagnostics.Add($"Requested={width}x{height}");
                if (fps.HasValue)
                    diagnostics.Add($"RequestedFps={fps.Value:F1}");
                diagnostics.Add($"Actual={_capture.Get(VideoCaptureProperties.FrameWidth):F0}x{_capture.Get(VideoCaptureProperties.FrameHeight):F0}");
                diagnostics.Add($"FPS={_capture.Get(VideoCaptureProperties.Fps):F1}");
                diagnostics.Add($"FOURCC={DecodeFourCc(_capture.Get(VideoCaptureProperties.FourCC))}");
                diagnostics.Add($"API={_openedApi}");
                LastOpenDiagnostics = string.Join(Environment.NewLine, diagnostics);
                return;
            }

            cap.Release();
            cap.Dispose();
        }
        else
        {
            cap.Dispose();
        }

        diagnostics.Add("DirectShow(Name) failed. Trying MediaCapture by device id...");
        if (TryOpenMediaCaptureByName(cameraName, width, height, fps, diagnostics, out string? mediaError))
        {
            LastOpenDiagnostics = string.Join(Environment.NewLine, diagnostics);
            return;
        }

        if (!string.IsNullOrWhiteSpace(mediaError))
            diagnostics.Add($"MediaCapture error: {mediaError}");

        LastOpenDiagnostics = string.Join(Environment.NewLine, diagnostics);
        throw new InvalidOperationException($"カメラ名 '{cameraName}' を開けませんでした。\n{LastOpenDiagnostics}");
    }

    public bool IsOpened => (_capture?.IsOpened() ?? false) || _mediaCapture is not null;

    /// <summary>
    /// Closes and releases the capture device.
    /// </summary>
    public void Close()
    {
        if (_mediaCapture is not null)
        {
            try
            {
                if (_mediaFrameReader is not null)
                {
                    _mediaFrameReader.StopAsync().AsTask().GetAwaiter().GetResult();
                    _mediaFrameReader.Dispose();
                    _mediaFrameReader = null;
                }
            }
            catch
            {
            }

            _mediaCapture.Dispose();
            _mediaCapture = null;
        }

        _capture?.Release();
        _capture?.Dispose();
        _capture = null;
        _openedApi = "Unknown";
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
        if (_mediaCapture is not null)
            return GrabFrameFromMediaCapture();

        if (_capture is null || !_capture.IsOpened())
        {
            LastGrabDiagnostics = "Capture is not opened.";
            return null;
        }

        using var mat = new Mat();
        if (!_capture.Read(mat))
        {
            LastGrabDiagnostics = "Read() returned false.";
            return null;
        }

        if (mat.Empty())
        {
            LastGrabDiagnostics = "Read() succeeded but Mat is empty.";
            return null;
        }

        try
        {
            int channels = mat.Channels();
            if (channels == 1)
            {
                using var bgr = new Mat();
                Cv2.CvtColor(mat, bgr, ColorConversionCodes.GRAY2BGR);
                return FinalizeFrameForDisplay(bgr, mat.Width, mat.Height, "Ch=1 (GRAY->BGR)");
            }

            if (channels == 2)
            {
                using var bgr = new Mat();
                Cv2.CvtColor(mat, bgr, ColorConversionCodes.YUV2BGR_YUY2);
                return FinalizeFrameForDisplay(bgr, mat.Width, mat.Height, "Ch=2 (YUY2->BGR)");
            }

            if (channels == 4)
            {
                using var bgr = new Mat();
                Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
                return FinalizeFrameForDisplay(bgr, mat.Width, mat.Height, "Ch=4 (BGRA->BGR)");
            }

            return FinalizeFrameForDisplay(mat, mat.Width, mat.Height, $"Ch={channels} (direct)");
        }
        catch (Exception ex)
        {
            LastGrabDiagnostics = $"Frame conversion failed: {ex.GetType().Name}: {ex.Message}";
            return null;
        }
    }

    public string GetCurrentCaptureInfo()
    {
        if (_mediaCapture is not null)
            return $"API={_openedApi}, Size={_mediaWidth}x{_mediaHeight}, FPS=(n/a), FOURCC=(n/a)";

        if (_capture is null || !_capture.IsOpened())
            return "Capture is not opened.";

        return
            $"API={_openedApi}, " +
            $"Size={_capture.Get(VideoCaptureProperties.FrameWidth):F0}x{_capture.Get(VideoCaptureProperties.FrameHeight):F0}, " +
            $"FPS={_capture.Get(VideoCaptureProperties.Fps):F1}, " +
            $"FOURCC={DecodeFourCc(_capture.Get(VideoCaptureProperties.FourCC))}";
    }

    public double GetProperty(VideoCaptureProperties property)
    {
        if (_capture is null || !_capture.IsOpened())
            return double.NaN;

        return _capture.Get(property);
    }

    public bool SetProperty(VideoCaptureProperties property, double value, out double actual)
    {
        actual = double.NaN;
        if (_mediaCapture is not null)
            return false;

        if (_capture is null || !_capture.IsOpened())
            return false;

        if (property == VideoCaptureProperties.Exposure)
        {
            // Some DirectShow cameras only accept Exposure writes when auto exposure is set to manual.
            SetAutoExposure(manual: true, out _);
        }

        bool ok = _capture.Set(property, value);
        actual = _capture.Get(property);
        return ok;
    }

    public bool SetAutoExposure(bool manual, out double actual)
    {
        actual = double.NaN;
        if (_mediaCapture is not null)
            return false;

        if (_capture is null || !_capture.IsOpened())
            return false;

        // Backend/device dependent values seen in practice.
        var candidates = manual
            ? new[] { 1.0, 0.25, 0.0, -1.0 }
            : new[] { 3.0, 0.75, 1.0, -1.0 };

        bool okAny = false;
        foreach (var candidate in candidates)
        {
            if (_capture.Set(VideoCaptureProperties.AutoExposure, candidate))
                okAny = true;

            actual = _capture.Get(VideoCaptureProperties.AutoExposure);
            if (Math.Abs(actual - candidate) < 0.01)
                return true;
        }

        return okAny;
    }

    public bool OpenDriverSettings()
    {
        if (_capture is null || !_capture.IsOpened())
            return false;

        return _capture.Set(VideoCaptureProperties.Settings, 1);
    }

    private bool TryOpenMediaCaptureByName(string cameraName, int width, int height, double? fps, List<string> diagnostics, out string? error)
    {
        error = null;
        try
        {
            var devices = DeviceInformation.FindAllAsync(DeviceClass.VideoCapture).AsTask().GetAwaiter().GetResult();
            var device = devices.FirstOrDefault(d => string.Equals(d.Name, cameraName, StringComparison.OrdinalIgnoreCase))
                ?? devices.FirstOrDefault(d => d.Name.Contains(cameraName, StringComparison.OrdinalIgnoreCase));

            if (device is null)
            {
                diagnostics.Add($"MediaCapture: device '{cameraName}' not found.");
                return false;
            }

            diagnostics.Add($"MediaCapture: device found Name='{device.Name}' Id='{device.Id}'");

            var mc = new MediaCapture();
            var init = new MediaCaptureInitializationSettings
            {
                VideoDeviceId = device.Id,
                StreamingCaptureMode = StreamingCaptureMode.Video,
                SharingMode = MediaCaptureSharingMode.SharedReadOnly,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
            };

            mc.InitializeAsync(init).AsTask().GetAwaiter().GetResult();

            var colorSource = mc.FrameSources.Values
                .FirstOrDefault(s => s.Info.SourceKind == MediaFrameSourceKind.Color)
                ?? mc.FrameSources.Values.FirstOrDefault();

            if (colorSource is null)
            {
                mc.Dispose();
                diagnostics.Add("MediaCapture: no frame source found.");
                return false;
            }

            var reader = mc.CreateFrameReaderAsync(colorSource, MediaEncodingSubtypes.Bgra8)
                .AsTask().GetAwaiter().GetResult();
            var startStatus = reader.StartAsync().AsTask().GetAwaiter().GetResult();
            diagnostics.Add($"MediaCapture frame reader start={startStatus}");

            if (startStatus != MediaFrameReaderStartStatus.Success)
            {
                reader.Dispose();
                mc.Dispose();
                return false;
            }

            _mediaCapture = mc;
            _mediaFrameReader = reader;
            _mediaWidth = width;
            _mediaHeight = height;
            _openedApi = "MediaCapture(Name)";

            diagnostics.Add($"MediaCapture started: API={_openedApi}, Requested={width}x{height}");
            if (fps.HasValue)
                diagnostics.Add($"RequestedFps={fps.Value:F1} (MediaCapture may ignore)");
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private System.Drawing.Bitmap? GrabFrameFromMediaCapture()
    {
        try
        {
            if (_mediaCapture is null || _mediaFrameReader is null)
            {
                LastGrabDiagnostics = "MediaCapture is not opened.";
                return null;
            }

            using var frameRef = _mediaFrameReader.TryAcquireLatestFrame();
            var sb = frameRef?.VideoMediaFrame?.SoftwareBitmap;
            if (sb is null)
            {
                IDirect3DSurface? surface = frameRef?.VideoMediaFrame?.Direct3DSurface;
                if (surface is not null)
                    sb = SoftwareBitmap.CreateCopyFromSurfaceAsync(surface).AsTask().GetAwaiter().GetResult();
            }

            if (sb is null)
            {
                LastGrabDiagnostics = "MediaCapture frame reader returned no SoftwareBitmap/Surface.";
                return null;
            }

            SoftwareBitmap? converted = null;
            try
            {
                if (sb.BitmapPixelFormat != BitmapPixelFormat.Bgra8 || sb.BitmapAlphaMode != BitmapAlphaMode.Ignore)
                    converted = SoftwareBitmap.Convert(sb, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);

                var use = converted ?? sb;
                var bmp = SoftwareBitmapToBitmap(use, out double luma);
                LastFrameLumaMean = luma;
                LastGrabDiagnostics = $"Frame ok: {use.PixelWidth}x{use.PixelHeight}, Ch=4 (MediaCapture BGRA), LumaMean={luma:F1}";
                return bmp;
            }
            finally
            {
                converted?.Dispose();
            }
        }
        catch (Exception ex)
        {
            LastGrabDiagnostics = $"MediaCapture frame failed: {ex.GetType().Name}: {ex.Message}";
            return null;
        }
    }

    private static System.Drawing.Bitmap SoftwareBitmapToBitmap(SoftwareBitmap softwareBitmap, out double luma)
    {
        int width = softwareBitmap.PixelWidth;
        int height = softwareBitmap.PixelHeight;
        int length = width * height * 4;

        var buffer = new Windows.Storage.Streams.Buffer((uint)length);
        softwareBitmap.CopyToBuffer(buffer);
        var bytes = new byte[buffer.Length];
        DataReader.FromBuffer(buffer).ReadBytes(bytes);

        double sum = 0;
        for (int i = 0; i + 3 < bytes.Length; i += 4)
        {
            byte b = bytes[i + 0];
            byte g = bytes[i + 1];
            byte r = bytes[i + 2];
            sum += (0.114 * b) + (0.587 * g) + (0.299 * r);
        }
        luma = bytes.Length > 0 ? sum / (bytes.Length / 4) : 0;

        var bmp = new System.Drawing.Bitmap(width, height, PixelFormat.Format32bppArgb);
        var rect = new System.Drawing.Rectangle(0, 0, width, height);
        var data = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        return bmp;
    }

    private static string DecodeFourCc(double fourCcValue)
    {
        int value = (int)fourCcValue;
        if (value == 0)
            return "(none)";

        char c1 = (char)(value & 0xFF);
        char c2 = (char)((value >> 8) & 0xFF);
        char c3 = (char)((value >> 16) & 0xFF);
        char c4 = (char)((value >> 24) & 0xFF);
        return new string(new[] { c1, c2, c3, c4 });
    }

    private static bool TryWarmupRead(VideoCapture capture, out string info)
    {
        using var frame = new Mat();
        for (int i = 1; i <= 20; i++)
        {
            if (!capture.Read(frame))
                continue;

            if (frame.Empty())
                continue;

            info = $"frame ok at attempt={i}, size={frame.Width}x{frame.Height}, ch={frame.Channels()}";
            return true;
        }

        info = "frame not received in warmup (20 attempts)";
        return false;
    }

    public static List<string> GetWindowsCameraNames()
    {
        var names = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name FROM Win32_PnPEntity " +
                "WHERE PNPClass='Camera' OR ClassGuid='{ca3e7ab9-b4c3-4ae6-8251-579ef933890f}'");

            foreach (ManagementObject device in searcher.Get())
            {
                string? name = device["Name"]?.ToString();
                if (!string.IsNullOrWhiteSpace(name))
                    names.Add(name);
            }
        }
        catch
        {
            // ignore WMI errors
        }

        return names;
    }

    private static double ComputeLumaMean(Mat mat)
    {
        var mean = Cv2.Mean(mat);
        return mat.Channels() switch
        {
            1 => mean.Val0,
            _ => (0.114 * mean.Val0) + (0.587 * mean.Val1) + (0.299 * mean.Val2),
        };
    }

    private System.Drawing.Bitmap FinalizeFrameForDisplay(Mat bgr, int width, int height, string mode)
    {
        LastFrameLumaMean = ComputeLumaMean(bgr);
        if (LastFrameLumaMean < 20)
        {
            using var boosted = new Mat();
            Cv2.Normalize(bgr, boosted, 0, 255, NormTypes.MinMax);
            LastGrabDiagnostics = $"Frame ok: {width}x{height}, {mode}, LumaMean={LastFrameLumaMean:F1}, boosted=minmax";
            return OpenCvSharp.Extensions.BitmapConverter.ToBitmap(boosted);
        }

        LastGrabDiagnostics = $"Frame ok: {width}x{height}, {mode}, LumaMean={LastFrameLumaMean:F1}";
        return OpenCvSharp.Extensions.BitmapConverter.ToBitmap(bgr);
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
    public string Api    { get; init; } = "-";
    public string FourCc { get; init; } = "-";
    public string Name   { get; init; } = string.Empty;

    public override string ToString() =>
        $"Index {Index}: {Width}x{Height} @ {Fps:F0} fps, API={Api}, FOURCC={FourCc}, Name={Name}";
}
