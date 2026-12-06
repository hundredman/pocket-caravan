"""아라비아 매 부르기(미끼 훈련) 창 그림 (2026-12-06).

배경은 이미 있는 아라비아 그림(Resources/Arabia/Pastimes의 천막·대추야자·모래 언덕)을 작게·흐리게 모아 사막 아침을 굽는다.
새로 찍는 것은 매(앉은 모습·날갯짓 둘·내리꽂는 모습)와 깃털 미끼뿐이다. 매 부리는 노인은 Art/Characters의 베두인 그림을 옮긴다.
저장 방식은 goryeo_pastimes_art.py와 같다. 결과: Resources/Arabia/Falcon/ (창에서는 2배. 놀이 칸 352x132 = 176x66)

    python Tools/ArtGen/arabia_falcon_art.py
"""
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goryeo_pastimes_art as g  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

W, H = 176, 66
GROUND = 46
OUT = os.path.join(g.ROOT, "Resources", "Arabia", "Falcon")
PAST = os.path.join(g.ROOT, "Resources", "Arabia", "Pastimes")
INK = g.INK
BROWN, DARK, CREAM, BEAK = (150, 104, 66, 255), (96, 64, 44, 255), (236, 220, 188, 255), (246, 196, 72, 255)


def small(name, k):
    sp = Image.open(os.path.join(PAST, name + ".png")).convert("RGBA")
    return sp.resize((max(1, round(sp.width * k)), max(1, round(sp.height * k))), Image.NEAREST)


def bg_falcon():
    im = Image.new("RGBA", (W, H))
    d = ImageDraw.Draw(im)
    top, bottom = (238, 196, 150), (250, 232, 196)                   # 아침 하늘
    for i in range(6):
        t = i / 5
        c = tuple(round(top[k] + (bottom[k] - top[k]) * t) for k in range(3)) + (255,)
        d.rectangle([0, i * GROUND // 6, W, (i + 1) * GROUND // 6], fill=c)
    d.ellipse([124, 22, 140, 38], fill=(252, 238, 200, 255))          # 떠오르는 해
    rnd = random.Random(31)
    for color, base, amp in (((226, 186, 140, 255), GROUND - 8, 4), ((214, 170, 120, 255), GROUND - 3, 3)):   # 먼 모래 언덕 두 겹
        pts, y = [], base
        for x in range(0, W + 10, 10):
            y = max(base - amp, min(base + 1, y + rnd.randint(-2, 2)))
            pts.append((x, y))
        d.polygon([(0, H)] + pts + [(W, H)], fill=color)
    g.put(im, small("building_tent", .45), 120, GROUND - 2, .35, (244, 214, 170))
    g.put(im, small("nature_datePalm", .5), 150, GROUND - 1, .35, (244, 214, 170))
    g.put(im, small("nature_datePalm", .4), 162, GROUND - 2, .4, (244, 214, 170))
    g.put(im, small("nature_datePalm", .45), 8, GROUND - 2, .4, (244, 214, 170))
    d = ImageDraw.Draw(im)
    d.rectangle([0, GROUND, W, H], fill=(228, 196, 146, 255))         # 앞 모래 바닥
    d.rectangle([0, GROUND, W, GROUND], fill=(206, 170, 120, 255))
    for _ in range(60):
        x, y = rnd.randrange(W), rnd.randrange(GROUND + 2, H)
        d.rectangle([x, y, x + rnd.choice([1, 2]), y], fill=(210, 176, 128, 255) if rnd.random() < .6 else (240, 214, 170, 255))
    return im


PAL = {"B": BROWN, "D": DARK, "C": CREAM, "Y": BEAK, "L": (186, 140, 96, 255)}


def grid(rows):
    im = Image.new("RGBA", (len(rows[0]), len(rows)))
    px = im.load()
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in PAL:
                px[x, y] = PAL[ch]
    return g.outlined(im)


def falcon_perch():
    """앉은 매 7x11 (오른쪽을 본다): 검은 머리, 크림 가슴에 점무늬, 노란 발"""
    return grid([
        "..DDD..",
        ".DDDDY.",
        ".DCCD..",
        ".BCCC..",
        "BBCDC..",
        "BBCCC..",
        "BBCDC..",
        ".BCC...",
        ".DYY...",
        ".D.....",
        ".D.....",
    ])


def falcon_fly(up):
    """나는 매 15x9 (오른쪽으로). up이면 날개를 올린 그림, 아니면 내린 그림"""
    if up:
        return grid([
            "....DB.........",
            ".....BB........",
            "......BB.......",
            "......LBB......",
            "D.....LBB...DD.",
            "DDBBBBBBBBBDDCY",
            "D..BBBCCCBB....",
            "...............",
            "...............",
        ])
    return grid([
        "...............",
        "...............",
        "...............",
        "............DD.",
        "DDBBBBBBBBBDDCY",
        "D..BBBCCCBB....",
        "......LBB......",
        ".....BB........",
        "....DB.........",
    ])


def falcon_stoop():
    """날개를 접고 내리꽂는 매 9x9 (오른쪽 아래로)"""
    return grid([
        "D........",
        ".DB......",
        "..BB.....",
        "..BBB....",
        "...BBC...",
        "....LCC..",
        ".....CDD.",
        "......DD.",
        "........Y",
    ])


def lure():
    """깃털 미끼 6x6 (가죽 주머니에 비둘기 깃 둘)"""
    im = Image.new("RGBA", (6, 6))
    d = ImageDraw.Draw(im)
    d.rectangle([1, 2, 4, 5], fill=(120, 76, 48, 255))
    d.point((2, 3), fill=(160, 110, 70, 255))
    d.line([(0, 0), (2, 2)], fill=(236, 236, 240, 255))
    d.line([(5, 0), (3, 2)], fill=(190, 196, 206, 255))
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
    save("bg_falcon", bg_falcon())
    save("falcon_perch", falcon_perch())
    save("falcon_fly_0", falcon_fly(True)); save("falcon_fly_1", falcon_fly(False))
    save("falcon_stoop", falcon_stoop())
    save("lure", lure())
    chars = os.path.join(g.ROOT, "Art", "Characters")
    for f in ("d0", "l0", "r0"):
        save(f"elder_{f}", Image.open(os.path.join(chars, f"arabia_npc_bedouin_tall_{f}.png")).convert("RGBA"))
    for f in ("d0",):
        save(f"boy_{f}", Image.open(os.path.join(chars, f"arabia_npc_child_tall_{f}.png")).convert("RGBA"))
        save(f"girl_{f}", Image.open(os.path.join(chars, f"arabia_woman_girl_tall_{f}.png")).convert("RGBA"))
    print("ok", OUT)


if __name__ == "__main__":
    main()
