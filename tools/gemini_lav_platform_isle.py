"""
Kaplıca'nın Lav Gölü için Gemini'de üretilen bazalt platformları oyuna hazır sprite'lara çevirir.

Girdi : Assets/Sprites/_Gelen/lav_platformlar_ham.png  (düz gri zemin, tek sıra, soldan sağa: uzun, orta, kısa bazalt
        kaya; küçük ve büyük çatlak kor taşı)
Çıktı : Assets/Sprites/Environment/Props/lav_bazalt_uzun.png, lav_bazalt_orta.png, lav_bazalt_kisa.png,
        lav_kirik_1.png, lav_kirik_2.png

Genişlikler sanat pikseli (32 = 1 birim). Her görselin yürünen yüzeyi (tepeden kaç piksel aşağıda) yazdırılır;
LevelBuilder'daki Surfaces tablosuna girer.

Kullanım (proje kökünden):  python tools/gemini_lav_platform_isle.py
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import background, downscale, palette_of, snap  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen" / "lav_platformlar_ham.png"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Props"

PARTS = [("lav_bazalt_uzun", 112), ("lav_bazalt_orta", 80), ("lav_bazalt_kisa", 64),
         ("lav_kirik_1", 44), ("lav_kirik_2", 52)]


def objects(fg):
    """Ön plandaki figürler soldan sağa. Sarkan damlalar ve kopan kırıntılar figürüne katılsın diye genişletilir."""
    lab, _ = ndimage.label(ndimage.binary_dilation(fg, iterations=14))
    boxes = []
    for sl in ndimage.find_objects(lab):
        ys, xs = sl
        if (ys.stop - ys.start) * (xs.stop - xs.start) < 2000:
            continue
        sub = fg[sl]
        yy, xx = np.nonzero(sub)
        boxes.append((xs.start + xx.min(), ys.start + yy.min(), xs.start + xx.max() + 1, ys.start + yy.max() + 1))
    return sorted(boxes)


def surface_depth(sprite):
    """Yürünen yüzey: genişliğin yarısından fazlasının dolu olduğu ilk satır."""
    filled = (sprite[..., 3] > 0).mean(axis=1)
    return int(np.argmax(filled > 0.5))


def main():
    img = np.asarray(Image.open(SRC).convert("RGB")).astype(np.int32)
    fg = ~background(img)
    boxes = objects(fg)
    if len(boxes) != len(PARTS):
        sys.exit(f"{len(PARTS)} figür bekleniyordu, {len(boxes)} bulundu: {boxes}")

    sprites = []
    for (name, width), (x0, y0, x1, y1) in zip(PARTS, boxes):
        scale = (x1 - x0) / width
        height = max(4, int(round((y1 - y0) / scale)))
        sprites.append(downscale(img[y0:y1, x0:x1], fg[y0:y1, x0:x1], width, height))

    pal = palette_of(sprites, 16)  # ortak palet: beşi aynı kayadan görünsün
    for (name, width), sprite in zip(PARTS, sprites):
        out = snap(sprite, pal)
        Image.fromarray(out.astype(np.uint8), "RGBA").save(OUT / f"{name}.png")
        print(f"{name}: {out.shape[1]}x{out.shape[0]}, yüzey {surface_depth(out)} px")


if __name__ == "__main__":
    main()
