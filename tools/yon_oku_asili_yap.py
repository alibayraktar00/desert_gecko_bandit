"""
Duvara asılı yön oku: yon_oku_asagi'nin ok tahtası (direği ve kumu atılır), duvara çakılı demir bir kola iki
zincirle asılır. Kol sağda: görsel duvarın sol yüzüne konur, tahta boşluğa sarkar (LevelPainter.WallArrow aynalar).

Girdi : Assets/Sprites/Environment/Props/yon_oku_asagi.png
Çıktı : Assets/Sprites/Environment/Props/yon_oku_asili.png

Kullanım (proje kökünden):  python tools/yon_oku_asili_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "Environment" / "Props" / "yon_oku_asagi.png"
OUT = ROOT / "Assets" / "Sprites" / "Environment" / "Props" / "yon_oku_asili.png"

BOARD_ROWS = 30         # tahta + ok ucu; altı direk
OUTLINE = (34, 20, 18, 255)
IRON = (78, 66, 62, 255)
IRON_LIGHT = (118, 104, 96, 255)
TIP_OUTLINE, TIP_DARK, TIP_WOOD = (49, 25, 24, 255), (87, 56, 46, 255), (161, 82, 39, 255)  # kaynağın ahşap renkleri


def main():
    board = np.asarray(Image.open(SRC).convert("RGBA"))[:BOARD_ROWS].copy()
    # Kaynakta okun sivri ucu direğe karışıyor: kesilince küt kalıyordu. Uç, satır satır daralarak sivri biter.
    center = 14
    tip = np.zeros((3, board.shape[1], 4), dtype=np.uint8)
    for k, half in enumerate((2, 1, 0)):
        for x in range(center - half, center + half + 1):
            edge = abs(x - center) == half
            tip[k, x] = TIP_OUTLINE if edge else (TIP_DARK if abs(x - center) == half - 1 else TIP_WOOD)
    board = np.concatenate([board, tip])
    bh, bw = board.shape[:2]
    arm_y, chain_top, board_y = 1, 4, 8
    w, h = bw + 8, board_y + bh
    img = np.zeros((h, w, 4), dtype=np.uint8)

    # Duvar plakası (sağ kenar) ve kol
    img[0:10, w - 3:w] = OUTLINE
    img[1:9, w - 2] = IRON
    img[arm_y - 1:arm_y + 3, 3:w - 2] = OUTLINE
    img[arm_y:arm_y + 2, 4:w - 2] = IRON
    img[arm_y, 4:w - 2] = IRON_LIGHT
    # Payanda: plakadan kola çapraz
    for i in range(8):
        x, y = w - 4 - i, 8 - i
        if y <= arm_y + 1:
            break
        img[y, x - 1:x + 2] = OUTLINE
        img[y, x] = IRON
    # Zincirler: kolun altından tahtanın iki üst köşesine
    for cx in (4 + 7, 4 + bw - 9):
        for y in range(chain_top, board_y + 1):
            img[y, cx] = OUTLINE if y % 2 == 0 else IRON_LIGHT
            if y % 2 == 1:
                img[y, cx - 1] = OUTLINE
                img[y, cx + 1] = OUTLINE

    # Tahta: kolun altına, zincirlerin ucuna
    region = img[board_y:board_y + bh, 4:4 + bw]
    opaque = board[..., 3] > 0
    region[opaque] = board[opaque]

    Image.fromarray(img, "RGBA").save(OUT)
    print(f"{OUT.relative_to(ROOT)}: {w}x{h}")


if __name__ == "__main__":
    main()
