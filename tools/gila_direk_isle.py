"""
Gila'nın yuvarlak dönen sütuna sarılarak tırmanma kareleri (Gemini: _Gelen/gila_direk_ham.png, yan yana 4 ekran
parçası; yeşil direk sarılmayı göstermek için çizdirildi, burada silinir). Yalnız SpinningColumn kullanır.

Çıktı: Player/Gila/Resources/gila_direk_0..3.png ve kuyruksuz halleri (_k0), 64x64, Gila pivotu.
Kullanım: python tools/gila_direk_isle.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
GILA = ROOT / "Assets/Sprites/Player/Gila"
HUCRE = 1700 / 128                 # ham görselde bir oyun pikseli (ekran pikseli)
PARCA = 510
KAYMA = [0, 400, 800, 1190]        # parçaların tam görseldeki sol kenarı
PENCERE = [(98, 432), (98, 416), (84, 402), (78, 410)]  # yalnız bu figür
SAPKA = 18                         # şapkanın tepesi (hücre satırı); oyunda 14. satıra oturur
DIREK = 43                         # direğin sol kenarının 64'lük karedeki sütunu
# kuyruğu silen kutular (parça pikseli: x0, y0, x1, y1)
KUYRUK = [
    [(0, 540, 228, 730), (0, 640, 292, 730)],
    [(0, 580, 212, 730), (0, 640, 278, 730)],
    [(0, 580, 196, 730), (0, 625, 262, 730)],
    [(0, 525, 205, 730), (0, 625, 258, 730)],
]


def main():
    ham = np.asarray(Image.open(ROOT / "Assets/Sprites/_Gelen/gila_direk_ham.png").convert("RGB")).astype(np.int32)
    duvar = [np.asarray(Image.open(p).convert("RGBA")) for p in sorted((GILA / "wall").glob("*.png"))]
    pal = np.unique(np.concatenate([a[a[..., 3] > 0][:, :3] for a in duvar]), axis=0).astype(np.int32)
    koyu = pal[pal.sum(axis=1).argmin()]
    for n in range(4):
        img = ham[:, n * PARCA:(n + 1) * PARCA]
        hucre = {}
        direk = []
        for r in range(64):
            for c in range(128):
                x, y = (c + 0.5) * HUCRE - KAYMA[n], (r + 0.5) * HUCRE
                if not (4 <= x < PARCA - 4 and y < img.shape[0] - 4):
                    continue
                renk = np.median(img[int(y) - 3:int(y) + 4, int(x) - 3:int(x) + 4].reshape(-1, 3), axis=0)
                if renk[1] > 150 and renk[1] > renk[0] + 60 and renk[1] > renk[2] + 60:
                    direk.append(c)
                elif PENCERE[n][0] <= x < PENCERE[n][1] and np.abs(renk - 128).max() > 26:
                    hucre[r, c] = (renk, x, y)
        sol = min(direk)
        tam = np.zeros((64, 64, 4), np.uint8)
        kuyruksuz = tam.copy()
        for (r, c), (renk, x, y) in hucre.items():
            yy, xx = r - SAPKA + 14, c - sol + DIREK
            px = (*pal[((pal - renk) ** 2).sum(axis=1).argmin()], 255)
            tam[yy, xx] = px
            if not any(a <= x < b2 and b <= y < d for a, b, b2, d in KUYRUK[n]):
                kuyruksuz[yy, xx] = px
        kesik = np.pad((tam[..., 3] > 0) & (kuyruksuz[..., 3] == 0), 1)
        komsu = kesik[:-2, 1:-1] | kesik[2:, 1:-1] | kesik[1:-1, :-2] | kesik[1:-1, 2:]
        kuyruksuz[komsu & (kuyruksuz[..., 3] > 0), :3] = koyu
        Image.fromarray(tam).save(GILA / "Resources" / f"gila_direk_{n}.png")
        Image.fromarray(kuyruksuz).save(GILA / "Resources" / f"gila_direk_{n}_k0.png")
        print(n, "direk", sol, "kutu", Image.fromarray(tam).getbbox())


if __name__ == "__main__":
    main()
