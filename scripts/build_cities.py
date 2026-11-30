"""Rút gọn GeoNames cities15000 thành public/library/geo/cities.json cho AuraDesk.

Dữ liệu: GeoNames (https://www.geonames.org/), giấy phép CC BY 4.0 — đã lọc và rút gọn trường.
Cách dùng: python -I build_cities.py <cities15000.txt> <countryInfo.txt> <output.json>
"""
import json
import sys
import unicodedata

WORLD_MIN_POP = 50_000
COUNTRY_OVERRIDES = {"VN": "Việt Nam"}


def strip_marks(s: str) -> str:
    s = unicodedata.normalize("NFD", s)
    s = "".join(ch for ch in s if unicodedata.category(ch) != "Mn")
    return s.replace("đ", "d").replace("Đ", "D").lower().strip()


# Chữ cái chỉ tiếng Việt mới có (loại á/à/é… vốn cũng có trong tiếng Pháp, Hungary, Tây Ban Nha).
VI_ONLY = set("ăâđêôơưạảẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹấầ")
FOREIGN_WORDS = ("kaupunki", "kota ", "ville", "város", "city", "stadt")


def compact(s: str) -> str:
    return "".join(ch for ch in strip_marks(s) if ch.isalnum())


def vietnamese_score(s: str) -> int:
    low = s.lower()
    if not is_latin(s) or any(w in low for w in FOREIGN_WORDS):
        return 0
    return sum(1 for ch in low if ch in VI_ONLY)


def is_latin(s: str) -> bool:
    for ch in s:
        if ch.isalpha() and not unicodedata.name(ch, "").startswith("LATIN"):
            return False
    return True


def main(cities_path, country_path, out_path):
    countries = {}
    with open(country_path, encoding="utf-8") as f:
        for line in f:
            if line.startswith("#") or not line.strip():
                continue
            cols = line.rstrip("\n").split("\t")
            countries[cols[0]] = COUNTRY_OVERRIDES.get(cols[0], cols[4])

    rows = []
    with open(cities_path, encoding="utf-8") as f:
        for line in f:
            c = line.rstrip("\n").split("\t")
            name, ascii_name, alt, lat, lon, cc, pop = c[1], c[2], c[3], c[4], c[5], c[8], int(c[14] or 0)
            if cc != "VN" and pop < WORLD_MIN_POP:
                continue
            extras = []
            if ascii_name and strip_marks(ascii_name) != strip_marks(name):
                extras.append(ascii_name)
            if cc == "VN":
                # Tên tiếng Việt có dấu cùng gốc với tên chính ("Hanoi" → "Hà Nội",
                # "Ho Chi Minh City" → "Thành phố Hồ Chí Minh"); bỏ qua tên lịch sử như "Kẻ Chợ".
                core = compact(name.lower().replace(" city", ""))
                candidates = [
                    a.strip() for a in alt.split(",")
                    if vietnamese_score(a.strip()) > 0 and core and core in compact(a)
                ]
                if candidates:
                    best = min(candidates, key=lambda a: (len(compact(a)) - len(core), -vietnamese_score(a)))
                    if best != name and best not in extras:
                        extras.insert(0, best)
            rows.append([name, cc, round(float(lat), 4), round(float(lon), 4), pop, extras])

    rows.sort(key=lambda r: -r[4])
    used = {r[1] for r in rows}
    out = {
        "source": "GeoNames cities15000 (https://www.geonames.org/), CC BY 4.0 — filtered and trimmed by AuraDesk",
        "fields": ["name", "country", "lat", "lon", "population", "alt_names"],
        "countries": {k: v for k, v in sorted(countries.items()) if k in used},
        "cities": rows,
    }
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(out, f, ensure_ascii=False, separators=(",", ":"))
    print(f"cities={len(rows)} vn={sum(1 for r in rows if r[1] == 'VN')} countries={len(out['countries'])}")


if __name__ == "__main__":
    main(*sys.argv[1:4])
