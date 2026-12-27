import re
import urllib.request

pkgs = [
    ("skiasharp", "3.119.1"),
    ("skiasharp.nativeassets.win32", "3.119.1"),
    ("microsoft.web.webview2", "1.0.4443.33"),
    ("xunit", "2.9.2"),
    ("xunit.runner.visualstudio", "2.8.2"),
    ("microsoft.net.test.sdk", "17.11.1"),
]
for name, ver in pkgs:
    url = f"https://api.nuget.org/v3-flatcontainer/{name}/{ver}/{name}.nuspec"
    try:
        text = urllib.request.urlopen(url, timeout=30).read().decode("utf-8", "replace")
        def grab(tag):
            m = re.search(rf"<{tag}[^>]*>(.*?)</{tag}>", text, re.S)
            return re.sub(r"\s+", " ", m.group(1)).strip() if m else None
        print(name, ver)
        print("  license:", grab("license"), "| licenseUrl:", grab("licenseUrl"))
        print("  project:", grab("projectUrl"), "| copyright:", grab("copyright"))
    except Exception as exc:
        print(name, "ERROR", repr(exc))
