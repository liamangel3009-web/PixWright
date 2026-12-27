"""Generate the original PixWright brand marks, icons and tile artwork.

All artwork is drawn procedurally with Pillow (MIT-CMU license) from scratch:
a deep spruce tile, cream crop marks (a picture frame), a cream "W" that doubles
as a mountain ridge, and a vermilion sun. No stock icons, no AI images.
"""
from __future__ import annotations

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
APP_ASSETS = ROOT / "src" / "PixWright" / "Assets"
ASSETS = ROOT / "assets"
PKG_ASSETS = ROOT / "packaging" / "Assets"
STORE_ASSETS = ASSETS / "store"

for folder in (APP_ASSETS, ASSETS, PKG_ASSETS, STORE_ASSETS, ASSETS / "screenshots"):
    folder.mkdir(parents=True, exist_ok=True)

SPRUCE = (30, 43, 38)
SPRUCE_HI = (39, 55, 48)
PAPER = (243, 238, 228)
VERMILION = (210, 82, 53)
INK = (31, 28, 23)
MUTED = (107, 97, 82)


def load_font(candidates: list[str], size: int) -> ImageFont.FreeTypeFont:
    for name in candidates:
        path = Path(r"C:\Windows\Fonts") / name
        if path.exists():
            return ImageFont.truetype(str(path), size)
    return ImageFont.load_default()


def rounded_mask(size: int, radius: int) -> Image.Image:
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    return mask


def make_tile_background(size: int) -> Image.Image:
    """Subtle two-tone spruce gradient (top-left lighter, bottom-right deeper)."""
    n = 256
    small = Image.new("RGB", (n, n))
    px = small.load()
    for y in range(n):
        for x in range(n):
            t = (x + y) / (2 * (n - 1))
            px[x, y] = tuple(int(SPRUCE_HI[i] + (SPRUCE[i] - SPRUCE_HI[i]) * t) for i in range(3))
    return small.resize((size, size), Image.BICUBIC).convert("RGBA")


def draw_mark(img: Image.Image) -> None:
    """Draw the PixWright mark onto a square RGBA image."""
    S = img.width
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    # Picture-frame crop marks (four corners)
    margin = 0.145 * S
    arm = 0.092 * S
    thick = 0.036 * S
    r = thick / 2
    corners = [
        (margin, margin, 1, 1),
        (S - margin, margin, -1, 1),
        (margin, S - margin, 1, -1),
        (S - margin, S - margin, -1, -1),
    ]
    for cx, cy, dx, dy in corners:
        x0, x1 = sorted((cx, cx + dx * arm))
        y0, y1 = sorted((cy, cy + dy * thick))
        d.rounded_rectangle((x0, y0, x1, y1), radius=r, fill=PAPER)
        x0, x1 = sorted((cx, cx + dx * thick))
        y0, y1 = sorted((cy, cy + dy * arm))
        d.rounded_rectangle((x0, y0, x1, y1), radius=r, fill=PAPER)

    # "W" / mountain ridge in cream
    w = int(0.075 * S)
    pts = [
        (0.305 * S, 0.400 * S),
        (0.398 * S, 0.655 * S),
        (0.500 * S, 0.475 * S),
        (0.602 * S, 0.655 * S),
        (0.695 * S, 0.400 * S),
    ]
    d.line(pts, fill=PAPER, width=w, joint="curve")
    for px, py in (pts[0], pts[-1]):
        d.ellipse((px - w / 2, py - w / 2, px + w / 2, py + w / 2), fill=PAPER)

    # Vermilion sun above the right peak
    sx, sy, sr = 0.712 * S, 0.292 * S, 0.054 * S
    d.ellipse((sx - sr, sy - sr, sx + sr, sy + sr), fill=VERMILION)

    img.alpha_composite(layer)


def render_logo(size: int, rounded: bool = True, transparent_bg: bool = False) -> Image.Image:
    """Render the PixWright icon at a square size."""
    S = size * 2
    if transparent_bg:
        base = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    else:
        base = make_tile_background(S)
        if rounded:
            base.putalpha(rounded_mask(S, int(S * 0.23)))
    draw_mark(base)
    return base.resize((size, size), Image.LANCZOS)


def text_size(d: ImageDraw.ImageDraw, text: str, font) -> tuple[int, int]:
    box = d.textbbox((0, 0), text, font=font)
    return box[2] - box[0], box[3] - box[1]


def render_tile(w: int, h: int, rounded: bool = True, with_text: bool = True) -> Image.Image:
    """Paper-coloured editorial tile with the mark and the PixWright wordmark."""
    scale = 2
    W, H = w * scale, h * scale
    tile = Image.new("RGBA", (W, H), (*PAPER, 255))
    if rounded:
        mask = Image.new("L", (W, H), 0)
        ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H - 1), radius=int(min(W, H) * 0.16), fill=255)
        tile.putalpha(mask)
    if with_text:
        mark = render_logo(int(H * 0.66), rounded=True)
        gx, gy = int(W * 0.065), (H - mark.height) // 2
        tile.alpha_composite(mark, (gx, gy))
        d = ImageDraw.Draw(tile)
        title_font = load_font(["georgiab.ttf", "georgia.ttf", "segoeuib.ttf"], int(H * 0.255))
        sub_font = load_font(["segoeuib.ttf", "georgia.ttf"], int(H * 0.058))
        tx = gx + mark.width + int(W * 0.045)
        _, th = text_size(d, "PixWright", title_font)
        ty = int(H * 0.30)
        d.text((tx, ty), "PixWright", font=title_font, fill=INK)
        d.text((tx + 2, ty + th + int(H * 0.075)), "PICTURES, HANDLED PROPERLY.", font=sub_font, fill=VERMILION)
    return tile.resize((w, h), Image.LANCZOS)


def render_splash(w: int, h: int) -> Image.Image:
    scale = 2
    W, H = w * scale, h * scale
    tile = Image.new("RGBA", (W, H), (*PAPER, 255))
    mark = render_logo(int(H * 0.52), rounded=True)
    tile.alpha_composite(mark, ((W - mark.width) // 2, int(H * 0.14)))
    d = ImageDraw.Draw(tile)
    font = load_font(["georgiab.ttf", "georgia.ttf", "segoeuib.ttf"], int(H * 0.17))
    tw, _ = text_size(d, "PixWright", font)
    d.text(((W - tw) // 2, int(H * 0.70)), "PixWright", font=font, fill=INK)
    return tile.resize((w, h), Image.LANCZOS)


def render_wordmark() -> Image.Image:
    """Wide editorial wordmark for docs / repository headers."""
    W, H = 1240, 360
    img = Image.new("RGBA", (W, H), (*PAPER, 255))
    mark = render_logo(240, rounded=True)
    img.alpha_composite(mark, (70, 60))
    d = ImageDraw.Draw(img)
    title = load_font(["georgiab.ttf", "georgia.ttf", "segoeuib.ttf"], 148)
    tagline = load_font(["georgiai.ttf", "georgia.ttf", "segoeui.ttf"], 44)
    d.text((352, 58), "PixWright", font=title, fill=INK)
    d.text((358, 236), "Pictures, handled properly.", font=tagline, fill=MUTED)
    d.rectangle((358, 304, 466, 309), fill=VERMILION)
    return img


def save_png(img: Image.Image, path: Path) -> None:
    img.save(path, "PNG", optimize=True)


def main() -> None:
    save_png(render_logo(1024), ASSETS / "icon-1024.png")
    save_png(render_logo(512, rounded=True), ASSETS / "logo-glyph-512.png")
    save_png(render_logo(256), APP_ASSETS / "logo.png")
    save_png(render_logo(128), APP_ASSETS / "logo-128.png")

    ico_sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    icon_images = [render_logo(s) for s in ico_sizes]
    icon_images[-1].save(
        APP_ASSETS / "logo.ico",
        format="ICO",
        sizes=[(s, s) for s in ico_sizes],
        append_images=icon_images[:-1],
    )
    (ASSETS / "logo.ico").write_bytes((APP_ASSETS / "logo.ico").read_bytes())

    save_png(render_wordmark(), ASSETS / "logo-wordmark.png")

    # MSIX package tiles
    save_png(render_logo(44), PKG_ASSETS / "Square44x44Logo.png")
    save_png(render_logo(150), PKG_ASSETS / "Square150x150Logo.png")
    save_png(render_logo(310), PKG_ASSETS / "LargeTile.png")
    save_png(render_tile(310, 150), PKG_ASSETS / "Wide310x150Logo.png")
    save_png(render_logo(50), PKG_ASSETS / "StoreLogo.png")
    save_png(render_splash(620, 300), PKG_ASSETS / "SplashScreen.png")
    save_png(render_logo(88), PKG_ASSETS / "Square44x44Logo.scale-200.png")
    save_png(render_logo(300), PKG_ASSETS / "Square150x150Logo.scale-200.png")
    save_png(render_tile(620, 300), PKG_ASSETS / "Wide310x150Logo.scale-200.png")
    save_png(render_logo(100), PKG_ASSETS / "StoreLogo.scale-200.png")

    # Store listing art (dormant; kept consistent)
    save_png(render_logo(300), STORE_ASSETS / "StoreLogo-300.png")
    save_png(render_tile(1080, 1080, rounded=False, with_text=True), STORE_ASSETS / "BoxArt-1080.png")
    save_png(render_tile(720, 1080, rounded=False, with_text=True), STORE_ASSETS / "PosterArt-720x1080.png")
    save_png(render_tile(2400, 1200, rounded=False, with_text=True), STORE_ASSETS / "HeroArt-2400x1200.png")

    print("Assets generated.")


if __name__ == "__main__":
    main()
