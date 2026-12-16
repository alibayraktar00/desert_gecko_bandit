"""Akbaba Mührü'nün (muhur_tam.png) kapının yuvasına oturan küçük hâlini üretir: muhur_yuva.png.

Mühürlü kapının (muhur_kapi.png) yuvası 28 px çaplı, ortası soldan 31, üstten 61. piksel. Tam mühür bu boya küçültülür
ve kendi paletine geri indirilir (yumuşak geçiş kalmasın). SealGate yarılar birleşince bunu yuvaya koyar; kapı açılırken
mühür üst parçayla birlikte kalkar, alt parçada yuvanın boş yarısı kalır.

Çalıştır (proje kökünden): python tools/muhur_yuva_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"
SIZE = 28


def main():
    src = Image.open(PROPS / "muhur_tam.png").convert("RGBA")
    a = np.asarray(src).astype(float)
    palette = np.unique(a[a[:, :, 3] > 128][:, :3], axis=0)
    small = np.asarray(src.resize((SIZE, SIZE), Image.LANCZOS)).astype(float)
    out = np.zeros_like(small)
    solid = small[:, :, 3] > 110
    colors = small[solid][:, :3]
    nearest = ((colors[:, None, :] - palette[None, :, :]) ** 2).sum(2).argmin(1)
    out[solid, :3] = palette[nearest]
    out[solid, 3] = 255
    Image.fromarray(out.astype("uint8")).save(PROPS / "muhur_yuva.png")
    print(f"  muhur_yuva.png {SIZE}x{SIZE}")


if __name__ == "__main__":
    main()
