"""
Maden Şaftı'nın elektriği kesik asansörü ve bilmecesi için Gemini çıktılarını oyuna hazır sprite'lara çevirir.

Girdi : Assets/Sprites/_Gelen/asansor_kafes_ham.png     (düz yan görünüş kafes, tepesinde sönük lamba, içinde kol)
        Assets/Sprites/_Gelen/asansor_parcalar_ham.png  (soldan sağa: kırmızı, yeşil, sönük lamba; yukarı ve aşağı
                                                          şalter; yerde buruşuk not)
Çıktı : Assets/Sprites/Environment/Props/asansor_kafes.png, asansor_lamba_{kirmizi,yesil,sonuk}.png,
        salter_yukari.png, salter_asagi.png, not_kagit.png

        Assets/Sprites/_Gelen/not_sayfa_ham.png         (not ekranının büyük eski kâğıdı) -> not_sayfa.png

Kafesin tepesindeki lambanın ve içindeki kolun yeri (sprite'ın alt ortasından piksel) ekrana yazılır;
LevelPainter.PowerLift bu değerleri kullanır (AsansorLamba, AsansorKol).

Kullanım (proje kökünden):  python tools/gemini_asansor_isle.py
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import background, downscale, palette_of, snap  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "_Gelen"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Props"

CAGE_WIDTH = 56  # sanat pikseli (32 = 1 birim)
PARTS = [("asansor_lamba_kirmizi", 12), ("asansor_lamba_yesil", 12), ("asansor_lamba_sonuk", 12),
         ("salter_yukari", 18), ("salter_asagi", 18), ("not_kagit", 22)]


def objects(img):
    fg = ~background(img)
    lab, n = ndimage.label(ndimage.binary_dilation(fg, iterations=10))
    boxes = []
    for sl in ndimage.find_objects(lab):
        if sl is None:
            continue
        ys, xs = sl
        if (ys.stop - ys.start) * (xs.stop - xs.start) < 400:
            continue
        boxes.append((xs.start, ys.start, xs.stop, ys.stop))
    return fg, sorted(boxes)


def make(img, fg, box, width, colors=20):
    x0, y0, x1, y1 = box
    crop, mask = img[y0:y1, x0:x1], fg[y0:y1, x0:x1]
    scale = (x1 - x0) / width
    height = max(4, int(round((y1 - y0) / scale)))
    sprite = downscale(crop, mask, width, height)
    return snap(sprite, palette_of([sprite], colors)), scale


# Kafesin içindeki kol (sağ çubuğun solunda): kafesten silinip ayrı görsel olur ki şalter gibi inebilsin.
# Kutu kafes görselinde (x0, y0, x1, y1), alt kenarı kolun mafsalı.
LEVER_BOX = (41, 52, 48, 71)


def cage_lever(cage):
    """Kolu kafesten keser. Kare: mafsal ortada; yukarı karede kol üst yarıda, aşağı karede aynalanmış alt yarıda."""
    x0, y0, x1, y1 = LEVER_BOX
    lever = cage[y0:y1, x0:x1].copy()
    cage[y0:y1, x0:x1] = 0
    lh, lw = lever.shape[:2]
    up = np.zeros((lh * 2, lw, 4), dtype=np.uint8)
    up[:lh] = lever
    down = np.zeros_like(up)
    down[lh:] = lever[::-1]
    Image.fromarray(up, "RGBA").save(OUT / "asansor_kol_yukari.png")
    Image.fromarray(down, "RGBA").save(OUT / "asansor_kol_asagi.png")
    h, w = cage.shape[:2]
    print(f"asansor_kol: {lw}x{lh * 2}, kare alt ortası kafesin alt ortasından px: "
          f"{(x0 + x1) / 2 - w / 2:.1f}, {h - y1 - lh:.1f}")


def main():
    cage_img = np.asarray(Image.open(SRC / "asansor_kafes_ham.png").convert("RGB")).astype(np.int32)
    fg, boxes = objects(cage_img)
    box = max(boxes, key=lambda b: (b[2] - b[0]) * (b[3] - b[1]))
    cage, scale = make(cage_img, fg, box, CAGE_WIDTH, 24)
    h, w = cage.shape[:2]
    cage_lever(cage)
    Image.fromarray(cage, "RGBA").save(OUT / "asansor_kafes.png")
    print(f"asansor_kafes: {w}x{h}")

    # Tepedeki sönük lamba: üst kirişin üstünde, sağ yarıdaki leke. Yanan lamba tam bu kutunun üstüne biner:
    # kutunun alt ortası (kirişin üstü) ve merkezi yazılır.
    opaque = cage[..., 3] > 0
    rows = np.nonzero(opaque.mean(axis=1) > 0.8)[0]
    beam_top = rows.min() if len(rows) else h // 4
    above = opaque.copy()
    above[beam_top:] = False
    above[:, :w // 2 + 4] = False
    above = ndimage.binary_opening(above)  # kancanın ince zincirini ayır
    lab, n = ndimage.label(above)
    if n:
        k = 1 + int(np.argmax(ndimage.sum(above, lab, range(1, n + 1))))
        ys, xs = np.nonzero(lab == k)
        top, bottom = ys.min(), ys.max() + 1
        upper = ys < top + 6  # alt kısmı kancanın koluna karışıyor: genişlik üst yarıdan ölçülür
        cx = (xs[upper].min() + xs[upper].max() + 1) / 2
        print(f"AsansorLamba merkezi (alt ortadan px): {cx - w / 2:.1f}, {h - (top + bottom) / 2:.1f}"
              f"  alt kenarı: {h - bottom}")
    # Taban: alttan yukarı ilk tam dolu satırın üstü
    full = np.nonzero(opaque.mean(axis=1) > 0.8)[0]
    floor_top = full.max() if len(full) else h - 1
    for y in range(full.max(), 0, -1):
        if opaque[y].mean() < 0.8:
            floor_top = y + 1
            break
    print(f"Taban yüzeyi (tepeden px): {floor_top}  kiriş üstü: {beam_top}")

    parts_img = np.asarray(Image.open(SRC / "asansor_parcalar_ham.png").convert("RGB")).astype(np.int32)
    fg, boxes = objects(parts_img)
    if len(boxes) != len(PARTS):
        print(f"uyarı: {len(boxes)} obje bulundu, {len(PARTS)} bekleniyordu")
    for (name, width), b in zip(PARTS, boxes):
        sprite, _ = make(parts_img, fg, b, width, 16)
        Image.fromarray(sprite, "RGBA").save(OUT / f"{name}.png")
        print(f"{name}: {sprite.shape[1]}x{sprite.shape[0]}")
    note_page()


def note_page():
    """Not ekranındaki büyük kâğıt (NotePickup): kenarları yırtık, ortası boş."""
    path = SRC / "not_sayfa_ham.png"
    if not path.exists():
        return
    img = np.asarray(Image.open(path).convert("RGB")).astype(np.int32)
    fg, boxes = objects(img)
    box = max(boxes, key=lambda b: (b[2] - b[0]) * (b[3] - b[1]))
    sprite, _ = make(img, fg, box, PAGE_WIDTH, 20)
    Image.fromarray(sprite, "RGBA").save(OUT / "not_sayfa.png")
    print(f"not_sayfa: {sprite.shape[1]}x{sprite.shape[0]}")


PAGE_WIDTH = 120  # ekranda büyütülür; Gemini ızgarasına yakın kalsın


if __name__ == "__main__":
    main()
