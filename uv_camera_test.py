"""
UVlook mini camera test script for Windows.
UVlook mini カメラの動作確認スクリプト（Windows 向け）。

NOTE: The UVLOOK mini (model UVM-01) is a USB-C device designed primarily for
mobile phones. It may NOT appear as a standard UVC camera on Windows. If the
script reports that no camera was found, run `python enumerate_usb.py` first to
check how Windows recognises the device.

Usage:
    python uv_camera_test.py [--camera-index N] [--width W] [--height H] [--output DIR]
    python uv_camera_test.py --scan      # scan indices 0-9 and exit

Press 's' to save a screenshot, 'q' or ESC to quit.
"""

import argparse
import datetime
import os
import sys

import cv2


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="UVlook mini camera test for Windows"
    )
    parser.add_argument(
        "--camera-index",
        type=int,
        default=0,
        help="Camera device index (default: 0)",
    )
    parser.add_argument(
        "--width",
        type=int,
        default=1280,
        help="Capture width in pixels (default: 1280)",
    )
    parser.add_argument(
        "--height",
        type=int,
        default=720,
        help="Capture height in pixels (default: 720)",
    )
    parser.add_argument(
        "--output",
        type=str,
        default="captures",
        help="Directory for saved screenshots (default: captures)",
    )
    parser.add_argument(
        "--scan",
        action="store_true",
        help="Scan camera indices 0-9, print results, then exit",
    )
    return parser.parse_args()


def scan_cameras(max_index: int = 9) -> list[dict]:
    """Try every camera index from 0 to max_index and return info for each."""
    found = []
    for idx in range(max_index + 1):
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


def open_camera(index: int, width: int, height: int) -> cv2.VideoCapture:
    """Open the camera and configure resolution."""
    cap = cv2.VideoCapture(index, cv2.CAP_DSHOW)
    if not cap.isOpened():
        # Fallback: try without specifying backend
        cap = cv2.VideoCapture(index)
    if not cap.isOpened():
        raise RuntimeError(
            f"Cannot open camera at index {index}.\n"
            "  - UVlook mini は UVC カメラではない可能性があります。\n"
            "  - The UVLOOK mini may not expose a UVC interface on Windows.\n"
            "  - Run `python enumerate_usb.py` to inspect the USB device and "
            "available camera indices.\n"
            "  - Check Device Manager to see how Windows recognises the device."
        )
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
    return cap


def save_screenshot(frame: cv2.typing.MatLike, output_dir: str) -> str:
    """Save a frame as a PNG file and return the file path."""
    os.makedirs(output_dir, exist_ok=True)
    timestamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    filename = os.path.join(output_dir, f"uv_capture_{timestamp}.png")
    cv2.imwrite(filename, frame)
    return filename


def print_camera_info(cap: cv2.VideoCapture) -> None:
    """Print basic camera properties."""
    width = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
    height = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    fps = cap.get(cv2.CAP_PROP_FPS)
    print(f"Camera opened successfully: {width}x{height} @ {fps:.1f} fps")


def run(args: argparse.Namespace) -> int:
    """Main loop – display camera feed and handle key events."""
    if args.scan:
        print("Scanning camera indices 0-9 ...")
        cameras = scan_cameras()
        if cameras:
            for cam in cameras:
                print(
                    f"  Index {cam['index']}: "
                    f"{cam['width']}x{cam['height']} @ {cam['fps']:.0f} fps "
                    f"[{cam['backend']}]"
                )
            print(f"\n{len(cameras)} camera(s) found.")
        else:
            print(
                "  UVC カメラが見つかりませんでした。\n"
                "  No UVC cameras found.\n"
                "  Run `python enumerate_usb.py` for detailed USB diagnostics."
            )
        return 0 if cameras else 1

    print(f"Opening camera index {args.camera_index} ...")
    try:
        cap = open_camera(args.camera_index, args.width, args.height)
    except RuntimeError as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 1

    print_camera_info(cap)
    print("Press 's' to save a screenshot, 'q' or ESC to quit.")

    window_name = "UVlook mini - UV Camera Test"
    cv2.namedWindow(window_name, cv2.WINDOW_NORMAL)

    try:
        while True:
            ret, frame = cap.read()
            if not ret:
                print("Failed to read frame from camera.", file=sys.stderr)
                break

            cv2.imshow(window_name, frame)

            key = cv2.waitKey(1) & 0xFF
            if key in (ord("q"), 27):  # 'q' or ESC
                print("Quitting.")
                break
            if key == ord("s"):
                path = save_screenshot(frame, args.output)
                print(f"Screenshot saved: {path}")
    finally:
        cap.release()
        cv2.destroyAllWindows()

    return 0


if __name__ == "__main__":
    sys.exit(run(parse_args()))
