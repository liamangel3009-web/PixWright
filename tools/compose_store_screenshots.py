"""Compose 1920×1080 Microsoft Store screenshots from real PixWright Release captures."""
from __future__ import annotations

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
RAW = ROOT / "assets" / "screenshots" / "raw"
OUT = ROOT / "assets" / "store" / "screenshots"
LOGO = ROOT / "src" / "PixWright" / "Assets" / "logo.png"
OUT.mkdir(parents=True, exist_ok=True)

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_SEMI = r"C:\Windows\Fonts\seguisb.ttf"
FONT_REG = r"C:\Windows\Fonts\segoeui.ttf"

W, H = 1920, 1080


def font(path: str, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(path, size)


def gradient(w: int, h: int, c1, c2, c3, angle: float = 0.6) -> Image.Image:
    small_w, small_h = 96, 54
    img = Image.new("RGB", (small_w, small_h))
    px = img.load()
    for y in range(small_h):
        for x in range(small_w):
            tx, ty = x / (small_w - 1), y / (small_h - 1)
            t = min(1.0, max(0.0, tx * angle + ty * (1 - angle)))
            if t < 0.5:
                u = t / 0.5
                c = tuple(int(c1[i] + (c2[i] - c1[i]) * u) for i in range(3))
            else:
                u = (t - 0.5) / 0.5
                c = tuple(int(c2[i] + (c3[i] - c2[i]) * u) for i in range(3))
            px[x, y] = c
    return img.resize((w, h), Image.Resampling.BICUBIC).convert("RGBA")


def glow(size: int, color: tuple[int, int, int], alpha: int = 80) -> Image.Image:
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    w, h = size
    d.ellipse((w * 0.12, h * 0.12, w * 0.88, h * 0.88), fill=(*color, alpha))
    return layer.filter(ImageFilter.GaussianBlur(size[0] * 0.08))


def wrap_text(draw: ImageDraw.ImageDraw, text: str, font_obj, max_width: int) -> list[str]:
    words = text.split()
    lines, current = [], ""
    for word in words:
        trial = (current + " " + word).strip()
        if draw.textlength(trial, font=font_obj) <= max_width or not current:
            current = trial
        else:
            lines.append(current)
            current = word
    if current:
        lines.append(current)
    return lines


def rounded_window(img: Image.Image, radius: int = 16) -> Image.Image:
    img = img.convert("RGBA")
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, img.width - 1, img.height - 1), radius=radius, fill=255)
    img.putalpha(mask)
    return img


def paste_with_shadow(canvas: Image.Image, win: Image.Image, x: int, y: int, dark: bool, radius: int = 16) -> None:
    win = rounded_window(win, radius)
    pad = 60
    shadow = Image.new("RGBA", (win.width + pad * 2, win.height + pad * 2), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    shadow_color = (0, 0, 0, 150 if dark else 70)
    sd.rounded_rectangle((pad, pad + 14, pad + win.width, pad + win.height + 14), radius=radius, fill=shadow_color)
    shadow = shadow.filter(ImageFilter.GaussianBlur(22))
    canvas.alpha_composite(shadow, (x - pad, y - pad))
    canvas.alpha_composite(win, (x, y))
    # subtle border
    border = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    bd = ImageDraw.Draw(border)
    outline = (255, 255, 255, 26) if dark else (255, 255, 255, 210)
    bd.rounded_rectangle((x, y, x + win.width - 1, y + win.height - 1), radius=radius, outline=outline, width=2)
    canvas.alpha_composite(border)


def compose(
    out_name: str,
    raw_name: str,
    headline: str,
    bullets: list[str],
    dark: bool = False,
    win_height: int = 900,
    window_y: int = 112,
    left_margin: int = 88,
    right_margin: int = 56,
) -> None:
    if dark:
        bg = gradient(W, H, (12, 14, 23), (18, 16, 34), (10, 17, 34), angle=0.55)
    else:
        bg = gradient(W, H, (248, 249, 255), (238, 240, 253), (247, 242, 255), angle=0.6)

    # Decorative blobs
    bg.alpha_composite(glow((900, 900), (108, 92, 246), 60 if dark else 46), (1180, -260))
    bg.alpha_composite(glow((760, 760), (59, 130, 246), 54 if dark else 40), (-230, 620))
    bg.alpha_composite(glow((520, 520), (236, 72, 153), 30 if dark else 22), (1480, 760))

    # Window on the right, scaled to fit
    win = Image.open(RAW / raw_name).convert("RGBA")
    max_w = W - left_margin - right_margin - 460
    scale = min(win_height / win.height, max_w / win.width)
    nw, nh = int(win.width * scale), int(win.height * scale)
    win_scaled = win.resize((nw, nh), Image.Resampling.LANCZOS)
    region_left = left_margin + 470
    region_right = W - right_margin
    wx = region_left + (region_right - region_left - nw) // 2
    wy = window_y + (win_height - nh) // 2
    paste_with_shadow(bg, win_scaled, wx, wy, dark=dark, radius=max(10, int(16 * scale)))

    draw = ImageDraw.Draw(bg)
    text_primary = (243, 245, 252) if dark else (20, 24, 43)
    text_secondary = (176, 184, 205) if dark else (88, 96, 121)
    accent = (139, 140, 255) if dark else (91, 91, 246)
    accent_soft = (44, 46, 96, 190) if dark else (232, 234, 255, 255)

    # Brand header
    logo = Image.open(LOGO).convert("RGBA").resize((56, 56), Image.Resampling.LANCZOS)
    bg.alpha_composite(logo, (left_margin, 54))
    draw = ImageDraw.Draw(bg)
    draw.text((left_margin + 70, 58), "PixWright", font=font(FONT_BOLD, 30), fill=text_primary)
    draw.text((left_margin + 72, 92), "Image Converter & Compressor", font=font(FONT_REG, 16), fill=text_secondary)

    # Headline
    y = 176
    head_font = font(FONT_BOLD, 50)
    for line in wrap_text(draw, headline, head_font, 400):
        draw.text((left_margin, y), line, font=head_font, fill=text_primary)
        y += 60

    # Accent underline
    draw.rounded_rectangle((left_margin, y + 10, left_margin + 74, y + 16), radius=3, fill=accent)
    y += 54

    # Bullets
    bullet_font = font(FONT_SEMI, 22)
    for bullet in bullets:
        draw.ellipse((left_margin + 2, y + 10, left_margin + 14, y + 22), fill=accent)
        lines = wrap_text(draw, bullet, bullet_font, 350)
        for line in lines:
            draw.text((left_margin + 28, y), line, font=bullet_font, fill=text_primary)
            y += 31
        y += 17

    # Bottom badge
    badge_text = "Windows 10 & 11  ·  x64  ·  Free to download"
    badge_font = font(FONT_SEMI, 18)
    bw = int(draw.textlength(badge_text, font=badge_font)) + 40
    by = H - 86
    draw.rounded_rectangle((left_margin, by, left_margin + bw, by + 44), radius=22, fill=accent_soft)
    draw.text((left_margin + 20, by + 10), badge_text, font=badge_font, fill=accent if dark else (68, 66, 220))

    bg.convert("RGB").save(OUT / out_name, "PNG", optimize=True)
    print("composed", out_name, f"window={nw}x{nh} at ({wx},{wy})")


def main() -> None:
    compose(
        "01-convert-compress-resize.png",
        "main_converted_light.png",
        "Convert, compress & resize in seconds",
        ["JPG · PNG · WebP · BMP — every direction", "Real before/after savings and sizes", "100% local — originals stay untouched"],
    )
    compose(
        "02-batch-queue.png",
        "main_queue_light.png",
        "Your whole queue, handled in one go",
        ["Batch convert, compress and resize", "Drag & drop files or folders", "Per-file progress · cancel anytime"],
    )
    compose(
        "03-light-and-dark.png",
        "main_dark.png",
        "A clean workspace — in Light or Dark",
        ["Presets for Email, Web, Social, HD, Full HD & 4K", "Transparency, EXIF orientation and custom backgrounds", "No upscaling unless you allow it"],
        dark=True,
    )
    compose(
        "04-remove-ads-premium.png",
        "premium_free.png",
        "Remove all ads forever — €1.99",
        ["One-time Microsoft Store purchase", "No subscription, no recurring charges", "Every image tool stays free"],
        win_height=900,
        window_y=108,
    )
    compose(
        "05-privacy-consent.png",
        "consent.png",
        "You choose first",
        ["No ad is loaded until you allow it", "No pop-ups, no full-screen ads, none while converting", "Change your choice anytime in Settings"],
        win_height=880,
        window_y=118,
    )
    compose(
        "06-settings.png",
        "settings_compression.png",
        "Tune quality, resizing & defaults",
        ["Quality presets from maximum to smallest file", "Aspect-ratio lock and upscaling guard", "Light & Dark themes with local settings"],
        win_height=880,
        window_y=118,
    )


if __name__ == "__main__":
    main()
