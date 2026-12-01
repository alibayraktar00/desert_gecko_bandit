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
    "banka_doseme": (3.0, [None, None, None, "cati_dosemesi", "pervaz"]),
    # Düz 2D döşeme (üst yüzü görünmez): eski perspektifli döşemenin yerine
    # Düz 2D kapılar ve duvar dokusu: giriş ve kaçış kapısı yandan ince (kapalı), açılınca kanat önden görünür
    "banka2d_kapi": (3.0, ["duvar_tas", None, None, "giris_kanat", "kacis_kenar", "kacis_kanat"]),
    # Düz 2D eşyalar: eski perspektifli bank, dinamit sandığı, devrik masa, yazı masası, sandıklar, dolap, varil yerine
    "banka2d_esya": (3.0, ["bank", "dinamit_sandik", None, "devrik_masa", "not_masa", "sandik_yigini", "sandik_kirik",
                           "dolap", "varil", "komur_enkaz"]),
    # Düz 2D: patron koltuğu, devrik sandalye, teker (sayfanın geri kalanı banka2d_esya3'te yandan yeniden çizildi)
    "banka2d_esya2": (3.0, [None, None, None, None, None, "teker", None, None, None]),
    # Tam yan profil: patron koltuğu, devrik sandalye, dolu ve boş dinamit sandığı, yazı masası (bank açılı çıktı: atlanır)
    "banka2d_esya4": (3.0, ["koltuk", "devrik_sandalye", "dinamit_sandik", "dinamit_bos", None, "not_masa"]),
    # Tam yan profil (kamera yer hizasında): el arabası, yalak, kırık merdiven, kâğıt yığını, yerdeki kâğıtlar, para
    "banka2d_esya3": (3.0, ["el_arabasi", "yalak", None, "kagit_yigini", "kagitlar_yerde", "para_dagilmis"]),
    # Kapı sistemi ve dış duvar: kırık giriş kapısı, kapı çerçevesi, tahta enkazı, zincirli kilit, köşe taşı, kaide
    "banka2d_kapi2": (3.0, ["kirik_kapi", "kapi_cercevesi", "enkaz_tahta", "asma_kilit_zincir", None, "kaide"]),
    # Çatı: kiremit şeridi (yan yana tekrar), mahya, baca, çatı penceresi, korniş başlığı (kemer ayaklı), saçak ucu
    "banka2d_cati": (3.0, ["cati_kiremit", "cati_mahya", "baca", "cati_penceresi", "korniz_ucu", "sacak_ucu"]),
    "banka2d_doseme": (3.0, ["doseme", "doseme_kirik_sag", "doseme_kirik_sol", None, None]),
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
    "korniz": 3.0,
    "bank": 4.0, "dinamit_sandik": 5.0, "devrik_masa": 5.0, "not_masa": 4.1, "sandik_kirik": 3.0,
    "dolap": 3.4, "varil": 3.5, "komur_enkaz": 3.6,
    "koltuk": 5.5, "devrik_sandalye": 5.2, "teker": 3.6, "dinamit_bos": 5.0,
    "el_arabasi": 3.3, "yalak": 4.2, "kagitlar_yerde": 3.5, "para_dagilmis": 3.6,
    "duvar_tas": 3.8,
    "cati_kiremit": 6.0, "cati_mahya": 4.0, "baca": 3.75, "cati_penceresi": 4.4, "korniz_ucu": 5.5, "sacak_ucu": 6.5,
    "kirik_kapi": 3.4, "kapi_cercevesi": 3.4, "enkaz_tahta": 4.6, "asma_kilit_zincir": 6.5, "kaide": 5.6,
    # banka2d_esya4 ölçüleri (önceki sayfadaki aynı adların yerine geçer; sözlükte sonraki değer geçerli) "giris_kanat": 3.0, "kacis_kenar": 3.5, "kacis_kanat": 3.6,
}
# Paneller ve döşemeler çerçevesiz kesilir: kenardaki siyah çizgi atılır, yan yana dikişsiz dizilsin.
INSET = {"duvar_pencere": 9, "duvar_kirik_pencere": 9, "duvar_delik": 9, "duvar_patron": 9,
         "duvar_patron_yirtik": 9, "duvar_cati": 9, "duvar_tas": 4}
DILATE = {"banka_patron": 1}
# Yan yana tekrar eden şeritlerin uçlarındaki siyah çerçeve kesilir (kaynak pikseli): dikiş görünmesin
HCROP = {"doseme": 8, "korniz": 60, "cati_kiremit": 6, "cati_mahya": 6}
# İçi gri zeminle aynı renkte kalan kapalı boşluklar (posta arabasının pencereleri) şeffaf olur: arkasındaki ateş görünsün
HOLES = {"posta_arabasi": 40, "bank": 22, "devrik_sandalye": 22}  # ad: zemin grisine renk uzaklığı eşiği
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


def extras():
    """Elle kesilen parçalar: BANK tabelası (kemerli duvarın üstünden) ve zincirsiz ince giriş kapısı."""
    made = []
    rgb = load("banka2d_kapi")
    x0, y0, x1, y1 = 606, 70, 772, 136  # tabela tahtası
    out = shrink(rgb[y0:y1, x0:x1], np.ones((y1 - y0, x1 - x0), bool), 3.0)
    path = PROPS / "banka_tabela_bank.png"
    Image.fromarray(out).save(path)
    made.append(path)
    # Giriş kapısı yandan (kapalı): kaçış kapısının ince tahtası, zincir ve kilit olmadan. Tahtanın sütunu üst
    # satırlardan bulunur, zincirin kapladığı satırlar tahtanın sağlam bir satırıyla doldurulur.
    edge = np.array(Image.open(PROPS / "banka_kacis_kenar.png").convert("RGBA"))
    top = edge[:12]
    cols = np.nonzero((top[..., 3] > 0).mean(0) > 0.8)[0]
    c0, c1 = cols.min(), cols.max() + 1
    plank = edge[:, c0:c1].copy()
    ref = plank[4:12]
    wood = np.median(ref[..., :3].reshape(-1, 3), axis=0)
    for y in range(plank.shape[0]):
        row = plank[y]
        bad = (row[..., 3] == 0).any() or np.abs(row[..., :3].astype(int) - wood).sum(1).mean() > 90
        if bad:
            plank[y] = ref[y % len(ref)]
    path = PROPS / "banka_giris_kenar.png"
    Image.fromarray(plank).save(path)
    made.append(path)
    # Kırık döşeme uçları (Gemini çizimi) döşemeye birebir bağlansın: sağlam taraftaki şeridin boyu döşemenin
    # boyuna eşitlenir, şeridin üstünden yukarı taşan kıymık kesilir (üstleri aynı hizada), yalnız kırık ucun
    # yakını kalır (sağlam kısmı döşemenin kendisi çizer). Sağlam taraf düz kesilir: döşemenin bittiği yere oturur.
    floor_h = Image.open(PROPS / "banka_doseme.png").size[1]
    for name, broken_right in (("doseme_kirik_sag", True), ("doseme_kirik_sol", False)):
        im = np.array(Image.open(PROPS / f"banka_{name}.png").convert("RGBA"))
        col = 3 if broken_right else im.shape[1] - 4  # sağlam uçtaki sütun
        rows = np.nonzero(im[:, col, 3])[0]
        strip_top, strip_h = rows.min(), rows.max() - rows.min() + 1
        k = floor_h / strip_h
        pil = Image.fromarray(im).resize((max(1, round(im.shape[1] * k)), max(1, round(im.shape[0] * k))), Image.NEAREST)
        im = np.array(pil)
        strip_top = round(strip_top * k)
        im = im[strip_top:]
        # Bantlar (tahta sırası, ayırıcı çizgi, kiriş, süsleme, alt çizgi) döşemedekiyle aynı satırlara gelsin:
        # parçanın satırları döşemenin bant sınırlarına göre parça parça doğrusal eşlenir. Sınırlar iki görselin
        # satır parlaklığından ölçüldü (25 satırlık şerit): kırık parça -> döşeme
        piece_rows = [0, 5, 16, 20, 21, floor_h - 1]
        floor_rows = [0, 7, 13, 19, 20, floor_h - 1]
        remapped = im.copy()
        for y in range(min(floor_h, im.shape[0])):
            remapped[y] = im[int(round(np.interp(y, floor_rows, piece_rows)))]
        im = remapped
        # Renkler döşemenin kendisi: şeridin içi doğrudan döşemenin dokusuyla doldurulur (aynı satır, yatayda
        # devam eden doku). Gemini çiziminden yalnız kırık ucun şekli, kırık kenarın koyu çizgisi ve alttan
        # sarkan kıymıklar kalır.
        floor_px = np.array(Image.open(PROPS / "banka_doseme.png").convert("RGBA"))
        fw = floor_px.shape[1]
        alpha = im[..., 3] > 0
        out = im.copy()
        outline = np.array([0x2A, 0x1C, 0x14, 0xFF], np.uint8)
        for y in range(min(floor_h, im.shape[0])):
            xs = np.nonzero(alpha[y])[0]
            tip = (xs.max() if broken_right else xs.min()) if len(xs) else -1
            for x in range(im.shape[1]):
                if not alpha[y, x]:
                    continue
                if x == tip:
                    out[y, x] = outline  # kırık kenarda tek piksel koyu çizgi
                    continue
                fx = x % fw if broken_right else (fw - (im.shape[1] - x) % fw) % fw
                out[y, x] = floor_px[y, fx]
        im = out
        w = im.shape[1]
        im = im[:, int(w * 0.5):] if broken_right else im[:, :int(w * 0.5)]
        ys = np.nonzero(im[..., 3].any(1))[0]
        im = im[:ys.max() + 1]
        Image.fromarray(im).save(PROPS / f"banka_{name}.png")
    # Sol kırık uç sağdakinin aynası: iki uç da birebir aynı biçimde döşemeye bağlanır
    right_end = np.array(Image.open(PROPS / "banka_doseme_kirik_sag.png").convert("RGBA"))
    Image.fromarray(right_end[:, ::-1]).save(PROPS / "banka_doseme_kirik_sol.png")
    # Giriş kapısı açık: önden görünen kanat dışarı doğru çaprazlanır. Menteşe tarafı (sağ) tam boyda, serbest
    # ucu (sol) bize yaklaştığı için biraz uzar; kanat daralır. Alt kenar yerde kalır.
    leaf = np.array(Image.open(PROPS / "banka_giris_kanat.png").convert("RGBA"))[:, ::-1]  # menteşeler sağda: duvar tarafı
    lh, lw = leaf.shape[:2]
    nw, grow = int(lw * 0.55), 0.1
    oh = int(lh * (1 + grow)) + 1
    ajar = np.zeros((oh, nw, 4), np.uint8)
    for x in range(nw):
        t = 1 - x / max(1, nw - 1)          # 1: serbest uç (sol), 0: menteşe (sağ)
        colh = lh * (1 + grow * t)
        sx = min(lw - 1, int(x / nw * lw))
        for y in range(int(colh)):
            sy = min(lh - 1, int(y / colh * lh))
            ajar[oh - int(colh) + y, x] = leaf[sy, sx]
    shade = ajar[..., :3].astype(float) * 0.85  # yan dönmüş kanat biraz gölgede
    ajar[..., :3] = shade.astype(np.uint8)
    Image.fromarray(ajar).save(PROPS / "banka_giris_kanat_acik.png")
    made.append(PROPS / "banka_giris_kanat_acik.png")
    # --- Kapı sistemi (DoorSwing): kanadın menteşesi etrafında dönüşü, önden görünüşünden üretilir ---
    def swing_frame(face, open_frac, grow, shade):
        """face: menteşesi solda, önden görünen kanat. open_frac 0: kenarından (ince tahta), 1: tam önden.
        grow > 0: serbest uç bize yaklaşır (uzar), < 0: arkaya gider (kısalır). Alt kenar yerde kalır."""
        fh, fw = face.shape[:2]
        nw = max(5, int(round(5 + (fw - 5) * open_frac)))
        g = grow * open_frac
        oh = int(np.ceil(fh * (1 + max(0.0, g)))) + 1
        out = np.zeros((oh, nw, 4), np.uint8)
        for x in range(nw):
            t = x / max(1, nw - 1)              # 0: menteşe, 1: serbest uç
            colh = fh * (1 + g * t)
            sx = min(fw - 1, int((x + 0.5) / nw * fw))
            for y in range(int(colh)):
                sy = min(fh - 1, int(y / colh * fh))
                out[oh - int(colh) + y, x] = face[sy, sx]
        k = 1 - (1 - shade) * open_frac
        out[..., :3] = (out[..., :3].astype(float) * k).astype(np.uint8)
        ys = np.nonzero(out[..., 3].any(1))[0]
        return out[ys.min():]

    # Giriş: kırık kanat içeri açılmış, arkada kalır (serbest ucu küçülür, gölgede). Menteşe solda (duvarda).
    broken = np.array(Image.open(PROPS / "banka_kirik_kapi.png").convert("RGBA"))
    for i, f in enumerate((0.0, 0.15, 0.3, 0.45, 0.55, 0.62)):
        Image.fromarray(swing_frame(broken, f, -0.2, 0.68)).save(PROPS / f"banka_giris_ac_{i}.png")
        made.append(PROPS / f"banka_giris_ac_{i}.png")
    # Kaçış kapısı: dışarı, bize doğru açılır (serbest ucu büyür). 6 kare: 0 kapalı (kenardan) ... 5 açık.
    face = np.array(Image.open(PROPS / "banka_kacis_kanat.png").convert("RGBA"))
    for i, f in enumerate((0.0, 0.18, 0.38, 0.58, 0.76, 0.9)):
        Image.fromarray(swing_frame(face, f, 0.12, 0.92)).save(PROPS / f"banka_kacis_ac_{i}.png")
        made.append(PROPS / f"banka_kacis_ac_{i}.png")
    # Dış duvar: köşe taşlı sütun, dikey tekrar eder (uzun-kısa taş çifti bir periyot). Kaynaktan dört taş kesilir.
    corner_src = load("banka2d_kapi2")
    cx0, cy0, cx1, cy1 = 560, 466, 682, 655
    region = corner_src[cy0:cy1, cx0:cx1]
    border = np.concatenate([corner_src[:4].reshape(-1, 3), corner_src[:, :4].reshape(-1, 3)])
    mask = np.abs(region - np.median(border, axis=0)).sum(2) >= 30
    tile = shrink(region, mask, (cx1 - cx0) / 32)
    Image.fromarray(tile).save(PROPS / "banka_kose_tasi.png")
    made.append(PROPS / "banka_kose_tasi.png")
    # Duvar dolgusu: iç duvar panelinin pencere dışındaki taş kısmı (aynı taş, aynı renk); köşe taşlarının arkasında
    panel = np.array(Image.open(PROPS / "banka_duvar_pencere.png").convert("RGBA"))
    Image.fromarray(panel[:, 4:36]).save(PROPS / "banka_duvar_dolgu.png")
    made.append(PROPS / "banka_duvar_dolgu.png")
    # Eğimli çatı: kiremit dokusu düz kenarlı alçak bir üçgene dökülür (LevelBuilderBanka.BankRoofTop ile aynı ölçü:
    # ROOF_W x ROOF_H birim). Eğim kenarlarında koyu çizgi ve saçak tahtası, tepede mahya.
    ROOF_W, ROOF_H = 45.0, 3.4
    rw, rh = int(round(ROOF_W * 32)), int(round(ROOF_H * 32))
    sh = np.array(Image.open(PROPS / "banka_cati_kiremit.png").convert("RGBA"))[5:]  # üstteki tahta şeridi atılır
    fill = np.median(sh[sh[..., 3] > 0][:, :3], axis=0) * 0.6
    sh[sh[..., 3] == 0, :3] = fill.astype(np.uint8)  # kiremit aralarındaki boşluk: koyu gölge
    sh[..., 3] = 255
    th, tw = sh.shape[:2]
    ys, xs = np.mgrid[0:rh, 0:rw]
    roof = sh[ys % th, xs % tw].copy()
    half = rw / 2
    outline = np.array([0x22, 0x1A, 0x14, 0xFF], np.uint8)
    eave = np.array([0x5A, 0x44, 0x30, 0xFF], np.uint8)
    for x in range(rw):
        edge_y = int(round(rh * (abs(x - half) / half)))  # üstten: ortada 0, uçlarda rh
        roof[:edge_y, x] = 0
        for k in range(4):  # eğim kenarı: koyu çizgi ve altında saçak tahtası
            y = edge_y + k
            if 0 <= y < rh:
                roof[y, x] = outline if k == 0 or k == 3 else eave
    roof[rh - 2:, :][roof[rh - 2:, :, 3] > 0] = outline  # alt kenar (korniş üstü)
    Image.fromarray(roof).save(PROPS / "banka_cati_ucgen.png")
    made.append(PROPS / "banka_cati_ucgen.png")
    # Korniş kemeri: başlığın üst taş tablası kesilir, yalnız kemer kalır (kornişin altına oturur)
    corbel = np.array(Image.open(PROPS / "banka_korniz_ucu.png").convert("RGBA"))
    cut = int(corbel.shape[0] * 0.24)
    Image.fromarray(corbel[cut:]).save(PROPS / "banka_korniz_kemeri.png")
    made.append(PROPS / "banka_korniz_kemeri.png")
    print(f"banka_tabela_bank: {out.shape[1]}x{out.shape[0]}, banka_giris_kenar: {plank.shape[1]}x{plank.shape[0]}")
    return made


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
            if name in HOLES:
                border = np.concatenate([rgb[:4].reshape(-1, 3), rgb[:, :4].reshape(-1, 3)])
                near = np.abs(crop - np.median(border, axis=0)).sum(2) < HOLES[name]
                mask &= ~ndimage.binary_opening(near, iterations=2)
            if name in HCROP:
                c = HCROP[name]
                crop, mask = crop[:, c:-c], mask[:, c:-c]
            out = shrink(crop, mask, SCALE.get(name, base))
            ys, xs = np.nonzero(out[..., 3])
            if len(ys) == 0:
                continue
            out = out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            if inset:
                out = out[2:-2, 2:-2]  # panelin kenarında kalan koyu çerçeve çizgisi: yan yana dizilince siyah çizgi olurdu
            path = PROPS / f"banka_{name}.png"
            Image.fromarray(out).save(path)
            made.append(path)
            print(f"banka_{name}: {out.shape[1]}x{out.shape[0]}")
    if not args.list:
        made += extras()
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
