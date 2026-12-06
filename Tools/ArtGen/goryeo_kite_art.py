"""고려 연날리기 창 그림 (2026-12-06).

언덕 위 풀밭에서 먼 산 너머로 연을 띄운다. 배경은 이미 있는 고려 초가·나무 그림(Art/Baked/Objects)을 모아 굽고,
먼 산 능선(연이 이 위로 오르면 "높이 떴다")은 겹산으로 그린다. 새로 찍는 것은 방패연·얼레뿐이다.
굽는 도구·저장 방식은 goryeo_pastimes_art.py를 그대로 쓴다. 결과: Resources/Goryeo/Pastimes/ (창에서는 2배)

    python Tools/ArtGen/goryeo_kite_art.py
"""
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goryeo_pastimes_art as g  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

W, H, GROUND = g.W, g.H, g.GROUND
RIDGE = 30          # 먼 산 능선 높이 (배경 줄). 창에서는 2배 = 60


def bg_kite():
    im = g.sky((150, 196, 226), (226, 236, 226))
    g.cloud(im, 18, 10, 20)
    g.cloud(im, 104, 6, 26)
    g.cloud(im, 148, 18, 18)
    d = ImageDraw.Draw(im)
    # 먼 산 두 겹 (뒤는 옅게). 능선은 RIDGE 언저리
    rnd = random.Random(21)
    for color, base, amp in (((136, 164, 184, 255), RIDGE + 2, 6), ((112, 150, 140, 255), RIDGE + 8, 5)):   # 12/06 점검: 능선이 잘 보이게 진하게
        pts, y = [], base
        for x in range(0, W + 6, 6):
            y = max(base - amp, min(base + 1, y + rnd.randint(-3, 3)))
            pts.append((x, y))
        d.polygon([(0, GROUND)] + pts + [(W, GROUND)], fill=color)
    # 들판 너머 마을 (작게, 흐리게)
    def small(prefix, k):
        sp = g.baked(prefix)
        return sp.resize((max(1, round(sp.width * k)), max(1, round(sp.height * k))), Image.NEAREST)
    g.put(im, small("c6_goryeo_cottage", .2), 116, GROUND - 3, .4)
    g.put(im, small("c6_goryeo_cottage", .17), 132, GROUND - 4, .45)
    g.put(im, small("c6_goryeo_woodland7", .3), 150, GROUND - 3, .4)
    g.ground(im, (140, 176, 110, 255), (112, 152, 92, 255), (160, 192, 126, 255), 9)
    # 왼쪽 앞 언덕 (연 날리는 자리): 들판보다 살짝 높게
    d = ImageDraw.Draw(im)
    for i, (x0, x1) in enumerate(((0, 40), (0, 52), (0, 60), (0, 66))):
        d.rectangle([x0, GROUND - 4 + i, x1, GROUND - 4 + i], fill=(150, 186, 116, 255))
    d.rectangle([0, GROUND, 70, GROUND], fill=(150, 186, 116, 255))
    return im


def kite():
    """방패연 9x11: 흰 한지, 가운데 방구멍, 머리에 붉은 꼭지, 대살. 위 가운데에 줄이 맨다"""
    im = Image.new("RGBA", (9, 11))
    d = ImageDraw.Draw(im)
    paper, rib, red, blue = (250, 246, 232, 255), (150, 118, 80, 255), (214, 84, 72, 255), (64, 104, 150, 255)
    d.rectangle([0, 0, 8, 10], fill=paper)
    d.rectangle([0, 0, 8, 2], fill=red)                      # 머리 꼭지
    d.rectangle([3, 4, 5, 6], fill=(0, 0, 0, 0))             # 방구멍
    d.point((4, 4), fill=(0, 0, 0, 0))
    d.line([(0, 0), (8, 10)], fill=rib)                      # 대살 (엇대)
    d.line([(8, 0), (0, 10)], fill=rib)
    d.rectangle([3, 4, 5, 6], fill=(0, 0, 0, 0))
    d.rectangle([0, 9, 8, 10], fill=blue)                    # 아래 띠
    return g.outlined(im)


def reel():
    """얼레 7x9 (네 기둥 나무 얼레, 손잡이)"""
    im = Image.new("RGBA", (7, 9))
    d = ImageDraw.Draw(im)
    wood, dark, thread = (176, 128, 76, 255), (120, 84, 52, 255), (240, 236, 222, 255)
    d.rectangle([0, 1, 6, 5], fill=thread)
    for x in (0, 2, 4, 6):
        d.rectangle([x, 0, x, 6], fill=wood if x % 4 == 0 else dark)
    d.rectangle([3, 6, 3, 8], fill=dark)                     # 손잡이
    return g.outlined(im)


def main():
    g.save("bg_kite", bg_kite())
    g.save("kite", kite())
    g.save("reel", reel())
    print("ok")


if __name__ == "__main__":
    main()
