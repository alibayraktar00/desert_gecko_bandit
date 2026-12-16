"""Yer kapağının (TrapDoor) açılınca görünen geçişi: alttaki mağaranın renginde, kenarları yumuşak geçişli ağız.

Düz koyu dikdörtgen yerine: içi alttaki koridorun mağara rengi (#1A0C09, CaveWallDark), kenarlarda toprağın kesiti
tırtıklı bir şeritle mağaraya noktalı (dither) geçişle kararır; üstte ağızdan içeri düşen ışık birkaç satırda söner;
altta koridorun tavanına taşan kısım yine noktalı geçişle saydamlaşır (tavanın pürüzlü kenarı ağızda kırılır).

Çıktı: Assets/Sprites/Environment/Props/kapak_delik.png (alt orta pivot, 32 px = 1 birim). İç genişlik HOLE px (2 birim);
LevelBuilder.TrapDoor deliğin genişliğine göre yatay ölçekler. Satırlar (üstten): ABOVE zeminin üstü (yüzeyin pürüzü),
SOIL toprak kalınlığı, BELOW koridorun tavanına taşan kısım. Çalıştır: python tools/kapak_delik_yap.py
"""
import random
from pathlib import Path

from PIL import Image

OUT = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props/kapak_delik.png"
HOLE, PAD = 64, 6
ABOVE, SOIL, BELOW = 3, 32, 14
CAVE = (0x1A, 0x0C, 0x09)
SHADE = (0x2C, 0x16, 0x0F)   # kenara yakın toprağın gölgesi
SOIL_EDGE = (0x43, 0x1F, 0x14)  # toprak kesiti
CRUMB = (0x5A, 0x33, 0x22)
LIGHT = (0x30, 0x1B, 0x13)   # ağızdan düşen loş ışık

BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


def dither(x, y, t):
    """t (0..1) oranında true: düzenli noktalı geçiş."""
    return BAYER[y % 4][x % 4] < t * 16


def main():
    rnd = random.Random(11)
    w, h = HOLE + 2 * PAD, ABOVE + SOIL + BELOW
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    left = right = 0
    for y in range(h):
        # Kenar her satırda biraz oynar (toprağın kırık kesiti)
        left = max(-3, min(3, left + rnd.choice((-1, 0, 0, 1))))
        right = max(-3, min(3, right + rnd.choice((-1, 0, 0, 1))))
        x0, x1 = PAD + left, PAD + HOLE - 1 + right
        depth = y - ABOVE  # zeminden aşağı (px)
        for x in range(x0, x1 + 1):
            edge = min(x - x0, x1 - x)  # kenara uzaklık
            # Yan geçiş: 0-1 px toprak kesiti, 2-6 px gölgeden mağaraya noktalı
            if edge <= 1 and y < ABOVE + SOIL:
                c = CRUMB if (edge == 0 and rnd.random() < 0.3) else SOIL_EDGE
            elif edge <= 6 and dither(x, y, 1 - (edge - 1) / 6):
                c = SHADE
            else:
                c = CAVE
            # Üst geçiş: ağızdan içeri düşen ışık ilk satırlarda söner
            if c == CAVE and depth < 12 and dither(x, y, 1 - max(0, depth) / 12):
                c = LIGHT
            # Alt: koridorun tavanına taşan kısım saydamlaşarak biter
            if y >= ABOVE + SOIL and not dither(x, y, 1 - (y - ABOVE - SOIL + 1) / (BELOW + 1)):
                continue
            px[x, y] = (*c, 255)
    # Ağzın üst kenarı: birkaç toprak kırıntısı
    for _ in range(10):
        x = rnd.choice((rnd.randrange(PAD - 2, PAD + 6), rnd.randrange(PAD + HOLE - 6, PAD + HOLE + 2)))
        y = rnd.randrange(0, ABOVE + 3)
        if 0 <= x < w:
            px[x, y] = (*CRUMB, 255)
    im.save(OUT)
    print(f"  {OUT.name} {w}x{h}")


if __name__ == "__main__":
    main()
