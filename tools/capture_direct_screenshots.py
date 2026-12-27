"""Capture clean screenshots of the published Direct Edition (no ads, no Premium UI).

Uses the self-contained Release build with a pre-seeded settings file and --import so
only a few UI actions are needed. Paths are neutral (C:\\Users\\Public\\Documents\\...).
"""
from __future__ import annotations

import ctypes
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
from capture_window import capture_printwindow  # noqa: E402

try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    ctypes.windll.user32.SetProcessDPIAware()

u32 = ctypes.windll.user32
EXE = ROOT / "dist" / "PixWright" / "PixWright.exe"
SAMPLES_SRC = ROOT / "samples"
ART = ROOT / "test-artifacts" / "direct-shots"
DATA = ART / "data"
RAW = ROOT / "assets" / "screenshots" / "direct"
PUBLIC_SAMPLES = Path(r"C:\Users\Public\Documents\PixWright Samples")
PUBLIC_OUTPUT = Path(r"C:\Users\Public\Documents\PixWright Output")
SAMPLE_NAMES = ["alpine_sunrise.jpg", "coastal_dream.jpg", "desert_dusk.webp", "exif_portrait.jpg", "pixwright_badge.png"]
auto.SetGlobalSearchTimeout(3.5)


class Failure(Exception):
    pass


def check(cond: bool, msg: str) -> None:
    if not cond:
        raise Failure(msg)


def wait_for(fn, timeout: float, desc: str, interval=0.2):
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


def invoke_button(root, aid: str, timeout: float = 15.0) -> None:
    end = time.time() + timeout
    last = None
    while time.time() < end:
        try:
            control = root.ButtonControl(AutomationId=aid)
            if control.Exists(0) and control.IsEnabled:
                pattern = control.GetInvokePattern()
                if pattern is not None:
                    pattern.Invoke()
                    return
        except Exception as exc:
            last = exc
        time.sleep(0.25)
    raise Failure(f"Could not invoke button '{aid}'" + (f": {last}" if last else ""))


def select_radio(root, aid: str, timeout: float = 15.0) -> None:
    end = time.time() + timeout
    last = None
    while time.time() < end:
        try:
            control = root.RadioButtonControl(AutomationId=aid)
            if control.Exists(0):
                pattern = control.GetSelectionItemPattern()
                if pattern is not None:
                    pattern.Select()
                    return
        except Exception as exc:
            last = exc
        time.sleep(0.25)
    raise Failure(f"Could not select radio '{aid}'" + (f": {last}" if last else ""))


def shot(win, name: str) -> None:
    img = capture_printwindow(win.NativeWindowHandle)
    check(img is not None, f"Could not capture {name}")
    img.save(RAW / name)
    print(f"  captured {name} ({img.width}x{img.height})", flush=True)


def park_mouse(main) -> None:
    rect = main.BoundingRectangle
    u32.SetCursorPos(rect.left + 900, rect.top + 40)
    time.sleep(0.3)


def read_settings() -> dict:
    return json.loads((DATA / "settings.json").read_text(encoding="utf-8-sig"))


def main() -> int:
    subprocess.run(["taskkill", "/IM", "PixWright.exe", "/F"], capture_output=True)
    if ART.exists():
        shutil.rmtree(ART)
    DATA.mkdir(parents=True, exist_ok=True)
    RAW.mkdir(parents=True, exist_ok=True)

    for folder in (PUBLIC_SAMPLES, PUBLIC_OUTPUT):
        if folder.exists():
            shutil.rmtree(folder)
        folder.mkdir(parents=True, exist_ok=True)
    for name in SAMPLE_NAMES:
        shutil.copy2(SAMPLES_SRC / name, PUBLIC_SAMPLES / name)

    seed = {
        "schemaVersion": 1,
        "language": "en-US",
        "theme": "Light",
        "outputFolder": str(PUBLIC_OUTPUT),
        "defaultFormat": "Webp",
        "defaultQuality": 60,
        "defaultResize": "Custom",
        "resizeEnabled": True,
        "resizeMode": "Preset",
        "resizePreset": "Hd",
        "scalePercent": 100,
        "preserveAspectRatio": True,
        "allowUpscaling": False,
        "backgroundHex": "#FFFFFF",
        "adConsent": "Denied",
        "developmentSimulationEnabled": False,
    }
    (DATA / "settings.json").write_text(json.dumps(seed, indent=2), encoding="utf-8")

    env = os.environ.copy()
    env.pop("DOTNET_ROOT", None)
    env["PIXWRIGHT_DATA_DIR"] = str(DATA)
    args = [str(EXE), "--import"] + [str(PUBLIC_SAMPLES / n) for n in SAMPLE_NAMES]
    proc = subprocess.Popen(args, env=env, cwd=str(EXE.parent))
    main_win = auto.WindowControl(searchDepth=1, SubName="Image Converter")

    try:
        wait_for(lambda: main_win.Exists(0) and proc.poll() is None, 25, "Release main window")
        wait_for(lambda: main_win.TextControl(AutomationId="QueueSummaryText").Exists(0)
                 and "5 images" in main_win.TextControl(AutomationId="QueueSummaryText").Name
                 and "Added 5 images" in main_win.TextControl(AutomationId="FooterStatusText").Name, 45, "5 images imported")
        time.sleep(1.0)
        park_mouse(main_win)
        shot(main_win, "main_queue_light.png")

        invoke_button(main_win, "ConvertButton")
        wait_for(lambda: "converted" in main_win.TextControl(AutomationId="FooterStatusText").Name
                 and "Convert 5 images" in main_win.ButtonControl(AutomationId="ConvertButton").Name, 45, "conversion to finish")
        wait_for(lambda: main_win.ButtonControl(AutomationId="OpenResultFileButton").Exists(0)
                 and not main_win.ButtonControl(AutomationId="OpenResultFileButton").IsOffscreen, 10, "preview panel")
        time.sleep(1.2)
        park_mouse(main_win)
        shot(main_win, "main_converted_light.png")

        invoke_button(main_win, "SettingsButton")
        settings = wait_for(lambda: auto.WindowControl(Name="PixWright Settings") if auto.WindowControl(Name="PixWright Settings").Exists(0) else None,
                            10, "Settings window")
        time.sleep(0.7)
        shot(settings, "settings_general.png")
        select_radio(settings, "SettingsNavCompression")
        time.sleep(0.6)
        shot(settings, "settings_compression.png")
        select_radio(settings, "SettingsNavAbout")
        time.sleep(0.6)
        shot(settings, "settings_about.png")
        select_radio(settings, "SettingsNavGeneral")
        time.sleep(0.5)
        select_radio(settings, "SettingsThemeDark")
        time.sleep(0.3)
        invoke_button(settings, "SettingsSaveButton")
        wait_for(lambda: not settings.Exists(0), 8, "Settings close")
        wait_for(lambda: read_settings().get("theme") == "Dark", 8, "dark theme saved")
        time.sleep(1.0)

        try:
            main_win.ListControl(AutomationId="QueueList").SetFocus()
        except Exception:
            pass
        park_mouse(main_win)
        time.sleep(0.4)
        shot(main_win, "main_dark.png")

        end = time.time() + 12
        closed = False
        while time.time() < end and not closed:
            try:
                if not main_win.Exists(0):
                    closed = True
                    break
                pattern = main_win.GetWindowPattern()
                if pattern is not None:
                    pattern.Close()
                    closed = True
                    break
            except Exception:
                pass
            time.sleep(0.25)
        end = time.time() + 6
        while time.time() < end and proc.poll() is None:
            time.sleep(0.2)
        if proc.poll() is None:
            proc.terminate()

        for folder in (PUBLIC_SAMPLES, PUBLIC_OUTPUT):
            try:
                shutil.rmtree(folder)
            except Exception:
                pass

        print("Direct Edition screenshots captured successfully.", flush=True)
        return 0
    except Exception:
        traceback.print_exc()
        try:
            if proc.poll() is None:
                proc.terminate()
        except Exception:
            pass
        return 1


if __name__ == "__main__":
    sys.exit(main())
