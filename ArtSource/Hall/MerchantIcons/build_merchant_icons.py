"""The Goldtooth shop, editable vector illustrations and transparent game textures.
Rebuild with Python 3 and Pillow + numpy, no network or system fonts required:
    python ArtSource/Hall/MerchantIcons/build_merchant_icons.py
SVGs are written beside this file; PNGs and missing Unity metas go in Resources.
The icon sheet is a preview only. No glyphs or backing plates in any game icon.
"""
from contextlib import contextmanager
from dataclasses import dataclass
from pathlib import Path
import hashlib, math, re
from xml.sax.saxutils import escape

import numpy as np
from PIL import Image, ImageDraw, ImageColor, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
assert (ROOT / 'ProjectSettings/ProjectVersion.txt').is_file()
ART = ROOT / 'Assets/Game/Tavern/Art/Hall/MerchantIcons'
DEST = ART / 'Resources/PodzMerchantIcons'
VECTORS = HERE / 'SVG'
GRID = 96
OUTPUT = 192
AA = 3
RES = OUTPUT * AA
SCALE = RES / GRID

INK = '#34201a'
RIM = '#201917'
BUTTER = '#ffe2a0'
PAPER = '#fae1aa'
OLIVE = '#a9cc6a'


@dataclass
class Shape:
    d: str
    fill: str | tuple[str,str]
    outline: str | None
    width: float
    opacity: float
    placement: tuple[float,float,float]


def sample(d):
    """Flatten our tiny absolute SVG path vocabulary; also accepts curves."""
    words = iter(re.findall(r'[MLCQZ]|-?(?:\d+(?:\.\d*)?|\.\d+)',d))
    paths = []
    pos = (0.,0.)
    begin = None
    points = []
    def pair():
        return float(next(words)),float(next(words))
    for k in words:
        if k == 'M':
            if points:
                paths.append((points,False))
            begin = pos = pair()
            points = [pos]
        elif k == 'L':
            pos = pair()
            points.append(pos)
        elif k in 'CQ':
            start = np.array(pos)
            a = np.array(pair())
            b = np.array(pair())
            c = np.array(pair()) if k == 'C' else None
            end = c if c is not None else b
            arc = np.linalg.norm(a-start) + np.linalg.norm(b-a)
            if c is not None: arc += np.linalg.norm(c-b)
            steps = min(52,max(5,math.ceil(arc/2.3)))
            for j in range(1,steps+1):
                u = j/steps
                v = 1-u
                p = v*v*v*start+3*v*v*u*a+3*v*u*u*b+u*u*u*c if c is not None else v*v*start+2*u*v*a+u*u*b
                points.append(tuple(p))
            pos = tuple(end)
        elif k == 'Z':
            paths.append((points,True))
            pos, points = begin, []
        else:
            raise ValueError(k)
    if points:
        paths.append((points,False))
    assert all(len(p)>1 for p,_ in paths)
    return paths


class Tile:
    def __init__(self,name):
        self.name = name
        self.layers = []
        self.placement = (0.,0.,1.)

    @contextmanager
    def place(self,x,y,s):
        old = self.placement
        self.placement = (old[0]+x*old[2],old[1]+y*old[2],old[2]*s)
        try:
            yield self
        finally:
            self.placement = old

    def p(self,d,fill,outline=None,width=1.3,op=1.):
        self.layers.append(Shape(d,fill,outline,width,op,self.placement))

    def l(self,d,color,width=1.4,op=1.):
        self.p(d,'none',color,width,op)

    def e(self,x,y,rx,ry,fill,outline=None,width=1.3,op=1.):
        # Cubic circle so it is equally editable in the vector representation.
        a,b = .5522847498*rx,.5522847498*ry
        self.p(f'M {x-rx:.3f} {y:.3f} C {x-rx:.3f} {y-b:.3f} {x-a:.3f} {y-ry:.3f} {x:.3f} {y-ry:.3f} '
             f'C {x+a:.3f} {y-ry:.3f} {x+rx:.3f} {y-b:.3f} {x+rx:.3f} {y:.3f} '
             f'C {x+rx:.3f} {y+b:.3f} {x+a:.3f} {y+ry:.3f} {x:.3f} {y+ry:.3f} '
             f'C {x-a:.3f} {y+ry:.3f} {x-rx:.3f} {y+b:.3f} {x-rx:.3f} {y:.3f} Z',fill,outline,width,op)

    def gleam(self,x,y,s=1.):
        self.p(f'M {x} {y-6*s} Q {x+1.5*s} {y-1.5*s} {x+5*s} {y} Q {x+1.5*s} {y+1.5*s} {x} {y+6*s} '
             f'Q {x-1.5*s} {y+1.5*s} {x-5*s} {y} Q {x-1.5*s} {y-1.5*s} {x} {y-6*s} Z',BUTTER,None,1,.95)

    def shadow(self,x=48,y=83,rx=34):
        self.e(x,y,rx,5,'#120e0a',op=.31)
        self.e(x,y-.8,rx*.78,3.1,'#170e0b',op=.18)

    def svg(self,path):
        defs, draw = [], []
        for i,g in enumerate(self.layers):
            fill = g.fill
            if isinstance(fill,tuple):
                defs.append(f'<linearGradient id="g{i}" x1="0%" x2="8%" y1="0%" y2="100%">'
                     f'<stop offset="0%" stop-color="{fill[0]}"/><stop offset="100%" stop-color="{fill[1]}"/></linearGradient>')
                fill = f'url(#g{i})'
            x,y,s = g.placement
            stroke = f' stroke="{g.outline}" stroke-width="{g.width}"' if g.outline else ''
            trans = f' transform="translate({x} {y}) scale({s})"' if g.placement != (0,0,1) else ''
            draw.append(f'  <path{trans} d="{g.d}" fill="{fill}"{stroke} opacity="{g.opacity}"/>')
        path.write_text(
            '<svg xmlns="http://www.w3.org/2000/svg" width="192" height="192" viewBox="0 0 96 96" stroke-linejoin="round" stroke-linecap="round">\n'
            f'  <title>{escape(self.name)}</title>\n  <defs>\n    '+ '\n    '.join(defs)+'\n  </defs>\n'
            + '\n'.join(draw)+'\n</svg>\n',encoding='utf-8')

    def raster(self):
        img = Image.new('RGBA',(RES,RES))
        for g in self.layers:
            x,y,s = g.placement
            polygons = [([((a*s+x)*SCALE,(b*s+y)*SCALE) for a,b in p],closed) for p,closed in sample(g.d)]
            if g.fill != 'none':
                mask = Image.new('L',img.size)
                draw = ImageDraw.Draw(mask)
                shade = round(255*g.opacity)
                for points,_ in polygons:draw.polygon(points,fill=shade)
                if isinstance(g.fill,tuple):
                    bx,by,ex,ey = mask.getbbox()
                    if ex<=bx or ey<=by:continue
                    aa=np.array(ImageColor.getrgb(g.fill[0]),dtype=np.float32)
                    bb=np.array(ImageColor.getrgb(g.fill[1]),dtype=np.float32)
                    ratio=np.linspace(0,1,ey-by,dtype=np.float32)[:,None,None]
                    tilt=np.linspace(0,.08,ex-bx,dtype=np.float32)[None,:,None]
                    rgb = aa + (bb-aa)*np.clip(ratio+tilt,0.,1.)
                    painted=Image.fromarray(np.round(rgb).astype('uint8')).convert('RGBA')
                    painted.putalpha(mask.crop((bx,by,ex,ey)))
                    img.alpha_composite(painted,(bx,by))
                else:
                    painted=Image.new('RGBA',img.size,ImageColor.getrgb(g.fill)+(0,))
                    painted.putalpha(mask)
                    img.alpha_composite(painted)
            if g.outline:
                line=Image.new('RGBA',img.size)
                pen=ImageDraw.Draw(line)
                color=ImageColor.getrgb(g.outline)+(round(255*g.opacity),)
                w=max(1,round(g.width*s*SCALE))
                for p,closed in polygons:
                    ps = p+p[:1] if closed else p
                    pen.line(ps,fill=color,width=w,joint='curve')
                    if not closed:
                        for a,b in (p[0],p[-1]):
                            pen.ellipse((a-w/2,b-w/2,a+w/2,b+w/2),fill=color)
                img.alpha_composite(line)
        return img.resize((OUTPUT,OUTPUT),Image.Resampling.LANCZOS)


def jelly(a):
    # A single opal cube with a luminous green core and a rounded top sheet.
    a.p('M 12 37 Q 12 31 22 27 L 46 14 Q 51 12 57 15 L 81 28 Q 87 31 87 40 L 87 66 Q 87 73 80 78 L 53 90 Q 47 92 40 88 L 16 75 Q 10 72 10 64 Z',
        ('#9de85b','#227b51'),INK,2.35)
    a.p('M 13 37 Q 16 32 22 36 L 48 48 L 48 88 Q 44 88 40 85 L 16 72 Q 12 69 13 65 Z',
        ('#59d78a','#247c5d'))
    a.p('M 49 48 L 82 34 Q 85 36 84 44 L 84 67 Q 84 72 78 75 L 54 87 Q 51 88 49 87 Z',
        ('#70d15e','#1c694d'))
    a.p('M 16 35 Q 15 33 23 29 L 48 16 Q 52 14 57 17 L 80 29 Q 85 31 82 35 L 54 48 Q 50 50 45 47 Z',
        ('#ddff99','#75d45c'),'#b8f478',1.6)
    a.p('M 27 58 Q 28 51 38 55 L 49 60 L 64 55 Q 69 57 65 67 L 52 76 Q 46 78 38 72 L 28 66 Z',
        ('#afe353','#48aa61'),None,1,.75)
    a.l('M 16 45 L 16 64 Q 16 68 21 70 M 55 83 Q 66 78 76 73', '#a2e89a',2.1,.72)
    a.l('M 24 34 L 43 24 Q 49 21 54 23', '#f8fdd0',3.9,.91)
    for x,y,r in ((32,58,2.2),(35,67,1.45),(66,61,2.9),(72,54,1.55),(65,31,2.35),(44,37,1.45)):
        a.e(x,y,r,r,'#e5ffc2',op=.73)
    a.gleam(27,39,.68)


def shrooms(a):
    stem=('#f9df9f','#b77a49')
    cap=('#f68c50','#9e3635')
    a.p('M 50 40 L 55 22 L 68 19 Q 70 34 65 51 Q 63 65 70 73 Q 73 77 65 81 L 52 81 Q 45 81 43 75 Q 53 68 49 59 Z',stem,INK,1.9)
    a.p('M 42 22 Q 50 10 62 10 Q 75 10 80 24 Q 76 31 57 33 Q 45 32 40 27 Z',cap,INK,2)
    a.l('M 44 26 Q 56 29 75 24', '#ffb37b',1.3)
    for x,y,r in ((51,19,2.1),(63,16,2.05),(67,23,1.45)):
        a.e(x,y,r,r*.78,'#ffdcaa',op=.93)
    a.p('M 24 35 L 31 32 L 42 37 Q 38 52 43 65 Q 49 75 43 82 Q 36 88 22 83 Q 16 80 18 74 Q 26 61 23 50 Z',
        stem,INK,2.1)
    a.l('M 28 44 Q 30 57 25 70 M 36 45 L 36 56', '#f5ebc5',2.1,.76)
    a.l('M 52 43 Q 55 57 51 68', '#f4d89b',1.5)
    a.p('M 11 42 Q 12 31 23 27 Q 38 21 48 31 L 47 42 Q 33 49 18 46 Z',cap,INK,2)
    a.p('M 12 40 Q 26 38 46 37 L 46 42 Q 34 49 16 45 Z', '#da8053',INK,1.1)
    a.l('M 14 39 Q 28 36 40 36 M 19 32 Q 23 28 29 28', '#ffd193',1.7)
    for x,y,r in ((24,32,1.95),(31,27.9,1.3),(37,33,2.25)):
        a.e(x,y,r,r*.72,'#ffe5b4')
    a.e(43,78,14.7,6.1,('#9f6c41','#693b28'),INK,1.3)
    a.e(43,75,13.5,5.7,('#fff0c2','#dac28b'),'#e1a86c',1.35)
    a.e(43,75,6.7,2.2,'#cda979',op=.63)


def mandrake(a):
    for d,c in [
        ('M 46 34 Q 29 37 21 13 Q 37 8 50 27 Z',('#bed777','#4c834a')),
        ('M 47 37 Q 40 20 46 6 Q 61 7 60 23 Q 56 32 47 37 Z',('#d5e582','#669044')),
        ('M 49 36 Q 55 14 78 12 Q 75 34 51 39 Z',('#adc960','#3f7044')),
        ('M 34 35 Q 15 39 9 28 Q 22 22 37 32 Z',('#adc96b','#437149'))]:
        a.p(d,c,'#36452a',1.65)
    a.l('M 26 16 Q 40 23 44 31 M 50 13 L 49 31 M 70 17 Q 61 22 52 32',
        '#d7df9a',1.55,.85)
    a.p('M 28 36 Q 35 32 43 34 Q 53 32 64 38 Q 76 47 75 57 Q 77 65 83 68 Q 72 72 64 61 '
        'Q 65 72 69 80 Q 73 86 68 91 Q 57 86 49 69 Q 45 82 30 89 Q 27 84 31 77 Q 35 73 34 63 Q 28 71 15 73 '
        'Q 20 66 19 63 Q 15 61 13 55 Q 21 59 23 53 Q 22 42 28 36 Z',
        ('#f2bc6c','#a36542'),INK,2.3)
    a.p('M 29 39 Q 43 34 55 38 Q 66 43 59 53 Q 57 57 60 69 Q 52 66 47 66 Q 40 73 36 77 '
        'Q 38 69 37 62 Q 29 56 29 48 Z',('#ffdc9b','#d0a05c'),None,1,.78)
    a.l('M 35 45 Q 39 42 44 44 M 52 44 Q 57 44 60 47 M 31 66 Q 32 72 29 76 M 55 69 Q 59 80 64 83',
        '#895638',1.65,.73)
    a.l('M 34 52 Q 38 55 42 52 M 52 52 Q 56 54 59 52 M 42 64 Q 47 61 52 64', '#583323',2)
    a.e(43,57,2.1,1.4,'#ae7345')
    a.l('M 39 37 Q 47 36 53 38 M 31 41 L 28 45', '#fff0b5',1.8,.82)


def basilisk(a):
    # A light leg cut, tawny scaled skin, ivory knob.
    a.p('M 32 53 L 25 62 Q 16 60 14 67 Q 11 72 17 75 Q 17 81 22 82 Q 29 81 33 73 L 44 66 Z',
        ('#fff0c3','#c2926d'),INK,1.95)
    a.p('M 29 60 Q 27 52 33 45 Q 40 36 47 27 Q 55 18 68 20 Q 83 22 86 35 Q 91 48 83 60 '
        'Q 77 70 65 72 Q 52 72 44 68 Q 40 68 37 71 Z',
        ('#eeab75','#a25338'),INK,2.15)
    a.p('M 32 59 Q 33 47 47 34 Q 57 24 69 22 Q 79 23 84 33 Q 87 41 82 49 Q 72 56 60 59 '
        'Q 47 59 40 66 Z',('#e7cb79','#c0834a'))
    a.p('M 41 49 Q 53 31 64 29 Q 76 25 80 35 Q 81 42 65 49 Q 52 51 49 55 Z',
        ('#ffdfa1','#dfa359'),None,1,.74)
    for d in ('M 50 43 Q 56 46 58 38','M 61 35 Q 66 40 70 33','M 61 48 Q 67 52 71 44',
              'M 72 40 Q 77 44 80 38','M 43 52 Q 48 55 51 50'):
        a.l(d,'#9c693a',1.63,.8)
    for d in ('M 48 61 Q 62 67 76 58','M 49 65 Q 54 67 60 67','M 20 69 Q 23 68 26 69'):
        a.l(d,'#ffd393',2.1,.86)
    a.l('M 47 35 Q 58 24 67 25', '#fff1b4',2.55)


def shell(a):
    a.p('M 17 58 Q 10 51 11 42 Q 13 35 22 34 Q 20 24 29 20 L 38 21 Q 46 9 55 17 Q 64 10 72 18 '
        'L 77 25 Q 87 27 86 38 Q 94 47 84 57 Q 71 66 55 70 Z',
        ('#d3ece4','#51798c'),INK,2.2)
    a.p('M 17 58 Q 14 50 29 48 Q 43 44 57 44 Q 76 44 84 53 Q 88 67 75 76 Q 59 88 36 81 Q 18 79 17 64 Z',
        ('#88c5c6','#466d85'),INK,2.3)
    a.p('M 22 60 Q 30 49 52 48 Q 72 48 82 55 Q 75 67 56 71 Q 35 74 22 64 Z',
        ('#f8caa9','#b96c79'),'#51425b',1.5)
    a.p('M 29 61 Q 34 51 47 56 Q 54 46 68 51 Q 77 55 73 61 Q 67 71 48 68 Q 37 71 29 66 Z',
        ('#ffd9bb','#e19485'),'#d58977',1.1)
    a.l('M 21 67 Q 39 78 68 69 L 80 61', '#d6e9cd',2.2)
    for d in ('M 31 27 Q 37 37 43 44','M 44 20 Q 46 33 51 42',
        'M 58 20 Q 57 32 57 41','M 72 26 Q 71 34 65 42','M 20 39 Q 30 41 37 46'):
        a.l(d, '#6498aa',2.5)
    a.l('M 32 23 Q 38 25 38 31 M 52 20 Q 54 31 52 37 M 63 19 L 64 29', '#eefff0',1.8,.92)
    a.l('M 36 61 Q 45 57 50 60 Q 56 54 63 55', '#ffedd2',2.15)
    a.gleam(69,58,.60)


def mimic(a):
    # A crooked red crustacean pincer with a pale cut end, unlike the steak.
    a.p('M 11 70 Q 9 62 15 58 Q 18 53 27 51 L 34 52 Q 42 42 54 41 L 65 50 L 67 59 Q 66 68 55 69 '
        'L 50 66 Q 42 71 32 69 Q 29 77 22 80 Q 16 80 11 70 Z',
        ('#ee8361','#9f413c'),INK,2.3)
    a.p('M 49 42 Q 45 32 50 25 Q 57 14 69 12 L 72 15 Q 72 27 65 34 L 70 39 '
        'Q 78 40 84 33 L 87 26 Q 93 35 90 44 Q 86 58 74 63 Q 62 67 54 59 Q 48 55 49 42 Z',
        ('#ff9a6b','#a63a3d'),INK,2.15)
    a.p('M 54 37 Q 52 31 56 25 Q 62 18 67 17 Q 66 24 61 30 L 59 36 Q 67 47 75 45 Q 81 43 86 35 '
        'Q 84 53 72 56 Q 63 55 58 50 Z',('#ffc993','#dd5b4c'),None,1,.80)
    a.p('M 10 68 Q 9 62 16 60 Q 22 57 28 64 Q 29 71 24 76 Q 17 81 12 74 Z',
        ('#fff1c9','#d9ac87'),'#713f33',1.6)
    a.l('M 25 55 Q 34 57 34 67 M 36 52 Q 43 56 45 66 M 49 46 Q 49 52 54 57', '#7c3633',2.1)
    a.l('M 32 55 Q 36 54 38 57 M 39 51 Q 44 49 48 51 M 53 29 Q 57 21 66 18 M 76 48 Q 82 45 84 41',
        '#ffd39e',1.68)
    a.l('M 13 69 Q 16 63 21 66', '#fff7db',1.8)


def dragon(a):
    # Angular steak with a pale seared rind and amber veins.
    a.p('M 14 39 Q 27 26 42 24 L 63 18 Q 70 17 76 23 L 90 42 L 90 56 Q 88 64 80 69 L 59 81 '
        'Q 50 86 41 80 L 15 66 Q 10 63 10 54 L 10 47 Z',
        ('#c85a48','#692d32'),INK,2.25)
    a.p('M 10 49 Q 11 55 20 59 L 44 75 Q 49 77 58 76 L 83 63 Q 89 58 89 53 Q 90 60 84 66 L 58 81 '
        'Q 50 85 42 80 L 16 66 Q 10 63 10 54 Z',
        ('#f8d398','#bf8665'),'#713e36',1.2)
    a.p('M 14 39 Q 29 29 44 24 L 63 19 Q 70 18 76 24 L 88 41 Q 92 47 83 55 L 58 68 Q 49 73 43 67 '
        'L 16 53 Q 9 49 14 39 Z',
        ('#ef795e','#902b38'),'#f1b77e',1.4)
    a.p('M 20 42 L 45 29 Q 56 27 65 24 Q 69 23 73 27 L 83 41 Q 85 47 77 50 L 57 63 Q 51 66 43 62 L 21 50 Z',
        ('#cb423d','#822d36'))
    for d in ('M 29 38 Q 39 38 44 43 Q 50 49 56 47 L 68 39 Q 74 37 80 40',
        'M 34 51 Q 39 49 44 43 M 55 56 Q 63 53 64 47 M 62 30 Q 64 34 70 36',
        'M 49 32 L 53 35 L 51 40'):
        a.l(d, '#ffb45b',2.65)
    a.l('M 20 42 Q 24 34 37 31 M 56 65 L 70 57 M 82 47 L 85 43',
        '#ffd49b',1.65,.87)
    a.gleam(72,33,.70)


def cabbage(a):
    a.p('M 15 52 Q 7 43 15 32 L 23 31 Q 19 22 29 17 L 38 17 Q 45 9 53 14 L 61 16 Q 68 11 76 19 L 75 26 '
        'Q 83 24 88 36 L 84 46 Q 91 53 86 63 L 77 68 Q 77 78 63 81 Q 54 89 41 83 Q 27 86 23 76 Q 12 73 12 64 Z',
        ('#a5d17c','#3f754e'),'#2d4130',2.15)
    a.p('M 21 39 Q 19 29 29 24 Q 31 22 36 24 Q 41 16 51 21 Q 62 16 70 27 Q 84 30 78 43 Q 86 53 77 62 '
        'Q 76 72 64 77 Q 49 81 37 74 Q 21 76 17 63 Z',
        ('#d5eb9f','#6ca663'),None)
    a.p('M 50 29 Q 56 20 70 27 Q 76 32 72 40 L 64 56 Q 71 52 76 47 Q 80 60 65 71 Q 53 80 39 73 '
        'Q 22 66 28 52 Q 33 47 38 55 Q 31 41 37 34 Q 41 28 50 29 Z',
        ('#e2efa5','#8cb969'),'#6eaa61',1.3)
    a.p('M 44 68 Q 34 60 34 52 Q 36 44 41 45 Q 46 45 47 53 Q 54 48 55 42 Q 60 34 66 42 Q 65 51 58 57 '
        'Q 64 56 68 61 Q 61 72 51 74 Z',('#f2f1b6','#a5cd77'))
    a.l('M 52 71 Q 53 58 50 37 M 52 59 Q 42 54 38 48 M 53 58 Q 61 52 64 44 M 49 67 Q 42 64 38 60',
        '#eef5b8',1.8,.9)
    a.l('M 23 39 Q 22 29 32 25 M 56 23 Q 62 21 68 25 M 77 55 Q 77 66 68 70 M 17 60 L 21 64',
        '#dfedac',2.3,.85)
    a.l('M 22 51 Q 20 62 30 70 M 66 74 Q 55 82 43 78', '#608d51',1.6)


def potatoes(a):
    a.p('M 19 56 Q 8 48 15 35 Q 21 23 31 24 Q 42 18 53 24 Q 62 23 67 34 Q 73 46 64 57 Q 56 72 38 71 Q 27 70 19 56 Z',
        ('#efc27d','#a76c46'),INK,2)
    a.p('M 54 52 Q 59 45 69 44 Q 76 42 82 46 Q 89 49 90 60 Q 90 68 82 76 Q 77 84 66 84 Q 54 84 44 78 '
        'Q 38 72 42 65 Z',('#ecc28a','#986241'),INK,2.1)
    a.p('M 18 37 Q 27 26 37 27 Q 45 25 49 31 Q 48 36 42 37 Q 28 35 22 44 Z',('#ffe3a5','#d6a069'))
    a.p('M 57 55 Q 67 45 78 49 Q 83 52 82 56 Q 78 58 72 56 Q 65 57 58 61 Z',('#ffe4a9','#d7a675'))
    for x,y,rx,ry in ((34,44,3.4,2.2),(54,34,2.3,1.7),(25,53,1.7,1.5),(38,59,2.3,1.65),
            (69,62,3.1,2.05),(59,70,2.0,1.8),(77,72,2.75,1.6)):
        a.e(x,y,rx,ry,'#8b593e',op=.85)
        a.l(f'M {x-rx:.2f} {y+ry:.2f} Q {x:.2f} {y+ry+1.3:.2f} {x+rx:.2f} {y+ry:.2f}',
            '#f7d694',1.20,.72)
    for x,y,r in ((22,40,.9),(27,32,.8),(58,42,1.2),(31,59,1.0),(50,52,1.25),
                  (71,51,1.1),(82,60,1.2),(53,73,.85),(75,78,.8),(65,75,1.1)):
        a.e(x,y,r,r*.77,'#a76b44',op=.82)


def carrot(a):
    for d,f in [
       ('M 67 38 Q 56 30 56 15 Q 66 4 72 12 L 75 30 L 70 40 Z',('#bbd573','#518648')),
       ('M 71 38 Q 69 17 82 9 Q 90 10 88 20 Q 86 31 76 43 Z',('#d4db7d','#609347')),
       ('M 72 40 Q 79 27 94 27 Q 96 34 91 40 L 77 47 Z',('#b7ca62','#4d7d3c'))]:
        a.p(d,f,'#39492a',1.8)
    a.l('M 64 16 Q 69 27 68 34 M 84 14 L 76 37 M 89 33 L 77 39', '#e5eca4',1.7)
    a.p('M 10 83 Q 12 73 26 54 L 47 31 Q 58 23 69 28 Q 82 35 80 46 Q 78 57 65 61 '
        'L 32 77 Q 13 90 10 83 Z',('#ffbc56','#c45a36'),'#573224',2.3)
    a.p('M 12 82 Q 25 70 49 54 Q 69 47 75 37 Q 81 50 65 60 L 32 77 Q 20 84 12 84 Z',
        ('#e58b36','#b54c30'),None)
    a.p('M 24 66 Q 35 49 52 34 Q 60 28 67 32 Q 70 38 60 42 L 43 53 Z',
        ('#ffe187','#ed9b46'),None,1,.88)
    a.l('M 29 63 L 36 67 M 38 50 Q 42 54 47 56 M 48 41 L 55 46 M 63 42 Q 66 44 68 47 M 21 74 L 24 77',
        '#ac542d',2.15)
    a.l('M 43 45 Q 51 36 60 34 M 62 55 L 71 50', '#ffe399',1.7,.9)


def onion(a):
    a.p('M 39 30 L 36 21 Q 40 21 43 23 L 43 11 Q 49 12 51 21 L 58 14 Q 61 21 57 30 Z',
        ('#e7bd7d','#7f7847'),'#533d27',1.6)
    a.p('M 45 26 L 56 26 Q 61 36 74 44 Q 86 51 85 62 Q 83 77 68 82 Q 53 89 37 83 Q 15 81 13 65 '
        'Q 12 52 24 44 Q 38 35 45 26 Z',
        ('#ffe09a','#ce854d'),'#613d29',2.15)
    a.p('M 47 29 Q 34 41 30 48 Q 22 62 30 74 Q 36 82 45 82 Q 51 76 51 62 L 52 47 Q 52 39 52 30 Z',
        ('#fff2bd','#df9d5d'),None,1,.78)
    a.p('M 54 30 Q 56 40 65 50 Q 72 60 69 73 L 63 81 Q 80 77 82 66 Q 84 56 73 48 Q 61 40 57 30 Z',
        ('#f5bd6d','#bd6d43'),None,1,.84)
    a.l('M 46 33 Q 29 50 31 65 Q 31 73 35 78 M 49 35 Q 44 55 45 66 Q 44 77 45 80 '
        'M 54 38 Q 56 54 57 65 Q 57 74 55 80 M 58 39 Q 69 51 70 64 Q 70 72 66 78', '#c98852',1.5,.77)
    a.l('M 23 56 Q 27 49 32 45 M 28 68 L 31 74 M 63 55 Q 69 60 68 65', '#fff0ae',2.0,.86)
    a.l('M 41 81 Q 42 86 37 88 M 47 83 L 43 91 M 53 84 L 52 92 M 60 82 Q 59 87 64 89',
        '#915634',1.9)


def basket(a):
    a.p('M 12 54 Q 19 38 48 41 Q 77 38 86 53 L 82 66 Q 72 74 47 74 Q 22 73 13 66 Z',
        ('#bc8551','#6f462f'),INK,2.2)
    a.p('M 16 53 Q 22 44 49 45 Q 75 43 82 53 Q 77 61 49 63 Q 20 62 16 53 Z',
        ('#7f4f35','#523327'),'#f1bf72',1.4)


def wicker(a,badge):
    a.p('M 13 58 Q 34 63 49 63 Q 67 63 83 58 Q 79 80 68 85 Q 57 90 48 90 Q 22 89 19 79 Z',
        ('#d69c5c','#875335'),INK,2.2)
    a.p('M 13 55 Q 24 62 48 62 Q 72 62 84 55 Q 88 58 84 61 Q 72 68 48 69 Q 25 69 13 62 Q 10 59 13 55 Z',
        ('#f7cf83','#bc8149'),INK,1.5)
    a.l('M 23 74 Q 46 84 73 73 M 26 79 Q 46 87 68 80', '#6e4630',1.65,.86)
    for j in range(9):
        x=23+j*6
        a.l(f'M {x} {64+2*math.sin(j/8*math.pi):.2f} Q {x+1} 77 {24+j*6:.2f} {81+3*math.sin(j/8*math.pi):.2f}',
             '#f0bc76',1.7,.91)
    # A little indicator rosette at the front, with no glyph or writing.
    a.p('M 43 66 L 54 66 L 59 71 L 56 79 L 49 83 L 42 79 L 39 71 Z',badge,'#6e472e',1.6)
    a.p('M 49 69 L 54 73 L 49 78 L 44 73 Z','#ffdf97',None,1,.9)


def pack_jelly(a):
    basket(a)
    with a.place(13,14,.53):jelly(a)
    with a.place(32,7,.56):cabbage(a)
    with a.place(48,21,.43):jelly(a)
    wicker(a,'#548943')


def pack_mushrooms(a):
    basket(a)
    with a.place(13,4,.61):shrooms(a)
    with a.place(48,22,.36):potatoes(a)
    with a.place(40,22,.44):onion(a)
    wicker(a,'#ab503f')


def pack_veg(a):
    basket(a)
    with a.place(31,8,.57):carrot(a)
    with a.place(7,14,.59):cabbage(a)
    with a.place(47,28,.39):potatoes(a)
    with a.place(32,21,.42):onion(a)
    wicker(a,'#bc893e')


def cleaver(a):
    # Broad kitchen blade, soft engraved line and oak/rivet handle.
    a.p('M 18 73 L 41 55 L 48 56 L 54 63 L 28 85 Q 23 89 17 85 L 13 81 Q 12 77 18 73 Z',
        ('#be805c','#653835'),INK,2.25)
    a.p('M 16 77 L 40 58 Q 45 57 48 60 L 48 63 L 25 83 Q 21 84 16 81 Z',
        ('#e0a674','#a45d48'),None)
    a.p('M 36 57 L 44 51 L 54 60 L 48 67 Z',('#deb377','#92623b'),INK,1.5)
    a.p('M 35 53 L 65 15 Q 69 11 74 14 L 89 28 L 91 37 Q 90 43 86 47 L 62 75 Q 55 77 48 70 Z',
        ('#e5e8df','#637b88'),'#2c3a44',2.55)
    a.p('M 39 52 L 66 17 Q 69 14 73 17 L 88 32 L 64 57 L 51 66 Z',
        ('#eeeee2','#a5b8bf'),None)
    a.p('M 51 66 L 63 57 L 88 32 L 89 38 Q 87 44 84 47 L 61 73 Q 55 74 51 69 Z',
        ('#c7d9d8','#768a9a'),None)
    a.l('M 54 69 Q 59 72 62 69 L 84 43 L 88 37 M 42 51 L 64 23', '#f7f8ed',2.2)
    a.e(73,24,4.15,3.9,'#556d7d','#f4eeca',1.9)
    for x,y in ((22,78),(32,69)):
        a.e(x,y,2.1,2.1,('#fff2b8','#ac7f52'),'#764630',.85)
    a.gleam(84,37,.70)


def hammer(a):
    # Forged hammer with a stout square head and a cinched oxblood handle.
    a.p('M 18 74 L 52 36 L 61 44 L 29 85 Q 26 88 21 86 L 16 82 Q 15 78 18 74 Z',
        ('#c78a59','#6e4331'),INK,2.2)
    a.p('M 17 75 L 30 61 L 40 70 L 28 86 Q 23 88 17 84 Q 13 79 17 75 Z',
        ('#b7654f','#612b30'),INK,1.85)
    a.l('M 20 75 L 29 73 M 23 70 L 34 68 M 18 81 L 27 79', '#d1a56b',2.0,.91)
    a.p('M 32 26 L 47 9 Q 50 7 54 10 L 64 18 L 75 24 L 91 34 L 91 45 L 81 58 Q 78 60 73 58 '
        'L 62 49 L 53 44 L 37 36 Z',
        ('#b9ccd0','#52646f'),INK,2.3)
    a.p('M 32 26 L 47 9 Q 50 8 54 11 L 63 20 L 49 35 L 36 32 Z',
        ('#e2e6d9','#839ca8'),None)
    a.p('M 50 35 L 64 20 L 75 25 L 90 35 L 81 48 L 67 44 Z',
        ('#b1bfc2','#6b8592'),'#566d78',1.3)
    a.p('M 76 38 L 86 28 L 93 34 L 93 43 L 82 56 Q 78 60 74 55 L 69 51 Z',
        ('#e8c995','#9d754e'),'#654d40',1.7)
    a.p('M 78 43 L 88 33 L 92 36 L 92 43 L 81 54 L 75 52 Z',
        ('#c3d1cb','#748490'),None)
    a.l('M 49 11 L 37 26 L 44 30 M 70 41 L 79 44 L 89 34', '#fff2cf',1.9)
    a.e(58,33,2.3,1.9,'#e6be7a','#516873',.95)
    a.l('M 36 59 L 49 43', '#f5c181',1.7)


def shield(a):
    # A copper-rimmed wooden shield, recognisable from the shop display boss.
    a.p('M 15 42 Q 23 17 45 12 Q 68 7 82 24 Q 91 39 83 60 Q 74 80 54 87 Q 31 91 17 74 Q 9 61 15 42 Z',
        ('#ecc47c','#855234'),INK,2.35)
    a.p('M 20 43 Q 29 19 49 17 Q 67 14 78 27 Q 85 40 78 58 Q 71 75 53 81 Q 34 84 22 70 Q 16 60 20 43 Z',
        ('#af7652','#553b33'),'#f4cb7c',1.7)
    a.p('M 22 48 Q 34 25 50 23 Q 65 19 72 31 Q 59 46 45 62 L 30 73 Q 22 66 22 57 Z',
        ('#ba8d63','#744732'),None)
    a.l('M 28 36 L 66 74 M 32 27 L 74 65 M 42 21 L 78 55 M 21 49 L 57 79',
        '#4d3c34',2.3,.75)
    a.l('M 29 38 L 62 72 M 44 24 L 75 53 M 25 51 L 54 77',
        '#dba26b',1.12,.7)
    a.e(50,48,17.5,18.1,('#f4d696','#946541'),'#654632',2.05)
    a.e(50,47,12.8,13.2,('#d5d7c3','#758b8d'),'#654936',1.2)
    a.e(48,45,8.7,8.9,('#eeefe0','#91a4a0'),None)
    a.l('M 42 45 Q 44 39 49 38 M 22 37 Q 30 23 43 19 M 25 75 Q 32 82 39 83',
        '#fff0b9',2.0,.85)
    for x,y in ((58,19),(77,34),(72,66),(45,81),(23,59),(29,32)):
        a.e(x,y,2.45,2.4,('#ffe2a7','#aa6a39'),'#664832',.95)


def coin(a):
    # Merchant's balance stamp, based on his minted portrait prop but simplified.
    a.e(49,51,36,34,('#d99650','#86532d'),INK,2.15)
    a.e(47,46,35,31,('#ffe498','#ba7135'),'#774c2e',2.1)
    a.e(47,46,28.8,25.2,('#ebbd64','#b67939'),'#ffdf9c',1.7)
    a.e(47,46,25,22,('#ce9248','#9d623a'),'#9f6f3c',1.15)
    a.l('M 47 29 L 47 59 M 37 61 L 58 61 M 31 35 L 62 35', '#ffebaa',2.5)
    for x in (32,62):
        a.l(f'M {x} 35 L {x-6} 47 L {x+6} 47 L {x} 35','#f9d991',1.43)
        a.p(f'M {x-7} 47 Q {x} 56 {x+7} 47 Z','#ffdc88','#98603a',.85)
    for i in range(8):
        t=math.pi*(i+1)/10
        x,y=49-34*math.cos(t),53+30*math.sin(t)
        a.l(f'M {x:.3f} {y:.3f} L {x-1.4:.3f} {y-3.6:.3f}','#f3ba69',1.2,.88)
    a.l('M 18 35 Q 25 25 36 21 M 62 25 Q 72 29 77 38','#fff5c6',2.0,.9)
    a.gleam(21,25,1.0)


def elixir(a):
    # The hotbar's pink healing flask, with the merchant's brass trim.
    a.p('M 38 17 L 58 17 L 59 32 C 85 43 88 77 58 84 Q 48 87 38 84 C 8 77 11 43 37 32 Z',
        ('#e4ffff','#638ba2'),INK,2.3)
    a.p('M 23 53 Q 35 47 48 51 Q 63 55 73 51 C 82 86 15 94 23 53 Z',
        ('#ff7798','#ab1d50'),'#82374b',1.2)
    a.e(48,52,25,4,'#ff97af','#f35a81',1)
    a.p('M 36 9 Q 47 5 60 9 L 57 23 L 39 23 Z',('#dd9958','#7c3d22'),INK,2)
    a.e(48,10,12,3,'#f2bd74',INK,1.5)
    a.p('M 33 19 Q 48 22 63 19 L 62 27 Q 48 32 34 27 Z',('#fff5ad','#c58536'),INK,2)
    a.p('M 44 56 L 52 56 L 52 62 L 59 62 L 59 69 L 52 69 L 52 76 L 44 76 L 44 69 L 37 69 L 37 62 L 44 62 Z',
        '#fff5cd','#b43b52',1)
    a.l('M 38 37 Q 28 42 26 49 M 26 57 Q 25 65 31 70','#fffde7',3)
    a.gleam(67,41,.9)


ITEMS = (
    ('Jelly',pack_jelly), ('Mushroom',pack_mushrooms), ('Vegetables',pack_veg),
    ('Cleaver',cleaver), ('Hammer',hammer), ('Shield',shield),
    ('SlimeJelly',jelly), ('MushroomLegs',shrooms), ('MandrakeRoot',mandrake),
    ('BasiliskMeat',basilisk), ('ShellfishMeat',shell), ('MimicMeat',mimic),
    ('DragonMeat',dragon), ('Cabbage',cabbage), ('Potato',potatoes),
    ('Carrot',carrot), ('Onion',onion), ('Coin',coin), ('Elixir',elixir),
)

FOLD = """folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData:
  assetBundleName:
  assetBundleVariant:
"""
TEXTURE = """TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  isReadable: 0
  streamingMipmaps: 0
  textureFormat: 1
  maxTextureSize: 256
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 256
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
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def meta(path,body):
    # Never replace existing metadata or break a Unity reference on a rebuild.
    identifier=hashlib.sha256(('Podz merchant illustration '+path.relative_to(ROOT).as_posix()).encode()).hexdigest()[:32]
    try:
        with Path(str(path)+'.meta').open('x',encoding='utf-8',newline='\n') as f:
            f.write(f'fileFormatVersion: 2\nguid: {identifier}\n'+body)
    except FileExistsError:
        pass


def preview(icons):
    sheet=Image.new('RGB',(1140,676),'#101e1a')
    d=ImageDraw.Draw(sheet)
    try:
        small=ImageFont.load_default(size=15)
        title=ImageFont.load_default(size=22)
        tiny=ImageFont.load_default(size=12)
    except TypeError:
        small=title=tiny=ImageFont.load_default()
    d.text((30,15),"G O L D T O O T H   /   M E R C H A N T   I C O N S", fill='#ebd299', font=title)
    for index,(name,image) in enumerate(icons.items()):
        x=27+171*(index%6);y=50+138*(index//6)
        d.rounded_rectangle((x,y,x+159,y+126),radius=10,fill='#234235',outline='#887044',width=1)
        d.rounded_rectangle((x+7,y+7,x+152,y+119),radius=8,outline='#365344',width=1)
        much=image.resize((99,99),Image.Resampling.LANCZOS)
        sheet.paste(much,(x+31,y+5),much)
        d.text((x+80,y+109),name,anchor='mm',fill='#f2e0b6',font=small)
    d.text((32,611),"32 px  /  same alpha at menu scale", fill='#d6b97b', font=tiny)
    for index,im in enumerate(icons.values()):
        x=35+57*index
        d.rounded_rectangle((x,625,x+35,660),radius=5,fill='#213b30')
        thumb=im.resize((32,32),Image.Resampling.LANCZOS)
        sheet.paste(thumb,(x+2,627),thumb)
    sheet.save(HERE/'MerchantIcons-preview.png',optimize=True)


def main():
    DEST.mkdir(exist_ok=True,parents=True)
    VECTORS.mkdir(exist_ok=True)
    for folder in (ART,ART/'Resources',DEST):
        meta(folder,FOLD)
    imgs={}
    fingerprints=set()
    for name,fn in ITEMS:
        tile=Tile(name)
        with tile.place(2.6,2.6,.945):
            tile.shadow()
            fn(tile)
        png=tile.raster()
        alpha=np.array(png.getchannel('A'))
        x1,y1,x2,y2=Image.fromarray((alpha>190).astype('uint8')).getbbox()
        assert 4<=x1<x2<=OUTPUT-3 and 4<=y1<y2<=OUTPUT-3,(name,x1,y1,x2,y2)
        strength=float(np.mean(alpha>190))
        assert .17<strength<.65,(name,strength)
        edge=np.r_[alpha[0],alpha[-1],alpha[:,0],alpha[:,-1]]
        assert (edge == 0).all(),name
        key=hashlib.sha256(png.tobytes()).hexdigest()
        assert key not in fingerprints,name
        fingerprints.add(key)
        tile.svg(VECTORS/(name+'.svg'))
        path=DEST/(name+'.png')
        meta(path,TEXTURE)
        png.save(path,optimize=True)
        imgs[name]=png
        print(name.lower(),png.size,(x1,y1,x2,y2),f'opaque={strength:.2%}',flush=True)
    preview(imgs)
    print(f"{len(imgs)} PNGs, editable SVGs, stable metas, preview",flush=True)


if __name__ == '__main__':
    main()
