"""End-to-end UI automation tests for the real PixWright WPF application.

Drives the Debug build (with DEV_TEST_MODE) through Windows UI Automation.
No real ads are requested and no real purchases are made.
"""
from __future__ import annotations

import hashlib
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

EXE = ROOT / "src" / "PixWright" / "bin" / "Debug" / "net8.0-windows10.0.19041.0" / "win-x64" / "PixWright.exe"
DOTNET_ROOT = Path(r"C:\Users\matja\.dotnet8")
SAMPLES = ROOT / "samples"
ART = ROOT / "test-artifacts" / "ui-smoke"
DATA1 = ART / "data-main"
OUT1 = ART / "output-main"
OUT_CANCEL = ART / "output-cancel"
FOLDERS = ART / "folders"
FOLDER_MIXED = FOLDERS / "mixed-folder"
FOLDER_CLEAN = FOLDERS / "clean-folder"
FOLDER_LARGE = FOLDERS / "large-batch"

auto.SetGlobalSearchTimeout(3.0)
RESULTS: list[dict] = []


class TestFailure(Exception):
    pass


def check(condition: bool, message: str) -> None:
    if not condition:
        raise TestFailure(message)


def wait_for(predicate, timeout: float, description: str, interval: float = 0.12):
    end = time.time() + timeout
    last_exc = None
    while time.time() < end:
        try:
            value = predicate()
            if value:
                return value
        except Exception as exc:  # UI elements can disappear while polling
            last_exc = exc
        time.sleep(interval)
    extra = f" (last error: {last_exc})" if last_exc else ""
    raise TestFailure(f"Timed out after {timeout}s waiting for: {description}{extra}")


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def read_log(data_dir: Path) -> str:
    log = data_dir / "logs" / "pixwright.log"
    return log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""


def screenshot(win, name: str) -> None:
    hwnd = win.NativeWindowHandle
    img = capture_printwindow(hwnd)
    if img is not None:
        img.save(ART / name)


def kill_existing_apps() -> None:
    subprocess.run(["taskkill", "/IM", "PixWright.exe", "/F"], capture_output=True)


def launch_app(data_dir: Path, extra_args: list[str] | None = None, config_path: Path | None = None):
    env = os.environ.copy()
    env["DOTNET_ROOT"] = str(DOTNET_ROOT)
    env["PIXWRIGHT_DATA_DIR"] = str(data_dir)
    if config_path:
        env["PIXWRIGHT_CONFIG_PATH"] = str(config_path)
    args = [str(EXE)] + (extra_args or [])
    proc = subprocess.Popen(args, env=env, cwd=str(EXE.parent))
    main = auto.WindowControl(searchDepth=1, SubName="Image Converter")

    def ready():
        if not main.Exists(0):
            return False
        return proc.poll() is None

    wait_for(ready, 20, "PixWright main window to appear")
    time.sleep(1.2)
    return proc, main


def close_app(proc, main=None, timeout: float = 6.0) -> None:
    if main is not None:
        try:
            if main.Exists(0):
                main.GetWindowPattern().Close()
        except Exception:
            pass
    end = time.time() + timeout
    while time.time() < end and proc.poll() is None:
        time.sleep(0.2)
    if proc.poll() is None:
        proc.terminate()
        try:
            proc.wait(timeout=5)
        except Exception:
            proc.kill()
    time.sleep(0.5)


def btn(root, aid: str):
    c = root.ButtonControl(AutomationId=aid)
    check(c.Exists(0), f"Button '{aid}' not found")
    return c


def text(root, aid: str):
    c = root.TextControl(AutomationId=aid)
    check(c.Exists(0), f"Text '{aid}' not found")
    return c


def radio(root, aid: str):
    c = root.RadioButtonControl(AutomationId=aid)
    check(c.Exists(0), f"Radio '{aid}' not found")
    return c


def checkbox(root, aid: str):
    c = root.CheckBoxControl(AutomationId=aid)
    check(c.Exists(0), f"CheckBox '{aid}' not found")
    return c


def invoke(control) -> None:
    control.GetInvokePattern().Invoke()


def select(control) -> None:
    control.GetSelectionItemPattern().Select()


def toggle(control) -> None:
    control.GetTogglePattern().Toggle()


def is_visible_text(root, aid: str) -> bool:
    c = root.TextControl(AutomationId=aid)
    return c.Exists(0) and not c.IsOffscreen


def get_value(control) -> str:
    return control.GetValuePattern().Value


def set_value(control, value: str) -> None:
    control.GetValuePattern().SetValue(value)


def footer(main) -> str:
    return text(main, "FooterStatusText").Name


def summary(main) -> str:
    t = main.TextControl(AutomationId="QueueSummaryText")
    return t.Name if t.Exists(0) else ""


def rows(main) -> list[list[str]]:
    q = main.ListControl(AutomationId="QueueList")
    if not q.Exists(0):
        return []
    out = []
    for item in q.GetChildren():
        if item.ControlTypeName != "ListItemControl":
            continue
        out.append([c.Name or "" for c in item.GetChildren()])
    return out


def row_by_file(main, filename: str) -> list[str] | None:
    for r in rows(main):
        if filename in r:
            return r
    return None


def row_values(row: list[str]) -> list[str]:
    return [v for v in row if v.strip()]


def add_images_via_dialog(main, paths: list[Path]) -> None:
    for path in paths:
        before_count = len(rows(main))
        invoke(btn(main, "AddImagesButton"))
        dlg = wait_for(lambda: main.WindowControl(searchDepth=1, Name="Add images") if main.WindowControl(searchDepth=1, Name="Add images").Exists(0) else None,
                       6, "Add images file dialog")
        edit = dlg.EditControl(searchDepth=5)
        check(edit.Exists(0), "File name edit not found")
        set_value(edit, str(path))
        time.sleep(0.2)
        dlg.SplitButtonControl(AutomationId="1").GetInvokePattern().Invoke()
        wait_for(lambda: not dlg.Exists(0), 6, "file dialog to close")
        wait_for(lambda: len(rows(main)) > before_count and not footer(main).startswith("Reading"), 20, f"import of {path.name}")


def add_folder_via_dialog(main, folder: Path, timeout: float = 60.0) -> None:
    before_count = len(rows(main))
    invoke(btn(main, "AddFolderButton"))
    dlg = wait_for(lambda: main.WindowControl(searchDepth=1, Name="Add images from a folder (top level only)")
                   if main.WindowControl(searchDepth=1, Name="Add images from a folder (top level only)").Exists(0) else None,
                   6, "Add folder dialog")
    edit = dlg.EditControl(AutomationId="1152")
    check(edit.Exists(0), "Folder edit not found")
    set_value(edit, str(folder))
    time.sleep(0.2)
    dlg.ButtonControl(AutomationId="1").GetInvokePattern().Invoke()
    wait_for(lambda: not dlg.Exists(0), 6, "folder dialog to close")
    wait_for(lambda: len(rows(main)) != before_count and not footer(main).startswith("Reading"), timeout, f"folder import of {folder.name}")
    # Ensure async probing has finished and the batch is idle.
    wait_for(lambda: "Reading" not in footer(main), timeout, "import probing to finish")


def open_settings(main):
    invoke(btn(main, "SettingsButton"))
    settings = wait_for(lambda: auto.WindowControl(Name="PixWright Settings") if auto.WindowControl(Name="PixWright Settings").Exists(0) else None,
                        8, "Settings window")
    time.sleep(0.6)
    return settings


def close_settings(settings, save: bool = False) -> None:
    aid = "SettingsSaveButton" if save else "SettingsCancelButton"
    invoke(btn(settings, aid))
    wait_for(lambda: not settings.Exists(0), 6, "Settings window to close")
    time.sleep(0.7)


def wait_consent(main):
    dlg = wait_for(lambda: main.WindowControl(SubName="Advertising consent") if main.WindowControl(SubName="Advertising consent").Exists(0) else None,
                   8, "Advertising consent dialog")
    return dlg


def write_step(name: str, fn) -> None:
    print(f"-> {name} ...", flush=True)
    try:
        detail = fn() or ""
        RESULTS.append({"name": name, "passed": True, "detail": detail})
        print(f"   PASS {detail}", flush=True)
    except Exception as exc:
        detail = f"{type(exc).__name__}: {exc}"
        RESULTS.append({"name": name, "passed": False, "detail": detail})
        print(f"   FAIL {detail}", flush=True)
        raise


def prepare_folders() -> dict[str, str]:
    if ART.exists():
        shutil.rmtree(ART)
    for d in (DATA1, OUT1, OUT_CANCEL, FOLDERS, FOLDER_MIXED, FOLDER_CLEAN, FOLDER_LARGE, FOLDER_MIXED / "nested"):
        d.mkdir(parents=True, exist_ok=True)

    # Mixed folder: 2 valid top-level, 1 corrupt image with image extension, 1 unsupported text file, 1 nested image.
    shutil.copy2(SAMPLES / "coastal_dream.jpg", FOLDER_MIXED / "coastal_dream.jpg")
    shutil.copy2(SAMPLES / "postcard.bmp", FOLDER_MIXED / "postcard.bmp")
    (FOLDER_MIXED / "corrupt_photo.png").write_text("This is not an image, just text with a .png extension.", encoding="utf-8")
    (FOLDER_MIXED / "notes.txt").write_text("not an image", encoding="utf-8")
    shutil.copy2(SAMPLES / "forest_mist.jpg", FOLDER_MIXED / "nested" / "nested_only.jpg")

    # Clean folder: 3 valid images (JPG, PNG with alpha, EXIF-rotated JPEG).
    shutil.copy2(SAMPLES / "alpine_sunrise.jpg", FOLDER_CLEAN / "alpine_sunrise.jpg")
    shutil.copy2(SAMPLES / "pixwright_badge.png", FOLDER_CLEAN / "pixwright_badge.png")
    shutil.copy2(SAMPLES / "exif_portrait.jpg", FOLDER_CLEAN / "exif_portrait.jpg")

    # Large batch: 48 copies (hardlinks where possible) of a 2560x1440 PNG.
    src = SAMPLES / "violet_peaks.png"
    for i in range(48):
        dest = FOLDER_LARGE / f"batch_{i:02d}.png"
        try:
            os.link(src, dest)
        except Exception:
            shutil.copy2(src, dest)

    hashes = {}
    for p in [FOLDER_CLEAN / "alpine_sunrise.jpg", FOLDER_CLEAN / "pixwright_badge.png", FOLDER_CLEAN / "exif_portrait.jpg",
              FOLDER_MIXED / "coastal_dream.jpg", FOLDER_MIXED / "postcard.bmp", FOLDER_LARGE / "batch_00.png"]:
        hashes[str(p)] = sha256(p)
    return hashes


def main() -> int:
    print("PixWright UI smoke tests")
    check(EXE.exists(), f"Debug executable not found: {EXE}")
    kill_existing_apps()
    hashes = prepare_folders()

    proc = None
    main_win = None
    state: dict = {}

    try:
        # ------------------------------------------------------------------ 1. first run + consent
        def step_startup_consent():
            nonlocal proc, main_win
            proc, main_win = launch_app(DATA1)
            check(main_win.Exists(0), "Main window did not appear")
            dlg = wait_consent(main_win)
            screenshot(dlg, "00_consent.png")
            check(not (DATA1 / "settings.json").exists(), "Settings file should not exist before any choice")
            check(dlg.TextControl(SubName="requires explicit consent").Exists(0) or dlg.TextControl(SubName="explicit consent").Exists(0),
                  "Regional consent notice missing")
            invoke(btn(dlg, "ConsentAllowButton"))
            wait_for(lambda: not dlg.Exists(0), 5, "consent dialog to close")
            wait_for(lambda: (DATA1 / "settings.json").exists(), 5, "settings.json to be written")
            s = read_json(DATA1 / "settings.json")
            check(s["adConsent"] == "Granted", f"adConsent should be Granted, got {s['adConsent']}")
            check(s.get("adConsentTimestampUtc"), "consent timestamp missing")
            banner = wait_for(lambda: text(main_win, "BannerPlaceholderText") if main_win.TextControl(AutomationId="BannerPlaceholderText").Exists(0) else None,
                              6, "development banner placeholder")
            check("No ad requests are sent" in banner.Name, f"Unexpected placeholder text: {banner.Name}")
            check("Remove ads" in btn(main_win, "HeaderPremiumButton").Name, "Header should offer Remove ads")
            screenshot(main_win, "01_main_empty.png")
            return "Consent dialog shown on first run, choice persisted, labelled dev placeholder visible"

        write_step("Startup + first-run consent flow", step_startup_consent)

        # ------------------------------------------------------------------ 2. add images (file dialog)
        def step_add_images():
            target = SAMPLES / "alpine_sunrise.jpg"
            add_images_via_dialog(main_win, [target])
            wait_for(lambda: "1 image" in summary(main_win), 8, "queue summary 1 image")
            row = row_by_file(main_win, "alpine_sunrise.jpg")
            check(row is not None, "Added file not listed in queue")
            vals = row_values(row)
            check("1920 × 1080" in vals, f"Dimensions not shown: {vals}")
            check("JPG" in vals, "Original format missing")
            check("Ready" in vals, "Status should be Ready")
            check("≈" in " ".join(vals), "Estimated size should be shown with ≈")
            check("Added 1 image" in footer(main_win), f"Unexpected footer: {footer(main_win)}")
            return f"Added through real Open dialog: {summary(main_win)}"

        write_step("Add Images via file dialog", step_add_images)

        # ------------------------------------------------------------------ 3. add folder (top-level, skips invalid/unsupported)
        def step_add_folder():
            add_folder_via_dialog(main_win, FOLDER_MIXED, timeout=30)
            wait_for(lambda: "4 images" in summary(main_win), 8, "queue summary 4 images")
            names = [r[0] for r in rows(main_win) if len(r) > 0]
            all_text = [" ".join(r) for r in rows(main_win)]
            check(any("coastal_dream.jpg" in t for t in all_text), "coastal_dream.jpg missing")
            check(any("postcard.bmp" in t for t in all_text), "postcard.bmp missing")
            check(any("corrupt_photo.png" in t for t in all_text), "corrupt image should be listed with an error")
            check(not any("nested_only.jpg" in t for t in all_text), "Nested image must not be imported (non-recursive by default)")
            check(not any("notes.txt" in t for t in all_text), "Unsupported text file must not be listed")
            corrupt = row_by_file(main_win, "corrupt_photo.png")
            check(corrupt is not None and "Invalid image" in " ".join(corrupt), f"Corrupt file status wrong: {corrupt}")
            foot = footer(main_win)
            check("Added 3 images" in foot and "1 not a valid image" in foot, f"Unexpected footer: {foot}")
            screenshot(main_win, "02_queue_with_invalid.png")
            return f"Top-level only, invalid skipped/flagged: {foot}"

        write_step("Add Folder via folder dialog (non-recursive, invalid handling)", step_add_folder)

        # ------------------------------------------------------------------ 4. multi-select + remove
        def step_remove():
            select_all = checkbox(main_win, "SelectAllCheckBox")
            toggle(select_all)
            time.sleep(0.4)
            remove_btn = btn(main_win, "RemoveSelectedButton")
            check(remove_btn.IsEnabled, "Remove selected should be enabled after Select all")
            invoke(remove_btn)
            wait_for(lambda: len(rows(main_win)) == 0, 5, "queue to be cleared by removing selected")
            check("Removed 4 images" in footer(main_win), f"Unexpected footer: {footer(main_win)}")
            check("Your queue is empty" in " ".join(c.Name for c in main_win.GetChildren() if c.Name), "Empty state text not found")
            check((FOLDER_MIXED / "coastal_dream.jpg").exists() and (SAMPLES / "alpine_sunrise.jpg").exists(), "Original files must never be deleted")
            return "Selected all rows, removed all 4, originals intact"

        write_step("Multi-select and remove images", step_remove)

        # Re-add 3 clean images for conversion tests
        write_step("Add clean test folder", lambda: (add_folder_via_dialog(main_win, FOLDER_CLEAN, timeout=30),
                                                    wait_for(lambda: "3 images" in summary(main_win), 8, "3 images in queue"),
                                                    "3 valid images loaded")[2])

        # ------------------------------------------------------------------ 5. format + quality presets
        def step_format_quality():
            select(radio(main_win, "FormatWebp"))
            time.sleep(0.8)
            s = read_json(DATA1 / "settings.json")
            check(s["defaultFormat"] == "Webp", f"defaultFormat not persisted: {s['defaultFormat']}")
            webp_count = sum(1 for r in rows(main_win) if r.count("WebP") >= 1)
            check(webp_count == 3, f"Expected 3 rows showing WebP output, got {webp_count}")

            invoke(btn(main_win, "QualityPresetSmall"))
            time.sleep(0.3)
            slider = main_win.SliderControl(AutomationId="QualitySlider")
            check(abs(slider.GetRangeValuePattern().Value - 60) < 0.01, "Quality slider should be 60 after Small File preset")
            invoke(btn(main_win, "QualityPresetBalanced"))
            time.sleep(0.2)
            check(abs(slider.GetRangeValuePattern().Value - 80) < 0.01, "Quality slider should be 80 after Balanced preset")
            invoke(btn(main_win, "QualityPresetMax"))
            time.sleep(0.2)
            check(abs(slider.GetRangeValuePattern().Value - 100) < 0.01, "Quality slider should be 100 after Maximum Quality")
            invoke(btn(main_win, "QualityPresetSmall"))
            time.sleep(0.7)
            s = read_json(DATA1 / "settings.json")
            check(s["defaultQuality"] == 60, f"defaultQuality not persisted: {s['defaultQuality']}")
            return "WebP selected; presets drive slider; settings persisted"

        write_step("Change output format and quality presets", step_format_quality)

        # ------------------------------------------------------------------ 6. resize options
        def step_resize():
            toggle(checkbox(main_win, "ResizeToggle"))
            time.sleep(0.4)
            select(radio(main_win, "ResizeModeDimensions"))
            time.sleep(0.5)
            w = main_win.EditControl(AutomationId="WidthBox")
            h = main_win.EditControl(AutomationId="HeightBox")
            check(w.Exists(0) and h.Exists(0), "Dimension fields not visible in Dimensions mode")
            check(get_value(w) == "1920" and get_value(h) == "1080", f"Expected prefilled 1920x1080 (first image), got {get_value(w)}x{get_value(h)}")

            set_value(w, "800")
            time.sleep(0.4)
            check(get_value(h) == "450", f"Aspect lock should compute height 450, got {get_value(h)}")
            check("800 × 450" in text(main_win, "ResizeHintText").Name, f"Resize hint should show 800 × 450: {text(main_win, 'ResizeHintText').Name}")

            set_value(w, "3000")
            time.sleep(0.5)
            check(get_value(h) == "1688", f"Aspect lock should compute height 1688, got {get_value(h)}")
            hint = text(main_win, "ResizeHintText").Name
            check("no upscaling" in hint, f"No-upscaling hint not shown for oversized target: {hint}")

            toggle(checkbox(main_win, "AllowUpscaleCheck"))
            time.sleep(0.4)
            hint = text(main_win, "ResizeHintText").Name
            check("3000 × 1688" in hint, f"Allow upscaling should show the 3000 × 1688 target: {hint}")
            toggle(checkbox(main_win, "AllowUpscaleCheck"))
            time.sleep(0.3)

            select(radio(main_win, "ResizeModePreset"))
            time.sleep(0.4)
            select(radio(main_win, "ResizePresetHd"))
            time.sleep(0.8)
            hint = text(main_win, "ResizeHintText").Name
            check("1280 × 720" in hint, f"HD preset target hint (1280 × 720 for 1920 × 1080) not shown: {hint}")
            s = read_json(DATA1 / "settings.json")
            check(s["resizeEnabled"] is True and s["resizeMode"] == "Preset" and s["resizePreset"] == "Hd", f"Resize settings not persisted: {s}")
            check(s["defaultResize"] == "Hd", f"defaultResize should be Hd: {s['defaultResize']}")
            screenshot(main_win, "03_resize_preset.png")
            return "Aspect lock sync, no-upscale guard, upscale opt-in, HD preset persisted"

        write_step("Resize controls, aspect lock, upscaling guard and presets", step_resize)

        # ------------------------------------------------------------------ 7. output folder + conversion
        def step_convert():
            out_edit = main_win.EditControl(AutomationId="OutputFolderBox")
            out_edit.SetFocus()
            set_value(out_edit, str(OUT1))
            out_edit.SendKeys("{Tab}")
            time.sleep(0.8)
            s = read_json(DATA1 / "settings.json")
            check(Path(s["outputFolder"]) == OUT1, f"Output folder not persisted: {s['outputFolder']}")

            convert_btn = btn(main_win, "ConvertButton")
            check(convert_btn.IsEnabled, "Convert button should be enabled")
            check("Convert 3 images" in convert_btn.Name, f"Unexpected convert button text: {convert_btn.Name}")
            invoke(convert_btn)
            wait_for(lambda: "converted" in footer(main_win) and "Convert 3 images" in btn(main_win, "ConvertButton").Name, 30, "conversion to finish")
            foot = footer(main_win)
            check("3 images converted" in foot, f"Unexpected summary: {foot}")
            check("Saved" in foot or "increased" in foot, f"Savings not reported: {foot}")

            outputs = sorted(OUT1.glob("*.webp"))
            check(len(outputs) == 3, f"Expected 3 WebP outputs, got {[p.name for p in outputs]}")
            expected = {"alpine_sunrise.webp": (1280, 720), "exif_portrait.webp": (540, 720), "pixwright_badge.webp": (720, 720)}
            for name, dims in expected.items():
                p = OUT1 / name
                check(p.exists(), f"Missing output {name}")
                with Image.open(p) as im:
                    check(im.format == "WEBP", f"{name} is not WebP: {im.format}")
                    check(im.size == dims, f"{name} expected {dims}, got {im.size}")
                    check(p.stat().st_size < (FOLDER_CLEAN / name.replace('.webp', '.png' if 'badge' in name else '.jpg')).stat().st_size * 2,
                          f"{name} larger than expected")

            for src, digest in hashes.items():
                if Path(src).parent in (FOLDER_CLEAN, FOLDER_MIXED):
                    check(sha256(Path(src)) == digest, f"Original modified: {src}")
            check(not list(OUT1.glob(".pixwright-*")), "Temporary files left in output folder")

            new_rows = rows(main_win)
            done_rows = [r for r in new_rows if "Completed" in r]
            check(len(done_rows) == 3, f"Expected 3 Completed rows, got {len(done_rows)}")
            check(all("≈" not in " ".join(r) for r in done_rows), "Completed rows should show real sizes, not estimates")
            check(main_win.ButtonControl(AutomationId="OpenResultFileButton").Exists(0), "Before/after preview panel with Open file not shown")
            all_texts = " ".join(c.Name or "" for c in main_win.GetChildren())
            check("BEFORE" in all_texts and "AFTER" in all_texts, "Before/after labels missing in preview panel")
            check("Saved" in all_texts, "Saved amount missing in preview panel")
            screenshot(main_win, "04_converted_webp_light.png")
            return f"3 real WebP outputs with real sizes; {foot}"

        write_step("Output folder + real conversion with before/after preview", step_convert)

        # ------------------------------------------------------------------ 8. settings save + dark theme
        def step_settings_dark():
            settings = open_settings(main_win)
            select(radio(settings, "SettingsNavGeneral"))
            time.sleep(0.4)
            select(radio(settings, "SettingsThemeDark"))
            select(radio(settings, "SettingsFormatPng"))
            select(radio(settings, "SettingsNavCompression"))
            time.sleep(0.4)
            settings.SliderControl(AutomationId="SettingsQualitySlider").GetRangeValuePattern().SetValue(75)
            time.sleep(0.3)
            close_settings(settings, save=True)
            wait_for(lambda: read_json(DATA1 / "settings.json")["theme"] == "Dark", 5, "theme saved as Dark")
            s = read_json(DATA1 / "settings.json")
            check(s["defaultFormat"] == "Png" and s["defaultQuality"] == 75, f"Settings not applied: {s}")
            time.sleep(0.8)
            check(radio(main_win, "FormatPng").GetSelectionItemPattern().IsSelected, "Main format should switch to PNG after Settings save")
            check(abs(main_win.SliderControl(AutomationId="QualitySlider").GetRangeValuePattern().Value - 75) < 0.01, "Main quality should switch to 75")
            png_rows = sum(1 for r in rows(main_win) if r.count("PNG") >= 1)
            check(png_rows == 3, f"Expected 3 queue rows to show PNG output, got {png_rows}")
            screenshot(main_win, "05_dark_theme.png")
            return "Saved Settings: dark theme, PNG default, quality 75; applied immediately"

        write_step("Settings save, theme switch (dark) and defaults applied", step_settings_dark)

        # ------------------------------------------------------------------ 9. restart persistence
        def step_restart():
            nonlocal proc, main_win
            close_app(proc, main_win)
            check(proc.poll() is not None, "App did not exit")
            proc, main_win = launch_app(DATA1)
            # No consent dialog should appear again.
            time.sleep(1.5)
            check(not main_win.WindowControl(SubName="Advertising consent").Exists(0), "Consent dialog should not reappear after a saved choice")
            s = read_json(DATA1 / "settings.json")
            check(s["theme"] == "Dark" and s["defaultFormat"] == "Png" and s["defaultQuality"] == 75, f"Persisted settings changed: {s}")
            check(s["resizeEnabled"] is True and s["resizePreset"] == "Hd", "Resize settings not persisted")
            check(Path(s["outputFolder"]) == OUT1, "Output folder not persisted")
            check(s["adConsent"] == "Granted", "Consent not persisted")
            check(radio(main_win, "FormatPng").GetSelectionItemPattern().IsSelected, "PNG selection not restored in UI")
            check(abs(main_win.SliderControl(AutomationId="QualitySlider").GetRangeValuePattern().Value - 75) < 0.01, "Quality 75 not restored")
            check(checkbox(main_win, "ResizeToggle").GetTogglePattern().ToggleState == 1, "Resize toggle not restored")
            check(radio(main_win, "ResizePresetHd").GetSelectionItemPattern().IsSelected, "HD preset not restored")
            check(Path(get_value(main_win.EditControl(AutomationId="OutputFolderBox"))) == OUT1, "Output folder text not restored")
            banner = text(main_win, "BannerPlaceholderText")
            check("No ad requests are sent" in banner.Name, "Dev placeholder should be visible after restart")
            return "Restart restored dark theme, PNG, quality 75, HD resize, output folder and consent without prompts"

        write_step("Restart without data loss", step_restart)

        # Restore light theme + WebP via Settings for the remaining tests
        def step_restore_light():
            settings = open_settings(main_win)
            select(radio(settings, "SettingsNavGeneral"))
            time.sleep(0.4)
            select(radio(settings, "SettingsThemeLight"))
            select(radio(settings, "SettingsFormatWebp"))
            select(radio(settings, "SettingsNavCompression"))
            time.sleep(0.4)
            settings.SliderControl(AutomationId="SettingsQualitySlider").GetRangeValuePattern().SetValue(60)
            time.sleep(0.2)
            close_settings(settings, save=True)
            wait_for(lambda: read_json(DATA1 / "settings.json")["theme"] == "Light", 5, "theme saved as Light")
            time.sleep(0.7)
            check(radio(main_win, "FormatWebp").GetSelectionItemPattern().IsSelected, "WebP selection missing")
            check(abs(main_win.SliderControl(AutomationId="QualitySlider").GetRangeValuePattern().Value - 60) < 0.01, "Quality 60 missing")
            return "Restored Light theme, WebP, quality 60 for remaining tests"

        write_step("Restore light theme via Settings", step_restore_light)

        # ------------------------------------------------------------------ 10. clear queue + progress + cancel
        def step_cancel():
            # Queue is empty after restart; make sure before adding the large batch.
            if rows(main_win):
                invoke(btn(main_win, "ClearQueueButton"))
                dlg = wait_for(lambda: auto.WindowControl(Name="Clear the queue?") if auto.WindowControl(Name="Clear the queue?").Exists(0) else None, 5, "clear queue dialog")
                confirm = dlg.ButtonControl(AutomationId="DialogPrimaryButton")
                check(confirm.Exists(0), "Clear queue confirmation button missing")
                invoke(confirm)
                wait_for(lambda: len(rows(main_win)) == 0, 5, "queue cleared")

            add_folder_via_dialog(main_win, FOLDER_LARGE, timeout=90)
            wait_for(lambda: "48 images" in summary(main_win), 10, "48 images queued")
            out_edit = main_win.EditControl(AutomationId="OutputFolderBox")
            out_edit.SetFocus()
            set_value(out_edit, str(OUT_CANCEL))
            out_edit.SendKeys("{Tab}")
            time.sleep(0.7)
            check(Path(read_json(DATA1 / "settings.json")["outputFolder"]) == OUT_CANCEL, "Cancel-test output folder not saved")

            # Keep resize enabled at HD and WebP / quality 60 so the batch takes a few seconds.
            invoke(btn(main_win, "ConvertButton"))
            cancel_btn = wait_for(lambda: btn(main_win, "CancelButton") if main_win.ButtonControl(AutomationId="CancelButton").Exists(0) else None,
                                  5, "Cancel button to appear during processing")
            # The collapsed banner slot is off-screen (WPF may keep the peer in the UIA tree briefly).
            bc = main_win.TextControl(AutomationId="BannerPlaceholderText")
            banner_visible_during = bc.Exists(0) and not bc.IsOffscreen
            check(not banner_visible_during, f"Banner must be hidden while processing images (offscreen={bc.IsOffscreen if bc.Exists(0) else 'n/a'})")

            progress_bar = main_win.ProgressBarControl(AutomationId="OverallProgressBar")
            check(progress_bar.Exists(0), "Overall progress bar not found")
            progress_at_cancel = None
            deadline = time.time() + 30
            while time.time() < deadline:
                val = progress_bar.GetRangeValuePattern().Value
                if 12.0 <= val <= 78.0:
                    progress_at_cancel = val
                    check(cancel_btn.IsEnabled, "Cancel button should be enabled while converting")
                    invoke(cancel_btn)
                    break
                time.sleep(0.06)
            check(progress_at_cancel is not None, "Never observed progress in the 12-78% window to test cancellation")
            wait_for(lambda: footer(main_win).startswith("Cancelled"), 20, "cancelled status")
            time.sleep(0.6)
            foot = footer(main_win)
            check("Cancelled —" in foot and "processed" in foot, f"Unexpected cancel footer: {foot}")
            check("Convert 48 images" in btn(main_win, "ConvertButton").Name, "Convert button should be usable again after cancel")
            check(btn(main_win, "ConvertButton").IsEnabled, "Convert button should be enabled after cancel")
            outputs = list(OUT_CANCEL.glob("*.webp"))
            check(0 < len(outputs) < 48, f"Expected partial outputs after cancel, got {len(outputs)}")
            check(not list(OUT_CANCEL.glob(".pixwright-*")), "Temporary files left after cancel")
            check(sha256(FOLDER_LARGE / "batch_00.png") == hashes[str(FOLDER_LARGE / "batch_00.png")], "Large-batch original changed")
            wait_for(lambda: is_visible_text(main_win, "BannerPlaceholderText"), 5, "banner placeholder to return after processing")
            screenshot(main_win, "06_cancelled_batch.png")
            return f"Cancelled at {progress_at_cancel:.1f}% with {len(outputs)} completed outputs kept; banner hidden during processing"

        write_step("Progress indication, banner hidden during processing, cancel batch", step_cancel)

        # ------------------------------------------------------------------ 11. development test mode (simulated Premium)
        def step_dev_sim():
            settings = open_settings(main_win)
            select(radio(settings, "SettingsNavAdvertising"))
            time.sleep(0.5)
            cb = checkbox(settings, "SettingsDevSimToggle")
            check(cb.Exists(0), "Dev simulation toggle not present in Debug build")
            toggle(cb)
            time.sleep(2.0)
            check(cb.GetTogglePattern().ToggleState == 1, "Dev simulation toggle did not turn on")
            invoke(btn(settings, "SettingsManagePremiumButton"))
            premium = wait_for(lambda: auto.WindowControl(Name="PixWright Premium") if auto.WindowControl(Name="PixWright Premium").Exists(0) else None,
                               8, "Premium window (simulation)")
            time.sleep(0.6)
            screenshot(premium, "07_premium_sim.png")
            msg = premium.TextControl(AutomationId="PremiumMessageText")

            # Cancellation
            invoke(btn(premium, "DevSimCancelButton"))
            wait_for(lambda: msg.Exists(0) and "cancelled" in msg.Name.lower(), 6, "simulated cancellation message")
            check("cancelled" in msg.Name.lower() and "simulated" in msg.Name.lower(), f"Unexpected cancel message: {msg.Name}")
            check("Remove ads" in btn(main_win, "HeaderPremiumButton").Name, "Cancelled purchase must not unlock Premium")

            # Network failure
            invoke(btn(premium, "DevSimNetworkButton"))
            wait_for(lambda: msg.Exists(0) and "could not be reached" in msg.Name, 6, "simulated network failure message")
            check("Remove ads" in btn(main_win, "HeaderPremiumButton").Name, "Network error must not unlock Premium")

            # Purchase reports success, but entitlement is not verifiable: MUST NOT unlock
            invoke(btn(premium, "DevSimUnverifiedButton"))
            wait_for(lambda: msg.Exists(0) and "could not verify" in msg.Name, 6, "simulated unverifiable purchase message")
            check("Remove ads" in btn(main_win, "HeaderPremiumButton").Name, "Unverifiable purchase must never unlock Premium")
            screenshot(premium, "08_premium_sim_unverified.png")

            # Successful simulation: verified entitlement -> Premium active immediately
            invoke(btn(premium, "DevSimSuccessButton"))
            wait_for(lambda: msg.Exists(0) and "verified" in msg.Name.lower(), 6, "simulated success message")
            wait_for(lambda: "Premium active" in btn(main_win, "HeaderPremiumButton").Name, 6, "Premium state on main window")
            check(is_visible_text(main_win, "DevModeBadgeText"), "DEV TEST MODE badge should be visible")
            wait_for(lambda: not is_visible_text(main_win, "BannerPlaceholderText"), 5, "banner hidden immediately after verified Premium")
            screenshot(premium, "09_premium_sim_active.png")
            invoke(btn(premium, "PremiumCloseButton"))
            wait_for(lambda: not premium.Exists(0), 6, "Premium window to close")
            close_settings(settings, save=False)
            time.sleep(1.0)
            check("Premium active · SIM" in btn(main_win, "HeaderPremiumButton").Name, "Main header should show simulated Premium")
            check(not is_visible_text(main_win, "BannerPlaceholderText"), "Banner should stay hidden in Premium")
            sim_file = DATA1 / "dev-simulated-entitlement.json"
            check(sim_file.exists() and read_json(sim_file)["active"] is True, "Dev simulated entitlement file missing")
            screenshot(main_win, "10_main_premium_sim.png")
            return "Cancel/network/unverifiable stayed locked; verified simulation removed ads instantly"

        write_step("Development test mode: simulated purchase flows", step_dev_sim)

        # ------------------------------------------------------------------ 12. simulated Premium persists across restart + reset
        def step_sim_persist_reset():
            nonlocal proc, main_win
            close_app(proc, main_win)
            proc, main_win = launch_app(DATA1)
            wait_for(lambda: "Premium active" in btn(main_win, "HeaderPremiumButton").Name, 10, "simulated Premium after restart")
            check(is_visible_text(main_win, "DevModeBadgeText"), "DEV TEST MODE badge missing after restart")
            check(not is_visible_text(main_win, "BannerPlaceholderText"), "Banner should remain hidden after restart with simulated entitlement")
            invoke(btn(main_win, "HeaderPremiumButton"))
            premium = wait_for(lambda: auto.WindowControl(Name="PixWright Premium") if auto.WindowControl(Name="PixWright Premium").Exists(0) else None, 8, "Premium window")
            time.sleep(0.5)
            invoke(btn(premium, "DevSimResetButton"))
            msg = premium.TextControl(AutomationId="PremiumMessageText")
            wait_for(lambda: msg.Exists(0) and "reset" in msg.Name.lower(), 6, "reset message")
            wait_for(lambda: "Remove ads" in btn(main_win, "HeaderPremiumButton").Name, 6, "free state after simulated reset")
            invoke(btn(premium, "PremiumCloseButton"))
            wait_for(lambda: not premium.Exists(0), 6, "Premium window to close")
            wait_for(lambda: is_visible_text(main_win, "BannerPlaceholderText"), 6, "banner placeholder to return after reset")
            return "Simulated entitlement survived restart; reset returned to Free and restored the banner slot"

        write_step("Simulated Premium persists across restart; reset restores Free", step_sim_persist_reset)

        # ------------------------------------------------------------------ 13. production provider placeholder + dev toggle off
        def step_production_placeholder():
            # Simulation is still enabled from settings; open Premium and verify the production provider is not unlocked.
            settings = open_settings(main_win)
            select(radio(settings, "SettingsNavAdvertising"))
            time.sleep(0.5)
            cb = checkbox(settings, "SettingsDevSimToggle")
            check(cb.GetTogglePattern().ToggleState == 1, "Simulation toggle should still be on")
            toggle(cb)
            time.sleep(2.0)
            check(cb.GetTogglePattern().ToggleState == 0, "Simulation toggle did not turn off")
            close_settings(settings, save=False)
            time.sleep(0.8)
            check(not is_visible_text(main_win, "DevModeBadgeText"), "DEV TEST MODE badge should be hidden when simulation is off")
            check(not (DATA1 / "dev-simulated-entitlement.json").exists(), "Simulated entitlement file should be absent after reset")

            invoke(btn(main_win, "HeaderPremiumButton"))
            premium = wait_for(lambda: auto.WindowControl(Name="PixWright Premium") if auto.WindowControl(Name="PixWright Premium").Exists(0) else None, 8, "Premium window")
            time.sleep(0.5)
            sim_btn = premium.ButtonControl(AutomationId="DevSimSuccessButton")
            check(not (sim_btn.Exists(0) and not sim_btn.IsOffscreen), "Simulation controls must be hidden when simulation is off")
            invoke(btn(premium, "PremiumPurchaseButton"))
            msg = premium.TextControl(AutomationId="PremiumMessageText")
            wait_for(lambda: msg.Exists(0) and "not configured" in msg.Name, 6, "production placeholder message")
            check("not configured" in msg.Name, f"Unexpected production message: {msg.Name}")
            check("Remove ads" in btn(main_win, "HeaderPremiumButton").Name, "Production placeholder must never unlock Premium")
            screenshot(premium, "11_premium_production_not_configured.png")
            invoke(btn(premium, "PremiumCloseButton"))
            wait_for(lambda: not premium.Exists(0), 6, "Premium window to close")
            check(is_visible_text(main_win, "BannerPlaceholderText"), "Banner should still be shown in Free mode")
            return "Production provider with placeholder Store ID refuses purchase and never unlocks"

        write_step("Production provider (placeholder Store ID) never unlocks", step_production_placeholder)

        # ------------------------------------------------------------------ 14. close + verify log clean
        def step_close():
            nonlocal proc, main_win
            close_app(proc, main_win)
            check(proc.poll() is not None, "Application did not exit cleanly")
            log = read_log(DATA1)
            check("[ERROR]" not in log, f"Error entries found in log:\n{log}")
            return "Closed without errors; log contains no [ERROR] entries"

        write_step("Clean shutdown + error log check", step_close)

        return 0
    except TestFailure:
        print("\nTEST RUN ABORTED BY FAILURE", flush=True)
        traceback.print_exc()
        if main_win is not None and main_win.Exists(0):
            try:
                screenshot(main_win, "failure_main.png")
            except Exception:
                pass
        close_app(proc, main_win if main_win is not None else None)
        return 1
    except Exception:
        print("\nUNEXPECTED TEST ERROR", flush=True)
        traceback.print_exc()
        close_app(proc, main_win if main_win is not None else None)
        return 2
    finally:
        (ART / "ui_results.json").write_text(json.dumps(RESULTS, indent=2, ensure_ascii=False), encoding="utf-8")
        passed = sum(1 for r in RESULTS if r["passed"])
        print(f"\nUI results: {passed}/{len(RESULTS)} steps passed", flush=True)


if __name__ == "__main__":
    sys.exit(main())
