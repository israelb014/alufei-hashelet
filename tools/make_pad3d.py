"""Builds the 3D DualSense-style mirror gamepad and the cartoon hands in Blender and exports them as one FBX.
Every movable part is its own object with its pivot where it hinges, named so the game can find it.
Model units: 1 unit = 400 pixels of the old 2D drawing, x right, y towards the top edge, z out of the top face.
Usage: blender -b --python tools/make_pad3d.py -- <out.fbx> [preview.png]"""
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = argv[0] if argv else '/tmp/pad3d.fbx'
PREVIEW = argv[1] if len(argv) > 1 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
S = 1 / 400.0
CX = 700


def P(px, py, z=0.0):
    return Vector(((px - CX) * S, (480 - py) * S, z))


# ---------------------------------------------------------------- materials (names are read by the game)
def mat(name, rgb, rough=.3, metal=0.0, emit=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if emit:
        b.inputs['Emission Color'].default_value = (*emit, 1)
        b.inputs['Emission Strength'].default_value = 2
    return m


M = {
    'white': mat('PadWhite', (.92, .93, .95), .22),
    'black': mat('PadBlack', (.035, .04, .06), .25),
    'grey': mat('PadGrey', (.09, .1, .13), .35),
    'symbol': mat('PadSymbol', (.55, .58, .64), .4),
    'light': mat('PadLight', (.35, .55, 1.0), .2, emit=(.3, .5, 1)),
    'skin': mat('Skin', (.98, .72, .55), .55),
    'nail': mat('Nail', (1.0, .88, .82), .3),
}


def new_obj(name, bm, material, parent=None, local=False):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    attach(o, parent, local)
    for f in me.polygons:
        f.use_smooth = True
    return o


def attach(o, parent, local=False):
    """Parents o; unless local, its coordinates stay world coordinates."""
    if not parent:
        return
    bpy.context.view_layer.update()
    o.parent = parent
    if not local:
        o.matrix_parent_inverse = parent.matrix_world.inverted()


def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(e)
    e.location = loc
    attach(e, parent)
    bpy.context.view_layer.update()
    return e


def bevel(o, width, segments=4, smooth=True):
    md = o.modifiers.new('bevel', 'BEVEL')
    md.width = width
    md.segments = segments
    md.limit_method = 'ANGLE'
    md.angle_limit = math.radians(35)
    md.harden_normals = False
    if smooth:
        o.modifiers.new('wn', 'WEIGHTED_NORMAL').keep_sharp = True
    return o


def bezier(p0, p1, p2, p3, n=10):
    pts = []
    for i in range(1, n + 1):
        t = i / n
        u = 1 - t
        pts.append((u ** 3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t ** 3 * p3[0],
                    u ** 3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t ** 3 * p3[1]))
    return pts


def path(start, segs, n=10):
    pts = [start]
    cur = start
    for s in segs:
        pts += bezier(cur, s[0], s[1], s[2], n)
        cur = s[2]
    return pts


def mirror_x(pts):
    return [(2 * CX - x, y) for x, y in pts]


def slab(name, pts2d, z0, z1, material, parent=None, bev=.03, seg=4):
    """Extrudes a pixel-space outline between z0 and z1 (model units)."""
    bm = bmesh.new()
    clean = []
    for p in pts2d:
        v = P(*p)
        if not clean or (v - clean[-1]).length > 1e-4:
            clean.append(v)
    if (clean[0] - clean[-1]).length < 1e-4:
        clean.pop()
    bottom = [bm.verts.new((v.x, v.y, z0)) for v in clean]
    top = [bm.verts.new((v.x, v.y, z1)) for v in clean]
    n = len(clean)
    bm.faces.new(top)
    bm.faces.new(list(reversed(bottom)))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method='BEAUTY', ngon_method='BEAUTY')
    o = new_obj(name, bm, material, parent)
    if bev:
        bevel(o, bev, seg)
    return o


def cylinder(name, r, z0, z1, material, at=(0, 0), seg=40, parent=None, bev=.02, dish=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(at[0], at[1], (z0 + z1) / 2))
    if dish:
        # a soft dish in the top, like a thumb stick cap
        top = [v for v in bm.verts if abs(v.co.z - z1) < 1e-5]
        cap = [f for f in bm.faces if all(abs(v.co.z - z1) < 1e-5 for v in f.verts)]
        res = bmesh.ops.inset_region(bm, faces=cap, thickness=r * .25, depth=0)
        res = bmesh.ops.inset_region(bm, faces=cap, thickness=r * .3, depth=-dish)
    o = new_obj(name, bm, material, parent)
    if bev:
        bevel(o, bev, 3)
    return o


def ellipsoid(name, center, size, material, parent=None, rot=(0, 0, 0), local=False):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=18, radius=1)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    o = new_obj(name, bm, material, parent, local)
    o.rotation_euler = rot
    o.location = center
    return o


def capsule(name, length, radius, material, parent=None, taper=1.0):
    """Along +Y from the origin (the pivot) to the rounded tip."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=radius)
    for v in bm.verts:
        if v.co.y > 0:
            v.co.y += length - 2 * radius
            v.co.x *= taper
            v.co.z *= taper
        v.co.y += radius
    o = new_obj(name, bm, material, parent, True)
    return o


def tube(name, pts, width, material, parent=None, closed=False):
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = width
    cu.bevel_resolution = 3
    sp = cu.splines.new('POLY')
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (p[0], p[1], p[2], 1)
    sp.use_cyclic_u = closed
    o = bpy.data.objects.new(name, cu)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.convert(target='MESH')
    o = bpy.context.view_layer.objects.active
    o.select_set(False)
    attach(o, parent)
    return o


# ---------------------------------------------------------------- the controller
root = empty('Pad', Vector((0, 0, 0)))

left = path((CX, 196), [
    ((560, 196), (470, 180), (400, 186)),
    ((330, 192), (286, 226), (270, 300)),
    ((250, 390), (222, 560), (214, 690)),
    ((206, 800), (238, 880), (320, 892)),
    ((392, 902), (432, 860), (456, 800)),
    ((486, 724), (530, 676), (600, 664)),
    ((650, 656), (680, 652), (CX, 652)),
], 12)
outline = left[:-1] + list(reversed(mirror_x(left)))[1:-1]
outline = list(reversed(outline))   # counter-clockwise in model space (y flips)
body = slab('Body', outline, -.42, 0, M['white'], root, bev=.075, seg=6)

bl = path((CX, 420), [
    ((640, 420), (520, 402), (470, 440)),
    ((430, 470), (440, 560), (470, 640)),
    ((492, 700), (520, 690), (600, 666)),
    ((650, 656), (680, 652), (CX, 652)),
], 10)
black_outline = list(reversed(bl[:-1] + list(reversed(mirror_x(bl)))[1:-1]))
slab('Panel', black_outline, -.02, .03, M['black'], root, bev=.02)

tp = path((520, 196), [((520, 196), (880, 196), (880, 196)),
                       ((876, 286), (866, 370), (820, 406)),
                       ((760, 418), (640, 418), (580, 406)),
                       ((534, 370), (524, 286), (520, 196))], 8)
slab('Touchpad', list(reversed(tp)), -.02, .035, M['white'], root, bev=.025)

# light bars along the touchpad sides
for side, name in ((1, 'LightbarR'), (-1, 'LightbarL')):
    pts = []
    for i in range(12):
        t = i / 11
        x = CX + side * (182 - 8 * t)
        y = 205 + t * 190
        pts.append((*P(x, y, .03)[:2], .035))
    tube(name, pts, .011, M['light'], root)

# dishes for the face buttons and the d-pad
cylinder('DpadDish', .27, -.03, .012, M['white'], tuple(P(396, 330)[:2]), parent=root, bev=.03)
cylinder('FaceDish', .3, -.03, .012, M['white'], tuple(P(1004, 330)[:2]), parent=root, bev=.03)

# sticks: a dark well and a stick that tilts round a pivot below the surface
STICK_R = 66 * S
for side, name, px in ((-1, 'L', 556), (1, 'R', 844)):
    c = P(px, 548)
    cylinder('Well' + name, STICK_R + .06, -.01, .035, M['grey'], (c.x, c.y), parent=root, bev=.02)
    piv = empty('Stick' + name, Vector((c.x, c.y, -.12)), root)
    cylinder('Shaft' + name, .05, -.12, .12, M['grey'], (c.x, c.y), parent=piv, bev=0)
    cylinder('Cap' + name, STICK_R, .1, .2, M['black'], (c.x, c.y), parent=piv, bev=.035, dish=.02)
    tube('Ridge' + name, [(c.x + math.cos(a) * (STICK_R - .012), c.y + math.sin(a) * (STICK_R - .012), .2) for a in [i * math.pi * 2 / 48 for i in range(48)]], .01, M['grey'], piv, closed=True)

# face buttons with their symbols
FACE = {'Triangle': (0, -1), 'Circle': (1, 0), 'Cross': (0, 1), 'Square': (-1, 0)}
for name, (dx, dy) in FACE.items():
    c = P(1004 + dx * 70, 330 + dy * 70)
    piv = empty('Btn' + name, Vector((c.x, c.y, 0)), root)
    cylinder('BtnCap' + name, .1, -.02, .06, M['white'], (c.x, c.y), parent=piv, bev=.025)
    r = .045
    z = .062
    if name == 'Triangle':
        pts = [(c.x + r * math.cos(math.pi / 2 + i * 2 * math.pi / 3), c.y - r * .1 + r * math.sin(math.pi / 2 + i * 2 * math.pi / 3), z) for i in range(3)]
        tube('Sym' + name, pts, .008, M['symbol'], piv, closed=True)
    elif name == 'Circle':
        tube('Sym' + name, [(c.x + r * .85 * math.cos(a), c.y + r * .85 * math.sin(a), z) for a in [i * math.pi * 2 / 32 for i in range(32)]], .008, M['symbol'], piv, closed=True)
    elif name == 'Square':
        k = r * .72
        tube('Sym' + name, [(c.x - k, c.y - k, z), (c.x + k, c.y - k, z), (c.x + k, c.y + k, z), (c.x - k, c.y + k, z)], .008, M['symbol'], piv, closed=True)
    else:
        k = r * .75
        tube('Sym' + name + 'A', [(c.x - k, c.y - k, z), (c.x + k, c.y + k, z)], .008, M['symbol'], piv)
        tube('Sym' + name + 'B', [(c.x - k, c.y + k, z), (c.x + k, c.y - k, z)], .008, M['symbol'], piv)

# d-pad: four rounded arrow keys
dpc = P(396, 330)
dpad = empty('Dpad', Vector((dpc.x, dpc.y, 0)), root)
for i in range(4):
    a = i * math.pi / 2
    pts = [(-26, 24), (-26, 92), (0, 104), (26, 92), (26, 24), (0, 4)]
    rot = [(396 + x * math.cos(a) - y * math.sin(a), 330 - (x * math.sin(a) + y * math.cos(a))) for x, y in pts]
    o = slab('DpadKey%d' % i, rot, -.02, .055, M['white'], dpad, bev=.018)

# small buttons
for name, px in (('Create', 486), ('Options', 914)):
    c = P(px, 228)
    piv = empty('Btn' + name, Vector((c.x, c.y, 0)), root)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1)
    for v in bm.verts:
        v.co = Vector((c.x + v.co.x * .035, c.y + v.co.y * .065, .02 + v.co.z * .03))
    new_obj('BtnCap' + name, bm, M['white'], piv)
hc = P(CX, 560)
home = empty('BtnHome', Vector((hc.x, hc.y, 0)), root)
cylinder('BtnCapHome', .065, .0, .055, M['grey'], (hc.x, hc.y), parent=home, bev=.02)
tube('SymHome', [(hc.x + .025 * math.cos(a), hc.y + .025 * math.sin(a), .057) for a in [i * math.pi * 2 / 24 for i in range(24)]], .006, M['symbol'], home, closed=True)

# shoulder buttons and triggers along the top edge (y > top). Triggers hinge at their top back edge.
for side, name in ((-1, 'L'), (1, 'R')):
    bx = 396 if side < 0 else 2 * CX - 396
    c = P(bx, 186)
    piv = empty('Bumper' + name, Vector((c.x, c.y, -.06)), root)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector((c.x + v.co.x * .46, c.y + .02 + v.co.y * .1, -.07 + v.co.z * .09))
    o = new_obj('BumperCap' + name, bm, M['white'], piv)
    bevel(o, .04, 4)
    hinge = empty('Trigger' + name, Vector((c.x, c.y + .02, -.13)), root)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        # a curved paddle: hangs forward and down from the hinge, curling towards the hand
        t = v.co.y + .5
        v.co = Vector((c.x + v.co.x * .4, c.y + .08 + v.co.y * .2, -.24 + v.co.z * .16 - t * t * .06))
    o = new_obj('TriggerCap' + name, bm, M['black'], hinge)
    bevel(o, .05, 4)

# ---------------------------------------------------------------- cartoon hands (mittens), seen from the child
for side, name in ((-1, 'L'), (1, 'R')):
    sx = lambda x: CX + side * (CX - x) * -1 if side > 0 else x
    def X(px):
        return px if side < 0 else 2 * CX - px
    hand = root
    # a chubby rounded palm over the grip, the soft pad at the thumb's base, a short wrist going down out of view
    ellipsoid('Palm' + name, P(X(350), 905, .03), (.4, .47, .25), M['skin'], hand, rot=(0, 0, side * -.3))
    ellipsoid('PalmThenar' + name, P(X(415), 820, .1), (.2, .24, .15), M['skin'], hand, rot=(0, 0, side * -.5))
    ellipsoid('Wrist' + name, P(X(330), 1135, -.04), (.28, .46, .2), M['skin'], hand)
    # four plump fingers wrapping round the outside of the grip
    for i, (fx, fy) in enumerate([(214, 668), (200, 735), (204, 802), (222, 866)]):
        ellipsoid('Finger%s%d' % (name, i), P(X(fx), fy, -.07), (.15, .082, .12), M['skin'], hand, rot=(0, 0, side * (.25 - i * .12)))
    # thumb: pivot at its base, modelled along +Y; the game points its tip at the stick cap
    base = P(X(445), 780, .1)
    tb = empty('Thumb' + name, base, root)
    th = capsule('ThumbMesh' + name, .6, .105, M['skin'], tb, taper=.92)
    ellipsoid('Nail' + name, Vector((0, .5, .085)), (.065, .075, .022), M['nail'], tb, local=True)
    # index finger: rests on the trigger, visible when the pad turns to show its top edge
    ib = empty('Index' + name, P(X(300), 330, -.34), root)
    capsule('IndexMesh' + name, .6, .085, M['skin'], ib, taper=.95)
    ellipsoid('IndexNail' + name, Vector((0, .54, .055)), (.045, .055, .018), M['nail'], ib, local=True)

# thumbs up (right hand), shown at the end of a stage
tu = empty('ThumbsUp', P(1080, 760, .25), root)
ellipsoid('Fist', Vector((0, 0, 0)), (.26, .3, .22), M['skin'], tu, local=True)
for i in range(4):
    ellipsoid('Knuckle%d' % i, Vector((.2, .16 - i * .11, .02)), (.1, .07, .1), M['skin'], tu, local=True)
t2 = capsule('ThumbUp', .42, .085, M['skin'], tu)
t2.location = (-.08, .12, .05)
ellipsoid('ThumbUpNail', Vector((-.08, .5, .12)), (.05, .06, .02), M['nail'], tu, local=True)

# ---------------------------------------------------------------- export
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.select_set(True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, object_types={'EMPTY', 'MESH'}, use_mesh_modifiers=True,
                         mesh_smooth_type='OFF', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=False, add_leaf_bones=False)
print('EXPORTED', OUT)

if PREVIEW:
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    cam.location = (0, -1.2, 7)
    cam.rotation_euler = (math.radians(10), 0, 0)
    cam.data.lens = 70
    bpy.context.scene.camera = cam
    for (loc, e) in (((2, -2, 5), 600), ((-3, 1, 4), 250)):
        l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA'))
        l.data.energy = e
        l.data.size = 3
        l.location = loc
        l.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        bpy.context.collection.objects.link(l)
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (.05, .07, .16, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = .8
    bpy.context.scene.world = w
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 24
    sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 1000, 800
    sc.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
    print('PREVIEW', PREVIEW)
