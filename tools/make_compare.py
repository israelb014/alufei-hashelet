"""Side-by-side comparison pictures for the download page and the release notes.
docs/compare20/mock_<screen>.jpg   the design mockup (left) next to the same screen in the game (right)
docs/compare20/<world>.jpg         version 1.2 (left) next to version 2.0 (right)
Also refreshes the screenshots of the download page (docs/img) from the self-test shots.
Usage: python3 tools/make_compare.py   (after tools/selftest.sh; reads verification/shots)"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
SHOTS = os.path.join(ROOT, 'verification/shots')
OUT = os.path.join(ROOT, 'docs/compare20')
os.makedirs(OUT, exist_ok=True)
FONT = ImageFont.truetype(os.path.join(ROOT, 'docs/Rubik.ttf'), 34)
H = 540


def fit(im, h=H):
    im = im.convert('RGB')
    return im.resize((round(im.width * h / im.height), h), Image.LANCZOS)


def label(im, text):
    d = ImageDraw.Draw(im)
    t = text   # Pillow (with raqm) lays out Hebrew right to left by itself
    w = d.textlength(t, font=FONT)
    d.rounded_rectangle([im.width - w - 44, 14, im.width - 14, 66], 16, fill=(15, 22, 49))
    d.text((im.width - w - 29, 18), t, font=FONT, fill=(255, 246, 232))
    return im


def pair(left, right, l_text, r_text, name):
    a = label(fit(left), l_text)
    b = label(fit(right), r_text)
    out = Image.new('RGB', (a.width + b.width + 12, H), (15, 22, 49))
    out.paste(a, (0, 0))
    out.paste(b, (a.width + 12, 0))
    out.save(os.path.join(OUT, name + '.jpg'), quality=86)
    print('WROTE', name)


def shot(name):
    return Image.open(os.path.join(SHOTS, name + '.png'))


# mockup next to the game
mock = os.path.join(ROOT, 'design/v2')
for screen, s in [('map', '04_map'), ('walk', '11_walk'), ('drive', '11_drive'), ('aim', '11_aim'),
                  ('meet', '03_meet'), ('complete', '06_complete')]:
    pair(Image.open(os.path.join(mock, screen + '.jpg')), shot(s), 'עיצוב', 'במשחק', 'mock_' + screen)

# the mirror gamepad and hands next to the walking mockup's controller
pad_mock = Image.open(os.path.join(mock, 'walk.jpg')).crop((0, 280, 690, 768))
pair(pad_mock, shot('10_press_big').crop((0, 250, 960, 1080)), 'עיצוב', 'במשחק', 'mock_pad')

# version 1.2 next to version 2.0 (the old page screenshots are kept in docs/before12)
before = os.path.join(ROOT, 'docs/before12')
for world, s in [('garden', '11_walk'), ('road', '11_drive'), ('fair', '11_aim'), ('map', '04_map'), ('press', '10_press_big')]:
    p = os.path.join(before, world + '.jpg')
    if os.path.exists(p):
        pair(Image.open(p), shot(s), 'גרסה 1.2', 'גרסה 2.0', world)

# the download page screenshots
img = os.path.join(ROOT, 'docs/img')
for name, s in [('who', '01_who_progress'), ('map', '04_map'), ('meet', '03_meet'), ('walk', '05_stage_0_1'), ('look', '05_stage_0_5'),
                ('drive', '11_drive'), ('brake', '05_stage_1_6'), ('aim', '11_aim'), ('complete', '06_complete'), ('album', '07_album')]:
    fit(shot(s), 720).save(os.path.join(img, name + '.jpg'), quality=85)
print('COMPARE OK')
