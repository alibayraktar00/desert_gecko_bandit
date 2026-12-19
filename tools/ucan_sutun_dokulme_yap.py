"""
Uçan toprak sütunun (akb_ucan_sutun_uzun) zamanla dökülme animasyonu: 24 kare.

Gemini'de çizdirilen dökülme şeridi (Assets/Sprites/_Gelen/ucan_sutun_dokulme_ham.png) referans: alttan yukarı
bloklar çatlar, sarkar, kopar; parçalar dönerek düşer, kopan yerden toz çıkar, sonunda yalnız otlu başlık kalır.
Tek görselde 24 uzun kare Gemini'nin piksel ızgarasına sığmadığı için kareler oyundaki sprite'ın kendisinden
üretilir: sütun taş bloklarına (Voronoi) bölünür, her blok kendi karesinde kopar.

Çıktı: Props/Resources/<ad>_dokulme.png  (KARE kare yan yana; her kare EN x BOY)
Kare düzeni: sprite x'te PAD piksel içeride, tepesi karenin tepesinde; altında DUSUS piksel düşme payı.
CrumblingColumn.cs'deki Pad / FallRoom / Frames sabitleri bununla aynı olmalı.

Kullanım (proje kökünden):  python tools/ucan_sutun_dokulme_yap.py
"""
import math
import random
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"
ADLAR = ["akb_ucan_sutun_uzun"]
KARE = 24
PAD = 9
DUSUS = 64
BASLIK = 24      # tepedeki otlu başlık: hiç dökülmez (son karede yalnız o kalır)
HUCRE = (13, 11)   # blok boyu (x, y)
G = 2.4          # kare başına yerçekimi (piksel)
CIZGI = (62, 30, 30, 255)
TOZ = [(214, 178, 132, 255), (176, 128, 96, 255), (150, 104, 82, 255)]


def bloklar(alfa, rng):
    """Başlığın altındaki dolu pikselleri jitter'lı ızgara tohumlarına göre bloklara böler."""
    h, w = alfa.shape
    tohum = []
    for y in range(BASLIK + HUCRE[1] // 2, h + HUCRE[1], HUCRE[1]):
        for x in range(HUCRE[0] // 2, w + HUCRE[0], HUCRE[0]):
            tohum.append((x + rng.uniform(-3, 3), y + rng.uniform(-3, 3)))
    tohum = np.array(tohum)
    etiket = np.full((h, w), -1, np.int32)
    ys, xs = np.nonzero(alfa)
    for y, x in zip(ys, xs):
        if y < BASLIK:
            continue
        d = (tohum[:, 0] - x) ** 2 + ((tohum[:, 1] - y) * 1.2) ** 2
        etiket[y, x] = int(np.argmin(d))
    return etiket


def kenar(maske):
    """Maskenin içte kalan kenar pikselleri."""
    m = maske
    ic = m.copy()
    ic[1:, :] &= m[:-1, :]
    ic[:-1, :] &= m[1:, :]
    ic[:, 1:] &= m[:, :-1]
    ic[:, :-1] &= m[:, 1:]
    return m & ~ic


def uret(ad):
    rng = random.Random(7)
    src = np.asarray(Image.open(PROPS / f"{ad}.png").convert("RGBA"))
    h, w = src.shape[:2]
    alfa = src[:, :, 3] > 0
    etiket = bloklar(alfa, rng)
    kimlikler = sorted(set(etiket[etiket >= 0].tolist()))

    parca = {}
    for k in kimlikler:
        ys, xs = np.nonzero(etiket == k)
        if len(ys) < 3:
            continue
        cy = ys.mean()
        alt = (cy - BASLIK) / (h - BASLIK)          # 0 başlığın altı, 1 en dip
        an = (1 - alt) * 19 + 1 + rng.uniform(-1.2, 1.2)
        yan = (xs.mean() - w / 2) / (w / 2)          # kenardaki bloklar dışa savrulur
        parca[k] = dict(ys=ys, xs=xs, an=max(1, min(KARE - 2, round(an))),
                        vx=yan * 0.5 + rng.uniform(-0.35, 0.35), vy=rng.uniform(0.8, 2.0),
                        donus=rng.choice([-1, 1]) * rng.uniform(8, 22))
    # Her karede (en çok) birkaç blok kopsun: aynı karede yığılanları yaydır
    sira = sorted(parca, key=lambda k: parca[k]["an"])
    for i, k in enumerate(sira):
        parca[k]["an"] = max(parca[k]["an"], 1 + i * (KARE - 3) // len(sira))

    EN, BOY = w + 2 * PAD, h + DUSUS
    tozlar = []  # (doğduğu kare, x, y, vx, vy, renk)
    for k, p in parca.items():
        ust = p["ys"].min()
        for _ in range(rng.randint(3, 6)):
            x = rng.choice(p["xs"].tolist()) + PAD
            tozlar.append((p["an"], x + rng.uniform(-1, 1), ust + rng.uniform(-1, 2),
                           rng.uniform(-0.7, 0.7), rng.uniform(-0.3, 0.4), rng.choice(TOZ)))

    kareler = []
    for f in range(KARE):
        out = np.zeros((BOY, EN, 4), np.uint8)
        # Gövde: kopmamış bloklar + başlık
        kalan = alfa & ((etiket < 0) | np.isin(etiket, [k for k, p in parca.items() if p["an"] > f]))
        govde = np.zeros((h, w, 4), np.uint8)
        govde[kalan] = src[kalan]
        # Kopan yerin kırık kenarı koyu çizgi
        yeni = kenar(kalan) & ~kenar(alfa)
        govde[yeni] = CIZGI
        # Bir sonraki karede kopacak bloklar çatlar ve bir piksel sarkar
        for k, p in parca.items():
            if p["an"] == f + 1:
                m = etiket == k
                govde[m] = 0
                blok = np.zeros_like(govde)
                blok[m] = src[m]
                blok = np.roll(blok, 1, axis=0)
                govde = np.where(blok[:, :, 3:4] > 0, blok, govde)
        out[:h, PAD:PAD + w] = govde

        # Düşen bloklar: dönerek, hızlanarak
        for k, p in parca.items():
            t = f - p["an"]
            if t < 0:
                continue
            y0, y1, x0, x1 = p["ys"].min(), p["ys"].max() + 1, p["xs"].min(), p["xs"].max() + 1
            m = (etiket == k)[y0:y1, x0:x1]
            blok = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
            blok[m] = src[y0:y1, x0:x1][m]
            blok[kenar(m)] = CIZGI
            im = Image.fromarray(blok).rotate(p["donus"] * t, resample=Image.NEAREST, expand=True)
            bx = (x0 + x1) / 2 + PAD + p["vx"] * t
            by = (y0 + y1) / 2 + p["vy"] * t + 0.5 * G * t * t + 1
            ox, oy = round(bx - im.width / 2), round(by - im.height / 2)
            if oy >= BOY:
                continue
            a = np.asarray(im)
            for yy in range(a.shape[0]):
                for xx in range(a.shape[1]):
                    if a[yy, xx, 3] and 0 <= oy + yy < BOY and 0 <= ox + xx < EN:
                        out[oy + yy, ox + xx] = a[yy, xx]

        # Toz: kopan yerden yayılıp çöker, 4 kare yaşar
        for dogum, x, y, vx, vy, renk in tozlar:
            t = f - dogum
            if 0 <= t < 4:
                px, py = round(x + vx * t * 1.5), round(y + vy * t + 0.15 * t * t)
                if 0 <= py < BOY and 0 <= px < EN and out[py, px, 3] == 0:
                    out[py, px] = renk
        kareler.append(out)

    (PROPS / "Resources").mkdir(exist_ok=True)
    Image.fromarray(np.concatenate(kareler, axis=1)).save(PROPS / "Resources" / f"{ad}_dokulme.png")
    # Önizleme: gri zeminde 3x büyütülmüş, sistemin geçici klasörüne (projeye girmez)
    on = np.concatenate(kareler, axis=1)
    bg = np.zeros_like(on)
    bg[:] = (128, 128, 128, 255)
    bg[on[:, :, 3] > 0] = on[on[:, :, 3] > 0]
    Image.fromarray(bg).resize((bg.shape[1] * 3, bg.shape[0] * 3), Image.NEAREST).save(
        Path(tempfile.gettempdir()) / f"{ad}_dokulme_onizleme.png")
    print(ad, f"{KARE} kare, {EN}x{BOY}, blok {len(parca)}")


if __name__ == "__main__":
    for a in ADLAR:
        uret(a)
