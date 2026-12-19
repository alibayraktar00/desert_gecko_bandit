"""
Dönen sütunu (SpinningColumn) kilim desenli bir davul olarak çizer: duran görsel + yarım turun kareleri.

Desen silindirin yüzeyinde (açı, satır) olarak tanımlıdır; her kare aynı yüzeyin biraz dönmüş hali olduğu için
baklavalar kenarlarda sıkışıp kaybolur, siluet ve ışık hiç değişmez. Desen 60°'de bir tekrar eder: yarım tur
sonunda yine duran görsele dönülür.

Çıktı: Props/<ad>.png ve Props/Resources/<ad>_tur.png (KARE kare yan yana, yüzey sağdan sola akar).
Kullanım: python tools/donen_sutun_tur_yap.py
"""
import math
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"
KARE = 32  # SpinningColumn.TurnFrames ile aynı
EN = 28
BOYLAR = {"akb_donen_sutun": 121, "akb_donen_sutun_kisa": 84, "akb_donen_sutun_orta": 121, "akb_donen_sutun_uzun": 159}
DILIM = math.pi / 3  # bir baklavanın açısı
BASLIK = 9           # taş başlık + parçalı kasnak

RAMPA = {
    "kirmizi": ["3a1620", "6b2430", "94352f", "b94f3c", "d4754f"],
    "kemik": ["4a3528", "8a6a4c", "b8976c", "d8bf90", "eedcb4"],
    "tunc": ["33201a", "5e3e26", "8a6034", "b98844", "dcb268"],
    "koyu": ["1f1116", "2e161a", "3d1d22", "4d262a", "5e3034"],
    "tas": ["5a2a28", "8a4034", "b05a42", "cc7a56", "e09c72"],
}
RAMPA = {k: [tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) for h in v] for k, v in RAMPA.items()}
CIZGI = (46, 22, 26)


def desen(aci, y, boy):
    """Yüzeydeki renk: (rampa, ton). Alt ve üst simetrik, çünkü sütun devrilince baş aşağı kalır."""
    d = min(y, boy - 1 - y)
    if d < 4:
        return "tas", 4 if d == 1 else 3
    if d == 4 or d == 8:
        return "koyu", 0
    if d < BASLIK:  # tunç parçalı kasnak: dönüş başlıkta da okunur
        return ("tunc", 3) if (aci / DILIM * 2) % 1 < 0.5 else ("koyu", 2)

    ic = boy - 2 * BASLIK
    sira = max(1, round(ic / 14))
    v = abs(((y - BASLIK + 0.5) / ic * sira) % 1 - 0.5) * 2
    u = abs((aci / DILIM) % 1 - 0.5) * 2
    s = u + v
    if s < 0.32:
        return "kirmizi", 1
    if s < 0.80:
        return "kemik", 3
    if s < 1.0:
        return "koyu", 1
    return "kirmizi", 2


def isik(s):
    return -1 if s < -0.88 else 0 if s < -0.6 else 1 if s < -0.15 else 0 if s < 0.42 else -1 if s < 0.78 else -2


def kare(boy, donus):
    out = np.zeros((boy, EN, 4), np.uint8)
    for y in range(boy):
        d = min(y, boy - 1 - y)
        r = EN / 2 if 0 < d < 4 else EN / 2 - 1 if d < BASLIK else EN / 2 - 2
        for x in range(EN):
            X = x - (EN - 1) / 2
            if abs(X) > r:
                continue
            if abs(X) > r - 1 or d == 0:
                out[y, x] = (*CIZGI, 255)
                continue
            # Kenarda bir piksele çok yüzey düşer: üç örneğin çoğunluğu, titremeyi önler
            oy = Counter(desen(math.asin(max(-1, min(1, (X + k) / r))) + donus, y, boy) for k in (0, -0.33, 0.33))
            rampa, ton = oy.most_common(1)[0][0]
            out[y, x] = (*RAMPA[rampa][max(0, min(4, ton + isik(X / r)))], 255)
    return out


def main():
    (PROPS / "Resources").mkdir(exist_ok=True)
    for ad, boy in BOYLAR.items():
        kareler = [kare(boy, math.pi * k / KARE) for k in range(KARE)]
        Image.fromarray(kareler[0]).save(PROPS / f"{ad}.png")
        Image.fromarray(np.concatenate(kareler, axis=1)).save(PROPS / "Resources" / f"{ad}_tur.png")
        print(ad, f"{EN}x{boy}")


if __name__ == "__main__":
    main()
