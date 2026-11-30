"""Upgrade AuraDesk v1.4.0 Library:
1. 4K UHD (3840x2160) volumetric mesh & glass-ribbon wallpapers for the 12 offline themes + WebP thumbnails.
2. 3D Frosted Glass / macOS Depth Folder Icons for the first 6 packs (graphite, ocean, emerald, coral, lavender, snow).
3. Updates width/height/preview/sha256 in public/library/catalog.json in-place without disturbing cloud collections.
"""
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "public" / "library"
CATALOG_PATH = OUT / "catalog.json"

THEMES = [
    ("obsidian", "#64748b", "#1e293b", "#94a3b8", "Dark"),
    ("midnight", "#3b82f6", "#1d4ed8", "#38bdf8", "Dark"),
    ("aurora", "#2dd4bf", "#0f766e", "#818cf8", "Dark"),
    ("forest", "#22c55e", "#15803d", "#34d399", "Dark"),
    ("ocean", "#06b6d4", "#0369a1", "#60a5fa", "Dark"),
    ("sunset", "#fb7185", "#be123c", "#f59e0b", "Dark"),
    ("sakura", "#ec4899", "#f472b6", "#fbcfe8", "Light"),
    ("sandstone", "#d6a76c", "#b45309", "#fde68a", "Light"),
    ("snow", "#38bdf8", "#7dd3fc", "#e0f2fe", "Light"),
    ("lavender", "#a78bfa", "#7c3aed", "#f0abfc", "Light"),
    ("synthwave", "#d946ef", "#7e22ce", "#22d3ee", "Dark"),
    ("monochrome", "#a3a3a3", "#525252", "#e5e5e5", "Dark"),
]

PACKS = [
    ("graphite", "#64748b", "#334155"),
    ("ocean", "#06b6d4", "#0284c7"),
    ("emerald", "#22c55e", "#059669"),
    ("coral", "#fb7185", "#e11d48"),
    ("lavender", "#a78bfa", "#7c3aed"),
    ("snow", "#cbd5e1", "#94a3b8"),
]


def hex_to_rgb(h: str) -> np.ndarray:
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)


def generate_4k_wallpaper(idx: int, variant: int, c1_hex: str, c2_hex: str, c3_hex: str, mode: str) -> Image.Image:
    # Render at 1920x1080 float32 vectorized, then Lanczos upscale to 3840x2160 (4K UHD)
    w, h = 1920, 1080
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = x / w
    ny = y / h

    c1 = hex_to_rgb(c1_hex)
    c2 = hex_to_rgb(c2_hex)
    c3 = hex_to_rgb(c3_hex)
    bg_base = np.array([10.0, 12.0, 20.0], dtype=np.float32) if mode == "Dark" else np.array([232.0, 236.0, 246.0], dtype=np.float32)

    img = np.broadcast_to(bg_base, (h, w, 3)).copy()

    # Volumetric multi-lobe mesh gradients
    phase = idx * 0.85 + variant * 1.7
    cx1, cy1 = 0.25 + 0.12 * np.sin(phase), 0.30 + 0.1 * np.cos(phase)
    cx2, cy2 = 0.78 - 0.10 * np.cos(phase * 0.7), 0.68 - 0.12 * np.sin(phase * 0.7)
    cx3, cy3 = 0.52 + 0.15 * np.sin(phase * 1.3), 0.22 + 0.14 * np.cos(phase * 1.1)

    d1 = np.exp(-(((nx - cx1) * 1.3) ** 2 + ((ny - cy1) * 1.1) ** 2) * 3.8)
    d2 = np.exp(-(((nx - cx2) * 1.1) ** 2 + ((ny - cy2) * 1.3) ** 2) * 3.2)
    d3 = np.exp(-(((nx - cx3) * 1.4) ** 2 + ((ny - cy3) * 1.2) ** 2) * 4.5)

    weight_scale = 0.72 if mode == "Dark" else 0.45
    for lobe, col in ((d1, c1), (d2, c2), (d3, c3)):
        img += lobe[..., None] * (col - bg_base) * weight_scale

    if variant == 0:
        # Flowing 3D Silk / Glass Ribbons with specular rim
        for r in range(5):
            freq = 2.4 + r * 0.45
            amp = 0.08 + r * 0.02
            center_y = 0.42 + r * 0.09 + amp * np.sin(nx * freq * np.pi + phase + r * 0.9)
            dist = np.abs(ny - center_y)
            ribbon = np.exp(-(dist * 18.0) ** 2)
            rim = np.exp(-((dist - 0.012) * 90.0) ** 2)
            col_mix = c1 * (1.0 - r / 5.0) + c3 * (r / 5.0)
            img += ribbon[..., None] * col_mix * (0.18 if mode == "Dark" else 0.14)
            img += rim[..., None] * np.array([255.0, 255.0, 255.0], dtype=np.float32) * (0.22 if mode == "Dark" else 0.35)
    else:
        # Concentric glassmorphic light rings / prism halo
        rx = (nx - 0.56) * (w / h)
        ry = ny - 0.46
        rad = np.sqrt(rx * rx + ry * ry)
        for k in range(4):
            target_r = 0.18 + k * 0.12
            ring = np.exp(-((rad - target_r) * 36.0) ** 2)
            glow = np.exp(-((rad - target_r) * 8.0) ** 2)
            col_mix = c3 if k % 2 == 0 else c1
            img += glow[..., None] * col_mix * (0.16 if mode == "Dark" else 0.12)
            img += ring[..., None] * np.array([255.0, 255.0, 255.0], dtype=np.float32) * (0.20 if mode == "Dark" else 0.28)

    # Anti-banding film grain
    rng = np.random.default_rng(42 + idx * 10 + variant)
    grain = rng.normal(0.0, 1.8, (h, w, 1)).astype(np.float32)
    img = np.clip(img + grain, 0, 255).astype(np.uint8)

    pil_im = Image.fromarray(img, mode="RGB")
    return pil_im.resize((3840, 2160), Image.Resampling.LANCZOS)


def draw_glyph(draw: ImageDraw.ImageDraw, variant: int, cx: int, cy: int, stroke_col: tuple):
    w = 9
    if variant == 0:
        # Clean minimalist horizontal glass bar
        draw.rounded_rectangle((cx - 48, cy - 5, cx + 48, cy + 5), radius=5, fill=stroke_col)
    elif variant == 1:
        # 4-point Sparkle
        pts = [
            (cx, cy - 42), (cx + 11, cy - 11), (cx + 42, cy), (cx + 11, cy + 11),
            (cx, cy + 42), (cx - 11, cy + 11), (cx - 42, cy), (cx - 11, cy - 11),
        ]
        draw.polygon(pts, fill=stroke_col)
    elif variant == 2:
        # Code brackets < / >
        draw.line([(cx - 18, cy - 26), (cx - 44, cy), (cx - 18, cy + 26)], fill=stroke_col, width=w, joint="curve")
        draw.line([(cx + 18, cy - 26), (cx + 44, cy), (cx + 18, cy + 26)], fill=stroke_col, width=w, joint="curve")
        draw.line([(cx + 8, cy - 30), (cx - 8, cy + 30)], fill=stroke_col, width=w)
    elif variant == 3:
        # Music note
        draw.ellipse((cx - 34, cy + 10, cx - 8, cy + 34), fill=stroke_col)
        draw.ellipse((cx + 8, cy + 4, cx + 34, cy + 28), fill=stroke_col)
        draw.line([(cx - 10, cy + 22), (cx - 10, cy - 26), (cx + 32, cy - 32), (cx + 32, cy + 16)], fill=stroke_col, width=w)
    elif variant == 4:
        # Cloud
        draw.rounded_rectangle((cx - 42, cy - 2, cx + 42, cy + 28), radius=15, fill=stroke_col)
        draw.ellipse((cx - 30, cy - 24, cx + 10, cy + 16), fill=stroke_col)
        draw.ellipse((cx - 2, cy - 16, cx + 32, cy + 18), fill=stroke_col)
    elif variant == 5:
        # Heart
        draw.ellipse((cx - 38, cy - 30, cx + 2, cy + 8), fill=stroke_col)
        draw.ellipse((cx - 2, cy - 30, cx + 38, cy + 8), fill=stroke_col)
        draw.polygon([(cx - 36, cy - 6), (cx + 36, cy - 6), (cx, cy + 36)], fill=stroke_col)
    elif variant == 6:
        # Terminal >_
        draw.line([(cx - 36, cy - 22), (cx - 10, cy), (cx - 36, cy + 22)], fill=stroke_col, width=w, joint="curve")
        draw.rounded_rectangle((cx + 2, cy + 14, cx + 38, cy + 23), radius=4, fill=stroke_col)
    else:
        # Briefcase / Work
        draw.rounded_rectangle((cx - 40, cy - 16, cx + 40, cy + 32), radius=10, outline=stroke_col, width=w)
        draw.rounded_rectangle((cx - 16, cy - 32, cx + 16, cy - 12), radius=6, outline=stroke_col, width=w - 1)


def generate_3d_glass_folder(base_hex: str, deep_hex: str, variant: int) -> Image.Image:
    # Render at 512x512 then downscale to 256x256 for crisp anti-aliasing
    size = 512
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    c_base = tuple(int(x) for x in hex_to_rgb(base_hex))
    c_deep = tuple(int(x) for x in hex_to_rgb(deep_hex))

    # 1. Soft ambient drop shadow
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle((44, 152, 468, 438), radius=38, fill=(0, 0, 0, 115))
    shadow = shadow.filter(ImageFilter.GaussianBlur(18))
    im = Image.alpha_composite(im, shadow)

    # 2. Backplate + Folder Tab
    back = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    bd = ImageDraw.Draw(back)
    bd.rounded_rectangle((40, 102, 240, 210), radius=28, fill=c_deep + (255,))
    bd.rounded_rectangle((40, 144, 472, 432), radius=36, fill=c_deep + (255,))
    # Specular top edge on tab
    bd.rounded_rectangle((44, 104, 236, 130), radius=14, fill=(255, 255, 255, 45))
    im = Image.alpha_composite(im, back)

    # 3. Frosted paper sheet peeking out
    paper = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    pd = ImageDraw.Draw(paper)
    pd.rounded_rectangle((68, 162, 444, 340), radius=22, fill=(255, 255, 255, 195))
    im = Image.alpha_composite(im, paper)

    # 4. Front 3D Frosted Glass Plate (gradient + specular border)
    front = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    fd = ImageDraw.Draw(front)
    # Build vertical translucent gradient for front face
    y_idx = np.linspace(0, 1, size, dtype=np.float32)[:, None]
    r_ch = np.clip(c_base[0] * (1.08 - 0.16 * y_idx) + 32 * (1 - y_idx), 0, 255).astype(np.uint8)
    g_ch = np.clip(c_base[1] * (1.08 - 0.16 * y_idx) + 32 * (1 - y_idx), 0, 255).astype(np.uint8)
    b_ch = np.clip(c_base[2] * (1.08 - 0.16 * y_idx) + 32 * (1 - y_idx), 0, 255).astype(np.uint8)
    a_ch = np.full((size, 1), 232, dtype=np.uint8)
    grad_arr = np.repeat(np.stack([r_ch, g_ch, b_ch, a_ch], axis=-1), size, axis=1)
    grad_im = Image.fromarray(grad_arr, mode="RGBA")

    mask = Image.new("L", (size, size), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle((40, 186, 472, 432), radius=34, fill=255)
    front.paste(grad_im, (0, 0), mask)

    # Specular 1px-equivalent rim highlight
    fd = ImageDraw.Draw(front)
    fd.rounded_rectangle((41, 187, 471, 431), radius=33, outline=(255, 255, 255, 130), width=3)

    # Embossed glyph
    glyph_col = (255, 255, 255, 215) if base_hex != "#cbd5e1" else (51, 65, 85, 200)
    draw_glyph(fd, variant, 256, 312, glyph_col)

    im = Image.alpha_composite(im, front)
    return im.resize((256, 256), Image.Resampling.LANCZOS)


def main():
    catalog = json.loads(CATALOG_PATH.read_text(encoding="utf-8"))
    assets_by_id = {a["id"]: a for a in catalog["assets"]}
    collections_by_id = {c["id"]: c for c in catalog["collections"]}

    # 1. Upgrade 12 offline themes to 4K UHD + WebP thumbnails
    for idx, (name, c1, c2, c3, mode) in enumerate(THEMES):
        for variant in range(2):
            aid = f"wallpaper-{name}-{variant + 1}"
            im_4k = generate_4k_wallpaper(idx, variant, c1, c2, c3, mode)
            wp_rel = f"wallpapers/{aid}.jpg"
            im_4k.save(OUT / wp_rel, quality=92, optimize=True)

            thumb = im_4k.copy()
            thumb.thumbnail((480, 270), Image.Resampling.LANCZOS)
            prev_rel = f"previews/{aid}.webp"
            thumb.save(OUT / prev_rel, format="WEBP", quality=84)

            if aid in assets_by_id:
                a = assets_by_id[aid]
                a["width"] = 3840
                a["height"] = 2160
                a["preview"] = prev_rel
                a["sha256"] = {
                    wp_rel: hashlib.sha256((OUT / wp_rel).read_bytes()).hexdigest()
                }
            if variant == 0 and name in collections_by_id:
                collections_by_id[name]["preview"] = prev_rel

    # 2. Upgrade first 6 Folder Icon packs to 3D Frosted Glass
    for pack_name, base_hex, deep_hex in PACKS:
        aid = f"icon-{pack_name}"
        asset = assets_by_id.get(aid)
        if not asset:
            continue
        sha_map = {}
        for v in range(8):
            im_icon = generate_3d_glass_folder(base_hex, deep_hex, v)
            ico_rel = f"icons/{pack_name}/folder-{v + 1}.ico"
            prev_rel = f"previews/icon-{pack_name}-{v + 1}.png"
            (OUT / ico_rel).parent.mkdir(parents=True, exist_ok=True)
            im_icon.save(
                OUT / ico_rel,
                format="ICO",
                sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
            )
            im_icon.save(OUT / prev_rel, format="PNG", optimize=True)
            sha_map[ico_rel] = hashlib.sha256((OUT / ico_rel).read_bytes()).hexdigest()
        asset["sha256"] = sha_map

    CATALOG_PATH.write_text(json.dumps(catalog, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print("Upgraded 24 4K wallpapers (+WebP thumbs) and 48 3D glass folder icons!")


if __name__ == "__main__":
    main()
