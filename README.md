# UvCameraTest

UVlook miniというカメラがWindowsで使用できるか試してみます。

## デバイスについて / About the device

**URGAZE UVLOOK mini** (型号 UVM-01) は USB Type-C 接続の UV（紫外線）検出カメラです。  
モバイルフォン向けに設計されており、**標準 UVC カメラではない可能性があります**。  
Windows では「デバイスマネージャー」に表示されるデバイスクラスが通常のウェブカメラと異なる場合があります。

> **The UVLOOK mini is a USB-C UV camera designed for smartphones. It may NOT
> appear as a standard UVC (USB Video Class) device on Windows.**

---

## C# アプリ（Windows Forms） / C# Application — `src/UvCameraTest/`

Visual Studio 2022 以降（.NET 9）向けの WinForms アプリです。

### 必要環境 / Requirements

- Windows 10 / 11
- [.NET 9 Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) または .NET 9 SDK
- Visual Studio 2022 以降 (または `dotnet` CLI)
- UVlook mini カメラ（USB-C で接続）

### ビルドと実行 / Build & Run

```bash
dotnet build src/UvCameraTest/UvCameraTest.csproj
dotnet run --project src/UvCameraTest/UvCameraTest.csproj
```

Visual Studio の場合は `UvCameraTest.slnx` を開いてください。

### 機能 / Features

| ボタン | 動作 |
|---|---|
| スキャン / Scan | USB デバイス一覧表示 & カメラインデックス 0〜9 をスキャン |
| 開始 / Start | 選択したインデックスのカメラを開いてプレビュー開始 |
| 停止 / Stop | カメラを閉じる |
| 撮影 / Screenshot | 現在のフレームを `captures/` フォルダに PNG で保存 |

### UVC として認識されない場合 / If not recognised as UVC

1. **スキャン**ボタンを押してログを確認してください。
2. **デバイスマネージャー**を開き、UVLOOK mini がどのカテゴリに表示されるか確認してください。
3. メーカーのアプリ（スマートフォン向け）をご確認ください。

---

## Python スクリプト（補助ツール） / Python scripts

```bash
pip install -r requirements.txt

# USB デバイス診断
python enumerate_usb.py

# UVC カメラテスト
python uv_camera_test.py --scan
python uv_camera_test.py --camera-index 0
```

---

## ライセンス / License

MIT
