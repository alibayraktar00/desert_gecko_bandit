"""
Yeni gayzer animasyon setini (koyu mağara zemini üstünde 8 fışkırma karesi ve 8 köpük karesi, 128 piksellik eşit
hücreler, altlarında etiketler) oyundaki gayzer parçalarına çevirir. Çıktı dosya adları eski setle
(tools/gece_setleri_isle.py) aynı: LevelPainter.Geyser değişmeden yeni görselleri kullanır.

Girdi : Assets/Sprites/_Gelen/gayzer_set.png
Çıktı : Katman/gece_gayzer_akis_0..3.png   sütunun dikeyde dikişsiz orta parçası (Frame_04-07'nin gövdesi, Tiled)
        Props/gece_gayzer_tepe_0..3.png    sütunun tepesindeki fışkırma (Frame_04-07'nin üstü)
        Props/gece_gayzer_kabarma_0..2.png fışkırma öncesi kabaran su (Frame_01, 02, 08)
        Props/gece_gayzer_kopuk_0..7.png   dipteki köpük (Splash_01-08)

Su, zeminden rengiyle ayrılır: açık ve camgöbeği (yeşil-mavi kırmızıdan belirgin yüksek). Kaynak, sanat pikselinin
SCALE katı; ortalamayla indirilir ve küçük bir palete oturtulur.

Kullanım (proje kökünden):  python tools/gayzer_seti_isle.py [--preview onizleme.png]
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen" / "gayzer_set.png"
PROPS = ROOT / "Assets" / "Sprites" / "Environment" / "Props"
LAYER = ROOT / "Assets" / "Sprites" / "Environment" / "Katman"

CELL = 128                 # hücre genişliği (kaynak px)
FRAME_ROWS = (96, 410)     # fışkırma kareleri (başlığın altı, etiketlerin üstü)
SPLASH_ROWS = (484, 556)   # köpük kareleri
SCALE = 1.9                # kaynakta bir sanat pikseli; eski setin boyuna (akış ~50 px genişlik) yakın
CAP = 30                   # tepe parçası: sütunun üst 30 sanat pikseli
FOOT = 42                  # gövdenin altındaki köpük: akıştan atılır (dip köpüğü ayrı parça)


def water(rgb):
    lum = rgb.mean(axis=2)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    # Camgöbeği su + beyaz köpük (beyazda kanallar eşit: renk testine takılmasın diye parlaklıkla da sayılır)
    return ((lum > 95) & (g > r + 12) & (b > r + 12)) | (lum > 175)


def cell(rgb, rows, i):
    """i. hücredeki su: kırpılmış RGBA, sanat pikseline indirilmiş."""
    y0, y1 = rows
    part = rgb[y0:y1, i * CELL:(i + 1) * CELL]
    mask = water(part)
    mask = ndimage.binary_opening(mask, structure=np.ones((2, 2)))  # tek piksellik kırıntı
    ys, xs = np.nonzero(mask)
    part, mask = part[ys.min():ys.max() + 1, xs.min():xs.max() + 1], mask[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    h, w = max(1, int(round(part.shape[0] / SCALE))), max(1, int(round(part.shape[1] / SCALE)))
    out = np.zeros((h, w, 4), dtype=np.uint8)
    fy, fx = part.shape[0] / h, part.shape[1] / w
    for y in range(h):
        a, b = int(y * fy), max(int(y * fy) + 1, int((y + 1) * fy))
        for x in range(w):
            c, d = int(x * fx), max(int(x * fx) + 1, int((x + 1) * fx))
            m = mask[a:b, c:d]
            if m.mean() >= 0.45:
                out[y, x, :3] = np.median(part[a:b, c:d][m], axis=0)
                out[y, x, 3] = 255
    return out


def quantize(image, colors):
    opaque = image[..., 3] > 0
    px = image[opaque][:, :3]
    strip = Image.fromarray(px.reshape(1, -1, 3).astype(np.uint8), "RGB")
    pal = np.array(strip.quantize(colors=colors, method=Image.Quantize.MEDIANCUT).getpalette()[:colors * 3]).reshape(-1, 3)
    idx = ((px[:, None, :].astype(int) - pal[None]) ** 2).sum(axis=2).argmin(axis=1)
    out = image.copy()
    out[opaque, :3] = pal[idx]
    return out


def trim(image):
    ys, xs = np.nonzero(image[..., 3])
    return image[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def seamless_vertical(image, blend):
    """Tiled modda dikiş görünmesin: alttaki blend satır, üstteki satırlarla noktalı geçişle (her piksel ya üstten ya
    alttan) birleşir, sonra kesilir. Renk ortalaması paletli piksel sanatında soluk bir şerit bırakıyordu."""
    h = image.shape[0]
    rng = np.random.default_rng(5)
    out = image[:h - blend].copy()
    for i in range(blend):
        t = (i + 1) / (blend + 1)  # 0'a yakın: alttaki satır baskın
        take_top = rng.random(image.shape[1]) < t
        row = image[h - blend + i].copy()
        row[take_top] = image[i][take_top]
        out[i] = row
    return out


def save(image, path, preview):
    Image.fromarray(image, "RGBA").save(path)
    preview.append(image)
    print(f"{path.name}: {image.shape[1]}x{image.shape[0]}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview")
    args = ap.parse_args()
    rgb = np.asarray(Image.open(SRC).convert("RGB")).astype(np.int32)
    frames = [quantize(cell(rgb, FRAME_ROWS, i), 10) for i in range(8)]
    splashes = [quantize(cell(rgb, SPLASH_ROWS, i), 8) for i in range(8)]
    preview = []

    for i, frame in enumerate(frames[3:7]):
        body = trim(frame)
        # Akış tepedeki köpüğün biraz altından başlar: birleştirme parlak köpüğü alta taşımasın
        save(seamless_vertical(body[CAP + 14:-FOOT], 16), LAYER / f"gece_gayzer_akis_{i}.png", preview)
    for i, frame in enumerate(frames[3:7]):
        save(trim(frame)[:CAP], PROPS / f"gece_gayzer_tepe_{i}.png", preview)
    for i, frame in zip(range(3), (frames[0], frames[1], frames[7])):
        save(trim(frame), PROPS / f"gece_gayzer_kabarma_{i}.png", preview)
    for i, splash in enumerate(splashes):
        save(trim(splash), PROPS / f"gece_gayzer_kopuk_{i}.png", preview)

    if args.preview:
        w = sum(p.shape[1] for p in preview) + 4 * len(preview)
        sheet = Image.new("RGBA", (w, max(p.shape[0] for p in preview)), (20, 26, 34, 255))
        x = 0
        for p in preview:
            sheet.alpha_composite(Image.fromarray(p, "RGBA"), (x, 0))
            x += p.shape[1] + 4
        sheet.resize((sheet.width * 3, sheet.height * 3), Image.NEAREST).save(args.preview)


if __name__ == "__main__":
    main()
