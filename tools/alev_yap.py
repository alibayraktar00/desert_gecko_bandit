"""Kuru Vaha'nın canlı alevleri ve dalgalanan sancakları (Level 1, LevelBuilder.Vaha.cs).

1) Alev: pixelfx fire/torch efektinden (oyunun paletine boyanmış, ~/.claude/pixelfx) yalnız alev ve kıvılcımlar
   kesilir (meşale gövdesi ve ışık halesi atılır): Props/alev_0..14.png, 2 sn'lik döngü (7.5 fps).
   Önce: cd ~/.claude/pixelfx && node tools/render.mjs fire/torch --sheet --opts
         '{"palette": ["#3a1a12","#7c3626","#b3542a","#e0903a","#f5c96a","#fff3c4"]}'
2) Sabit alevler silinir: kapi_mangal, tapinak_mesale, tapinak_kandil görsellerindeki çizili alev saydam olur (canlı
   alev üstüne konur). Alevin dibinin yeri (görselin alt ortasından, birim) ekrana yazılır: LevelBuilder'daki
   FlameAt değerleri. Gemini sayfaları yeniden işlenirse bu araç yeniden çalıştırılmalı.
3) Sancak: tapinak_sancak (ve akb_sancak_kartal/kafa) kumaşı satır satır kaydırılarak 6 karelik dalga: Props/tapinak_sancak_0..5.png (çubuk sabit).
Çalıştır: python tools/alev_yap.py
"""
import math
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
PROPS = ROOT / "Assets/Sprites/Environment/Props"
TORCH = Path.home() / ".claude/pixelfx/records/fire/torch/torch.png"
FRAME_W, FRAME_H = 72, 120
CROP = (24, 40, 48, 76)  # alev ve kıvılcımlar; 76. satırdan aşağısı meşalenin başı
STEP = 4


def flames():
    sheet = Image.open(TORCH).convert("RGBA")
    cols = sheet.width // FRAME_W
    count = (sheet.width // FRAME_W) * (sheet.height // FRAME_H)
    out = 0
    for i in range(0, 60, STEP):
        x, y = (i % cols) * FRAME_W, (i // cols) * FRAME_H
        f = sheet.crop((x + CROP[0], y + CROP[1], x + CROP[2], y + CROP[3]))
        px = f.load()
        for yy in range(f.height):
            for xx in range(f.width):
                r, g, b, a = px[xx, yy]
                # Hale ve duman atılır: yalnız opak, sıcak renkli pikseller
                if a < 150 or (abs(r - g) < 25 and abs(g - b) < 25):
                    px[xx, yy] = (0, 0, 0, 0)
                else:
                    px[xx, yy] = (r, g, b, 255)
        f.save(PROPS / f"alev_{out}.png")
        out += 1
    print(f"  alev_0..{out - 1}.png ({CROP[2] - CROP[0]}x{CROP[3] - CROP[1]})")


def strip_flame(name):
    path = PROPS / f"{name}.png"
    im = Image.open(path).convert("RGBA")
    px = im.load()
    w, h = im.size
    hits = []
    for y in range(h // 2 + 4):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a and r > 190 and g > 90 and b < 140 and r - b > 90:
                hits.append((x, y))
    if not hits:
        print(f"  {name}: alev bulunamadı")
        return
    # Alevin kapladığı kutu (biraz genişletilmiş): içindeki sıcak ve koyu kırmızı pikseller silinir
    x0, x1 = min(p[0] for p in hits) - 1, max(p[0] for p in hits) + 1
    y0, y1 = min(p[1] for p in hits) - 1, max(p[1] for p in hits)
    for y in range(max(0, y0), y1 + 1):
        for x in range(max(0, x0), min(w, x1 + 1)):
            r, g, b, a = px[x, y]
            if a and (r - b > 70 or (r > 150 and g > 110 and b < 120)):
                px[x, y] = (0, 0, 0, 0)
    im.save(path)
    cx = ((x0 + x1) / 2 - w / 2) / 32
    base = (h - y1) / 32
    print(f"  {name}: alev dibi alt ortadan ({cx:.3f}, {base:.3f}) birim, genişlik {(x1 - x0) / 32:.2f}")


def strip_lamp():
    """Kandilin fitilindeki küçük alev (soluk, strip_flame'in eşiğine girmiyor): sabit kutu x 2..9, y 1..8."""
    path = PROPS / "tapinak_kandil.png"
    im = Image.open(path).convert("RGBA")
    px = im.load()
    for y in range(1, 9):
        for x in range(2, 10):
            r, g, b, a = px[x, y]
            if a and r > 150 and r - b > 40:
                px[x, y] = (0, 0, 0, 0)
    im.save(path)
    print("  tapinak_kandil: alev dibi alt ortadan (-0.344, 1.281) birim")


def banner(name="tapinak_sancak", pad=0):
    src = Image.open(PROPS / f"{name}.png").convert("RGBA")
    if pad:  # dalga kenardan taşmasın: iki yana eşit boşluk (alt orta pivot yerinde kalır)
        padded = Image.new("RGBA", (src.width + 2 * pad, src.height), (0, 0, 0, 0))
        padded.paste(src, (pad, 0))
        src = padded
    w, h = src.size
    rod = 0
    # Çubuk: üstteki opak satırların genişliği en büyük olanlar
    widths = [sum(1 for x in range(w) if src.getpixel((x, y))[3]) for y in range(h)]
    top = max(widths[: h // 6])
    while rod < h // 6 and widths[rod] < top - 2:
        rod += 1
    while rod < h // 6 and widths[rod] >= top - 2:
        rod += 1
    for k in range(6):
        out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        for y in range(h):
            if y < rod:
                shift = 0
            else:
                t = (y - rod) / max(1, h - rod)
                shift = round(math.sin(2 * math.pi * (k / 6) - t * 3.2) * 2.2 * t)
            for x in range(w):
                p = src.getpixel((x, y))
                nx = x + shift
                if p[3] and 0 <= nx < w:
                    out.putpixel((nx, y), p)
        out.save(PROPS / f"{name}_{k}.png")
    print(f"  {name}_0..5.png (çubuk {rod} px)")


if __name__ == "__main__":
    flames()
    for n in ("kapi_mangal", "tapinak_mesale"):
        strip_flame(n)
    strip_lamp()
    banner()
    banner("akb_sancak_kartal", pad=3)  # son odanın uzun sancakları
    banner("akb_sancak_kafa", pad=3)
