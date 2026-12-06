"""베네치아 마리아 축제 배 꾸미기 그림 (2026-12-06).

배경은 기존 운하 집 그림(venice_houses.png)으로 다리 없는 넓은 운하를 만들고, 축제 줄깃발을 건다.
새로 찍는 것은 행렬 배(옆모습)와 장식 네 가지(깃발·삼각기·꽃고리·등)뿐이다. 장식은 색만이 아니라 모양도 모두 다르다.
결과: Assets/PocketCaravan/Resources/Venice/Pastimes/ (창에서는 2배)

    python Tools/ArtGen/venice_marie_art.py
"""
import random
from PIL import Image, ImageDraw
import venice_pastimes_art as v

W, H = v.W, v.H
INK = v.INK


def bg_marie():
    im = Image.new("RGBA", (W, H))
    v.gradient(im, (196, 222, 236), (236, 228, 206), 0, 24)
    row = ["narrow_tall_sky", "house_tall_cream", "narrow_tall_rose", "house_tall_ochre", "narrow_tall_salmon",
           "house_tall_sage", "narrow_tall_ochre", "house_tall_brick"]
    x = -4
    for n in row:
        sp = v.fade(v.house(n), .22, (214, 226, 230))
        v.put(im, sp, x, 38)
        x += sp.width - 1
    d = ImageDraw.Draw(im)
    # 둑길 (돌) 한 줄
    d.rectangle([0, 36, W, 39], fill=(214, 202, 180, 255))
    d.rectangle([0, 36, W, 36], fill=(238, 230, 212, 255))
    d.rectangle([0, 40, W, 40], fill=(150, 136, 116, 255))
    v.water(im, 41, H, 11)
    # 축제 줄깃발 (집과 집 사이에 걸린 줄)
    rnd = random.Random(5)
    cols = [(214, 84, 72, 255), (246, 196, 72, 255), (64, 104, 150, 255), (250, 248, 240, 255)]
    for x0, x1, sag in ((0, 70, 5), (70, 176, 7)):
        pts = []
        for i in range(x1 - x0 + 1):
            t = i / (x1 - x0)
            pts.append((x0 + i, 6 + int(sag * 4 * t * (1 - t))))
        for p in pts:
            d.point(p, fill=(120, 96, 80, 255))
        for k, i in enumerate(range(3, len(pts) - 2, 6)):
            px, py = pts[i]
            c = cols[(k + x0) % len(cols)]
            d.polygon([(px - 2, py + 1), (px + 2, py + 1), (px, py + 5)], fill=c)
    return im


def barge():
    """옆에서 본 행렬 배 (붉은 몸통, 금 띠, 위에 장식 기둥 다섯). 104x20. 기둥 x = 14 + i*12, 기둥 꼭대기 y = 2"""
    im = Image.new("RGBA", (104, 20))
    d = ImageDraw.Draw(im)
    red, dark, gold, wood = (150, 40, 48, 255), (96, 28, 36, 255), (226, 186, 96, 255), (120, 84, 60, 255)
    d.polygon([(2, 12), (8, 18), (96, 18), (102, 12), (100, 11), (4, 11)], fill=red)
    d.rectangle([4, 11, 100, 11], fill=gold)
    d.rectangle([8, 15, 96, 15], fill=gold)
    d.polygon([(8, 18), (96, 18), (94, 19), (10, 19)], fill=dark)
    d.polygon([(98, 12), (103, 5), (104, 6), (101, 12)], fill=red)          # 이물
    d.point((103, 5), fill=gold)
    d.polygon([(4, 12), (0, 7), (1, 6), (6, 12)], fill=red)                 # 고물
    for i in range(1, 6):                       # 가운데 다섯 (양끝은 사공·탄 사람 자리)
        x = 14 + i * 12
        d.rectangle([x, 2, x, 10], fill=wood)
        d.point((x, 2), fill=gold)
    return im


def ornament(k):
    """장식 넷 (9x12, 기둥 꼭대기에 건다: 위 가운데가 거는 곳).
    0 붉은 네모 깃발 · 1 파란 삼각기 · 2 흰 꽃고리 · 3 금빛 등"""
    im = Image.new("RGBA", (9, 12))
    d = ImageDraw.Draw(im)
    if k == 0:
        d.rectangle([4, 0, 4, 1], fill=INK)
        d.rectangle([1, 2, 8, 9], fill=INK)
        d.rectangle([2, 3, 7, 8], fill=(214, 84, 72, 255))
        d.rectangle([4, 4, 5, 7], fill=(246, 196, 72, 255))                 # 금 십자 비슷한 띠
        d.rectangle([3, 5, 6, 6], fill=(246, 196, 72, 255))
        d.polygon([(2, 9), (4, 11), (5, 9)], fill=(214, 84, 72, 255))
        d.polygon([(5, 9), (7, 11), (7, 9)], fill=(214, 84, 72, 255))
    elif k == 1:
        d.rectangle([4, 0, 4, 1], fill=INK)
        d.polygon([(0, 2), (8, 2), (4, 11)], fill=INK)
        d.polygon([(1, 3), (7, 3), (4, 9)], fill=(64, 104, 150, 255))
        d.point((4, 4), fill=(246, 196, 72, 255))
    elif k == 2:
        d.rectangle([4, 0, 4, 1], fill=INK)
        d.ellipse([0, 2, 8, 10], fill=(96, 150, 84, 255))
        d.ellipse([2, 4, 6, 8], fill=(0, 0, 0, 0))
        for (x, y) in ((1, 5), (4, 2), (7, 5), (4, 9), (2, 3), (6, 3), (2, 8), (6, 8)):
            d.point((x, y), fill=(250, 236, 240, 255))
        d.point((4, 2), fill=(236, 120, 150, 255)); d.point((4, 9), fill=(236, 120, 150, 255))
    else:
        d.rectangle([4, 0, 4, 2], fill=INK)
        d.rectangle([2, 3, 6, 3], fill=INK)
        d.ellipse([1, 3, 7, 10], fill=INK)
        d.ellipse([2, 4, 6, 9], fill=(246, 196, 72, 255))
        d.rectangle([3, 5, 5, 7], fill=(255, 240, 190, 255))
        d.rectangle([3, 10, 5, 11], fill=INK)
    return im


def main():
    v.save("bg_marie", bg_marie())
    v.save("barge", barge())
    for k in range(4):
        v.save(f"orn_{k}", ornament(k))
    print("ok", v.OUT)


if __name__ == "__main__":
    main()
