"""Kuru Vaha göletleri: yuvarlak, kenarları pürüzlü çukur görselleri (Level 1, LevelBuilder.Vaha.cs).

Oyulmuş kaya 0.5 birimlik ızgarada kurulduğu için göletin kenarı basamak basamak görünüyordu. Bu araç oyunun kendi
toprak dokularından (Katman/mg_ust, mg_toprak, mg_derin) eliptik bir çukur çizer:
  <ad>_kiyi.png : toprak + üst kenar, çukurun içi saydam; kenarı koyu çizgi, su altı kısmı çamurlu
  <ad>_su.png   : yalnız çukurun içindeki su (üstte dalgalı şerit vaha_su_yuzey*, altı düz su rengi)
Eğri LevelBuilder.Vaha.cs'deki PondCut ile aynı formül (düz tabanlı, tümsekli):
  yc(x) = surface - depth * sqrt(1 - t^4) * (1 + 0.07 sin(2.3 x) + 0.04 sin(5.7 x + 1.3)),  t = (x - cx) / hw
Üstüne yalnız görselde piksel piksel pürüz (taş ve çakıl girintileri) eklenir; çarpışma bunu görmez.
Pivot alt orta (Props). Çalıştır: python tools/vaha_golet_yap.py
"""
import math
import random
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
LAYER = ROOT / "Assets/Sprites/Environment/Katman"
PROPS = ROOT / "Assets/Sprites/Environment/Props"
PPU = 32
RIM_RISE = 3  # mg_ust yüzeyin bu kadar üstüne taşar (LevelBuilder RimRise)

PONDS = [
    # ad, x0, x1 (görsel), alt y, toprak üstü G, merkez, yarı genişlik, su yüzeyi, derinlik, karanlık, boş tutulacak dikdörtgenler
    dict(name="vaha_golet", x0=24.5, x1=37.5, bottom=5.0, ground=7.5, cx=31.0, hw=5.6, surface=7.25, depth=1.55, dark=False,
         keep_out=[(13.0, 28.0, 2.0, 4.5), (28.0, 32.0, -0.5, 5.2)]),
    dict(name="vaha_havuz", x0=26.5, x1=33.5, bottom=-7.0, ground=-4.0, cx=30.0, hw=2.3, surface=-4.1, depth=0.85, dark=True,
         keep_out=[]),
]

OUTLINE = (58, 36, 24, 255)
MUD = (74, 62, 42)


def curve(p, wx):
    t = (wx - p["cx"]) / p["hw"]
    if abs(t) >= 1:
        return None
    bumps = 1 + 0.07 * math.sin(2.3 * wx) + 0.04 * math.sin(5.7 * wx + 1.3)
    return p["surface"] - p["depth"] * math.sqrt(1 - t ** 4) * bumps


def make(p):
    soil = Image.open(LAYER / "mg_toprak.png").convert("RGBA")
    deep = Image.open(LAYER / "mg_derin.png").convert("RGBA")
    rim = Image.open(LAYER / "mg_ust.png").convert("RGBA")
    strip = Image.open(PROPS / ("vaha_su_yuzey_karanlik.png" if p["dark"] else "vaha_su_yuzey.png")).convert("RGBA")
    body = (58, 52, 38) if p["dark"] else (83, 96, 80)

    w = round((p["x1"] - p["x0"]) * PPU)
    top_y = p["ground"] + RIM_RISE / PPU
    h = round((top_y - p["bottom"]) * PPU)
    bank = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    water = Image.new("RGBA", (w, h), (0, 0, 0, 0))

    def world(col, row):
        return p["x0"] + (col + 0.5) / PPU, top_y - (row + 0.5) / PPU

    # Pürüz: sütun sütun 0..1 px'lik hafif rastgele yürüyüş (çalkantılı görünmesin)
    rng = random.Random(hash(p["name"]) & 0xFFFF)
    jitter, j = [], 1
    for _ in range(w):
        j = max(0, min(1, j + rng.choice((-1, 0, 0, 0, 1))))
        jitter.append(j)

    def cavity(col, row):
        wx, wy = world(col, row)
        yc = curve(p, wx)
        return yc is not None and wy > yc + jitter[col] / PPU

    for row in range(h):
        for col in range(w):
            wx, wy = world(col, row)
            if any(a <= wx < b and c <= wy < d for a, b, c, d in p["keep_out"]):
                continue
            if cavity(col, row):
                if wy <= p["surface"]:
                    srow = round((p["surface"] - wy) * PPU)
                    px = strip.getpixel((int(wx * PPU) % strip.width, srow)) if srow < strip.height else body + (255,)
                    if px[3] == 0:
                        px = body + (255,)
                    water.putpixel((col, row), px)
                continue
            d = round((p["ground"] - wy) * PPU)
            if d < 0:
                r = d + RIM_RISE + (rim.height - RIM_RISE - 1) - (rim.height - RIM_RISE - 1)
                r = RIM_RISE + d  # 0..RIM_RISE-1: kenar görselinin üst satırları
                if 0 <= r < rim.height:
                    bank.putpixel((col, row), rim.getpixel((int(wx * PPU) % rim.width, r)))
                continue
            if d < rim.height - RIM_RISE:
                px = rim.getpixel((int(wx * PPU) % rim.width, d + RIM_RISE))
                if px[3] == 0:
                    px = soil.getpixel((int(wx * PPU) % soil.width, d))
            elif d < soil.height:
                px = soil.getpixel((int(wx * PPU) % soil.width, d))
            else:
                px = deep.getpixel((int(wx * PPU) % deep.width, (d - soil.height) % deep.height))
            bank.putpixel((col, row), px)

    # Kenar: çukura komşu toprak koyu çizgi, bir sonraki halka gölge; su altındaki kenar çamurlu
    def near(col, row, radius):
        for dc in range(-radius, radius + 1):
            for dr in range(-radius, radius + 1):
                c, r = col + dc, row + dr
                if 0 <= c < w and 0 <= r < h and abs(dc) + abs(dr) <= radius and cavity(c, r):
                    return True
        return False

    out = bank.copy()
    for row in range(h):
        for col in range(w):
            px = bank.getpixel((col, row))
            if px[3] == 0 or cavity(col, row):
                continue
            wx, wy = world(col, row)
            if near(col, row, 1):
                out.putpixel((col, row), OUTLINE)
            elif near(col, row, 2):
                out.putpixel((col, row), tuple(int(c * 0.72) for c in px[:3]) + (255,))
            elif wy < p["surface"] + 0.1 and near(col, row, 5):
                out.putpixel((col, row), tuple(int(a * 0.6 + b * 0.4) for a, b in zip(px[:3], MUD)) + (255,))
    out.save(PROPS / f"{p['name']}_kiyi.png")
    water.save(PROPS / f"{p['name']}_su.png")
    print(f"  {p['name']}_kiyi.png / _su.png  ({w}x{h})")


if __name__ == "__main__":
    for pond in PONDS:
        make(pond)
