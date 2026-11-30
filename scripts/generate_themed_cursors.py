"""
AuraDesk Themed Cursors Generator
Generates 8 custom, high-definition Windows cursor packs matching user design sheets:
1. cartoon-cat (Mèo Hoạt Hình)
2. shiba-coffee (Cà Phê & Shiba Chill)
3. capybara-chill (Capybara Văn Phòng Chill)
4. deadline-warrior (Chiến Thần Deadline)
5. retro-tech (Retro Tech & Phím Cơ)
6. study-lab (Góc Học Tập & Thí Nghiệm)
7. art-design (Xưởng Sáng Tạo Art & Design)
8. crypto-finance (Nhà Đầu Tư & Tài Chính)

Each pack outputs 15 compliant Windows .cur files (32x32 32-bit DIB with alpha mask and hotspot)
and a custom preview card banner in public/library/previews/cursor-<id>.png.
"""

import os
import math
import struct
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
PUBLIC_LIB = ROOT / "public" / "library"
CURSORS_DIR = PUBLIC_LIB / "cursors"
PREVIEWS_DIR = PUBLIC_LIB / "previews"
CATALOG_PATH = PUBLIC_LIB / "catalog.json"

ROLES = [
    "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam",
    "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW",
    "SizeAll", "UpArrow", "Hand"
]

HOTSPOTS = {
    "Arrow": (2, 2),
    "Help": (2, 2),
    "AppStarting": (2, 2),
    "Wait": (16, 16),
    "Crosshair": (16, 16),
    "IBeam": (16, 16),
    "NWPen": (3, 28),
    "No": (16, 16),
    "SizeNS": (16, 16),
    "SizeWE": (16, 16),
    "SizeNWSE": (16, 16),
    "SizeNESW": (16, 16),
    "SizeAll": (16, 16),
    "UpArrow": (16, 3),
    "Hand": (12, 2),
}

def hex_to_rgba(hex_code, alpha=255):
    hex_code = hex_code.lstrip('#')
    if len(hex_code) == 6:
        r = int(hex_code[0:2], 16)
        g = int(hex_code[2:4], 16)
        b = int(hex_code[4:6], 16)
        return (r, g, b, alpha)
    return (255, 255, 255, alpha)

def write_cur(img: Image.Image, hot: tuple, out_path: Path):
    """Write standard 32-bit BGRA DIB Windows .cur file with 1-bit transparency mask."""
    # Ensure 32x32 RGBA
    if img.size != (32, 32):
        img = img.resize((32, 32), Image.Resampling.LANCZOS)
    if img.mode != "RGBA":
        img = img.convert("RGBA")

    # Bottom-up BGRA XOR bitmap
    flipped = img.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    raw = bytearray()
    for r, g, b, a in flipped.getdata():
        raw.extend([b, g, r, a])

    # Bottom-up 1-bit AND mask: 0 for opaque (alpha > 32), 1 for transparent
    mask_bytes = bytearray()
    for y in range(31, -1, -1):
        for byte_idx in range(4):
            val = 0
            for bit in range(8):
                x = byte_idx * 8 + bit
                alpha = img.getpixel((x, y))[3]
                if alpha <= 32:
                    val |= (1 << (7 - bit))
            mask_bytes.append(val)

    dib_size = 40 + len(raw) + len(mask_bytes)
    # BITMAPINFOHEADER: width=32, height=64 (XOR 32 + AND 32)
    header = struct.pack("<IiiHHIIiiII", 40, 32, 64, 1, 32, 0, len(raw) + len(mask_bytes), 0, 0, 0, 0)
    dib = header + bytes(raw) + bytes(mask_bytes)

    # CURSORDIR + CURSORDIRENTRY (offset 22)
    cur_header = struct.pack("<HHH", 0, 2, 1)
    cur_entry = struct.pack("<BBBBHHII", 32, 32, 0, 0, hot[0], hot[1], len(dib), 22)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_bytes(cur_header + cur_entry + dib)

# Base drawing canvas at 128x128 for 4x supersampling
def create_canvas():
    return Image.new("RGBA", (128, 128), (0, 0, 0, 0))

def finalize_canvas(im: Image.Image) -> Image.Image:
    return im.resize((32, 32), Image.Resampling.LANCZOS)

# ----------------- PACK 1: CARTOON CAT (Mèo Hoạt Hình) -----------------
def draw_cartoon_cat(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    sky = (56, 189, 248, 255)
    orange = (245, 158, 11, 255)
    cream = (255, 247, 237, 255)
    dark = (30, 41, 59, 255)
    pink = (244, 63, 94, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Cyan-blue stylish pointer with cat ears on tail
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=sky, outline=dark, width=5)
        # Inner gloss
        d.line([(12, 16), (12, 88)], fill=cream, width=3)
        # Cat ear badge on tail
        d.polygon([(68, 76), (82, 54), (96, 76)], fill=orange, outline=dark, width=3)
        d.polygon([(94, 76), (108, 54), (122, 76)], fill=orange, outline=dark, width=3)
        d.ellipse([70, 70, 120, 115], fill=orange, outline=dark, width=3)
        # Face details
        d.ellipse([80, 84, 86, 92], fill=dark)
        d.ellipse([104, 84, 110, 92], fill=dark)
        d.polygon([(92, 94), (98, 94), (95, 98)], fill=pink)

        if role == "Help":
            # Rainbow question mark in top right
            d.text((80, 4), "?", fill=pink, font=None)
            d.ellipse([84, 8, 116, 40], outline=pink, width=6)
            d.arc([86, 10, 114, 38], 180, 360, fill=orange, width=6)
            d.line([(100, 38), (100, 48)], fill=sky, width=6)
            d.ellipse([97, 54, 103, 60], fill=sky)
        elif role == "AppStarting":
            # Spinning colorful swirl
            d.ellipse([76, 76, 120, 120], outline=sky, width=6)
            d.arc([76, 76, 120, 120], 30, 180, fill=orange, width=6)

    elif role == "Hand":
        # White cartoon glove pointing with yellow star
        d.rounded_rectangle([32, 48, 104, 116], radius=20, fill=cream, outline=dark, width=5)
        d.rounded_rectangle([44, 8, 64, 96], radius=10, fill=cream, outline=dark, width=5)
        # Sparkle star at tip
        sx, sy = 54, 14
        d.polygon([(sx, sy-14), (sx+4, sy-4), (sx+14, sy), (sx+4, sy+4), (sx, sy+14), (sx-4, sy+4), (sx-14, sy), (sx-4, sy-4)], fill=orange, outline=dark, width=2)

    elif role == "IBeam":
        # Smiling yellow pencil
        d.rounded_rectangle([54, 12, 74, 104], radius=6, fill=orange, outline=dark, width=4)
        d.rectangle([54, 12, 74, 28], fill=pink, outline=dark, width=3) # Eraser
        d.polygon([(54, 104), (74, 104), (64, 124)], fill=cream, outline=dark, width=3)
        d.polygon([(60, 116), (68, 116), (64, 124)], fill=dark) # Graphite tip
        # Happy eyes
        d.ellipse([58, 48, 62, 54], fill=dark)
        d.ellipse([66, 48, 70, 54], fill=dark)
        d.arc([59, 58, 69, 68], 0, 180, fill=dark, width=2)

    elif role == "Wait":
        # Curled up sleeping cat ball
        d.ellipse([14, 14, 114, 114], fill=orange, outline=dark, width=6)
        d.polygon([(26, 26), (36, 6), (56, 24)], fill=cream, outline=dark, width=4)
        d.polygon([(72, 24), (92, 6), (102, 26)], fill=cream, outline=dark, width=4)
        # Sleeping eyes ^_^
        d.line([(40, 56), (48, 48), (56, 56)], fill=dark, width=4)
        d.line([(72, 56), (80, 48), (88, 56)], fill=dark, width=4)
        d.arc([54, 62, 74, 76], 0, 180, fill=pink, width=4)
        # Tail wrapped
        d.arc([22, 22, 106, 106], 45, 230, fill=cream, width=6)

    elif role == "No":
        # Angry cat face with red circle slash
        d.ellipse([14, 14, 114, 114], fill=pink, outline=dark, width=6)
        d.line([(28, 28), (100, 100)], fill=cream, width=12)
        d.line([(30, 30), (98, 98)], fill=dark, width=6)
        # Little angry ears
        d.polygon([(30, 26), (42, 10), (56, 24)], fill=orange)
        d.polygon([(72, 24), (86, 10), (98, 26)], fill=orange)

    elif role == "Crosshair":
        # Cat paw target
        d.ellipse([20, 20, 108, 108], outline=sky, width=4)
        d.line([(64, 12), (64, 116)], fill=dark, width=3)
        d.line([(12, 64), (116, 64)], fill=dark, width=3)
        d.ellipse([52, 52, 76, 76], fill=orange, outline=dark, width=2)

    elif role == "NWPen":
        # Fish skeleton pen
        d.line([(12, 116), (108, 20)], fill=dark, width=6)
        d.line([(12, 116), (108, 20)], fill=cream, width=3)
        for i in (36, 56, 76):
            d.line([(i-12, 128-i+12), (i+12, 128-i-12)], fill=orange, width=4)
        d.polygon([(100, 12), (116, 16), (112, 32)], fill=orange, outline=dark, width=2)

    elif role == "UpArrow":
        # Upward jumping cat arrow
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=sky, outline=dark, width=5)
        d.ellipse([54, 80, 74, 100], fill=orange)

    else: # Sizing arrows (SizeNS, SizeWE, SizeNWSE, SizeNESW, SizeAll)
        draw_cute_double_arrows(d, role, sky, dark, orange)

    return finalize_canvas(im)

# ----------------- PACK 2: SHIBA COFFEE (Cà Phê & Shiba Chill) -----------------
def draw_shiba_coffee(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    coffee = (111, 78, 55, 255)
    espresso = (62, 39, 35, 255)
    latte = (245, 235, 230, 255)
    gold = (217, 119, 6, 255)
    dark = (35, 20, 15, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Elegant wood/coffee pointer with Shiba ears
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=coffee, outline=dark, width=5)
        d.line([(12, 16), (12, 88)], fill=latte, width=3)
        # Shiba head badge on side
        d.ellipse([70, 68, 120, 118], fill=gold, outline=dark, width=4)
        d.polygon([(70, 74), (80, 50), (94, 70)], fill=espresso, outline=dark, width=3)
        d.polygon([(96, 70), (110, 50), (120, 74)], fill=espresso, outline=dark, width=3)
        # Muzzle & eyes
        d.ellipse([80, 88, 110, 112], fill=latte)
        d.ellipse([82, 80, 88, 86], fill=dark)
        d.ellipse([102, 80, 108, 86], fill=dark)
        d.ellipse([92, 92, 98, 98], fill=dark)

        if role == "Help":
            # Croissant question mark
            d.arc([80, 8, 116, 44], 160, 360, fill=gold, width=8)
            d.line([(100, 44), (96, 52)], fill=gold, width=6)
            d.ellipse([94, 60, 100, 66], fill=gold)
        elif role == "AppStarting":
            # Steaming coffee cup
            d.rounded_rectangle([80, 84, 116, 112], radius=6, fill=latte, outline=dark, width=3)
            d.arc([76, 70, 96, 84], 180, 360, fill=gold, width=2)
            d.arc([98, 70, 118, 84], 180, 360, fill=gold, width=2)

    elif role == "Hand":
        # Shiba paw touching a roasted coffee bean
        d.ellipse([40, 50, 88, 108], fill=gold, outline=dark, width=5)
        # Paw pads
        d.ellipse([54, 74, 74, 94], fill=espresso)
        d.ellipse([44, 56, 54, 68], fill=espresso)
        d.ellipse([58, 48, 68, 60], fill=espresso)
        d.ellipse([74, 56, 84, 68], fill=espresso)
        # Coffee bean at click point
        d.ellipse([40, 8, 66, 40], fill=coffee, outline=dark, width=3)
        d.arc([46, 14, 60, 34], 45, 225, fill=latte, width=2)

    elif role == "IBeam":
        # Two aromatic cinnamon sticks tied together
        d.line([(56, 12), (56, 116)], fill=coffee, width=8)
        d.line([(72, 12), (72, 116)], fill=gold, width=8)
        # Twine tie
        d.line([(48, 60), (80, 60)], fill=latte, width=6)
        d.line([(48, 68), (80, 68)], fill=latte, width=6)
        d.line([(44, 12), (84, 12)], fill=dark, width=4)
        d.line([(44, 116), (84, 116)], fill=dark, width=4)

    elif role == "Wait":
        # Warm ceramic coffee cup with steam
        d.ellipse([24, 40, 104, 90], fill=latte, outline=dark, width=5)
        d.ellipse([32, 48, 96, 76], fill=espresso)
        d.arc([88, 50, 118, 80], 270, 90, fill=latte, width=5) # Handle
        # Steam swirls
        d.arc([44, 12, 60, 36], 180, 360, fill=gold, width=4)
        d.arc([68, 8, 84, 32], 0, 180, fill=gold, width=4)

    elif role == "No":
        # Wooden "CLOSED / HẾT GIỜ" sign
        d.rounded_rectangle([16, 28, 112, 96], radius=10, fill=gold, outline=dark, width=5)
        d.line([(28, 44), (100, 80)], fill=dark, width=8)
        d.line([(28, 80), (100, 44)], fill=dark, width=8)
        d.line([(64, 10), (64, 28)], fill=coffee, width=4) # Hanging rope

    elif role == "Crosshair":
        d.ellipse([24, 24, 104, 104], outline=coffee, width=5)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.ellipse([56, 56, 72, 72], fill=latte, outline=dark, width=2)

    elif role == "NWPen":
        # Classic wooden fountain pen with brass nib
        d.polygon([(16, 112), (32, 96), (104, 24), (116, 36), (44, 108)], fill=coffee, outline=dark, width=4)
        d.polygon([(12, 116), (20, 108), (28, 116)], fill=gold, outline=dark, width=3) # Nib tip

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=coffee, outline=dark, width=5)
        d.ellipse([54, 80, 74, 100], fill=gold)

    else:
        draw_cute_double_arrows(d, role, coffee, dark, gold)

    return finalize_canvas(im)

# ----------------- PACK 3: CAPYBARA CHILL (Capybara Văn Phòng Chill) -----------------
def draw_capybara_chill(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    sage = (96, 128, 102, 255)
    matcha = (77, 124, 15, 255)
    brown = (133, 77, 14, 255)
    orange = (249, 115, 22, 255)
    dark = (25, 45, 30, 255)
    cream = (240, 248, 235, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Fresh sage green leaf pointer with Capybara head
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=sage, outline=dark, width=5)
        d.line([(12, 16), (12, 88)], fill=cream, width=3)
        # Capybara head badge with orange fruit on top
        d.rounded_rectangle([70, 72, 120, 116], radius=16, fill=brown, outline=dark, width=4)
        d.ellipse([70, 74, 82, 86], fill=dark) # Ear
        d.ellipse([80, 84, 86, 90], fill=dark) # Eye
        d.ellipse([104, 94, 112, 102], fill=dark) # Snout
        # Orange on head
        d.ellipse([84, 56, 104, 76], fill=orange, outline=dark, width=3)
        d.line([(94, 54), (96, 50)], fill=matcha, width=3)

        if role == "Help":
            # Twisting vine question mark
            d.arc([80, 8, 116, 44], 160, 360, fill=matcha, width=8)
            d.line([(100, 44), (96, 54)], fill=matcha, width=6)
            d.ellipse([94, 62, 102, 70], fill=orange)
        elif role == "AppStarting":
            # Little watering can
            d.rounded_rectangle([80, 84, 116, 112], radius=6, fill=cream, outline=dark, width=3)
            d.line([(116, 92), (124, 86)], fill=dark, width=3)

    elif role == "Hand":
        # Capybara paw pressing a green moss button / succulent
        d.ellipse([36, 48, 92, 112], fill=brown, outline=dark, width=5)
        # Claws
        d.line([(48, 48), (48, 38)], fill=dark, width=4)
        d.line([(64, 44), (64, 34)], fill=dark, width=4)
        d.line([(80, 48), (80, 38)], fill=dark, width=4)
        # Green button clicked
        d.ellipse([36, 12, 76, 42], fill=matcha, outline=dark, width=4)
        d.ellipse([44, 18, 68, 36], fill=sage)

    elif role == "IBeam":
        # Fresh bamboo stalk with green nodes
        d.line([(64, 12), (64, 116)], fill=matcha, width=12)
        d.line([(52, 40), (76, 40)], fill=dark, width=4)
        d.line([(52, 80), (76, 80)], fill=dark, width=4)
        # Leaves
        d.polygon([(64, 40), (84, 30), (72, 44)], fill=sage, outline=dark, width=2)
        d.polygon([(64, 80), (44, 70), (56, 84)], fill=sage, outline=dark, width=2)
        d.line([(48, 12), (80, 12)], fill=dark, width=4)
        d.line([(48, 116), (80, 116)], fill=dark, width=4)

    elif role == "Wait":
        # Capybara in matcha tea cup relaxing
        d.ellipse([20, 50, 108, 106], fill=matcha, outline=dark, width=5)
        d.rounded_rectangle([44, 24, 88, 64], radius=14, fill=brown, outline=dark, width=4)
        # Orange on head
        d.ellipse([58, 12, 74, 28], fill=orange, outline=dark, width=2)
        d.ellipse([52, 38, 56, 42], fill=dark)
        d.ellipse([76, 38, 80, 42], fill=dark)

    elif role == "No":
        # Capybara sleeping with "NGHỈ TRƯA" sign
        d.rounded_rectangle([16, 24, 112, 92], radius=10, fill=cream, outline=dark, width=5)
        d.line([(28, 36), (100, 80)], fill=dark, width=8)
        d.line([(28, 80), (100, 36)], fill=dark, width=8)
        d.ellipse([70, 76, 110, 104], fill=brown) # Sleeping snoozing head

    elif role == "Crosshair":
        d.ellipse([24, 24, 104, 104], outline=sage, width=5)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.ellipse([56, 56, 72, 72], fill=orange, outline=dark, width=2)

    elif role == "NWPen":
        # Green highlighter marker
        d.polygon([(16, 112), (32, 96), (104, 24), (116, 36), (44, 108)], fill=matcha, outline=dark, width=4)
        d.polygon([(12, 116), (20, 108), (28, 116)], fill=cream, outline=dark, width=3)

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=sage, outline=dark, width=5)
        d.ellipse([54, 80, 74, 100], fill=orange)

    else:
        draw_cute_double_arrows(d, role, sage, dark, orange)

    return finalize_canvas(im)

# ----------------- PACK 4: DEADLINE WARRIOR (Chiến Thần Deadline) -----------------
def draw_deadline_warrior(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    red = (220, 38, 38, 255)
    yellow = (250, 204, 21, 255)
    white = (255, 255, 255, 255)
    dark = (30, 25, 25, 255)
    orange = (249, 115, 22, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Crisp aerodynamic paper airplane cursor
        pts = [(10, 10), (114, 58), (64, 72), (48, 114)]
        d.polygon(pts, fill=white, outline=dark, width=5)
        d.line([(10, 10), (64, 72)], fill=red, width=4) # Fold crease
        d.polygon([(64, 72), (48, 114), (44, 68)], fill=yellow, outline=dark, width=3)

        if role == "Help":
            # Urgent Idea lightbulb
            d.ellipse([80, 68, 116, 104], fill=yellow, outline=dark, width=4)
            d.line([(98, 104), (98, 116)], fill=dark, width=4)
            d.text((92, 74), "?", fill=dark)
        elif role == "AppStarting":
            # Rocket fire exhaust
            d.polygon([(40, 94), (20, 116), (46, 106), (56, 120)], fill=orange)

    elif role == "Hand":
        # Golden APPROVED ink stamp held in hand
        d.rounded_rectangle([36, 16, 92, 64], radius=10, fill=dark, outline=white, width=3)
        d.rounded_rectangle([20, 64, 108, 92], radius=8, fill=yellow, outline=dark, width=4)
        # Star stamp
        sx, sy = 64, 78
        d.polygon([(sx, sy-10), (sx+3, sy-3), (sx+10, sy), (sx+3, sy+3), (sx, sy+10), (sx-3, sy+3), (sx-10, sy), (sx-3, sy-3)], fill=red)

    elif role == "IBeam":
        # Sharp yellow HB pencil with pink eraser
        d.rectangle([54, 18, 74, 96], fill=yellow, outline=dark, width=4)
        d.rectangle([54, 12, 74, 26], fill=red, outline=dark, width=3) # Eraser
        d.polygon([(54, 96), (74, 96), (64, 120)], fill=white, outline=dark, width=3)
        d.polygon([(60, 110), (68, 110), (64, 120)], fill=dark) # Lead tip

    elif role == "Wait":
        # Burning desk calendar in flames
        d.rounded_rectangle([32, 40, 96, 108], radius=8, fill=white, outline=dark, width=5)
        d.rectangle([32, 40, 96, 60], fill=red)
        # Flames on top
        d.polygon([(40, 40), (48, 12), (60, 36), (74, 8), (86, 36), (96, 18)], fill=orange, outline=dark, width=3)
        d.text((54, 70), "!", fill=red)

    elif role == "No":
        # Octagonal red STOP sign "5:00 PM Tan Ca"
        pts = [(44, 20), (84, 20), (108, 44), (108, 84), (84, 108), (44, 108), (20, 84), (20, 44)]
        d.polygon(pts, fill=red, outline=dark, width=5)
        d.line([(36, 36), (92, 92)], fill=white, width=8)
        d.line([(36, 92), (92, 36)], fill=white, width=8)

    elif role == "Crosshair":
        d.ellipse([24, 24, 104, 104], outline=red, width=5)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.ellipse([58, 58, 70, 70], fill=yellow, outline=dark, width=2)

    elif role == "NWPen":
        # Silver steel paperclip stylus
        d.rounded_rectangle([20, 20, 108, 108], radius=24, outline=dark, width=8)
        d.rounded_rectangle([36, 36, 92, 92], radius=16, outline=yellow, width=6)

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=red, outline=dark, width=5)
        d.polygon([(64, 24), (38, 54), (54, 54), (54, 106), (74, 106), (74, 54), (90, 54)], fill=yellow)

    else:
        draw_cute_double_arrows(d, role, yellow, dark, red)

    return finalize_canvas(im)

# ----------------- PACK 5: RETRO TECH (Retro Tech & Phím Cơ) -----------------
def draw_retro_tech(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    amber = (245, 158, 11, 255)
    slate = (30, 41, 59, 255)
    cream = (254, 243, 199, 255)
    dark = (15, 23, 42, 255)
    orange = (234, 88, 12, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Beveled isometric mechanical retro cursor
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=cream, outline=dark, width=5)
        d.polygon([(14, 16), (14, 88), (32, 70), (48, 62)], fill=amber)
        # Mechanical keyboard switch badge on bottom
        d.rounded_rectangle([72, 70, 118, 116], radius=8, fill=slate, outline=dark, width=4)
        d.rectangle([86, 60, 104, 76], fill=orange, outline=dark, width=3) # Switch stem

        if role == "Help":
            # Amber LED dot matrix question mark
            d.ellipse([90, 14, 98, 22], fill=amber)
            d.ellipse([100, 14, 108, 22], fill=amber)
            d.ellipse([104, 26, 112, 34], fill=amber)
            d.ellipse([96, 38, 104, 46], fill=amber)
            d.ellipse([96, 54, 104, 62], fill=amber)
        elif role == "AppStarting":
            d.arc([74, 74, 116, 116], 0, 270, fill=amber, width=6)

    elif role == "Hand":
        # Chunky retro keyboard "ENTER" keycap
        d.rounded_rectangle([28, 24, 104, 96], radius=10, fill=orange, outline=dark, width=5)
        d.rounded_rectangle([36, 32, 96, 88], radius=6, fill=cream)
        # Enter arrow symbol ↵
        d.line([(80, 50), (80, 68), (52, 68)], fill=dark, width=5)
        d.polygon([(54, 60), (44, 68), (54, 76)], fill=dark)

    elif role == "IBeam":
        # Amber Nixie tube / glowing CRT filament
        d.rounded_rectangle([52, 12, 76, 116], radius=10, fill=dark, outline=slate, width=3)
        d.line([(64, 18), (64, 110)], fill=amber, width=6)
        d.ellipse([58, 58, 70, 70], fill=orange)

    elif role == "Wait":
        # 3.5" retro floppy diskette
        d.rounded_rectangle([24, 24, 104, 104], radius=6, fill=slate, outline=dark, width=5)
        d.rectangle([40, 24, 88, 54], fill=cream, outline=dark, width=3) # Metal slider
        d.rectangle([34, 68, 94, 98], fill=amber, outline=dark, width=3) # Label

    elif role == "No":
        # Classic CRT monitor with X_X dead face
        d.rounded_rectangle([18, 24, 110, 96], radius=12, fill=cream, outline=dark, width=5)
        d.rounded_rectangle([28, 34, 100, 86], radius=8, fill=dark)
        # X_X eyes
        d.line([(40, 48), (56, 64)], fill=amber, width=4)
        d.line([(40, 64), (56, 48)], fill=amber, width=4)
        d.line([(72, 48), (88, 64)], fill=amber, width=4)
        d.line([(72, 64), (88, 48)], fill=amber, width=4)

    elif role == "Crosshair":
        d.rectangle([24, 24, 104, 104], outline=amber, width=4)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.rectangle([58, 58, 70, 70], fill=cream)

    elif role == "NWPen":
        # Digital graphics tablet stylus
        d.polygon([(16, 112), (32, 96), (104, 24), (116, 36), (44, 108)], fill=dark, outline=slate, width=4)
        d.rectangle([(64, 52), (80, 64)], fill=amber) # Rocker button

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=cream, outline=dark, width=5)
        d.line([(64, 20), (64, 108)], fill=amber, width=4)

    else:
        draw_cute_double_arrows(d, role, amber, dark, cream)

    return finalize_canvas(im)

# ----------------- PACK 6: STUDY LAB (Góc Học Tập & Thí Nghiệm) -----------------
def draw_study_lab(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    green = (45, 90, 39, 255)
    chalk = (248, 250, 252, 255)
    gold = (234, 179, 8, 255)
    dark = (20, 35, 20, 255)
    cyan = (6, 182, 212, 255)
    red = (239, 68, 68, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Chalkboard-green wooden pointer with wise owl badge
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=red, outline=dark, width=5)
        d.line([(12, 16), (12, 88)], fill=chalk, width=3)
        # Owl face badge
        d.ellipse([70, 68, 120, 118], fill=gold, outline=dark, width=4)
        d.ellipse([76, 76, 92, 92], fill=chalk, outline=dark, width=2)
        d.ellipse([98, 76, 114, 92], fill=chalk, outline=dark, width=2)
        d.ellipse([82, 82, 86, 86], fill=dark)
        d.ellipse([104, 82, 108, 86], fill=dark)
        d.polygon([(92, 94), (98, 94), (95, 102)], fill=dark) # Beak

        if role == "Help":
            # Lightbulb of knowledge
            d.ellipse([82, 12, 114, 44], fill=gold, outline=dark, width=3)
            d.rectangle([92, 44, 104, 52], fill=dark)
        elif role == "AppStarting":
            # Atom electron orbit
            d.ellipse([74, 74, 116, 116], outline=cyan, width=4)
            d.ellipse([92, 92, 100, 100], fill=red)

    elif role == "Hand":
        # Hand pointing to golden star "10 Điểm / A+"
        d.rounded_rectangle([32, 48, 104, 116], radius=20, fill=chalk, outline=dark, width=5)
        d.rounded_rectangle([44, 8, 64, 96], radius=10, fill=chalk, outline=dark, width=5)
        # Golden medal badge
        d.ellipse([64, 14, 108, 58], fill=gold, outline=dark, width=4)
        d.text((78, 24), "10", fill=red)

    elif role == "IBeam":
        # Classroom white chalk stick & glass test tube
        d.polygon([(56, 14), (72, 14), (68, 114), (52, 114)], fill=chalk, outline=dark, width=4)
        d.line([(44, 14), (80, 14)], fill=dark, width=4)
        d.line([(44, 114), (80, 114)], fill=dark, width=4)

    elif role == "Wait":
        # Chemical flask with bubbling liquid
        pts = [(54, 20), (74, 20), (74, 46), (104, 104), (24, 104), (54, 46)]
        d.polygon(pts, fill=chalk, outline=dark, width=5)
        d.polygon([(36, 84), (92, 84), (100, 100), (28, 100)], fill=cyan)
        d.ellipse([54, 60, 64, 70], fill=chalk) # Bubble

    elif role == "No":
        # Red book slamming with "Sai CT" (Wrong formula)
        d.rounded_rectangle([18, 24, 110, 96], radius=10, fill=red, outline=dark, width=5)
        d.line([(28, 36), (100, 84)], fill=chalk, width=8)
        d.line([(28, 84), (100, 36)], fill=chalk, width=8)

    elif role == "Crosshair":
        d.ellipse([24, 24, 104, 104], outline=green, width=5)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.ellipse([58, 58, 70, 70], fill=gold, outline=dark, width=2)

    elif role == "NWPen":
        # Laboratory glass pipette dropper
        d.polygon([(16, 112), (32, 96), (104, 24), (116, 36), (44, 108)], fill=cyan, outline=dark, width=4)
        d.ellipse([100, 14, 120, 34], fill=red) # Bulb

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=green, outline=dark, width=5)
        d.line([(64, 20), (64, 108)], fill=chalk, width=4)

    else:
        draw_cute_double_arrows(d, role, green, dark, gold)

    return finalize_canvas(im)

# ----------------- PACK 7: ART & DESIGN (Xưởng Sáng Tạo Art & Design) -----------------
def draw_art_design(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    purple = (139, 92, 246, 255)
    pink = (236, 72, 153, 255)
    cyan = (6, 182, 212, 255)
    gold = (245, 158, 11, 255)
    dark = (25, 20, 35, 255)
    white = (255, 255, 255, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Precision Pen Tool Bézier nib with cheerful gradient
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=purple, outline=dark, width=5)
        d.line([(12, 16), (12, 88)], fill=white, width=3)
        # Pen tool nib badge
        d.polygon([(70, 96), (92, 60), (114, 96)], fill=pink, outline=dark, width=3)
        d.ellipse([88, 80, 96, 88], fill=white) # Nib hole

        if role == "Help":
            # Rainbow brush with Pantone fan
            d.arc([80, 8, 116, 44], 160, 360, fill=gold, width=8)
            d.line([(100, 44), (96, 54)], fill=pink, width=6)
            d.ellipse([94, 62, 102, 70], fill=cyan)
        elif role == "AppStarting":
            # Rotating color wheel
            d.ellipse([74, 74, 116, 116], outline=cyan, width=5)
            d.arc([74, 74, 116, 116], 0, 120, fill=pink, width=5)
            d.arc([74, 74, 116, 116], 120, 240, fill=gold, width=5)

    elif role == "Hand":
        # Sparkling 4-point magic star cursor
        sx, sy = 64, 40
        d.polygon([(sx, sy-28), (sx+8, sy-8), (sx+28, sy), (sx+8, sy+8), (sx, sy+28), (sx-8, sy+8), (sx-28, sy), (sx-8, sy-8)], fill=gold, outline=dark, width=4)
        # Hand pointing
        d.rounded_rectangle([44, 48, 94, 114], radius=16, fill=white, outline=dark, width=4)

    elif role == "IBeam":
        # Fine-bristle wooden artist paintbrush with wet paint tip
        d.line([(64, 24), (64, 116)], fill=gold, width=8)
        d.rounded_rectangle([56, 10, 72, 34], radius=6, fill=purple, outline=dark, width=3) # Wet bristles
        d.line([(48, 12), (80, 12)], fill=dark, width=4)
        d.line([(48, 116), (80, 116)], fill=dark, width=4)

    elif role == "Wait":
        # 12-color wheel spinning
        d.ellipse([20, 20, 108, 108], outline=dark, width=5)
        colors = [purple, pink, gold, cyan]
        for idx, col in enumerate(colors):
            d.pieslice([20, 20, 108, 108], idx*90, (idx+1)*90, fill=col)
        d.ellipse([50, 50, 78, 78], fill=dark) # Hub

    elif role == "No":
        # Crashing dialog "File_Final_v99 Crashing" with crying icon
        d.rounded_rectangle([18, 24, 110, 96], radius=10, fill=cyan, outline=dark, width=5)
        d.rectangle([18, 24, 110, 44], fill=purple)
        d.line([(32, 48), (96, 88)], fill=pink, width=8)
        d.line([(32, 88), (96, 48)], fill=pink, width=8)

    elif role == "Crosshair":
        d.ellipse([24, 24, 104, 104], outline=purple, width=5)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.rectangle([58, 58, 70, 70], fill=pink, outline=dark, width=2)

    elif role == "NWPen":
        # Wacom digital drawing stylus
        d.polygon([(16, 112), (32, 96), (104, 24), (116, 36), (44, 108)], fill=purple, outline=dark, width=4)
        d.line([(24, 104), (32, 112)], fill=cyan, width=4)

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=purple, outline=dark, width=5)
        d.line([(64, 20), (64, 108)], fill=pink, width=4)

    else:
        draw_cute_double_arrows(d, role, purple, dark, pink)

    return finalize_canvas(im)

# ----------------- PACK 8: CRYPTO FINANCE (Nhà Đầu Tư & Tài Chính) -----------------
def draw_crypto_finance(role: str) -> Image.Image:
    im = create_canvas()
    d = ImageDraw.Draw(im)
    green = (16, 185, 129, 255)
    gold = (245, 158, 11, 255)
    dark_green = (6, 78, 59, 255)
    dark = (15, 25, 20, 255)
    white = (255, 255, 255, 255)
    red = (239, 68, 68, 255)

    if role in ("Arrow", "AppStarting", "Help"):
        # Bullish upward green trend arrow with gold edge
        pts = [(8, 8), (8, 96), (32, 74), (52, 114), (68, 106), (48, 66), (88, 66)]
        d.polygon(pts, fill=green, outline=dark, width=5)
        d.line([(12, 16), (12, 88)], fill=gold, width=4)
        # Wall Street Bull badge on side
        d.ellipse([70, 68, 120, 118], fill=gold, outline=dark, width=4)
        d.polygon([(72, 72), (64, 50), (84, 68)], fill=dark_green, outline=dark, width=2) # Left horn
        d.polygon([(118, 72), (126, 50), (106, 68)], fill=dark_green, outline=dark, width=2) # Right horn
        d.ellipse([80, 84, 88, 92], fill=dark)
        d.ellipse([102, 84, 110, 92], fill=dark)

        if role == "Help":
            # Gold coin question mark
            d.ellipse([84, 14, 116, 46], fill=gold, outline=dark, width=3)
            d.text((96, 20), "?", fill=dark)
        elif role == "AppStarting":
            # "To The Moon" rocket
            d.polygon([(88, 80), (104, 64), (120, 80)], fill=white, outline=dark, width=3)
            d.polygon([(96, 80), (104, 96), (112, 80)], fill=gold)

    elif role == "Hand":
        # Faceted sparkling Diamond Hand ("Bàn Tay Kim Cương")
        dx, dy = 64, 40
        pts = [(dx, dy-24), (dx+24, dy-10), (dx+16, dy+24), (dx-16, dy+24), (dx-24, dy-10)]
        d.polygon(pts, fill=white, outline=dark, width=4)
        d.line([(dx, dy-24), (dx, dy+24)], fill=green, width=2)
        d.line([(dx-24, dy-10), (dx+24, dy-10)], fill=green, width=2)
        # Hand holding
        d.rounded_rectangle([40, 52, 92, 114], radius=14, fill=gold, outline=dark, width=4)

    elif role == "IBeam":
        # Candlestick chart: green body with high/low wicks
        d.line([(64, 10), (64, 118)], fill=dark, width=4)
        d.rectangle([52, 34, 76, 92], fill=green, outline=dark, width=4)
        d.line([(44, 10), (84, 10)], fill=dark, width=4)
        d.line([(44, 118), (84, 118)], fill=dark, width=4)

    elif role == "Wait":
        # Golden Bitcoin spinning coin
        d.ellipse([20, 20, 108, 108], fill=gold, outline=dark, width=6)
        d.ellipse([30, 30, 98, 98], outline=dark_green, width=3)
        # ₿ symbol
        d.line([(54, 38), (54, 90)], fill=dark_green, width=8)
        d.arc([48, 38, 80, 64], 270, 90, fill=dark_green, width=8)
        d.arc([48, 64, 84, 90], 270, 90, fill=dark_green, width=8)

    elif role == "No":
        # Crying bear with red stop sign "Đu Đỉnh Cháy TK"
        d.ellipse([20, 20, 108, 108], fill=red, outline=dark, width=6)
        d.line([(34, 34), (94, 94)], fill=white, width=10)
        d.line([(34, 94), (94, 34)], fill=white, width=10)

    elif role == "Crosshair":
        d.ellipse([24, 24, 104, 104], outline=green, width=5)
        d.line([(64, 14), (64, 114)], fill=dark, width=3)
        d.line([(14, 64), (114, 64)], fill=dark, width=3)
        d.ellipse([58, 58, 70, 70], fill=gold, outline=dark, width=2)

    elif role == "NWPen":
        # 24K gold executive bullion pen
        d.polygon([(16, 112), (32, 96), (104, 24), (116, 36), (44, 108)], fill=gold, outline=dark, width=4)
        d.polygon([(12, 116), (20, 108), (28, 116)], fill=white, outline=dark, width=3)

    elif role == "UpArrow":
        d.polygon([(64, 10), (24, 58), (48, 58), (48, 114), (80, 114), (80, 58), (104, 58)], fill=green, outline=dark, width=5)
        d.line([(64, 20), (64, 108)], fill=gold, width=4)

    else:
        draw_cute_double_arrows(d, role, green, dark, gold)

    return finalize_canvas(im)

# Helper for bidirectional resize arrows
def draw_cute_double_arrows(d, role, fill, outline, accent):
    if role == "SizeNS":
        d.polygon([(64, 12), (40, 40), (56, 40), (56, 88), (40, 88), (64, 116), (88, 88), (72, 88), (72, 40), (88, 40)], fill=fill, outline=outline, width=4)
        d.ellipse([58, 58, 70, 70], fill=accent, outline=outline, width=2)
    elif role == "SizeWE":
        d.polygon([(12, 64), (40, 40), (40, 56), (88, 56), (88, 40), (116, 64), (88, 88), (88, 72), (40, 72), (40, 88)], fill=fill, outline=outline, width=4)
        d.ellipse([58, 58, 70, 70], fill=accent, outline=outline, width=2)
    elif role == "SizeNWSE":
        d.line([(24, 24), (104, 104)], fill=fill, width=12)
        d.line([(24, 24), (104, 104)], fill=accent, width=4)
        d.polygon([(14, 14), (44, 18), (18, 44)], fill=fill, outline=outline, width=3)
        d.polygon([(114, 114), (84, 110), (110, 84)], fill=fill, outline=outline, width=3)
    elif role == "SizeNESW":
        d.line([(104, 24), (24, 104)], fill=fill, width=12)
        d.line([(104, 24), (24, 104)], fill=accent, width=4)
        d.polygon([(114, 14), (84, 18), (110, 44)], fill=fill, outline=outline, width=3)
        d.polygon([(14, 114), (44, 110), (18, 84)], fill=fill, outline=outline, width=3)
    else: # SizeAll
        d.polygon([(64, 12), (52, 32), (60, 32), (60, 60), (32, 60), (32, 52), (12, 64), (32, 76), (32, 68), (60, 68), (60, 96), (52, 96), (64, 116), (76, 96), (68, 96), (68, 68), (96, 68), (96, 76), (116, 64), (96, 52), (96, 60), (68, 60), (68, 32), (76, 32)], fill=fill, outline=outline, width=3)
        d.ellipse([56, 56, 72, 72], fill=accent, outline=outline, width=2)

THEMED_PACKS = [
    {
        "id": "cartoon-cat",
        "name": "Mèo Hoạt Hình",
        "color": "#F59E0B",
        "tags": ["cartoon", "cat", "cute", "anime", "fun"],
        "fn": draw_cartoon_cat,
        "description": "Bộ con trỏ chuột Mèo Hoạt Hình ngộ nghĩnh, tai mèo, xương cá và vuốt mèo kẹo ngọt.",
    },
    {
        "id": "shiba-coffee",
        "name": "Cà Phê & Shiba Chill",
        "color": "#8B5A2B",
        "tags": ["shiba", "coffee", "chill", "minimal", "relax"],
        "fn": draw_shiba_coffee,
        "description": "Dành cho Người lớn & Dân văn phòng - Tone cà phê espresso ấm cúng và chú cún Shiba thư giãn.",
    },
    {
        "id": "capybara-chill",
        "name": "Capybara Văn Phòng Chill",
        "color": "#608066",
        "tags": ["capybara", "chill", "healing", "green", "office"],
        "fn": draw_capybara_chill,
        "description": "Phong cách Chữa lành & Vô tri - Capybara đội quả cam, tre xanh và bồn tắm matcha.",
    },
    {
        "id": "deadline-warrior",
        "name": "Chiến Thần Deadline",
        "color": "#EF4444",
        "tags": ["deadline", "office", "humor", "energetic", "work"],
        "fn": draw_deadline_warrior,
        "description": "Phong cách Hài hước & Năng động - Máy bay giấy, lịch bốc cháy và con dấu Approved.",
    },
    {
        "id": "retro-tech",
        "name": "Retro Tech & Phím Cơ",
        "color": "#D97706",
        "tags": ["retro", "tech", "keyboard", "vintage", "it"],
        "fn": draw_retro_tech,
        "description": "Dành cho Dân văn phòng & IT - Switch cơ, phím Enter, đĩa mềm 3.5 và màn hình CRT cổ điển.",
    },
    {
        "id": "study-lab",
        "name": "Góc Học Tập & Thí Nghiệm",
        "color": "#2D5A27",
        "tags": ["study", "science", "teacher", "student", "lab"],
        "fn": draw_study_lab,
        "description": "Dành cho Giáo viên & Học sinh - Cú mèo thông thái, quỹ đạo nguyên tử và bình thí nghiệm hóa học.",
    },
    {
        "id": "art-design",
        "name": "Xưởng Sáng Tạo Art & Design",
        "color": "#8B5CF6",
        "tags": ["art", "design", "creative", "artist", "rainbow"],
        "fn": draw_art_design,
        "description": "Dành cho Designer, Artist & Editor - Bút Pen Tool Bézier, bánh xe màu và cọ vẽ nghệ thuật.",
    },
    {
        "id": "crypto-finance",
        "name": "Nhà Đầu Tư & Tài Chính",
        "color": "#10B981",
        "tags": ["crypto", "finance", "trader", "wealth", "gold"],
        "fn": draw_crypto_finance,
        "description": "Dành cho Trader, Crypto & Kinh doanh - Bò tài chính, nến xanh tăng trưởng, Bitcoin và bàn tay kim cương.",
    },
]

def generate_all():
    PREVIEWS_DIR.mkdir(parents=True, exist_ok=True)
    CURSORS_DIR.mkdir(parents=True, exist_ok=True)

    with open(CATALOG_PATH, "r", encoding="utf-8") as f:
        catalog = json.load(f)

    # Remove any existing versions of these 8 packs to overwrite cleanly
    new_ids = {f"cursor-{p['id']}" for p in THEMED_PACKS}
    catalog["assets"] = [a for a in catalog["assets"] if a["id"] not in new_ids]

    for pack_info in THEMED_PACKS:
        pack_id = pack_info["id"]
        pack_name = pack_info["name"]
        pack_color = pack_info["color"]
        draw_fn = pack_info["fn"]

        pack_dir = CURSORS_DIR / pack_id
        pack_dir.mkdir(parents=True, exist_ok=True)

        roles_dict = {}
        sha256_dict = {}

        # Sheet for preview banner (480 x 96 on dark translucent surface)
        sheet = Image.new("RGBA", (480, 96), (18, 20, 28, 255))
        d_sheet = ImageDraw.Draw(sheet)
        # Subtle glass border
        d_sheet.rounded_rectangle([2, 2, 477, 93], radius=10, outline=(255, 255, 255, 30), width=1)

        print(f"Generating cursor pack: {pack_name} ({pack_id})...")

        for idx, role in enumerate(ROLES):
            cur_img = draw_fn(role)
            hot = HOTSPOTS[role]
            rel_path = f"cursors/{pack_id}/{role}.cur"
            full_path = PUBLIC_LIB / rel_path

            write_cur(cur_img, hot, full_path)

            roles_dict[role] = {
                "path": rel_path,
                "hotspot": list(hot),
                "width": 32,
                "height": 32,
            }

            file_bytes = full_path.read_bytes()
            sha256_dict[rel_path] = hashlib.sha256(file_bytes).hexdigest()

            # Paste into preview banner
            x_pos = 10 + (idx % 15) * 31
            sheet.paste(cur_img, (x_pos, 32), cur_img)

        # Add name label to preview sheet
        d_sheet.text((14, 10), f"{pack_name}", fill=(255, 255, 255, 230))
        d_sheet.ellipse([456, 12, 468, 24], fill=hex_to_rgba(pack_color))

        preview_rel = f"previews/cursor-{pack_id}.png"
        preview_full = PUBLIC_LIB / preview_rel
        sheet.save(preview_full, "PNG")

        asset_entry = {
            "id": f"cursor-{pack_id}",
            "kind": "cursor",
            "name": pack_name,
            "version": "1.0.0",
            "preview": preview_rel,
            "tags": pack_info["tags"],
            "author": "AuraDesk procedural artwork",
            "source": "scripts/generate_themed_cursors.py",
            "license": "CC0-1.0",
            "attribution": pack_info["description"],
            "roles": roles_dict,
            "color": pack_color,
            "sha256": sha256_dict,
        }

        catalog["assets"].append(asset_entry)

    # Save catalog.json
    with open(CATALOG_PATH, "w", encoding="utf-8") as f:
        json.dump(catalog, f, indent=2, ensure_ascii=False)
        f.write("\n")

    print(f"Successfully generated all {len(THEMED_PACKS)} cursor packs!")
    print(f"Total assets in catalog: {len(catalog['assets'])}")

if __name__ == "__main__":
    generate_all()
