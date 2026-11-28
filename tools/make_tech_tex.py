"""Tileable textures for the toy-tech look, drawn in code:
circuit.png  thin glowing circuit traces with round pads (white on black; the game tints it and uses it as glow)
panel.png    soft seams of rounded floor and wall panels (white with light grey grooves)
Usage: python3 tools/make_tech_tex.py <out dir>"""
import os, random, sys
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else 'Assets/Resources/Art'
N = 1024
G = 32            # grid cells
C = N // G


def wrap_line(d, a, b, w, fill):
    for dx in (-N, 0, N):
        for dy in (-N, 0, N):
            d.line([(a[0] + dx, a[1] + dy), (b[0] + dx, b[1] + dy)], fill=fill, width=w)


def wrap_dot(d, p, r, fill, outline=None, width=0):
    for dx in (-N, 0, N):
        for dy in (-N, 0, N):
            x, y = p[0] + dx, p[1] + dy
            d.ellipse([x - r, y - r, x + r, y + r], fill=fill, outline=outline, width=width)


def circuit(path):
    rnd = random.Random(7)
    img = Image.new('L', (N, N), 0)
    d = ImageDraw.Draw(img)
    used = set()
    for t in range(150):
        x, y = rnd.randrange(G), rnd.randrange(G)
        if (x, y) in used:
            continue
        pts = [(x, y)]
        dx, dy = rnd.choice([(1, 0), (-1, 0), (0, 1), (0, -1)])
        for s in range(rnd.randint(3, 11)):
            if rnd.random() < .3:
                # turn by 45 degrees then straighten, the classic circuit-board bend
                if dx == 0:
                    dx = rnd.choice([-1, 1])
                elif dy == 0:
                    dy = rnd.choice([-1, 1])
                else:
                    if rnd.random() < .5:
                        dx = 0
                    else:
                        dy = 0
            x, y = x + dx, y + dy
            if (x % G, y % G) in used:
                break
            pts.append((x, y))
        if len(pts) < 3:
            continue
        for p in pts:
            used.add((p[0] % G, p[1] % G))
        px = [(p[0] * C + C // 2, p[1] * C + C // 2) for p in pts]
        w = rnd.choice([3, 3, 4, 6])
        for a, b in zip(px, px[1:]):
            wrap_line(d, a, b, w, 255)
        wrap_dot(d, px[0], 9, 0, 255, 4)
        wrap_dot(d, px[-1], 7, 255)
    # a few chips: rounded rectangles with little legs
    for k in range(5):
        x, y = rnd.randrange(N), rnd.randrange(N)
        w, h = rnd.choice([(96, 64), (64, 64), (128, 48)])
        for dx in (-N, 0, N):
            for dy in (-N, 0, N):
                d.rounded_rectangle([x + dx, y + dy, x + dx + w, y + dy + h], 10, outline=255, width=4)
                for i in range(12, w - 8, 16):
                    d.line([(x + dx + i, y + dy - 10), (x + dx + i, y + dy)], fill=255, width=3)
                    d.line([(x + dx + i, y + dy + h), (x + dx + i, y + dy + h + 10)], fill=255, width=3)
    glow = img.filter(ImageFilter.GaussianBlur(6))
    out = Image.eval(Image.merge('RGB', (img, img, img)), lambda v: v)
    final = Image.blend(Image.merge('RGB', (glow, glow, glow)), out, .7)
    final = Image.eval(final, lambda v: min(255, int(v * 1.25)))
    final.save(path)


def panels(path):
    img = Image.new('RGB', (N, N), (246, 248, 252))
    d = ImageDraw.Draw(img)
    step = N // 4
    for i in range(4):
        for j in range(4):
            x, y = i * step, j * step
            d.rounded_rectangle([x + 6, y + 6, x + step - 6, y + step - 6], 40, outline=(214, 220, 232), width=5)
    img = img.filter(ImageFilter.GaussianBlur(1.5))
    img.save(path)


os.makedirs(OUT, exist_ok=True)
circuit(os.path.join(OUT, 'circuit.png'))
panels(os.path.join(OUT, 'panel.png'))
print('TEX OK')
