"""
Mağara arka duvarının yüksek, düz kalan kısmı için tekrar eden dolgu dokusunu Gemini çıktısından üretir.

Girdi : Assets/Sprites/_Gelen/magara_dolgu_ham.png  (mg_arka referansıyla çizilmiş, iki yönde tekrar eden doku)
Çıktı : Assets/Sprites/Environment/Katman/mg_dolgu.png  (LevelPainter.CaveFill, Tiled çizim)

Ne yapar: görseli sanat pikseline indirir (--pixel: Gemini'de bir sanat pikselinin boyu), paleti mevcut mağara
bandının (mg_arka) renklerine oturtur; kenarları üst üste bindirerek tekrar ederken dikiş görünmesin diye yumuşatır.

Kullanım (proje kökünden):
  python tools/gemini_magara_dolgu_isle.py [--pixel 4] [--preview onizleme.png]
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen" / "magara_dolgu_ham.png"
BAND = ROOT / "Assets" / "Sprites" / "Environment" / "Katman" / "mg_arka.png"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Katman" / "mg_dolgu.png"
SEAM = 6  # kenarda harmanlanan sanat pikseli


def band_palette(colors=10):
    """Mevcut bandın renkleri: dolgu bandla aynı paletle boyansın."""
    band = Image.open(BAND).convert("RGB")
    band = band.crop((0, band.height // 4, band.width, band.height * 9 // 10))
    pal = band.quantize(colors=colors, method=Image.Quantize.MEDIANCUT).getpalette()[:colors * 3]
    return np.array(pal, dtype=np.int32).reshape(-1, 3)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--pixel", type=float, default=4.0)
    ap.add_argument("--preview")
    args = ap.parse_args()

    img = Image.open(SRC).convert("RGB")
    w, h = int(round(img.width / args.pixel)), int(round(img.height / args.pixel))
    small = np.asarray(img.resize((w, h), Image.BOX)).astype(np.int32)

    pal = band_palette()
    idx = ((small[..., None, :] - pal[None, None]) ** 2).sum(axis=3).argmin(axis=2)
    tex = pal[idx].astype(np.uint8)

    # Dikiş: karşı kenarın pikselleri kenara doğru artan olasılıkla kopyalanır (dither gibi geçiş).
    rng = np.random.default_rng(7)
    for i in range(SEAM):
        p = (SEAM - i) / (SEAM + 1) / 2
        m = rng.random(w) < p
        tex[i, m] = tex[h - 1 - i, m]
        m = rng.random(h) < p
        tex[m, i] = tex[m, w - 1 - i]

    rgba = np.dstack([tex, np.full((h, w), 255, np.uint8)])
    Image.fromarray(rgba, "RGBA").save(OUT)
    print(f"{OUT.relative_to(ROOT)}: {w}x{h}")
    if args.preview:
        tiled = np.tile(tex, (2, 2, 1))
        Image.fromarray(tiled).resize((tiled.shape[1] * 3, tiled.shape[0] * 3), Image.NEAREST).save(args.preview)


if __name__ == "__main__":
    main()
