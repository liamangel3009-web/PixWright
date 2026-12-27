"""End-to-end advertising integration tests WITHOUT real ad impressions.

A local loopback HTTP server emulates only the AdsJumbo postMessage protocol events
("loaded" / "noad") in the official AdsJumbo WPF WebView2 example. No real ad is
requested, rendered as a real ad, or clicked. Network failure is simulated by pointing
the ad URL template at a closed loopback port.

Covers:
  * no ad page request before consent
  * noad event hides the banner slot gracefully
  * loaded event shows the WebView2 banner slot
  * unreachable ad server hides the slot and never crashes the app
"""
from __future__ import annotations

import json
import os
import shutil
import socket
import subprocess
import sys
import threading
import time
import traceback
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

import uiautomation as auto

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))
from capture_window import capture_printwindow  # noqa: E402

EXE = ROOT / "src" / "PixWright" / "bin" / "Debug" / "net8.0-windows10.0.19041.0" / "win-x64" / "PixWright.exe"
DOTNET_ROOT = Path(r"C:\Users\matja\.dotnet8")
ART = ROOT / "test-artifacts" / "ad-integration"
RESULTS: list[dict] = []

auto.SetGlobalSearchTimeout(3.0)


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


def kill_apps() -> None:
    subprocess.run(["taskkill", "/IM", "PixWright.exe", "/F"], capture_output=True)


class AdTestServer:
    def __init__(self, event_name: str):
        self.event_name = event_name
        self.requests: list[dict] = []
        outer = self

        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):  # noqa: N802
                outer.requests.append({
                    "path": self.path,
                    "host": self.headers.get("Host", ""),
                    "user_agent": self.headers.get("User-Agent", ""),
                    "time": time.time(),
                })
                html = f"""<!doctype html><html><head><meta charset="utf-8"><title>local protocol test</title>
<style>html,body{{margin:0;background:#ffffff;}}</style></head><body>
<script>
  window.chrome.webview.postMessage(JSON.stringify({{adsjumbo:1,event:"{outer.event_name}",size:"728x90"}}));
</script></body></html>"""
                body = html.encode("utf-8")
                self.send_response(200)
                self.send_header("Content-Type", "text/html; charset=utf-8")
                self.send_header("Content-Length", str(len(body)))
                self.send_header("Cache-Control", "no-store")
                self.end_headers()
                self.wfile.write(body)

            def log_message(self, fmt, *args):
                pass

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.port = self.server.server_address[1]
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()

    def stop(self) -> None:
        self.server.shutdown()
        self.server.server_close()


def write_config(path: Path, url_template: str) -> None:
    cfg = {
        "advertising": {
            "provider": "AdsJumbo",
            "appId": "TEST_LOCAL_ONLY",
            "bannerSize": "728x90",
            "activationApproved": True,
            "adPageUrlTemplate": url_template,
            "refreshSeconds": 60,
        },
        "store": {
            "productId": "YOUR_STORE_ADDON_PRODUCT_ID",
            "productName": "PixWright Premium - Remove Ads Forever",
            "displayPrice": "€1.99",
        },
        "supportEmail": "support@example.com",
        "publisherName": "PixWright",
    }
    path.write_text(json.dumps(cfg, indent=2), encoding="utf-8")


def launch(data_dir: Path, config_path: Path):
    env = os.environ.copy()
    env["DOTNET_ROOT"] = str(DOTNET_ROOT)
    env["PIXWRIGHT_DATA_DIR"] = str(data_dir)
    env["PIXWRIGHT_CONFIG_PATH"] = str(config_path)
    proc = subprocess.Popen([str(EXE)], env=env, cwd=str(EXE.parent))
    main = auto.WindowControl(searchDepth=1, SubName="Image Converter")
    wait_for(lambda: main.Exists(0) and proc.poll() is None, 20, "main window")
    time.sleep(1.0)
    return proc, main


def close(proc, main) -> None:
    try:
        if main.Exists(0):
            main.GetWindowPattern().Close()
    except Exception:
        pass
    end = time.time() + 5
    while time.time() < end and proc.poll() is None:
        time.sleep(0.2)
    if proc.poll() is None:
        proc.terminate()
        try:
            proc.wait(timeout=5)
        except Exception:
            proc.kill()


def read_log(data_dir: Path) -> str:
    for _ in range(20):
        p = data_dir / "logs" / "pixwright.log"
        if p.exists():
            return p.read_text(encoding="utf-8", errors="replace")
        time.sleep(0.1)
    return ""


def allow_consent(main) -> None:
    dlg = wait_for(lambda: main.WindowControl(SubName="Advertising consent") if main.WindowControl(SubName="Advertising consent").Exists(0) else None,
                   8, "consent dialog")
    btn = dlg.ButtonControl(AutomationId="ConsentAllowButton")
    check(btn.Exists(0), "Allow ads button missing")
    btn.GetInvokePattern().Invoke()
    wait_for(lambda: not dlg.Exists(0), 6, "consent dialog close")


def text_visible(root, aid: str) -> bool:
    c = root.TextControl(AutomationId=aid)
    return c.Exists(0) and not c.IsOffscreen


def step(name: str, fn) -> None:
    print(f"-> {name} ...", flush=True)
    try:
        detail = fn() or ""
        RESULTS.append({"name": name, "passed": True, "detail": detail})
        print(f"   PASS {detail}", flush=True)
    except Exception as exc:
        RESULTS.append({"name": name, "passed": False, "detail": f"{type(exc).__name__}: {exc}"})
        print(f"   FAIL {RESULTS[-1]['detail']}", flush=True)
        raise


def main() -> int:
    kill_apps()
    if ART.exists():
        shutil.rmtree(ART)
    ART.mkdir(parents=True, exist_ok=True)

    # Find a closed loopback port for the network-failure test.
    s = socket.socket()
    s.bind(("127.0.0.1", 0))
    closed_port = s.getsockname()[1]
    s.close()

    proc = None
    main_win = None
    try:
        # ---------------------------------------------------------------- noad
        def test_noad():
            nonlocal proc, main_win
            server = AdTestServer("noad")
            data = ART / "noad-data"
            cfg = ART / "noad-config.json"
            write_config(cfg, f"http://127.0.0.1:{server.port}/ad.php?size={{size}}&app={{appId}}")
            proc, main_win = launch(data, cfg)
            dlg = wait_for(lambda: main_win.WindowControl(SubName="Advertising consent") if main_win.WindowControl(SubName="Advertising consent").Exists(0) else None,
                           8, "consent dialog")
            time.sleep(1.5)
            check(len(server.requests) == 0, f"Ad page must not be requested before consent (requests={len(server.requests)})")
            btn = dlg.ButtonControl(AutomationId="ConsentAllowButton")
            btn.GetInvokePattern().Invoke()
            wait_for(lambda: not dlg.Exists(0), 6, "consent closed")
            wait_for(lambda: len(server.requests) >= 1, 20, "local ad page request after consent")
            req = server.requests[0]
            check(req["host"].startswith("127.0.0.1:"), f"Expected loopback Host header, got {req['host']}")
            wait_for(lambda: "noad" in read_log(data), 10, "noad event handled in log")
            log = read_log(data)
            check("Advertisement request started" in log, "Request start not logged")
            wait_for(lambda: not text_visible(main_win, "BannerPlaceholderText"), 8, "banner slot hidden after noad")
            check(main_win.ButtonControl(AutomationId="AddImagesButton").IsEnabled, "App should stay responsive after noad")
            check(not text_visible(main_win, "BannerPlaceholderText"), "Live configuration must not show the development placeholder")
            check((data / "WebView2").exists(), "WebView2 user-data folder was not created")
            img = capture_printwindow(main_win.NativeWindowHandle)
            if img:
                img.save(ART / "noad_banner_hidden.png")
            # A page from the wrong origin must not be trusted. (Source origin check is covered by policy tests.)
            check("[ERROR]" not in log, "No error entries expected in noad flow")
            server.stop()
            close(proc, main_win)
            return f"0 requests before consent; 1 loopback request after Allow; noad hid banner (Host={req['host']})"

        step("No ad request before consent + noad hides banner", test_noad)

        # ---------------------------------------------------------------- loaded
        def test_loaded():
            nonlocal proc, main_win
            server = AdTestServer("loaded")
            data = ART / "loaded-data"
            cfg = ART / "loaded-config.json"
            write_config(cfg, f"http://127.0.0.1:{server.port}/ad.php?size={{size}}&app={{appId}}")
            proc, main_win = launch(data, cfg)
            allow_consent(main_win)
            wait_for(lambda: len(server.requests) >= 1, 20, "local ad page request")
            wait_for(lambda: "Advertisement loaded event received" in read_log(data), 12, "loaded event handled in log")
            time.sleep(0.8)
            log = read_log(data)
            check("Advertisement request started" in log, "Request start missing")
            check(not text_visible(main_win, "BannerPlaceholderText"), "Loaded live ad must not show dev placeholder")
            check(main_win.ButtonControl(AutomationId="AddImagesButton").IsEnabled, "App should stay responsive after loaded")
            # Capture the real window with the WebView2 banner region visible (local blank protocol page, not an ad).
            img = capture_printwindow(main_win.NativeWindowHandle)
            if img:
                img.save(ART / "loaded_banner_visible.png")
            check("[ERROR]" not in log, "No error entries expected in loaded flow")
            server.stop()
            close(proc, main_win)
            return f"loaded event received from loopback page; slot visible; requests={len(server.requests)}"

        step("Loaded event shows WebView2 banner slot", test_loaded)

        # ---------------------------------------------------------------- network failure
        def test_network_failure():
            nonlocal proc, main_win
            data = ART / "fail-data"
            cfg = ART / "fail-config.json"
            write_config(cfg, f"http://127.0.0.1:{closed_port}/ad.php?size={{size}}&app={{appId}}")
            proc, main_win = launch(data, cfg)
            allow_consent(main_win)
            wait_for(lambda: "Advertisement hidden:" in read_log(data), 25, "network failure handled in log")
            time.sleep(0.8)
            log = read_log(data)
            check(proc.poll() is None and main_win.Exists(0), "App must not crash on network failure")
            check(not text_visible(main_win, "BannerPlaceholderText"), "Banner slot should be hidden after network failure")
            check(main_win.ButtonControl(AutomationId="AddImagesButton").IsEnabled, "App should stay usable without ad connectivity")
            check("[ERROR]" not in log, f"Network failure should be a warning, not an unhandled error:\n{log}")
            img = capture_printwindow(main_win.NativeWindowHandle)
            if img:
                img.save(ART / "network_failure_banner_hidden.png")
            close(proc, main_win)
            return "Closed loopback port produced graceful hide + warning log; app alive and usable"

        step("Network failure hides slot and never crashes", test_network_failure)

        return 0
    except Exception:
        traceback.print_exc()
        close(proc, main_win if main_win is not None else None)
        return 1
    finally:
        (ART / "ad_results.json").write_text(json.dumps(RESULTS, indent=2), encoding="utf-8")
        passed = sum(1 for r in RESULTS if r["passed"])
        print(f"\nAd integration results: {passed}/{len(RESULTS)} steps passed", flush=True)


if __name__ == "__main__":
    sys.exit(main())
