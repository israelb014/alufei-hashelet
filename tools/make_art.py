#!/usr/bin/env python3
"""Draws every 2D picture of the game with cairo: the mirror gamepad and its parts, the hands, the side insets,
icons, avatars, stickers and UI shapes. Writes PNGs to Assets/Resources/Art and the gamepad layout to
Assets/Resources/Art/pad_layout.txt (name cx cy w h in gamepad canvas pixels, y down).
Usage: python3 tools/make_art.py [preview]"""
import math, os, sys, cairo

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = os.path.join(ROOT, 'Assets/Resources/Art')
os.makedirs(OUT, exist_ok=True)
PI = math.pi


def hexc(h, a=1.0):
    h = h.lstrip('#')
    return (int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, a)


def surf(w, h):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h)
    c = cairo.Context(s)
    c.set_antialias(cairo.ANTIALIAS_BEST)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    return s, c


def save(s, name):
    s.write_to_png(os.path.join(OUT, name + '.png'))


def rrect(c, x, y, w, h, r):
    r = min(r, w / 2, h / 2)
    c.new_sub_path()
    c.arc(x + w - r, y + r, r, -PI / 2, 0)
    c.arc(x + w - r, y + h - r, r, 0, PI / 2)
    c.arc(x + r, y + h - r, r, PI / 2, PI)
    c.arc(x + r, y + r, r, PI, 1.5 * PI)
    c.close_path()


def circle(c, x, y, r):
    c.new_sub_path()
    c.arc(x, y, r, 0, 2 * PI)


def fill(c, col, keep=False):
    c.set_source_rgba(*col)
    c.fill_preserve() if keep else c.fill()


def stroke(c, col, w, keep=False):
    c.set_source_rgba(*col)
    c.set_line_width(w)
    c.stroke_preserve() if keep else c.stroke()


def lin(x0, y0, x1, y1, stops):
    g = cairo.LinearGradient(x0, y0, x1, y1)
    for o, col in stops:
        g.add_color_stop_rgba(o, *col)
    return g


def rad(x, y, r0, r1, stops, fx=None, fy=None):
    g = cairo.RadialGradient(fx if fx is not None else x, fy if fy is not None else y, r0, x, y, r1)
    for o, col in stops:
        g.add_color_stop_rgba(o, *col)
    return g


def star_path(c, x, y, r, inner=.48, points=5, rot=-PI / 2, round_=0.0):
    pts = []
    for i in range(points * 2):
        rr = r if i % 2 == 0 else r * inner
        a = rot + i * PI / points
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    c.new_sub_path()
    if round_ <= 0:
        c.move_to(*pts[0])
        for p in pts[1:]:
            c.line_to(*p)
        c.close_path()
        return
    n = len(pts)
    for i in range(n):
        p0, p1, p2 = pts[i - 1], pts[i], pts[(i + 1) % n]
        a = (p1[0] + (p0[0] - p1[0]) * round_, p1[1] + (p0[1] - p1[1]) * round_)
        b = (p1[0] + (p2[0] - p1[0]) * round_, p1[1] + (p2[1] - p1[1]) * round_)
        if i == 0:
            c.move_to(*a)
        else:
            c.line_to(*a)
        c.curve_to(p1[0], p1[1], p1[0], p1[1], *b)
    c.close_path()


# ---------------------------------------------------------------- gamepad (top view, the child's own view)
PW, PH = 1400, 960
CX = PW / 2
WHITE = hexc('#F5F7FB')
WHITE2 = hexc('#DCE1EA')
EDGE = hexc('#AEB6C4')
BLACK = hexc('#232838')
BLACK2 = hexc('#151926')
layout = {}


def put(name, cx, cy, w, h):
    layout[name] = (cx, cy, w, h)


def body_path(c):
    """Outline of the whole controller, symmetric around CX."""
    def half(sign):
        X = lambda x: CX + sign * (x - CX)
        return X
    X = half(-1)
    c.new_path()
    c.move_to(CX, 196)
    # top edge to the left corner
    c.curve_to(X(560), 196, X(470), 180, X(400), 186)
    c.curve_to(X(330), 192, X(286), 226, X(270), 300)
    # outer side down the left grip
    c.curve_to(X(250), 390, X(222), 560, X(214), 690)
    c.curve_to(X(206), 800, X(238), 880, X(320), 892)
    c.curve_to(X(392), 902, X(432), 860, X(456), 800)
    # inner grip up to the bottom middle
    c.curve_to(X(486), 724, X(530), 676, X(600), 664)
    c.curve_to(X(650), 656, X(680), 652, CX, 652)
    X = half(1)
    c.curve_to(X(680), 652, X(650), 656, X(600), 664)
    c.curve_to(X(530), 676, X(486), 724, X(456), 800)
    c.curve_to(X(432), 860, X(392), 902, X(320), 892)
    c.curve_to(X(238), 880, X(206), 800, X(214), 690)
    c.curve_to(X(222), 560, X(250), 390, X(270), 300)
    c.curve_to(X(286), 226, X(330), 192, X(400), 186)
    c.curve_to(X(470), 180, X(560), 196, CX, 196)
    c.close_path()


def black_path(c):
    """The black middle panel: under the touchpad, between the grips, holding both sticks."""
    def X(x, s):
        return CX + s * (x - CX)
    c.new_path()
    c.move_to(CX, 420)
    for s in (-1,):
        c.curve_to(X(640, s), 420, X(520, s), 402, X(470, s), 440)
        c.curve_to(X(430, s), 470, X(440, s), 560, X(470, s), 640)
        c.curve_to(X(492, s), 700, X(520, s), 690, X(600, s), 666)
        c.curve_to(X(650, s), 656, X(680, s), 652, CX, 652)
    s = 1
    c.curve_to(X(680, s), 652, X(650, s), 656, X(600, s), 666)
    c.curve_to(X(520, s), 690, X(492, s), 700, X(470, s), 640)
    c.curve_to(X(440, s), 560, X(430, s), 470, X(470, s), 440)
    c.curve_to(X(520, s), 402, X(640, s), 420, CX, 420)
    c.close_path()


def touchpad_path(c, x0=520, y0=196, x1=880, y1=410):
    c.new_path()
    c.move_to(x0, y0)
    c.line_to(x1, y0)
    c.curve_to(x1 - 4, y0 + 90, x1 - 14, y1 - 40, x1 - 60, y1 - 4)
    c.curve_to(x1 - 120, y1 + 8, x0 + 120, y1 + 8, x0 + 60, y1 - 4)
    c.curve_to(x0 + 14, y1 - 40, x0 + 4, y0 + 90, x0, y0)
    c.close_path()


LS = (556, 548)
RS = (844, 548)
STICK_R = 66
FACE = (1004, 330)
DPAD = (396, 330)
FACE_D = 70


def draw_body():
    s, c = surf(PW, PH)
    # shadow under the controller
    c.save()
    c.translate(0, 26)
    body_path(c)
    c.set_source_rgba(0, 0, 0, .28)
    c.fill()
    c.restore()
    # white shell with soft top light
    body_path(c)
    c.set_source(lin(0, 180, 0, 900, [(0, hexc('#FFFFFF')), (.55, WHITE), (1, hexc('#C9D0DC'))]))
    c.fill_preserve()
    stroke(c, EDGE, 5)
    # grip shading on the outer sides
    for sgn in (-1, 1):
        body_path(c)
        c.save()
        c.clip()
        gx = CX + sgn * 520
        c.set_source(rad(gx, 700, 10, 260, [(0, hexc('#000000', 0)), (1, hexc('#000000', 0))]))
        c.paint()
        c.set_source(lin(CX + sgn * 300, 0, CX + sgn * 520, 0, [(0, hexc('#000000', 0)), (1, hexc('#5A6478', .22))]))
        c.paint()
        c.restore()
    # black panel
    black_path(c)
    c.set_source(lin(0, 420, 0, 660, [(0, hexc('#2C3244')), (1, BLACK2)]))
    c.fill_preserve()
    stroke(c, hexc('#0D1018'), 4)
    # stick wells
    for (x, y) in (LS, RS):
        circle(c, x, y, STICK_R + 22)
        c.set_source(rad(x, y - 8, STICK_R, STICK_R + 24, [(0, hexc('#0A0C12')), (1, hexc('#1A1E2A'))]))
        c.fill()
    # speaker dots
    for row in range(3):
        for col in range(7 - row % 2):
            x = CX - 54 + col * 18 + (9 if row % 2 else 0)
            circle(c, x, 450 + row * 14, 3.6)
            fill(c, hexc('#0B0D14'))
    # mic slit
    rrect(c, CX - 26, 616, 52, 12, 6)
    fill(c, hexc('#3B4256'))
    # touchpad seam / shadow
    c.save()
    c.translate(0, 6)
    touchpad_path(c)
    c.set_source_rgba(0, 0, 0, .18)
    c.fill()
    c.restore()
    # d-pad recess and face-button recess (light grey dish)
    circle(c, *DPAD, 108)
    c.set_source(rad(DPAD[0], DPAD[1] - 10, 60, 112, [(0, hexc('#E9EDF3')), (1, hexc('#D3D9E3'))]))
    c.fill()
    circle(c, *FACE, 118)
    c.set_source(rad(FACE[0], FACE[1] - 10, 60, 122, [(0, hexc('#E9EDF3')), (1, hexc('#D3D9E3'))]))
    c.fill()
    save(s, 'pad_body')
    put('pad_body', PW / 2, PH / 2, PW, PH)


def draw_touchpad():
    x0, y0, x1, y1 = 520, 196, 880, 410
    s, c = surf(x1 - x0 + 20, y1 - y0 + 24)
    c.translate(-x0 + 10, -y0 + 10)
    touchpad_path(c)
    c.set_source(lin(0, y0, 0, y1, [(0, hexc('#FFFFFF')), (1, hexc('#E4E8EF'))]))
    c.fill_preserve()
    stroke(c, hexc('#B9C1CE'), 3)
    save(s, 'pad_touchpad')
    put('pad_touchpad', (x0 + x1) / 2, (y0 + y1) / 2 + 2, x1 - x0 + 20, y1 - y0 + 24)


def draw_lightbar():
    # one strip; the left one is the same picture flipped
    s, c = surf(40, 230)
    c.move_to(30, 8)
    c.curve_to(22, 90, 16, 160, 8, 220)
    c.set_source_rgba(1, 1, 1, 1)
    c.set_line_width(9)
    c.stroke()
    save(s, 'pad_lightbar')
    put('pad_lightbar_l', 512, 300, 40, 230)
    put('pad_lightbar_r', 888, 300, 40, 230)


def draw_stick():
    d = 2 * STICK_R + 20
    s, c = surf(d, d)
    m = d / 2
    circle(c, m, m + 5, STICK_R)
    fill(c, (0, 0, 0, .4))
    circle(c, m, m, STICK_R)
    c.set_source(rad(m - 14, m - 18, 4, STICK_R, [(0, hexc('#4A5268')), (.7, hexc('#262B3A')), (1, hexc('#141824'))]))
    c.fill()
    circle(c, m, m, STICK_R - 16)
    c.set_source(rad(m, m + 8, 4, STICK_R - 14, [(0, hexc('#1C2030')), (1, hexc('#2E3446'))]))
    c.fill()
    # grip ring texture
    for i in range(36):
        a = i * 2 * PI / 36
        c.move_to(m + (STICK_R - 12) * math.cos(a), m + (STICK_R - 12) * math.sin(a))
        c.line_to(m + (STICK_R - 4) * math.cos(a), m + (STICK_R - 4) * math.sin(a))
    stroke(c, hexc('#3C4357'), 2.5)
    save(s, 'pad_stick')
    put('pad_stick_l', LS[0], LS[1], d, d)
    put('pad_stick_r', RS[0], RS[1], d, d)


def symbol(c, kind, x, y, r, col, w):
    c.new_path()
    if kind == 'triangle':
        for i in range(3):
            a = -PI / 2 + i * 2 * PI / 3
            (c.move_to if i == 0 else c.line_to)(x + r * math.cos(a), y + r * 1.0 * math.sin(a) + r * .12)
        c.close_path()
    elif kind == 'circle':
        circle(c, x, y, r * .82)
    elif kind == 'cross':
        k = r * .72
        c.move_to(x - k, y - k); c.line_to(x + k, y + k)
        c.move_to(x + k, y - k); c.line_to(x - k, y + k)
    elif kind == 'square':
        k = r * .7
        c.rectangle(x - k, y - k, 2 * k, 2 * k)
    stroke(c, col, w)


FACE_POS = {'triangle': (0, -1), 'circle': (1, 0), 'cross': (0, 1), 'square': (-1, 0)}


def draw_face_buttons():
    br = 40
    d = 2 * br + 16
    for kind, (dx, dy) in FACE_POS.items():
        s, c = surf(d, d)
        m = d / 2
        circle(c, m, m + 4, br)
        fill(c, (0, 0, 0, .25))
        circle(c, m, m, br)
        c.set_source(rad(m - 10, m - 12, 4, br, [(0, hexc('#FFFFFF')), (1, hexc('#DCE1EA'))]))
        c.fill_preserve()
        stroke(c, hexc('#A9B2C1'), 3)
        symbol(c, kind, m, m, 17, hexc('#8C96A8'), 5)
        save(s, 'pad_btn_' + kind)
        put('pad_btn_' + kind, FACE[0] + dx * FACE_D, FACE[1] + dy * FACE_D, d, d)


def draw_dpad():
    d = 230
    s, c = surf(d, d)
    m = d / 2
    for i in range(4):
        c.save()
        c.translate(m, m)
        c.rotate(i * PI / 2)
        c.new_path()
        c.move_to(-26, -24)
        c.line_to(-26, -88)
        c.curve_to(-26, -98, -20, -102, -10, -102)
        c.line_to(10, -102)
        c.curve_to(20, -102, 26, -98, 26, -88)
        c.line_to(26, -24)
        c.line_to(0, 0)
        c.close_path()
        c.set_source(lin(0, -102, 0, 0, [(0, hexc('#FFFFFF')), (1, hexc('#E2E7EE'))]))
        c.fill_preserve()
        stroke(c, hexc('#A9B2C1'), 3)
        c.move_to(-10, -62); c.line_to(0, -74); c.line_to(10, -62)
        stroke(c, hexc('#9AA4B5'), 4)
        c.restore()
    save(s, 'pad_dpad')
    put('pad_dpad', DPAD[0], DPAD[1], d, d)


def draw_small_buttons():
    # create (left of the touchpad) and options (right): small pills
    s, c = surf(44, 70)
    rrect(c, 8, 8, 28, 54, 14)
    c.set_source(lin(0, 8, 0, 62, [(0, hexc('#FFFFFF')), (1, hexc('#D5DBE4'))]))
    c.fill_preserve()
    stroke(c, hexc('#A0A9B8'), 3)
    save(s, 'pad_pill')
    put('pad_create', 486, 228, 44, 70)
    put('pad_options', 914, 228, 44, 70)
    # home button (a plain round button, no brand mark)
    s, c = surf(70, 70)
    circle(c, 35, 37, 26)
    fill(c, (0, 0, 0, .35))
    circle(c, 35, 35, 26)
    c.set_source(rad(30, 28, 2, 26, [(0, hexc('#4D556C')), (1, hexc('#20242F'))]))
    c.fill_preserve()
    stroke(c, hexc('#0B0D14'), 2)
    circle(c, 35, 35, 10)
    stroke(c, hexc('#8D97AD'), 3)
    save(s, 'pad_home')
    put('pad_home', CX, 560, 70, 70)


def draw_shoulders():
    # trigger (behind) and bumper peeking above the top edge, left; the right one is flipped
    s, c = surf(240, 120)
    rrect(c, 20, 8, 190, 90, 40)
    c.set_source(lin(0, 8, 0, 98, [(0, hexc('#3A4154')), (1, hexc('#141824'))]))
    c.fill_preserve()
    stroke(c, hexc('#0B0D14'), 3)
    save(s, 'pad_trigger')
    put('pad_trigger_l', 406, 168, 240, 120)
    put('pad_trigger_r', PW - 406, 168, 240, 120)
    s, c = surf(240, 70)
    rrect(c, 16, 10, 200, 46, 22)
    c.set_source(lin(0, 10, 0, 56, [(0, hexc('#F7F9FC')), (1, hexc('#C8CFDA'))]))
    c.fill_preserve()
    stroke(c, EDGE, 3)
    save(s, 'pad_bumper')
    put('pad_bumper_l', 396, 196, 240, 70)
    put('pad_bumper_r', PW - 396, 196, 240, 70)


# ---------------------------------------------------------------- hands
SKIN = hexc('#F8C9A2')
SKIN2 = hexc('#EBAA80')
SKINLINE = hexc('#B97650')


def skin_fill(c, x0, y0, x1, y1):
    c.set_source(lin(x0, y0, x1, y1, [(0, hexc('#FFDDBF')), (.6, SKIN), (1, SKIN2)]))
    c.fill_preserve()
    stroke(c, SKINLINE, 5)


def draw_hands():
    """Left palm holding the left grip from below; the right one is the same picture flipped.
    The canvas is the gamepad canvas left half plus room below, so it overlays the pad directly."""
    w, h = 620, 640
    ox, oy = 60, 560   # canvas origin in gamepad coordinates
    s, c = surf(w, h)
    c.translate(-ox, -oy)
    # fingers wrapping round the outer side of the grip (seen at the edge)
    for i, (fx, fy) in enumerate([(206, 700), (196, 770), (204, 838)]):
        c.save()
        rrect(c, fx - 46, fy - 30, 92, 62, 30)
        skin_fill(c, fx - 46, fy - 30, fx + 46, fy + 30)
        c.restore()
    # palm and wrist, in front of the grip bottom
    c.save(); c.translate(56, 0)
    c.new_path()
    c.move_to(150, 1210)
    c.curve_to(150, 1050, 170, 940, 228, 860)
    c.curve_to(270, 800, 330, 770, 380, 780)
    c.curve_to(450, 792, 480, 860, 470, 930)
    c.curve_to(460, 1010, 430, 1100, 440, 1210)
    c.close_path()
    skin_fill(c, 160, 780, 470, 1200)
    # thenar crease
    c.move_to(300, 930)
    c.curve_to(330, 900, 370, 880, 410, 880)
    stroke(c, hexc('#D99470', .8), 4)
    c.restore()
    save(s, 'hand_l')
    put('hand_l', ox + w / 2, oy + h / 2, w, h)
    put('hand_r', PW - (ox + w / 2), oy + h / 2, w, h)


def draw_thumb():
    """Left thumb: base low and outside, tip resting on the lower half of the left stick. Pivot = tip."""
    w, h = 300, 400
    s, c = surf(w, h)
    tx, ty = 200, 70   # the tip centre in this canvas
    c.new_path()
    c.move_to(tx - 46, ty)
    c.curve_to(tx - 46, ty - 40, tx + 46, ty - 40, tx + 46, ty)
    c.curve_to(tx + 52, ty + 80, tx + 20, ty + 200, tx - 30, ty + 322)
    c.line_to(tx - 190, ty + 322)
    c.curve_to(tx - 130, ty + 200, tx - 64, ty + 90, tx - 46, ty)
    c.close_path()
    skin_fill(c, tx - 190, ty - 40, tx + 50, ty + 322)
    # nail
    c.save()
    c.translate(tx, ty - 6)
    c.rotate(.18)
    rrect(c, -24, -26, 48, 46, 20)
    c.set_source(lin(0, -26, 0, 20, [(0, hexc('#FFF0E6')), (1, hexc('#F6CDB8'))]))
    c.fill_preserve()
    stroke(c, hexc('#D99470'), 3)
    c.restore()
    # knuckle crease
    c.move_to(tx - 30, ty + 70)
    c.curve_to(tx - 10, ty + 62, tx + 14, ty + 64, tx + 30, ty + 74)
    stroke(c, hexc('#D99470', .8), 4)
    save(s, 'thumb_l')
    # pivot offset from the canvas centre to the tip, in canvas pixels (y down)
    put('thumb_l', w / 2, h / 2, w, h)
    layout['thumb_tip'] = (tx - w / 2, ty - h / 2, 0, 0)


def draw_index_finger():
    """A pointing index finger, tip at the top, for the insets. Drawn pointing up."""
    w, h = 170, 330
    s, c = surf(w, h)
    m = w / 2
    # finger
    rrect(c, m - 34, 20, 68, 230, 34)
    skin_fill(c, m - 34, 20, m + 34, 250)
    # nail
    rrect(c, m - 22, 30, 44, 52, 20)
    c.set_source(lin(0, 30, 0, 82, [(0, hexc('#FFF0E6')), (1, hexc('#F6CDB8'))]))
    c.fill_preserve()
    stroke(c, hexc('#D99470'), 3)
    for yy in (120, 175):
        c.move_to(m - 20, yy); c.curve_to(m - 6, yy - 6, m + 6, yy - 6, m + 20, yy)
        stroke(c, hexc('#D99470', .8), 4)
    # fist below
    rrect(c, m - 70, 210, 140, 116, 50)
    skin_fill(c, m - 70, 210, m + 70, 326)
    save(s, 'finger')


def draw_thumbs_up():
    w, h = 300, 380
    s, c = surf(w, h)
    # fist
    rrect(c, 40, 150, 200, 200, 70)
    skin_fill(c, 40, 150, 240, 350)
    for i in range(4):
        y = 175 + i * 44
        rrect(c, 180, y, 90, 46, 23)
        skin_fill(c, 180, y, 270, y + 46)
    # thumb up
    c.new_path()
    c.move_to(70, 190)
    c.curve_to(60, 120, 80, 40, 120, 28)
    c.curve_to(160, 18, 176, 50, 168, 90)
    c.curve_to(160, 130, 160, 160, 170, 190)
    c.close_path()
    skin_fill(c, 60, 20, 176, 190)
    rrect(c, 108, 34, 46, 44, 18)
    c.set_source(lin(0, 34, 0, 78, [(0, hexc('#FFF0E6')), (1, hexc('#F6CDB8'))]))
    c.fill_preserve()
    stroke(c, hexc('#D99470'), 3)
    save(s, 'thumbs_up')


# ---------------------------------------------------------------- side view insets (right side; left = flipped)
def draw_side():
    w, h = 520, 520
    s, c = surf(w, h)
    # body seen from the right: front (with triggers) on the left, grip going down-right
    c.new_path()
    c.move_to(120, 170)
    c.curve_to(200, 150, 330, 150, 420, 176)
    c.curve_to(470, 190, 490, 230, 480, 280)
    c.curve_to(470, 340, 440, 430, 400, 480)
    c.curve_to(370, 515, 320, 512, 300, 470)
    c.curve_to(280, 420, 250, 330, 200, 290)
    c.curve_to(160, 262, 110, 250, 100, 220)
    c.curve_to(94, 196, 100, 176, 120, 170)
    c.close_path()
    c.set_source(lin(0, 150, 0, 520, [(0, hexc('#FFFFFF')), (1, hexc('#C9D0DC'))]))
    c.fill_preserve()
    stroke(c, EDGE, 5)
    # black band on the top face
    c.move_to(150, 166); c.curve_to(240, 152, 340, 154, 420, 176)
    stroke(c, BLACK, 14)
    save(s, 'side_body')
    # bumper (R1): small, on the very top front
    s, c = surf(160, 70)
    rrect(c, 12, 14, 136, 40, 20)
    c.set_source(lin(0, 14, 0, 54, [(0, hexc('#F7F9FC')), (1, hexc('#C8CFDA'))]))
    c.fill_preserve()
    stroke(c, EDGE, 3)
    save(s, 'side_bumper')
    # trigger (R2): the big curved one under the bumper
    s, c = surf(200, 220)
    c.new_path()
    c.move_to(150, 20)
    c.curve_to(90, 20, 40, 60, 30, 130)
    c.curve_to(26, 170, 40, 200, 70, 200)
    c.curve_to(100, 200, 110, 170, 120, 130)
    c.curve_to(130, 90, 160, 70, 180, 64)
    c.close_path()
    c.set_source(lin(30, 0, 180, 0, [(0, hexc('#3A4154')), (1, hexc('#151926'))]))
    c.fill_preserve()
    stroke(c, hexc('#0B0D14'), 4)
    save(s, 'side_trigger')


# ---------------------------------------------------------------- hint arrows (white; tinted in game)
def arrow_head(c, x, y, ang, size):
    c.new_path()
    c.move_to(x + size * math.cos(ang), y + size * math.sin(ang))
    c.line_to(x + size * .8 * math.cos(ang + 2.3), y + size * .8 * math.sin(ang + 2.3))
    c.line_to(x + size * .8 * math.cos(ang - 2.3), y + size * .8 * math.sin(ang - 2.3))
    c.close_path()


def neon(c, draw, body=30):
    """A thick glowing stroke: soft halo rings round a solid white body, and a faint dark edge so it still reads
    on white plastic. The game tints the whole picture (the track colour)."""
    for k in range(9, 0, -1):
        draw(c)
        stroke(c, (1, 1, 1, .045), body + k * 7)
    draw(c)
    stroke(c, hexc('#141A2C', .45), body + 6)
    draw(c)
    stroke(c, (1, 1, 1, 1), body)


def neon_head(c, x, y, ang, size):
    for k in range(9, 0, -1):
        arrow_head(c, x, y, ang, size)
        stroke(c, (1, 1, 1, .045), k * 7)
    arrow_head(c, x, y, ang, size)
    fill(c, (1, 1, 1, 1), True)
    stroke(c, hexc('#141A2C', .45), 6)
    arrow_head(c, x, y, ang, size)
    fill(c, (1, 1, 1, 1))


def draw_arrows():
    # thick glowing arrow pointing up
    s, c = surf(200, 300)
    def a_up(c):
        c.new_path(); c.move_to(100, 262); c.line_to(100, 110)
    neon(c, a_up, 36)
    neon_head(c, 100, 52, -PI / 2, 74)
    save(s, 'arrow_up')
    # double horizontal arrow
    s, c = surf(400, 190)
    def a_h(c):
        c.new_path(); c.move_to(110, 95); c.line_to(290, 95)
    neon(c, a_h, 34)
    for x, a in ((54, PI), (346, 0)):
        neon_head(c, x, 95, a, 66)
    save(s, 'arrow_lr')
    # circular arrow around a stick (two arcs with heads)
    s, c = surf(340, 340)
    def a_c(c):
        c.new_path(); c.arc(170, 170, 128, PI * .15, PI * .85)
        c.new_sub_path(); c.arc(170, 170, 128, PI * 1.15, PI * 1.85)
    neon(c, a_c, 30)
    for a in (PI * .85, PI * 1.85):
        x, y = 170 + 128 * math.cos(a), 170 + 128 * math.sin(a)
        t = a + PI / 2
        neon_head(c, x + 12 * math.cos(t), y + 12 * math.sin(t), t, 54)
    save(s, 'arrow_round')
    # the big hollow neon arrow at the screen edge (points up; turned in game)
    s, c = surf(300, 400)
    def outline_arrow(c):
        c.new_path()
        pts = [(150, 30), (270, 170), (198, 170), (198, 370), (102, 370), (102, 170), (30, 170)]
        c.move_to(*pts[0])
        for p in pts[1:]:
            c.line_to(*p)
        c.close_path()
    outline_arrow(c)
    fill(c, (1, 1, 1, .22))
    for k in range(10, 0, -1):
        outline_arrow(c)
        stroke(c, (1, 1, 1, .05), 14 + k * 8)
    outline_arrow(c)
    stroke(c, (1, 1, 1, 1), 16)
    save(s, 'arrow_neon')


# ---------------------------------------------------------------- soft shapes
def draw_soft():
    s, c = surf(256, 256)
    c.set_source(rad(128, 128, 0, 128, [(0, (1, 1, 1, 1)), (.35, (1, 1, 1, .6)), (1, (1, 1, 1, 0))]))
    c.paint()
    save(s, 'glow')
    s, c = surf(256, 256)
    circle(c, 128, 128, 120)
    stroke(c, (1, 1, 1, 1), 14)
    save(s, 'halo_ring')
    # rounded card base for 9-slice: 256x256, radius 64
    s, c = surf(256, 256)
    rrect(c, 0, 0, 256, 256, 64)
    fill(c, (1, 1, 1, 1))
    save(s, 'card')
    s, c = surf(256, 256)
    rrect(c, 6, 6, 244, 244, 58)
    stroke(c, (1, 1, 1, 1), 12)
    save(s, 'card_outline')
    # glossy highlight for cards: a soft white sheen on the top half, inside the rounded corners
    s, c = surf(256, 256)
    rrect(c, 8, 8, 240, 240, 56)
    c.clip()
    c.set_source(lin(0, 0, 0, 256, [(0, (1, 1, 1, .42)), (.12, (1, 1, 1, .22)), (.5, (1, 1, 1, 0)), (1, (1, 1, 1, 0))]))
    c.paint()
    c.reset_clip()
    rrect(c, 9, 9, 238, 238, 55)
    c.set_source(lin(0, 0, 0, 256, [(0, (1, 1, 1, .55)), (.3, (1, 1, 1, 0)), (1, (1, 1, 1, 0))]))
    c.set_line_width(3); c.stroke()
    save(s, 'card_shine')
    # soft shadow for cards (blurred by many faint outlines)
    s, c = surf(256, 256)
    for i in range(18):
        rrect(c, 4 + i * 1.6, 4 + i * 1.6, 248 - i * 3.2, 248 - i * 3.2, 64 - i)
        c.set_source_rgba(0, 0, 0, .035)
        c.fill()
    save(s, 'card_shadow')
    # thick ring for radial progress
    s, c = surf(256, 256)
    circle(c, 128, 128, 112)
    stroke(c, (1, 1, 1, 1), 24)
    save(s, 'ring')
    s, c = surf(256, 256)
    circle(c, 128, 128, 126)
    fill(c, (1, 1, 1, 1))
    save(s, 'disc')
    s, c = surf(128, 128)
    star_path(c, 64, 68, 60, .5, round_=.18)
    fill(c, (1, 1, 1, 1))
    save(s, 'star_white')
    # gold star with depth
    s, c = surf(160, 160)
    star_path(c, 80, 88, 74, .5, round_=.18)
    fill(c, hexc('#B86E00'))
    star_path(c, 80, 82, 74, .5, round_=.18)
    c.set_source(lin(0, 10, 0, 150, [(0, hexc('#FFF2A8')), (.45, hexc('#FFD23F')), (1, hexc('#F59E0B'))]))
    c.fill_preserve()
    stroke(c, hexc('#C67A06'), 5)
    star_path(c, 72, 62, 26, .5, round_=.25)
    fill(c, (1, 1, 1, .45))
    save(s, 'star_gold')
    # sparkle (4-point)
    s, c = surf(128, 128)
    star_path(c, 64, 64, 60, .18, points=4, rot=0)
    fill(c, (1, 1, 1, 1))
    save(s, 'sparkle')
    # confetti piece
    s, c = surf(32, 48)
    rrect(c, 2, 2, 28, 44, 6)
    fill(c, (1, 1, 1, 1))
    save(s, 'confetti')
    # soft round shadow blob
    s, c = surf(128, 128)
    c.set_source(rad(64, 64, 0, 64, [(0, (0, 0, 0, .55)), (1, (0, 0, 0, 0))]))
    c.paint()
    save(s, 'blob')
    # a speed streak: thin, soft at both ends
    s, c = surf(256, 16)
    c.set_source(lin(0, 0, 256, 0, [(0, (1, 1, 1, 0)), (.5, (1, 1, 1, 1)), (1, (1, 1, 1, 0))]))
    rrect(c, 0, 4, 256, 8, 4); c.fill()
    save(s, 'streak')
    # crosshair: a cream ring with four ticks and a soft shadow, as in the aiming mockup
    s, c = surf(256, 256)
    for k in range(6, 0, -1):
        circle(c, 128, 128, 80)
        stroke(c, (0, 0, 0, .05), 14 + k * 6)
    circle(c, 128, 128, 80)
    stroke(c, hexc('#FFF4DF'), 14)
    for a in range(4):
        ang = a * PI / 2
        c.move_to(128 + 64 * math.cos(ang), 128 + 64 * math.sin(ang))
        c.line_to(128 + 120 * math.cos(ang), 128 + 120 * math.sin(ang))
    stroke(c, (0, 0, 0, .18), 22)
    for a in range(4):
        ang = a * PI / 2
        c.move_to(128 + 64 * math.cos(ang), 128 + 64 * math.sin(ang))
        c.line_to(128 + 120 * math.cos(ang), 128 + 120 * math.sin(ang))
    stroke(c, hexc('#FFF4DF'), 12)
    circle(c, 128, 128, 5)
    fill(c, hexc('#FFF4DF'))
    save(s, 'crosshair')
    # glossy highlight for round buttons: a bright crescent at the top
    s, c = surf(256, 256)
    circle(c, 128, 128, 120)
    c.clip()
    c.set_source(lin(0, 0, 0, 256, [(0, (1, 1, 1, .7)), (.45, (1, 1, 1, .08)), (.55, (1, 1, 1, 0)), (1, (0, 0, 0, .18))]))
    c.paint()
    c.reset_clip()
    circle(c, 128, 128, 118)
    c.set_source(lin(0, 0, 0, 256, [(0, (1, 1, 1, .8)), (.5, (1, 1, 1, .15)), (1, (1, 1, 1, .4))]))
    c.set_line_width(5); c.stroke()
    save(s, 'disc_shine')
    # glass card: a soft vertical gradient, brighter at the top, for the tinted glass cards
    s, c = surf(256, 256)
    rrect(c, 0, 0, 256, 256, 64)
    c.set_source(lin(0, 0, 0, 256, [(0, (1, 1, 1, .95)), (.5, (1, 1, 1, .78)), (1, (1, 1, 1, .9))]))
    c.fill()
    save(s, 'card_glass')
    # a dark panel gradient for the gameplay instructions side
    s, c = surf(64, 512)
    c.set_source(lin(0, 0, 0, 512, [(0, hexc('#1A2138')), (.6, hexc('#0D1222')), (1, hexc('#090D18'))]))
    c.paint()
    save(s, 'panel_dark')
    # big radial navy glow for backgrounds
    s, c = surf(512, 512)
    c.set_source(rad(256, 256, 0, 256, [(0, hexc('#3B4F8F', .75)), (.5, hexc('#2A3A72', .35)), (1, hexc('#1A2450', 0))]))
    c.paint()
    save(s, 'bg_glow')


# ---------------------------------------------------------------- free-play balloons in the four shapes
def draw_shape_balloons():
    cols = {'triangle': '#2DD4BF', 'circle': '#F43F5E', 'cross': '#60A5FA', 'square': '#E879F9'}
    for kind, col in cols.items():
        s, c = surf(220, 300)
        cx, cy = 110, 110
        base = hexc(col)
        def shape(c, k=1.0):
            c.new_path()
            if kind == 'triangle':
                for i in range(3):
                    a = -PI / 2 + i * 2 * PI / 3
                    (c.move_to if i == 0 else c.line_to)(cx + 92 * k * math.cos(a), cy + 10 + 92 * k * math.sin(a))
                c.close_path()
            elif kind == 'circle':
                circle(c, cx, cy, 86 * k)
            elif kind == 'square':
                rrect(c, cx - 78 * k, cy - 78 * k, 156 * k, 156 * k, 34 * k)
            else:
                c.save(); c.translate(cx, cy); c.rotate(PI / 4)
                rrect(c, -96 * k, -32 * k, 192 * k, 64 * k, 30 * k)
                rrect(c, -32 * k, -96 * k, 64 * k, 192 * k, 30 * k)
                c.restore()
        # string
        c.move_to(cx, cy + 96); c.curve_to(cx - 16, cy + 140, cx + 16, cy + 160, cx, cy + 186)
        stroke(c, hexc('#E5E7EB'), 4)
        shape(c)
        c.set_source(rad(cx - 30, cy - 34, 6, 120, [(0, hexc('#FFFFFF')), (.25, base), (1, tuple(x * .7 for x in base[:3]) + (1,))]))
        c.set_fill_rule(cairo.FILL_RULE_WINDING)
        c.fill()
        shape(c)
        stroke(c, tuple(x * .6 for x in base[:3]) + (1,), 4)
        save(s, 'balloon_' + kind)


# ---------------------------------------------------------------- icons (white, 128 px)
def icon(name, draw, size=128):
    s, c = surf(size, size)
    c.scale(size / 128, size / 128)
    c.set_source_rgba(1, 1, 1, 1)
    draw(c)
    save(s, 'ic_' + name)


def ic_speaker(c):
    c.move_to(18, 50); c.line_to(40, 50); c.line_to(66, 26); c.line_to(66, 102); c.line_to(40, 78); c.line_to(18, 78); c.close_path()
    c.set_line_width(8); c.fill_preserve(); c.stroke()
    for r in (22, 40):
        c.new_path(); c.arc(70, 64, r, -PI / 3.5, PI / 3.5)
        c.set_line_width(10); c.stroke()


def ic_pause(c):
    rrect(c, 34, 24, 22, 80, 10); rrect(c, 72, 24, 22, 80, 10); c.fill()


def ic_play(c):
    c.move_to(42, 24); c.line_to(104, 64); c.line_to(42, 104); c.close_path()
    c.set_line_width(12); c.fill_preserve(); c.stroke()


def ic_restart(c):
    c.new_path(); c.arc(64, 66, 38, -PI * .35, PI * 1.35)
    c.set_line_width(14); c.stroke()
    a = -PI * .35
    x, y = 64 + 38 * math.cos(a), 66 + 38 * math.sin(a)
    arrow_head(c, x + 4, y - 4, a + PI / 2 - .5, 26); c.fill()


def ic_map(c):
    c.move_to(14, 30); c.line_to(46, 18); c.line_to(82, 30); c.line_to(114, 18); c.line_to(114, 98); c.line_to(82, 110); c.line_to(46, 98); c.line_to(14, 110); c.close_path()
    c.set_line_width(10); c.stroke()
    c.move_to(46, 20); c.line_to(46, 96); c.move_to(82, 32); c.line_to(82, 108); c.stroke()


def ic_lock(c):
    rrect(c, 26, 56, 76, 58, 14); c.fill()
    c.new_path(); c.arc(64, 54, 24, PI, 2 * PI); c.line_to(88, 60); c.move_to(40, 60); c.line_to(40, 54)
    c.set_line_width(13); c.stroke()
    c.set_source_rgba(0, 0, 0, 0); c.set_operator(cairo.OPERATOR_CLEAR)
    circle(c, 64, 80, 8); c.fill(); rrect(c, 60, 82, 8, 18, 4); c.fill()
    c.set_operator(cairo.OPERATOR_OVER)


def ic_check(c):
    c.move_to(26, 66); c.line_to(52, 92); c.line_to(104, 36)
    c.set_line_width(18); c.stroke()


def ic_plus(c):
    c.move_to(64, 24); c.line_to(64, 104); c.move_to(24, 64); c.line_to(104, 64)
    c.set_line_width(16); c.stroke()


def ic_close(c):
    c.move_to(32, 32); c.line_to(96, 96); c.move_to(96, 32); c.line_to(32, 96)
    c.set_line_width(16); c.stroke()


def ic_back(c):
    # points right: "back" in a right-to-left layout
    c.move_to(28, 64); c.line_to(100, 64); c.move_to(70, 32); c.line_to(102, 64); c.line_to(70, 96)
    c.set_line_width(16); c.stroke()


def ic_walk(c):
    circle(c, 70, 20, 13); c.fill()
    c.set_line_width(15)
    c.move_to(66, 42); c.line_to(58, 76); c.stroke()            # body
    c.move_to(58, 76); c.line_to(76, 96); c.line_to(80, 118); c.stroke()  # front leg
    c.move_to(58, 76); c.line_to(48, 100); c.line_to(32, 114); c.stroke()  # back leg
    c.set_line_width(12)
    c.move_to(64, 48); c.line_to(84, 66); c.line_to(98, 62); c.stroke()  # arm
    c.move_to(64, 50); c.line_to(46, 64); c.line_to(38, 80); c.stroke()


def ic_car(c):
    c.move_to(14, 84); c.line_to(14, 66); c.curve_to(14, 58, 20, 56, 28, 54)
    c.line_to(38, 34); c.curve_to(42, 28, 46, 26, 54, 26); c.line_to(80, 26); c.curve_to(88, 26, 92, 28, 96, 34)
    c.line_to(106, 54); c.curve_to(112, 56, 114, 60, 114, 66); c.line_to(114, 84); c.close_path(); c.fill()
    c.set_operator(cairo.OPERATOR_CLEAR)
    rrect(c, 44, 34, 18, 18, 4); c.fill(); rrect(c, 68, 34, 20, 18, 4); c.fill()
    circle(c, 36, 88, 18); c.fill(); circle(c, 92, 88, 18); c.fill()
    c.set_operator(cairo.OPERATOR_OVER)
    circle(c, 36, 88, 13); c.fill(); circle(c, 92, 88, 13); c.fill()


def ic_target(c):
    c.set_line_width(10)
    circle(c, 64, 64, 46); c.stroke()
    circle(c, 64, 64, 24); c.stroke()
    circle(c, 64, 64, 6); c.fill()
    for a in range(4):
        ang = a * PI / 2
        c.move_to(64 + 52 * math.cos(ang), 64 + 52 * math.sin(ang)); c.line_to(64 + 62 * math.cos(ang), 64 + 62 * math.sin(ang))
    c.stroke()


def ic_bluetooth(c):
    c.move_to(38, 40); c.line_to(86, 86); c.line_to(64, 108); c.line_to(64, 20); c.line_to(86, 42); c.line_to(38, 88)
    c.set_line_width(11); c.stroke()


def ic_phone(c):
    rrect(c, 36, 12, 56, 104, 14); c.set_line_width(9); c.stroke()
    rrect(c, 54, 98, 20, 7, 3); c.fill()


def ic_album(c):
    rrect(c, 22, 16, 84, 98, 12); c.set_line_width(10); c.stroke()
    c.move_to(38, 18); c.line_to(38, 112); c.stroke()
    star_path(c, 72, 62, 22, .5, round_=.2); c.fill()


def ic_hand(c):
    # pointing hand used for "free play"
    rrect(c, 54, 14, 22, 62, 11); c.fill()
    rrect(c, 34, 58, 64, 56, 20); c.fill()


def ic_pad(c):
    c.new_path()
    c.move_to(30, 38); c.curve_to(50, 32, 78, 32, 98, 38); c.curve_to(118, 44, 124, 90, 116, 100)
    c.curve_to(106, 112, 92, 104, 84, 90); c.line_to(44, 90); c.curve_to(36, 104, 22, 112, 12, 100)
    c.curve_to(4, 90, 10, 44, 30, 38); c.close_path(); c.fill()
    c.set_operator(cairo.OPERATOR_CLEAR)
    circle(c, 44, 66, 9); c.fill(); circle(c, 84, 66, 9); c.fill()
    c.set_operator(cairo.OPERATOR_OVER)


def ic_download(c):
    c.move_to(64, 16); c.line_to(64, 78); c.move_to(36, 52); c.line_to(64, 80); c.line_to(92, 52)
    c.move_to(20, 92); c.line_to(20, 108); c.line_to(108, 108); c.line_to(108, 92)
    c.set_line_width(13); c.stroke()


def ic_gear(c):
    for i in range(8):
        c.save(); c.translate(64, 64); c.rotate(i * PI / 4)
        rrect(c, -10, -56, 20, 24, 5); c.fill(); c.restore()
    circle(c, 64, 64, 38); c.fill()
    c.set_operator(cairo.OPERATOR_CLEAR); circle(c, 64, 64, 15); c.fill(); c.set_operator(cairo.OPERATOR_OVER)


def ic_star(c):
    star_path(c, 64, 68, 56, .5, round_=.18); c.fill()


def ic_wave(c):
    c.set_line_width(10)
    for r in (20, 40, 60):
        c.new_path(); c.arc(20, 108, r, -PI / 2, 0); c.stroke()


# ---------------------------------------------------------------- avatars (256)
def face(c, cx, cy, r, skin):
    circle(c, cx, cy, r)
    c.set_source(rad(cx - r * .3, cy - r * .35, r * .1, r * 1.05, [(0, hexc('#FFE6D2')), (.6, skin), (1, tuple(x * .86 for x in skin[:3]) + (1,))]))
    c.fill()


def eyes_mouth(c, cx, cy, r):
    for sx in (-1, 1):
        circle(c, cx + sx * r * .36, cy - r * .02, r * .11); fill(c, hexc('#2B2233'))
        circle(c, cx + sx * r * .36 + r * .035, cy - r * .06, r * .04); fill(c, (1, 1, 1, 1))
        circle(c, cx + sx * r * .55, cy + r * .28, r * .12); fill(c, hexc('#FF8FA3', .45))
    c.new_path(); c.arc(cx, cy + r * .24, r * .26, .15 * PI, .85 * PI); c.close_path()
    fill(c, hexc('#8E2F3C'))
    c.new_path(); c.arc(cx, cy + r * .24, r * .26, .15 * PI, .85 * PI); c.close_path()
    c.save(); c.clip(); circle(c, cx, cy + r * .58, r * .16); fill(c, hexc('#F27A8A')); c.restore()


def avatar(name, bg, draw_back, draw_front, skin=SKIN):
    s, c = surf(256, 256)
    circle(c, 128, 128, 124)
    c.set_source(rad(128, 100, 10, 130, [(0, hexc(bg[0])), (1, hexc(bg[1]))]))
    c.fill()
    c.save(); circle(c, 128, 128, 124); c.clip()
    # shoulders
    draw_back(c)
    face(c, 128, 132, 70, skin)
    eyes_mouth(c, 128, 132, 70)
    draw_front(c)
    c.restore()
    save(s, 'avatar_' + name)


def shirt(col):
    def d(c):
        c.new_path(); c.arc(128, 300, 110, PI, 2 * PI); c.close_path()
        c.set_source(lin(0, 190, 0, 300, [(0, hexc(col)), (1, tuple(x * .8 for x in hexc(col)[:3]) + (1,))])); c.fill()
    return d


def hair_girl(col, band):
    def back(c):
        shirt('#F472B6')(c)
        c.new_path(); c.move_to(48, 190); c.curve_to(30, 90, 90, 50, 128, 52); c.curve_to(166, 50, 226, 90, 208, 190)
        c.curve_to(190, 210, 170, 200, 170, 180); c.line_to(86, 180); c.curve_to(86, 200, 66, 210, 48, 190); c.close_path()
        fill(c, hexc(col))
    def front(c):
        c.new_path(); c.move_to(60, 128); c.curve_to(60, 70, 110, 56, 128, 58); c.curve_to(150, 56, 200, 70, 196, 128)
        c.curve_to(170, 100, 140, 92, 128, 92); c.curve_to(110, 92, 80, 102, 60, 128); c.close_path(); fill(c, hexc(col))
        c.new_path(); c.arc(128, 132, 74, 1.1 * PI, 1.9 * PI); stroke(c, hexc(band), 12)
    return back, front


def hair_ponytail(col):
    def back(c):
        shirt('#A78BFA')(c)
        c.save(); c.translate(196, 110); c.rotate(.5)
        c.new_path(); c.scale(1, 1.9); circle(c, 0, 0, 26); c.restore(); fill(c, hexc(col))
    def front(c):
        c.new_path(); c.move_to(56, 130); c.curve_to(56, 66, 106, 54, 130, 56); c.curve_to(170, 56, 204, 80, 200, 128)
        c.curve_to(176, 96, 120, 84, 96, 100); c.curve_to(80, 108, 66, 118, 56, 130); c.close_path(); fill(c, hexc(col))
        circle(c, 190, 86, 12); fill(c, hexc('#F43F5E'))
    return back, front


def hair_boy(col, curly=False):
    def back(c):
        shirt('#60A5FA' if not curly else '#34D399')(c)
    def front(c):
        if curly:
            for i in range(9):
                a = PI * (1.05 + i * .1)
                circle(c, 128 + 66 * math.cos(a), 128 + 66 * math.sin(a), 22); fill(c, hexc(col))
            circle(c, 128, 70, 34); fill(c, hexc(col))
        else:
            c.new_path(); c.move_to(58, 120); c.curve_to(54, 70, 100, 50, 132, 54); c.curve_to(176, 56, 206, 84, 198, 122)
            c.curve_to(180, 98, 150, 96, 136, 86); c.curve_to(126, 100, 90, 104, 58, 120); c.close_path(); fill(c, hexc(col))
            c.new_path(); c.move_to(112, 60); c.curve_to(118, 40, 140, 36, 150, 46); stroke(c, hexc(col), 10)
    return back, front


def animal(name, bg, col, ears):
    s, c = surf(256, 256)
    circle(c, 128, 128, 124)
    c.set_source(rad(128, 100, 10, 130, [(0, hexc(bg[0])), (1, hexc(bg[1]))])); c.fill()
    c.save(); circle(c, 128, 128, 124); c.clip()
    base = hexc(col)
    ears(c, base)
    circle(c, 128, 140, 78)
    c.set_source(rad(108, 112, 8, 84, [(0, tuple(min(1, x * 1.15) for x in base[:3]) + (1,)), (1, tuple(x * .85 for x in base[:3]) + (1,))])); c.fill()
    circle(c, 128, 166, 34); fill(c, hexc('#FFF4E8'))
    circle(c, 128, 152, 10); fill(c, hexc('#3B2A2A'))
    for sx in (-1, 1):
        circle(c, 128 + sx * 28, 126, 9); fill(c, hexc('#2B2233'))
        circle(c, 128 + sx * 28 + 3, 123, 3); fill(c, (1, 1, 1, 1))
        circle(c, 128 + sx * 50, 156, 10); fill(c, hexc('#FF8FA3', .5))
    c.new_path(); c.move_to(116, 172); c.curve_to(122, 180, 134, 180, 140, 172); stroke(c, hexc('#3B2A2A'), 4)
    c.restore()
    save(s, 'avatar_' + name)


def draw_avatars():
    avatar('girl', ('#FFE3EC', '#F9A8C9'), *hair_girl('#9A5B34', '#F472B6'))
    avatar('boy', ('#DDEFFF', '#93C5FD'), *hair_boy('#7A4A2A'))
    avatar('girl2', ('#EDE7FF', '#C4B5FD'), *hair_ponytail('#F2C14E'))
    avatar('boy2', ('#DFF7EC', '#86EFAC'), *hair_boy('#2B2233', curly=True), skin=hexc('#E7B48C'))

    def bear_ears(c, b):
        for sx in (-1, 1):
            circle(c, 128 + sx * 58, 78, 26); fill(c, b); circle(c, 128 + sx * 58, 78, 13); fill(c, hexc('#F3C9A6'))
    animal('bear', ('#FFF3D6', '#FCD38A'), '#C08552', bear_ears)

    def bunny_ears(c, b):
        for sx in (-1, 1):
            c.save(); c.translate(128 + sx * 32, 52); c.rotate(sx * .18); c.scale(1, 2.4)
            circle(c, 0, 0, 20); c.restore(); fill(c, b)
            c.save(); c.translate(128 + sx * 32, 56); c.rotate(sx * .18); c.scale(1, 2.2)
            circle(c, 0, 0, 10); c.restore(); fill(c, hexc('#FFB8C8'))
    animal('bunny', ('#F1F5FF', '#C7D2FE'), '#F4F1EE', bunny_ears)


# ---------------------------------------------------------------- stickers (256) – 8 per track
def sticker(name, draw):
    s, c = surf(256, 256)
    # white sticker border: draw the shape fat in white first, then the real one
    c.save(); c.translate(0, 6); draw(c, 'shadow'); c.restore()
    draw(c, 'border')
    draw(c, 'art')
    save(s, 'st_' + name)


def paint(c, mode, col, grad=None):
    if mode == 'shadow':
        c.set_source_rgba(0, 0, 0, .22); c.set_line_width(26); c.stroke_preserve(); c.fill()
    elif mode == 'border':
        c.set_source_rgba(1, 1, 1, 1); c.set_line_width(22); c.stroke_preserve(); c.fill()
    else:
        if grad is not None:
            c.set_source(grad)
        else:
            c.set_source_rgba(*col)
        c.fill_preserve()
        c.set_source_rgba(*[x * .55 for x in col[:3]], 1); c.set_line_width(4); c.stroke()


def shade(col, x0, y0, x1, y1):
    return lin(x0, y0, x1, y1, [(0, tuple(min(1, v * 1.25 + .1) for v in col[:3]) + (1,)), (1, tuple(v * .8 for v in col[:3]) + (1,))])


def st_car(col, race=False, bus=False, truck=False):
    def d(c, mode):
        b = hexc(col)
        c.new_path()
        if bus:
            rrect(c, 28, 72, 200, 110, 26)
        elif truck:
            rrect(c, 30, 90, 120, 90, 14); rrect(c, 146, 70, 80, 110, 24)
        elif race:
            c.move_to(20, 168); c.curve_to(24, 140, 60, 132, 96, 128); c.line_to(120, 100); c.line_to(170, 100); c.line_to(190, 128)
            c.curve_to(220, 132, 238, 146, 236, 168); c.close_path()
        else:
            c.move_to(28, 170); c.line_to(28, 140); c.curve_to(28, 126, 40, 122, 56, 120); c.line_to(80, 84)
            c.curve_to(86, 76, 92, 74, 104, 74); c.line_to(152, 74); c.curve_to(164, 74, 170, 78, 176, 86); c.line_to(198, 120)
            c.curve_to(218, 122, 228, 130, 228, 144); c.line_to(228, 170); c.close_path()
        paint(c, mode, b, shade(b, 0, 70, 0, 180))
        if mode != 'art':
            for x in (72, 184):
                circle(c, x, 178, 28); paint(c, mode, b)
            return
        # windows
        c.new_path()
        if bus:
            for i in range(4):
                rrect(c, 44 + i * 46, 88, 36, 34, 8)
        elif truck:
            rrect(c, 166, 84, 44, 36, 8)
        elif race:
            c.move_to(126, 108); c.line_to(166, 108); c.line_to(178, 126); c.line_to(118, 126); c.close_path()
        else:
            c.move_to(90, 86); c.line_to(124, 86); c.line_to(124, 118); c.line_to(68, 118); c.close_path()
            c.move_to(134, 86); c.line_to(160, 86); c.line_to(184, 118); c.line_to(134, 118); c.close_path()
        fill(c, hexc('#BFE6FF'))
        for x in (72, 184):
            circle(c, x, 178, 26); fill(c, hexc('#2B2F3A')); circle(c, x, 178, 11); fill(c, hexc('#CBD2DE'))
        if race:
            rrect(c, 100, 140, 40, 22, 6); fill(c, (1, 1, 1, 1))
        circle(c, 220, 150, 7); fill(c, hexc('#FFE27A'))
    return d


def st_balloon(col, n=1):
    def d(c, mode):
        offs = [(0, 0)] if n == 1 else [(-46, 10), (46, 10), (0, -14)]
        cols = [col] if n == 1 else ['#F43F5E', '#3B82F6', '#FACC15']
        for (ox, oy), cc in zip(offs, cols):
            b = hexc(cc)
            c.new_path(); c.save(); c.translate(128 + ox, 100 + oy); c.scale(1, 1.18); circle(c, 0, 0, 58 if n == 1 else 46); c.restore()
            if mode == 'art':
                c.set_source(rad(108 + ox, 74 + oy, 4, 80, [(0, hexc('#FFFFFF')), (.3, b), (1, tuple(v * .7 for v in b[:3]) + (1,))]))
                c.fill_preserve(); c.set_source_rgba(*[v * .55 for v in b[:3]], 1); c.set_line_width(4); c.stroke()
            else:
                paint(c, mode, b)
            c.new_path(); c.move_to(128 + ox, 168 + oy * .2); c.curve_to(118 + ox * .5, 196, 138, 214, 128, 238)
            c.set_source_rgba(*((.55, .58, .65, 1) if mode == 'art' else (1, 1, 1, 1) if mode == 'border' else (0, 0, 0, .2)))
            c.set_line_width(5 if mode == 'art' else 14); c.stroke()
    return d


def st_star(col):
    def d(c, mode):
        b = hexc(col)
        star_path(c, 128, 134, 104, .5, round_=.18)
        paint(c, mode, b, lin(0, 30, 0, 230, [(0, hexc('#FFF7C2')), (.5, b), (1, tuple(v * .85 for v in b[:3]) + (1,))]))
        if mode == 'art':
            for sx in (-1, 1):
                circle(c, 128 + sx * 26, 128, 9); fill(c, hexc('#3B2A2A'))
            c.new_path(); c.arc(128, 146, 20, .15 * PI, .85 * PI); stroke(c, hexc('#3B2A2A'), 5)
    return d


def st_rocket(col):
    def d(c, mode):
        b = hexc(col)
        c.new_path(); c.move_to(128, 22); c.curve_to(176, 60, 180, 130, 162, 186); c.line_to(94, 186); c.curve_to(76, 130, 80, 60, 128, 22); c.close_path()
        paint(c, mode, hexc('#F1F5F9'), shade(hexc('#F1F5F9'), 80, 0, 180, 0))
        for sx in (-1, 1):
            c.new_path(); c.move_to(128 + sx * 36, 140); c.line_to(128 + sx * 70, 200); c.line_to(128 + sx * 30, 186); c.close_path()
            paint(c, mode, b)
        if mode == 'art':
            circle(c, 128, 100, 24); fill(c, hexc('#93C5FD')); circle(c, 128, 100, 24); stroke(c, b, 7)
            c.new_path(); c.move_to(104, 190); c.curve_to(110, 230, 146, 230, 152, 190); c.close_path(); fill(c, hexc('#FB923C'))
            c.new_path(); c.move_to(116, 190); c.curve_to(120, 214, 136, 214, 140, 190); c.close_path(); fill(c, hexc('#FDE047'))
    return d


def st_face(col, ears, snout='#FFF4E8', extra=None):
    def d(c, mode):
        b = hexc(col)
        ears(c, mode, b)
        circle(c, 128, 140, 84)
        paint(c, mode, b, rad(104, 108, 8, 92, [(0, tuple(min(1, v * 1.2) for v in b[:3]) + (1,)), (1, tuple(v * .85 for v in b[:3]) + (1,))]))
        if mode != 'art':
            return
        circle(c, 128, 168, 34); fill(c, hexc(snout))
        circle(c, 128, 154, 10); fill(c, hexc('#3B2A2A'))
        for sx in (-1, 1):
            circle(c, 128 + sx * 30, 126, 10); fill(c, hexc('#2B2233')); circle(c, 128 + sx * 30 + 3, 122, 3.5); fill(c, (1, 1, 1, 1))
            circle(c, 128 + sx * 54, 160, 11); fill(c, hexc('#FF8FA3', .5))
        c.new_path(); c.move_to(114, 176); c.curve_to(122, 186, 134, 186, 142, 176); stroke(c, hexc('#3B2A2A'), 4)
        if extra:
            extra(c)
    return d


def round_ears(c, mode, b, inner='#F3C9A6', y=64, dx=60, r=28):
    for sx in (-1, 1):
        circle(c, 128 + sx * dx, y, r); paint(c, mode, b)
        if mode == 'art':
            circle(c, 128 + sx * dx, y, r * .5); fill(c, hexc(inner))


def cat_ears(c, mode, b):
    for sx in (-1, 1):
        c.new_path(); c.move_to(128 + sx * 30, 70); c.line_to(128 + sx * 76, 30); c.line_to(128 + sx * 80, 100); c.close_path()
        paint(c, mode, b)


def long_ears(c, mode, b):
    for sx in (-1, 1):
        c.new_path(); c.save(); c.translate(128 + sx * 34, 50); c.rotate(sx * .2); c.scale(1, 2.3); circle(c, 0, 0, 22); c.restore()
        paint(c, mode, b)


def lion_mane(c, mode, b):
    for i in range(12):
        a = i * 2 * PI / 12
        circle(c, 128 + 84 * math.cos(a), 140 + 84 * math.sin(a), 34); paint(c, mode, hexc('#F59E0B'))


def st_ladybug():
    def d(c, mode):
        circle(c, 128, 74, 40); paint(c, mode, hexc('#2B2233'))
        circle(c, 128, 146, 90); paint(c, mode, hexc('#EF4444'), shade(hexc('#EF4444'), 0, 60, 0, 236))
        if mode != 'art':
            return
        c.move_to(128, 60); c.line_to(128, 236); stroke(c, hexc('#2B2233'), 6)
        for (x, y, r) in [(92, 116, 16), (164, 116, 16), (84, 170, 14), (172, 170, 14), (116, 204, 10), (140, 204, 10)]:
            circle(c, x, y, r); fill(c, hexc('#2B2233'))
        for sx in (-1, 1):
            circle(c, 128 + sx * 16, 66, 8); fill(c, (1, 1, 1, 1)); circle(c, 128 + sx * 16, 66, 4); fill(c, hexc('#2B2233'))
    return d


def st_butterfly():
    def d(c, mode):
        for sx in (-1, 1):
            c.new_path(); c.save(); c.translate(128 + sx * 52, 96); c.rotate(sx * .3); c.scale(1.1, 1); circle(c, 0, 0, 52); c.restore()
            paint(c, mode, hexc('#A78BFA'))
            c.new_path(); c.save(); c.translate(128 + sx * 44, 170); c.rotate(-sx * .3); circle(c, 0, 0, 38); c.restore()
            paint(c, mode, hexc('#F472B6'))
        rrect(c, 116, 60, 24, 150, 12); paint(c, mode, hexc('#3B2A4A'))
        if mode == 'art':
            for sx in (-1, 1):
                circle(c, 128 + sx * 54, 96, 16); fill(c, hexc('#FDE68A'))
                c.move_to(128, 64); c.curve_to(128 + sx * 10, 40, 128 + sx * 24, 30, 128 + sx * 30, 28); stroke(c, hexc('#3B2A4A'), 5)
    return d


def st_turtle():
    def d(c, mode):
        circle(c, 206, 150, 30); paint(c, mode, hexc('#86EFAC'))
        for x in (78, 170):
            circle(c, x, 196, 22); paint(c, mode, hexc('#86EFAC'))
        c.new_path(); c.arc(124, 176, 88, PI, 2 * PI); c.close_path(); paint(c, mode, hexc('#16A34A'), shade(hexc('#16A34A'), 0, 90, 0, 180))
        if mode == 'art':
            for (x, y) in [(96, 140), (150, 140), (124, 112)]:
                star_path(c, x, y, 18, .9, points=6, rot=0); fill(c, hexc('#15803D'))
            circle(c, 214, 142, 6); fill(c, hexc('#2B2233'))
    return d


def st_flower():
    def d(c, mode):
        rrect(c, 120, 140, 16, 100, 8); paint(c, mode, hexc('#22C55E'))
        for i in range(6):
            a = i * PI / 3
            circle(c, 128 + 50 * math.cos(a), 104 + 50 * math.sin(a), 36); paint(c, mode, hexc('#F472B6'))
        circle(c, 128, 104, 34); paint(c, mode, hexc('#FACC15'))
        if mode == 'art':
            for sx in (-1, 1):
                circle(c, 128 + sx * 12, 98, 5); fill(c, hexc('#3B2A2A'))
            c.new_path(); c.arc(128, 108, 12, .15 * PI, .85 * PI); stroke(c, hexc('#3B2A2A'), 4)
    return d


def st_simple(col, shape):
    def d(c, mode):
        b = hexc(col)
        shape(c)
        paint(c, mode, b, shade(b, 0, 30, 0, 230))
    return d


def heart(c):
    c.new_path(); c.move_to(128, 222); c.curve_to(40, 160, 20, 100, 60, 64); c.curve_to(92, 36, 120, 56, 128, 80)
    c.curve_to(136, 56, 164, 36, 196, 64); c.curve_to(236, 100, 216, 160, 128, 222); c.close_path()


def crown(c):
    c.new_path(); c.move_to(36, 196); c.line_to(28, 80); c.line_to(84, 132); c.line_to(128, 56); c.line_to(172, 132); c.line_to(228, 80); c.line_to(220, 196); c.close_path()


def gift(c):
    rrect(c, 40, 100, 176, 128, 18)


def trophy(c):
    c.new_path(); c.move_to(70, 40); c.line_to(186, 40); c.curve_to(186, 120, 160, 150, 128, 156); c.curve_to(96, 150, 70, 120, 70, 40); c.close_path()
    rrect(c, 114, 150, 28, 40, 6); rrect(c, 80, 186, 96, 34, 10)


def draw_stickers():
    walk = [('ladybug', st_ladybug()), ('butterfly', st_butterfly()), ('bunny', st_face('#F8FAFC', long_ears)),
            ('bear', st_face('#C08552', round_ears)), ('turtle', st_turtle()), ('cat', st_face('#FDBA74', cat_ears)),
            ('flower', st_flower()), ('lion', st_face('#FCD34D', lion_mane))]
    drive = [('car_red', st_car('#EF4444')), ('car_blue', st_car('#3B82F6')), ('bus', st_car('#FACC15', bus=True)),
             ('truck', st_car('#22C55E', truck=True)), ('race', st_car('#F97316', race=True)), ('car_purple', st_car('#A855F7')),
             ('rocket', st_rocket('#EF4444')), ('race2', st_car('#06B6D4', race=True))]
    aim = [('balloon_red', st_balloon('#F43F5E')), ('balloons', st_balloon(None, 3)), ('star', st_star('#FACC15')),
           ('rocket2', st_rocket('#8B5CF6')), ('heart', st_simple('#F43F5E', heart)), ('gift', st_simple('#22C55E', gift)),
           ('crown', st_simple('#FACC15', crown)), ('trophy', st_simple('#F59E0B', trophy))]
    names = []
    for lst in (walk, drive, aim):
        for n, d in lst:
            sticker(n, d)
            names.append(n)
    with open(os.path.join(OUT, 'stickers.txt'), 'w') as f:
        f.write('\n'.join(names) + '\n')
    # gift ribbon detail is fine without; done


# ---------------------------------------------------------------- app icon (adaptive: background + foreground)
def draw_app_icon():
    icons = os.path.join(ROOT, 'Assets/Icons')
    os.makedirs(icons, exist_ok=True)
    s, c = surf(432, 432)
    c.set_source(rad(216, 200, 10, 320, [(0, hexc('#3550A0')), (.55, hexc('#1A2350')), (1, hexc('#0E1430'))]))
    c.paint()
    s.write_to_png(os.path.join(icons, 'icon_bg.png'))
    s, c = surf(432, 432)
    c.set_source(rad(216, 216, 10, 170, [(0, (1, 1, 1, .35)), (1, (1, 1, 1, 0))]))
    c.paint()
    c.translate(216 - 64 * 1.9, 216 - 64 * 1.9)
    c.scale(1.9, 1.9)
    c.set_source_rgba(1, 1, 1, 1)
    ic_pad(c)
    s.write_to_png(os.path.join(icons, 'icon_fg.png'))
    # a flat full icon for the web page and the legacy launcher
    s, c = surf(512, 512)
    rrect(c, 0, 0, 512, 512, 110)
    c.set_source(rad(256, 236, 10, 360, [(0, hexc('#3550A0')), (.55, hexc('#1A2350')), (1, hexc('#0E1430'))]))
    c.fill()
    c.set_source(rad(256, 256, 10, 200, [(0, (1, 1, 1, .32)), (1, (1, 1, 1, 0))]))
    c.paint()
    c.translate(256 - 64 * 2.6, 256 - 64 * 2.6)
    c.scale(2.6, 2.6)
    c.set_source_rgba(1, 1, 1, 1)
    ic_pad(c)
    s.write_to_png(os.path.join(icons, 'icon_full.png'))
    os.makedirs(os.path.join(ROOT, 'docs/img'), exist_ok=True)
    s.write_to_png(os.path.join(ROOT, 'docs/img/icon.png'))


def main():
    draw_body(); draw_touchpad(); draw_lightbar(); draw_stick(); draw_face_buttons(); draw_dpad()
    draw_small_buttons(); draw_shoulders(); draw_hands(); draw_thumb(); draw_index_finger(); draw_thumbs_up()
    draw_side(); draw_arrows(); draw_soft(); draw_shape_balloons(); draw_avatars(); draw_stickers(); draw_app_icon()
    for n, f in [('speaker', ic_speaker), ('pause', ic_pause), ('play', ic_play), ('restart', ic_restart), ('map', ic_map),
                 ('lock', ic_lock), ('check', ic_check), ('plus', ic_plus), ('close', ic_close), ('back', ic_back),
                 ('walk', ic_walk), ('car', ic_car), ('target', ic_target), ('bluetooth', ic_bluetooth), ('phone', ic_phone),
                 ('album', ic_album), ('hand', ic_hand), ('pad', ic_pad), ('download', ic_download), ('gear', ic_gear),
                 ('star', ic_star), ('wave', ic_wave)]:
        icon(n, f)
    with open(os.path.join(OUT, 'pad_layout.txt'), 'w') as f:
        f.write('# name cx cy w h (gamepad canvas %dx%d, y down)\n' % (PW, PH))
        for k, (a, b, w, h) in layout.items():
            f.write('%s %.1f %.1f %.1f %.1f\n' % (k, a, b, w, h))
    if 'preview' in sys.argv:
        preview()


def preview():
    """Composite of the mirror gamepad, for looking at the drawing only."""
    s, c = surf(PW, PH + 200)
    c.set_source_rgba(*hexc('#141B3A')); c.paint()
    def place(png, name, flip=False):
        img = cairo.ImageSurface.create_from_png(os.path.join(OUT, png + '.png'))
        cx, cy, w, h = layout[name]
        c.save(); c.translate(cx, cy)
        if flip:
            c.scale(-1, 1)
        c.set_source_surface(img, -img.get_width() / 2, -img.get_height() / 2); c.paint(); c.restore()
    place('pad_trigger', 'pad_trigger_l'); place('pad_trigger', 'pad_trigger_r', True)
    place('pad_bumper', 'pad_bumper_l'); place('pad_bumper', 'pad_bumper_r', True)
    place('pad_body', 'pad_body'); place('pad_touchpad', 'pad_touchpad')
    place('pad_lightbar', 'pad_lightbar_l', True); place('pad_lightbar', 'pad_lightbar_r')
    place('pad_dpad', 'pad_dpad')
    for k in FACE_POS:
        place('pad_btn_' + k, 'pad_btn_' + k)
    place('pad_pill', 'pad_create'); place('pad_pill', 'pad_options'); place('pad_home', 'pad_home')
    place('pad_stick', 'pad_stick_l'); place('pad_stick', 'pad_stick_r')
    tx, ty = layout['thumb_tip'][:2]
    img = cairo.ImageSurface.create_from_png(os.path.join(OUT, 'thumb_l.png'))
    for (sx, (x, y)) in ((1, LS), (-1, RS)):
        c.save(); c.translate(x, y + 30); c.scale(sx, 1)
        c.set_source_surface(img, -img.get_width() / 2 - tx, -img.get_height() / 2 - ty); c.paint(); c.restore()
    place('hand_l', 'hand_l'); place('hand_l', 'hand_r', True)
    s.write_to_png(os.path.join(ROOT, 'Logs/pad_preview.png'))


if __name__ == '__main__':
    main()
