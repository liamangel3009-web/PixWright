"""Tests the self-contained Release Direct Edition build.

Verifies the app starts without any installed .NET runtime, processes an image,
shows no consent prompt, ad slot or Premium button, exposes no development
simulation controls, and makes no ad or Microsoft Store calls.
"""
from __future__ import annotations

import json
import os
import shutil
import subprocess
import sys
import time
import traceback
from pathlib import Path

import uiautomation as auto
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))
from capture_window import capture_printwindow  # noqa: E402

EXE = ROOT / "dist" / "PixWright" / "PixWright.exe"
ART = ROOT / "test-artifacts" / "release-production"
DATA = ART / "data"
OUT = ART / "output"
SAMPLE = ROOT / "samples" / "alpine_sunrise.jpg"
auto.SetGlobalSearchTimeout(3.0)
RESULTS: list[dict] = []


class Failure(Exception):
    pass


def check(cond: bool, msg: str) -> None:
    if not cond:
        raise Failure(msg)


def wait_for(fn, timeout: float, desc: str, interval: float = 0.15):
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


def is_visible(ctrl) -> bool:
    return ctrl.Exists(0) and not ctrl.IsOffscreen


def visible_text(root, aid: str) -> bool:
    return is_visible(root.TextControl(AutomationId=aid))


def visible_button(root, aid: str) -> bool:
    return is_visible(root.ButtonControl(AutomationId=aid))


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def invoke_button(root, aid: str, timeout: float = 12.0) -> None:
    """Invoke a button, retrying transient UIA failures while the UI updates."""
    end = time.time() + timeout
    last = None
    while time.time() < end:
        try:
            control = root.ButtonControl(AutomationId=aid)
            if control.Exists(0):
                pattern = control.GetInvokePattern()
                if pattern is not None:
                    pattern.Invoke()
                    return
        except Exception as exc:
            last = exc
        time.sleep(0.25)
    raise Failure(f"Could not invoke button '{aid}'" + (f": {last}" if last else ""))


def select_radio(root, aid: str, timeout: float = 12.0) -> None:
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


def set_text(root, aid: str, value: str, timeout: float = 12.0) -> None:
    end = time.time() + timeout
    last = None
    while time.time() < end:
        try:
            control = root.EditControl(AutomationId=aid)
            if control.Exists(0):
                pattern = control.GetValuePattern()
                if pattern is not None:
                    pattern.SetValue(value)
                    # Move focus inside the app (triggers LostFocus binding) without sending keys to whatever window is foreground.
                    root.ButtonControl(AutomationId="ConvertButton").SetFocus()
                    return
        except Exception as exc:
            last = exc
        time.sleep(0.25)
    raise Failure(f"Could not set text '{aid}'" + (f": {last}" if last else ""))


def kill_existing() -> None:
    subprocess.run(["taskkill", "/IM", "PixWright.exe", "/F"], capture_output=True)


def main() -> int:
    kill_existing()
    if ART.exists():
        shutil.rmtree(ART)
    DATA.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(parents=True, exist_ok=True)
    check(EXE.exists(), f"Release EXE missing: {EXE}")
    check(not list(EXE.parent.glob("*.dll")), "Published output should be self-contained single-file (no loose DLLs)")

    env = os.environ.copy()
    env.pop("DOTNET_ROOT", None)  # prove the self-contained build does not rely on a local SDK/runtime
    env["PIXWRIGHT_DATA_DIR"] = str(DATA)
    proc = subprocess.Popen([str(EXE), "--import", str(SAMPLE)], env=env, cwd=str(EXE.parent))
    main = auto.WindowControl(searchDepth=1, SubName="Image Converter")

    def step(name, fn):
        print(f"-> {name} ...", flush=True)
        try:
            detail = fn() or ""
            RESULTS.append({"name": name, "passed": True, "detail": detail})
            print(f"   PASS {detail}", flush=True)
        except Exception as exc:
            RESULTS.append({"name": name, "passed": False, "detail": f"{type(exc).__name__}: {exc}"})
            print(f"   FAIL {RESULTS[-1]['detail']}", flush=True)
            raise

    try:
        def direct_edition_startup():
            wait_for(lambda: main.Exists(0) and proc.poll() is None, 20, "Release app main window")
            time.sleep(2.5)
            check(not auto.WindowControl(searchDepth=1, SubName="Advertising consent").Exists(0),
                  "Direct Edition must not show an advertising consent dialog")
            check(not is_visible(main.TextControl(AutomationId="BannerHost")), "Direct Edition must not show an ad banner slot")
            check(not visible_text(main, "BannerPlaceholderText"), "Direct Edition must not show an ad placeholder")
            check(not visible_button(main, "HeaderPremiumButton"), "Direct Edition must not show a Premium/Remove ads button")
            check(not visible_text(main, "DevModeBadgeText"), "Release build must not show DEV TEST MODE badge")
            img = capture_printwindow(main.NativeWindowHandle)
            if img:
                img.save(ART / "release_direct_main.png")
            return "Self-contained Direct Edition launched without .NET; no consent prompt, ad slot or Premium button"

        step("Release Direct Edition startup (self-contained)", direct_edition_startup)

        def import_and_convert():
            wait_for(lambda: "1 image" in (main.TextControl(AutomationId="QueueSummaryText").Name if main.TextControl(AutomationId="QueueSummaryText").Exists(0) else ""),
                     20, "startup imported image")
            set_text(main, "OutputFolderBox", str(OUT))
            wait_for(lambda: Path(read_json(DATA / "settings.json")["outputFolder"]) == OUT, 6, "output folder setting saved")
            wait_for(lambda: main.ButtonControl(AutomationId="ConvertButton").GetInvokePattern() is not None
                      and main.ButtonControl(AutomationId="ConvertButton").IsEnabled, 10, "Convert button enabled")
            invoke_button(main, "ConvertButton")
            wait_for(lambda: "converted" in main.TextControl(AutomationId="FooterStatusText").Name and "Convert image" in main.ButtonControl(AutomationId="ConvertButton").Name,
                     25, "conversion in Release build")
            outputs = list(OUT.glob("*.jpg"))
            check(len(outputs) == 1, f"Expected 1 JPG output, got {[p.name for p in outputs]}")
            with Image.open(outputs[0]) as im:
                check(im.size == (1920, 1080) and im.format == "JPEG", f"Unexpected output: {im.size} {im.format}")
            return f"Converted in self-contained Release build: {outputs[0].name} {outputs[0].stat().st_size} bytes"

        step("Release build image conversion", import_and_convert)

        def settings_direct_edition():
            invoke_button(main, "SettingsButton")
            settings = wait_for(lambda: auto.WindowControl(Name="PixWright Settings") if auto.WindowControl(Name="PixWright Settings").Exists(0) else None, 8, "Settings")
            time.sleep(0.6)
            check(not is_visible(settings.RadioButtonControl(AutomationId="SettingsNavAdvertising")),
                  "Direct Edition Settings must not offer an Advertising/Premium section")
            check(is_visible(settings.RadioButtonControl(AutomationId="SettingsNavGeneral")), "General nav item should be visible")
            check(is_visible(settings.RadioButtonControl(AutomationId="SettingsNavCompression")), "Compression nav item should be visible")
            check(is_visible(settings.RadioButtonControl(AutomationId="SettingsNavAbout")), "About nav item should be visible")
            toggle = settings.CheckBoxControl(AutomationId="SettingsDevSimToggle")
            check(not (toggle.Exists(0) and not toggle.IsOffscreen), "Release Settings must not expose development simulation toggle")
            select_radio(settings, "SettingsNavAbout")
            time.sleep(0.6)
            img = capture_printwindow(settings.NativeWindowHandle)
            if img:
                img.save(ART / "release_direct_settings_about.png")
            invoke_button(settings, "SettingsCancelButton")
            wait_for(lambda: not settings.Exists(0), 6, "Settings close")
            return "Direct Edition Settings shows General/Compression/About only; no Advertising nav, no simulation controls"

        step("Release Direct Edition Settings", settings_direct_edition)

        def direct_configuration_verified():
            config = read_json(EXE.parent / "pixwright.config.json")
            check(config["advertising"].get("enabled") is False, "Distributed config must disable advertising")
            check(config["store"].get("enabled") is False, "Distributed config must disable Store purchases")
            log_path = DATA / "logs" / "pixwright.log"
            log = log_path.read_text(encoding="utf-8", errors="replace") if log_path.exists() else ""
            check("Advertisement request started" not in log, "Direct Edition must never start an ad request")
            check(not (DATA / "WebView2").exists(), "Direct Edition must not initialize a WebView2 ad profile")
            return "Direct config confirmed (ads + Store disabled); no ad request logged; no WebView2 profile created"

        step("Release Direct Edition makes no ad or Store calls", direct_configuration_verified)

        def close_and_check_log():
            end = time.time() + 12
            closed = False
            while time.time() < end and not closed:
                try:
                    if not main.Exists(0):
                        closed = True
                        break
                    pattern = main.GetWindowPattern()
                    if pattern is not None:
                        pattern.Close()
                        closed = True
                        break
                except Exception:
                    pass
                time.sleep(0.25)
            check(closed, "Could not request a graceful window close via UIA")
            end = time.time() + 6
            while time.time() < end and proc.poll() is None:
                time.sleep(0.2)
            check(proc.poll() is not None, "Release app did not exit")
            log_path = DATA / "logs" / "pixwright.log"
            log = log_path.read_text(encoding="utf-8", errors="replace") if log_path.exists() else ""
            check("[ERROR]" not in log, f"Unexpected errors in Release log:\n{log}")
            return "Clean exit; no [ERROR] log entries"

        step("Release shutdown + log check", close_and_check_log)

        return 0
    except Exception:
        traceback.print_exc()
        try:
            if proc.poll() is None:
                proc.terminate()
        except Exception:
            pass
        return 1
    finally:
        (ART / "release_results.json").write_text(json.dumps(RESULTS, indent=2), encoding="utf-8")
        print(f"\nRelease results: {sum(1 for r in RESULTS if r['passed'])}/{len(RESULTS)} passed", flush=True)


if __name__ == "__main__":
    sys.exit(main())
