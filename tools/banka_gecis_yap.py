"""Harabe banka geçiş görselleri. Kaynaklar Props/ içinde; çıktılar ayrı adla yazılır (tekrar çalıştırılabilir).

1. banka_kiris_kirik.png: kat kirişinin (banka_kiris) kırık ucu. Döşemenin kırık ucunun (banka_doseme_kirik_sag)
   altına gelir: kiriş döşemeyle birlikte kırılmış görünür, düz kesilip bitmez. Ucu kıymıklı, gölgesi de söner.
   Sağa bakar; sol uç için aynalanır.
2. banka_duvar_delik_yumusak.png: delikli duvar, düz duvar panellerinin tuğla düzeniyle yeniden kurulur; tuğla
   sıraları komşu panelden kesintisiz devam eder, üstünde yalnız delik, kırık tuğla kenarı ve is.
3. banka_duvar_patron_yirtik_kenar.png: patron odasının duvar kâğıdı sağ kenarda yırtık, lambri kıymıklı biter;
   yırtığın arkasında soldaki düz duvar kâğıdı (alttaki eski kat) görünür.

Çalıştır: python tools/banka_gecis_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"
rng = np.random.default_rng(5)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0

# --- 1. Kırık kiriş ucu ---
beam = np.array(Image.open(PROPS / "banka_kiris.png").convert("RGBA"))
BEAM_ROWS = 9                     # banka_kiris_yap.py: BEAM
LENGTH = 38                       # döşemenin kırık ucu 72 px; kiriş biraz daha önce kopar
piece = beam[:, :LENGTH].copy()
# Kiriş başı (cıvatalı çıkıntı) kırık parçada olmasın: gövdenin altını düz kesip gölgeyi yeniden çiz
body = np.zeros_like(piece)
body[:BEAM_ROWS] = piece[:BEAM_ROWS]
shadow = beam[BEAM_ROWS:, 0:1]                       # kiriş başı olmayan bir sütunun gölgesi
body[BEAM_ROWS:BEAM_ROWS + shadow.shape[0]] = np.repeat(shadow, LENGTH, axis=1)
piece = body
OUT = np.array([0x1A, 0x10, 0x0B, 255], np.uint8)
LIGHT = np.array([0x74, 0x50, 0x31, 255], np.uint8)
# Kıymıklı uç: her satırın bitişi farklı; üst ve alt lifler daha uzun kalır
ends = []
for y in range(BEAM_ROWS):
    base = LENGTH - 10 + int(rng.integers(-3, 4))
    if y in (1, BEAM_ROWS - 2):
        base += int(rng.integers(3, 8))        # uzun kıymık
    ends.append(min(LENGTH - 1, base))
for y, e in enumerate(ends):
    piece[y, e + 1:] = 0
    piece[y, e] = OUT if y in (0, BEAM_ROWS - 1) or rng.random() < 0.6 else LIGHT
    if y in (1, BEAM_ROWS - 2):
        piece[y, e - 1] = LIGHT                # kıymığın açık rengi
# Gölge kirişle birlikte biter, ucunda seyrekleşir
for y in range(BEAM_ROWS, piece.shape[0]):
    e = min(ends[2:BEAM_ROWS - 2]) - 2
    piece[y, e:] = 0
    for x in range(e - 6, e):
        if BAYER[y % 4, x % 4] < (x - (e - 6)) / 6:
            piece[y, x] = 0
Image.fromarray(piece).save(PROPS / "banka_kiris_kirik.png")
print("banka_kiris_kirik.png", piece.shape[1], "x", piece.shape[0])

# --- 2. Delikli duvar: komşu düz duvarın tuğla düzeninde ---
# Gemini'nin delikli paneli başka boyda tuğlalarla çizilmişti, düz duvar panelleriyle (duvar_pencere,
# duvar_kirik_pencere: tuğlaları birbirine tam uyar) birleşimde sıralar kopuyordu. Panel yeniden kurulur: taban
# düz duvarın kendi taşı (banka_duvar_dolgu, duvar_pencere'nin 4..36. sütunları, 32 px'te bir tekrar eder; aynı
# fazla döşenir, tuğlalar komşu panelden kesintisiz devam eder). Üstüne yalnız delik, kırık tuğla kenarı ve is
# bindirilir; kenar bölgesinin dışı seyrekleşerek tabana karışır, is ise yalnız koyulaştırma olarak taşınır.
hole_src = np.array(Image.open(PROPS / "banka_duvar_delik.png").convert("RGBA"))
fill = np.array(Image.open(PROPS / "banka_duvar_dolgu.png").convert("RGBA"))
h, w = hole_src.shape[:2]
base = np.zeros_like(hole_src)
for x in range(w):
    base[:, x] = fill[:, (x - 4) % fill.shape[1]]


def dilate(m, n):
    out = m.copy()
    for _ in range(n):
        g = out.copy()
        g[1:] |= out[:-1]
        g[:-1] |= out[1:]
        g[:, 1:] |= out[:, :-1]
        g[:, :-1] |= out[:, 1:]
        out = g
    return out


def blur(img, r):
    k = 2 * r + 1
    p = np.pad(img, r, mode="edge")
    c = p.cumsum(0).cumsum(1)
    c = np.pad(c, ((1, 0), (1, 0)))
    return (c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]) / (k * k)


hole = hole_src[..., 3] == 0
lum = hole_src[..., :3].astype(float).mean(2)
# İs: deliğin çevresindeki koyuluk, derz çizgileri taşınmasın diye bulanık parlaklıktan
soft = blur(lum, 5)
ref = np.median(soft[~dilate(hole, 30)])
soot = np.clip(soft / ref, 0.35, 1.0)
# Piksel sanatı: is yumuşak gradyan olmasın, birkaç tona basamaklanır (aralar Bayer ile seyreltilir)
LEVELS = np.array([0.42, 0.58, 0.74, 0.88, 1.0])
bayer = BAYER[np.arange(h)[:, None] % 4, np.arange(w)[None, :] % 4]
lo_i = np.clip(np.searchsorted(LEVELS, soot) - 1, 0, len(LEVELS) - 2)
lo, hi = LEVELS[lo_i], LEVELS[lo_i + 1]
soot = np.where((soot - lo) / (hi - lo) > bayer, hi, lo)
near = dilate(hole, 40)
out = base.copy()
out[..., :3] = np.where(near[..., None], (base[..., :3] * soot[..., None]), base[..., :3]).astype(np.uint8)
# Kırık tuğla kenarı: deliğe 11 px'e kadar Gemini'nin kendi pikselleri; 11..16 px arası seyrekleşerek karışır
d = np.zeros((h, w), int) + 99
ring = hole.copy()
for i in range(1, 17):
    nxt = dilate(ring, 1)
    d[nxt & ~ring] = i
    ring = nxt
d[hole] = 0
take = (d <= 11) | ((d <= 16) & (BAYER[np.arange(h)[:, None] % 4, np.arange(w)[None, :] % 4] < (16 - d) / 5))
out[take] = hole_src[take]
out[hole] = 0
Image.fromarray(out).save(PROPS / "banka_duvar_delik_yumusak.png")
print("banka_duvar_delik_yumusak.png", w, "x", h)

# --- 3. Patron odasının duvar kâğıdı: sağ kenarı yırtık ---
# Kâğıtlı panel düz taş duvarla dümdüz bir çizgide birleşiyordu. Sağ kenar yırtılır: kâğıt düzensiz bir çizgiyle
# biter, yırtık kenarda koyu çizgi, birkaç kopuk kâğıt parçası kalır.
# Alttaki ahşap lambri kırık tahta gibi kıymıklı biter.
paper = np.array(Image.open(PROPS / "banka_duvar_patron_yirtik.png").convert("RGBA"))
h, w = paper.shape[:2]
WAINSCOT = 84                     # lambrinin başladığı satır
# Yırtık kenar çizgisi: kâğıttaki öteki yırtıklar gibi koyu (açık renk çizgi beyaz gibi parlıyordu)
BACKING = np.array([0x1C, 0x1A, 0x14, 255], np.uint8)
BACKING_DARK = np.array([0x2C, 0x3A, 0x2A, 255], np.uint8)
WOOD_OUT = np.array([0x22, 0x16, 0x10, 255], np.uint8)


def smooth_noise(n, step, amp, seed):
    r = np.random.default_rng(seed)
    pts = r.uniform(0, amp, n // step + 2)
    return np.interp(np.arange(n) / step, np.arange(len(pts)), pts) + r.integers(0, 2, n)


tear = 2 + smooth_noise(h, 10, 9, 41)            # kenardan içeri 2..12 px: yalnız uç dalgalı
for y in range(4, h):
    if y < WAINSCOT:
        cut = int(tear[y])
        paper[y, w - cut:, 3] = 0
        paper[y, w - cut - 1] = BACKING
        if rng.random() < 0.5:
            paper[y, w - cut - 2] = BACKING_DARK
    else:
        # Lambri: iki satırda bir değişen kıymıklı uç
        cut = 2 + int(rng.integers(0, 5)) if (y - WAINSCOT) % 2 == 0 else cut
        paper[y, w - cut:, 3] = 0
        paper[y, w - cut - 1] = WOOD_OUT

# Kopuk kâğıt parçaları: yeşil kâğıttan küçük üçgenler, koyu kenarlı
src = np.array(Image.open(PROPS / "banka_duvar_patron_yirtik.png").convert("RGBA"))
for cy in rng.choice(np.arange(10, WAINSCOT - 10), 3, replace=False):
    cx = w - 3 - int(rng.integers(0, max(1, int(tear[cy]) - 6)))
    size = int(rng.integers(2, 4))
    for dy in range(size):
        for dx in range(size - dy):
            y, x = cy + dy, cx - dx
            if 0 <= y < WAINSCOT and 0 <= x < w and paper[y, x, 3] == 0:
                edge = dx == size - dy - 1 or dy == size - 1
                paper[y, x] = BACKING if edge else src[y, x]
                paper[y, x, 3] = 255
# Yırtığın arkası boş kalmaz: soldaki düz duvar kâğıdı (banka_duvar_patron, aynı konum) alttaki eski kat gibi,
# biraz koyu görünür; lambrinin kırık ucunun arkası da sağlam lambri
under = np.array(Image.open(PROPS / "banka_duvar_patron.png").convert("RGBA"))
gap = paper[..., 3] == 0
gap[:4] = False
shade = np.where(np.arange(h)[:, None] < WAINSCOT, 0.8, 0.7)
paper[gap, :3] = (under[..., :3] * shade[..., None])[gap].astype(np.uint8)
paper[gap, 3] = 255
Image.fromarray(paper).save(PROPS / "banka_duvar_patron_yirtik_kenar.png")
print("banka_duvar_patron_yirtik_kenar.png", w, "x", h)
