from PIL import Image, ImageDraw
import math, os
S = 1024
# ---------- fondo degradado ----------
# gradiente diagonal azul oscuro -> azul
bg = Image.new('RGBA', (S, S), (0,0,0,0))
px = bg.load()
for y in range(S):
    for x in range(S):
        t = (x + y) / (2.0 * (S - 1))
        # interpolación en dos tramos para un azul más rico
        if t < 0.55:
            u = t / 0.55
            r = int(9 + (8 - 9) * u); g = int(30 + (74 - 30) * u); b = int(58 + (160 - 58) * u)
        else:
            u = (t - 0.55) / 0.45
            r = int(8 + (14 - 8) * u); g = int(74 + (165 - 74) * u); b = int(160 + (225 - 160) * u)
        px[x, y] = (r, g, b, 255)
img = Image.new('RGBA', (S, S), (0,0,0,0))
mask = Image.new('L', (S, S), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle((28, 28, S-28, S-28), radius=220, fill=255)
img.paste(bg, (0,0), mask)
d = ImageDraw.Draw(img)
# borde interior sutil
d.rounded_rectangle((46, 46, S-46, S-46), radius=205, outline=(90, 170, 255, 110), width=10)

# ---------- burbuja blanca ----------
bubble = Image.new('RGBA', (S, S), (0,0,0,0))
bd = ImageDraw.Draw(bubble)
bd.rounded_rectangle((150, 180, 870, 700), radius=140, fill=(248, 250, 252, 255))
bd.polygon([(300, 690), (220, 880), (490, 700)], fill=(248, 250, 252, 255))
# pegar burbuja con una ligera sombra
shadow = Image.new('RGBA', (S, S), (0,0,0,0))
sd = ImageDraw.Draw(shadow)
sd.rounded_rectangle((150+18, 180+22, 870+18, 700+22), radius=140, fill=(0, 0, 0, 80))
sd.polygon([(300+18, 690+22), (220+18, 880+22), (490+18, 700+22)], fill=(0, 0, 0, 80))
img.alpha_composite(shadow)
img.alpha_composite(bubble)
d = ImageDraw.Draw(img)

# ---------- engranaje ----------
cx, cy = 512, 442
outer, root, hole = 165, 122, 64
gear = Image.new('RGBA', (S, S), (0,0,0,0))
gd = ImageDraw.Draw(gear)
pts = []
teeth = 8
for i in range(teeth * 2):
    ang = -math.pi/2 + i * math.pi / teeth
    r = outer if i % 2 == 0 else root
    # dientes un poco más anchos en la punta
    if i % 2 == 0:
        for da in (-0.13, 0.13):
            a = ang + da
            pts.append((cx + r*math.cos(a), cy + r*math.sin(a)))
    else:
        a = ang
        pts.append((cx + r*math.cos(a), cy + r*math.sin(a)))
gd.polygon(pts, fill=(11, 59, 112, 255))
gd.ellipse((cx-hole, cy-hole, cx+hole, cy+hole), fill=(248, 250, 252, 255))
# pequeño aro interior
gd.ellipse((cx-30, cy-30, cx+30, cy+30), outline=(11, 59, 112, 255), width=10)
img.alpha_composite(gear)

# ---------- destello IA naranja ----------
def star(cx, cy, outer, inner, points=4, rot=-math.pi/2):
    pts = []
    for i in range(points*2):
        ang = rot + i * math.pi / points
        r = outer if i % 2 == 0 else inner
        pts.append((cx + r*math.cos(ang), cy + r*math.sin(ang)))
    return pts
sx, sy = 818, 190
d.polygon(star(sx, sy, 148, 42), fill=(255, 138, 0, 255))
d.polygon(star(sx, sy, 82, 22), fill=(255, 255, 255, 255))

# ---------- guardar ----------
os.makedirs('.', exist_ok=True)
base = img.resize((512, 512), Image.LANCZOS)
base.save('TIAgentAI.png')
base.save('TIAgentAI.ico', format='ICO', sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
# hoja de contacto
sizes = [16,24,32,48,64,128,256]
sheet = Image.new('RGBA', (sum(sizes)+20*len(sizes), 300), (243,244,246,255))
x = 10
for s in sizes:
    im = base.resize((s,s), Image.LANCZOS)
    sheet.alpha_composite(im, (x, 20))
    x += s + 20
sheet.save('icon_sizes.png')
print('iconos generados', base.size)
