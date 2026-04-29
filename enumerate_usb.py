"""
USB device enumeration script for Windows.
Identifies how Windows recognises the UVLOOK mini when plugged in.
UVlook mini がWindows上でどのように認識されるかを調べます。

Usage (run as a normal user – no admin required):
    python enumerate_usb.py

Output:
  1. All USB devices visible to Windows (via pnputil / wmic)
  2. All camera indices 0-9 that OpenCV can open (UVC devices)
"""

import subprocess
import sys

import cv2


# ---------------------------------------------------------------------------
# 1. USB device list via pnputil (available on Windows 8+ without any deps)
# ---------------------------------------------------------------------------

def list_usb_devices_pnputil() -> list[str]:
    """Return raw lines from `pnputil /enum-devices /class USB /connected`."""
    try:
        result = subprocess.run(
            ["pnputil", "/enum-devices", "/class", "USB", "/connected"],
            capture_output=True,
            text=True,
            timeout=15,
        )
        return result.stdout.splitlines()
    except FileNotFoundError:
        return []
    except subprocess.TimeoutExpired:
        return []


def list_usb_devices_wmic() -> list[str]:
    """Fallback: use wmic to list USB devices (Windows 7+)."""
    try:
        result = subprocess.run(
            ["wmic", "path", "Win32_PnPEntity",
             "where", "DeviceID like 'USB%'",
             "get", "DeviceID,Name,Status"],
            capture_output=True,
            text=True,
            timeout=15,
        )
        return result.stdout.splitlines()
    except (FileNotFoundError, subprocess.TimeoutExpired):
        return []


def print_usb_devices() -> None:
    print("=" * 60)
    print("USB デバイス一覧 / Connected USB devices")
    print("=" * 60)

    lines = list_usb_devices_pnputil()
    if lines:
        print("[pnputil]")
        for line in lines:
            if line.strip():
                print(" ", line)
    else:
        lines = list_usb_devices_wmic()
        if lines:
            print("[wmic]")
            for line in lines:
                if line.strip():
                    print(" ", line)
        else:
            print("  (USB デバイスリストを取得できませんでした)")

    print()


# ---------------------------------------------------------------------------
# 2. Scan camera indices with OpenCV (UVC / DirectShow)
# ---------------------------------------------------------------------------

def scan_cameras(max_index: int = 9) -> list[dict]:
    """Try to open camera indices 0..max_index and return info for each."""
    found = []
    for idx in range(max_index + 1):
        # Try DirectShow first (Windows-native, preferred for UVC)
        cap = cv2.VideoCapture(idx, cv2.CAP_DSHOW)
        backend = "DirectShow"
        if not cap.isOpened():
            cap = cv2.VideoCapture(idx)
            backend = "default"
        if cap.isOpened():
            width = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
            height = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
            fps = cap.get(cv2.CAP_PROP_FPS)
            cap.release()
            found.append(
                {"index": idx, "width": width, "height": height,
                 "fps": fps, "backend": backend}
            )
    return found


def print_camera_scan() -> list[dict]:
    print("=" * 60)
    print("カメラスキャン / OpenCV camera scan (indices 0-9)")
    print("=" * 60)
    found = scan_cameras()
    if found:
        for cam in found:
            print(
                f"  Index {cam['index']}: "
                f"{cam['width']}x{cam['height']} @ {cam['fps']:.0f} fps "
                f"[{cam['backend']}]"
            )
    else:
        print("  UVC カメラが見つかりませんでした。")
        print("  UVlook mini は UVC カメラではない可能性があります。")
        print("  The UVLOOK mini may not expose a UVC video interface.")
        print("  Try using the manufacturer's app or check Device Manager.")
    print()
    return found


# ---------------------------------------------------------------------------
# 3. Main
# ---------------------------------------------------------------------------

def main() -> int:
    if sys.platform != "win32":
        print(
            "警告 / Warning: このスクリプトは Windows 向けです。",
            file=sys.stderr,
        )

    print_usb_devices()
    cameras = print_camera_scan()

    print("=" * 60)
    if cameras:
        print(f"✓ {len(cameras)} 個の UVC カメラが見つかりました。")
        print(f"  uv_camera_test.py --camera-index <index> で起動できます。")
    else:
        print("✗ UVC カメラが見つかりませんでした。")
        print("  UVLOOK mini は USB-C 接続のモバイル向けデバイスのため、")
        print("  Windows ではデバイスマネージャーで確認が必要です。")
    print("=" * 60)
    return 0 if cameras else 1


if __name__ == "__main__":
    sys.exit(main())
