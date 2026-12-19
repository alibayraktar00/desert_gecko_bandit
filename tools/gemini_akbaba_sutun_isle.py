"""
Akbaba Gölgesi'nin dönen ve uçan sütunları için Gemini'de üretilen görselleri oyuna hazır sprite'lara çevirir.

Girdi : Assets/Sprites/_Gelen/akb_sutunlar_ham.png     (düz gri zemin, tek sıra: dönen sütun, uzun uçan sütun,
                                                         kısa uçan sütun, aşağıdan yükselen kemikli sütun)
        Assets/Sprites/_Gelen/akb_donen_sutunlar_ham.png (aynı tasarımda dönen sütun: kısa, orta, uzun)
Çıktı : Assets/Sprites/Environment/Props/akb_*.png

Genişlikler sanat pikseli (32 = 1 birim). Her görselin yürünen yüzeyi (tepeden kaç piksel aşağıda) yazdırılır;
LevelBuilder'daki Surfaces tablosuna girer.

Kullanım (proje kökünden):  python tools/gemini_akbaba_sutun_isle.py
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import background, downscale, palette_of, snap  # noqa: E402
from gemini_lav_platform_isle import objects, surface_depth  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
GELEN = ROOT / "Assets" / "Sprites" / "_Gelen"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Props"

SHEETS = [
    ("akb_sutunlar_ham.png", [("akb_donen_sutun", 40), ("akb_ucan_sutun_uzun", 46), ("akb_ucan_sutun_kisa", 44),
                              ("akb_kemik_sutun", 46)]),
    ("akb_donen_sutunlar_ham.png", [("akb_donen_sutun_kisa", 40), ("akb_donen_sutun_orta", 40),
                                    ("akb_donen_sutun_uzun", 40)]),
]


def process(src, parts):
    img = np.asarray(Image.open(src).convert("RGB")).astype(np.int32)
    fg = ~background(img)
    boxes = objects(fg)
    if len(boxes) != len(parts):
        print(f"{src.name}: {len(parts)} figür bekleniyordu, {len(boxes)} bulundu: {boxes}")
        return
    sprites = []
    for (name, width), (x0, y0, x1, y1) in zip(parts, boxes):
        scale = (x1 - x0) / width
        height = max(4, int(round((y1 - y0) / scale)))
        sprites.append(downscale(img[y0:y1, x0:x1], fg[y0:y1, x0:x1], width, height))
    pal = palette_of(sprites, 20)  # ortak palet: hepsi aynı taştan görünsün
    for (name, _), sprite in zip(parts, sprites):
        if name.startswith("akb_donen_sutun"):
            continue  # artık tools/donen_sutun_tur_yap.py çiziyor
        out = snap(sprite, pal)
        Image.fromarray(out.astype(np.uint8), "RGBA").save(OUT / f"{name}.png")
        print(f"{name}: {out.shape[1]}x{out.shape[0]}, yüzey {surface_depth(out)} px")


def main():
    for file, parts in SHEETS:
        src = GELEN / file
        if src.exists():
            process(src, parts)
        else:
            print(f"{file} yok, atlandı")


if __name__ == "__main__":
    main()
