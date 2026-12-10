"""Banka giriş kepengi (Gemini, _Gelen/banka2d_kepenk.png) -> Props/banka_kepenk_kutu.png + banka_kepenk.png.

Gemini görseli: düz gri zemin üstünde önden kepenk. Üstte sarma kutusu, altında paslı yatay lameller, en altta
tutamaklı ağır çubuk. Kutu duvar boşluğunun tepesinde sabit durur; lameller + çubuk aşağı iner, yukarı kalkınca
kutunun ve duvarın arkasına girer (LevelBuilderBanka.BankEntrance, CeilingGate).

Gemini'nin bir pikseli kaynakta ~14.3 px: önce o ızgarada örneklenir (51 x 192). Kapı boşluğu dar (32 px), düz
küçültme lamelleri birbirine karıştırıyordu. Bu yüzden lameller tek tek ayrılır: her lamel 4 satıra iner (oluk,
ışık, gövde, gölge), yan raylar aynen kalır, iç kısım yatayda daraltılır.

Çalıştır: python tools/gemini_kepenk_isle.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets/Sprites/_Gelen/banka2d_kepenk.png"
PROPS = ROOT / "Assets/Sprites/Environment/Props"

a = np.array(Image.open(SRC).convert("RGB")).astype(int)
bg = np.median(np.concatenate([a[:5].reshape(-1, 3), a[:, :5].reshape(-1, 3)]), axis=0)
G = 130 / 9.09                      # kaynakta bir sanat pikseli (lamel aralığı 130 px = 9.09 piksel)


def grid(x0, x1, y0, y1):
    """Kaynağı sanat pikseli ızgarasında örnekler: her hücrenin ortası. Arka plan şeffaf."""
    xs = np.arange(x0 + G / 2, x1, G).astype(int)
    ys = np.arange(y0 + G / 2, y1, G).astype(int)
    rgb = a[ys][:, xs]
    out = np.zeros(rgb.shape[:2] + (4,), np.uint8)
    out[..., :3] = rgb
    out[..., 3] = np.where(np.abs(rgb - bg).sum(2) > 30, 255, 0)
    return out


def squeeze_x(img, width, rail=3):
    """Yan rayları (rail px) koruyarak ortayı en yakın komşuyla daraltır."""
    w = img.shape[1]
    inner = img[:, rail:w - rail]
    cols = ((np.arange(width - 2 * rail) + 0.5) * inner.shape[1] / (width - 2 * rail)).astype(int)
    return np.concatenate([img[:, :rail], inner[:, cols], img[:, w - rail:]], axis=1)


SLAT_W = 32  # duvar boşluğu tam 1 birim: kepenk boşluğu kenardan kenara doldurur
# Sarma kutusu: kapı boşluğundan biraz geniş, iki yana taşar
box = grid(186, 966, 356, 562)
rows = ((np.arange(9) + 0.5) * box.shape[0] / 9).astype(int)
box = squeeze_x(box[rows], SLAT_W + 4, rail=4)

body = grid(215, 938, 562, 3100)
light = body[..., :3].mean(2)[:, body.shape[1] // 2]
# Oluklar: koyu satır, üstündeki satır açık
grooves = [y for y in range(1, len(light)) if light[y] < 45 and light[y - 1] >= 45]
slats = []
for g0, g1 in zip(grooves, grooves[1:]):
    if g1 - g0 < 4:
        continue
    slats.append(body[[g0, g0 + 1, g0 + 2, g1 - 1]])
bar_start = grooves[-1]
bar = body[bar_start:]
bar = bar[bar[..., 3].any(1)]

SLAT_COUNT = 23
pick = np.linspace(0, len(slats) - 1, SLAT_COUNT).round().astype(int)
shutter = np.concatenate([slats[i] for i in pick] + [bar], axis=0)
shutter = squeeze_x(shutter, SLAT_W)

for name, img in (("kepenk_kutu", box), ("kepenk", shutter)):
    ys = np.nonzero(img[..., 3].any(1))[0]
    img = img[ys.min():ys.max() + 1]
    # Gri zeminle aynı tondaki oluk ve pas pikselleri arka plan sanılıp şeffaf kalmıştı: kepenk katı bir levha,
    # her satırda en soldaki ile en sağdaki dolu piksel arası doldurulur (koyu oluk rengi)
    groove = np.array([0x1E, 0x1A, 0x18, 0xFF], np.uint8)
    for y in range(img.shape[0]):
        xs = np.nonzero(img[y, :, 3])[0]
        if len(xs) < 2:
            continue
        # Kepenk boşluğu kenardan kenara kapatır: alttaki tutamak satırları dışında satırın tamamı
        full = name == "kepenk" and y < img.shape[0] - 2
        row = img[y] if full else img[y, xs.min():xs.max() + 1]
        row[row[:, 3] == 0] = groove
    img[..., 3] = np.where(img[..., 3] > 0, 255, 0)
    Image.fromarray(img).save(PROPS / f"banka_{name}.png")
    print(f"banka_{name}.png", img.shape[1], "x", img.shape[0], "| lamel:", len(slats))
