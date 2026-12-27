"""Capture clean, real screenshots from the self-contained Release build for docs and Store assets."""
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
from capture_window import capture_printwindow  # noqa: E402

try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    ctypes.windll.user32.SetProcessDPIAware()

u32 = ctypes.windll.user32
EXE = ROOT / "dist" / "PixWright" / "PixWright.exe"
SAMPLES_SRC = ROOT / "samples"
ART = ROOT / "test-artifacts" / "final-shots"
DATA = ART / "data"
RAW = ROOT / "assets" / "screenshots" / "raw"
PUBLIC_SAMPLES = Path(r"C:\Users\Public\Documents\PixWright Samples")
PUBLIC_OUTPUT = Path(r"C:\Users\Public\Documents\PixWright Output")
SAMPLE_NAMES = ["alpine_sunrise.jpg", "coastal_dream.jpg", "desert_dusk.webp", "exif_portrait.jpg", "pixwright_badge.png"]

auto.SetGlobalSearchTimeout(3.5)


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


def shot(win, name: str) -> None:
    img = capture_printwindow(win.NativeWindowHandle)
    check(img is not None, f"Could not capture {name}")
    img.save(RAW / name)
    print(f"  captured {name} ({img.width}x{img.height})", flush=True)


def wheel_at(x: int, y: int, notches: int = 12) -> None:
    u32.SetCursorPos(int(x), int(y))
    time.sleep(0.15)
    for _ in range(notches):
        u32.mouse_event(0x0800, 0, 0, 120, 0)  # MOUSEEVENTF_WHEEL, scroll up
        time.sleep(0.05)
    time.sleep(0.4)


def scroll_left_panel_top(main) -> None:
    label = main.TextControl(Name="OUTPUT FORMAT")
    if label.Exists(0):
        r = label.BoundingRectangle
        wheel_at((r.left + r.right) // 2, (r.top + r.bottom) // 2, 14)
    else:
        # Fall back to left panel area.
        rect = main.BoundingRectangle
        wheel_at(rect.left + 180, rect.top + 300, 14)


def select(control) -> None:
    control.GetSelectionItemPattern().Select()


def invoke(control) -> None:
    control.GetInvokePattern().Invoke()


def open_folder_dialog(main, button_aid: str, title: str, folder: Path) -> None:
    invoke(main.ButtonControl(AutomationId=button_aid))
    dlg = wait_for(lambda: main.WindowControl(searchDepth=1, Name=title) if main.WindowControl(searchDepth=1, Name=title).Exists(0) else None,
                   6, f"{title} dialog")
    edit = dlg.EditControl(AutomationId="1152")
    check(edit.Exists(0), "Folder dialog edit missing")
    edit.GetValuePattern().SetValue(str(folder))
    time.sleep(0.25)
    dlg.ButtonControl(AutomationId="1").GetInvokePattern().Invoke()
    wait_for(lambda: not dlg.Exists(0), 6, "folder dialog to close")


def open_settings(main):
    invoke(main.ButtonControl(AutomationId="SettingsButton"))
    settings = wait_for(lambda: auto.WindowControl(Name="PixWright Settings") if auto.WindowControl(Name="PixWright Settings").Exists(0) else None,
                        8, "Settings window")
    time.sleep(0.6)
    return settings


def wait_conversion(main, expected_convert_text: str = "Convert 5 images") -> None:
    wait_for(lambda: "converted" in main.TextControl(AutomationId="FooterStatusText").Name
             and expected_convert_text in main.ButtonControl(AutomationId="ConvertButton").Name, 40, "conversion to finish")
    wait_for(lambda: main.ButtonControl(AutomationId="OpenResultFileButton").Exists(0)
             and not main.ButtonControl(AutomationId="OpenResultFileButton").IsOffscreen, 8, "preview panel to appear")
    time.sleep(1.4)


def main() -> int:
    subprocess.run(["taskkill", "/IM", "PixWright.exe", "/F"], capture_output=True)
    if ART.exists():
        shutil.rmtree(ART)
    DATA.mkdir(parents=True, exist_ok=True)
    if RAW.exists():
        shutil.rmtree(RAW)
    RAW.mkdir(parents=True, exist_ok=True)

    for folder in (PUBLIC_SAMPLES, PUBLIC_OUTPUT):
        if folder.exists():
            shutil.rmtree(folder)
        folder.mkdir(parents=True, exist_ok=True)
    for name in SAMPLE_NAMES:
        shutil.copy2(SAMPLES_SRC / name, PUBLIC_SAMPLES / name)

    env = os.environ.copy()
    env.pop("DOTNET_ROOT", None)
    env["PIXWRIGHT_DATA_DIR"] = str(DATA)
    proc = subprocess.Popen([str(EXE)], env=env, cwd=str(EXE.parent))
    main_win = auto.WindowControl(searchDepth=1, SubName="Image Converter")

    try:
        wait_for(lambda: main_win.Exists(0) and proc.poll() is None, 20, "Release main window")
        time.sleep(1.4)

        # 1. Consent dialog (clean first run) — decline so the banner slot is hidden for clean Store-style shots.
        dlg = wait_for(lambda: main_win.WindowControl(SubName="Advertising consent") if main_win.WindowControl(SubName="Advertising consent").Exists(0) else None,
                       8, "consent dialog")
        time.sleep(0.5)
        shot(dlg, "consent.png")
        invoke(dlg.ButtonControl(AutomationId="ConsentDeclineButton"))
        wait_for(lambda: not dlg.Exists(0), 6, "consent dialog to close")
        wait_for(lambda: (DATA / "settings.json").exists(), 5, "settings saved")
        time.sleep(0.6)

        # 2. Use neutral public folders for clean screenshots (no personal username in paths).
        open_folder_dialog(main_win, "ChangeOutputFolderButton", "Choose the output folder", PUBLIC_OUTPUT)
        wait_for(lambda: Path(json.loads((DATA / "settings.json").read_text(encoding="utf-8-sig"))["outputFolder"]) == PUBLIC_OUTPUT, 6, "public output folder saved")
        time.sleep(0.5)

        open_folder_dialog(main_win, "AddFolderButton", "Add images from a folder (top level only)", PUBLIC_SAMPLES)
        wait_for(lambda: main_win.TextControl(AutomationId="QueueSummaryText").Exists(0)
                 and "5 images" in main_win.TextControl(AutomationId="QueueSummaryText").Name
                 and "Added 5 images" in main_win.TextControl(AutomationId="FooterStatusText").Name, 40, "5 images imported")
        time.sleep(0.8)

        # 3. Configure WebP, Small File (60), HD preset.
        select(main_win.RadioButtonControl(AutomationId="FormatWebp"))
        time.sleep(0.3)
        invoke(main_win.ButtonControl(AutomationId="QualityPresetSmall"))
        time.sleep(0.3)
        resize = main_win.CheckBoxControl(AutomationId="ResizeToggle")
        if resize.GetTogglePattern().ToggleState == 0:
            resize.GetTogglePattern().Toggle()
        time.sleep(0.35)
        select(main_win.RadioButtonControl(AutomationId="ResizeModePreset"))
        time.sleep(0.35)
        select(main_win.RadioButtonControl(AutomationId="ResizePresetHd"))
        time.sleep(0.8)
        scroll_left_panel_top(main_win)
        shot(main_win, "main_queue_light.png")

        # 4. Convert and capture before/after preview.
        invoke(main_win.ButtonControl(AutomationId="ConvertButton"))
        wait_conversion(main_win)
        # Hide any hover highlight; park the mouse on the header.
        rect = main_win.BoundingRectangle
        u32.SetCursorPos(rect.left + 900, rect.top + 40)
        time.sleep(0.3)
        scroll_left_panel_top(main_win)
        u32.SetCursorPos(rect.left + 900, rect.top + 40)
        time.sleep(0.4)
        shot(main_win, "main_converted_light.png")
        outputs = sorted(PUBLIC_OUTPUT.glob("*.webp"))
        print(f"  outputs: {[p.name for p in outputs]}", flush=True)

        # 5. Settings pages (Release, no dev panel).
        settings = open_settings(main_win)
        time.sleep(0.3)
        shot(settings, "settings_general.png")
        select(settings.RadioButtonControl(AutomationId="SettingsNavCompression"))
        time.sleep(0.5)
        shot(settings, "settings_compression.png")
        select(settings.RadioButtonControl(AutomationId="SettingsNavAdvertising"))
        time.sleep(0.5)
        shot(settings, "settings_advertising.png")
        select(settings.RadioButtonControl(AutomationId="SettingsNavAbout"))
        time.sleep(0.5)
        shot(settings, "settings_about.png")
        select(settings.RadioButtonControl(AutomationId="SettingsNavGeneral"))
        time.sleep(0.4)
        select(settings.RadioButtonControl(AutomationId="SettingsThemeDark"))
        time.sleep(0.2)
        invoke(settings.ButtonControl(AutomationId="SettingsSaveButton"))
        wait_for(lambda: not settings.Exists(0), 6, "Settings close")
        time.sleep(1.0)

        # 6. Dark theme dashboard (queue + preview retained).
        wait_for(lambda: "Dark" == json.loads((DATA / "settings.json").read_text(encoding="utf-8-sig"))["theme"], 5, "dark theme saved")
        # Move keyboard focus off the Settings button so no focus ring appears in the screenshot.
        try:
            main_win.ListControl(AutomationId="QueueList").SetFocus()
        except Exception:
            pass
        scroll_left_panel_top(main_win)
        u32.SetCursorPos(rect.left + 900, rect.top + 40)
        time.sleep(0.5)
        shot(main_win, "main_dark.png")

        # 7. Premium dialog (Release production-style: no simulation panel).
        invoke(main_win.ButtonControl(AutomationId="HeaderPremiumButton"))
        premium = wait_for(lambda: auto.WindowControl(Name="PixWright Premium") if auto.WindowControl(Name="PixWright Premium").Exists(0) else None, 8, "Premium window")
        time.sleep(0.8)
        shot(premium, "premium_free.png")
        invoke(premium.ButtonControl(AutomationId="PremiumCloseButton"))
        wait_for(lambda: not premium.Exists(0), 6, "Premium close")

        # Park mouse over neutral header and wait.
        u32.SetCursorPos(rect.left + 900, rect.top + 40)
        time.sleep(0.3)

        try:
            main_win.GetWindowPattern().Close()
        except Exception:
            pass
        end = time.time() + 5
        while time.time() < end and proc.poll() is None:
            time.sleep(0.2)
        if proc.poll() is None:
            proc.terminate()

        # Copy selected raw captures to assets/screenshots for docs.
        dest = ROOT / "assets" / "screenshots"
        mapping = {
            "main_converted_light.png": "01_main_converted_light.png",
            "main_queue_light.png": "02_main_queue_light.png",
            "main_dark.png": "03_main_dark.png",
            "premium_free.png": "04_premium.png",
            "consent.png": "05_consent.png",
            "settings_general.png": "06_settings_general.png",
            "settings_compression.png": "07_settings_compression.png",
            "settings_advertising.png": "08_settings_advertising.png",
            "settings_about.png": "09_settings_about.png",
        }
        for src, dst in mapping.items():
            shutil.copy2(RAW / src, dest / dst)

        # Remove the temporary public sample/output folders.
        for folder in (PUBLIC_SAMPLES, PUBLIC_OUTPUT):
            try:
                shutil.rmtree(folder)
            except Exception:
                pass

        print("Final screenshots captured successfully.", flush=True)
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
