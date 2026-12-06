"""베네치아 바다 반지 던지기 창 그림 (2026-12-06).

센사(승천절) "바다와의 결혼"(1000년·1177년): 도제가 리도 앞바다에 반지를 던지는 날, 상인 배들도 물길 말뚝(브리콜라) 사이로 놋쇠 고리를 던진다.
배경은 기존 운하 집 그림(venice_houses.png)을 멀리 작게 깔아 수평선 너머 도시로 쓰고, 앞은 넓은 석호 물이다.
새로 찍는 것은 물길 말뚝 묶음과 놋쇠 고리뿐이다. 곤돌라·물보라·사람은 다리 위 밀어내기 그림을 같이 쓴다.
결과: Assets/PocketCaravan/Resources/Venice/Pastimes/ (창에서는 2배)

    python Tools/ArtGen/venice_ring_art.py
"""
import random
from PIL import Image, ImageDraw
import venice_pastimes_art as v

W, H = v.W, v.H
INK = v.INK
HORIZON = 26        # 수평선 줄 (창에서 52)


def bg_ring():
    im = Image.new("RGBA", (W, H))
    v.gradient(im, (170, 206, 230), (236, 230, 210), 0, HORIZON)
    # 수평선 너머 도시 (집 그림을 반으로 줄여 흐리게)
    row = ["house_tall_cream", "narrow_tall_rose", "house_tall_ochre", "narrow_tall_salmon", "house_tall_sage", "house_tall_brick"]
    x = 30
    for n in row:
        sp = v.house(n)
        sp = sp.resize((max(1, sp.width // 4), max(1, sp.height // 4)), Image.NEAREST)
        sp = v.fade(sp, .55, (206, 220, 228))
        v.put(im, sp, x, HORIZON + 1)
        x += sp.width
    d = ImageDraw.Draw(im)
    # 종탑 하나 (도시를 알아보게)
    d.rectangle([x + 2, HORIZON - 12, x + 4, HORIZON], fill=(196, 170, 160, 255))
    d.polygon([(x + 1, HORIZON - 12), (x + 5, HORIZON - 12), (x + 3, HORIZON - 16)], fill=(150, 170, 150, 255))
    v.water(im, HORIZON + 1, H, 17, deep=(70, 132, 158), light=(112, 172, 190))
    d.rectangle([0, HORIZON + 1, W, HORIZON + 1], fill=(150, 196, 210, 255))
    # 멀리 축제 배 몇 척 (작은 점선 배와 깃발)
    rnd = random.Random(4)
    for bx in (12, 64, 140):
        by = HORIZON + 3 + rnd.randint(0, 2)
        d.rectangle([bx, by, bx + 9, by + 1], fill=(120, 40, 44, 255))
        d.rectangle([bx + 4, by - 4, bx + 4, by - 1], fill=(90, 70, 60, 255))
        d.rectangle([bx + 5, by - 4, bx + 7, by - 3], fill=(246, 196, 72, 255))
    return im


def pole():
    """물길 말뚝 묶음(브리콜라) 9x34: 기둥 셋을 쇠띠로 묶고 꼭대기를 비스듬히 깎았다"""
    im = Image.new("RGBA", (9, 34))
    d = ImageDraw.Draw(im)
    wood, dark, hi = (128, 92, 62, 255), (92, 64, 44, 255), (164, 124, 84, 255)
    for i, x in enumerate((1, 4, 7)):
        top = 2 if i == 1 else 4
        d.rectangle([x - 1, top, x, 33], fill=wood if i != 1 else hi)
        d.point((x - 1, top), fill=dark)
    d.rectangle([0, 9, 8, 10], fill=(70, 70, 78, 255))                                   # 쇠띠
    d.rectangle([0, 26, 8, 33], fill=(84, 120, 96, 255))                                # 물때 (초록)
    return v_outline(im)


def ring():
    """놋쇠 고리 6x5 (비스듬히 본 동그라미)"""
    im = Image.new("RGBA", (6, 5))
    d = ImageDraw.Draw(im)
    d.ellipse([0, 0, 5, 4], outline=(232, 180, 64, 255))
    d.point((1, 1), fill=(255, 238, 160, 255))
    return im


def v_outline(im):
    src = im.load()
    out = im.copy()
    o = out.load()
    for y in range(im.height):
        for x in range(im.width):
            if src[x, y][3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < im.width and 0 <= ny < im.height and src[nx, ny][3]:
                    o[x, y] = INK
                    break
    return out


def main():
    v.save("bg_ring", bg_ring())
    v.save("pole", pole())
    v.save("ring", ring())
    print("ok")


if __name__ == "__main__":
    main()
