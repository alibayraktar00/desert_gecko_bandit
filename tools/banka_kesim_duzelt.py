"""Harabe banka görsellerinde kesilmeden kalan gri arka planı temizler (Gemini'nin düz gri zemini).

Asılı lambanın şapkasının içi ve yanları, avizenin kolları arası: nötr gri (r≈g≈b, orta ton) pikseller şeffaf
yapılır. Camın açık parlak pikselleri ve koyu demir çizgiler kalır (ton aralığının dışında).

Çalıştır: python tools/banka_kesim_duzelt.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"

# ad: (renk sapması toleransı, en koyu, en açık) — bu aralıktaki nötr gri arka plan sayılır
TARGETS = {
    "lamba_asili": (6, 0x60, 0x78),
    "avize": (14, 0x50, 0x80),
    "avize_2": (14, 0x50, 0x80),
}

for name, (tol, lo, hi) in TARGETS.items():
    path = PROPS / f"banka_{name}.png"
    a = np.array(Image.open(path).convert("RGBA"))
    rgb = a[..., :3].astype(int)
    spread = rgb.max(2) - rgb.min(2)
    mean = rgb.mean(2)
    gray = (a[..., 3] > 0) & (spread <= tol) & (mean >= lo) & (mean <= hi)
    a[gray] = 0
    # Arkada tek başına kalan yarım pikseller (gri kırıntılar): dört komşusu da boşsa sil
    alpha = a[..., 3] > 0
    pad = np.pad(alpha, 1)
    lonely = alpha & ~(pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:])
    a[lonely] = 0
    Image.fromarray(a).save(path)
    print(name, "gri:", int(gray.sum()), "kirinti:", int(lonely.sum()))
