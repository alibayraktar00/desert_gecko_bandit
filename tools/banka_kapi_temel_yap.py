"""Harabe banka (Level 1) düzeltmeleri, kaynak görseller zaten Props/ içinde:

1. Giriş kapısı kareleri (banka_giris_ac_0..5): sağlam kanattan (banka_giris_kanat) üretilir. Eski kareler kırık
   kanattan geliyordu, üst köşesi kopuk görünüyordu. Kanat içeri (arkaya) açılır: serbest ucu kısalır, gölgelenir.
2. Asma kilidin sapı (banka_asma_kilit_zincir, banka_asma_kilit): sapın içindeki gri arka plan kesilmemişti,
   şeffaf yapılır.
3. Taş temel (banka_temel): binanın altındaki 2 birimlik taş temel tek görsel. Yanları ve altı düz kesik yerine
   toprağa gömülür: uçlarda toprak yığını eğimle taşı örter, alt kenar düzensiz. Şeffaf yerden zeminin kendi
   toprağı görünür (dikiş olmaz); sınırda koyu toprak çizgisi ve birkaç çakıl.

Çalıştır: python tools/banka_kapi_temel_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
PROPS = ROOT / "Assets/Sprites/Environment/Props"
PPU = 32


def load(name):
    return np.array(Image.open(PROPS / f"banka_{name}.png").convert("RGBA"))


def save(arr, name):
    Image.fromarray(arr).save(PROPS / f"banka_{name}.png")
    print("yazildi", f"banka_{name}.png", arr.shape[1], "x", arr.shape[0])


# --- 1. Giriş kapısı kareleri ---
def swing_frame(face, open_frac, grow, shade):
    """gemini_banka_isle.py ile aynı: face menteşesi solda, önden görünen kanat. 0: kenarından, 1: tam önden."""
    fh, fw = face.shape[:2]
    nw = max(5, int(round(5 + (fw - 5) * open_frac)))
    g = grow * open_frac
    oh = int(np.ceil(fh * (1 + max(0.0, g)))) + 1
    out = np.zeros((oh, nw, 4), np.uint8)
    for x in range(nw):
        t = x / max(1, nw - 1)
        colh = fh * (1 + g * t)
        sx = min(fw - 1, int((x + 0.5) / nw * fw))
        for y in range(int(colh)):
            sy = min(fh - 1, int(y / colh * fh))
            out[oh - int(colh) + y, x] = face[sy, sx]
    k = 1 - (1 - shade) * open_frac
    out[..., :3] = (out[..., :3].astype(float) * k).astype(np.uint8)
    ys = np.nonzero(out[..., 3].any(1))[0]
    return out[ys.min():]


face = load("giris_kanat")
for i, f in enumerate((0.0, 0.15, 0.3, 0.45, 0.55, 0.62)):
    save(swing_frame(face, f, -0.2, 0.68), f"giris_ac_{i}")


# --- 2. Asma kilit sapının içi ---
def clear_shackle(arr, y0, y1, x0, x1):
    """Sapın içindeki nötr gri arka planı (r≈g≈b, açık) şeffaf yapar."""
    n = 0
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            r, g, b, a = (int(v) for v in arr[y, x])
            if a and max(r, g, b) - min(r, g, b) <= 6 and min(r, g, b) >= 0x5A:
                arr[y, x] = 0
                n += 1
    return n


lock = load("asma_kilit_zincir")
print("zincirli kilit sap ici:", clear_shackle(lock, 14, 19, 16, 23))
save(lock, "asma_kilit_zincir")
pad = load("asma_kilit")
print("dusen kilit sap ici:", clear_shackle(pad, 3, 7, 5, 10))
save(pad, "asma_kilit")


# --- 3. Toprağa gömülü taş temel ---
# LevelBuilderBanka.BankGroundFloor ile aynı ölçü: duvarların dış yüzleri arası 45 birim, 2 birim derin.
WIDTH_U, DEPTH_U, MARGIN = 45, 2, 24  # MARGIN: yanlarda çakıl için boş pay (piksel)
STONE_TINT = np.array([0.62, 0.58, 0.55])
SOIL_DARK = np.array([62, 34, 23])
SOIL_MID = np.array([116, 51, 28])
rng = np.random.default_rng(7)

tile = load("duvar_dolgu")
w, h = WIDTH_U * PPU, DEPTH_U * PPU
# Tiled sprite alt orta pivotlu ve aşağıdan yukarı döşenir: dokunun alt kısmı temelin altına gelir
th = tile.shape[0]
stone = np.zeros((h, w, 4), np.uint8)
for y in range(h):
    for x in range(w):
        stone[y, x] = tile[th - h + y, x % tile.shape[1]]
stone[..., :3] = (stone[..., :3] * STONE_TINT).astype(np.uint8)


def noise1d(n, scale, amp, seed):
    """Yumuşak düzensiz eğri: birkaç rastgele noktanın arası doğrusal, üstüne piksel titremesi."""
    r = np.random.default_rng(seed)
    pts = r.uniform(-amp, amp, n // scale + 2)
    xs = np.arange(n) / scale
    base = np.interp(xs, np.arange(len(pts)), pts)
    return base + r.integers(-1, 2, n)


# Alt kenar: taş alttan 10..22 piksel toprağa gömülü
bottom = 16 + noise1d(w, 18, 6, 11)
# Uçlar: üstte (döşemenin hemen altı) taş neredeyse tam görünür, aşağı indikçe toprak yığını taşı örter
SLOPE = 46  # en altta yığın taşın bu kadar içine girer (piksel)
side_l = noise1d(h, 6, 3, 21)
side_r = noise1d(h, 6, 3, 31)

mask = np.zeros((h, w), bool)
for y in range(h):
    depth = y / (h - 1)                      # 0: üst, 1: alt
    cover = SLOPE * depth ** 1.6
    left = cover + side_l[y]
    right = w - 1 - cover - side_r[y]
    for x in range(w):
        if h - 1 - y < bottom[x]:
            continue
        if x < left or x > right:
            continue
        mask[y, x] = True
# Döşemenin altındaki ilk satırlar uçlarda bile dolu kalsın (döşemeyle taş arasında boşluk görünmesin)
mask[:4, 2:w - 2] = True

out = np.zeros((h, w + 2 * MARGIN, 4), np.uint8)
body = np.where(mask[..., None], stone, 0)
out[:, MARGIN:MARGIN + w] = body

# Sınır: taşın toprağa değdiği kenarda koyu toprak çizgisi (taşın üstüne biner), arada bir orta ton
m = np.zeros((h, w + 2 * MARGIN), bool)
m[:, MARGIN:MARGIN + w] = mask
edge = m & ~(np.roll(m, 1, 0) & np.roll(m, -1, 0) & np.roll(m, 1, 1) & np.roll(m, -1, 1))
edge[:4] = False  # üst kenar döşemenin altında, çizgi yok
for y, x in zip(*np.nonzero(edge)):
    c = SOIL_DARK if rng.random() < 0.8 else SOIL_MID
    out[y, x, :3] = c
    out[y, x, 3] = 255
# Kenarın hemen dışına toprak kırıntısı: düz çizgi yerine dağınık geçiş
for y, x in zip(*np.nonzero(edge)):
    if rng.random() < 0.18:
        dy, dx = rng.integers(-1, 2), rng.integers(-1, 2)
        yy, xx = y + dy + (1 if y > h // 2 else 0), x + dx
        if 4 <= yy < h and 0 <= xx < out.shape[1] and not m[yy, xx]:
            out[yy, xx, :3] = SOIL_DARK
            out[yy, xx, 3] = 255


# Çakıllar: taş renginde küçük topaklar, toprağın içinde temelin yakınında
def pebble(cy, cx, rad):
    base = stone[rng.integers(0, h), rng.integers(0, w), :3].astype(int)
    for yy in range(cy - rad, cy + rad + 1):
        for xx in range(cx - rad - 1, cx + rad + 2):
            if not (0 <= yy < h and 0 <= xx < out.shape[1]) or m[yy, xx]:
                continue
            d = ((yy - cy) / max(rad, 0.6)) ** 2 + ((xx - cx) / (rad + 1)) ** 2
            if d > 1.05:
                continue
            col = base.copy()
            if yy == cy - rad:
                col = np.minimum(col + 25, 255)   # üstten ışık
            elif yy == cy + rad or d > 0.7:
                col = SOIL_DARK                     # alt gölge, toprakla birleşir
            out[yy, xx, :3] = col
            out[yy, xx, 3] = 255


for side in (0, 1):
    for _ in range(9):
        y = int(rng.integers(h // 3, h - 3))
        depth = y / (h - 1)
        cover = SLOPE * depth ** 1.6
        off = int(rng.integers(-8, int(cover) + MARGIN - 6))
        x = MARGIN + off if side == 0 else MARGIN + w - 1 - off
        pebble(y, x, int(rng.integers(1, 3)))
for _ in range(70):
    x = int(rng.integers(MARGIN + 30, MARGIN + w - 30))
    y = int(h - bottom[x - MARGIN] + rng.integers(1, 9))
    if y < h - 2:
        pebble(y, x, int(rng.integers(1, 3)))

save(out, "temel")
