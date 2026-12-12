"""Mühürlü kapıyı (Level 1, SealGate) yuvanın ortasından ikiye böler: üst yarı yukarı, alt yarı aşağı açılır.

Girdi: Props/muhur_kapi.png, muhur_kapi_dolu.png (tools/gemini_vaha_isle.py). Yuvanın ortası, kapının orta
sütununda en koyu piksellerin dikey ortası olarak bulunur. Çıktı: <ad>_ust.png, <ad>_alt.png (aynı genişlik).
Bölünme satırı ekrana yazılır: SealGate'in splitHeight değeri (piksel / 32). Çalıştır: python tools/muhur_kapi_bol.py
"""
from pathlib import Path
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"


def split_row(img):
    w, h = img.size
    mid = w // 2
    dark = [y for y in range(h) if sum(img.getpixel((mid, y))[:3]) < 200 and img.getpixel((mid, y))[3] > 0]
    # En uzun koyu dizi: yuvanın içi
    best, run = [], []
    for y in dark:
        if run and y != run[-1] + 1:
            best, run = max(best, run, key=len), []
        run.append(y)
    best = max(best, run, key=len)
    return (best[0] + best[-1] + 1) // 2


def main():
    closed = Image.open(PROPS / "muhur_kapi.png").convert("RGBA")
    row = split_row(closed)
    for name in ("muhur_kapi", "muhur_kapi_dolu"):
        img = Image.open(PROPS / f"{name}.png").convert("RGBA")
        w, h = img.size
        img.crop((0, 0, w, row)).save(PROPS / f"{name}_ust.png")
        img.crop((0, row, w, h)).save(PROPS / f"{name}_alt.png")
    print(f"  bölünme satırı {row} / {closed.height}: alttan {(closed.height - row) / 32:.4f} birim")


if __name__ == "__main__":
    main()
