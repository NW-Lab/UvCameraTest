# UvCameraTest

UVlook miniというカメラがWindowsで使用できるか試してみます。

## 概要 / Overview

[UVlook mini](https://www.amazon.co.jp/dp/B0D5FQHXDD) は USB 接続の UV（紫外線）カメラです。  
このリポジトリでは、Windows 環境で UVlook mini が正常に動作するかを検証するための Python スクリプトを提供します。

## 必要環境 / Requirements

- Windows 10 / 11
- Python 3.8 以上
- UVlook mini カメラ（USB 接続）

### Python パッケージ

```
pip install -r requirements.txt
```

## 使い方 / Usage

1. UVlook mini を USB ポートに接続します。
2. 以下のコマンドでカメラテストスクリプトを実行します。

```bash
python uv_camera_test.py
```

3. カメラ映像がウィンドウに表示されます。  
   - `s` キーを押すとスクリーンショットを保存します。  
   - `q` キーまたは `ESC` キーを押すと終了します。

### オプション

```
python uv_camera_test.py --help

  --camera-index  使用するカメラのインデックス番号 (デフォルト: 0)
  --width         キャプチャ幅 (デフォルト: 1280)
  --height        キャプチャ高さ (デフォルト: 720)
  --output        スクリーンショットの保存先ディレクトリ (デフォルト: captures)
```

## ライセンス / License

MIT
