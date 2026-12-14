"""
Kestirme tünelin meydana açılan ağzının taş kapak kanadı (Props/tunel_kanat.png): misir_zemin taşından kesilmiş
1 birimlik levha, koyu çerçeve ve bronz halka. İki kanat aynalanarak ağzı kapatır; Gila tünelden gelince açılır.

Kullanım (proje kökünden):  python tools/tunel_kanat_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
PROPS = ROOT / "Assets" / "Sprites" / "Environment" / "Props"
W, H = 32, 12

src = np.asarray(Image.open(PROPS / "misir_zemin.png").convert("RGBA"))
ys, xs = np.nonzero(src[..., 3])
y0 = ys.min() + 4
leaf = src[y0:y0 + H, 20:20 + W].copy()
leaf[..., 3] = 255
outline = np.array([0x3A, 0x26, 0x18, 255], np.uint8)
leaf[0, :] = outline
leaf[-1, :] = outline
leaf[:, 0] = outline
leaf[:, -1] = outline
# menteşe tarafı (sol) koyu şerit, karşı uçta bronz halka
leaf[1:-1, 1:3] = (leaf[1:-1, 1:3] * 0.6).astype(np.uint8)
leaf[..., 3] = 255
bronze, dark = np.array([0xB0, 0x7A, 0x34, 255], np.uint8), np.array([0x5A, 0x3A, 0x1C, 255], np.uint8)
cx, cy = W - 7, H // 2
for y in range(H):
    for x in range(W):
        d = ((x - cx) ** 2 + (y - cy) ** 2) ** 0.5
        if 2.2 <= d < 3.3:
            leaf[y, x] = bronze
        elif 3.3 <= d < 4.0:
            leaf[y, x] = dark
Image.fromarray(leaf, "RGBA").save(PROPS / "tunel_kanat.png")
print("tunel_kanat.png", W, H)
