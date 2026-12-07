#!/usr/bin/env python3
"""Reproduce original, synthetic demo illustrations for public-release review.

Requires Pillow at generation time only.  No source photos, trademarks, or
third-party image files are read.  Runtime Visual Reports has no Pillow dependency.
Do not mistake these illustrations for historical Northwind employee portraits.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[1] / 'src' / 'VisualReports.Samples' / 'Assets'
OUT.mkdir(parents=True, exist_ok=True)
P = [(37,91,133),(32,117,107),(92,83,133),(143,87,59),(50,107,148),
     (83,114,65),(126,83,117),(53,112,117),(103,102,151)]

def font(size, bold=False):
    base = '/usr/share/fonts/truetype/dejavu/DejaVuSans'
    try: return ImageFont.truetype(base + ('-Bold.ttf' if bold else '.ttf'), size)
    except OSError: return ImageFont.load_default()

def canvas(w, h, top, bottom):
    im = Image.new('RGB', (w,h)); px=im.load()
    for y in range(h):
        t=y/max(1,h-1)
        color=tuple(round(a*(1-t)+b*t) for a,b in zip(top,bottom))
        for x in range(w): px[x,y]=color
    return im

def avatar(number, w=384, h=446, compact=False):
    base=P[(number-1)%len(P)]
    im=canvas(w,h,tuple(max(0,c-16) for c in base),tuple(min(255,c+44) for c in base))
    d=ImageDraw.Draw(im)
    d.ellipse((-90, -200, 300, 190), outline=(255,255,255), width=2)
    d.ellipse((245, h-145, 520, h+90), outline=(213,230,237), width=3)
    cy=int(h*.48)
    # Stylized icon silhouette; no photographic or identifying features.
    d.rounded_rectangle((int(w*.10),int(h*.70),int(w*.90),h+70),radius=round(w*.28),fill=(230,237,239))
    d.ellipse((int(w*.29),cy-int(w*.21),int(w*.71),cy+int(w*.21)),fill=(230,237,239))
    # Deliberately label as SAMPLE so nobody mistakes this for an individual's portrait.
    d.rounded_rectangle((18, 18, w-18, 66), radius=13, fill=(15,37,57))
    d.text((32,28), 'SYNTHETIC SAMPLE', font=font(19,True), fill=(255,255,255))
    d.rounded_rectangle((int(w*.34),h-68,int(w*.66),h-23),radius=14,fill=(255,255,255))
    label=f'{number:02d}' if not compact else 'DEMO'
    # Use centered anchor where available
    d.text((w//2,h-46),label,font=font(25,True),fill=(21,51,75),anchor='mm')
    return im

for n in range(1,10):
    height=448 if n==3 else 446
    avatar(n,h=height).save(OUT/f'northwind-employee-{n:02d}.png',optimize=True)

# Generic picture-fit fixture (original vector-like artwork generated here).
pic=canvas(180,160,(27,75,113),(88,125,146))
d=ImageDraw.Draw(pic)
d.ellipse((55,20,125,90),fill=(226,234,237))
d.rounded_rectangle((27,102,153,220),radius=54,fill=(226,234,237))
d.rounded_rectangle((11,6,169,28),radius=8,fill=(15,37,57))
d.text((90,17),'DEMO IMAGE',font=font(12,True),fill=(255,255,255),anchor='mm')
pic.save(OUT/'demo-portrait.png', optimize=True)

badge=canvas(150,85,(28,67,96),(50,117,128))
d=ImageDraw.Draw(badge)
d.rounded_rectangle((7,7,143,78),radius=12,outline=(235,244,245),width=2)
d.text((75,31),'VISUAL',font=font(18,True),fill=(245,251,252),anchor='mm')
d.text((75,58),'REPORTS DEMO',font=font(12,True),fill=(245,251,252),anchor='mm')
badge.save(OUT/'demo-badge.jpg',quality=94,subsampling=0)
print('Generated 11 first-party synthetic illustration assets (no third-party images).')
