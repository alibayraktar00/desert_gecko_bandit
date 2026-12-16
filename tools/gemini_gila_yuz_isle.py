"""
Gila'nın sudaki animasyonlarını (Gemini, tek sıra kareler, düz gri zemin) oyundaki 64x64 karelere çevirir.

  yuz       : _Gelen/gila_yuz24_ham.png    -> Player/Gila/yuz/gila_yuz_0..23.png        (24 karelik kürek döngüsü)
  sudan_cik : _Gelen/gila_sudan_cik24_ham.png -> Player/Gila/sudan_cik/gila_sudan_cik_0..23.png (kıyıya tırmanış)

Kareler aynı ölçekle küçültülür, ortak palete indirilir ve 64x64 kareye yerleştirilir: yatay ortada, gövdenin altı
BOTTOM satırında (Gila'nın kareleri ayak hizasından, alttan 16 px yukarıdan pivotlu).
Ölçek: yüzmede en geniş kare WIDTH sanat pikseli; tırmanışta son kare (ayakta duruş) idle karesinin boyu (34 px).

Kullanım (proje kökünden):  python tools/gemini_gila_yuz_isle.py [yuz|sudan_cik]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gemini_gila_puro_isle import background, downscale, palette_of, snap  # noqa: E402
from gemini_lav_platform_isle import objects  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
GELEN = ROOT / "Assets" / "Sprites" / "_Gelen"
GILA = ROOT / "Assets" / "Sprites" / "Player" / "Gila"
BOTTOM = 47   # gövdenin alt satırı (ayak hizası 48)
SIZE = 64
IDLE_HEIGHT = 34

ANIMS = {
    # ad: (ham dosya, kare sayısı, ölçek kuralı, değer)
    "yuz": ("gila_yuz24_ham.png", 24, "width", 50),
    "sudan_cik": ("gila_sudan_cik24_ham.png", 24, "last_height", IDLE_HEIGHT),
}


def frames_of(fg, count):
    """Ön plan nesnelerini x'e göre sıralı kare kutularına toplar (damlalar en yakın kareye katılır)."""
    boxes = sorted(objects(fg), key=lambda b: (b[2] - b[0]) * (b[3] - b[1]), reverse=True)
    main = sorted(boxes[:count], key=lambda b: b[0])
    merged = [list(b) for b in main]
    for x0, y0, x1, y1 in boxes[count:]:
        cx = (x0 + x1) / 2
        i = min(range(len(merged)), key=lambda k: abs((merged[k][0] + merged[k][2]) / 2 - cx))
        m = merged[i]
        m[0], m[1], m[2], m[3] = min(m[0], x0), min(m[1], y0), max(m[2], x1), max(m[3], y1)
    return [tuple(m) for m in merged]


def process(name):
    src, count, rule, value = ANIMS[name]
    img = np.asarray(Image.open(GELEN / src).convert("RGB")).astype(np.int32)
    fg = ~background(img)
    boxes = frames_of(fg, count)
    if len(boxes) != count:
        sys.exit(f"{count} kare bekleniyordu, {len(boxes)} bulundu: {boxes}")
    if rule == "width":
        scale = max(x1 - x0 for x0, _, x1, _ in boxes) / value
    else:
        x0, y0, x1, y1 = boxes[-1]
        scale = (y1 - y0) / value
    sprites = []
    for x0, y0, x1, y1 in boxes:
        w = max(4, int(round((x1 - x0) / scale)))
        h = max(4, int(round((y1 - y0) / scale)))
        sprites.append(downscale(img[y0:y1, x0:x1], fg[y0:y1, x0:x1], w, h))
    pal = palette_of(sprites, 32)
    out_dir = GILA / name
    out_dir.mkdir(parents=True, exist_ok=True)
    for old in out_dir.glob(f"gila_{name}_*.png"):
        if int(old.stem.rsplit("_", 1)[1]) >= count:
            old.unlink()
            meta = old.with_suffix(".png.meta")
            if meta.exists():
                meta.unlink()
    for i, sprite in enumerate(sprites):
        out = snap(sprite, pal).astype(np.uint8)
        h, w = out.shape[:2]
        h, w = min(h, BOTTOM + 1), min(w, SIZE)
        out = out[-h:, :w]
        frame = np.zeros((SIZE, SIZE, 4), np.uint8)
        top = BOTTOM + 1 - h
        left = (SIZE - w) // 2
        frame[top:top + h, left:left + w] = out
        Image.fromarray(frame, "RGBA").save(out_dir / f"gila_{name}_{i}.png")
        print(f"gila_{name}_{i}: {w}x{h}")


if __name__ == "__main__":
    for anim in sys.argv[1:] or ANIMS:
        if (GELEN / ANIMS[anim][0]).exists():
            process(anim)
        else:
            print(f"{ANIMS[anim][0]} yok, atlandı")
