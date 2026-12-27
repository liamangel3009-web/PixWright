"""Real OLE drag-and-drop test: drag a file from Windows Explorer onto the running PixWright window."""
from __future__ import annotations

import ctypes
import ctypes.wintypes as wt
import json
import os
import shutil
import subprocess
import sys
import time
import traceback
from pathlib import Path

import uiautomation as auto

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))
from capture_window import capture_printwindow, list_windows  # noqa: E402

try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    ctypes.windll.user32.SetProcessDPIAware()

EXE = ROOT / "src" / "PixWright" / "bin" / "Debug" / "net8.0-windows10.0.19041.0" / "win-x64" / "PixWright.exe"
DOTNET_ROOT = Path(r"C:\Users\matja\.dotnet8")
ART = ROOT / "test-artifacts" / "ole-drop"
DATA = ART / "data"
SAMPLES = ROOT / "samples"
SAMPLE = SAMPLES / "alpine_sunrise.jpg"

u32 = ctypes.windll.user32
u32.SetWindowPos.argtypes = [wt.HWND, wt.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wt.UINT]
u32.SetWindowPos.restype = wt.BOOL
u32.GetSystemMetrics.argtypes = [ctypes.c_int]
u32.GetSystemMetrics.restype = ctypes.c_int

auto.SetGlobalSearchTimeout(3.0)
RESULTS: list[dict] = []


class Failure(Exception):
    pass


def check(cond: bool, msg: str) -> None:
    if not cond:
        raise Failure(msg)


def wait_for(fn, timeout: float, desc: str, interval=0.15):
    end = time.time() + timeout
    last = None
    while time.time() < end:
        try:
            v = fn()
            if v:
                return v
        except Exception as exc:
            last = exc
        time.sleep(interval)
    raise Failure(f"Timed out waiting for {desc}" + (f" ({last})" if last else ""))


def move_abs(x: int, y: int) -> None:
    sw = u32.GetSystemMetrics(0)
    sh = u32.GetSystemMetrics(1)
    dx = int(x * 65535 / (sw - 1))
    dy = int(y * 65535 / (sh - 1))
    u32.mouse_event(0x0001 | 0x8000, dx, dy, 0, 0)


def force_foreground(hwnd: int) -> None:
    u32.ShowWindow(hwnd, 9)  # SW_RESTORE
    # Tap Alt to release the foreground lock, then bring the window to the top.
    u32.keybd_event(0x12, 0, 0, 0)
    u32.keybd_event(0x12, 0, 0x0002, 0)
    try:
        u32.SwitchToThisWindow(hwnd, True)
    except Exception:
        pass
    u32.BringWindowToTop(hwnd)
    u32.SetForegroundWindow(hwnd)
    time.sleep(0.45)


def z_order_info(qp_hwnd: int, exp_hwnd: int) -> str:
    ws = list_windows()
    names = []
    for w in ws:
        tag = w["process"]
        if w["hwnd"] == qp_hwnd:
            tag = "PIXWRIGHT"
        elif w["hwnd"] == exp_hwnd:
            tag = "EXPLORER"
        names.append(tag)
    return " > ".join(names[:8])


def drag(src: tuple[int, int], dst: tuple[int, int]) -> None:
    move_abs(*src)
    time.sleep(0.4)
    u32.mouse_event(0x0002, 0, 0, 0, 0)  # left down
    time.sleep(0.25)
    steps = 55
    for i in range(1, steps + 1):
        t = i / steps
        t2 = t * t * (3 - 2 * t)
        x = int(src[0] + (dst[0] - src[0]) * t2)
        y = int(src[1] + (dst[1] - src[1]) * t2)
        move_abs(x, y)
        time.sleep(0.02)
    time.sleep(0.5)
    move_abs(*dst)
    time.sleep(0.35)
    u32.mouse_event(0x0004, 0, 0, 0, 0)  # left up


def summary(main) -> str:
    t = main.TextControl(AutomationId="QueueSummaryText")
    return t.Name if t.Exists(0) else ""


def footer(main) -> str:
    return main.TextControl(AutomationId="FooterStatusText").Name


def main() -> int:
    subprocess.run(["taskkill", "/IM", "PixWright.exe", "/F"], capture_output=True)
    if ART.exists():
        shutil.rmtree(ART)
    DATA.mkdir(parents=True, exist_ok=True)
    (DATA / "settings.json").write_text(json.dumps({
        "theme": "Light", "adConsent": "Granted", "adConsentTimestampUtc": "2026-12-25T00:00:00Z",
        "adConsentRegion": "SI", "developmentSimulationEnabled": False,
    }), encoding="utf-8")

    # Close any previously opened samples Explorer window so we start fresh.
    old = auto.WindowControl(searchDepth=1, SubName="PixWright\\samples")
    if old.Exists(0):
        try:
            old.GetWindowPattern().Close()
            time.sleep(0.6)
        except Exception:
            pass

    env = os.environ.copy()
    env["DOTNET_ROOT"] = str(DOTNET_ROOT)
    env["PIXWRIGHT_DATA_DIR"] = str(DATA)
    proc = subprocess.Popen([str(EXE)], env=env, cwd=str(EXE.parent))
    qp = auto.WindowControl(searchDepth=1, SubName="Image Converter")
    qp_hwnd = 0
    exp_hwnd = 0
    try:
        wait_for(lambda: qp.Exists(0) and proc.poll() is None, 20, "PixWright window")
        time.sleep(1.2)
        qp_hwnd = qp.NativeWindowHandle
        force_foreground(qp_hwnd)

        subprocess.Popen(["explorer.exe", f"/select,{SAMPLE}"])
        exp = wait_for(lambda: auto.WindowControl(searchDepth=1, SubName="PixWright\\samples") if auto.WindowControl(searchDepth=1, SubName="PixWright\\samples").Exists(0) else None,
                       12, "Explorer samples window")
        time.sleep(1.0)
        exp_hwnd = exp.NativeWindowHandle
        # Keep Explorer on the left; PixWright remains visible on the right.
        u32.SetWindowPos(exp_hwnd, 0, 20, 40, 700, 860, 0x0004 | 0x0040)  # NOZORDER | SHOWWINDOW
        time.sleep(0.5)
        force_foreground(exp_hwnd)
        order = z_order_info(qp_hwnd, exp_hwnd)
        print("z-order:", order, flush=True)

        item = exp.ListItemControl(Name="alpine_sunrise.jpg")
        check(item.Exists(0), "alpine_sunrise.jpg not visible in Explorer")
        r = item.BoundingRectangle
        src = ((r.left + r.right) // 2, (r.top + r.bottom) // 2)
        label = qp.TextControl(Name="Drop your images here")
        qr = label.BoundingRectangle
        dst = (max(qr.left + 220, 800), qr.top + 16)
        print(f"drag src={src} dst={dst} explorer_item={r} qp_label={qr}", flush=True)

        drag(src, dst)
        wait_for(lambda: "1 image" in summary(qp) and "Added 1 image" in footer(qp), 20, "file added via OLE drag-and-drop")
        q = qp.ListControl(AutomationId="QueueList")
        texts = " ".join(" ".join(c.Name or "" for c in it.GetChildren()) for it in q.GetChildren())
        check("alpine_sunrise.jpg" in texts, "Dropped file missing from queue")
        img = capture_printwindow(qp_hwnd)
        if img:
            img.save(ART / "ole_drop_result.png")
        RESULTS.append({"name": "Real OLE drag from Explorer", "passed": True, "detail": f"alpine_sunrise.jpg added; {footer(qp)}"})
        print(f"PASS OLE drag-and-drop -> {footer(qp)}", flush=True)

        # Cleanup Explorer window we opened (do not kill explorer.exe).
        try:
            exp.GetWindowPattern().Close()
        except Exception:
            pass
        try:
            qp.GetWindowPattern().Close()
        except Exception:
            pass
        end = time.time() + 4
        while time.time() < end and proc.poll() is None:
            time.sleep(0.2)
        if proc.poll() is None:
            proc.terminate()
        return 0
    except Exception:
        traceback.print_exc()
        if exp_hwnd:
            try:
                w = auto.WindowControl(searchDepth=1, SubName="PixWright\\samples")
                if w.Exists(0):
                    w.GetWindowPattern().Close()
            except Exception:
                pass
        try:
            proc.terminate()
        except Exception:
            pass
        return 1
    finally:
        (ART / "ole_drop_results.json").write_text(json.dumps(RESULTS, indent=2), encoding="utf-8")
        print(f"OLE drag results: {sum(1 for x in RESULTS if x['passed'])}/{len(RESULTS)} passed", flush=True)


if __name__ == "__main__":
    sys.exit(main())
