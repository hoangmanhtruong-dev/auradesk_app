"""Generate original AuraDesk beta artwork. Requires Pillow >= 10.
Run from the repository root: python scripts/generate-library.py
No third-party artwork, fonts or network resources are used.
"""
import hashlib
import io
import json
import math
import struct
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "public" / "library"
ROLES = ["Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen",
         "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand"]
THEMES = [
    ("obsidian", "#64748b", "Dark", "minimal"),
    ("midnight", "#3b82f6", "Dark", "night"),
    ("aurora", "#2dd4bf", "Dark", "abstract"),
    ("forest", "#22c55e", "Dark", "nature"),
    ("ocean", "#06b6d4", "Dark", "nature"),
    ("sunset", "#fb7185", "Dark", "warm"),
    ("sakura", "#ec4899", "Light", "pastel"),
    ("sandstone", "#d6a76c", "Light", "warm"),
    ("snow", "#38bdf8", "Light", "minimal"),
    ("lavender", "#a78bfa", "Light", "pastel"),
    ("synthwave", "#d946ef", "Dark", "retro"),
    ("monochrome", "#a3a3a3", "Dark", "minimal"),
]
PALETTES = {
    "Blues": ["#0078d7", "#2563eb", "#3b82f6", "#38bdf8", "#06b6d4", "#0e7490"],
    "Greens": ["#2dd4bf", "#14b8a6", "#10b981", "#22c55e", "#84cc16", "#4d7c0f"],
    "Warm": ["#f59e0b", "#f97316", "#ea580c", "#d6a76c", "#fbbf24", "#fb7185"],
    "Pink": ["#ec4899", "#f472b6", "#f43f5e", "#e11d48", "#fda4af", "#be185d"],
    "Violet": ["#8b5cf6", "#a78bfa", "#7c3aed", "#6366f1", "#d946ef", "#c084fc"],
    "Neutral": ["#64748b", "#94a3b8", "#a3a3a3", "#d4d4d4", "#78716c", "#475569"],
}
PACKS = ["graphite", "ocean", "emerald", "coral", "lavender", "snow"]
COLORS = ["#64748b", "#06b6d4", "#22c55e", "#fb7185", "#a78bfa", "#e2e8f0"]
LICENSE = {
    "author": "AuraDesk procedural artwork",
    "source": "scripts/generate-library.py",
    "license": "CC0-1.0",
    "attribution": "Original geometric artwork generated for AuraDesk; attribution appreciated, not required.",
}
catalog = {"schema_version": 1, "version": "1.0.0", "assets": [], "collections": []}


def rgb(h):
    return tuple(bytes.fromhex(h.lstrip("#")))


def save(image, relative, **kwargs):
    path = OUT / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path, **kwargs)
    return relative


def record(asset_id, kind, name, preview, tags, **extra):
    asset = dict(id=asset_id, kind=kind, name=name, version="1.0.0",
                 preview=preview, tags=tags, **LICENSE, **extra)
    catalog["assets"].append(asset)
    return asset


def wallpaper(index, variant, color, mode):
    # Render at half resolution then supersample curves into a full-HD raster.
    w, h = 960, 540
    c = rgb(color)
    image = Image.new("RGB", (w, h))
    pixels = image.load()
    for y in range(h):
        for x in range(w):
            glow = max(0, 1 - math.hypot((x-w*.68)/w, (y-h*.3)/h))
            wave = .5 + .5 * math.sin(x / 150 + y / 125 + index)
            base = 12 if mode == "Dark" else 180
            pixels[x, y] = tuple(min(255, int(base + v * (.12 + glow*.35 + wave*.08)))
                                for v in c)
    d = ImageDraw.Draw(image, "RGB")
    if variant == 0:
        for layer in range(7):
            points = [(0, h), (w, h)]
            points += [(x, int(h*.5 + layer*25 + math.sin(x/160+layer*.65+index)*65))
                       for x in range(w, -1, -5)]
            fill = tuple(max(0, min(255, int(v*(.22+layer*.065)))) for v in c)
            d.polygon(points, fill=fill)
        d.ellipse((w*.66, h*.12, w*.79, h*.12+w*.13), fill=tuple(min(255, v+55) for v in c))
    else:
        for k in range(10):
            box = (w*.12+k*24, -h*.5+k*30, w*1.45-k*26, h*1.65-k*24)
            d.arc(box, 20+index*7, 300+index*3, fill=tuple(min(255, int(v*(.4+k*.07))) for v in c), width=5)
    return image.resize((1920, 1080), Image.Resampling.LANCZOS)


def cursor_image(role, color, pack):
    im = Image.new("RGBA", (32, 32))
    d = ImageDraw.Draw(im)
    fill = color
    edge = "#101018" if pack == 5 else "#f8fafc"
    hot = (2, 2)
    if role in ("Arrow", "Help", "AppStarting"):
        d.polygon([(2,2),(2,25),(8,19),(13,29),(17,27),(12,17),(22,17)],
                  fill=fill, outline=edge, width=1)
        if role == "Help":
            d.text((20,2), "?", fill=edge)
        if role == "AppStarting":
            d.ellipse((19,20,30,31), outline=fill, width=3)
    elif role == "Hand":
        d.rounded_rectangle((8,13,25,29), radius=5, fill=fill, outline=edge)
        d.rounded_rectangle((10,2,15,24), radius=2, fill=fill, outline=edge)
        hot = (12,2)
    elif role == "IBeam":
        d.line([(16,3),(16,29)], fill=fill, width=3)
        d.line([(10,3),(22,3)], fill=edge, width=2)
        d.line([(10,29),(22,29)], fill=edge, width=2)
        hot = (16,16)
    elif role in ("Wait", "No"):
        d.ellipse((3,3,29,29), fill=fill, outline=edge, width=2)
        if role == "Wait":
            d.line([(16,7),(16,16),(23,18)], fill=edge, width=2)
        else:
            d.line([(7,7),(25,25)], fill=edge, width=3)
        hot = (16,16)
    elif role == "NWPen":
        d.polygon([(3,28),(7,19),(24,2),(29,7),(12,24)], fill=fill, outline=edge)
        hot = (3,28)
    else:
        directions = {
            "SizeNS": [(16,3),(16,29)], "SizeWE": [(3,16),(29,16)],
            "SizeNWSE": [(4,4),(28,28)], "SizeNESW": [(4,28),(28,4)],
            "UpArrow": [(16,3),(16,28)],
        }
        lines = [directions[role]] if role in directions else [[(16,3),(16,29)],[(3,16),(29,16)]]
        for a,b in lines:
            d.line([a,b], fill=edge, width=5)
            d.line([a,b], fill=fill, width=3)
            if role != "Crosshair":
                for p,q in ((a,b),(b,a)):
                    angle = math.atan2(q[1]-p[1], q[0]-p[0])
                    pts = [p] + [(p[0]+8*math.cos(angle+t),p[1]+8*math.sin(angle+t))
                                 for t in (-.6,.6)]
                    d.polygon(pts, fill=fill)
        hot = (16,3) if role == "UpArrow" else (16,16)
    return im, hot


def write_cur(image, hot, relative):
    # Standard 32-bit DIB cursor with bottom-up BGRA XOR bitmap and AND mask.
    raw = b"".join(bytes((b,g,r,a)) for r,g,b,a in list(image.transpose(Image.Transpose.FLIP_TOP_BOTTOM).getdata()))
    mask = b"".join(bytes([sum((1 << (7-bit)) if image.getpixel((byte*8+bit,y))[3] == 0 else 0
                             for bit in range(8)) for byte in range(4)])
                    for y in range(31,-1,-1))
    dib = struct.pack("<IiiHHIIiiII",40,32,64,1,32,0,len(raw)+len(mask),0,0,0,0)+raw+mask
    path = OUT / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(struct.pack("<HHH",0,2,1)+struct.pack("<BBBBHHII",32,32,0,0,*hot,len(dib),22)+dib)


def folder_image(color, variant):
    im = Image.new("RGBA", (256,256))
    d = ImageDraw.Draw(im)
    c = rgb(color)
    d.rounded_rectangle((20,52,132,109),radius=13,fill=tuple(max(0,v-35) for v in c))
    d.rounded_rectangle((20,76,236,216),radius=18,fill=c)
    d.rounded_rectangle((20,94,236,216),radius=16,fill=tuple(min(255,v+24) for v in c))
    if variant:
        x,y=128,154
        if variant % 3 == 0:
            d.ellipse((x-23,y-23,x+23,y+23),outline="white",width=7)
        elif variant % 3 == 1:
            d.polygon([(x,y-27),(x+27,y+20),(x-27,y+20)],outline="white",width=6)
        else:
            d.rounded_rectangle((x-24,y-24,x+24,y+24),radius=5,outline="white",width=6)
    return im


def generate():
    OUT.mkdir(parents=True, exist_ok=True)
    for group, colors in PALETTES.items():
        for i,color in enumerate(colors):
            aid = f"color-{group.lower()}-{i+1}"
            swatch = Image.new("RGB",(96,64),color)
            preview = save(swatch, f"previews/{aid}.png")
            record(aid,"color",f"{group} {i+1}",preview,[group.lower()],color=color,group=group)
    for i,(name,color,mode,style) in enumerate(THEMES):
        ids=[]
        for variant in range(2):
            aid=f"wallpaper-{name}-{variant+1}"
            im=wallpaper(i,variant,color,mode)
            path=save(im,f"wallpapers/{aid}.jpg",quality=94)
            im.thumbnail((480,270))
            preview=save(im,f"previews/{aid}.jpg",quality=85)
            record(aid,"wallpaper",f"{name.title()} {'Horizon' if variant==0 else 'Orbit'}",
                   preview,[style,mode.lower()],path=path,width=1920,height=1080,mode=mode,color=color)
            ids.append(aid)
        pack=PACKS[i%6]
        accent=next(a["id"] for a in catalog["assets"] if a["kind"]=="color" and a["color"]==color)
        catalog["collections"].append(dict(id=name,name=name.title(),tier="free",version="1.0.0",
            tags=[style,mode.lower()],mode=mode,color=color,accent=accent,wallpaper=ids[0],
            cursor=f"cursor-{pack}",icon=f"icon-{pack}",preview=f"previews/{ids[0]}.jpg",**LICENSE))
    for i,(name,color) in enumerate(zip(PACKS,COLORS)):
        files={}
        sheet=Image.new("RGBA",(480,96),(24,24,32,255))
        for j,role in enumerate(ROLES):
            im,hot=cursor_image(role,color,i)
            path=f"cursors/{name}/{role}.cur"
            write_cur(im,hot,path)
            files[role]=dict(path=path,hotspot=list(hot),width=32,height=32)
            sheet.paste(im,((j%15)*32,32),im)
        preview=save(sheet,f"previews/cursor-{name}.png")
        record(f"cursor-{name}","cursor",f"{name.title()} Pointer",preview,["pointer",name],
               roles=files,color=color)
        icons=[]
        for v in range(8):
            # Theme variants also differ in hue brightness and badge geometry.
            c=tuple(min(255,max(0,x+(v-3)*9)) for x in rgb(color))
            im=folder_image("#"+"".join(f"{x:02x}" for x in c),v)
            path=save(im,f"icons/{name}/folder-{v+1}.ico",format="ICO",
                      sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
            preview_icon=save(im,f"previews/icon-{name}-{v+1}.png")
            icons.append(dict(id=f"folder-{v+1}",path=path,preview=preview_icon))
        record(f"icon-{name}","icon",f"{name.title()} Folders",icons[0]["preview"],
               ["folder",name],icons=icons,color=color)
    for asset in catalog["assets"]:
        paths = ([asset["path"]] if "path" in asset else [])
        paths += [r["path"] for r in asset.get("roles",{}).values()]
        paths += [r["path"] for r in asset.get("icons",[])]
        asset["sha256"]={p:hashlib.sha256((OUT/p).read_bytes()).hexdigest() for p in paths}
    (OUT/"catalog.json").write_text(json.dumps(catalog,indent=2)+"\n",encoding="utf-8")
    (OUT/"LICENSE.txt").write_text(
        "AuraDesk original procedural artwork\n\n"
        "All generated artwork in this directory is dedicated to the public domain under "
        "CC0 1.0 Universal: https://creativecommons.org/publicdomain/zero/1.0/\n"
        "To the extent legally possible, copyright and related rights are waived. "
        "Where a waiver is not possible, an unconditional, royalty-free license to use, "
        "modify and distribute for any purpose is granted. No warranty is provided.\n"
        "Source: scripts/generate-library.py. No external artwork or fonts used.\n",
        encoding="utf-8")
    print(f"Generated {len(catalog['collections'])} collections and {len(catalog['assets'])} assets in {OUT}")


if __name__ == "__main__":
    generate()