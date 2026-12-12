"""Kapının önündeki sunağın (Props/kapi_sunak.png) kâsesini boşaltır: Gemini kâseye mühür yarıları çizmişti, oysa
yarılar oyunda sunağa sahnede konuyor. tools/gemini_vaha_isle.py vaha_kapi_sutun.png'yi yeniden işledikten sonra çalıştır:
python tools/kapi_sunak_bosalt.py
"""
from pathlib import Path
from PIL import Image

PATH = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props/kapi_sunak.png"
GOLD_LIGHT = {(0xE5, 0xC3, 0x87), (0xC4, 0x9C, 0x68), (0xCF, 0xA7, 0x71), (0xD4, 0xAF, 0x7B)}
DARK = {(0x62, 0x3A, 0x30), (0x78, 0x4E, 0x35), (0x99, 0x4B, 0x3D), (0x7C, 0x36, 0x36)}
INNER = [(0x67, 0x49, 0x34, 255), (0x70, 0x4D, 0x37, 255), (0x7C, 0x58, 0x3D, 255)]


def main():
    im = Image.open(PATH).convert("RGBA")
    # Kâsenin ağzının üstü (yarıların taşan kısmı) silinir; içi kâsenin gölgeli iç rengiyle dolar
    for y in range(0, 14):
        for x in range(12, min(56, im.width)):
            r, g, b, a = im.getpixel((x, y))
            if not a:
                continue
            if y <= 6:
                im.putpixel((x, y), (0, 0, 0, 0))
            elif r - g >= 42 or (r, g, b) in GOLD_LIGHT or (18 <= x < 50 and y < 13 and (r, g, b) in DARK):
                im.putpixel((x, y), INNER[0 if y >= 10 else 1])
    im.save(PATH)
    print("  kapi_sunak.png: kâse boşaltıldı")


if __name__ == "__main__":
    main()
