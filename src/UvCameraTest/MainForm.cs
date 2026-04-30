using VideoCaptureProperties = OpenCvSharp.VideoCaptureProperties;

namespace UvCameraTest;

/// <summary>
/// Main application window.
///
/// Layout (built in code – no Designer file):
///
///   ┌─ToolBar──────────────────────────────────────────────────────────┐
///   │ [Scan/スキャン] Index:[comboBox] [Start/開始] [Stop/停止]         │
///   │ [Screenshot/撮影]                                                 │
///   ├─────────────────────────────────┬────────────────────────────────┤
///   │  PictureBox (camera preview)    │  RichTextBox (log)             │
///   └─────────────────────────────────┴────────────────────────────────┘
/// </summary>
public sealed class MainForm : Form
{
    // -----------------------------------------------------------------------
    // Controls
    // -----------------------------------------------------------------------
    private readonly Button       _btnScan        = new() { Text = "スキャン / Scan",        Width = 130, Height = 30 };
    private readonly ComboBox     _cboCameraName  = new() { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label        _lblName        = new() { Text = "Camera Name:", AutoSize = true };
    private readonly Button       _btnStart       = new() { Text = "開始 / Start",            Width = 110, Height = 30 };
    private readonly Button       _btnStop        = new() { Text = "停止 / Stop",             Width = 110, Height = 30, Enabled = false };
    private readonly Button       _btnScreenshot  = new() { Text = "撮影 / Screenshot",       Width = 130, Height = 30, Enabled = false };
    private readonly Button       _btnProbe       = new() { Text = "自動判定 / Probe",        Width = 130, Height = 30 };
    private readonly PictureBox   _pictureBox     = new() { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
    private readonly RichTextBox  _log            = new() { ReadOnly = true, BackColor = Color.Black, ForeColor = Color.LimeGreen, Font = new Font("Consolas", 9f) };
    private readonly NumericUpDown _numScanFps    = new() { Minimum = 1, Maximum = 60, Value = 15, Width = 65 };
    private readonly Label        _lblScanFps     = new() { Text = "Preview FPS:", AutoSize = true };
    private readonly GroupBox     _cameraCtrlBox  = new() { Text = "Camera Controls", Dock = DockStyle.Top, Height = 160, Enabled = false };
    private readonly TrackBar     _trkBrightness  = new() { Minimum = -128, Maximum = 255, TickFrequency = 32, SmallChange = 1, LargeChange = 8, Dock = DockStyle.Fill };
    private readonly TrackBar     _trkGain        = new() { Minimum = 0, Maximum = 255, TickFrequency = 16, SmallChange = 1, LargeChange = 8, Dock = DockStyle.Fill };
    private readonly TrackBar     _trkExposure    = new() { Minimum = -13, Maximum = 0, TickFrequency = 1, SmallChange = 1, LargeChange = 1, Dock = DockStyle.Fill };
    private readonly CheckBox     _chkManualExposure = new() { Text = "Manual Exposure", AutoSize = true, Checked = true };
    private readonly Label        _lblBrightnessV = new() { AutoSize = true, Text = "-" };
    private readonly Label        _lblGainV       = new() { AutoSize = true, Text = "-" };
    private readonly Label        _lblExposureV   = new() { AutoSize = true, Text = "-" };
    private readonly Label        _lblAutoExposureV = new() { AutoSize = true, Text = "-" };

    // -----------------------------------------------------------------------
    // State
    // -----------------------------------------------------------------------
    private readonly CameraHelper         _camera    = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 33 }; // ~30 fps
    private readonly System.Windows.Forms.Timer _statsTimer = new() { Interval = 1000 };
    private readonly string               _captureDir = "captures";
    private int _frameFailCount;
    private int _frameCount;
    private bool _syncingControls;
    private bool _updatingCameraNameList;
    private string _lastSelectionLogName = string.Empty;
    private bool _autoScanned;
    private List<CameraInfo> _lastScannedCameras = new();

    // -----------------------------------------------------------------------
    // Constructor
    // -----------------------------------------------------------------------
    public MainForm()
    {
        Text            = "UVlook mini – UV Camera Test";
        ClientSize      = new Size(1100, 680);
        MinimumSize     = new Size(800, 500);
        StartPosition   = FormStartPosition.CenterScreen;

        BuildLayout();
        WireEvents();

        LogLine("UVlook mini カメラテスト起動 / Application started.");
        LogLine("「スキャン」ボタンで UVC カメラを検索してください。");
        LogLine("NOTE: UVLOOK mini (UVM-01) は USB-C モバイル向けデバイスです。");
        LogLine("      UVC カメラとして認識されない場合があります。");
    }

    // -----------------------------------------------------------------------
    // Layout
    // -----------------------------------------------------------------------
    private void BuildLayout()
    {
        // ── toolbar (FlowLayoutPanel) ─────────────────────────────────────
        var toolbar = new FlowLayoutPanel
        {
            Dock          = DockStyle.Top,
            AutoSize      = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = false,
            Padding       = new Padding(6, 6, 6, 6),
        };

        // Center controls vertically in toolbar
        foreach (Control c in new Control[] { _btnScan, _lblName, _cboCameraName, _lblScanFps, _numScanFps, _btnStart, _btnStop, _btnScreenshot, _btnProbe })
        {
            c.Margin = new Padding(4, 4, 4, 4);
            toolbar.Controls.Add(c);
        }

        // ── split panel ──────────────────────────────────────────────────
        var splitter = new SplitContainer
        {
            Dock           = DockStyle.Fill,
            Orientation    = Orientation.Vertical,
            SplitterWidth  = 5,
            SplitterDistance = 700,
        };
        splitter.Panel1.Controls.Add(_pictureBox);

        var rightPane = new Panel { Dock = DockStyle.Fill };
        BuildCameraControlPanel();
        rightPane.Controls.Add(_log);
        rightPane.Controls.Add(_cameraCtrlBox);
        splitter.Panel2.Controls.Add(rightPane);

        _pictureBox.Dock = DockStyle.Fill;
        _log.Dock        = DockStyle.Fill;

        Controls.Add(splitter);
        Controls.Add(toolbar);   // Add after splitter so toolbar is on top
    }

    private void BuildCameraControlPanel()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 5,
            Padding = new Padding(8, 6, 8, 6),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));

        AddControlRow(layout, 0, "Brightness", _trkBrightness, _lblBrightnessV);
        AddControlRow(layout, 1, "Gain", _trkGain, _lblGainV);
        AddControlRow(layout, 2, "Exposure", _trkExposure, _lblExposureV);
        AddControlRow(layout, 3, "AutoExp", new Panel { Dock = DockStyle.Fill }, _lblAutoExposureV);
        layout.Controls.Add(_chkManualExposure, 1, 4);
        layout.SetColumnSpan(_chkManualExposure, 2);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        _cameraCtrlBox.Controls.Add(layout);
    }

    private static void AddControlRow(TableLayoutPanel layout, int row, string name, Control editor, Label valueLabel)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
        layout.Controls.Add(new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(editor, 1, row);
        layout.Controls.Add(valueLabel, 2, row);
    }

    // -----------------------------------------------------------------------
    // Events
    // -----------------------------------------------------------------------
    private void WireEvents()
    {
        _btnScan.Click       += BtnScan_Click;
        _btnStart.Click      += BtnStart_Click;
        _btnStop.Click       += BtnStop_Click;
        _btnScreenshot.Click += BtnScreenshot_Click;
        _btnProbe.Click      += BtnProbe_Click;
        _cboCameraName.SelectedIndexChanged += CboCameraName_SelectedIndexChanged;
        _numScanFps.ValueChanged += (_, _) => ApplyPreviewFps();
        _timer.Tick          += Timer_Tick;
        _statsTimer.Tick     += StatsTimer_Tick;
        _trkBrightness.Scroll += (_, _) => SetCameraPropertyFromTrackBar(VideoCaptureProperties.Brightness, _trkBrightness, _lblBrightnessV, "Brightness");
        _trkGain.Scroll       += (_, _) => SetCameraPropertyFromTrackBar(VideoCaptureProperties.Gain, _trkGain, _lblGainV, "Gain");
        _trkExposure.Scroll   += (_, _) => SetCameraPropertyFromTrackBar(VideoCaptureProperties.Exposure, _trkExposure, _lblExposureV, "Exposure");
        _chkManualExposure.CheckedChanged += ChkManualExposure_CheckedChanged;
        FormClosing          += (_, _) => StopCamera();
        Shown += MainForm_Shown;
    }

    private void MainForm_Shown(object? sender, EventArgs e)
    {
        if (_autoScanned)
            return;

        _autoScanned = true;
        ApplyPreviewFps();
        BtnScan_Click(this, EventArgs.Empty);
    }

    // -----------------------------------------------------------------------
    // Button handlers
    // -----------------------------------------------------------------------
    private void BtnScan_Click(object? sender, EventArgs e)
    {
        LogLine("─────────────────────────────────");
        LogLine("USB デバイス一覧 / USB device list:");
        LogLine(UsbEnumerator.GetUsbDeviceList());

        LogLine("カメラスキャン中 / Scanning cameras (index 0-9)...");
        _btnScan.Enabled = false;

        Task.Run(() =>
        {
            var scanResult = CameraHelper.ScanCamerasWithDiagnostics();
            Invoke(() =>
            {
                foreach (var line in scanResult.Diagnostics)
                    LogLine($"  [scan] {line}");

                var cameras = scanResult.Cameras;
                _lastScannedCameras = cameras.OrderBy(c => c.Index).ToList();

                var windowsNames = CameraHelper.GetWindowsCameraNames();
                var selectableNames = windowsNames
                    .Where(n => !n.Contains("IR", StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (selectableNames.Count == 0)
                    selectableNames = windowsNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

                _updatingCameraNameList = true;
                _cboCameraName.Items.Clear();
                foreach (var n in selectableNames)
                    _cboCameraName.Items.Add(n);
                if (_cboCameraName.Items.Count > 0)
                    _cboCameraName.SelectedIndex = 0;
                _updatingCameraNameList = false;

                if (cameras.Count == 0)
                {
                    LogLine("  UVC カメラが見つかりませんでした。");
                    LogLine("  No UVC cameras found.");
                    LogLine("  UVlook mini は UVC 非対応の可能性があります。");
                    LogLine("  Check Device Manager for the device class.");
                }
                else
                {
                    foreach (var cam in cameras)
                        LogLine($"  ✓ {cam}");
                    LogLine($"  合計 {cameras.Count} 個のカメラが見つかりました。");
                }
                _btnScan.Enabled = true;
            });
        });
    }

    private void CboCameraName_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_updatingCameraNameList)
            return;

        if (_cboCameraName.SelectedIndex < 0 || _cboCameraName.SelectedItem is not string selectedName)
            return;

        if (string.Equals(_lastSelectionLogName, selectedName, StringComparison.Ordinal))
            return;

        _lastSelectionLogName = selectedName;

        if (TryGetMappedIndex(selectedName, out int idx))
            LogLine($"  [select] Name='{selectedName}', mapped OpenCV index={idx}");
        else
            LogLine($"  [select] Name='{selectedName}' は OpenCV index 未検出。名前指定で開始します。/ not mapped to OpenCV index, will open by name.");
    }

    private void BtnStart_Click(object? sender, EventArgs e)
    {
        string selectedName = _cboCameraName.SelectedItem?.ToString() ?? string.Empty;
        bool hasMappedIndex = TryGetMappedIndex(selectedName, out int index);
        if (!string.IsNullOrWhiteSpace(selectedName) && selectedName.Contains("uvlook", StringComparison.OrdinalIgnoreCase))
            LogLine($"カメラ '{selectedName}' を開いています... / Opening camera by name...");
        else if (!string.IsNullOrWhiteSpace(selectedName) && !hasMappedIndex)
            LogLine($"カメラ '{selectedName}' を開いています... / Opening camera by name...");
        else
            LogLine($"カメラ {index} を開いています... / Opening camera {index}...");
        try
        {
            double requestedFps = (double)_numScanFps.Value;
            ApplyPreviewFps();
            if (!string.IsNullOrWhiteSpace(selectedName) && (selectedName.Contains("uvlook", StringComparison.OrdinalIgnoreCase) || !hasMappedIndex))
                _camera.OpenByName(selectedName, 1280, 720, requestedFps);
            else
                _camera.Open(index, 1280, 720, requestedFps);
            _frameFailCount = 0;
            _frameCount = 0;
            _timer.Start();
            _statsTimer.Start();
            _btnStart.Enabled      = false;
            _btnStop.Enabled       = true;
            _btnScreenshot.Enabled = true;
            LogLine(!string.IsNullOrWhiteSpace(selectedName) && (selectedName.Contains("uvlook", StringComparison.OrdinalIgnoreCase) || !hasMappedIndex)
                ? $"カメラ '{selectedName}' を開きました。/ Camera opened by name."
                : $"カメラ {index} を開きました。/ Camera {index} opened.");
            LogLine($"  [open] {_camera.GetCurrentCaptureInfo()}");
            LogLine($"  [open] RequestedFps={requestedFps:F1}, UiTimerInterval={_timer.Interval}ms");
            foreach (var line in _camera.LastOpenDiagnostics.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
                LogLine($"  [open] {line}");
            SyncCameraControlsFromDevice();
            _cameraCtrlBox.Enabled = true;
        }
        catch (InvalidOperationException ex)
        {
            LogLine($"エラー: {ex.Message}");
        }
    }

    private async void BtnProbe_Click(object? sender, EventArgs e)
    {
        _btnProbe.Enabled = false;
        _btnStart.Enabled = false;
        _btnStop.Enabled = false;

        try
        {
            var indices = _lastScannedCameras.Select(c => c.Index).Distinct().OrderBy(i => i).ToList();
            if (indices.Count == 0)
            {
                LogLine("[probe] 先にスキャンしてください。/ Run scan first.");
                return;
            }

            LogLine("[probe] 開始 / Start probing camera indices...");
            int bestIndex = indices[0];
            double bestScore = double.MinValue;

            foreach (int idx in indices)
            {
                StopCamera();
                try
                {
                    _camera.Open(idx, 1280, 720, (double)_numScanFps.Value);
                }
                catch (Exception ex)
                {
                    LogLine($"[probe] idx={idx} open failed: {ex.Message}");
                    continue;
                }

                double sum = 0;
                int okFrames = 0;
                for (int i = 0; i < 6; i++)
                {
                    using var bmp = _camera.GrabFrame();
                    if (bmp is null)
                    {
                        await Task.Delay(120);
                        continue;
                    }

                    sum += _camera.LastFrameLumaMean;
                    okFrames++;
                    await Task.Delay(120);
                }

                double avg = okFrames > 0 ? sum / okFrames : -1;
                LogLine($"[probe] idx={idx}, frames={okFrames}, avgLuma={avg:F1}");
                if (avg > bestScore)
                {
                    bestScore = avg;
                    bestIndex = idx;
                }
            }

            StopCamera();
            LogLine($"[probe] 推奨 index={bestIndex}, score={bestScore:F1}");
        }
        finally
        {
            _btnProbe.Enabled = true;
            _btnStart.Enabled = true;
        }
    }

    private bool TryGetMappedIndex(string cameraName, out int index)
    {
        var match = _lastScannedCameras.FirstOrDefault(c =>
            string.Equals(c.Name, cameraName, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            index = -1;
            return false;
        }

        index = match.Index;
        return true;
    }

    private void BtnStop_Click(object? sender, EventArgs e)
    {
        StopCamera();
        LogLine("カメラを停止しました。/ Camera stopped.");
    }

    private void BtnScreenshot_Click(object? sender, EventArgs e)
    {
        if (_pictureBox.Image is null)
        {
            LogLine("フレームがありません / No frame to save.");
            return;
        }

        try
        {
            Directory.CreateDirectory(_captureDir);
            string ts   = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string path = Path.Combine(_captureDir, $"uv_capture_{ts}.png");
            _pictureBox.Image.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            LogLine($"保存しました / Screenshot saved: {path}");
        }
        catch (Exception ex)
        {
            LogLine($"保存エラー / Save error: {ex.Message}");
        }
    }

    // -----------------------------------------------------------------------
    // Frame timer
    // -----------------------------------------------------------------------
    private void Timer_Tick(object? sender, EventArgs e)
    {
        var bmp = _camera.GrabFrame();
        if (bmp is null)
        {
            _frameFailCount++;
            bool isNoFrameFromMediaReader = _camera.LastGrabDiagnostics.Contains("no SoftwareBitmap/Surface", StringComparison.OrdinalIgnoreCase);
            if (!isNoFrameFromMediaReader && (_frameFailCount == 10 || _frameFailCount % 120 == 0))
            {
                LogLine($"フレームの読み取りに失敗しました。/ Frame read failed. ({_frameFailCount})");
                LogLine($"  [grab] {_camera.LastGrabDiagnostics}");
                if (_camera.IsOpened)
                    LogLine($"  [grab] {_camera.GetCurrentCaptureInfo()}");
            }
            if (!isNoFrameFromMediaReader && _frameFailCount >= 30)
            {
                LogLine("フレーム取得が継続的に失敗したため停止します。/ Stopping after repeated frame failures.");
                StopCamera();
            }
            return;
        }

        if ((_frameCount % 30) == 0)
            LogLine($"  [grab] {_camera.LastGrabDiagnostics}");

        if (_frameFailCount > 0)
        {
            LogLine("フレーム取得が復帰しました。/ Frame capture recovered.");
            _frameFailCount = 0;
        }

        var old = _pictureBox.Image;
        _pictureBox.Image = bmp;
        _frameCount++;
        old?.Dispose();
    }

    private void StatsTimer_Tick(object? sender, EventArgs e)
    {
        if (!_camera.IsOpened)
            return;

        LogLine($"  [stat] frame/s={_frameCount}, lumaMean={_camera.LastFrameLumaMean:F1}");
        _frameCount = 0;
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------
    private void StopCamera()
    {
        _timer.Stop();
        _statsTimer.Stop();
        _camera.Close();
        _cameraCtrlBox.Enabled = false;
        _btnStart.Enabled      = true;
        _btnStop.Enabled       = false;
        _btnScreenshot.Enabled = false;
    }

    private void LogLine(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _log.AppendText(line + Environment.NewLine);
        _log.ScrollToCaret();
    }

    private void ApplyPreviewFps()
    {
        int fps = (int)_numScanFps.Value;
        _timer.Interval = Math.Max(1, (int)Math.Round(1000.0 / fps));
    }

    private void SyncCameraControlsFromDevice()
    {
        _syncingControls = true;
        try
        {
            SyncTrackBar(VideoCaptureProperties.Brightness, _trkBrightness, _lblBrightnessV);
            SyncTrackBar(VideoCaptureProperties.Gain, _trkGain, _lblGainV);
            SyncTrackBar(VideoCaptureProperties.Exposure, _trkExposure, _lblExposureV);
            var autoExp = _camera.GetProperty(VideoCaptureProperties.AutoExposure);
            _lblAutoExposureV.Text = double.IsNaN(autoExp) ? "N/A" : autoExp.ToString("F2");
        }
        finally
        {
            _syncingControls = false;
        }
    }

    private void SyncTrackBar(VideoCaptureProperties property, TrackBar trackBar, Label label)
    {
        double value = _camera.GetProperty(property);
        if (double.IsNaN(value))
        {
            label.Text = "N/A";
            return;
        }

        int clamped = Math.Max(trackBar.Minimum, Math.Min(trackBar.Maximum, (int)Math.Round(value)));
        trackBar.Value = clamped;
        label.Text = value.ToString("F1");
    }

    private void SetCameraPropertyFromTrackBar(VideoCaptureProperties property, TrackBar trackBar, Label label, string name)
    {
        if (_syncingControls)
            return;

        double requested = trackBar.Value;
        bool ok = _camera.SetProperty(property, requested, out double actual);
        label.Text = double.IsNaN(actual) ? "N/A" : actual.ToString("F1");
        LogLine($"  [ctrl] {name}: req={requested:F1}, actual={actual:F1}, ok={ok}");
        if (property == VideoCaptureProperties.Exposure)
        {
            var autoExp = _camera.GetProperty(VideoCaptureProperties.AutoExposure);
            _lblAutoExposureV.Text = double.IsNaN(autoExp) ? "N/A" : autoExp.ToString("F2");
            LogLine($"  [ctrl] AutoExposure now={_lblAutoExposureV.Text}");
        }
    }

    private void ChkManualExposure_CheckedChanged(object? sender, EventArgs e)
    {
        if (_syncingControls || !_camera.IsOpened)
            return;

        bool manual = _chkManualExposure.Checked;
        bool ok = _camera.SetAutoExposure(manual, out double actual);
        _lblAutoExposureV.Text = double.IsNaN(actual) ? "N/A" : actual.ToString("F2");
        LogLine($"  [ctrl] ManualExposure={manual}, AutoExposure={_lblAutoExposureV.Text}, ok={ok}");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _camera.Dispose();
            _timer.Dispose();
            _statsTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
