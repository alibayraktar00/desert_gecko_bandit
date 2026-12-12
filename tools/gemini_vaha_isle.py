"""
Kuru Vaha (Level 1) için Gemini'de üretilen sayfaları sprite'lara ayırır.
Sayfalar oyunun kendi sprite'ları referans verilerek, macenta zeminde ve tam yandan görünüşle istendi.
Ayırma işini gemini_obje_isle.py'nin fonksiyonları yapar; burada yalnız sayfalar ve obje adları var.

Kullanım (proje kökünden):
  python tools/gemini_vaha_isle.py [--preview onizleme.png]
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_obje_isle import crop_to_magenta, downscale, find_objects, quantize  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SOURCE_DIR = ROOT / "Assets" / "Sprites" / "_Gelen"
OUTPUT_DIR = ROOT / "Assets" / "Sprites" / "Environment" / "Props"

# pixel: kaynakta bir oyun pikselinin kaç piksel olduğu (Gemini'nin ızgarası ~9, boyut için biraz küçük alınır)
# names: soldan sağa (satır satır) objelerin adları; None olan atlanır
SHEETS = [
    {"file": "vaha_bitkiler2.png", "pixel": 7, "merge": 1, "palette": 40,
     "names": ["vaha_palmiye_uzun", "vaha_palmiye_egik", "vaha_sazlik", "vaha_ot", "vaha_tas_sol", "vaha_tas_sag"]},
    {"file": "vaha_tapinak.png", "pixel": 7, "merge": 1, "palette": 40,
     "names": ["tapinak_sunak", "tapinak_akbaba_heykel", "tapinak_duvar_resmi", "tapinak_kokler", "tapinak_kandil",
               "tapinak_kemikler"]},
    {"file": "vaha_kapi.png", "pixel": 7, "merge": 1, "palette": 40,
     "names": ["muhur_kapi", "muhur_kapi_dolu", None, None, None, "tapinak_kaide"]},
    # Mühür toplanan küçük bir eşya: aynı sayfa daha iri pikselle (kapıyla aynı piksel boyu değil, ele sığsın)
    {"file": "vaha_kapi.png", "pixel": 16, "merge": 1, "palette": 32,
     "names": [None, None, "muhur_tam", "muhur_sol", "muhur_sag", None]},
    {"file": "vaha_tapinak_duvar.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["tapinak_duvar", "tapinak_sutun", "tapinak_nis", "tapinak_friz", "tapinak_tavan_kemer", "tapinak_basamak"]},
    {"file": "vaha_su2.png", "pixel": 7, "merge": 1, "palette": 32,
     "names": ["vaha_su_yuzey", "vaha_su_govde", "vaha_su_selale", "vaha_su_kopuk", "vaha_su_yuzey_karanlik", "vaha_su_kiyi"]},
    {"file": "vaha_kapi_cerceve.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["kapi_lento", "kapi_sutun", "kapi_sutun_baslik", "kapi_sutun_kaide", "kapi_esik", "kapi_mangal"]},
    {"file": "vaha_kapi_sutun.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": [None, None, "kapi_sunak", "tapinak_sancak", "tapinak_mesale", "tapinak_moloz"]},
    {"file": "vaha_misir_tas.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["misir_dolgu", "misir_zemin", "misir_tavan", "misir_kenar", "misir_sutun_baslik", "misir_sutun", "misir_sutun_kaide"]},
    {"file": "vaha_misir_sutun.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["misir_ayak_govde", "misir_ayak_ust", "misir_ayak_alt", "misir_ayak_kirik", None, "misir_ayak_kok"]},
    {"file": "vaha_misir_suslar.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["misir_raf_sol", "misir_raf_sag", "misir_raf_alti", "misir_zincir_kandil", "misir_ag_sag",
               "misir_tavan_catlak", None, "misir_bez", "misir_sarkit"]},
    {"file": "vaha_misir_suslar2.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["misir_ag_sol", "misir_ag_orumcek", "misir_ag_raf", "misir_yumurta", "misir_zincir_kirik",
               "misir_sarmasik", "misir_moloz_raf", "misir_konsol", "misir_yarasa", "misir_sancak_bocek"]},
    {"file": "vaha_akbaba_esya.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["akb_heykel_kucuk", "akb_totem", "akb_yuva", "akb_kemik", "akb_adak", "akb_kabartma", "akb_kup",
               "akb_bas", "akb_sunak", "akb_tuy", "akb_gunes", "akb_sutun_devrik", "akb_kertenkele", "akb_nis"]},
    {"file": "vaha_akbaba_mimari.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["akb_kemer", "akb_tavan_kirik", "akb_sancak_uzun", "akb_sancak_kafatasi", "akb_perde", "akb_nis_buyuk",
               "akb_baslik", "akb_sutun"]},
    # Büyük kemer gerçek piksel boyutunda (6 px'lik bloklar): ayaklar kesildi (vaha_akbaba_kemer.png'nin 838. satırından
    # aşağısı, sütunlar ayrı), kemer sütun başlıklarına oturur
    {"file": "vaha_akbaba_kemer_ust.png", "pixel": 6, "merge": 1, "palette": 48,
     "names": ["akb_kemer_buyuk", "akb_sancak_kartal", "akb_sancak_kafa", "akb_perde_buyuk"]},
    # Akbaba Mührü (bölümün asıl toplanan parçası): koyu kırmızı mineli zeminde iri altın kartal, garnetli altın halka;
    # tüm ve iki yarı aynı ölçekte (kaynak ~16 px ızgara, 20 ile biraz küçük çıkar)
    {"file": "vaha_muhur_kartal.png", "pixel": 20, "merge": 1, "palette": 40,
     "names": ["muhur_tam", "muhur_sol", "muhur_sag"]},
    # Köşe süsleri: tavan-duvar köşe konsolları (sağ/sol duvar), raf altı payandası, kafatası mumluk, akbaba madalyon,
    # köşeden sarkan zincirler, zemin-duvar köşe taşı
    {"file": "vaha_akbaba_kose.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["akb_kose_konsol_sag", "akb_kose_konsol_sol", "akb_raf_payanda", "akb_mumluk", "akb_madalyon",
               "akb_kose_zincir", "akb_kose_zemin"]},
    # Zemin köşeleri: duvar dibine yığılan moloz (sağ/sol duvar), kemik yığını, devrik küp, adak tabletleri, kuru ot,
    # yuva, devrik sütun tamburu
    {"file": "vaha_akbaba_zemin_kose.png", "pixel": 7, "merge": 1, "palette": 48,
     "names": ["akb_moloz_sag", "akb_moloz_sol", "akb_kemik_yigin", "akb_kup_devrik", "akb_tablet", "akb_ot",
               "akb_yuva_kose", "akb_tambur"]},
]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--preview", type=Path)
    parser.add_argument("--only", help="yalnız bu dosya")
    args = parser.parse_args()
    previews = []
    for sheet in SHEETS:
        src = SOURCE_DIR / sheet["file"]
        if not src.exists() or (args.only and args.only != sheet["file"]):
            continue
        rgb = crop_to_magenta(np.array(Image.open(src).convert("RGB"), dtype=np.int32))
        rgba = quantize(downscale(rgb, sheet["pixel"]), sheet["palette"])
        boxes = sorted(find_objects(rgba[..., 3] > 0, sheet["merge"]), key=lambda b: b[0])  # tek sıra: soldan sağa
        if len(boxes) != len(sheet["names"]):
            print(f"UYARI {sheet['file']}: {len(boxes)} obje bulundu, {len(sheet['names'])} ad var")
        for name, (x0, y0, x1, y1) in zip(sheet["names"], boxes):
            if name is None:
                continue
            path = OUTPUT_DIR / f"{name}.png"
            Image.fromarray(rgba[y0:y1, x0:x1].copy(), "RGBA").save(path)
            print(f"  {path.relative_to(ROOT)}  ({x1 - x0}x{y1 - y0})")
        previews.append((sheet["file"], rgba, boxes))

    if args.preview and previews:
        scale = 2
        height = sum(r.shape[0] * scale + 20 for _, r, _ in previews)
        width = max(r.shape[1] * scale for _, r, _ in previews)
        img = Image.new("RGBA", (width, height), (70, 70, 90, 255))
        draw = ImageDraw.Draw(img)
        y = 0
        for _, rgba, boxes in previews:
            img.alpha_composite(Image.fromarray(rgba, "RGBA").resize((rgba.shape[1] * scale, rgba.shape[0] * scale), Image.NEAREST), (0, y))
            for i, (x0, y0, x1, y1) in enumerate(boxes):
                draw.rectangle([x0 * scale, y + y0 * scale, x1 * scale, y + y1 * scale], outline=(255, 255, 0, 255))
                draw.text((x0 * scale + 2, y + y0 * scale + 1), str(i), fill=(255, 255, 255, 255))
            y += rgba.shape[0] * scale + 20
        img.save(args.preview)


if __name__ == "__main__":
    main()
