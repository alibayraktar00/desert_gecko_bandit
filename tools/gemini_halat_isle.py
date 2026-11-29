"""
Derin Galeri'nin halat hattı (zipline) için Gemini çıktılarını oyuna hazır sprite'lara çevirir.

Girdi : Assets/Sprites/_Gelen/halat_parcalar_ham.png  (gri zemin, soldan sağa: halat parçası, makara+kanca,
                                                         halat bağlı kazık, asılı fener, iskele tahtası)
        Assets/Sprites/_Gelen/gila_asili_ham.png       (varsa: kuyruğuyla halata asılı Gila, sağa bakar)
Çıktı : Assets/Sprites/Environment/Props/halat_ip.png (yan yana tekrar eden şerit), halat_makara.png,
        halat_kazik.png, halat_fener.png, halat_iskele.png
        Assets/Sprites/Player/Gila/asili/gila_asili_0.png  (64x64 tuval; kuyruk kıvrımının ortası halat noktası,
                                                            ayak çizgisi 48. satır, yani kanca ayaktan 46 px yukarıda
                                                            = Zipline.HookHeight 1.45 birim)

Kullanım (proje kökünden):  python tools/gemini_halat_isle.py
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
GILA_OUT = ROOT / "Assets" / "Sprites" / "Player" / "Gila" / "asili"

# (ad, sanat pikseli genişliği; 32 = 1 birim)
PARTS = [("halat_ip", 48), ("halat_makara", 14), ("halat_kazik", 36), ("halat_fener", 11), ("halat_iskele", 44)]
ROPE_THICK = 4          # halat şeridinin kalınlığı (sanat pikseli)
HOOK_PX = 40            # Zipline.HookHeight * 32 (kuyruk kıvrımı 64'lük tuvale sığsın diye 1.25 birim)
FEET_ROW = 48           # Gila tuvalinde ayak çizgisi (SpriteImportRules.GilaPivot)
# gila_asili_ham.png (1024x1024) içinde: halat bandının altı, kuyruk kıvrımının sütunları, halatın kıvrımdan
# geçtiği satır ve kıvrımın ortası (kaynak pikseli)
ROPE_BAND_BOTTOM = 420
HOOK_SRC_Y = 245
TAIL_SRC_X = 420


def rope_neighbourhood(rope):
    """Halatın kenar pikselleri (gri zemine karışan ara tonlar) da gitsin; turuncu kuyruğa taşmadan."""
    return ndimage.binary_dilation(rope, iterations=2)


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


def make(img, fg, box, width, colors=16, height=None):
    x0, y0, x1, y1 = box
    crop, mask = img[y0:y1, x0:x1], fg[y0:y1, x0:x1]
    # kutuyu ön plana daralt
    ys, xs = np.nonzero(mask)
    crop, mask = crop[ys.min():ys.max() + 1, xs.min():xs.max() + 1], mask[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    scale = crop.shape[1] / width
    h = height or max(3, int(round(crop.shape[0] / scale)))
    sprite = downscale(crop, mask, width, h)
    return snap(sprite, palette_of([sprite], colors))


def rope_tile(sprite):
    """Halat şeridi: tam ROPE_THICK satır, uçlar birbirine dikişsiz bağlansın diye ilk ve son sütun ortalanır."""
    out = sprite.copy()
    out[..., 3] = 255
    return out


def parts():
    img = np.asarray(Image.open(SRC / "halat_parcalar_ham.png").convert("RGB")).astype(np.int32)
    fg, boxes = objects(img)
    if len(boxes) != len(PARTS):
        print(f"uyarı: {len(boxes)} obje bulundu, {len(PARTS)} bekleniyordu")
    for (name, width), b in zip(PARTS, boxes):
        if name == "halat_ip":
            sprite = rope_tile(make(img, fg, b, width, 8, ROPE_THICK))
        else:
            sprite = make(img, fg, b, width)
        Image.fromarray(sprite, "RGBA").save(OUT / f"{name}.png")
        print(f"{name}: {sprite.shape[1]}x{sprite.shape[0]}")
    # Makara kullanılmıyor (kanca Gila'nın kuyruğu); sayfada ikinci obje olduğu için sırada kalır, çıktısı silinir.
    for leftover in OUT.glob("halat_makara.png*"):
        leftover.unlink()


def hanging_gila():
    path = SRC / "gila_asili_ham.png"
    if not path.exists():
        print("gila_asili_ham.png yok, asılı kare atlandı")
        return
    img = np.asarray(Image.open(path).convert("RGB")).astype(np.int32)
    fg = ~background(img)
    # Oyunda gerçek halat var: Gemini'nin çizdiği halat parçası rengiyle (soluk kahve; kuyruğun turuncusundan mavisi
    # yüksek, kırmızısı düşük) silinir. Yalnız halat bandında bakılır: şapka ve bandana da kahve.
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    rope = (r > 100) & (r < 215) & (b > 55) & (r - b < 130)
    rope[ROPE_BAND_BOTTOM:] = False
    fg &= ~rope_neighbourhood(rope)
    lab, n = ndimage.label(fg)
    fg = lab == 1 + int(np.argmax(ndimage.sum(fg, lab, range(1, n + 1))))
    ys, xs = np.nonzero(fg)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    # Ölçek: halatın kuyruktan geçtiği satır kancaya, gövdenin en altı ayak çizgisinin 2 px altına düşsün.
    scale = (y1 - HOOK_SRC_Y) / (HOOK_PX + 2)
    h = int(round((y1 - y0) / scale))
    w = int(round((x1 - x0) / scale))
    sprite = downscale(img[y0:y1, x0:x1], fg[y0:y1, x0:x1], w, h)
    sprite = snap(sprite, palette_of([sprite], 24))
    canvas = np.zeros((64, 64, 4), dtype=np.uint8)
    hook_row = FEET_ROW - HOOK_PX
    top = hook_row - int(round((HOOK_SRC_Y - y0) / scale))
    # Kuyruk kıvrımı (kanca) tuvalin ortasında: oyuncunun pivotu ile halat noktası aynı dikeyde.
    left = 32 - int(round((TAIL_SRC_X - x0) / scale))
    for yy in range(h):
        for xx in range(w):
            cy, cx = top + yy, left + xx
            if 0 <= cy < 64 and 0 <= cx < 64 and sprite[yy, xx, 3]:
                canvas[cy, cx] = sprite[yy, xx]
    GILA_OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(canvas, "RGBA").save(GILA_OUT / "gila_asili_0.png")
    print(f"gila_asili_0: {w}x{h} -> 64x64 (tepe satırı {top})")


VALVE_BODY_H = 48       # dikey boru + vana gövdesi boyu (sanat pikseli; 1.5 birim: iki vana üst üste tek boru olur)
VALVE_STEM_CUT = 350    # vana_cark_ham.png: bu x'in solu yandan görünen sap ve çark (kesilir, çark önden takılır)


def valve():
    """Dikey borudaki vana: gövde (boru + şişkin vana gövdesi) ve önden bakan kırmızı çark ayrı görseller.
    Oyunda çark gövdenin ortasına oturur ve dille çevrilince kendi merkezinde döner."""
    path = SRC / "vana_cark_ham.png"
    if not path.exists():
        return
    img = np.asarray(Image.open(path).convert("RGB")).astype(np.int32)
    fg, boxes = objects(img)
    body_box = min(boxes, key=lambda b: b[0])
    wheel_box = max(boxes, key=lambda b: b[0])
    x0, y0, x1, y1 = body_box
    body_fg = fg.copy()
    body_fg[:, :VALVE_STEM_CUT] = False
    ys, xs = np.nonzero(body_fg[y0:y1, x0:x1])
    bx0, bx1, by0, by1 = x0 + xs.min(), x0 + xs.max() + 1, y0 + ys.min(), y0 + ys.max() + 1
    scale = (by1 - by0) / VALVE_BODY_H
    body = downscale(img[by0:by1, bx0:bx1], body_fg[by0:by1, bx0:bx1], int(round((bx1 - bx0) / scale)), VALVE_BODY_H)
    body = snap(body, palette_of([body], 16))
    Image.fromarray(body, "RGBA").save(OUT / "vana_govde.png")
    # Vana gövdesinin şişkin ortası (çarkın oturacağı yer): en geniş satırların ortası, alttan oran
    widths = (body[..., 3] > 0).sum(axis=1)
    wide = np.nonzero(widths >= widths.max() - 1)[0]
    mid = (wide.min() + wide.max()) / 2
    print(f"vana_govde: {body.shape[1]}x{body.shape[0]}, şişkin orta alttan {(body.shape[0] - mid) / body.shape[0]:.2f}")
    wx0, wy0, wx1, wy1 = wheel_box
    wheel = downscale(img[wy0:wy1, wx0:wx1], fg[wy0:wy1, wx0:wx1], int(round((wx1 - wx0) / scale)),
                      int(round((wy1 - wy0) / scale)))
    wheel = snap(wheel, palette_of([wheel], 10))
    Image.fromarray(wheel, "RGBA").save(OUT / "vana_dumen.png")
    print(f"vana_dumen: {wheel.shape[1]}x{wheel.shape[0]}")


# vana_parcalar_ham.png sırası: gemi dümeni (kullanılmaz), duvar yuvası (kullanılmaz), basınç göstergesi, kapı kasası
VALVE_SHEET = [(None, 0), (None, 0), ("vana_gosterge", 14), ("labirent_kapi", 52)]


def valve_sheet():
    path = SRC / "vana_parcalar_ham.png"
    if not path.exists():
        return
    img = np.asarray(Image.open(path).convert("RGB")).astype(np.int32)
    fg, boxes = objects(img)
    if len(boxes) != len(VALVE_SHEET):
        print(f"uyarı: vana sayfasında {len(boxes)} obje, {len(VALVE_SHEET)} bekleniyordu")
    for (name, width), b in zip(VALVE_SHEET, boxes):
        if name is None:
            continue
        sprite = make(img, fg, b, width)
        Image.fromarray(sprite, "RGBA").save(OUT / f"{name}.png")
        print(f"{name}: {sprite.shape[1]}x{sprite.shape[0]}")


def trapdoor():
    """Yerdeki labirent kapağı: yandan düz 2D, solda menteşe, sağda halka (LevelPainter.TrapDoor aynalar)."""
    path = SRC / "yer_kapak_ham.png"
    if not path.exists():
        return
    img = np.asarray(Image.open(path).convert("RGB")).astype(np.int32)
    fg, boxes = objects(img)
    box = max(boxes, key=lambda b: (b[2] - b[0]) * (b[3] - b[1]))
    sprite = make(img, fg, box, 68, 12)
    Image.fromarray(sprite, "RGBA").save(OUT / "yer_kapak.png")
    print(f"yer_kapak: {sprite.shape[1]}x{sprite.shape[0]}")


if __name__ == "__main__":
    parts()
    hanging_gila()
    valve()
    valve_sheet()
    trapdoor()
