"""아라비아 진주 캐기 창 그림 (2026-12-06).

물 위의 다우 배는 이미 있는 아라비아 그림(Resources/Arabia/Pastimes/animal_dhow)을 줄여 쓰고, 물속·바닥·조개만 새로 찍는다.
잠수부 이웃은 Art/Characters의 아라비아 뱃사람 그림을 옮긴다. 저장 방식은 goryeo_pastimes_art.py와 같다.
결과: Assets/PocketCaravan/Resources/Arabia/Pearl/*.png (창에서는 2배. 놀이 칸 352x132 = 176x66)

    python Tools/ArtGen/arabia_pearl_art.py
"""
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goryeo_pastimes_art as g  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

W, H = 176, 66
OUT = os.path.join(g.ROOT, "Resources", "Arabia", "Pearl")
SURF, BED = 13, 56                         # 물 위 끝 줄, 바닥이 시작하는 줄
INK = g.INK


def bg_sea():
    im = Image.new("RGBA", (W, H))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, H], fill=(20, 72, 104, 255))
    d.rectangle([0, 0, W, SURF], fill=(244, 222, 170, 255))            # 뜨거운 하늘
    d.rectangle([0, 0, W, 3], fill=(236, 206, 150, 255))
    top, bottom = (72, 168, 178), (20, 72, 104)                        # 얕을수록 밝은 물
    for i in range(8):
        t = i / 7
        c = tuple(round(top[k] + (bottom[k] - top[k]) * t) for k in range(3)) + (255,)
        d.rectangle([0, SURF + i * (BED - SURF) // 8, W, SURF + (i + 1) * (BED - SURF) // 8], fill=c)
    d.rectangle([0, SURF, W, SURF], fill=(190, 236, 236, 255))
    rnd = random.Random(8)
    for _ in range(14):                                                # 비쳐 드는 빛줄기
        x = rnd.randrange(W)
        for y in range(SURF + 2, SURF + 22, 2):
            d.point((x + (y - SURF) // 4, y), fill=(110, 190, 196, 255))
    # 바닥: 모래, 바위, 해초
    pts, y = [], BED
    for x in range(0, W + 8, 8):
        y = max(BED - 3, min(BED + 2, y + rnd.randint(-2, 2)))
        pts.append((x, y))
    d.polygon([(0, H)] + pts + [(W, H)], fill=(194, 170, 120, 255))
    for _ in range(40):
        x, yy = rnd.randrange(W), rnd.randrange(BED + 2, H)
        d.rectangle([x, yy, x + 1, yy], fill=(168, 146, 102, 255))
    for x in (12, 64, 120, 160):                                       # 바위
        d.ellipse([x - 7, BED - 5, x + 7, BED + 4], fill=(86, 96, 104, 255))
        d.ellipse([x - 5, BED - 4, x + 3, BED], fill=(112, 124, 130, 255))
    for x in (30, 94, 140):                                            # 해초
        for k in range(3):
            d.line([(x + k * 2, BED), (x + k * 2 + (1 if k % 2 else -1), BED - 10 - k * 3)], fill=(60, 132, 92, 255))
    # 물 위의 다우 배 (기존 그림 절반)
    dhow = Image.open(os.path.join(g.ROOT, "Resources", "Arabia", "Pastimes", "animal_dhow.png")).convert("RGBA")
    dhow = dhow.resize((dhow.width // 2, dhow.height // 2), Image.NEAREST)
    im.alpha_composite(dhow, (96, SURF + 3 - dhow.height))   # 12/06: 왼쪽 위 조작 키 표시와 겹치지 않게 오른쪽으로
    d.rectangle([0, SURF + 1, W, SURF + 1], fill=(150, 214, 220, 255))
    return im


def oyster(open_):
    im = Image.new("RGBA", (9, 6))
    d = ImageDraw.Draw(im)
    shell, hi = (120, 110, 100, 255), (168, 156, 140, 255)
    if not open_:
        d.ellipse([0, 1, 8, 5], fill=shell); d.line([(1, 3), (7, 3)], fill=hi); d.point((4, 2), fill=hi)
    else:
        d.ellipse([0, 3, 8, 5], fill=shell); d.ellipse([0, 0, 8, 2], fill=shell); d.ellipse([2, 3, 6, 4], fill=(236, 214, 214, 255))
    return g.outlined(im)


def pearl():
    im = Image.new("RGBA", (4, 4))
    d = ImageDraw.Draw(im)
    d.ellipse([0, 0, 3, 3], fill=(244, 240, 232, 255)); d.point((1, 1), fill=(255, 255, 255, 255))
    return im


def basket():
    im = Image.new("RGBA", (8, 7))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 2, 7, 6], fill=(176, 136, 84, 255)); d.line([(0, 4), (7, 4)], fill=(132, 98, 60, 255))
    d.arc([1, 0, 6, 4], 180, 360, fill=(132, 98, 60, 255))
    return g.outlined(im)


def save(name, im):
    old = g.OUT
    g.OUT = OUT
    try:
        g.save(name, im)
    finally:
        g.OUT = old


def main():
    os.makedirs(OUT, exist_ok=True)
    save("bg_sea", bg_sea())
    save("oyster", oyster(False)); save("oyster_open", oyster(True))
    save("pearl", pearl()); save("basket", basket())
    sailor = os.path.join(g.ROOT, "Art", "Characters")
    for f in ("d0", "r0", "l0"):
        save(f"diver_{f}", Image.open(os.path.join(sailor, f"arabia_npc_sailor_tall_{f}.png")).convert("RGBA"))
    print("ok", OUT)


if __name__ == "__main__":
    main()
