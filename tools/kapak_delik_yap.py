"""Yer kapağının (TrapDoor) açılınca görünen deliği: kenarları tırtıklı, toprak kırıntılı koyu çukur.

Çıktı: Assets/Sprites/Environment/Props/kapak_delik.png (alt orta pivot). Genişliği 2 birimlik delik + iki yanda
taşan tırtık; LevelBuilder.TrapDoor deliğin genişliğine göre yatay ölçekler. Tekrar üretmek için: python tools/kapak_delik_yap.py
"""
import random
from pathlib import Path

from PIL import Image

OUT = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props/kapak_delik.png"
HOLE, PAD, DEPTH = 64, 5, 38  # px: deliğin genişliği, yanlardaki tırtık payı, derinlik
DARK, DEEP, RIM, CRUMB = (20, 9, 7, 255), (12, 5, 4, 255), (74, 42, 28, 255), (107, 61, 38, 255)


def main():
    rnd = random.Random(7)
    w = HOLE + 2 * PAD
    im = Image.new("RGBA", (w, DEPTH), (0, 0, 0, 0))
    left = right = 0
    for y in range(DEPTH):
        # Kenar her satırda biraz oynar; üstte (toprağın kırıldığı yer) daha geniş tırtık
        jag = 4 if y < 6 else 3
        left = max(-jag, min(jag, left + rnd.choice((-1, 0, 0, 1))))
        right = max(-jag, min(jag, right + rnd.choice((-1, 0, 0, 1))))
        x0, x1 = PAD + left, PAD + HOLE - 1 + right
        if y >= DEPTH - 3:  # dip yuvarlanır
            x0 += DEPTH - y
            x1 -= DEPTH - y
        for x in range(x0, x1 + 1):
            im.putpixel((x, y), DEEP if y > DEPTH // 2 and x0 + 3 < x < x1 - 3 else DARK)
        for x in (x0 - 1, x1 + 1):  # kenar çizgisi: koyu kahve
            if 0 <= x < w:
                im.putpixel((x, y), RIM)
        if rnd.random() < 0.35:  # kenardan dökülen kırıntı
            cx = x0 + rnd.randint(0, 2) if rnd.random() < 0.5 else x1 - rnd.randint(0, 2)
            im.putpixel((cx, y), CRUMB)
    # Üst ağızda kırılmış toprak parçaları
    for _ in range(10):
        x = rnd.choice((rnd.randint(1, PAD + 3), rnd.randint(w - PAD - 4, w - 2)))
        im.putpixel((x, rnd.randint(0, 2)), CRUMB)
    im.save(OUT)
    print(f"  {OUT.name} {im.size}")


if __name__ == "__main__":
    main()
