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
    private readonly ComboBox     _cboIndex       = new() { Width = 80,  DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label        _lblIndex       = new() { Text = "Camera Index:", AutoSize = true };
    private readonly Button       _btnStart       = new() { Text = "開始 / Start",            Width = 110, Height = 30 };
    private readonly Button       _btnStop        = new() { Text = "停止 / Stop",             Width = 110, Height = 30, Enabled = false };
    private readonly Button       _btnScreenshot  = new() { Text = "撮影 / Screenshot",       Width = 130, Height = 30, Enabled = false };
    private readonly PictureBox   _pictureBox     = new() { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
    private readonly RichTextBox  _log            = new() { ReadOnly = true, BackColor = Color.Black, ForeColor = Color.LimeGreen, Font = new Font("Consolas", 9f) };

    // -----------------------------------------------------------------------
    // State
    // -----------------------------------------------------------------------
    private readonly CameraHelper         _camera    = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 33 }; // ~30 fps
    private readonly string               _captureDir = "captures";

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

        // Default camera index list 0-9
        for (int i = 0; i <= 9; i++)
            _cboIndex.Items.Add(i);
        _cboIndex.SelectedIndex = 0;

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
        foreach (Control c in new Control[] { _btnScan, _lblIndex, _cboIndex, _btnStart, _btnStop, _btnScreenshot })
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
        splitter.Panel2.Controls.Add(_log);

        _pictureBox.Dock = DockStyle.Fill;
        _log.Dock        = DockStyle.Fill;

        Controls.Add(splitter);
        Controls.Add(toolbar);   // Add after splitter so toolbar is on top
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
        _timer.Tick          += Timer_Tick;
        FormClosing          += (_, _) => StopCamera();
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
            var cameras = CameraHelper.ScanCameras();
            Invoke(() =>
            {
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

    private void BtnStart_Click(object? sender, EventArgs e)
    {
        int index = (int)_cboIndex.SelectedItem!;
        LogLine($"カメラ {index} を開いています... / Opening camera {index}...");
        try
        {
            _camera.Open(index, 1280, 720);
            _timer.Start();
            _btnStart.Enabled      = false;
            _btnStop.Enabled       = true;
            _btnScreenshot.Enabled = true;
            LogLine($"カメラ {index} を開きました。/ Camera {index} opened.");
        }
        catch (InvalidOperationException ex)
        {
            LogLine($"エラー: {ex.Message}");
        }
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
            LogLine("フレームの読み取りに失敗しました。/ Frame read failed.");
            StopCamera();
            return;
        }

        var old = _pictureBox.Image;
        _pictureBox.Image = bmp;
        old?.Dispose();
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------
    private void StopCamera()
    {
        _timer.Stop();
        _camera.Close();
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _camera.Dispose();
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }
}
