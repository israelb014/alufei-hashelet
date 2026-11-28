"""The app icon: the robot's face (rendered by tools/make_robot.py) on a glossy white-blue tile.
Writes Assets/Icons/icon_bg.png and icon_fg.png (Android adaptive, 432 px), icon_full.png and docs/img/icon.png (512).
Usage: python3 tools/make_icon.py <face.png>"""
import sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops

face = Image.open(sys.argv[1]).convert('RGBA').crop((0, 0, 1024, 790))
face = face.crop(face.getbbox())


def tile(n, rounded):
    """White at the top fading to a soft sky blue, a glossy sheen across the upper half, a faint blue rim."""
    img = Image.new('RGBA', (n, n))
    d = ImageDraw.Draw(img)
    top, bottom = (255, 255, 255), (150, 200, 255)
    for y in range(n):
        t = (y / n) ** 1.3
        d.line([(0, y), (n, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(top, bottom)) + (255,))
    gloss = Image.new('L', (n, n), 0)
    ImageDraw.Draw(gloss).ellipse([-n * .3, -n * .75, n * 1.3, n * .42], fill=110)
    gloss = gloss.filter(ImageFilter.GaussianBlur(n * .03))
    img = Image.composite(Image.new('RGBA', (n, n), (255, 255, 255, 255)), img, gloss)
    if rounded:
        mask = Image.new('L', (n, n), 0)
        ImageDraw.Draw(mask).rounded_rectangle([0, 0, n - 1, n - 1], int(n * .22), fill=255)
        rim = Image.new('L', (n, n), 0)
        ImageDraw.Draw(rim).rounded_rectangle([3, 3, n - 4, n - 4], int(n * .21), outline=255, width=max(2, n // 90))
        img = Image.composite(Image.new('RGBA', (n, n), (90, 160, 255, 255)), img, rim.point(lambda v: v * .5))
        img.putalpha(mask)
    return img


def place(canvas, frac, dy=0.0):
    n = canvas.size[0]
    w = int(n * frac)
    h = int(face.size[1] * w / face.size[0])
    f = face.resize((w, h), Image.LANCZOS)
    # a soft shadow under the head
    sh = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    alpha = f.split()[3].point(lambda v: int(v * .35))
    sh.paste((20, 40, 90, 255), ((n - w) // 2, (n - h) // 2 + int(n * (dy + .03))), alpha)
    sh = sh.filter(ImageFilter.GaussianBlur(n * .02))
    canvas.alpha_composite(sh)
    canvas.alpha_composite(f, ((n - w) // 2, (n - h) // 2 + int(n * dy)))
    return canvas


tile(432, False).convert('RGB').save('Assets/Icons/icon_bg.png')
place(Image.new('RGBA', (432, 432), (0, 0, 0, 0)), .56, .02).save('Assets/Icons/icon_fg.png')
full = place(tile(512, True), .74, .02)
full.save('Assets/Icons/icon_full.png')
full.save('docs/img/icon.png')
print('ICON OK')
