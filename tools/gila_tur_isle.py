"""
Gila'nın dönen sütuna sarılıp önden dolaşırken sırtını dönme kareleri (Gemini: _Gelen/gila_tur_ham.png, yan yana
3 figür: 30°, 60° ve tam sırt). Yan duruş (0°) için oyundaki duvar karesi kullanılır; öbür yarı aynalanır.

Çıktı: Player/Gila/Resources/gila_tur_1..3.png ve kuyruksuz halleri gila_tur_1..3_k0.png (64x64, Gila pivotu).
Kullanım: python tools/gila_tur_isle.py
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import downscale, snap  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
GILA = ROOT / "Assets/Sprites/Player/Gila"
OLCEK = 415 / 34   # Gemini'nin yan duruşu 415 px, oyundaki duvar karesi 34 px
UST = 14           # şapkanın tepesi (duvar karesiyle aynı satır)
# gövdenin orta çizgisi (ham x), 64'lük karedeki yeri, kuyruğu silen kutular (ham: x0, y0, x1, y1)
KARELER = [
    (200, 31, [(0, 290, 140, 560), (140, 385, 158, 560)]),
    (573, 32, [(400, 395, 800, 560)]),
    (965, 32, [(800, 395, 1200, 560)]),
]


def main():
    img = np.asarray(Image.open(ROOT / "Assets/Sprites/_Gelen/gila_tur_ham.png").convert("RGB")).astype(np.int32)
    fg = np.abs(img - 128).max(axis=-1) > 26
    idle = [np.asarray(Image.open(p).convert("RGBA")) for p in sorted((GILA / "wall").glob("*.png"))]
    pal = np.unique(np.concatenate([a[a[..., 3] > 0][:, :3] for a in idle]), axis=0).astype(np.int32)
    ust = np.flatnonzero(fg.any(axis=1))[0]
    (GILA / "Resources").mkdir(exist_ok=True)
    for n, (orta, yer, kuyruk) in enumerate(KARELER):
        tam = None
        for ek in ("", "_k0"):
            m = fg.copy()
            if ek:
                for x0, y0, x1, y1 in kuyruk:
                    m[y0:y1, x0:x1] = False
            w, h = 44, 42
            x0 = int(round(orta - w / 2 * OLCEK))
            pad = 300
            mm = np.zeros((m.shape[0] + pad, m.shape[1] + 2 * pad), bool)
            ii = np.full((*mm.shape, 3), 128, np.int32)
            s0, s1 = n * 400, n * 400 + 400  # yalnız bu figür
            mm[:m.shape[0], pad + s0:pad + s1] = m[:, s0:s1]
            ii[:m.shape[0], pad + s0:pad + s1] = img[:, s0:s1]
            a, b = slice(ust, ust + int(round(h * OLCEK))), slice(pad + x0, pad + x0 + int(round(w * OLCEK)))
            sp = snap(downscale(ii[a, b], mm[a, b], w, h), pal).astype(np.uint8)
            if tam is None:
                tam = sp[..., 3] > 0
            else:  # kuyruğun kesildiği yere koyu kenar çizgisi
                kesik = np.pad(tam & (sp[..., 3] == 0), 1)
                komsu = kesik[:-2, 1:-1] | kesik[2:, 1:-1] | kesik[1:-1, :-2] | kesik[1:-1, 2:]
                sp[komsu & (sp[..., 3] > 0), :3] = pal[pal.sum(axis=1).argmin()]
            out = np.zeros((64, 64, 4), np.uint8)
            out[UST:UST + h, yer - w // 2:yer - w // 2 + w] = sp
            Image.fromarray(out).save(GILA / "Resources" / f"gila_tur_{n + 1}{ek}.png")
    print("tamam")


if __name__ == "__main__":
    main()
