"""Harabe banka kat kirişi (banka_kiris.png): her döşemenin altına yan yana tekrar eden koyu ahşap kiriş.

Döşemenin altındaki taş silme duvarla aynı tonda olduğu için katlar birbirine karışıyordu. Altına koyu, sıcak
kahve bir kiriş, belli aralıkla aşağı taşan kiriş başları (demir cıvatalı) ve duvara düşen yumuşak gölge eklenir.
Yatayda tekrar eder (64 px), üst kenarı döşemenin altına yaslanır.

Çalıştır: python tools/banka_kiris_yap.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"
W = 64
BEAM = 9          # kirişin boyu (px)
HEAD = 5          # kiriş başının aşağı taşması
SHADOW = 7        # duvara düşen gölge
H = BEAM + HEAD + SHADOW

OUT = np.array([0x1A, 0x10, 0x0B])
DARK = np.array([0x3A, 0x26, 0x18])
MID = np.array([0x55, 0x38, 0x22])
LIGHT = np.array([0x74, 0x50, 0x31])
IRON = np.array([0x8A, 0x86, 0x7C])
rng = np.random.default_rng(3)

img = np.zeros((H, W, 4), np.uint8)


def put(y, x, c, a=255):
    img[y, x, :3] = c
    img[y, x, 3] = a


# Kiriş gövdesi: üstte koyu çizgi, ışık alan şerit, damarlı gövde, altta koyu kenar
for x in range(W):
    put(0, x, OUT)
    put(1, x, LIGHT)
    for y in range(2, BEAM - 1):
        c = MID if (x + y * 7) % 23 > 2 else DARK          # tahta damarı
        if y == 2 and x % 9 == 0:
            c = LIGHT
        put(y, x, c)
    put(BEAM - 1, x, OUT)

# Kiriş başı: 16 px genişliğinde, aşağı taşan kare uç; ortasında demir cıvata
hx0, hx1 = 24, 40
for y in range(BEAM - 1, BEAM + HEAD):
    for x in range(hx0, hx1):
        edge = x in (hx0, hx1 - 1) or y == BEAM + HEAD - 1
        put(y, x, OUT if edge else (DARK if (x - hx0) % 5 == 0 else MID))
for x in range(hx0 + 1, hx1 - 1):
    put(BEAM - 1, x, MID)
for dy, dx in ((0, 0), (0, 1), (1, 0), (1, 1)):
    put(BEAM + 1 + dy, (hx0 + hx1) // 2 - 1 + dx, IRON if (dy, dx) == (0, 0) else OUT)

# Gölge: kirişin altında duvara düşer, aşağı doğru seyrekleşen (dithered) yarı saydam koyu
for y in range(SHADOW):
    yy = BEAM + y
    a = int(150 * (1 - y / SHADOW))
    for x in range(W):
        if img[yy, x, 3] == 255:
            continue
        if y >= 3 and (x + y) % 2:
            continue
        put(yy, x, OUT, a)
# Kiriş başının altına da gölge
for y in range(BEAM + HEAD, H):
    for x in range(hx0, hx1 + 2):
        if img[y, x, 3] < 255:
            put(y, x, OUT, max(int(img[y, x, 3]), int(170 * (1 - (y - BEAM - HEAD) / SHADOW))))

Image.fromarray(img).save(PROPS / "banka_kiris.png")
print("banka_kiris.png", W, "x", H)
