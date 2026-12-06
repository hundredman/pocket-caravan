"""12/06 중앙 대륙 송진 꾸러미·말린 생선 아이콘.
예전에는 송진이 땔감 그림, 말린 생선이 소금 그림을 빌려 써서 같은 장터 목록에서 둘이 똑같이 보였다.
기존 그림을 색만 바꿔 만든다 (새로 그리지 않음):
- 송진 꾸러미: 북유럽 벌꿀 단지(north_honey) → 진한 호박색 송진 + 솔잎색 뚜껑 끈
- 말린 생선: 고려 조기(goryeo_croaker) → 볕에 말린 갈색
실행: python3 Tools/ArtGen/transit_goods_icons.py (저장소 맨 위에서)
"""
from pathlib import Path
from PIL import Image
import colorsys

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Assets/PocketCaravan/Art'
OUT = ART / 'Goryeo/Items'


def recolor(src, rule):
    im = Image.open(src).convert('RGBA')
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            nh, ns, nv = rule(h, s, v)
            nr, ng, nb = colorsys.hsv_to_rgb(nh % 1, max(0, min(1, ns)), max(0, min(1, nv)))
            px[x, y] = (round(nr * 255), round(ng * 255), round(nb * 255), a)
    return im


def resin(h, s, v):
    deg = h * 360
    if s < .25 or v < .3:          # 테두리·어두운 선은 그대로
        return h, s, v
    if 20 <= deg <= 60:            # 꿀 금색 → 진한 송진 호박색 (붉고 어둡게)
        return (deg - 12) / 360, s * 1.05, v * .82
    if deg >= 330 or deg <= 15:    # 빨간 뚜껑 끈 → 솔잎 초록
        return 120 / 360, s * .7, v * .8
    return h, s, v


def dried_fish(h, s, v):
    deg = h * 360
    if v < .3:
        return h, s, v
    if 35 <= deg <= 75:            # 조기 노란 몸 → 말린 갈색
        return 28 / 360, s * .75, v * .78
    if 180 <= deg <= 260:          # 푸른 등 → 잿빛 갈색
        return 30 / 360, .25, v * .9
    return h, s, v


if __name__ == '__main__':
    recolor(ART / 'Items/north_honey.png', resin).save(OUT / 'transit_resin.png')
    recolor(ART / 'Items/goryeo_croaker.png', dried_fish).save(OUT / 'transit_driedfish.png')
    print('saved', OUT / 'transit_resin.png', OUT / 'transit_driedfish.png')
