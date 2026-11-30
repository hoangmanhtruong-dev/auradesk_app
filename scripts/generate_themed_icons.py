"""
AuraDesk Themed Icon Packs Generator
Generates 5 themed Windows folder/app icon packs from user design sheets:
1. cat-pastel (Mèo Pastel & Kẹo Ngọt)
2. cyberpunk-neon (Cyberpunk Neon & Retro)
3. pixel-retro (Pixel Art Retro Game)
4. forest-herbal (Khu Rừng & Thảo Mộc)
5. watercolor-camp (Màu Nước Dã Ngoại)

Each pack includes 12 multi-resolution .ico files (16, 24, 32, 48, 64, 128, 256)
and 12 preview PNGs, integrated into catalog.json with SHA256 checksums.
"""

import os
import math
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
PUBLIC_LIB = ROOT / "public" / "library"
ICONS_DIR = PUBLIC_LIB / "icons"
PREVIEWS_DIR = PUBLIC_LIB / "previews"
CATALOG_PATH = PUBLIC_LIB / "catalog.json"

SIZES = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]

ICON_TYPES = [
    ("folder-default", "Thư mục tài liệu (Mặc định)"),
    ("this-pc", "Máy tính (This PC)"),
    ("recycle-bin", "Thùng rác (Recycle Bin)"),
    ("code-dev", "Lập trình (VS Code)"),
    ("browser-web", "Trình duyệt (Browser / Web)"),
    ("media-music", "Âm nhạc (Music / Spotify)"),
    ("gaming-fun", "Trò chơi (Gaming / Discord)"),
    ("office-doc", "Văn bản (Word / Office)"),
    ("notes-knowledge", "Ghi chú (Notion / Obsidian)"),
    ("design-creative", "Đồ họa (Figma / Design)"),
    ("chat-social", "Nhắn tin (Zalo / Chat)"),
    ("archive-pack", "Lưu trữ (WinRAR / Backup)"),
]

def create_canvas():
    return Image.new("RGBA", (256, 256), (0, 0, 0, 0))

# ----------------- 1. MÈO PASTEL & KẸO NGỌT -----------------
def draw_cat_pastel(icon_id: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    pink = (244, 114, 182, 255)
    cream = (255, 241, 242, 255)
    lavender = (192, 132, 252, 255)
    sky = (56, 189, 248, 255)
    mint = (167, 243, 208, 255)
    dark = (76, 29, 149, 255)
    red = (244, 63, 94, 255)

    if icon_id == "folder-default":
        # Cat Macaron Burger Folder
        d.rounded_rectangle([28, 36, 228, 116], radius=38, fill=pink, outline=dark, width=6)
        # Cat ears
        d.polygon([(46, 44), (66, 10), (96, 42)], fill=pink, outline=dark, width=6)
        d.polygon([(160, 42), (190, 10), (210, 44)], fill=pink, outline=dark, width=6)
        # Cream filling
        d.rounded_rectangle([20, 104, 236, 148], radius=16, fill=cream, outline=dark, width=6)
        # Strawberry slice inside
        d.ellipse([100, 112, 156, 140], fill=red)
        # Bottom bun
        d.rounded_rectangle([28, 140, 228, 220], radius=38, fill=pink, outline=dark, width=6)
        # Cute cat face on top bun
        d.ellipse([88, 64, 100, 78], fill=dark)
        d.ellipse([156, 64, 168, 78], fill=dark)
        d.polygon([(124, 76), (132, 76), (128, 82)], fill=red)
        d.arc([116, 78, 128, 90], 0, 180, fill=dark, width=3)
        d.arc([128, 78, 140, 90], 0, 180, fill=dark, width=3)

    elif icon_id == "this-pc":
        # Pink CRT computer with cat ears
        d.rounded_rectangle([36, 32, 220, 172], radius=30, fill=pink, outline=dark, width=6)
        d.polygon([(48, 38), (66, 12), (90, 36)], fill=pink, outline=dark, width=5)
        d.polygon([(166, 36), (190, 12), (208, 38)], fill=pink, outline=dark, width=5)
        # Screen
        d.rounded_rectangle([56, 52, 200, 152], radius=18, fill=cream, outline=dark, width=5)
        # Heart on screen
        d.ellipse([98, 80, 130, 114], fill=red)
        d.ellipse([126, 80, 158, 114], fill=red)
        d.polygon([(100, 100), (156, 100), (128, 132)], fill=red)
        # Stand & keyboard
        d.rectangle([112, 172, 144, 204], fill=lavender, outline=dark, width=5)
        d.rounded_rectangle([44, 204, 212, 236], radius=10, fill=pink, outline=dark, width=5)

    elif icon_id == "recycle-bin":
        # Strawberry Milk carton
        pts = [(64, 60), (128, 20), (192, 60), (192, 230), (64, 230)]
        d.polygon(pts, fill=cream, outline=dark, width=6)
        d.polygon([(64, 60), (128, 20), (192, 60)], fill=pink, outline=dark, width=5)
        d.rectangle([64, 110, 192, 170], fill=pink)
        d.text((88, 126), "MILK", fill=cream)
        # Strawberry icon
        d.ellipse([110, 184, 146, 216], fill=red)

    elif icon_id == "code-dev":
        # Infinity bow ribbon with cat ears
        d.ellipse([32, 70, 136, 174], outline=dark, width=18)
        d.ellipse([120, 70, 224, 174], outline=dark, width=18)
        d.ellipse([32, 70, 136, 174], outline=sky, width=10)
        d.ellipse([120, 70, 224, 174], outline=sky, width=10)
        # Cat ears in center knot
        d.ellipse([106, 98, 150, 146], fill=pink, outline=dark, width=5)
        d.polygon([(110, 104), (118, 84), (128, 104)], fill=pink)
        d.polygon([(128, 104), (138, 84), (146, 104)], fill=pink)

    elif icon_id == "browser-web":
        # Sweet cat donut
        d.ellipse([32, 32, 224, 224], fill=pink, outline=dark, width=6)
        d.ellipse([88, 88, 168, 168], fill=(0, 0, 0, 0)) # Donut hole
        d.ellipse([88, 88, 168, 168], outline=dark, width=6)
        # Ears
        d.polygon([(46, 52), (64, 16), (92, 44)], fill=pink, outline=dark, width=5)
        d.polygon([(164, 44), (192, 16), (210, 52)], fill=pink, outline=dark, width=5)
        # Sprinkles
        for p in [(70, 110), (170, 110), (120, 60), (128, 190), (60, 160), (180, 160)]:
            d.rounded_rectangle([p[0], p[1], p[0]+16, p[1]+8], radius=3, fill=sky)

    elif icon_id == "media-music":
        # Mint cat music speaker
        d.rounded_rectangle([40, 40, 216, 216], radius=40, fill=mint, outline=dark, width=6)
        d.polygon([(52, 48), (70, 16), (96, 44)], fill=mint, outline=dark, width=5)
        d.polygon([(160, 44), (186, 16), (204, 48)], fill=mint, outline=dark, width=5)
        d.ellipse([76, 76, 180, 180], fill=cream, outline=dark, width=5)
        # Sound waves
        for r in (24, 40):
            d.arc([128-r, 128-r, 128+r, 128+r], 210, 330, fill=dark, width=4)

    elif icon_id == "gaming-fun":
        # Lavender cat gamepad
        d.rounded_rectangle([32, 64, 224, 192], radius=48, fill=lavender, outline=dark, width=6)
        # Ears
        d.polygon([(44, 76), (62, 38), (88, 70)], fill=lavender, outline=dark, width=5)
        d.polygon([(168, 70), (194, 38), (212, 76)], fill=lavender, outline=dark, width=5)
        # D-pad & Buttons
        d.rectangle([64, 116, 96, 136], fill=dark)
        d.rectangle([74, 106, 86, 146], fill=dark)
        d.ellipse([160, 106, 178, 124], fill=pink)
        d.ellipse([180, 126, 198, 144], fill=sky)

    elif icon_id == "office-doc":
        # Magic book notebook
        d.rounded_rectangle([50, 32, 206, 224], radius=24, fill=pink, outline=dark, width=6)
        d.rounded_rectangle([72, 60, 184, 196], radius=16, fill=cream, outline=dark, width=4)
        # Heart lock
        d.ellipse([110, 110, 146, 146], fill=red)

    elif icon_id == "notes-knowledge":
        # Glowing purple crystal
        pts = [(128, 24), (204, 88), (178, 224), (78, 224), (52, 88)]
        d.polygon(pts, fill=lavender, outline=dark, width=6)
        d.line([(128, 24), (128, 224)], fill=cream, width=4)
        d.line([(52, 88), (128, 136), (204, 88)], fill=dark, width=4)

    elif icon_id == "design-creative":
        # Sweet gift shopping bag
        d.rounded_rectangle([48, 72, 208, 228], radius=24, fill=pink, outline=dark, width=6)
        d.arc([88, 30, 168, 110], 180, 360, fill=dark, width=6)
        d.ellipse([100, 120, 156, 176], fill=cream, outline=dark, width=4)

    elif icon_id == "chat-social":
        # Cat peeking from love letter envelope
        d.polygon([(36, 100), (220, 100), (128, 168)], fill=lavender, outline=dark, width=5)
        d.rounded_rectangle([36, 100, 220, 224], radius=16, fill=cream, outline=dark, width=6)
        # Cat head in envelope
        d.ellipse([88, 44, 168, 124], fill=pink, outline=dark, width=5)
        d.polygon([(92, 54), (104, 22), (122, 50)], fill=pink, outline=dark, width=4)
        d.polygon([(134, 50), (152, 22), (164, 54)], fill=pink, outline=dark, width=4)

    else: # archive-pack
        # Stack of books with ribbon bow
        d.rounded_rectangle([40, 148, 216, 216], radius=14, fill=mint, outline=dark, width=5)
        d.rounded_rectangle([48, 88, 208, 148], radius=14, fill=lavender, outline=dark, width=5)
        d.rounded_rectangle([56, 28, 200, 88], radius=14, fill=pink, outline=dark, width=5)
        # Ribbon tie
        d.line([(128, 24), (128, 220)], fill=red, width=10)

    return im

# ----------------- 2. CYBERPUNK NEON & RETRO -----------------
def draw_cyberpunk_neon(icon_id: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    dark_bg = (11, 15, 25, 255)
    cyan = (6, 182, 212, 255)
    magenta = (236, 72, 153, 255)
    purple = (139, 92, 246, 255)
    green = (16, 185, 129, 255)
    orange = (249, 115, 22, 255)

    # Base dark container with neon glow aura
    d.rounded_rectangle([16, 16, 240, 240], radius=36, fill=dark_bg, outline=purple, width=5)

    if icon_id == "folder-default":
        # Holographic neon folder
        d.rounded_rectangle([36, 68, 110, 108], radius=10, fill=magenta)
        d.rounded_rectangle([36, 92, 220, 204], radius=18, fill=dark_bg, outline=cyan, width=6)
        d.line([(56, 136), (200, 136)], fill=cyan, width=4)
        d.line([(56, 160), (160, 160)], fill=magenta, width=4)

    elif icon_id == "this-pc":
        # Radar scope PC
        d.rounded_rectangle([48, 44, 208, 174], radius=18, outline=magenta, width=6)
        d.ellipse([74, 60, 182, 160], outline=green, width=4)
        d.line([(128, 60), (128, 160)], fill=green, width=3)
        d.line([(74, 110), (182, 110)], fill=green, width=3)
        d.line([(128, 110), (170, 76)], fill=cyan, width=4) # Radar sweep

    elif icon_id == "recycle-bin":
        # Laser forcefield bin
        d.ellipse([70, 48, 186, 78], outline=magenta, width=5)
        d.ellipse([78, 188, 178, 214], outline=magenta, width=5)
        d.line([(70, 63), (82, 200)], fill=magenta, width=5)
        d.line([(186, 63), (174, 200)], fill=magenta, width=5)
        # Laser rings
        d.ellipse([64, 110, 192, 140], outline=cyan, width=4)

    elif icon_id == "code-dev":
        # Neon chip microcircuit
        d.rounded_rectangle([60, 60, 196, 196], radius=24, outline=cyan, width=6)
        # Pins
        for x in (84, 128, 172):
            d.line([(x, 38), (x, 60)], fill=orange, width=5)
            d.line([(x, 196), (x, 218)], fill=orange, width=5)
            d.line([(38, x), (60, x)], fill=orange, width=5)
            d.line([(196, x), (218, x)], fill=orange, width=5)
        # VS Code ribbon glyph inside
        d.line([(88, 100), (168, 156)], fill=cyan, width=8)
        d.line([(168, 100), (88, 156)], fill=magenta, width=8)

    elif icon_id == "browser-web":
        # 4-color neon reactor core
        d.ellipse([48, 48, 208, 208], outline=purple, width=6)
        d.pieslice([54, 54, 202, 202], 0, 90, fill=green)
        d.pieslice([54, 54, 202, 202], 90, 180, fill=orange)
        d.pieslice([54, 54, 202, 202], 180, 270, fill=magenta)
        d.pieslice([54, 54, 202, 202], 270, 360, fill=cyan)
        d.ellipse([98, 98, 158, 158], fill=dark_bg, outline=purple, width=5)

    elif icon_id == "media-music":
        # Equalizer soundwaves
        d.ellipse([54, 54, 202, 202], outline=green, width=6)
        for idx, h in enumerate([20, 50, 80, 45, 70, 30]):
            x = 80 + idx * 18
            d.line([(x, 128 - h//2), (x, 128 + h//2)], fill=green, width=6)

    elif icon_id == "gaming-fun":
        # Neon cyber controller
        d.rounded_rectangle([44, 76, 212, 188], radius=40, outline=purple, width=6)
        d.ellipse([76, 112, 108, 144], outline=cyan, width=4)
        d.ellipse([152, 116, 172, 136], fill=magenta)
        d.ellipse([176, 132, 196, 152], fill=cyan)

    elif icon_id == "office-doc":
        # Glowing W neon document
        d.rounded_rectangle([56, 44, 200, 212], radius=18, outline=cyan, width=6)
        d.line([(80, 92), (96, 164), (112, 116), (128, 164), (144, 92)], fill=cyan, width=6)

    elif icon_id == "notes-knowledge":
        # Cosmic crystal
        pts = [(128, 36), (198, 92), (176, 214), (80, 214), (58, 92)]
        d.polygon(pts, outline=magenta, width=6)
        d.line([(128, 36), (128, 214)], fill=cyan, width=3)
        d.line([(58, 92), (128, 144), (198, 92)], fill=purple, width=3)

    elif icon_id == "design-creative":
        # Neon palette / chip
        d.rounded_rectangle([52, 52, 204, 204], radius=24, outline=magenta, width=6)
        d.ellipse([80, 80, 112, 112], fill=cyan)
        d.ellipse([144, 80, 176, 112], fill=orange)
        d.ellipse([144, 144, 176, 176], fill=green)

    elif icon_id == "chat-social":
        # Radio wave speech bubble
        d.rounded_rectangle([48, 64, 208, 176], radius=32, outline=magenta, width=6)
        d.polygon([(64, 176), (48, 212), (96, 176)], fill=magenta)
        d.ellipse([88, 110, 104, 126], fill=cyan)
        d.ellipse([120, 110, 136, 126], fill=cyan)
        d.ellipse([152, 110, 168, 126], fill=cyan)

    else: # archive-pack
        # Laser vault cubes
        for y in (54, 110, 166):
            d.rounded_rectangle([56, y, 200, y+44], radius=10, outline=cyan, width=4)
        d.line([(128, 48), (128, 216)], fill=magenta, width=6)

    return im

# ----------------- 3. PIXEL ART RETRO GAME -----------------
def draw_pixel_retro(icon_id: str) -> Image.Image:
    # Render at low res 32x32 then scale nearest neighbor to 256x256
    p = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(p)
    gold = (245, 158, 11, 255)
    blue = (59, 130, 246, 255)
    red = (239, 68, 68, 255)
    green = (34, 197, 94, 255)
    white = (248, 250, 252, 255)
    dark = (30, 41, 59, 255)
    wood = (120, 53, 15, 255)
    purple = (168, 85, 247, 255)

    if icon_id == "folder-default":
        # RPG Treasure chest
        d.rectangle([4, 12, 27, 26], fill=wood, outline=dark)
        d.rectangle([4, 6, 27, 12], fill=gold, outline=dark) # Lid
        d.rectangle([14, 14, 17, 18], fill=gold) # Lock

    elif icon_id == "this-pc":
        # 8-bit arcade monitor
        d.rectangle([5, 5, 26, 22], fill=white, outline=dark)
        d.rectangle([8, 8, 23, 19], fill=blue)
        d.rectangle([13, 23, 18, 26], fill=dark)
        d.rectangle([9, 26, 22, 28], fill=dark)

    elif icon_id == "recycle-bin":
        # Pixel metal trashcan
        d.rectangle([7, 10, 24, 27], fill=white, outline=dark)
        d.rectangle([5, 7, 26, 10], fill=dark)
        d.line([(11, 13), (11, 24)], fill=dark)
        d.line([(15, 13), (15, 24)], fill=dark)
        d.line([(19, 13), (19, 24)], fill=dark)

    elif icon_id == "code-dev":
        # Pixel VS Code ribbon
        d.line([(8, 8), (24, 24)], fill=blue, width=2)
        d.line([(24, 8), (8, 24)], fill=blue, width=2)
        d.rectangle([14, 14, 17, 17], fill=white)

    elif icon_id == "browser-web":
        # 4-color pixel orb
        d.ellipse([5, 5, 26, 26], fill=dark)
        d.rectangle([6, 6, 15, 15], fill=red)
        d.rectangle([16, 6, 25, 15], fill=green)
        d.rectangle([6, 16, 15, 25], fill=gold)
        d.rectangle([16, 16, 25, 25], fill=blue)

    elif icon_id == "media-music":
        # Vinyl record pixel
        d.ellipse([5, 5, 26, 26], fill=dark)
        d.ellipse([10, 10, 21, 21], fill=green)
        d.ellipse([14, 14, 17, 17], fill=white)

    elif icon_id == "gaming-fun":
        # 8-bit gameboy controller
        d.rectangle([4, 10, 27, 22], fill=purple, outline=dark)
        d.rectangle([7, 14, 13, 18], fill=dark)
        d.rectangle([20, 15, 22, 17], fill=red)
        d.rectangle([23, 13, 25, 15], fill=blue)

    elif icon_id == "office-doc":
        # Pixel spellbook
        d.rectangle([6, 5, 25, 27], fill=blue, outline=dark)
        d.line([(10, 10), (12, 22), (16, 15), (20, 22), (22, 10)], fill=white)

    elif icon_id == "notes-knowledge":
        # Pixel gem / diamond
        d.polygon([(16, 5), (26, 13), (22, 27), (10, 27), (6, 13)], fill=purple, outline=dark)

    elif icon_id == "design-creative":
        # Pixel palette
        d.rectangle([6, 6, 25, 25], fill=white, outline=dark)
        d.rectangle([9, 9, 13, 13], fill=red)
        d.rectangle([18, 9, 22, 13], fill=green)
        d.rectangle([13, 18, 17, 22], fill=blue)

    elif icon_id == "chat-social":
        # Pixel RPG speech bubble
        d.rectangle([5, 7, 26, 21], fill=white, outline=dark)
        d.polygon([(8, 21), (6, 26), (14, 21)], fill=white, outline=dark)
        d.text((9, 10), "...", fill=dark)

    else: # archive-pack
        # Stack of pixel books
        d.rectangle([6, 7, 25, 12], fill=red, outline=dark)
        d.rectangle([6, 14, 25, 19], fill=blue, outline=dark)
        d.rectangle([6, 21, 25, 26], fill=green, outline=dark)

    return p.resize((256, 256), Image.Resampling.NEAREST)

# ----------------- 4. KHU RỪNG & THẢO MỘC -----------------
def draw_forest_herbal(icon_id: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    wood = (120, 53, 15, 255)
    leaf = (21, 128, 61, 255)
    sage = (132, 204, 22, 255)
    cream = (254, 243, 199, 255)
    bark = (69, 26, 3, 255)
    berry = (185, 28, 28, 255)
    dark = (30, 20, 10, 255)

    if icon_id == "folder-default":
        # Explorer leather satchel with fern leaf
        d.rounded_rectangle([32, 70, 224, 216], radius=28, fill=wood, outline=dark, width=6)
        d.rounded_rectangle([32, 70, 224, 140], radius=20, fill=bark, outline=dark, width=6)
        # Leather straps & buckle
        d.rectangle([70, 70, 92, 170], fill=cream, outline=dark, width=4)
        d.rectangle([164, 70, 186, 170], fill=cream, outline=dark, width=4)
        # Fern leaf badge
        d.line([(128, 90), (128, 170)], fill=leaf, width=5)
        for y in (110, 130, 150):
            d.line([(128, y), (110, y-10)], fill=sage, width=4)
            d.line([(128, y), (146, y-10)], fill=sage, width=4)

    elif icon_id == "this-pc":
        # Wooden overgrown vintage computer
        d.rounded_rectangle([44, 40, 212, 176], radius=24, fill=wood, outline=dark, width=6)
        d.rounded_rectangle([64, 60, 192, 156], radius=16, fill=cream, outline=dark, width=5)
        # Vines growing over it
        d.arc([30, 30, 90, 90], 90, 270, fill=leaf, width=6)
        d.ellipse([70, 160, 94, 184], fill=berry) # Mushroom cap

    elif icon_id == "recycle-bin":
        # Wicker basket with autumn leaves
        pts = [(60, 80), (196, 80), (180, 224), (76, 224)]
        d.polygon(pts, fill=wood, outline=dark, width=6)
        # Weave lines
        for y in (116, 152, 188):
            d.line([(68, y), (188, y)], fill=bark, width=4)
        # Leaves popping out
        d.ellipse([90, 50, 126, 86], fill=leaf)
        d.ellipse([130, 44, 166, 80], fill=sage)

    elif icon_id == "code-dev":
        # Crossed birch wood sticks
        d.line([(54, 54), (202, 202)], fill=wood, width=16)
        d.line([(202, 54), (54, 202)], fill=wood, width=16)
        d.line([(54, 54), (202, 202)], fill=cream, width=6)
        d.line([(202, 54), (54, 202)], fill=cream, width=6)
        d.ellipse([116, 116, 140, 140], fill=leaf)

    elif icon_id == "browser-web":
        # Sprouting botanical seed
        d.ellipse([54, 54, 202, 202], fill=cream, outline=dark, width=6)
        d.pieslice([60, 60, 196, 196], 0, 90, fill=leaf)
        d.pieslice([60, 60, 196, 196], 90, 180, fill=sage)
        d.pieslice([60, 60, 196, 196], 180, 270, fill=wood)
        d.pieslice([60, 60, 196, 196], 270, 360, fill=berry)

    elif icon_id == "media-music":
        # Carved wooden cassette radio
        d.rounded_rectangle([44, 60, 212, 196], radius=24, fill=wood, outline=dark, width=6)
        d.ellipse([70, 96, 122, 148], fill=dark)
        d.ellipse([134, 96, 186, 148], fill=dark)

    elif icon_id == "gaming-fun":
        # Purple woodland mushroom
        d.ellipse([44, 44, 212, 160], fill=(147, 51, 234, 255), outline=dark, width=6)
        d.rounded_rectangle([92, 140, 164, 224], radius=20, fill=cream, outline=dark, width=6)
        # White dots on mushroom
        d.ellipse([80, 70, 104, 94], fill=cream)
        d.ellipse([152, 70, 176, 94], fill=cream)

    elif icon_id == "office-doc":
        # Leather journal with daisy flower
        d.rounded_rectangle([52, 36, 204, 224], radius=20, fill=wood, outline=dark, width=6)
        d.ellipse([116, 110, 140, 134], fill=berry)
        d.ellipse([120, 114, 136, 130], fill=cream)

    elif icon_id == "notes-knowledge":
        # Raw mossy obsidian stone
        pts = [(128, 30), (198, 86), (176, 220), (80, 220), (58, 86)]
        d.polygon(pts, fill=dark, outline=wood, width=6)
        d.arc([70, 100, 130, 160], 0, 180, fill=leaf, width=6)

    elif icon_id == "design-creative":
        # Wood painting easel & palette
        d.rounded_rectangle([48, 48, 208, 208], radius=32, fill=cream, outline=dark, width=6)
        d.ellipse([80, 80, 112, 112], fill=leaf)
        d.ellipse([144, 80, 176, 112], fill=berry)
        d.ellipse([112, 144, 144, 176], fill=sage)

    elif icon_id == "chat-social":
        # Bird nest with bluebird
        d.ellipse([54, 120, 202, 214], fill=wood, outline=dark, width=6)
        d.ellipse([92, 60, 164, 132], fill=(2, 132, 199, 255), outline=dark, width=5) # Bluebird

    else: # archive-pack
        # Ancient herbal books tied with twine
        d.rounded_rectangle([40, 150, 216, 216], radius=14, fill=wood, outline=dark, width=5)
        d.rounded_rectangle([48, 90, 208, 150], radius=14, fill=leaf, outline=dark, width=5)
        d.rounded_rectangle([56, 30, 200, 90], radius=14, fill=sage, outline=dark, width=5)
        d.line([(128, 26), (128, 220)], fill=cream, width=8)

    return im

# ----------------- 5. MÀU NƯỚC DÃ NGOẠI -----------------
def draw_watercolor_camp(icon_id: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    khaki = (217, 119, 6, 255)
    lake = (2, 132, 199, 255)
    coral = (244, 63, 94, 255)
    olive = (101, 163, 13, 255)
    brown = (146, 64, 14, 255)
    cream = (254, 243, 199, 255)
    dark = (40, 25, 15, 255)

    if icon_id == "folder-default":
        # Hiking camper backpack
        d.rounded_rectangle([44, 64, 212, 216], radius=32, fill=khaki, outline=dark, width=6)
        d.rounded_rectangle([68, 40, 188, 88], radius=16, fill=brown, outline=dark, width=5) # Top roll
        d.rounded_rectangle([72, 128, 184, 192], radius=16, fill=cream, outline=dark, width=5) # Front pouch
        # Buckles
        d.line([(96, 88), (96, 200)], fill=dark, width=4)
        d.line([(160, 88), (160, 200)], fill=dark, width=4)

    elif icon_id == "this-pc":
        # Lake picnic table PC
        d.rounded_rectangle([52, 44, 204, 172], radius=20, fill=lake, outline=dark, width=6)
        d.rounded_rectangle([70, 62, 186, 154], radius=14, fill=cream, outline=dark, width=4)
        d.line([(32, 216), (224, 216)], fill=brown, width=12) # Wooden table

    elif icon_id == "recycle-bin":
        # Woven picnic basket
        pts = [(56, 90), (200, 90), (184, 224), (72, 224)]
        d.polygon(pts, fill=khaki, outline=dark, width=6)
        d.arc([80, 36, 176, 110], 180, 360, fill=brown, width=6) # Handle
        d.line([(50, 90), (206, 90)], fill=coral, width=8) # Plaid cloth

    elif icon_id == "code-dev":
        # Oceanic camper bow
        d.ellipse([36, 76, 140, 180], outline=lake, width=12)
        d.ellipse([116, 76, 220, 180], outline=lake, width=12)
        d.ellipse([110, 108, 146, 148], fill=coral, outline=dark, width=4)

    elif icon_id == "browser-web":
        # Colorful rescue swim ring / compass
        d.ellipse([44, 44, 212, 212], fill=coral, outline=dark, width=6)
        d.pieslice([44, 44, 212, 212], 45, 135, fill=cream)
        d.pieslice([44, 44, 212, 212], 225, 315, fill=cream)
        d.ellipse([92, 92, 164, 164], fill=(0,0,0,0), outline=dark, width=6)

    elif icon_id == "media-music":
        # Campfire radio cassette
        d.rounded_rectangle([44, 68, 212, 200], radius=24, fill=brown, outline=dark, width=6)
        d.arc([80, 32, 176, 96], 180, 360, fill=dark, width=6) # Handle
        d.ellipse([70, 108, 118, 156], fill=cream, outline=dark, width=4)
        d.ellipse([138, 108, 186, 156], fill=cream, outline=dark, width=4)

    elif icon_id == "gaming-fun":
        # Outdoor walkie-talkie
        d.rounded_rectangle([68, 70, 188, 216], radius=28, fill=khaki, outline=dark, width=6)
        d.line([(96, 20), (96, 70)], fill=dark, width=8) # Antenna
        d.rounded_rectangle([88, 96, 168, 148], radius=12, fill=cream, outline=dark, width=4)

    elif icon_id == "office-doc":
        # Traveler's journal
        d.rounded_rectangle([52, 36, 204, 220], radius=20, fill=lake, outline=dark, width=6)
        d.line([(52, 128), (204, 128)], fill=brown, width=8) # Leather tie
        d.polygon([(180, 80), (210, 50), (190, 40)], fill=cream) # Quill pen

    elif icon_id == "notes-knowledge":
        # Purple creek pebble / crystal
        pts = [(128, 32), (202, 90), (176, 216), (80, 216), (54, 90)]
        d.polygon(pts, fill=(168, 85, 247, 255), outline=dark, width=6)
        d.line([(128, 32), (128, 216)], fill=cream, width=4)

    elif icon_id == "design-creative":
        # Watercolor palette tray
        d.rounded_rectangle([48, 56, 208, 200], radius=24, fill=cream, outline=dark, width=6)
        d.ellipse([72, 80, 104, 112], fill=coral)
        d.ellipse([152, 80, 184, 112], fill=lake)
        d.ellipse([112, 140, 144, 172], fill=olive)

    elif icon_id == "chat-social":
        # Robin messenger bird
        d.ellipse([70, 70, 186, 186], fill=lake, outline=dark, width=6)
        d.ellipse([110, 110, 180, 180], fill=coral) # Red chest
        d.polygon([(176, 100), (214, 114), (176, 128)], fill=khaki) # Beak

    else: # archive-pack
        # Rolled sleeping bag / picnic blanket
        d.rounded_rectangle([40, 70, 216, 186], radius=40, fill=olive, outline=dark, width=6)
        # Leather straps
        d.rectangle([80, 70, 104, 186], fill=brown, outline=dark, width=4)
        d.rectangle([152, 70, 176, 186], fill=brown, outline=dark, width=4)

    return im

THEMED_ICON_PACKS = [
    {
        "id": "icon-cat-pastel",
        "name": "Mèo Pastel & Kẹo Ngọt",
        "color": "#F472B6",
        "tags": ["folder", "cat", "pastel", "candy", "cute"],
        "fn": draw_cat_pastel,
        "description": "Trọn bộ biểu tượng thư mục Mèo Pastel & Kẹo Ngọt - Phong cách dễ thương, mộng mơ, bánh Macaron và nơ tai mèo.",
    },
    {
        "id": "icon-cyberpunk-neon",
        "name": "Cyberpunk Neon & Retro",
        "color": "#06B6D4",
        "tags": ["folder", "cyberpunk", "neon", "retro", "tech"],
        "fn": draw_cyberpunk_neon,
        "description": "Trọn bộ biểu tượng thư mục Cyberpunk Neon & Retro - Phong cách tương lai, vi mạch phát sáng và công nghệ cao.",
    },
    {
        "id": "icon-pixel-retro",
        "name": "Pixel Art Retro Game",
        "color": "#F59E0B",
        "tags": ["folder", "pixel", "retro", "game", "8bit"],
        "fn": draw_pixel_retro,
        "description": "Trọn bộ biểu tượng thư mục Pixel Art Retro Game - Phong cách trò chơi điện tử 8-bit hoài cổ và sống động.",
    },
    {
        "id": "icon-forest-herbal",
        "name": "Khu Rừng & Thảo Mộc",
        "color": "#15803D",
        "tags": ["folder", "forest", "herbal", "nature", "wood"],
        "fn": draw_forest_herbal,
        "description": "Trọn bộ biểu tượng thư mục Khu Rừng & Thảo Mộc - Phong cách tự nhiên, ấm áp mộc mạc, túi da thám hiểm và lá dương xỉ.",
    },
    {
        "id": "icon-watercolor-camp",
        "name": "Màu Nước Dã Ngoại",
        "color": "#D97706",
        "tags": ["folder", "watercolor", "camp", "outdoor", "picnic"],
        "fn": draw_watercolor_camp,
        "description": "Trọn bộ biểu tượng thư mục Màu Nước Dã Ngoại - Phong cách tranh màu nước ấm áp, ba lô dã ngoại và cắm trại ngoài trời.",
    },
]

def generate_all():
    PREVIEWS_DIR.mkdir(parents=True, exist_ok=True)
    ICONS_DIR.mkdir(parents=True, exist_ok=True)

    with open(CATALOG_PATH, "r", encoding="utf-8") as f:
        catalog = json.load(f)

    # Overwrite if exists
    pack_ids = {p["id"] for p in THEMED_ICON_PACKS}
    catalog["assets"] = [a for a in catalog["assets"] if a["id"] not in pack_ids]

    for pack_info in THEMED_ICON_PACKS:
        pack_id = pack_info["id"]
        pack_name = pack_info["name"]
        pack_color = pack_info["color"]
        draw_fn = pack_info["fn"]

        pack_dir_name = pack_id.replace("icon-", "")
        pack_out_dir = ICONS_DIR / pack_dir_name
        pack_out_dir.mkdir(parents=True, exist_ok=True)

        icons_list = []
        sha256_dict = {}

        print(f"Generating icon pack: {pack_name} ({pack_id})...")

        for icon_id, icon_label in ICON_TYPES:
            img = draw_fn(icon_id)

            # 1. Save multi-size .ico file
            rel_ico = f"icons/{pack_dir_name}/{icon_id}.ico"
            full_ico = PUBLIC_LIB / rel_ico
            img.save(full_ico, format="ICO", sizes=SIZES)

            # 2. Save preview PNG (128x128)
            preview_img = img.resize((128, 128), Image.Resampling.LANCZOS)
            rel_preview = f"previews/icon-{pack_dir_name}-{icon_id}.png"
            full_preview = PUBLIC_LIB / rel_preview
            preview_img.save(full_preview, "PNG")

            # 3. Compute sha256 of .ico file
            ico_bytes = full_ico.read_bytes()
            sha = hashlib.sha256(ico_bytes).hexdigest()
            sha256_dict[rel_ico] = sha

            icons_list.append({
                "id": icon_id,
                "path": rel_ico,
                "preview": rel_preview,
            })

        asset_entry = {
            "id": pack_id,
            "kind": "icon",
            "name": pack_name,
            "version": "1.0.0",
            "preview": icons_list[0]["preview"],
            "tags": pack_info["tags"],
            "author": "AuraDesk procedural artwork",
            "source": "scripts/generate_themed_icons.py",
            "license": "CC0-1.0",
            "attribution": pack_info["description"],
            "icons": icons_list,
            "color": pack_color,
            "sha256": sha256_dict,
        }

        catalog["assets"].append(asset_entry)

    with open(CATALOG_PATH, "w", encoding="utf-8") as f:
        json.dump(catalog, f, indent=2, ensure_ascii=False)
        f.write("\n")

    print(f"Successfully generated all {len(THEMED_ICON_PACKS)} icon packs!")
    print(f"Total assets in catalog: {len(catalog['assets'])}")

if __name__ == "__main__":
    generate_all()
