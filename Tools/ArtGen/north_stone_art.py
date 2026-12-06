"""북유럽 돌 들기 그림 (2026-12-06).

농가 마당 배경(눈 덮인 언덕·뗏장 지붕 집·돌담)과 들어 올릴 둥근 돌 셋. 사람은 북유럽 사람 그림을 창에서 그대로 쓴다.
산은 노 위 걷기 배경과 같은 방식으로 그린다. 저장 방식은 goryeo_pastimes_art.py와 같다.
결과: Assets/PocketCaravan/Resources/North/Pastimes/ (창에서는 2배. 놀이 칸 176x66)

    python Tools/ArtGen/north_stone_art.py
"""
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goryeo_pastimes_art as g  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

W, H = 176, 66
OUT = os.path.join(g.ROOT, "Resources", "North", "Pastimes")
INK = g.INK
GROUND = 40                                # 마당이 시작하는 줄


def bg_stones():
    im = Image.new("RGBA", (W, H))
    d = ImageDraw.Draw(im)
    top, bottom = (168, 196, 220), (226, 232, 236)
    for i in range(6):
        t = i / 5
        c = tuple(round(top[k] + (bottom[k] - top[k]) * t) for k in range(3)) + (255,)
        d.rectangle([0, i * 5, W, i * 5 + 5], fill=c)
    for base, col, snow, seed in ((26, (150, 166, 184, 255), (236, 242, 248, 255), 3), (34, (112, 130, 146, 255), (220, 230, 238, 255), 4)):
        rnd = random.Random(seed)
        pts, y = [], base
        for x in range(0, W + 12, 12):
            y = max(base - 16, min(base, y + rnd.randint(-7, 7)))
            pts.append((x, y))
        d.polygon([(0, GROUND)] + pts + [(W, GROUND)], fill=col)
        for i in range(1, len(pts) - 1):
            (xa, ya), (x, y), (xb, yb) = pts[i - 1], pts[i], pts[i + 1]
            if y < ya and y < yb:
                d.polygon([(x - 5, y + 4), (x, y), (x + 5, y + 4), (x + 2, y + 3), (x, y + 5), (x - 2, y + 3)], fill=snow)
    # 눈 덮인 마당
    d.rectangle([0, GROUND, W, H], fill=(232, 236, 240, 255))
    d.rectangle([0, GROUND, W, GROUND], fill=(206, 214, 222, 255))
    rnd = random.Random(9)
    for _ in range(60):
        x, y = rnd.randrange(W), rnd.randrange(GROUND + 2, H)
        d.rectangle([x, y, x + rnd.choice([1, 2, 3]), y], fill=(214, 220, 228, 255))
    # 밟힌 흙 자리 (돌 드는 곳)
    d.ellipse([60, 52, 116, 64], fill=(176, 160, 140, 255))
    d.ellipse([64, 54, 112, 63], fill=(190, 174, 152, 255))
    # 뗏장 지붕 긴 집 (왼쪽 뒤)
    hx, hy = 4, GROUND + 1
    d.rectangle([hx, hy - 12, hx + 46, hy], fill=(120, 92, 70, 255))
    for x in range(hx, hx + 46, 4):
        d.rectangle([x, hy - 12, x, hy], fill=(96, 72, 54, 255))
    d.polygon([(hx - 3, hy - 11), (hx + 23, hy - 22), (hx + 49, hy - 11)], fill=(104, 132, 84, 255))
    d.polygon([(hx + 2, hy - 13), (hx + 23, hy - 21), (hx + 44, hy - 13)], fill=(236, 242, 248, 255))
    d.rectangle([hx + 20, hy - 8, hx + 25, hy], fill=(64, 46, 36, 255))
    # 돌담 (오른쪽 뒤): 들어 올린 돌을 올려 두는 곳
    for row, y in enumerate((GROUND - 1, GROUND - 5, GROUND - 9)):
        for x in range(128 + (row % 2) * 4, 172, 8):
            d.ellipse([x, y - 4, x + 7, y], fill=INK)
            d.ellipse([x + 1, y - 3, x + 6, y - 1], fill=(150, 156, 160, 255))
    for x in range(129, 172, 9):
        d.ellipse([x, GROUND - 15, x + 6, GROUND - 12], fill=(236, 242, 248, 255))
    # 앞쪽 울타리 말뚝
    for x in (6, 22, 154, 170):
        d.rectangle([x, H - 14, x + 2, H - 2], fill=(110, 80, 56, 255))
    d.rectangle([0, H - 11, 28, H - 10], fill=(132, 98, 70, 255))
    d.rectangle([150, H - 11, W, H - 10], fill=(132, 98, 70, 255))
    return im


def stone(k):
    """둥근 들돌 셋 (k=0 작음 · 1 중간 · 2 큼)"""
    w, h = (8, 11, 14)[k], (6, 8, 10)[k]        # 창에서 2배: 큰 돌도 들었을 때 얼굴이 보이게
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    d.ellipse([0, 0, w - 1, h - 1], fill=INK)
    d.ellipse([1, 1, w - 2, h - 2], fill=(132, 138, 144, 255))
    d.ellipse([2, 1, w - 4, h // 2], fill=(166, 172, 178, 255))
    d.point((w // 3, h // 3), fill=(200, 206, 210, 255))
    rnd = random.Random(k)
    for _ in range(3 + k * 2):
        x, y = rnd.randrange(2, w - 2), rnd.randrange(h // 2, h - 2)
        d.point((x, y), fill=(104, 110, 116, 255))
    return im


def main():
    g.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    g.save("bg_stones", bg_stones())
    for k in range(3):
        g.save(f"stone_{k}", stone(k))
    print("ok", OUT)


if __name__ == "__main__":
    main()
