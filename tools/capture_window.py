"""DPI-aware window screenshot helper for PixWright QA.

Usage:
  python capture_window.py --out shot.png [--title "PixWright"] [--process PixWright] [--list]
"""
from __future__ import annotations

import argparse
import ctypes
import ctypes.wintypes as wt
import sys
import time
from pathlib import Path

from PIL import Image, ImageGrab

# Make this process DPI aware before reading any window geometry (see project memory note).
try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    try:
        ctypes.windll.shcore.SetProcessDpiAwareness(1)
    except Exception:
        ctypes.windll.user32.SetProcessDPIAware()

user32 = ctypes.windll.user32
dwmapi = ctypes.windll.dwmapi
kernel32 = ctypes.windll.kernel32

EnumWindowsProc = ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
DWMWA_EXTENDED_FRAME_BOUNDS = 9

PROCESS_QUERY_LIMITED_INFORMATION = 0x1000


def get_process_name(pid: int) -> str:
    handle = kernel32.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
    if not handle:
        return ""
    try:
        buf = ctypes.create_unicode_buffer(1024)
        size = wt.DWORD(1024)
        if kernel32.QueryFullProcessImageNameW(handle, 0, buf, ctypes.byref(size)):
            return Path(buf.value).name
        return ""
    finally:
        kernel32.CloseHandle(handle)


def list_windows() -> list[dict]:
    windows = []

    def callback(hwnd, _):
        if not user32.IsWindowVisible(hwnd):
            return True
        length = user32.GetWindowTextLengthW(hwnd)
        if length == 0:
            return True
        buf = ctypes.create_unicode_buffer(length + 1)
        user32.GetWindowTextW(hwnd, buf, length + 1)
        pid = wt.DWORD(0)
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
        rect = get_window_rect(hwnd)
        if rect[2] - rect[0] < 40 or rect[3] - rect[1] < 40:
            return True
        windows.append({
            "hwnd": hwnd,
            "title": buf.value,
            "pid": pid.value,
            "process": get_process_name(pid.value),
            "rect": rect,
        })
        return True

    user32.EnumWindows(EnumWindowsProc(callback), 0)
    return windows


def get_window_rect(hwnd: int) -> tuple[int, int, int, int]:
    rect = wt.RECT()
    try:
        hr = dwmapi.DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, ctypes.byref(rect), ctypes.sizeof(rect))
    except Exception:
        hr = -1
    if hr != 0:
        user32.GetWindowRect(hwnd, ctypes.byref(rect))
    return (rect.left, rect.top, rect.right, rect.bottom)


def find_window(title_substr: str | None, process: str | None) -> dict | None:
    candidates = list_windows()
    if title_substr:
        candidates = [w for w in candidates if title_substr.lower() in w["title"].lower()]
    if process:
        candidates = [w for w in candidates if w["process"].lower() == process.lower()]
    if not candidates:
        return None
    # Prefer the largest matching window (main window over tooltips/popups).
    candidates.sort(key=lambda w: (w["rect"][2] - w["rect"][0]) * (w["rect"][3] - w["rect"][1]), reverse=True)
    return candidates[0]


gdi32 = ctypes.windll.gdi32

# Explicit 64-bit-safe prototypes for GDI/USER32 calls used by PrintWindow capture.
HANDLE = ctypes.c_void_p
user32.GetWindowRect.argtypes = [HANDLE, ctypes.POINTER(wt.RECT)]
user32.GetWindowRect.restype = wt.BOOL
user32.GetWindowDC.argtypes = [HANDLE]
user32.GetWindowDC.restype = HANDLE
user32.ReleaseDC.argtypes = [HANDLE, HANDLE]
user32.ReleaseDC.restype = ctypes.c_int
user32.PrintWindow.argtypes = [HANDLE, HANDLE, wt.UINT]
user32.PrintWindow.restype = wt.BOOL
gdi32.CreateCompatibleDC.argtypes = [HANDLE]
gdi32.CreateCompatibleDC.restype = HANDLE
gdi32.CreateCompatibleBitmap.argtypes = [HANDLE, ctypes.c_int, ctypes.c_int]
gdi32.CreateCompatibleBitmap.restype = HANDLE
gdi32.SelectObject.argtypes = [HANDLE, HANDLE]
gdi32.SelectObject.restype = HANDLE
gdi32.GetDIBits.argtypes = [HANDLE, HANDLE, wt.UINT, wt.UINT, ctypes.c_void_p, ctypes.c_void_p, wt.UINT]
gdi32.GetDIBits.restype = ctypes.c_int
gdi32.DeleteObject.argtypes = [HANDLE]
gdi32.DeleteObject.restype = wt.BOOL
gdi32.DeleteDC.argtypes = [HANDLE]
gdi32.DeleteDC.restype = wt.BOOL


def capture_printwindow(hwnd: int) -> Image.Image | None:
    """Capture a window's content directly with PrintWindow (works when occluded)."""
    rect = wt.RECT()
    user32.GetWindowRect(HANDLE(hwnd), ctypes.byref(rect))
    w, h = rect.right - rect.left, rect.bottom - rect.top
    if w <= 0 or h <= 0:
        return None
    hwnd_h = HANDLE(hwnd)
    hwnd_dc = user32.GetWindowDC(hwnd_h)
    if not hwnd_dc:
        return None
    mem_dc = gdi32.CreateCompatibleDC(hwnd_dc)
    bmp = gdi32.CreateCompatibleBitmap(hwnd_dc, w, h)
    old = gdi32.SelectObject(mem_dc, bmp)
    try:
        ok = user32.PrintWindow(hwnd_h, mem_dc, 2)  # PW_RENDERFULLCONTENT
        if not ok:
            ok = user32.PrintWindow(hwnd_h, mem_dc, 0)
        if not ok:
            return None

        class BITMAPINFOHEADER(ctypes.Structure):
            _fields_ = [
                ("biSize", wt.DWORD), ("biWidth", wt.LONG), ("biHeight", wt.LONG),
                ("biPlanes", wt.WORD), ("biBitCount", wt.WORD), ("biCompression", wt.DWORD),
                ("biSizeImage", wt.DWORD), ("biXPelsPerMeter", wt.LONG), ("biYPelsPerMeter", wt.LONG),
                ("biClrUsed", wt.DWORD), ("biClrImportant", wt.DWORD),
            ]

        bih = BITMAPINFOHEADER()
        bih.biSize = ctypes.sizeof(BITMAPINFOHEADER)
        bih.biWidth = w
        bih.biHeight = -h  # top-down
        bih.biPlanes = 1
        bih.biBitCount = 32
        bih.biCompression = 0
        buf = ctypes.create_string_buffer(w * h * 4)
        lines = gdi32.GetDIBits(mem_dc, bmp, 0, h, buf, ctypes.byref(bih), 0)
        if lines == 0:
            return None
        return Image.frombuffer("RGB", (w, h), buf, "raw", "BGRX", 0, 1).copy()
    finally:
        gdi32.SelectObject(mem_dc, old)
        gdi32.DeleteObject(bmp)
        gdi32.DeleteDC(mem_dc)
        user32.ReleaseDC(hwnd_h, hwnd_dc)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--out")
    parser.add_argument("--title", default=None)
    parser.add_argument("--process", default=None)
    parser.add_argument("--list", action="store_true")
    parser.add_argument("--hwnd", type=int, default=None)
    parser.add_argument("--method", choices=["printwindow", "screen"], default="printwindow")
    parser.add_argument("--padding", type=int, default=0)
    args = parser.parse_args()

    if args.list:
        for w in list_windows():
            r = w["rect"]
            print(f"{w['pid']:6d} {w['process']:28s} {r[2]-r[0]:4d}x{r[3]-r[1]:<4d} [{r[0]},{r[1]}] hwnd={w['hwnd']} title={w['title']!r}")
        return 0

    if not args.out:
        parser.error("--out is required unless --list is used")

    if args.hwnd:
        window = {"hwnd": args.hwnd, "rect": get_window_rect(args.hwnd), "title": ""}
    else:
        window = find_window(args.title, args.process)

    if window is None:
        print("Window not found. Open windows:", file=sys.stderr)
        for w in list_windows():
            print(f"  {w['process']}: {w['title']!r} {w['rect']}", file=sys.stderr)
        return 2

    hwnd = window["hwnd"]
    SW_RESTORE = 9
    if user32.IsIconic(hwnd):
        user32.ShowWindow(hwnd, SW_RESTORE)

    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    img = None
    if args.method == "printwindow":
        img = capture_printwindow(hwnd)
        if img is None:
            args.method = "screen"

    if img is None:
        # Bring the target window to the foreground even when other apps are open.
        HWND_TOPMOST = -1
        HWND_NOTOPMOST = -2
        SWP_NOSIZE = 0x0001
        SWP_NOMOVE = 0x0002
        SWP_SHOWWINDOW = 0x0040
        user32.SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_SHOWWINDOW)
        user32.SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_SHOWWINDOW)
        user32.SetForegroundWindow(hwnd)
        time.sleep(0.4)
        left, top, right, bottom = window["rect"]
        img = ImageGrab.grab(bbox=(left, top, right, bottom), all_screens=True)

    if args.padding > 0:
        padded = Image.new("RGB", (img.width + args.padding * 2, img.height + args.padding * 2), (238, 240, 248))
        padded.paste(img, (args.padding, args.padding))
        img = padded

    img.save(out)
    print(f"Captured {window.get('title', args.hwnd)} -> {out} ({img.width}x{img.height}) method={args.method}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
