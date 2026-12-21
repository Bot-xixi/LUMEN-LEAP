from PIL import Image, ImageDraw, ImageFont, ImageFilter
import math, random, os
ART='Assets/Resources/Art/'
out=ART
W=H=512
FONT_CN=r'C:\Windows\Fonts\msyhbd.ttc'
FONT_EN=r'C:\Windows\Fonts\bahnschrift.ttf'

def font(path,size): return ImageFont.truetype(path,size)
def vgrad(top,bottom):
    im=Image.new('RGB',(W,H),top); d=ImageDraw.Draw(im)
    for y in range(H):
        t=y/H
        c=tuple(int(top[i]*(1-t)+bottom[i]*t) for i in range(3))
        d.line([(0,y),(W,y)],fill=c)
    return im

def stars(d,n,seed,cols):
    rnd=random.Random(seed)
    for _ in range(n):
        x=rnd.randrange(W); y=rnd.randrange(H); r=rnd.choice([1,1,1,2,2,3])
        bc=rnd.choice(cols); col=(bc[0],bc[1],bc[2],rnd.randrange(70,200))
        d.ellipse([x-r,y-r,x+r,y+r],fill=col)

def center(d,txt,y,f,fill,spacing=0):
    bb=d.textbbox((0,0),txt,font=f); w=bb[2]-bb[0]
    d.text(((W-w)//2,y),txt,font=f,fill=fill)

def jacket_neon():
    im=vgrad((8,10,30),(18,8,50)); d=ImageDraw.Draw(im,'RGBA')
    stars(d,70,11,[(120,220,255,255),(255,120,180,255),(180,160,255,255)])
    # synthwave sun
    for i,r in enumerate(range(160,40,-20)):
        a=170-i*18
        d.ellipse([256-r,260-r,256+r,260+r],fill=(255,92,150, max(0,a)))
    # horizon grid
    for i in range(10):
        y=350+i*i*1.9
        d.line([(0,y),(512,y)],fill=(100,230,255,90),width=1)
    for i in range(-8,9):
        d.line([(256+i*30,350),(256+i*110,512)],fill=(100,230,255,70),width=1)
    # skyline
    rnd=random.Random(4)
    x=0
    while x<W:
        w=rnd.randrange(14,34); h=rnd.randrange(30,110)
        col=rnd.choice([(20,45,100,220),(50,20,90,220),(80,30,110,200)])
        d.rectangle([x,350-h,x+w,352],fill=col)
        for j in range(h//18):
            d.rectangle([x+w*0.25,350-h+(j*16)+5,x+w*0.75,350-h+(j*16)+8],fill=(90,235,255,60))
        x+=w+rnd.randrange(2,7)
    center(d,'霓虹起跑',52,font(FONT_CN,82),(240,250,255,255))
    center(d,'N E O N   W A R M U P',190,font(FONT_EN,26),(80,235,255,255))
    d.rounded_rectangle([176,442,336,486],radius=20,fill=(6,14,36,210),outline=(62,220,255,200),width=2)
    center(d,'112 BPM  ·  HIGH',451,font(FONT_EN,20),(220,245,255,255))
    im.convert('RGB').save(out+'jacket-neon-warmup.png'); print('neon')

def jacket_lumen():
    im=vgrad((5,10,36),(5,24,62)); d=ImageDraw.Draw(im,'RGBA')
    # radial orbits
    for i,r in enumerate([230,180,130]):
        d.ellipse([256-r,256-r,256+r,256+r],outline=(62,220,255,70-i*14),width=3)
    stars(d,60,21,[(120,230,255,255),(220,235,255,255),(150,160,255,255)])
    # light track ray behind heroine
    for k in range(-4,5):
        d.line([(256+k*8,180),(256+k*70,512)],fill=(62,220,255,36),width=2)
    # portraits
    try:
        p=Image.open(ART+'fish_portrait.png').convert('RGBA').resize((360,360))
        glow=Image.new('RGBA',(W,H),(0,0,0,0)); gd=ImageDraw.Draw(glow); gd.ellipse([66,150,446,530],fill=(62,170,255,90)); glow=glow.filter(ImageFilter.GaussianBlur(38)); im=Image.alpha_composite(im.convert('RGBA'),glow); d=ImageDraw.Draw(im,'RGBA')
        im.paste(p,(76,152),p); d=ImageDraw.Draw(im,'RGBA')
    except Exception as e: print(e)
    center(d,'鲸跃光轨',28,font(FONT_CN,86),(245,250,255,255))
    center(d,'L U M E N   L E A P',140,font(FONT_EN,26),(62,220,255,255))
    d.rounded_rectangle([176,448,336,492],radius=20,fill=(6,14,36,210),outline=(62,220,255,200),width=2)
    center(d,'128 BPM  ·  MAX',457,font(FONT_EN,20),(220,245,255,255))
    im.convert('RGB').save(out+'jacket-lumen-leap.png'); print('lumen')

def jacket_overclock():
    im=vgrad((22,6,40),(56,5,42)); d=ImageDraw.Draw(im,'RGBA')
    rnd=random.Random(31)
    # stars
    stars(d,90,31,[(255,120,180,255),(190,150,255,255),(90,220,255,255)])
    # speed streaks
    for i in range(46):
        a=rnd.random()*math.pi*2; r1=rnd.randrange(20,120); r2=rnd.randrange(200,420)
        x1=256+math.cos(a)*r1; y1=256+math.sin(a)*r1; x2=256+math.cos(a)*r2; y2=256+math.sin(a)*r2
        d.line([(x1,y1),(x2,y2)],fill=(255,90,150, rnd.randrange(25,80)),width=rnd.choice([1,1,2]))
    # hexagon frame
    pts=[(256+190*math.cos(math.pi/3*i+math.pi/6),256+190*math.sin(math.pi/3*i+math.pi/6)) for i in range(6)]
    d.polygon(pts,outline=(255,91,141,200),width=4)
    pts2=[(256+150*math.cos(math.pi/3*i+math.pi/6),256+150*math.sin(math.pi/3*i+math.pi/6)) for i in range(6)]
    d.polygon(pts2,outline=(155,123,255,140),width=2)
    # bolt / speed emblem
    bolt=[(276,130),(200,272),(252,272),(222,392),(330,238),(278,238)]
    d.polygon(bolt,fill=(255,211,92,235))
    center(d,'超频星海',28,font(FONT_CN,84),(250,244,255,255))
    center(d,'O V E R C L O C K   N E B U L A',140,font(FONT_EN,24),(255,120,180,255))
    d.rounded_rectangle([166,448,346,492],radius=20,fill=(16,6,30,215),outline=(255,91,141,200),width=2)
    center(d,'150 BPM  ·  MAX',457,font(FONT_EN,20),(255,224,235,255))
    im.convert('RGB').save(out+'jacket-overclock-nebula.png'); print('overclock')

jacket_neon(); jacket_lumen(); jacket_overclock()
