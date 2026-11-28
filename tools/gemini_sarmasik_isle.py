"""
Maden Şaftı'nın iniş bacasındaki dikensiz sarmaşık örtüsünü Gemini çıktısından oyuna hazır, dikey tekrar eden
bir şeride çevirir.

Girdi : Assets/Sprites/_Gelen/sarmasik_ortu_ham.png  (düz gri zemin üstünde yan yana dikey sarmaşık örtüleri;
        sol kenar düz, duvara yapışık)
Çıktı : Assets/Sprites/Environment/Katman/sarmasik_ortu.png  (LevelPainter.WallIvy / SecretVines, Tiled çizim)

Ne yapar: zemini atar, en dolu örtüyü seçer, sanat pikseline indirir (Gemini'nin piksel ızgarası), paleti sadeleştirir
ve üst/alt kenarı tekrar edince dikiş görünmeyecek biçimde üst üste bindirerek kırpar.

Kullanım (proje kökünden):
  python tools/gemini_sarmasik_isle.py --index 0 --pixel 6
  python tools/gemini_sarmasik_isle.py --index 1 --pixel 6 --out sarmasik_ortu_2.png --split 42
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import background, downscale, palette_of, snap  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen" / "sarmasik_ortu_ham.png"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Katman" / "sarmasik_ortu.png"

PIXEL = 7.0     # Gemini görselinde bir sanat pikselinin boyu (kaynak px); --pixel ile değişir
PALETTE = 16
SEAM = 10       # üst/alt birleşimde yumuşatılan satır sayısı


def pieces(fg):
    """Ön plan sütun gruplarını (x0, x1) olarak döndürür, soldan sağa."""
    occupied = fg.mean(axis=0) > 0.02
    runs, start = [], None
    for x in range(len(occupied) + 1):
        if x < len(occupied) and occupied[x]:
            start = x if start is None else start
        elif start is not None:
            if runs and start - runs[-1][1] < 6:
                runs[-1] = (runs[-1][0], x)
            else:
                runs.append((start, x))
            start = None
    return [r for r in runs if r[1] - r[0] > 30]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--index", type=int, default=0, help="soldan kaçıncı örtü")
    ap.add_argument("--pixel", type=float, default=PIXEL)
    ap.add_argument("--out", default=OUT.name, help="Katman klasöründeki çıktı adı")
    ap.add_argument("--split", type=int, default=0,
                    help="bu sütundan sağı gövdeden ayrılır; sağdaki her sülük ayrı görsel olur (<out>_sus_<n>.png)")
    ap.add_argument("--preview")
    args = ap.parse_args()

    img = np.asarray(Image.open(SRC).convert("RGB")).astype(np.int32)
    fg = ~background(img)
    runs = pieces(fg)
    if not runs:
        raise SystemExit("örtü bulunamadı")
    x0, x1 = runs[min(args.index, len(runs) - 1)]
    rows = np.nonzero(fg[:, x0:x1].mean(axis=1) > 0.05)[0]
    y0, y1 = rows.min(), rows.max() + 1
    crop, mask = img[y0:y1, x0:x1], fg[y0:y1, x0:x1]

    width = int(round((x1 - x0) / args.pixel))
    height = int(round((y1 - y0) / args.pixel))
    sprite = downscale(crop, mask, width, height)
    sprite = snap(sprite, palette_of([sprite], PALETTE))

    # Tek başına kalan kırıntıları at.
    lab, n = ndimage.label(sprite[..., 3] > 0)
    if n > 1:
        sizes = ndimage.sum(np.ones_like(lab), lab, index=np.arange(1, n + 1))
        for k in range(1, n + 1):
            if sizes[k - 1] < 4:
                sprite[lab == k] = 0

    # Dikiş: alttaki SEAM satır, üstteki SEAM satırın üstüne bindirilir (alt satırın dolu pikselleri üste yazılır);
    # sonra alttaki satırlar kesilir. Böylece son satırın devamı ilk satır olur.
    top = sprite[:SEAM].copy()
    bottom = sprite[-SEAM:]
    for i in range(SEAM):
        keep_bottom = (bottom[i, :, 3] > 0) & (np.random.default_rng(i).random(width) < (SEAM - i) / SEAM)
        top[i][keep_bottom] = bottom[i][keep_bottom]
    sprite = np.concatenate([top, sprite[SEAM:-SEAM]])

    out = OUT.parent / args.out
    if args.split:
        # Sülükler gövdeyle birlikte tekrar edince hep aynı yerde çıkıyordu: ayrı görsel olurlar, oyunda rastgele
        # yüksekliklere serpiştirilir (LevelPainter.IvyColumn). Her sülüğün sol kenarı kesim çizgisidir.
        right = sprite[:, args.split:]
        lab, n = ndimage.label(right[..., 3] > 0, structure=np.ones((3, 3)))
        stem = out.stem
        for old in out.parent.glob(f"{stem}_sus_*.png"):
            old.unlink()
        k = 0
        for i in range(1, n + 1):
            ys, xs = np.nonzero(lab == i)
            if len(ys) < 12 or xs.max() < 6:  # gövdenin kenarındaki kırıntılar
                continue
            piece = np.zeros((ys.max() - ys.min() + 1, xs.max() + 1, 4), dtype=np.uint8)
            m = lab[ys.min():ys.max() + 1, :xs.max() + 1] == i
            piece[m] = right[ys.min():ys.max() + 1, :xs.max() + 1][m]
            Image.fromarray(piece, "RGBA").save(out.parent / f"{stem}_sus_{k}.png")
            print(f"  sülük {k}: {piece.shape[1]}x{piece.shape[0]}")
            k += 1
        sprite = sprite[:, :args.split].copy()
        width = args.split
    out.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sprite, "RGBA").save(out)
    print(f"{out.relative_to(ROOT)}: {sprite.shape[1]}x{sprite.shape[0]} (örtü {len(runs)} içinden {args.index})")
    if args.preview:
        tiled = np.concatenate([sprite] * 3)
        bg = np.zeros((tiled.shape[0], width * 3, 4), dtype=np.uint8)
        bg[..., :3] = (60, 34, 24)
        bg[..., 3] = 255
        a = tiled[..., 3:4] / 255.0
        bg[:, :width, :3] = (tiled[..., :3] * a + bg[:, :width, :3] * (1 - a)).astype(np.uint8)
        Image.fromarray(bg).resize((bg.shape[1] * 4, bg.shape[0] * 4), Image.NEAREST).save(args.preview)


if __name__ == "__main__":
    main()
