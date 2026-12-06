"""북유럽 놀이 창 그림 (2026-12-06): 노 위 걷기.

피오르 배경과 옆에서 본 긴 배를 한 장에 굽는다. 사람은 Resources/North/Minigame의 북유럽 사람 그림을 창에서 그대로 쓴다.
노는 창에서 그린다(젓는 동안 오르내린다). 저장 방식은 goryeo_pastimes_art.py와 같다.
결과: Assets/PocketCaravan/Resources/North/Pastimes/*.png (창에서는 2배. 놀이 칸 352x132 = 176x66)

    python Tools/ArtGen/north_pastimes_art.py
"""
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goryeo_pastimes_art as g  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

W, H = 176, 66
OUT = os.path.join(g.ROOT, "Resources", "North", "Pastimes")
WL = 46                                   # 물이 시작하는 줄
INK = g.INK


def bg_longship():
    im = Image.new("RGBA", (W, H))
    d = ImageDraw.Draw(im)
    top, bottom = (168, 196, 220), (226, 232, 236)
    for i in range(6):
        t = i / 5
        c = tuple(round(top[k] + (bottom[k] - top[k]) * t) for k in range(3)) + (255,)
        d.rectangle([0, i * 5, W, i * 5 + 5], fill=c)
    # 피오르 양쪽 산 (눈 덮인 꼭대기)
    rnd = random.Random(5)
    for base, col, snow, seed in ((30, (138, 156, 176, 255), (236, 242, 248, 255), 1), (38, (96, 116, 132, 255), (214, 226, 236, 255), 2)):
        rnd = random.Random(seed)
        pts, y = [], base
        for x in range(0, W + 12, 12):
            y = max(base - 22, min(base, y + rnd.randint(-9, 9)))
            pts.append((x, y))
        d.polygon([(0, WL)] + pts + [(W, WL)], fill=col)
        for i in range(1, len(pts) - 1):                 # 봉우리에만 눈
            (xa, ya), (x, y), (xb, yb) = pts[i - 1], pts[i], pts[i + 1]
            if y < ya and y < yb:
                d.polygon([(x - 5, y + 4), (x, y), (x + 5, y + 4), (x + 2, y + 3), (x, y + 5), (x - 2, y + 3)], fill=snow)
    # 물
    d.rectangle([0, WL, W, H], fill=(70, 108, 136, 255))
    d.rectangle([0, WL, W, WL], fill=(140, 176, 196, 255))
    for _ in range(50):
        x, y = rnd.randrange(W), rnd.randrange(WL + 2, H)
        d.rectangle([x, y, x + rnd.choice([2, 3, 5]), y], fill=(104, 144, 170, 255))
    ship(im)
    # 배 아랫부분은 물에 잠긴다
    d.rectangle([0, WL + 1, W, WL + 3], fill=(70, 108, 136, 255))
    d.rectangle([24, WL + 1, 152, WL + 1], fill=(140, 176, 196, 255))
    return im


def ship(im):
    d = ImageDraw.Draw(im)
    wood, dark, hi = (126, 84, 52, 255), (88, 56, 36, 255), (164, 118, 78, 255)
    x0, x1, gun = 12, 156, 36                       # 고물·이물 끝, 뱃전 줄
    # 돛대와 감은 돛 (빨강·흰 줄)
    d.rectangle([80, 4, 81, gun], fill=dark)
    d.rectangle([66, 8, 96, 11], fill=(196, 64, 56, 255))
    for x in range(68, 96, 6):
        d.rectangle([x, 8, x + 2, 11], fill=(236, 226, 206, 255))
    d.line([(81, 5), (x0 + 6, gun - 2)], fill=dark); d.line([(81, 5), (x1 - 6, gun - 2)], fill=dark)
    # 몸통: 위가 넓고 아래가 둥근 판재 세 줄
    for i, (y, c) in enumerate(((gun, hi), (gun + 3, wood), (gun + 6, wood), (gun + 9, dark))):
        inset = i * 5
        d.rectangle([x0 + inset, y, x1 - inset, y + 2], fill=c)
        d.line([(x0 + inset, y + 2), (x1 - inset, y + 2)], fill=dark)
    # 이물: 길게 올라간 용머리 / 고물: 말린 꼬리
    d.polygon([(x1 - 4, gun), (x1 + 6, gun - 10), (x1 + 8, gun - 20), (x1 + 12, gun - 22), (x1 + 14, gun - 19), (x1 + 10, gun - 17), (x1 + 9, gun - 8), (x1 - 2, gun + 6)], fill=wood)
    d.point((x1 + 11, gun - 20), fill=(246, 196, 72, 255))
    d.polygon([(x0 + 4, gun), (x0 - 6, gun - 9), (x0 - 7, gun - 15), (x0 - 3, gun - 16), (x0 - 2, gun - 12), (x0 - 4, gun - 9), (x0 + 6, gun + 6)], fill=wood)
    # 방패 줄 (뱃전 위)
    for i, x in enumerate(range(x0 + 12, x1 - 8, 9)):
        c = (214, 84, 72, 255) if i % 2 == 0 else (246, 196, 72, 255)
        d.ellipse([x - 4, gun - 7, x + 4, gun + 1], fill=INK)
        d.ellipse([x - 3, gun - 6, x + 3, gun], fill=c)
        d.point((x, gun - 3), fill=(236, 226, 206, 255))
    # 노 구멍
    for x in range(36, 152, 16):
        d.rectangle([x, gun + 4, x + 1, gun + 5], fill=(40, 26, 20, 255))
    # 물에 비친 그림자
    d.rectangle([x0 + 18, WL + 1, x1 - 18, WL + 2], fill=(56, 88, 112, 255))


def save(name, im):
    old = g.OUT
    g.OUT = OUT
    try:
        g.save(name, im)
    finally:
        g.OUT = old


def main():
    os.makedirs(OUT, exist_ok=True)
    save("bg_longship", bg_longship())
    print("ok", OUT)


if __name__ == "__main__":
    main()
