"""Renders the backgrounds of the toy-tech world in Blender Cycles:
hub.png      the bright white hall behind the menus: blue LED strips on the ceiling, a circuit floor with a glowing
             round platform, rounded white walls with little screens and gadgets, grass and flowers in white planters,
             softly out of focus like the mockups.
techsky.hdr  a dark panorama for inside the stages (a huge dim dome with pale light strips far away); the game tints
             it per world and uses it as sky, ambient light and reflections.
Usage: blender -b --python tools/make_hub.py -- <circuit.png> <out dir> [samples]"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Euler, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
CIRCUIT, OUT = argv[0], argv[1]
SAMPLES = int(argv[2]) if len(argv) > 2 else 96
os.makedirs(OUT, exist_ok=True)
rnd = random.Random(3)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def principled(name, rgb, rough=.3, emit=0.0, ergb=None, coat=0.0, metal=0.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Coat Weight'].default_value = coat
    b.inputs['Metallic'].default_value = metal
    b.inputs['Alpha'].default_value = alpha
    if emit:
        b.inputs['Emission Color'].default_value = (*(ergb or rgb), 1)
        b.inputs['Emission Strength'].default_value = emit
    return m


def circuit_floor(name, base, line_rgb, strength, scale):
    """White glossy floor with glowing circuit traces from the tileable texture."""
    m = principled(name, base, .22, coat=.5)
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(CIRCUIT)
    mapping = nt.nodes.new('ShaderNodeMapping')
    mapping.inputs['Scale'].default_value = (scale, scale, scale)
    coord = nt.nodes.new('ShaderNodeTexCoord')
    nt.links.new(coord.outputs['Generated' if False else 'Object'], mapping.inputs['Vector'])
    nt.links.new(mapping.outputs['Vector'], tex.inputs['Vector'])
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.inputs['A'].default_value = (0, 0, 0, 1)
    mix.inputs['B'].default_value = (*line_rgb, 1)
    nt.links.new(tex.outputs['Color'], mix.inputs['Factor'])
    nt.links.new(mix.outputs['Result'], b.inputs['Emission Color'])
    b.inputs['Emission Strength'].default_value = strength
    return m


def obj(name, bm, material, loc=(0, 0, 0), smooth=True):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for f in me.polygons:
            f.use_smooth = True
    o = bpy.data.objects.new(name, me)
    o.location = loc
    o.data.materials.append(material)
    bpy.context.collection.objects.link(o)
    return o


def rbox(name, size, material, loc, e=.25, rot=(0, 0, 0), seg=28):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=1)
    for v in bm.verts:
        n = v.co.normalized()
        v.co = Vector(tuple(math.copysign(abs(c) ** e, c) * s / 2 for c, s in zip(n, size)))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=Euler(rot).to_matrix())
    return obj(name, bm, material, loc)


def cyl(name, r, h, material, loc, seg=64, rot=(0, 0, 0), r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=Euler(rot).to_matrix())
    o = obj(name, bm, material, loc)
    md = o.modifiers.new('b', 'BEVEL')
    md.width = min(.08, h * .3)
    md.segments = 4
    md.limit_method = 'ANGLE'
    return o


def torus(name, R, r, material, loc, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=96, minor_segments=12, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    bpy.ops.object.shade_smooth()
    return o


def plane(name, w, h, material, loc, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=.5)
    bmesh.ops.scale(bm, vec=(w, h, 1), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector(), matrix=Euler(rot).to_matrix())
    return obj(name, bm, material, loc, smooth=False)


# ================================================================== the white hall behind the menus
def hub():
    reset()
    white = principled('white', (.82, .86, .92), .16, coat=.7)
    soft = principled('soft', (.62, .68, .78), .35)
    led = principled('led', (.3, .7, 1), .3, emit=12, ergb=(.1, .45, 1))
    led2 = principled('led2', (.3, .7, 1), .3, emit=6, ergb=(.08, .4, 1))
    screen = principled('screen', (.02, .03, .06), .08, coat=1)
    ui = principled('ui', (.2, .8, 1), .3, emit=5, ergb=(.25, .75, 1))
    ui2 = principled('ui2', (1, .55, .2), .3, emit=4, ergb=(1, .5, .15))
    ui3 = principled('ui3', (.5, 1, .45), .3, emit=4, ergb=(.4, 1, .4))
    orange = principled('orange', (.98, .45, .12), .25, coat=.4)
    floor_m = circuit_floor('floor', (.8, .84, .9), (.15, .5, 1), 5, .18)
    grass_m = principled('grass', (.12, .45, .08), .6)
    soil = principled('soil', (.18, .32, .08), .8)

    W, H, L = 13.0, 6.2, 40.0
    plane('floor', W * 2, L, floor_m, (0, L / 2 - 8, 0))
    # walls: a base, rounded panels with gaps that glow, and a curved cove up to the ceiling
    for s in (-1, 1):
        rbox('wallBase', (.8, L, 1.0), soft, (s * W / 2, L / 2 - 8, .5), .3)
        for i in range(9):
            y = -4 + i * 3.6
            rbox('panel', (.35, 3.2, 2.6), white, (s * (W / 2 - .2), y, 2.4), .25)
            plane('gapLed', .06, 2.4, led2, (s * (W / 2 - .05), y + 1.8, 2.4), (0, math.pi / 2, 0))
            if i % 3 == 1:
                rbox('screen', (.1, 1.9, 1.15), screen, (s * (W / 2 - .42), y, 2.5), .2)
                for k in range(3):
                    plane('ui', .02, .9 - k * .22, [ui, ui2, ui3][k], (s * (W / 2 - .48), y - .25 + k * .05, 2.75 - k * .28), (0, math.pi / 2, 0))
                rbox('dot', (.05, .14, .14), ui, (s * (W / 2 - .47), y + .6, 2.25), 1)
            if i % 3 == 2:
                # a little shelf of gadgets
                rbox('shelf', (.7, 2.2, .12), white, (s * (W / 2 - .55), y, 1.7), .3)
                rbox('gadget', (.4, .5, .4), white, (s * (W / 2 - .6), y - .6, 1.98), .35)
                rbox('gadgetLed', (.05, .3, .08), ui, (s * (W / 2 - .82), y - .6, 2.05), .5)
                cyl('can', .2, .5, orange, (s * (W / 2 - .6), y + .1, 2.01))
                rbox('box', (.45, .45, .35), screen, (s * (W / 2 - .6), y + .75, 1.94), .3)
                rbox('boxUi', (.03, .3, .16), ui3, (s * (W / 2 - .84), y + .75, 1.96), .5)
        plane('wall', L, H, white, (s * (W / 2 + .1), L / 2 - 8, H / 2), (math.pi / 2, 0, math.pi / 2))
        rbox('cove', (2.4, L, .7), white, (s * (W / 2 - .9), L / 2 - 8, H - .55), .3, (0, s * .5, 0))
    # ceiling with long blue LED strips running away from the camera
    plane('ceiling', W, L, white, (0, L / 2 - 8, H), (math.pi, 0, 0))
    for x in (-3.2, 3.2):
        rbox('stripHousing', (.75, L, .25), white, (x, L / 2 - 8, H - .12), .3)
        rbox('strip', (.42, L, .1), led, (x, L / 2 - 8, H - .25), .4)
    for x in (-5.0, 5.0):
        rbox('strip2', (.25, L, .1), led2, (x, L / 2 - 8, H - .9), .4, (0, (1 if x > 0 else -1) * .5, 0))
    # far wall with a glowing round doorway
    plane('back', W, H, white, (0, L - 8, H / 2), (math.pi / 2, 0, 0))
    torus('door', 1.9, .12, led, (0, L - 8.2, 2.1), (math.pi / 2, 0, 0))
    # the round platform in the middle with its glowing ring
    cyl('podium', 3.4, .3, white, (0, 4.5, .15))
    torus('podiumRing', 3.35, .06, led, (0, 4.5, .3))
    torus('podiumRing2', 2.2, .03, led2, (0, 4.5, .31))
    # planters with grass and flowers, front left and right (as in the mockups), and a pair further back
    flower_cols = [(1, .2, .5), (1, .55, .05), (1, 1, 1), (1, .15, .12), (.6, .3, 1), (1, .85, .1)]
    petals = [principled('petal%d' % i, c, .45) for i, c in enumerate(flower_cols)]
    centre = principled('centre', (1, .8, .2), .5)
    flowers = []
    for i, pm in enumerate(petals):
        bm = bmesh.new()
        for k in range(5):
            a = k * math.pi * 2 / 5
            mat = Matrix.Translation((math.cos(a) * .045, math.sin(a) * .045, 0)) @ Matrix.Diagonal((.05, .035, .012, 1))
            bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=1, matrix=mat)
        f = obj('flower%d' % i, bm, pm, (100, 0, 0))
        c = rbox('fc', (.04, .04, .025), centre, (100, 0, .012), 1)
        c.parent = f
        stem = cyl('stem', .006, .25, grass_m, (100, 0, -.125), seg=6)
        stem.parent = f
        flowers.append(f)
    grass_ms = [principled('g%d' % i, c, .55) for i, c in enumerate([(.13, .5, .08), (.2, .62, .1), (.1, .4, .07)])]

    def planter(x, y, r, h):
        cyl('planter', r, h, white, (x, y, h / 2), seg=72)
        torus('planterLed', r * .98, .025, led2, (x, y, h * .35))
        cyl('soil', r * .9, .05, soil, (x, y, h - .02), seg=64)
        # grass: thin tapered blades, three greens
        for gi, gm in enumerate(grass_ms):
            bm = bmesh.new()
            for k in range(int(900 * r * r)):
                a = rnd.random() * math.pi * 2
                d = math.sqrt(rnd.random()) * r * .88
                bx, by = math.cos(a) * d, math.sin(a) * d
                hh = rnd.uniform(.16, .36)
                lean = Vector((rnd.uniform(-.08, .08), rnd.uniform(-.08, .08), 0))
                yaw = rnd.random() * math.pi
                side = Vector((math.cos(yaw), math.sin(yaw), 0)) * .012
                v0 = bm.verts.new(Vector((bx, by, 0)) - side)
                v1 = bm.verts.new(Vector((bx, by, 0)) + side)
                v2 = bm.verts.new(Vector((bx, by, hh)) + lean)
                bm.faces.new((v0, v1, v2))
            o = obj('grass', bm, gm, (x, y, h), smooth=False)
        # flowers: copies of the flower pieces, scattered over the grass
        for k in range(int(26 * r * r)):
            a = rnd.random() * math.pi * 2
            d = math.sqrt(rnd.random()) * r * .82
            src = rnd.choice(flowers)
            for part in [src] + list(src.children):
                c = part.copy()
                bpy.context.collection.objects.link(c)
                if part is src:
                    c.location = (x + math.cos(a) * d, y + math.sin(a) * d, h + rnd.uniform(.22, .34))
                    c.rotation_euler = (rnd.uniform(-.3, .3), rnd.uniform(-.3, .3), rnd.random() * 6)
                    sc = rnd.uniform(2.0, 3.0)
                    c.scale = (sc, sc, sc)
                    holder = c
                else:
                    c.parent = holder

    planter(-5.4, -1.2, 1.7, .7)
    planter(5.6, -.8, 1.6, .7)
    planter(-4.4, 12, 1.2, .7)
    planter(4.6, 13, 1.2, .7)

    # lighting: the LEDs light the hall; a soft sky fill and two big soft lights from the ceiling
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .7, 1, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = .35
    bpy.context.scene.world = w
    for y in (0, 10, 22):
        l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA'))
        l.data.energy = 450
        l.data.size = 5
        l.data.color = (.8, .9, 1)
        l.location = (0, y, H - .4)
        bpy.context.collection.objects.link(l)

    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    cam.location = (0, -8.5, 2.0)
    cam.rotation_euler = (Vector((0, 6, 1.6)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 24
    cam.data.dof.use_dof = True
    cam.data.dof.focus_distance = 13
    cam.data.dof.aperture_fstop = 1.6
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = SAMPLES
    sc.cycles.use_denoising = True
    sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 2560, 1080
    sc.view_settings.view_transform = 'AgX'
    sc.view_settings.look = 'AgX - Medium High Contrast'
    sc.view_settings.exposure = -.5
    sc.render.filepath = os.path.join(OUT, 'hub.png')
    sc.render.image_settings.file_format = 'PNG'
    bpy.ops.render.render(write_still=True)
    print('RENDERED hub')


# ================================================================== the dark panorama inside the stages
def techsky():
    reset()
    dark = principled('dark', (.02, .025, .045), .35, coat=.4)
    led = principled('led', (1, 1, 1), .3, emit=5, ergb=(.85, .92, 1))
    led2 = principled('led2', (1, 1, 1), .3, emit=2.5, ergb=(.8, .9, 1))
    dot = principled('dot', (1, 1, 1), .3, emit=8, ergb=(1, 1, 1))
    # a huge dome: ribs of light strips running up, a ring of panels low down, scattered tiny lights like far machines
    bpy.ops.mesh.primitive_uv_sphere_add(radius=200, segments=96, ring_count=48)
    dome = bpy.context.active_object
    dome.data.materials.append(dark)
    for i in range(24):
        a = i * math.pi * 2 / 24
        for k in range(10):
            el = math.radians(6 + k * 7)
            p = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el))) * 190
            rbox('rib', (1.4, 1.4, 11), led2 if k % 3 else led, p, .5, (0, math.pi / 2 - el, a), seg=10)
    for i in range(48):
        a = i * math.pi * 2 / 48
        p = Vector((math.cos(a), math.sin(a), 0)) * 185 + Vector((0, 0, 9))
        rbox('band', (2, 26, 1.2), led, p, .5, (0, 0, a), seg=10)
    for i in range(400):
        a = rnd.random() * math.pi * 2
        el = math.radians(rnd.uniform(-2, 50))
        p = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el))) * 180
        s = rnd.uniform(.4, 1.3)
        rbox('dot', (s, s, s), dot, p, 1, seg=8)
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (.01, .012, .02, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = 1
    bpy.context.scene.world = w
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    cam.location = (0, 0, 2)
    cam.rotation_euler = (math.pi / 2, 0, -math.pi / 2)
    cam.data.type = 'PANO'
    cam.data.panorama_type = 'EQUIRECTANGULAR'
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = max(32, SAMPLES // 3)
    sc.cycles.use_denoising = True
    sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 2048, 1024
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'HDR'
    sc.render.filepath = os.path.join(OUT, 'techsky.hdr')
    bpy.ops.render.render(write_still=True)
    print('RENDERED techsky')


which = argv[3] if len(argv) > 3 else 'both'
if which in ('both', 'hub'):
    hub()
if which in ('both', 'sky'):
    techsky()
