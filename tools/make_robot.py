"""Builds the game's own robot hero and its matching toy car in Blender, and renders the app icon (the robot's face).
Original design: a small rounded robot with a cream glossy shell, orange panels and joints, a big head with a dark
glossy visor, two glowing teal eyes and a small smile, round ear pieces and a short antenna with a glowing green ball.
Every moving part is its own object with its pivot where it hinges. The first letter of a mesh's name tells the game
which material to give it: S shell (cream), P panel (orange), V visor (dark glass), E eye (teal glow), G glow (green),
M metal (soft grey), R rubber (dark), L light (warm glow).
Usage: blender -b --python tools/make_robot.py -- <out dir> [icon dir]
Writes robot.fbx (detailed), robot_lo.fbx (for the many little robots by the road) and techcar.fbx."""
import bpy, bmesh, math, sys, os
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = argv[0] if argv else '/tmp/robot'
ICON = argv[1] if len(argv) > 1 else None
os.makedirs(OUT, exist_ok=True)

CREAM, ORANGE, VISOR, TEAL, GREEN, METAL, RUBBER = (.93, .86, .74), (.98, .42, .11), (.012, .014, .022), (.18, 1.0, .9), (.35, 1.0, .25), (.55, .58, .64), (.03, .03, .035)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(name, rgb, rough=.25, emit=0.0, metal=0.0, coat=0.0):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    b.inputs['Coat Weight'].default_value = coat
    if emit:
        b.inputs['Emission Color'].default_value = (*rgb, 1)
        b.inputs['Emission Strength'].default_value = emit
    return m


def M(prefix):
    return {
        'S': lambda: mat('Shell', CREAM, .18, coat=.6),
        'P': lambda: mat('Panel', ORANGE, .22, coat=.4),
        'V': lambda: mat('Visor', VISOR, .05, coat=1),
        'E': lambda: mat('Eye', TEAL, .3, emit=2.2),
        'G': lambda: mat('Glow', GREEN, .3, emit=2.5),
        'M': lambda: mat('Metal', METAL, .3, metal=.8),
        'R': lambda: mat('Rubber', RUBBER, .6),
        'L': lambda: mat('Light', (1, .8, .45), .3, emit=6),
    }[prefix]()


def link(o, parent=None):
    bpy.context.collection.objects.link(o)
    if parent:
        bpy.context.view_layer.update()
        o.parent = parent
        o.matrix_parent_inverse = parent.matrix_world.inverted()
    return o


def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    e.location = loc
    return link(e, parent)


def finish(name, bm, parent, smooth=True):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for f in me.polygons:
            f.use_smooth = True
    o = bpy.data.objects.new(name, me)
    o.data.materials.append(M(name[0]))
    return link(o, parent)


DETAIL = 1.0   # 1 for the hero, lower for the little robots


def superellipsoid(name, center, size, e=.45, parent=None, seg=None, rot=(0, 0, 0)):
    """A rounded box: a sphere pushed out towards a box (e=1 sphere, smaller = boxier)."""
    seg = seg or max(10, int(32 * DETAIL))
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(6, seg // 2), radius=1)
    for v in bm.verts:
        n = v.co.normalized()
        v.co = Vector(tuple(math.copysign(abs(c) ** e, c) * s / 2 for c, s in zip(n, size)))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=__import__('mathutils').Euler(rot).to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(center))
    return finish(name, bm, parent)


def cylinder(name, center, r, depth, axis='Z', parent=None, seg=None, bevel=0.0):
    seg = seg or max(12, int(40 * DETAIL))
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=depth)
    if axis == 'X':
        bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=__import__('mathutils').Matrix.Rotation(math.pi / 2, 3, 'Y'))
    elif axis == 'Y':
        bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=__import__('mathutils').Matrix.Rotation(math.pi / 2, 3, 'X'))
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(center))
    o = finish(name, bm, parent)
    if bevel:
        md = o.modifiers.new('b', 'BEVEL')
        md.width = bevel
        md.segments = 3
        md.limit_method = 'ANGLE'
        o.modifiers.new('w', 'WEIGHTED_NORMAL')
    return o


def sphere(name, center, r, parent=None):
    return superellipsoid(name, center, (2 * r, 2 * r, 2 * r), 1, parent)


def capsule(name, a, b, r, parent=None):
    """A rounded rod from a to b."""
    a, b = Vector(a), Vector(b)
    seg = max(10, int(24 * DETAIL))
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(8, seg // 2 + (seg // 2) % 2), radius=r)
    L = (b - a).length
    for v in bm.verts:
        if v.co.z > 0:
            v.co.z += L
    d = (b - a).normalized()
    q = Vector((0, 0, 1)).rotation_difference(d)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=q.to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=a)
    return finish(name, bm, parent)


def arc(name, center, r, thick, a0, a1, parent=None, face_y=-1):
    """A glowing arc in the XZ plane (a smile, a happy closed eye), a rounded tube."""
    seg = max(8, int(20 * DETAIL))
    bm = bmesh.new()
    ring = max(6, int(10 * DETAIL))
    rows = []
    for i in range(seg + 1):
        t = a0 + (a1 - a0) * i / seg
        c = Vector((math.cos(t) * r, 0, math.sin(t) * r))
        radial = Vector((math.cos(t), 0, math.sin(t)))
        row = []
        for j in range(ring):
            u = j * math.pi * 2 / ring
            p = c + radial * math.cos(u) * thick + Vector((0, 1, 0)) * math.sin(u) * thick
            row.append(bm.verts.new(p + Vector(center)))
        rows.append(row)
    for i in range(seg):
        for j in range(ring):
            k = (j + 1) % ring
            bm.faces.new((rows[i][j], rows[i][k], rows[i + 1][k], rows[i + 1][j]))
    # round caps
    for row, end in ((rows[0], a0), (rows[-1], a1)):
        bm.faces.new(row if end == a1 else list(reversed(row)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(name, bm, parent)


# ================================================================== the robot
def robot(detail=1.0):
    global DETAIL
    DETAIL = detail
    root = empty('Robot', (0, 0, 0))
    body = empty('Body', (0, 0, 0), root)
    # legs, pivot at the hip
    for side, n in ((-1, 'L'), (1, 'R')):
        leg = empty('Leg' + n, (side * .1, 0, .27), body)
        capsule('SThigh' + n, (side * .1, 0, .25), (side * .1, 0, .12), .062, leg)
        sphere('PKnee' + n, (side * .1, 0, .15), .058, leg)
        superellipsoid('PFoot' + n, (side * .105, -.025, .045), (.13, .19, .09), .5, leg)
        superellipsoid('MSole' + n, (side * .105, -.025, .006), (.125, .18, .02), .5, leg)
    # torso: an egg, an orange belly panel with a little glowing heart light, an orange belt
    superellipsoid('STorso', (0, 0, .41), (.42, .36, .34), .8, body)
    superellipsoid('PBelly', (0, -.155, .40), (.22, .07, .19), .5, body)
    superellipsoid('EHeart', (0, -.19, .42), (.05, .02, .05), 1, body)
    cylinder('PBelt', (0, 0, .29), .19, .05, parent=body, bevel=.015)
    cylinder('MNeck', (0, 0, .58), .07, .06, parent=body)
    # arms, pivot at the shoulder; they hang a little outwards
    for side, n in ((-1, 'L'), (1, 'R')):
        arm = empty('Arm' + n, (side * .2, 0, .5), body)
        sphere('PShoulder' + n, (side * .2, 0, .5), .065, arm)
        capsule('SUpper' + n, (side * .22, 0, .48), (side * .25, 0, .39), .052, arm)
        capsule('PFore' + n, (side * .25, 0, .39), (side * .26, -.01, .31), .05, arm)
        sphere('SHand' + n, (side * .265, -.012, .28), .06, arm)
    # head, pivot at the neck
    head = empty('Head', (0, 0, .6), body)
    superellipsoid('SHead', (0, 0, .78), (.56, .47, .44), .55, head)
    superellipsoid('PCrown', (0, .02, .965), (.22, .2, .07), .5, head)
    superellipsoid('VVisor', (0, -.175, .775), (.45, .16, .3), .45, head)
    for side, n in ((-1, 'L'), (1, 'R')):
        cylinder('PEar' + n, (side * .285, 0, .78), .095, .07, 'X', head, bevel=.02)
        cylinder('SEarIn' + n, (side * .322, 0, .78), .055, .02, 'X', head)
        eye = empty('Eye' + n, (side * .095, -.245, .8), head)
        superellipsoid('EEye' + n, (side * .095, -.248, .8), (.075, .03, .11), .7, eye)
        arc('EHappy' + n, (side * .095, -.252, .775), .045, .013, math.radians(20), math.radians(160), eye)
    arc('EMouth', (0, -.252, .735), .045, .011, math.radians(200), math.radians(340), head)
    # antenna with its glowing ball
    ant = empty('Antenna', (0, .02, .99), head)
    capsule('MStalk', (0, .02, .98), (0, .02, 1.08), .012, ant)
    sphere('GBall', (0, .02, 1.11), .04, ant)
    return root


# ================================================================== the toy car (front towards -Y)
def car():
    global DETAIL
    DETAIL = 1.0
    root = empty('TechCar', (0, 0, 0))
    superellipsoid('PSkirt', (0, 0, .2), (.6, 1.08, .18), .35, root)
    superellipsoid('SBody', (0, 0, .28), (.56, 1.02, .26), .4, root)
    superellipsoid('PHood', (0, -.3, .405), (.3, .32, .04), .5, root)
    superellipsoid('SCabin', (0, .1, .45), (.44, .5, .26), .5, root)
    superellipsoid('VWind', (0, -.11, .47), (.38, .1, .18), .45, root)
    superellipsoid('VWindL', (-.205, .1, .47), (.04, .34, .15), .45, root)
    superellipsoid('VWindR', (.205, .1, .47), (.04, .34, .15), .45, root)
    superellipsoid('VWindB', (0, .33, .47), (.34, .06, .15), .45, root)
    superellipsoid('PRoof', (0, .12, .585), (.3, .3, .03), .5, root)
    for x in (-.18, .18):
        superellipsoid('EHead%d' % (x > 0), (x, -.515, .27), (.12, .04, .07), .6, root)
        superellipsoid('LTail%d' % (x > 0), (x, .515, .27), (.1, .03, .05), .6, root)
    superellipsoid('MBumperF', (0, -.535, .17), (.5, .06, .08), .5, root)
    superellipsoid('MBumperB', (0, .535, .17), (.5, .06, .08), .5, root)
    capsule('MStalk', (.16, .3, .58), (.16, .32, .78), .01, root)
    sphere('GBall', (.16, .32, .8), .03, root)
    for n, (x, y) in (('wheel-fl', (-.29, -.32)), ('wheel-fr', (.29, -.32)), ('wheel-bl', (-.29, .33)), ('wheel-br', (.29, .33))):
        w = cylinder('R' + n, (x, y, .14), .14, .12, 'X', root, bevel=.03)
        w.name = n   # the game finds the wheels by name; R is the material letter
        w.data.name = n
        cylinder('PHub' + n, (x + (.062 if x > 0 else -.062), y, .14), .07, .01, 'X', w)
        cylinder('MCap' + n, (x + (.07 if x > 0 else -.07), y, .14), .03, .012, 'X', w)
    return root


def export(path, roots):
    bpy.ops.object.select_all(action='DESELECT')
    for r in roots:
        for o in [r] + list(r.children_recursive):
            o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, use_mesh_modifiers=True,
                             mesh_smooth_type='OFF', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=False, add_leaf_bones=False)
    print('EXPORTED', path)


reset()
r = robot(1.0)
export(os.path.join(OUT, 'robot.fbx'), [r])
reset()
r = robot(.45)
export(os.path.join(OUT, 'robot_lo.fbx'), [r])
reset()
c = car()
export(os.path.join(OUT, 'techcar.fbx'), [c])


# ================================================================== previews and the app icon
def studio(world_rgb=(.9, .95, 1), strength=.9):
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (*world_rgb, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = strength
    bpy.context.scene.world = w
    for loc, e, size in (((-2, -3, 3.5), 900, 3), ((3, -2, 2), 350, 3), ((0, 3, 3), 500, 2)):
        l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA'))
        l.data.energy = e
        l.data.size = size
        l.location = loc
        l.rotation_euler = (Vector((0, 0, .6)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        bpy.context.collection.objects.link(l)


def hide_happy():
    for o in list(bpy.data.objects):
        if o.name.startswith('EHappy'):
            bpy.data.objects.remove(o)


def render(path, w, h, cam_loc, target, lens, transparent=False, samples=64):
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    cam.location = cam_loc
    cam.rotation_euler = (Vector(target) - Vector(cam_loc)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = lens
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.film_transparent = transparent
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'Medium High Contrast'
    sc.view_settings.exposure = -1.6
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print('RENDERED', path)


if ICON:
    os.makedirs(ICON, exist_ok=True)
    # a preview of the whole robot and the car
    reset()
    r = robot(1.0)
    r.location = (-.35, 0, 0)
    r.rotation_euler = (0, 0, math.radians(-18))
    hide_happy()
    c = car()
    c.location = (.55, .3, 0)
    c.rotation_euler = (0, 0, math.radians(30))
    c.scale = (.8, .8, .8)
    studio()
    render(os.path.join(ICON, 'robot_preview.png'), 1200, 800, (0, -3.2, 1.0), (.1, 0, .45), 50, samples=48)
    # the icon foreground: the robot's face, looking at you, on a transparent background
    reset()
    r = robot(1.0)
    hide_happy()
    studio((1, 1, 1), .7)
    render(os.path.join(ICON, 'face.png'), 1024, 1024, (0, -2.0, .8), (0, 0, .8), 85, transparent=True, samples=64)
