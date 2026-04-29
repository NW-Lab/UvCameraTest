# UvCameraTest

UVlook miniというカメラがWindowsで使用できるか試してみます。

## デバイスについて / About the device

**URGAZE UVLOOK mini** (型号 UVM-01) は USB Type-C 接続の UV（紫外線）検出カメラです。  
モバイルフォン向けに設計されており、**標準 UVC カメラではない可能性があります**。  
Windows では「デバイスマネージャー」に表示されるデバイスクラスが通常のウェブカメラと異なる場合があります。

> **The UVLOOK mini is a USB-C UV camera designed for smartphones. It may NOT
> appear as a standard UVC (USB Video Class) device on Windows.**

## 必要環境 / Requirements

- Windows 10 / 11
- Python 3.8 以上
- UVlook mini カメラ（USB-C で接続）

### Python パッケージ

```
pip install -r requirements.txt
```

## 診断ツール / Diagnostics first

カメラを接続したら、まず以下のコマンドで Windows がどのように認識しているかを確認してください。

```bash
python enumerate_usb.py
```

このスクリプトは：
1. 接続中の USB デバイス一覧を表示します（`pnputil` 使用）。
2. OpenCV でカメラインデックス 0〜9 をスキャンし、UVC として認識されているかを確認します。

## カメラテスト / Camera test

UVC カメラとして認識された場合は以下で映像を表示できます。

```bash
python uv_camera_test.py
```

カメラ映像がウィンドウに表示されます。
- `s` キーを押すとスクリーンショットを保存します。
- `q` キーまたは `ESC` キーを押すと終了します。

利用可能なカメラインデックスを調べたいときは `--scan` フラグを使います。

```bash
python uv_camera_test.py --scan
```

### オプション

```
python uv_camera_test.py --help

  --camera-index  使用するカメラのインデックス番号 (デフォルト: 0)
  --width         キャプチャ幅 (デフォルト: 1280)
  --height        キャプチャ高さ (デフォルト: 720)
  --output        スクリーンショットの保存先ディレクトリ (デフォルト: captures)
  --scan          カメラインデックス 0〜9 をスキャンして終了
```

## UVC として認識されない場合 / If not recognised as UVC

1. **デバイスマネージャー**を開き、UVLOOK mini がどのカテゴリに表示されるか確認してください。
2. メーカーのアプリ（スマートフォン向け）をご確認ください。
3. Windows 向けドライバーが存在するか URGAZE 公式サイトをご確認ください。

## ライセンス / License

MIT
