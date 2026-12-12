"""Akbaba Tapınağı duvarının yıkık ucu (Level 1, LevelBuilder.Vaha.cs ShrineWallEnd).

Tapınağın tuğla duvarı tünelin mağara duvarına keskin bir çizgiyle geçiyordu. Bu araç tapinak_duvar dokusundan,
sağa doğru tuğla tuğla kırılan, kararan ve mağaraya karışan bir uç parçası çizer (yukarı-aşağı tekrar eder).
Çıktı: Props/tapinak_duvar_kenar.png (sol kenarı duvara, sağ kenarı mağaraya bakar). Çalıştır: python tools/tapinak_kenar_yap.py
"""
import random
from pathlib import Path
from PIL import Image

PROPS = Path(__file__).resolve().parent.parent / "Assets/Sprites/Environment/Props"
WIDTH = 96  # 3 birim
BRICK_ROWS = 6  # 84 px'lik dokuda 6 tuğla sırası (14 px)


def main():
    wall = Image.open(PROPS / "tapinak_duvar.png").convert("RGBA")
    h = wall.height
    row_h = h // BRICK_ROWS
    rng = random.Random(7)
    # Her tuğla sırasının kırıldığı yer: sağa doğru düzensiz basamak
    breaks = [rng.randint(26, 70) for _ in range(BRICK_ROWS)]
    out = Image.new("RGBA", (WIDTH, h), (0, 0, 0, 0))
    for y in range(h):
        r = y // row_h
        edge = breaks[r] + rng.randint(-2, 2)
        for x in range(WIDTH):
            if x > edge:
                # Kırığın ötesinde arada bir düşmüş tuğla parçası
                if x < edge + 14 and rng.random() < 0.06:
                    px = wall.getpixel(((x + 13) % wall.width, y))
                    out.putpixel((x, y), tuple(int(c * 0.45) for c in px[:3]) + (200,))
                continue
            px = wall.getpixel((x % wall.width, y))
            # Kırığa doğru kararır (mağaranın karanlığına söner), kırığın kendisi koyu çizgi
            fade = max(0.0, 1.0 - x / (edge + 1)) * 0.6 + 0.4 if x < edge - 1 else 0.25
            out.putpixel((x, y), tuple(int(c * fade) for c in px[:3]) + (255,))
    out.save(PROPS / "tapinak_duvar_kenar.png")
    print("  tapinak_duvar_kenar.png", out.size)


if __name__ == "__main__":
    main()
