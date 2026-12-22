"""Regenerate Luma's bundled artwork. Requires Pillow and numpy; not needed for builds."""
from pathlib import Path
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

assets = Path(__file__).resolve().parents[1] / 'Assets'
assets.mkdir(exist_ok=True)


def rgb(color):
    return np.array(list(bytes.fromhex(color)), dtype=np.float32)


def logo():
    m = 1024
    canvas = Image.new('RGBA', (m, m))
    for angle, c in zip((0, 90, 180, 270), ('E0D9FF', 'A293FF', '6E61F7', '8FF5E4')):
        leaf = Image.new('RGBA', (m, m))
        draw = ImageDraw.Draw(leaf)
        p = []
        for a, b, c1, d in [((537, 430), (557, 116), (603, 52), (931, 42)), ((931, 42), (1002, 40), (995, 103), (980, 182)), ((980, 182), (914, 456), (840, 443), (598, 476)), ((598, 476), (560, 482), (535, 463), (537, 430))]:
            for t in np.linspace(0, 1, 70):
                p.append(tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c1[k]+t**3*d[k] for k in (0, 1)))
        draw.polygon(p, '#' + c)
        canvas = Image.alpha_composite(canvas, leaf.rotate(angle))
    canvas.resize((256, 256), Image.Resampling.LANCZOS).save(assets / 'mark.png')
    base = Image.new('RGBA', (m, m))
    ImageDraw.Draw(base).rounded_rectangle((0, 0, m-1, m-1), 268, '#19172F')
    base.alpha_composite(canvas.resize((746, 746), Image.Resampling.LANCZOS), (139, 139))
    base.save(assets / 'Luma.ico', sizes=[(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)])


def panorama(name, colors, seed):
    random.seed(seed)
    rng = np.random.default_rng(seed)
    W, H = 3200, 1800
    x = np.arange(W, dtype=np.float32)[None, :] / W
    y = np.arange(H, dtype=np.float32)[:, None] / H
    deep, mid, ice, horizon, light, rock = [rgb(h) for h in colors.split()]

    def blend(a, b, mask):
        return a + (b-a)*np.clip(mask, 0, 1)[..., None]

    def noise(w, h):
        a = Image.fromarray(rng.normal(size=(h, w)).astype('f'))
        return np.asarray(a.resize((W, H), Image.Resampling.BICUBIC))

    def ridge(n, freq=1, decay=.55):
        z = 0
        for i in range(n):
            k = 2**i*freq+2
            z += np.interp(x, np.linspace(0, 1, k), rng.normal(size=k)) * decay**i
        return z.astype('f')

    center = .702
    dx, dy = (x-center)*W/H, y-.409
    d = np.sqrt(dx*dx+dy*dy)
    haze = .35*noise(5, 6)+.17*noise(11, 14)+.08*noise(21, 27)+.04*noise(50, 70)
    sky = blend(deep, mid, y*1.29+.20*haze)
    sky = blend(sky, ice, .64*np.exp(-((y-.526)**2/.018+dx**2/.38)) + .12*haze)
    glow = np.exp(-((y-.618)**2/.007+dx**2/.32))
    sky = blend(sky, horizon, glow*.92)
    for i in range(3):
        ribbon = y-.14-.14*np.sin(x*5.3+1.6+i*.54)-.20*(1-x)+.03*haze
        sky += ice * (.077*(1+.34*haze)*np.exp(-np.abs(ribbon)**1.45*28))[...,None]
    dust = np.exp(-np.abs(y+.43*x-.48)*9) * np.abs(haze+noise(90, 160)*.135)
    sky += ice*(dust*.17)[...,None]
    sky += ice*(.39*np.exp(-np.abs(d-.152)*12))[...,None]
    stars = Image.new('RGB', (W, H))
    draw = ImageDraw.Draw(stars)
    for i in range(7600):
        sx, sy = random.randrange(W), random.randrange(round(H*.6))
        a = int(random.uniform(15, 196)*max(.04, 1-sy/(H*.59))**.45)
        size = random.choices([0,1,2], [76,23,1])[0]
        draw.ellipse((sx-size,sy-size,sx+size+1,sy+size+1), fill=(a,a,min(250,a+15)))
        if size == 2:
            draw.line((sx-6,sy,sx+6,sy), fill=(a,)*3)
            draw.line((sx,sy-6,sx,sy+6), fill=(a,)*3)
    sky += np.asarray(stars.filter(ImageFilter.GaussianBlur(.6)))
    r = .153
    lit = np.clip(.45+dx*2.4-dy*3, .11, 1)
    planet = blend(deep*.83, mid, .25+lit*.38+haze*.18)
    planet += ice*(.15*np.exp(-np.abs(d-r)*48) + lit*np.exp(-np.abs(d-r)*210))[...,None]
    planet = blend(planet, horizon, np.exp(-np.abs(y-.585)*13)*.57)
    sky = blend(sky, planet, (r-d)*H)
    sky += light * (np.exp(-np.abs(d-r)*830)*lit)[...,None]
    # Inclined rings, with the rear arc disappearing behind the planet.
    u, v = dx*.964-dy*.265, dy*.964+dx*.265
    rd = np.sqrt(u*u+(v*5.2)**2)
    rings = (.32*np.exp(-np.abs(rd-.283)*480)+.43*np.exp(-np.abs(rd-.268)*90)+.17*np.exp(-np.abs(rd-.223)*210))
    rings *= ((v>0)|(d>r)) * (1+.14*np.sin(rd*1350))
    sky += light*rings[...,None]
    sky = blend(sky, light, .8*np.exp(-((y-.59)**2*380+dx**2*7)))
    wisps = noise(11, 130)*.6+noise(32, 280)*.27+noise(80, 510)*.13
    sky += (np.clip(wisps-.45, 0, 1)*np.exp(-np.abs(y-.545)*23)*.33)[...,None]*light
    water = .694
    for i in range(7):
        z = i/6
        edge = np.abs(x-.65)**1.2
        line = .56+z*.142 - edge*(.36+.18*np.cos(z*9)) + (.012+edge*.042)*ridge(10,5+i, .60)
        line = np.maximum(.21, line)
        tint = blend(mid*.73, rock, np.array(z))
        fog = np.exp(-np.abs(dx)*2.8)*(1-z)**1.5
        tint = blend(tint, horizon, fog*.79+.18*(1-z))
        texture = noise(260, 28)*.6 + noise(800, 85)*.4
        mountain = tint + (np.clip(.22+texture*.24,0,1) * np.exp(-np.abs(y-line)*30)*(1-z)*.21)[...,None]*ice
        sky = blend(sky, mountain, (y-line)*H)
        sky = blend(sky, ice, .22*np.exp(-np.abs(y-.586-.021*i)*34)*(1-z*.65)*(.90+wisps*.24))
    # Rippling lake, reflected silhouettes, glints from the horizon.
    ripple = noise(85, H)*.58+noise(37, H//2)*.30+noise(12, H//4)*.12
    depth = np.maximum(0, (y-water)/(1-water))
    refl_y = (2*water-y+ripple*(.002+.028*depth))*H
    refl = sky[np.clip(refl_y.astype('i'), 0, H-1),np.arange(W)[None,:]]
    sky = blend(sky, refl*.79+mid*.12, (y-water)*H)
    sky += (np.exp(-np.abs(dx+.06*ripple)*6-depth*4) * (y>=water)*(.32+ripple*.22))[...,None]*horizon
    sky = blend(sky, rock, depth*.74)
    for i in range(3):
        shore = .742+i*.083+ridge(8,6,.6)*.012 - np.abs(x-.58)*(.19+i*.09)
        shore += .31*np.exp(-np.abs(x-.6)*4)
        side = blend(rock, mid, np.array(.147-i*.065))
        sky = blend(sky, side, (y-shore)*H)
    base = Image.fromarray(np.clip(sky+rng.normal(0,1.15,(H,W,1)),0,255).astype('uint8'))
    draw = ImageDraw.Draw(base)
    for j in range(1650):
        k = random.randrange(W)
        sy = int(H*shore[0,k])+4
        if sy>H+50: continue
        ht = random.randint(8, 120) * (.22+abs(k/W-.56)*2)**3
        fill = tuple(int(c) for c in rock*.88)
        draw.line((k,sy-ht,k,sy+9), fill=fill, width=max(1,int(ht/52)))
        for i in range(16):
            v = (i+1)/17
            w = ht*(v+.18)*random.uniform(.05,.115)
            oy = sy-ht+v*ht*.92
            draw.polygon((k,oy-ht*.14,k-w,oy+ht*.10,k,oy+ht*.055,k+w,oy+ht*.08),fill=fill)
    base.save(assets / (name+'.jpg'), quality=94, subsampling=0, optimize=True)
    base.thumbnail((960, 540))
    base.save(assets / (name+'-small.jpg'), quality=92)


if __name__ == '__main__':
    logo()
    panorama('Orbit', '070C25 373871 9586FF FF9BB1 FFF3CE 070B1A', 53)
    panorama('Laguna', '031324 084052 29CCC7 84F3D7 FFE9BD 041019', 14)
    panorama('Senja', '1C1029 673654 DF717F FFAB5F FFF7BB 170D19', 47)
