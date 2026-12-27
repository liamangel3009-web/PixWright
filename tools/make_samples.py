"""Generate realistic sample images for manual testing, UI tests and screenshots."""
from __future__ import annotations

import math
import random
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
SAMPLES = ROOT / "samples"
SAMPLES.mkdir(exist_ok=True)

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_REG = r"C:\Windows\Fonts\segoeui.ttf"


def landscape(w: int, h: int, palette: int, label: str) -> Image.Image:
    """Create a scenic gradient 'photo' with hills, sun/moon, clouds and a caption."""
    palettes = [
        ((31, 58, 138), (76, 110, 245), (255, 170, 110), (255, 226, 150)),
        ((13, 78, 99), (32, 164, 178), (154, 230, 180), (255, 236, 179)),
        ((74, 20, 140), (190, 24, 93), (251, 146, 60), (254, 240, 138)),
        ((17, 24, 39), (55, 65, 81), (129, 140, 248), (224, 231, 255)),
        ((6, 78, 59), (16, 185, 129), (253, 224, 71), (255, 247, 237)),
        ((67, 56, 202), (139, 92, 246), (244, 114, 182), (254, 215, 170)),
    ]
    c1, c2, c3, sun = palettes[palette % len(palettes)]
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        ty = y / max(1, h - 1)
        for x in range(w):
            tx = x / max(1, w - 1)
            t = min(1.0, max(0.0, ty * 0.78 + (1 - tx) * 0.12 + 0.05 * math.sin(tx * 6 + palette)))
            if t < 0.55:
                u = t / 0.55
                col = tuple(int(c1[i] + (c2[i] - c1[i]) * u) for i in range(3))
            else:
                u = (t - 0.55) / 0.45
                col = tuple(int(c2[i] + (c3[i] - c2[i]) * u) for i in range(3))
            px[x, y] = col

    d = ImageDraw.Draw(img, "RGBA")
    # Sun
    sx, sy, sr = int(w * 0.72), int(h * 0.30), int(min(w, h) * 0.09)
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((sx - sr * 2.2, sy - sr * 2.2, sx + sr * 2.2, sy + sr * 2.2), fill=(*sun, 90))
    glow = glow.filter(ImageFilter.GaussianBlur(sr * 0.8))
    img = Image.alpha_composite(img.convert("RGBA"), glow)
    d = ImageDraw.Draw(img, "RGBA")
    d.ellipse((sx - sr, sy - sr, sx + sr, sy + sr), fill=(*sun, 255))

    # Clouds
    random.seed(palette * 13 + 5)
    for i in range(5):
        cx = random.randint(int(w * 0.05), int(w * 0.85))
        cy = random.randint(int(h * 0.10), int(h * 0.42))
        cw = random.randint(int(w * 0.07), int(w * 0.16))
        ch = max(8, int(cw * 0.28))
        for k in range(4):
            ox = cx + k * int(cw * 0.28)
            oy = cy + random.randint(-ch // 3, ch // 3)
            d.ellipse((ox, oy, ox + cw, oy + ch), fill=(255, 255, 255, random.randint(50, 110)))

    # Layered hills
    layers = [
        (0.58, (20, 30, 70, 140), 0.10, 1.2),
        (0.68, (15, 23, 52, 190), 0.08, 2.1),
        (0.80, (8, 13, 32, 235), 0.06, 3.0),
    ]
    for base, color, amp, freq in layers:
        pts = [(0, h)]
        for x in range(0, w + 8, 8):
            tx = x / w
            y = h * base - h * amp * (math.sin(tx * math.pi * freq + palette) * 0.6 + math.sin(tx * math.pi * freq * 2.3 + 1.3) * 0.4)
            pts.append((x, int(y)))
        pts.append((w, h))
        d.polygon(pts, fill=color)

    # Subtle grain
    noise = Image.effect_noise((w, h), 18).convert("L").filter(ImageFilter.GaussianBlur(0.5))
    overlay = Image.merge("RGBA", (noise, noise, noise, Image.new("L", (w, h), 14)))
    img = Image.alpha_composite(img, overlay)
    d = ImageDraw.Draw(img, "RGBA")
    # Caption chip
    try:
        font = ImageFont.truetype(FONT_BOLD, max(14, int(h * 0.035)))
    except Exception:
        font = ImageFont.load_default()
    tw = d.textlength(label, font=font)
    pad = int(h * 0.018)
    d.rounded_rectangle((int(w * 0.045), int(h * 0.045), int(w * 0.045) + tw + pad * 2, int(h * 0.045) + int(h * 0.035) + pad * 2), radius=pad, fill=(10, 14, 30, 150))
    d.text((int(w * 0.045) + pad, int(h * 0.045) + pad * 0.6), label, font=font, fill=(255, 255, 255, 240))
    return img.convert("RGB")


def badge(w: int, h: int) -> Image.Image:
    """Transparent PNG with a badge logo and soft shapes."""
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img, "RGBA")
    d.ellipse((w * 0.08, h * 0.08, w * 0.08 + h * 0.84, h * 0.92), fill=(30, 43, 38, 245))
    d.ellipse((w * 0.08 + h * 0.15, h * 0.08 + h * 0.15, w * 0.08 + h * 0.84 - h * 0.15, h * 0.92 - h * 0.15), fill=(243, 238, 228, 250))
    d.ellipse((w * 0.08 + h * 0.26, h * 0.08 + h * 0.26, w * 0.08 + h * 0.84 - h * 0.26, h * 0.92 - h * 0.26), fill=(192, 70, 43, 255))
    try:
        font = ImageFont.truetype(r"C:\Windows\Fonts\georgiab.ttf", int(h * 0.26))
    except Exception:
        font = ImageFont.load_default()
    d.text((w * 0.5, h * 0.5), "PW", font=font, fill=(243, 238, 228, 255), anchor="mm")
    return img


def main() -> None:
    specs = [
        ("alpine_sunrise.jpg", 1920, 1080, 0, "Alpine Sunrise"),
        ("coastal_dream.jpg", 1600, 1200, 1, "Coastal Dream"),
        ("desert_dusk.webp", 1400, 1050, 2, "Desert Dusk"),
        ("midnight_lake.png", 1800, 1200, 3, "Midnight Lake"),
        ("forest_mist.jpg", 1280, 960, 4, "Forest Mist"),
        ("violet_peaks.png", 2560, 1440, 5, "Violet Peaks"),
    ]
    for name, w, h, pal, label in specs:
        img = landscape(w, h, pal, label)
        path = SAMPLES / name
        if name.endswith(".jpg"):
            img.save(path, "JPEG", quality=94, optimize=True)
        elif name.endswith(".webp"):
            img.save(path, "WEBP", quality=92, method=4)
        else:
            img.save(path, "PNG", optimize=True)
        print("wrote", path.name, path.stat().st_size)

    # Transparent badge PNG and BMP variant
    b = badge(900, 900)
    b.save(SAMPLES / "pixwright_badge.png", "PNG", optimize=True)
    b2 = badge(640, 480) if False else None

    # BMP (opaque, generated from a landscape)
    bmp = landscape(1024, 768, 4, "BMP Postcard").convert("RGB")
    bmp.save(SAMPLES / "postcard.bmp", "BMP")
    print("wrote postcard.bmp", (SAMPLES / "postcard.bmp").stat().st_size)

    # Portrait with EXIF orientation 6 (stored landscape, shown portrait)
    portrait = landscape(1200, 900, 2, "Portrait (EXIF rotated)").rotate(90, expand=True)
    # Rotate back so stored pixels are landscape; EXIF Orientation=6 tells viewers to rotate 90 CW.
    stored = portrait.rotate(-90, expand=True)
    exif = stored.getexif()
    exif[274] = 6
    stored.save(SAMPLES / "exif_portrait.jpg", "JPEG", quality=92, exif=exif)
    print("wrote exif_portrait.jpg")

    # Unicode filename
    uni = landscape(1200, 800, 1, "Čšž lešnik")
    uni.save(SAMPLES / "Čšž poletni lešnik 你好.jpg", "JPEG", quality=90, optimize=True)
    print("wrote unicode sample")


if __name__ == "__main__":
    main()
