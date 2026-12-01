"""
Level 1 Harabe Banka görsellerini (Gemini, düz gri #808080 zemin) oyun sprite'larına çevirir.

Kaynaklar Assets/Sprites/_Gelen/banka_*.png (1376x768). Her sayfadaki nesneler kendiliğinden bulunur: kenardan
ulaşılan gri zemin atılır, kalan bağlı parçalar nesnedir. Nesneler okuma sırasıyla (satır satır, soldan sağa)
numaralanır; NAMES bu sırayla ad verir. Macenta (#FF00FF: duvar deliği, açık kapının boşluğu) şeffaf olur.
Her sayfa kendi oranıyla küçültülür (SCALE: kaynakta bir oyun pikselinin kaç piksel olduğu) — yapı parçaları
Gila'ya göre ölçülendi: kat arası 4.25 birim, iç duvar paneli ~3.3 birim yüksek.

Kullanım (proje kökünden):
  python tools/gemini_banka_isle.py --list            nesnelerin sırasını ve kutularını yazar
  python tools/gemini_banka_isle.py [--preview p.png]  sprite'ları Props klasörüne yazar (banka_ öneki)
Gereken paketler: pillow, numpy, scipy
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SOURCE_DIR = ROOT / "Assets" / "Sprites" / "_Gelen"
PROPS = ROOT / "Assets" / "Sprites" / "Environment" / "Props"

# sayfa: (varsayılan oran, [ad, ...] okuma sırasıyla; None = atla)
SHEETS = {
    "banka_duvar": (3.0, ["duvar_pencere", "duvar_kirik_pencere", "duvar_delik",
                          "duvar_patron", "duvar_patron_yirtik", "duvar_cati"]),
    "banka_yapi": (3.0, [None, None, None,
                         "sutun", "sutun_catlak", "dis_duvar", "sarkan_tahta", "dusen_kiris",
                         "korniz", "merdiven_kirik", "merdiven", "moloz_kucuk", "moloz_orta", "moloz_buyuk"]),
    # Tablolar birbirine çok yakın: bu sayfada parçalar daha az genişletilerek ayrılır (DILATE)
    "banka_patron": (3.0, ["masa", "koltuk", "tablo_banker", "tablo_at", "tablo_mesa", "tablo_egri", "saat",
                           "kitaplik", "dolap", "devrik_sandalye", "avize", "avize_2", "kagitlar_yerde", None, None,
                           "kasa_kapali", None, "kasa_acik"]),
    "banka_lobi": (3.0, ["gise", "bank", "devrik_masa", "tukuruk", "lamba_asili", "arsiv", "kagit_yigini",
                         "para_dagilmis", "para_cuvali", "para_torba", "not_masa", "not_yerde", "anahtar",
                         "asma_kilit", "dinamit_sandik"]),
    "banka_kapi": (3.0, ["giris_acik", "giris_cokmus", "kacis_kapali", "kacis_acik", "cati", "cati_kirik"]),
    "banka_cevre": (3.0, ["iskelet_yatan", "iskelet_oturan", "kafatasi_yigin", "at_iskelet", "inek_kafatasi",
                          "posta_arabasi", "el_arabasi", "teker", "sandik_yigini", "varil",
                          "varil_kirik", "direk", "yalak", "komur_enkaz"]),
    "banka_doseme": (3.0, ["doseme", "doseme_kirik_sag", "doseme_kirik_sol", "cati_dosemesi", "pervaz"]),
}
# Ad başına özel oran (büyük çizilen nesneler küçültülür)
SCALE = {
    "kasa_kapali": 4.2, "kasa_acik": 4.2,
    "masa": 3.4, "koltuk": 3.6, "kitaplik": 3.6, "gise": 3.4, "arsiv": 3.6,
    "anahtar": 4.0, "asma_kilit": 4.5, "not_yerde": 4.0,
    "posta_arabasi": 3.2, "giris_acik": 2.7, "giris_cokmus": 2.7, "kacis_kapali": 2.6, "kacis_acik": 2.6,
    "cati": 2.4, "cati_kirik": 2.4,
    # Paneller ve sütunlar kat yüksekliği (4.25 birim = 136 piksel) kadar; döşeme ~1 birim kalın
    "duvar_pencere": 2.6, "duvar_kirik_pencere": 2.6, "duvar_delik": 2.6, "duvar_patron": 2.6,
    "duvar_patron_yirtik": 2.6, "duvar_cati": 2.6, "sutun": 2.6, "sutun_catlak": 2.6,
    "doseme": 4.3, "doseme_kirik_sag": 4.3, "doseme_kirik_sol": 4.3, "korniz": 3.0,
}
# Paneller ve döşemeler çerçevesiz kesilir: kenardaki siyah çizgi atılır, yan yana dikişsiz dizilsin.
INSET = {"duvar_pencere": 9, "duvar_kirik_pencere": 9, "duvar_delik": 9, "duvar_patron": 9,
         "duvar_patron_yirtik": 9, "duvar_cati": 9}
DILATE = {"banka_patron": 1}
MIN_AREA = 900  # kaynak pikseli; bundan küçük parçalar (taş kırıntısı) en yakın nesneye katılır


def load(name):
    return np.array(Image.open(SOURCE_DIR / f"{name}.png").convert("RGB")).astype(np.int32)


def background(rgb):
    """Kenardan ulaşılan gri zemin."""
    border = np.concatenate([rgb[:4].reshape(-1, 3), rgb[-4:].reshape(-1, 3), rgb[:, :4].reshape(-1, 3), rgb[:, -4:].reshape(-1, 3)])
    bg = np.median(border, axis=0)
    near = np.abs(rgb - bg).sum(2) < 30
    lab, _ = ndimage.label(near)
    edge = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    return np.isin(lab, list(edge))


def objects(rgb, dilate=4):
    fg = ~background(rgb)
    fg = ndimage.binary_opening(fg, iterations=1)
    # Yakın parçalar (asılı ipler, kırıntılar) tek nesne: hafif genişletilmiş maskeyle etiketle
    lab, n = ndimage.label(ndimage.binary_dilation(fg, iterations=dilate))
    boxes = []
    for i, sl in enumerate(ndimage.find_objects(lab), 1):
        area = int((fg[sl] & (lab[sl] == i)).sum())
        if area < MIN_AREA:
            continue
        boxes.append((sl[1].start, sl[0].start, sl[1].stop, sl[0].stop, i))
    # okuma sırası: tepe noktaları birbirine yakın olanlar aynı satır
    boxes.sort(key=lambda b: (b[1] + b[3]) / 2)
    rows, cur = [], []
    for b in boxes:
        if cur and (b[1] + b[3]) / 2 > max(c[3] for c in cur) - 10:
            rows.append(cur)
            cur = []
        cur.append(b)
    if cur:
        rows.append(cur)
    ordered = [b for r in rows for b in sorted(r, key=lambda b: b[0])]
    return ordered, lab, fg


def shrink(rgb, mask, scale):
    h, w = int(rgb.shape[0] / scale), int(rgb.shape[1] / scale)
    out = np.zeros((h, w, 4), dtype=np.uint8)
    for y in range(h):
        y0, y1 = int(round(y * scale)), max(int(round((y + 1) * scale)), int(round(y * scale)) + 1)
        for x in range(w):
            x0, x1 = int(round(x * scale)), max(int(round((x + 1) * scale)), int(round(x * scale)) + 1)
            m = mask[y0:y1, x0:x1]
            if m.mean() < 0.5:
                continue
            out[y, x, :3] = np.median(rgb[y0:y1, x0:x1][m], axis=0)
            out[y, x, 3] = 255
    return out


def magenta(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    # Kenardaki yumuşak geçiş (pembe sızıntı) da atılsın: eşik geniş, maske 2 piksel büyütülür
    m = (r > 120) & (b > 120) & (r - g > 70) & (b - g > 70)
    return ndimage.binary_dilation(m, iterations=3)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--preview")
    args = ap.parse_args()
    made = []
    for sheet, (base, names) in SHEETS.items():
        rgb = load(sheet)
        boxes, lab, fg = objects(rgb, DILATE.get(sheet, 4))
        if args.list:
            print(f"{sheet}: {len(boxes)} nesne, {len(names)} ad")
            for k, (x0, y0, x1, y1, _) in enumerate(boxes):
                print(f"  {k:2d} {str(names[k] if k < len(names) else '?'):22s} x{x0}-{x1} y{y0}-{y1}")
            continue
        for k, (x0, y0, x1, y1, i) in enumerate(boxes):
            name = names[k] if k < len(names) else None
            if name is None:
                continue
            inset = INSET.get(name, 0)
            x0, y0, x1, y1 = x0 + inset, y0 + inset, x1 - inset, y1 - inset
            crop = rgb[y0:y1, x0:x1]
            mask = (lab[y0:y1, x0:x1] == i) & fg[y0:y1, x0:x1]
            if inset:
                mask[:] = True  # panel: dikdörtgenin tamamı
            mask &= ~magenta(crop)
            mask = ndimage.binary_fill_holes(mask) & ~magenta(crop) if not inset else mask
            out = shrink(crop, mask, SCALE.get(name, base))
            ys, xs = np.nonzero(out[..., 3])
            if len(ys) == 0:
                continue
            out = out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            path = PROPS / f"banka_{name}.png"
            Image.fromarray(out).save(path)
            made.append(path)
            print(f"banka_{name}: {out.shape[1]}x{out.shape[0]}")
    if args.preview and made:
        tiles = [Image.open(p).convert("RGBA") for p in made]
        cols, pad = 8, 6
        cw = max(t.width for t in tiles) + pad
        ch = max(t.height for t in tiles) + pad
        rows = (len(tiles) + cols - 1) // cols
        sheet = Image.new("RGBA", (cols * cw, rows * ch), (150, 120, 90, 255))
        for n, t in enumerate(tiles):
            sheet.alpha_composite(t, ((n % cols) * cw, (n // cols) * ch + ch - pad - t.height))
        sheet.save(args.preview)


if __name__ == "__main__":
    main()
