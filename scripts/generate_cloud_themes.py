"""
Generate 24 Cloud Themes for AuraDesk Studio using 100% original procedural Pillow artwork (CC0-1.0).
Zero external images, zero third-party copyright risk, fully deterministic and reproducible:
1. Tech & Developer (6 themes)
2. Light & Pastel (6 themes)
3. Retro & Art (6 themes)
4. Cosmic & Fantasy (6 themes)
"""

import hashlib
import json
import math
import os
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
PUB_LIB = ROOT / "public" / "library"
PREVIEWS_DIR = PUB_LIB / "previews"
WALLPAPERS_DIR = PUB_LIB / "wallpapers"
CATALOG_PATH = PUB_LIB / "catalog.json"

PREVIEWS_DIR.mkdir(parents=True, exist_ok=True)
WALLPAPERS_DIR.mkdir(parents=True, exist_ok=True)

# (category_id, category_title, [(id, name, subtitle, mode, accent_hex, bg_top, bg_bot, cursor, icon, tags)])
CLOUD_THEMES = [
    (
        "tech",
        "Lập trình & Công nghệ",
        [
            ("obsidian-moon", "Obsidian Moon", "Trăng Hắc Diệu Thạch", "Dark", "#4E5D78", "#0A0E17", "#182235", "cursor-graphite", "icon-graphite", ["tech", "developer", "dark", "moon", "minimal"]),
            ("dracula-vampire", "Dracula Vampire", "Bóng Đêm Ma Cà Rồng", "Dark", "#BD93F9", "#141122", "#282A36", "cursor-retro-tech", "icon-cyberpunk-neon", ["tech", "dracula", "dark", "purple", "developer"]),
            ("nordic-frost", "Nordic Frost", "Băng Giá Phương Bắc", "Dark", "#88C0D0", "#1A222E", "#2E3440", "cursor-ocean", "icon-ocean", ["tech", "nordic", "frost", "ice", "blue"]),
            ("matrix-terminal", "Matrix Terminal", "Mã Nguồn Ma Trận", "Dark", "#00FF66", "#030B06", "#071E11", "cursor-retro-tech", "icon-cyberpunk-neon", ["tech", "terminal", "hacker", "matrix", "green"]),
            ("monokai-pro", "Monokai Pro", "Lập Trình Viên Hiện Đại", "Dark", "#FFD866", "#1D1B21", "#2D2A2E", "cursor-shiba-coffee", "icon-pixel-retro", ["tech", "monokai", "dark", "gold", "coding"]),
            ("catppuccin-mocha", "Catppuccin Mocha", "Cà Phê Ấm Nhẹ Nhàng", "Dark", "#F5C2E7", "#181825", "#313244", "cursor-capybara-chill", "icon-cat-pastel", ["tech", "catppuccin", "mocha", "pastel", "chill"]),
        ],
    ),
    (
        "pastel",
        "Giao diện Sáng & Pastel",
        [
            ("autumn-maple", "Autumn Maple", "Phong Thu", "Dark", "#C2410C", "#23120D", "#4A2014", "cursor-coral", "icon-forest-herbal", ["pastel", "autumn", "maple", "warm", "nature"]),
            ("matcha-latte", "Matcha Latte", "Trà Xanh Kem", "Light", "#527873", "#EAF2EC", "#D4E4D8", "cursor-capybara-chill", "icon-forest-herbal", ["pastel", "matcha", "light", "green", "zen"]),
            ("peach-cream", "Peach Cream", "Kem Đào", "Light", "#FB923C", "#FFF3EA", "#FDE0CE", "cursor-cartoon-cat", "icon-cat-pastel", ["pastel", "peach", "light", "coral", "soft"]),
            ("lavender-mist", "Lavender Mist", "Sương Oải Hương", "Light", "#A855F7", "#F5F0FF", "#E5D6FE", "cursor-lavender", "icon-cat-pastel", ["pastel", "lavender", "light", "purple", "floral"]),
            ("minimalist-paper", "Minimalist Paper", "Giấy Tối Giản", "Light", "#334155", "#F8FAFC", "#E2E8F0", "cursor-study-lab", "icon-graphite", ["pastel", "minimal", "paper", "light", "clean"]),
            ("sky-breeze", "Sky Breeze", "Gió Cận Trời", "Light", "#38BDF8", "#EEF8FF", "#CDEAFE", "cursor-snow", "icon-snow", ["pastel", "sky", "breeze", "light", "blue"]),
        ],
    ),
    (
        "retro",
        "Hoài cổ & Nghệ thuật",
        [
            ("synthwave-80s", "Synthwave 80s", "Thập Niên 80", "Dark", "#EC4899", "#120624", "#2F0E4E", "cursor-retro-tech", "icon-cyberpunk-neon", ["retro", "synthwave", "80s", "neon", "cyber"]),
            ("lofi-sunset", "Lo-Fi Sunset", "Hoàng Hôn Lo-Fi", "Dark", "#F97316", "#1C1427", "#4A2535", "cursor-shiba-coffee", "icon-watercolor-camp", ["retro", "lofi", "sunset", "anime", "chill"]),
            ("gruvbox-warm", "Gruvbox Warm", "Ấm Áp Tự Nhiên", "Dark", "#D79921", "#1D2021", "#3C3836", "cursor-art-design", "icon-watercolor-camp", ["retro", "gruvbox", "warm", "earth", "dark"]),
            ("sepia-vintage", "Sepia Vintage", "Cổ Điển Sepia", "Light", "#92400E", "#F7EFE2", "#E5D3B3", "cursor-study-lab", "icon-watercolor-camp", ["retro", "vintage", "sepia", "classic", "antique"]),
            ("pixel-forest", "Pixel Forest", "Rừng Pixel 8-bit", "Dark", "#10B981", "#091815", "#15362D", "cursor-retro-tech", "icon-pixel-retro", ["retro", "pixel", "8bit", "forest", "gaming"]),
            ("vaporwave-dream", "Vaporwave Dream", "Giấc Mơ Vaporwave", "Dark", "#2DD4BF", "#170C2E", "#231E4F", "cursor-retro-tech", "icon-cyberpunk-neon", ["retro", "vaporwave", "aesthetic", "neon", "statue"]),
        ],
    ),
    (
        "cosmic",
        "Vũ trụ & Huyền ảo",
        [
            ("aurora-borealis", "Aurora Borealis", "Cực Quang Phương Bắc", "Dark", "#10B981", "#050B16", "#0D2430", "cursor-emerald", "icon-emerald", ["cosmic", "aurora", "green", "night", "northern-lights"]),
            ("black-hole", "Black Hole", "Hố Đen Vũ Trụ", "Dark", "#EA580C", "#050408", "#180C0A", "cursor-crypto-finance", "icon-cyberpunk-neon", ["cosmic", "black-hole", "space", "interstellar", "orange"]),
            ("nebula-violet", "Nebula Violet", "Tinh Vân Tím Sẫm", "Dark", "#8B5CF6", "#0B071B", "#221346", "cursor-lavender", "icon-cyberpunk-neon", ["cosmic", "nebula", "galaxy", "purple", "stars"]),
            ("eclipse-gold", "Eclipse Gold", "Nhật Thực Vàng Kim", "Dark", "#EAB308", "#09080A", "#221A0E", "cursor-shiba-coffee", "icon-pixel-retro", ["cosmic", "eclipse", "sun", "gold", "astronomy"]),
            ("glassmorphism-prism", "Glassmorphism Prism", "Lăng Kính Mờ Ảo", "Dark", "#818CF8", "#0E1024", "#1F234A", "cursor-art-design", "icon-watercolor-camp", ["cosmic", "glass", "prism", "crystal", "rainbow"]),
            ("crimson-samurai", "Crimson Samurai", "Samurai Đỏ Sẫm", "Dark", "#DC2626", "#11070A", "#2D0E14", "cursor-deadline-warrior", "icon-forest-herbal", ["cosmic", "samurai", "crimson", "japan", "red"]),
        ],
    ),
]


def hex_to_rgb(hex_str: str):
    h = hex_str.lstrip("#")
    return tuple(int(h[i : i + 2], 16) for i in (0, 2, 4))


def lerp_rgb(c1, c2, t: float):
    return tuple(int(c1[i] + (c2[i] - c1[i]) * t) for i in range(3))


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        while chunk := f.read(65536):
            h.update(chunk)
    return h.hexdigest()


def generate_procedural_wallpaper(
    theme_id: str,
    category_id: str,
    mode: str,
    accent_hex: str,
    bg_top_hex: str,
    bg_bot_hex: str,
    width: int = 1920,
    height: int = 1080,
) -> Image.Image:
    """Render an original deterministic 1920x1080 procedural wallpaper for each theme."""
    rng = random.Random(int(hashlib.sha256(theme_id.encode("utf-8")).hexdigest()[:8], 16))
    accent = hex_to_rgb(accent_hex)
    top_c = hex_to_rgb(bg_top_hex)
    bot_c = hex_to_rgb(bg_bot_hex)
    is_light = mode.lower() == "light"

    # Base vertical gradient (render at half-res then upscale smoothly for speed & clean gradients)
    gw, gh = width // 2, height // 2
    base = Image.new("RGB", (gw, gh))
    draw = ImageDraw.Draw(base)
    for y in range(gh):
        t = y / max(1, gh - 1)
        col = lerp_rgb(top_c, bot_c, t)
        draw.line([(0, y), (gw, y)], fill=col)

    img = base.resize((width, height), Image.Resampling.BILINEAR).convert("RGBA")

    # Soft ambient aura orbs (blurred layer)
    glow_layer = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(glow_layer)
    for i in range(4):
        cx = int(width * rng.uniform(0.15, 0.85))
        cy = int(height * rng.uniform(0.15, 0.80))
        rx = int(width * rng.uniform(0.18, 0.36))
        ry = int(height * rng.uniform(0.22, 0.42))
        alpha = 58 if not is_light else 45
        tint = lerp_rgb(accent, (255, 255, 255) if not is_light else bot_c, i * 0.12)
        gdraw.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(*tint, alpha))
    glow_layer = glow_layer.filter(ImageFilter.GaussianBlur(radius=95))
    img = Image.alpha_composite(img, glow_layer)

    # Category-specific procedural motifs
    motif = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    mdraw = ImageDraw.Draw(motif)

    if category_id == "tech":
        # Subtle geometric grid + crisp orbital ring + glowing nodes
        step = 64
        grid_alpha = 22 if not is_light else 26
        for x in range(0, width, step):
            mdraw.line([(x, 0), (x, height)], fill=(*accent, grid_alpha), width=1)
        for y in range(0, height, step):
            mdraw.line([(0, y), (width, y)], fill=(*accent, grid_alpha), width=1)
        cx, cy = int(width * 0.62), int(height * 0.46)
        for r, a in [(260, 75), (360, 42), (480, 22)]:
            mdraw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(*accent, a), width=2)
        for _ in range(28):
            nx = rng.randrange(step, width - step, step)
            ny = rng.randrange(step, height - step, step)
            mdraw.ellipse([nx - 4, ny - 4, nx + 4, ny + 4], fill=(*accent, 140))

    elif category_id == "pastel":
        # Smooth layered pastel waves & floating botanical/zen circles
        for layer in range(3):
            y_base = int(height * (0.58 + layer * 0.11))
            pts = [(0, height)]
            freq = rng.uniform(1.8, 3.2)
            phase = rng.uniform(0, math.tau)
            amp = int(height * (0.045 - layer * 0.008))
            for x in range(0, width + 32, 32):
                y = y_base + int(math.sin((x / width) * math.tau * freq + phase) * amp)
                pts.append((x, y))
            pts.append((width, height))
            wave_c = lerp_rgb(bot_c, accent, 0.14 + layer * 0.10)
            mdraw.polygon(pts, fill=(*wave_c, 95 + layer * 28))
        for _ in range(14):
            cx = rng.randint(120, width - 120)
            cy = rng.randint(100, int(height * 0.65))
            r = rng.randint(24, 90)
            mdraw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(*accent, 55), width=2)

    elif category_id == "retro":
        # Retro horizon sun + perspective grid / stylized mountain silhouettes
        horizon_y = int(height * 0.62)
        sun_r = 185
        sun_cx, sun_cy = width // 2, horizon_y - 40
        mdraw.ellipse(
            [sun_cx - sun_r, sun_cy - sun_r, sun_cx + sun_r, sun_cy + sun_r],
            fill=(*accent, 165 if not is_light else 120),
        )
        # Retro horizontal cutouts across the lower half of the sun
        for band in range(6):
            by = sun_cy + 25 + band * 26
            bh = 4 + band * 2
            mdraw.rectangle([sun_cx - sun_r, by, sun_cx + sun_r, by + bh], fill=(*top_c, 185))
        # Perspective grid below horizon
        for y_off in range(0, height - horizon_y, 28):
            ratio = (y_off / max(1, height - horizon_y)) ** 1.4
            y = horizon_y + int(ratio * (height - horizon_y))
            mdraw.line([(0, y), (width, y)], fill=(*accent, 65), width=1)
        for i in range(-10, 11):
            x_top = width // 2 + i * 70
            x_bot = width // 2 + i * 260
            mdraw.line([(x_top, horizon_y), (x_bot, height)], fill=(*accent, 50), width=1)

    else:
        # Cosmic: starfield + aurora/nebula ribbons + central eclipse/celestial ring
        for _ in range(220):
            sx = rng.randint(0, width - 1)
            sy = rng.randint(0, height - 1)
            sr = rng.choice([1, 1, 1, 2, 2, 3])
            sa = rng.randint(90, 230)
            mdraw.ellipse([sx - sr, sy - sr, sx + sr, sy + sr], fill=(255, 255, 255, sa))
        # Celestial ring
        cx, cy = width // 2, int(height * 0.48)
        ring_r = 210
        mdraw.ellipse([cx - ring_r, cy - ring_r, cx + ring_r, cy + ring_r], outline=(*accent, 190), width=6)
        inner_r = ring_r - 12
        mdraw.ellipse([cx - inner_r, cy - inner_r, cx + inner_r, cy + inner_r], fill=(*top_c, 220))
        # Diagonal light ribbon
        ribbon = [(0, int(height * 0.72))]
        for x in range(0, width + 64, 64):
            y = int(height * 0.55 + math.sin((x / width) * math.tau * 1.5) * 110)
            ribbon.append((x, y))
        ribbon.append((width, int(height * 0.85)))
        mdraw.line(ribbon, fill=(*accent, 85), width=18)

    img = Image.alpha_composite(img, motif)

    # Subtle framing vignette for dark themes
    if not is_light:
        vig = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        vdraw = ImageDraw.Draw(vig)
        for y in range(110):
            a = int((1 - y / 110.0) * 75)
            vdraw.line([(0, y), (width, y)], fill=(0, 0, 0, a))
            vdraw.line([(0, height - 1 - y), (width, height - 1 - y)], fill=(0, 0, 0, a))
        img = Image.alpha_composite(img, vig)

    return img.convert("RGB")


def main():
    print("1. Generating 24 original procedural CC0-1.0 Cloud Themes (1920x1080)...")
    new_collections = []
    new_assets = []
    manifest_themes = []

    for category_id, category_title, themes in CLOUD_THEMES:
        print(f"  Category [{category_id}]: {category_title}")
        for (
            t_id,
            t_name,
            t_sub,
            t_mode,
            t_color,
            bg_top,
            bg_bot,
            t_cursor,
            t_icons,
            t_tags,
        ) in themes:
            hd_wp = generate_procedural_wallpaper(
                t_id, category_id, t_mode, t_color, bg_top, bg_bot, 1920, 1080
            )

            wp_rel = f"wallpapers/wallpaper-{t_id}.jpg"
            preview_rel = f"previews/wallpaper-{t_id}.jpg"
            collection_preview_rel = f"previews/collection-{t_id}.jpg"

            wp_path = PUB_LIB / wp_rel
            preview_path = PUB_LIB / preview_rel
            coll_preview_path = PUB_LIB / collection_preview_rel

            hd_wp.save(wp_path, quality=90, optimize=True)

            preview_img = hd_wp.resize((640, 360), Image.Resampling.LANCZOS)
            preview_img.save(preview_path, quality=88, optimize=True)
            preview_img.save(coll_preview_path, quality=88, optimize=True)

            wp_sha = sha256_file(wp_path)
            wp_size = os.path.getsize(wp_path)

            collection_item = {
                "id": t_id,
                "name": t_name,
                "tier": "pro",
                "subtitle": t_sub,
                "category": category_id,
                "category_title": category_title,
                "mode": t_mode,
                "color": t_color,
                "accent": f"color-{t_id}",
                "wallpaper": f"wallpaper-{t_id}",
                "cursor": t_cursor,
                "icon": t_icons,
                "icons": t_icons,
                "preview": preview_rel,
                "tags": t_tags + [category_id, "cloud"],
                "author": "AuraDesk Procedural Engine",
                "source": "scripts/generate_cloud_themes.py",
                "license": "CC0-1.0",
                "attribution": "Original procedural artwork generated by AuraDesk",
            }
            new_collections.append(collection_item)

            color_asset = {
                "id": f"color-{t_id}",
                "kind": "color",
                "name": f"{t_name} ({t_sub}) Color",
                "version": "1.0.0",
                "preview": preview_rel,
                "tags": t_tags + [category_id, "color"],
                "author": "AuraDesk Procedural Engine",
                "source": "scripts/generate_cloud_themes.py",
                "license": "CC0-1.0",
                "attribution": f"{t_name} - {category_title}",
                "color": t_color,
                "group": category_title,
                "sha256": {},
            }
            new_assets.append(color_asset)

            wallpaper_asset = {
                "id": f"wallpaper-{t_id}",
                "kind": "wallpaper",
                "name": f"{t_name} ({t_sub})",
                "version": "1.0.0",
                "preview": preview_rel,
                "path": wp_rel,
                "width": 1920,
                "height": 1080,
                "mode": t_mode,
                "color": t_color,
                "sha256": {wp_rel: wp_sha},
                "size": wp_size,
                "tags": t_tags + [category_id],
                "author": "AuraDesk Procedural Engine",
                "source": "scripts/generate_cloud_themes.py",
                "license": "CC0-1.0",
                "attribution": f"{t_name} - {category_title}",
            }
            new_assets.append(wallpaper_asset)

            manifest_themes.append(
                {
                    "id": t_id,
                    "name": f"{t_name} — {t_sub}",
                    "author": "AuraDesk Procedural Engine",
                    "version": "1.0.0",
                    "type": "collection",
                    "category": category_id,
                    "category_title": category_title,
                    "preview_url": f"library/{preview_rel}",
                    "mode": t_mode.lower(),
                    "accent": t_color,
                    "files": [
                        {
                            "kind": "wallpaper",
                            "path": f"library/{wp_rel}",
                            "size": wp_size,
                            "sha256": wp_sha,
                            "mime": "image/jpeg",
                        }
                    ],
                    "tier_required": "pro",
                    "price_cents": 0,
                    "currency": "USD",
                    "is_downloaded": True,
                }
            )

    print("2. Updating public/library/catalog.json...")
    with open(CATALOG_PATH, "r", encoding="utf-8") as f:
        catalog = json.load(f)

    existing_coll_ids = {c["id"] for c in catalog.get("collections", [])}
    for col in new_collections:
        if col["id"] in existing_coll_ids:
            for i, c in enumerate(catalog["collections"]):
                if c["id"] == col["id"]:
                    catalog["collections"][i] = col
        else:
            catalog["collections"].append(col)

    existing_asset_ids = {a["id"] for a in catalog.get("assets", [])}
    for a in new_assets:
        if a["id"] in existing_asset_ids:
            for i, existing in enumerate(catalog["assets"]):
                if existing["id"] == a["id"]:
                    catalog["assets"][i] = a
        else:
            catalog["assets"].append(a)

    with open(CATALOG_PATH, "w", encoding="utf-8") as f:
        json.dump(catalog, f, indent=2, ensure_ascii=False)

    manifest_data = {
        "version": 2,
        "generated_at": "2026-11-20T00:00:00Z",
        "themes": manifest_themes,
    }
    pub_manifest_path = PUB_LIB / "theme_manifest.json"
    with open(pub_manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest_data, f, indent=2, ensure_ascii=False)

    print(
        f"Done! Collections: {len(catalog['collections'])}, Assets: {len(catalog['assets'])}, "
        f"Cloud manifest: {pub_manifest_path}"
    )


if __name__ == "__main__":
    main()
