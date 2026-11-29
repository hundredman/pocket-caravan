"""앱 아이콘 그리기 (2026-11-29). 게임 속 고려 너구리 그림과 UI 색으로 512x512 아이콘을 만든다.

    python Tools/Store/make_app_icon.py

결과: Assets/PocketCaravan/Art/AppIcon/AppIcon.png (Player Settings의 Default Icon)
"""
import os, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(ROOT, 'Tools', 'Readme'))
import make_readme_images as M
from PIL import Image, ImageDraw
OUT = os.path.join(ROOT, 'Assets', 'PocketCaravan', 'Art', 'AppIcon', 'AppIcon.png')
def base(W=64):
    im = Image.new('RGBA', (W, W), (0,0,0,0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle([2, 4, W-3, W-2], 12, fill=M.INK)
    d.rounded_rectangle([2, 2, W-3, W-5], 12, fill=M.FRAME, outline=M.INK, width=2)
    d.line([12, 6, W-13, 6], fill=M.FRAME_HI)
    return im, d
def head(r, unit):
    hm = M.hero(r, unit=unit)
    return hm
# A: one raccoon dog, big, standing on grass strip
im, d = base(); r = [x for x in M.REGIONS if x['key']=='goryeo'][0]
hm = head(r, 3); hm = hm.crop((0, 0, hm.width, int(hm.height*0.66)))
im.alpha_composite(hm, (32 - hm.width//2, 59 - 3 - hm.height))
mask = Image.new('L', (64,64), 0); ImageDraw.Draw(mask).rounded_rectangle([4,4,59,57], 10, fill=255)
out = Image.new('RGBA', (64,64), (0,0,0,0)); b2,_ = base(); out.alpha_composite(b2); out.paste(im, (0,0), mask)
M.upscale(out, 8).save(OUT)
