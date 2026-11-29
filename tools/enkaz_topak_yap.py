"""
Göçükte tavandan yağan toprak topakları: mağaranın kendi derin toprak dokusundan (mg_derin) kesilmiş, düzensiz yuvarlak
kenarlı, koyu çerçeveli küçük parçalar. CaveIn bunları fizikle düşürür (dönerek, sekerek).

Çıktı : Assets/Sprites/Environment/Props/enkaz_toprak_0..7.png (ortadan pivotlu: SpriteImportRules, enkaz_ öneki)
Kullanım (proje kökünden):  python tools/enkaz_topak_yap.py
"""
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "Environment" / "Katman" / "mg_derin.png"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Props"
SIZES = [9, 11, 13, 15, 17, 20, 23, 27]


def blob(size, rnd):
    w = size
    h = max(6, int(size * rnd.uniform(0.7, 0.95)))
    yy, xx = np.mgrid[0:h, 0:w]
    cx, cy = (w - 1) / 2, (h - 1) / 2
    ang = np.arctan2(yy - cy, xx - cx)
    k = [rnd.uniform(0, 6.28) for _ in range(3)]
    wobble = 1 + 0.12 * np.sin(3 * ang + k[0]) + 0.08 * np.sin(5 * ang + k[1]) + 0.06 * np.sin(2 * ang + k[2])
    r = np.hypot((xx - cx) / (w / 2), (yy - cy) / (h / 2))
    return r <= wobble * 0.98


def main():
    tex = np.asarray(Image.open(SRC).convert("RGBA")).astype(np.int32)
    rnd = random.Random(7)
    for i, size in enumerate(SIZES):
        mask = blob(size, rnd)
        h, w = mask.shape
        y0 = rnd.randint(0, tex.shape[0] - h)
        x0 = rnd.randint(0, tex.shape[1] - w)
        out = np.zeros((h, w, 4), dtype=np.int32)
        out[mask] = tex[y0:y0 + h, x0:x0 + w][mask]
        out[..., 3] = np.where(mask, 255, 0)
        # Kenar: 1 piksel koyu çerçeve; üst kenarda bir sıra açık (ışık üstten)
        edge = mask & ~(np.roll(mask, 1, 0) & np.roll(mask, -1, 0) & np.roll(mask, 1, 1) & np.roll(mask, -1, 1))
        edge[0, :] |= mask[0, :]
        edge[-1, :] |= mask[-1, :]
        edge[:, 0] |= mask[:, 0]
        edge[:, -1] |= mask[:, -1]
        out[edge, :3] = (out[edge, :3] * 0.35).astype(np.int32)
        top = mask & ~edge & ~np.roll(mask & ~edge, 1, 0)
        out[top, :3] = np.minimum(255, out[top, :3] * 1.3).astype(np.int32)
        Image.fromarray(out.astype(np.uint8), "RGBA").save(OUT / f"enkaz_toprak_{i}.png")
    print(f"{len(SIZES)} topak")


if __name__ == "__main__":
    main()
