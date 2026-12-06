"""고려 단오 그네 창 그림 (2026-12-06).

배경은 이미 있는 고려 나무·초가 그림(Art/Baked/Objects)을 모아 굽고, 머리 위 느티나무 가지는 같은 나무의 잎 부분을 이어 붙인다.
새로 찍는 것은 방울 하나뿐이다. 줄과 발판은 창에서 그린다. 굽는 도구·저장 방식은 goryeo_pastimes_art.py를 그대로 쓴다.

    python Tools/ArtGen/goryeo_swing_art.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goryeo_pastimes_art as g  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

W, H, GROUND = g.W, g.H, g.GROUND


def bg_swing():
    im = g.sky((176, 214, 230), (240, 238, 214))
    g.cloud(im, 120, 20, 22)
    g.hills(im, (150, 186, 160, 255), 13, 30, 10)
    g.put(im, g.baked("c6_goryeo_cottage"), 126, GROUND + 3, .28)
    g.put(im, g.baked("c6_goryeo_woodland7"), 150, GROUND + 4, .12)
    g.ground(im, (140, 176, 110, 255), (112, 152, 92, 255), (160, 192, 126, 255), 6)
    d = ImageDraw.Draw(im)
    dirt, dirt2 = (200, 172, 136, 255), (184, 154, 120, 255)
    for i, (x0, x1) in enumerate(((78, 112), (68, 122), (62, 128), (60, 130), (62, 128), (66, 124), (72, 118))):
        y = GROUND + 6 + i * 2                                                 # 발판 아래 닳은 흙 (가운데가 넓은 타원)
        d.rectangle([x0, y, x1, y + 1], fill=dirt)
    for x in range(66, 126, 7):
        d.point((x, GROUND + 12 + (x % 3) * 2), fill=dirt2)
    # 왼쪽 큰 느티나무. 그네는 창 위로 뻗은 가지에 매여 있다 (가지는 창 밖)
    tree = g.baked("c6_goryeo_woodland4")
    g.put(im, tree, -30, GROUND + 6)
    leaves = tree.crop((6, 16, 58, 34))                                        # 잎 아랫자락만 이어 붙여 머리 위 가지를 보인다
    px = leaves.load()
    for y in range(leaves.height):
        for x in range(leaves.width):
            r, gg, b, a_ = px[x, y]
            if a_ and r > gg:                                                  # 줄기 색은 뺀다
                px[x, y] = (0, 0, 0, 0)
    for x in (22, 66, 108):
        im.alpha_composite(leaves, (x, -6 + (x // 44) % 2 * 3))
    return im


def bell():
    im = Image.new("RGBA", (7, 10))
    d = ImageDraw.Draw(im)
    gold, hi, ink = (222, 172, 64, 255), (250, 222, 132, 255), g.INK
    d.rectangle([3, 0, 3, 1], fill=ink)
    d.polygon([(1, 6), (2, 2), (4, 2), (5, 6)], fill=gold)
    d.rectangle([0, 6, 6, 6], fill=gold)
    d.point((2, 3), fill=hi)
    d.rectangle([3, 7, 3, 9], fill=(214, 84, 72, 255))                         # 빨간 술
    return g.outlined(im)


def main():
    g.save("bg_swing", bg_swing())
    g.save("bell", bell())
    print("ok")


if __name__ == "__main__":
    main()
