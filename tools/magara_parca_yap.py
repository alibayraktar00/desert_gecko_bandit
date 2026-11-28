"""
Mağara arka duvarının yüksek kısımları için birbirinden farklı parçalar üretir: tek doku ızgara gibi tekrar edince
desen hemen belli oluyordu. Gemini'den gelen panel sayfaları (koyu #0f0e13 zemin üstünde yan yana farklı mağara
manzaraları) panellerine ayrılır, sanat pikseline indirilir, palet mevcut mağara bandına (mg_arka) oturtulur;
koyu zemin saydam olur ve kenarlar bandın üstündeki gibi noktalı geçişle söner. LevelPainter.CaveFill parçaları
rastgele seçip, aynalayıp, kaydırarak dizer.

Girdi : Assets/Sprites/_Gelen/magara_panel_*.png ve ayrıca mevcut bant (mg_arka) ile dolgu (mg_dolgu): bunlar
        karanlık sütunlarından kesilip havuza katılır (çeşit artsın)
Çıktı : Assets/Sprites/Environment/Katman/mg_parca_<nn>.png  (22 px = 1 birim, bandla aynı piksel boyu)

Kullanım (proje kökünden):  python tools/magara_parca_yap.py [--pixel N] [--preview onizleme.png]
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen"
LAYER = ROOT / "Assets" / "Sprites" / "Environment" / "Katman"
BAND = LAYER / "mg_arka.png"
FADE = 10   # kenarda saydama sönen sanat pikseli
DARK = 34   # bundan koyu pikseller zemin sayılır (parlaklık)
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16


def band_palette(colors=12):
    band = Image.open(BAND).convert("RGB")
    band = band.crop((0, band.height // 6, band.width, band.height * 9 // 10))
    pal = band.quantize(colors=colors, method=Image.Quantize.MEDIANCUT).getpalette()[:colors * 3]
    return np.array(pal, dtype=np.int32).reshape(-1, 3)


def panels(rgb):
    """Koyu boşluklarla ayrılmış panellerin sütun aralıkları."""
    lum = rgb.mean(axis=2)
    filled = (lum > DARK).mean(axis=0) > 0.04
    filled = ndimage.binary_closing(filled, iterations=3)  # panel içindeki koyu boşluklar bölmesin, paneller arası boşluk kalsın
    lab, n = ndimage.label(filled)
    out = []
    for i in range(1, n + 1):
        xs = np.nonzero(lab == i)[0]
        if xs.max() - xs.min() > rgb.shape[1] * 0.06:
            out.append((xs.min(), xs.max() + 1))
    return out


PIECE_HEIGHT = 185  # sayfalar farklı çözünürlükte gelir: her panel bu kadar sanat pikseli boya indirilir


def to_piece(rgb, pal, pixel):
    lum = rgb.mean(axis=2)
    rows = np.nonzero((lum > DARK).mean(axis=1) > 0.04)[0]
    rgb = rgb[rows.min():rows.max() + 1]
    pixel = pixel or rgb.shape[0] / PIECE_HEIGHT
    h, w = int(round(rgb.shape[0] / pixel)), int(round(rgb.shape[1] / pixel))
    small = np.asarray(Image.fromarray(rgb.astype(np.uint8)).resize((w, h), Image.BOX)).astype(np.int32)
    idx = ((small[..., None, :] - pal[None, None]) ** 2).sum(axis=3).argmin(axis=2)
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[..., :3] = pal[idx]
    # Saydamlık: koyu zemin + kenardan uzaklıkla noktalı sönme
    ys, xs = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(xs, w - 1 - xs), np.minimum(ys, h - 1 - ys)).astype(np.float32)
    keep = (np.clip(edge / FADE, 0, 1) > BAYER[ys % 4, xs % 4]) & (small.mean(axis=2) > DARK * 0.8)
    out[..., 3] = np.where(keep, 255, 0)
    return out


CUT_SOURCES = [("mg_arka.png", 22, 150), ("mg_dolgu.png", 0, 192)]  # (dosya, satır aralığı): bandın zemini dışarıda
MIN_W, MAX_W = 70, 135


def cuts(img):
    """Parça sınırları: genişlik aralığında en karanlık sütun (kaya oluşumlarının arasındaki boşluk)."""
    lum = img[..., :3].astype(np.float32).mean(axis=(0, 2))
    out, start = [0], 0
    while img.shape[1] - start > MAX_W:
        lo, hi = start + MIN_W, min(start + MAX_W, img.shape[1] - MIN_W)
        if hi <= lo:
            break
        start = lo + int(np.argmin(lum[lo:hi]))
        out.append(start)
    out.append(img.shape[1])
    return list(zip(out[:-1], out[1:]))


def edge_fade(piece):
    h, w = piece.shape[:2]
    ys, xs = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(xs, w - 1 - xs), np.minimum(ys, h - 1 - ys)).astype(np.float32)
    out = piece.copy()
    out[..., 3] = np.where(np.clip(edge / FADE, 0, 1) > BAYER[ys % 4, xs % 4], 255, 0).astype(np.uint8)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--pixel", type=float, default=0.0,
                    help="Gemini'de bir sanat pikselinin boyu; verilmezse panelin boyundan hesaplanır")
    ap.add_argument("--preview")
    args = ap.parse_args()
    pal = band_palette()
    for old in LAYER.glob("mg_parca_*.png"):
        old.unlink()
    pieces = []
    for sheet in sorted(SRC.glob("magara_panel_*.png")):
        rgb = np.asarray(Image.open(sheet).convert("RGB")).astype(np.int32)
        for x0, x1 in panels(rgb):
            pieces.append(to_piece(rgb[:, x0:x1], pal, args.pixel))
    for name, y0, y1 in CUT_SOURCES:
        img = np.asarray(Image.open(LAYER / name).convert("RGBA"))[y0:y1]
        for x0, x1 in cuts(img):
            pieces.append(edge_fade(img[:, x0:x1]))
    for i, p in enumerate(pieces):
        Image.fromarray(p, "RGBA").save(LAYER / f"mg_parca_{i:02d}.png")
    print(f"{len(pieces)} parça: " + ", ".join(f"{p.shape[1]}x{p.shape[0]}" for p in pieces))
    if args.preview and pieces:
        w = sum(p.shape[1] for p in pieces) + 4 * len(pieces)
        sheet = Image.new("RGBA", (w, max(p.shape[0] for p in pieces)), (26, 12, 9, 255))
        x = 0
        for p in pieces:
            sheet.alpha_composite(Image.fromarray(p, "RGBA"), (x, 0))
            x += p.shape[1] + 4
        sheet.save(args.preview)


if __name__ == "__main__":
    main()
