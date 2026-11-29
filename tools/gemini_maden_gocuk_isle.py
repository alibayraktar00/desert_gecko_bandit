"""
Maden Şaftı'nın göçük galerisi için Gemini çıktılarını oyuna hazır sprite'lara çevirir.

Girdi : Assets/Sprites/_Gelen/maden_kiris_cokus_ham.png  (ahşap destek kirişinin çöküşü, 5 kare: sağlam ... yığın)
        Assets/Sprites/_Gelen/maden_duvar_kirilma_ham.png (kırmızı X'li çatlak duvarın patlaması, 5 kare: sağlam ... moloz)
Çıktı : Assets/Sprites/Environment/Props/mgr_destek_0..4.png, mgr_catlak_duvar_0..4.png

Karelerin hepsi aynı ölçekle küçültülür ve aynı tuvale (alt kenar, taban ortası hizalı) konur: animasyonda kayma olmaz.
Sanat pikseli: 32 = 1 birim. Kiriş galerinin tabanından tavanına (4 birim), duvar alt tünelin yüksekliği (5.7 birim).

Kullanım (proje kökünden):  python tools/gemini_maden_gocuk_isle.py
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import background, downscale, palette_of, snap  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Props"

# kaynak, çıktı adı, kare sayısı, ölçü karesinin hedef yüksekliği (px), ölçü karesi (0: ilk, -1: son, "max": en uzun),
# hizalama ("base": taban ortası, "center": karenin sütun ortası; düşen malzeme gibi tabanı belirsiz şeritler için)
STRIPS = [
    dict(src="maden_kiris_cokus_ham.png", out="mgr_destek", count=5, height=128, ref=0, anchor="base"),
    # Tüneli kapatan moloz: son kare galeri katının tabanından tavanına (4 birim)
    dict(src="maden_muhur_ham.png", out="mgr_muhur", count=6, height=128, ref=-1, anchor="center"),
]


def frame_columns(fg, count):
    """Şeridi count kareye böler: sütun doluluğu en düşük yerlerden (kareler arası boşluk). Kareler toz bulutuyla
    birbirine değebildiği için tam boş sütun aranmaz, beklenen sınırların çevresindeki en seyrek sütun alınır."""
    cols = fg.sum(axis=0).astype(float)
    xs = np.nonzero(cols)[0]
    left, right = xs.min(), xs.max() + 1
    step = (right - left) / count
    cuts = [left]
    for k in range(1, count):
        guess = int(left + k * step)
        lo, hi = guess - int(step * 0.25), guess + int(step * 0.25)
        cuts.append(lo + int(np.argmin(cols[lo:hi])))
    cuts.append(right)
    return list(zip(cuts[:-1], cuts[1:]))


def strip_frames(name, count, anchor_mode):
    img = np.asarray(Image.open(SRC / name).convert("RGB")).astype(np.int32)
    fg = ~background(img)
    frames = []
    fg = fg.copy()
    for x0, x1 in frame_columns(fg, count):
        m = fg[:, x0:x1]
        # Kesim çizgisine değen, karenin ana gövdesi olmayan parçalar komşu karedendir (toz, moloz taşması): at.
        lab, n = ndimage.label(m, structure=np.ones((3, 3)))
        if n > 1:
            sizes = ndimage.sum(m, lab, index=np.arange(1, n + 1))
            main = 1 + int(np.argmax(sizes))
            edge = set(np.unique(np.concatenate([lab[:, 0], lab[:, -1]]))) - {0, main}
            for k in edge:
                m[lab == k] = False
        # İnce yatay çizgi (Gemini bazen boş kareye taban çizgisi koyar): at
        lab, n = ndimage.label(m, structure=np.ones((3, 3)))
        for k, sl in enumerate(ndimage.find_objects(lab), start=1):
            if sl is not None and sl[0].stop - sl[0].start <= 6 and sl[1].stop - sl[1].start >= 30:
                m[sl][lab[sl] == k] = False
        ys, xs = np.nonzero(m)
        bottom = ys.max() + 1
        # Taban ortası: en alttaki 6 % satırın dolu sütunlarının ortası (direklerin/molozun oturduğu yer)
        base = xs[ys >= bottom - max(4, int(0.06 * (bottom - ys.min())))]
        frames.append(dict(x0=x0 + xs.min(), x1=x0 + xs.max() + 1, top=ys.min(), bottom=bottom,
                           anchor=x0 + (base.min() + base.max()) / 2 if anchor_mode == "base" else (x0 + x1) / 2))
    return img, fg, frames


def main():
    for strip in STRIPS:
        src, out = strip["src"], strip["out"]
        if not (SRC / src).exists():
            print(f"{src} yok, atlandı")
            continue
        img, fg, frames = strip_frames(src, strip["count"], strip["anchor"])
        heights = [f["bottom"] - f["top"] for f in frames]
        ref = max(heights) if strip["ref"] == "max" else heights[strip["ref"]]
        scale = ref / strip["height"]  # kaynak px / sanat px
        bottom = max(f["bottom"] for f in frames)
        top = min(f["top"] for f in frames)
        half = max(max(f["anchor"] - f["x0"], f["x1"] - f["anchor"]) for f in frames)
        out_w = int(np.ceil(2 * half / scale)) // 2 * 2 + 2
        out_h = int(np.ceil((bottom - top) / scale))
        sprites = []
        for f in frames:
            cx0 = int(round(f["anchor"] - out_w * scale / 2))
            cy0 = int(round(bottom - out_h * scale))
            crop = np.zeros((int(out_h * scale), int(out_w * scale), 3), dtype=np.int32)
            mask = np.zeros(crop.shape[:2], dtype=bool)
            # Komşu karenin taşan parçası girmesin: yalnız bu karenin sütunları
            sx0, sx1 = max(cx0, f["x0"]), min(cx0 + crop.shape[1], f["x1"])
            sy0 = max(cy0, 0)
            crop[sy0 - cy0:, sx0 - cx0:sx1 - cx0] = img[sy0:cy0 + crop.shape[0], sx0:sx1]
            mask[sy0 - cy0:, sx0 - cx0:sx1 - cx0] = fg[sy0:cy0 + crop.shape[0], sx0:sx1]
            sprites.append(downscale(crop, mask, out_w, out_h))
        pal = palette_of(sprites, 20)
        for i, s in enumerate(sprites):
            Image.fromarray(snap(s, pal).astype(np.uint8), "RGBA").save(OUT / f"{out}_{i}.png")
        print(f"{out}: {len(sprites)} kare, {out_w}x{out_h} px")


if __name__ == "__main__":
    main()
