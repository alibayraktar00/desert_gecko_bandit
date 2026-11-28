"""
Gizli odanın sahte kayasındaki çatlaktan sızan ışık: yarık görselinin (mg_damar_yarik) siyah yarıklarının arasına
dağınık, soluk sıcak ışık pikselleri serpilir; yarıkların altına birkaç seyrek ışık zerreciği düşer. Görsel yarıkla
aynı boyda ve pivotta: oyunda yarığın tam üstüne biner (LevelPainter.SecretRock).

Girdi : Assets/Sprites/Environment/Katman/mg_damar_yarik.png
Çıktı : Assets/Sprites/Environment/Katman/mg_damar_yarik_isik.png

Kullanım (proje kökünden):  python tools/yarik_isik_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
LAYER = ROOT / "Assets" / "Sprites" / "Environment" / "Katman"
WARM = np.array([255, 196, 112])
WARM_LIGHT = np.array([255, 230, 170])


def main():
    crack = np.asarray(Image.open(LAYER / "mg_damar_yarik.png").convert("RGBA")).astype(np.int32)
    h, w = crack.shape[:2]
    lum = crack[..., :3].mean(axis=2)
    # Yalnızca iki büyük siyah yarık (kayanın koyu gövdesi değil)
    dark = (crack[..., 3] > 0) & (lum < 15)
    lab, n = ndimage.label(dark)
    sizes = ndimage.sum(dark, lab, range(1, n + 1))
    keep = 1 + np.argsort(sizes)[::-1][:2]
    slit = np.isin(lab, keep)
    rng = np.random.default_rng(11)
    out = np.zeros((h, w, 4), dtype=np.uint8)

    # Yarığın içi: ortası daha parlak, kenarlara doğru seyrek ve soluk (dağınık sızma)
    depth = ndimage.distance_transform_edt(slit)
    for y, x in zip(*np.nonzero(slit)):
        d = depth[y, x]
        if rng.random() > 0.22 + 0.2 * min(d, 3) / 3:  # seyrek: kenarda az, derinde biraz daha
            continue
        core = d >= 2
        out[y, x, :3] = WARM_LIGHT if core and rng.random() < 0.5 else WARM
        out[y, x, 3] = int(rng.integers(70, 130) + (50 if core else 0))

    # Altına düşen zerrecikler: yarığın alt ucundan aşağı, giderek seyrek ve soluk
    cols = np.nonzero(slit.any(axis=0))[0]
    for x in cols:
        ys = np.nonzero(slit[:, x])[0]
        bottom = ys.max()
        for k in range(1, 7):
            y = bottom + k
            if y >= h or rng.random() > 0.45 - k * 0.05:
                continue
            out[y, x, :3] = WARM
            out[y, x, 3] = int(max(25, 80 - k * 10))

    Image.fromarray(out, "RGBA").save(LAYER / "mg_damar_yarik_isik.png")
    print(f"mg_damar_yarik_isik.png: {w}x{h}, {int((out[..., 3] > 0).sum())} ışık pikseli")


if __name__ == "__main__":
    main()
