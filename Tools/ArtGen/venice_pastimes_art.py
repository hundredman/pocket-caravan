"""베네치아 놀이 창 그림 (2026-12-06): 다리 위 밀어내기, 과녁 석궁.

배경은 이미 있는 베네치아 그림(venice_houses.png 운하 집, venice_atlas.png 곤돌라·깃발·갈대)을 한 장에 모아 굽는다.
사람은 Art/Characters의 베네치아 동물 그림을 그대로 옮긴다. 새로 찍는 것은 과녁·석궁 화살·물보라뿐이다.
결과: Assets/PocketCaravan/Resources/Venice/Pastimes/*.png (창에서는 2배로 그린다. 놀이 칸 352x132 = 176x66)

    python Tools/ArtGen/venice_pastimes_art.py
"""
import json
import os
import random
import uuid
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "PocketCaravan"))
OUT = os.path.join(ROOT, "Resources", "Venice", "Pastimes")
CHARS = os.path.join(ROOT, "Art", "Characters")
W, H = 176, 66
INK = (58, 40, 36, 255)

HOUSES = Image.open(os.path.join(HERE, "venice_houses.png")).convert("RGBA")
HOUSE_CELLS = json.load(open(os.path.join(HERE, "venice_houses.json")))
ATLAS = Image.open(os.path.join(HERE, "venice_atlas.png")).convert("RGBA")
ATLAS_CELLS = json.load(open(os.path.join(HERE, "venice_atlas.json")))


def cell(sheet, cells, name):
    x, y, w, h = cells[name]
    im = sheet.crop((x * 16, y * 16, (x + w) * 16, (y + h) * 16))
    bb = im.getbbox()
    return im.crop(bb) if bb else im


def house(name):
    return cell(HOUSES, HOUSE_CELLS, name)


def atlas(name):
    return cell(ATLAS, ATLAS_CELLS, name)


def gradient(im, top, bottom, y0, y1, bands=6):
    d = ImageDraw.Draw(im)
    for i in range(bands):
        t = i / (bands - 1)
        c = tuple(round(top[k] + (bottom[k] - top[k]) * t) for k in range(3)) + (255,)
        d.rectangle([0, y0 + i * (y1 - y0) // bands, W, y0 + (i + 1) * (y1 - y0) // bands], fill=c)


def fade(sp, amount, tint):
    sp = sp.copy()
    px = sp.load()
    for y in range(sp.height):
        for x in range(sp.width):
            r, g, b, a = px[x, y]
            if a:
                px[x, y] = (round(r + (tint[0] - r) * amount), round(g + (tint[1] - g) * amount), round(b + (tint[2] - b) * amount), a)
    return sp


def put(im, sp, x, bottom):
    im.alpha_composite(sp, (int(x), int(bottom - sp.height)))


def water(im, y0, y1, seed, deep=(62, 120, 146), light=(98, 160, 178)):
    d = ImageDraw.Draw(im)
    d.rectangle([0, y0, W, y1], fill=deep + (255,))
    d.rectangle([0, y0, W, y0], fill=(44, 92, 116, 255))
    rnd = random.Random(seed)
    for _ in range(60):
        x, y = rnd.randrange(W), rnd.randrange(y0 + 2, y1)
        d.rectangle([x, y, x + rnd.choice([2, 3, 4]), y], fill=light + (255,))


# ---------------- 다리 위 밀어내기 ----------------

def bg_bridge():
    im = Image.new("RGBA", (W, H))
    gradient(im, (196, 222, 236), (236, 228, 206), 0, 24)
    # 운하 건너편 집들 (꼭대기는 창 밖으로 잘린다)
    row = ["house_tall_ochre", "narrow_tall_rose", "house_tall_sage", "narrow_tall_salmon", "house_tall_cream",
           "narrow_tall_sky", "house_tall_brick", "narrow_tall_ochre"]
    x = -6
    for i, n in enumerate(row):
        sp = fade(house(n), .22, (214, 226, 230))
        put(im, sp, x, 42)
        x += sp.width - 1
    d = ImageDraw.Draw(im)
    # 다리: 난간 없는 돌다리 (옛 다리 싸움 다리처럼). 위가 걷는 면, 몸통 가운데 아치
    deck, wl = 36, 48
    d.rectangle([0, 43, W, H], fill=(62, 120, 146, 255))
    water(im, wl, H, 7)
    stone, hi, mid, lo = (214, 202, 180, 255), (238, 230, 212, 255), (196, 182, 160, 255), (150, 136, 116, 255)
    d.rectangle([0, deck, W, wl - 1], fill=mid)
    d.rectangle([0, deck, W, deck + 3], fill=stone)
    d.rectangle([0, deck, W, deck], fill=hi)
    d.rectangle([0, deck + 4, W, deck + 4], fill=lo)
    for y in range(deck + 7, wl - 1, 4):                # 돌 줄눈
        for x in range((y // 4 % 2) * 6, W, 12):
            d.rectangle([x, y, x + 1, y], fill=lo)
    cx = W // 2
    d.ellipse([cx - 28, deck + 7, cx + 28, wl + 18], fill=lo)          # 아치 테두리
    d.ellipse([cx - 25, deck + 9, cx + 25, wl + 18], fill=(36, 72, 92, 255))
    d.rectangle([0, wl, W, wl], fill=(44, 92, 116, 255))
    water(im, wl + 1, H, 9)
    # 아치 그늘이 물에 비친다
    for y in range(wl + 1, wl + 8, 2):
        w_ = 22 - (y - wl) * 2
        d.rectangle([cx - w_, y, cx + w_, y], fill=(48, 96, 120, 255))
    for x in range(4, W, 12):
        d.point((x, deck + 2), fill=mid)
    # 가운데 흰 발자국 표시 둘 (두 편이 맞서는 자리)
    for fx in (cx - 9, cx + 7):
        d.rectangle([fx, deck + 1, fx + 2, deck + 1], fill=(250, 248, 240, 255))
    # 물에 선 말뚝
    for px_ in (10, 160):
        d.rectangle([px_, wl - 2, px_ + 2, H - 6], fill=(120, 84, 60, 255))
        d.rectangle([px_, wl - 2, px_ + 2, wl - 1], fill=(214, 84, 72, 255))
    return im


def boat():
    """옆에서 본 곤돌라 (검은 몸통, 위로 휜 양끝, 이물의 쇠 장식). 60x14"""
    im = Image.new("RGBA", (60, 14))
    d = ImageDraw.Draw(im)
    black, hi, gold = (40, 36, 44, 255), (86, 80, 96, 255), (226, 186, 96, 255)
    d.polygon([(4, 6), (10, 9), (50, 9), (56, 6), (55, 10), (48, 13), (12, 13), (5, 10)], fill=black)
    d.line([(10, 9), (50, 9)], fill=hi)
    d.polygon([(52, 7), (57, 1), (59, 1), (58, 3), (56, 8)], fill=black)          # 이물 (위로 휨)
    d.rectangle([57, 0, 59, 4], fill=(214, 214, 222, 255))                         # 쇠 장식
    d.point((59, 2), fill=(150, 150, 160, 255))
    d.polygon([(7, 7), (2, 3), (1, 4), (4, 9)], fill=black)                        # 고물
    d.rectangle([20, 7, 40, 8], fill=(150, 40, 48, 255))                            # 붉은 방석
    d.point((30, 7), fill=gold)
    return im


def splash(k):
    """물보라 (0~2)"""
    im = Image.new("RGBA", (20, 12))
    d = ImageDraw.Draw(im)
    w = (255, 255, 255, 255)
    b = (180, 220, 236, 255)
    if k == 0:
        d.rectangle([7, 8, 12, 11], fill=b); d.rectangle([9, 5, 10, 7], fill=w)
    elif k == 1:
        d.rectangle([3, 9, 16, 11], fill=b); d.rectangle([5, 4, 6, 8], fill=w); d.rectangle([13, 4, 14, 8], fill=w); d.rectangle([9, 1, 10, 6], fill=w)
    else:
        d.rectangle([1, 10, 18, 11], fill=b); d.point((2, 7), fill=w); d.point((17, 7), fill=w); d.point((6, 5), fill=w); d.point((13, 5), fill=w)
    return im


# ---------------- 과녁 석궁 ----------------

def bg_target():
    """산 에라스모 텃밭 섬의 풀밭 과녁터 (12/06: 모래·갈대는 사막처럼 보여서 맵과 같은 풀밭으로)"""
    im = Image.new("RGBA", (W, H))
    gradient(im, (176, 214, 236), (230, 236, 226), 0, 18)
    d = ImageDraw.Draw(im)
    d.rectangle([0, 18, W, 21], fill=(92, 150, 182, 255))          # 석호 너머
    d.rectangle([0, 18, W, 18], fill=(150, 196, 214, 255))
    # 풀밭 (맵 산 에라스모 풀 바닥 타일을 깐다)
    grass = [atlas("g_orc_grass0"), atlas("g_orc_grass1")]
    rnd = random.Random(3)
    for ty in range(22, H, 16):
        for tx in range(0, W, 16):
            im.alpha_composite(grass[rnd.random() < .3].convert("RGBA").crop((0, 0, 16, min(16, H - ty))), (tx, ty))
    d.rectangle([0, 22, W, 23], fill=(120, 160, 90, 255))
    # 과녁까지 다져진 흙길 (멀어질수록 좁다)
    cx = 104
    d.polygon([(cx - 4, 24), (cx + 4, 24), (cx + 34, H), (cx - 34, H)], fill=(176, 146, 104, 255))
    d.polygon([(cx - 2, 24), (cx + 2, 24), (cx + 20, H), (cx - 20, H)], fill=(190, 160, 116, 255))
    # 뒤쪽: 멀리 텃밭 집과 나무, 울타리
    far = [("n_orc_farmhouse", 6), ("olive", 40), ("cypress", 140), ("n_orc_fig", 156)]
    for n, x in far:
        sp = atlas(n)
        sp = sp.resize((max(1, sp.width // 2), max(1, sp.height // 2)), Image.NEAREST)
        put(im, fade(sp, .35, (214, 226, 230)), x, 25)
    hedge = atlas("hedge")
    hedge = hedge.resize((max(1, hedge.width // 2), max(1, hedge.height // 2)), Image.NEAREST)
    for x in range(56, 96, hedge.width):
        put(im, fade(hedge, .2, (214, 226, 230)), x, 26)
    for x in range(116, 140, hedge.width):
        put(im, fade(hedge, .2, (214, 226, 230)), x, 26)
    # 앞쪽 양옆: 채소 두둑과 풀포기
    put(im, atlas("n_orc_vegbed"), 0, H)
    put(im, atlas("tuft"), 150, 62)
    put(im, atlas("tuft"), 30, 40)
    put(im, atlas("tuft"), 160, 40)
    return im


def target():
    """짚 과녁 (기둥 위 둥근 표적). 22x26"""
    im = Image.new("RGBA", (22, 26))
    d = ImageDraw.Draw(im)
    d.rectangle([9, 18, 12, 25], fill=(120, 84, 60, 255))
    d.rectangle([4, 24, 17, 25], fill=(96, 66, 48, 255))
    d.ellipse([0, 0, 21, 21], fill=INK)
    d.ellipse([1, 1, 20, 20], fill=(236, 220, 170, 255))
    d.ellipse([4, 4, 17, 17], fill=(64, 104, 150, 255))
    d.ellipse([7, 7, 14, 14], fill=(214, 84, 72, 255))
    d.ellipse([9, 9, 12, 12], fill=(246, 196, 72, 255))
    return im


def aim():
    """겨눔 표시 (가운데가 빈 십자 고리). 11x11, 흰 테두리로 과녁 위에서도 보인다"""
    im = Image.new("RGBA", (11, 11))
    d = ImageDraw.Draw(im)
    W_ = (255, 250, 236, 255)
    d.ellipse([0, 0, 10, 10], outline=W_)
    d.ellipse([1, 1, 9, 9], outline=INK)
    d.ellipse([2, 2, 8, 8], outline=W_)
    for (x0, y0, x1, y1) in ((5, 0, 5, 2), (5, 8, 5, 10), (0, 5, 2, 5), (8, 5, 10, 5)):
        d.rectangle([x0, y0, x1, y1], fill=INK)
    return im


def bolt_stuck():
    im = Image.new("RGBA", (5, 5))
    d = ImageDraw.Draw(im)
    d.rectangle([1, 1, 3, 3], fill=INK)
    d.point((2, 2), fill=(240, 236, 220, 255))
    return im


def flag(k):
    """바람 깃발: 0=처짐, 1=반쯤, 2=펄럭(왼쪽→오른쪽으로 날림). 왼쪽 바람은 뒤집어 그린다"""
    im = Image.new("RGBA", (14, 20))
    d = ImageDraw.Draw(im)
    d.rectangle([1, 0, 1, 19], fill=(120, 84, 60, 255))
    red = (214, 84, 72, 255)
    gold = (246, 196, 72, 255)
    if k == 0:
        d.rectangle([2, 1, 3, 8], fill=red); d.point((2, 9), fill=gold)
    elif k == 1:
        d.polygon([(2, 1), (8, 4), (8, 6), (2, 8)], fill=red); d.point((7, 5), fill=gold)
    else:
        d.polygon([(2, 1), (13, 2), (11, 4), (13, 6), (2, 6)], fill=red); d.point((6, 3), fill=gold)
    return im


def crossbow():
    """뒤에서 본 석궁 (어깨에 올린 모습). 14x8"""
    im = Image.new("RGBA", (14, 8))
    d = ImageDraw.Draw(im)
    wood, dark = (150, 108, 66, 255), (96, 66, 48, 255)
    d.line([(0, 3), (6, 1), (7, 1), (13, 3)], fill=INK, width=1)       # 활
    d.rectangle([6, 1, 7, 7], fill=wood)                              # 몸통
    d.rectangle([6, 6, 7, 7], fill=dark)
    d.point((6, 0), fill=(200, 200, 200, 255))                       # 화살 끝
    return im


# ---------------- 사람 ----------------

PEOPLE = ["venice_fisher_tall", "venice_sailor_tall", "venice_porter_tall", "venice_boatwright_tall",
          "venice_gondolier_tall", "venice_lady_tall", "venice_child_tall", "venice_merchant_tall",
          "venice_noble_tall", "venice_guard_tall", "venice_musician_tall", "venice_baker_tall"]


def people():
    folder = os.path.join(OUT, "People")
    os.makedirs(folder, exist_ok=True)
    for n in PEOPLE:
        for f in ("d0", "d1", "l0", "l1", "r0", "r1"):
            src = os.path.join(CHARS, f"{n}_{f}.png")
            if os.path.exists(src):
                save(os.path.join("People", f"{n.replace('venice_', '').replace('_tall', '')}_{f}"), Image.open(src).convert("RGBA"))


def save(name, im):
    path = os.path.join(OUT, name + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    meta = path + ".meta"
    if not os.path.exists(meta):
        open(meta, "w").write(META.format(guid=uuid.uuid4().hex))


META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 16
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaAsSRGB: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def main():
    os.makedirs(OUT, exist_ok=True)
    save("bg_bridge", bg_bridge())
    save("boat", boat())
    for k in range(3):
        save(f"splash_{k}", splash(k))
    save("bg_target", bg_target())
    save("target", target())
    save("bolt_stuck", bolt_stuck())
    save("aim", aim())
    for k in range(3):
        save(f"flag_{k}", flag(k))
    save("crossbow", crossbow())
    people()
    print("ok", OUT)


if __name__ == "__main__":
    main()
