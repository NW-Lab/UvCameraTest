# UvCameraTest

UVlook miniというカメラがWindowsで使用できるか試してみます。

## デバイスについて / About the device

**URGAZE UVLOOK mini** (型号 UVM-01) は USB Type-C 接続の UV（紫外線）検出カメラです。  
モバイルフォン向けに設計されており、**標準 UVC カメラではない可能性があります**。  
Windows では「デバイスマネージャー」に表示されるデバイスクラスが通常のウェブカメラと異なる場合があります。

> **The UVLOOK mini is a USB-C UV camera designed for smartphones. It may NOT
> appear as a standard UVC (USB Video Class) device on Windows.**

---

## UVカメラと通常カメラの違い / UV camera vs normal camera

### 1) 見えている情報が違う

- **通常カメラ（可視光）**: 人の目に近い色・明るさを撮影します。
- **UVカメラ（紫外線）**: 紫外線に対する**反射・吸収・蛍光**の違いを強調します。

そのため、可視光では目立ちにくい以下が見えやすくなる場合があります。

- 微細なキズや擦れ
- コーティングむら
- 汚れ・残渣・異物
- 材質差や劣化の兆候

### 2) 形状確認での使い分け

- **通常カメラ**は色や印字、全体外観の確認に向いています。
- **UVカメラ**は表面状態の差（反応差）を強調し、欠陥検出の補助に向いています。

注意: UVカメラ単体の1枚画像だけで厳密な3D形状を直接復元するわけではありません。
ただし、照明条件を工夫すると、凹凸や傷の見え方を強調できます。

### 3) 表面形状確認での実運用ポイント

1. **照明を固定する**
	- UV-A（例: 365nm 付近）光源を一定角度で当てます。
2. **環境光を減らす**
	- 可視光の影響を減らすため、暗めの環境で撮影します。
3. **比較撮影する**
	- 正常品と対象品を同条件で撮影し、見え方の差を比較します。
4. **可視光画像も保存する**
	- UV画像と可視光画像をペアで保存すると、原因切り分けしやすくなります。
5. **安全対策を行う**
	- UV照射時は保護具を使用し、取り扱い説明に従ってください。

### 4) このリポジトリでの位置づけ

このコードは、まず「WindowsからUVlook miniを開けるか」を検証するためのものです。
表面形状確認に使う場合は、以下を先に固めると再現性が上がります。

- 光源の種類・角度・距離
- ワークとカメラの固定方法
- 露光/ゲインなど撮像条件
- 保存形式と命名ルール（比較しやすい運用）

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
