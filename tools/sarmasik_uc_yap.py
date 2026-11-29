"""
Dikenli sarmaşık duvarının (ThornWall) uç parçası: tekrar eden doku sütunun tepesinde cetvelle kesilmiş gibi
bitiyordu. Uç, dokunun son satırlarından alınır (sütunun tepesiyle dikişsiz birleşir) ve yukarı doğru düzensiz,
seyrekleşerek söner; birkaç sülük yukarı uzanır.

Girdi : Assets/Sprites/Environment/Katman/sarmasik_duvar_sol.png, sarmasik_duvar_sag.png
Çıktı : Assets/Sprites/Environment/Katman/sarmasik_duvar_sol_uc.png, sarmasik_duvar_sag_uc.png

Kullanım (proje kökünden):  python tools/sarmasik_uc_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
LAYER = ROOT / "Assets" / "Sprites" / "Environment" / "Katman"
CAP = 18  # uç parçasının boyu (sanat pikseli)
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16


def cap(name, seed):
    art = np.asarray(Image.open(LAYER / f"{name}.png").convert("RGBA"))
    h, w = art.shape[:2]
    piece = art[h - CAP:].copy()  # dokunun son satırları: altından sütunun ilk satırı devam eder
    rng = np.random.default_rng(seed)
    # Sütun başına düzensiz bitiş yüksekliği (yumuşak gürültü): bazı yerler kısa, bazıları uzun
    knots = rng.uniform(0.25, 1.0, size=w // 5 + 2)
    profile = np.interp(np.arange(w), np.linspace(0, w - 1, len(knots)), knots)
    ys, xs = np.mgrid[0:CAP, 0:w]
    height = (CAP - ys) / CAP  # 0 altta ... 1 tepede
    keep = height < profile[xs] * (0.75 + 0.5 * BAYER[ys % 4, xs % 4])
    piece[..., 3] = np.where(keep, piece[..., 3], 0)
    Image.fromarray(piece, "RGBA").save(LAYER / f"{name}_uc.png")
    print(f"{name}_uc.png: {w}x{CAP}")


def main():
    cap("sarmasik_duvar_sol", 3)
    cap("sarmasik_duvar_sag", 5)


if __name__ == "__main__":
    main()
