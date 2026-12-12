"""Kuru Vaha'nın tapınak parçaları (LevelBuilder.Vaha.cs):
- Props/misir_toprak_dikey.png: toprağın pürüzlü kenarı yana çevrilmiş; dikey taş kenarın iç yüzünde taş-toprak geçişi.
- Props/akb_kemer_duvar.png: büyük kemerin yan duvar şeridi (kemerin iki yanını doldurur).
- Props/akb_sutun_kirik.png: akbaba odasının tüy desenli sütununun kırık alt ucu (orta sütun).
- Props/misir_sutun_kirik.png: misir_sutun gövdesinin kırık alt ucu (iki karo boyu): revağın dış sütunu yere inmez,
  kırılıp düşmüş gibi durur (altında moloz).
Çalıştır: python tools/misir_gecis_yap.py (misir_sutun.png yeniden üretildikten sonra da)
"""
import random
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment"
OUTLINE = (0x3A, 0x24, 0x18, 255)


def vertical_rim():
    """Toprağın pürüzlü kenarı (Katman/mg_ust) yana çevrilir: dikey taş kenarın iç yüzüne biner (StoneEdge)."""
    rim = Image.open(ROOT / "Katman/mg_ust.png").convert("RGBA").rotate(90, expand=True)  # üst kenar sola bakar
    rim.save(ROOT / "Props/misir_toprak_dikey.png")
    print("  misir_toprak_dikey.png", rim.size)


def broken_shaft(src="misir_sutun", dst="misir_sutun_kirik"):
    random.seed(7)
    tile = Image.open(ROOT / f"Props/{src}.png").convert("RGBA")
    w, h = tile.size
    im = Image.new("RGBA", (w, h * 2))
    im.paste(tile, (0, 0))
    im.paste(tile, (0, h))
    height = h * 2
    px = im.load()
    y, cut = height - 16, []
    for _ in range(w):
        y = max(height - 26, min(height - 4, y + random.choice([-3, -2, -1, 0, 1, 2, 3])))
        cut.append(y)
    for x in range(w):
        for yy in range(cut[x], height):
            px[x, yy] = (0, 0, 0, 0)
        if px[x, cut[x] - 1][3]:
            px[x, cut[x] - 1] = OUTLINE
    for x in range(1, w - 1):
        for yy in range(height - 30, height):
            if px[x, yy][3] and (not px[x - 1, yy][3] or not px[x + 1, yy][3]):
                px[x, yy] = OUTLINE
    for cx in (w // 3, 2 * w // 3):  # kırıktan yukarı iki çatlak
        yy = cut[cx] - 1
        for _ in range(9):
            yy -= 1
            cx += random.choice([-1, 0, 1])
            if 0 < cx < w and px[cx, yy][3]:
                px[cx, yy] = OUTLINE
    im.save(ROOT / f"Props/{dst}.png")
    print(f"  {dst}.png", im.size)


def arch_wall():
    """Büyük kemerin sol kenarındaki düz duvar şeridi (tam boy): kemerin yanlarını aynı tuğla ve kuşakla doldurmak için
    yatay döşenir; sıralar kemerle hizalı kalır."""
    arch = Image.open(ROOT / "Props/akb_kemer_buyuk.png").convert("RGBA")
    strip = arch.crop((0, 0, 24, arch.height))
    strip.save(ROOT / "Props/akb_kemer_duvar.png")
    print("  akb_kemer_duvar.png", strip.size)


if __name__ == "__main__":
    vertical_rim()
    broken_shaft()
    broken_shaft("akb_sutun", "akb_sutun_kirik")  # son odanın kırık orta sütunu
    arch_wall()
