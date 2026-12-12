"""Headless Blender: hinged doors, lockers and the small mission items no free source offers (DECISIONS D-153),
modelled to real sizes.

Run: blender -b --factory-startup --python tools/art/blender_hardware.py [-- --preview out.png]
Writes FBX parts (no textures) to Assets/_Game/Art/World/Hardware/, and hardware.json with the material
slots each part uses. Every part keeps its useful pivot:
  leaf_panel_<cm>.fbx   two panel timber leaf for a double opening that wide, hinge at the origin, with hinge knuckles
  leaf_service_<cm>.fbx flush steel leaf with a wired glass vision slot and kick plates
  handle.fbx            the levers of both faces, pivot on the spindle; lockset.fbx the roses and key cylinder round them
  astragal.fbx          cover strip for the leaf that closes last
  jamb.fbx, head_<cm>.fbx  frame through a 0.3 m wall with mitred architraves
Blender x runs to Unity -x, so a leaf that reaches along Unity +x is modelled along Blender -x.
Items (keys, card, phone, battery, jack, fuse, locker) stand with their base on the origin and face Blender -y.
Material slots: wood (UVs in metres, grain along U), metal, dark, glass, steel, red, yellow, white, screen.
"""
import json
import math
import os
import sys
import bpy
import bmesh
from mathutils import Matrix, Vector

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "World", "Hardware")
HEIGHT = 2.265       # leaf height: the opening is 2.4 m over a 0.1 m floor slab
THICK = 0.044
OPENINGS = (150, 160, 200)  # double door openings in centimetres
JAMB = 0.022         # lining each side of the opening
WALL = 0.3
SLOTS = ("wood", "metal", "dark", "glass", "steel", "red", "yellow", "white", "screen")
WOOD, METAL, DARK, GLASS, STEEL, RED, YELLOW, WHITE, SCREEN = range(9)
SPINDLE = 1.0        # handle height


def new_mesh():
    bm = bmesh.new()  # its layers first: adding one later drops every held face
    bm.loops.layers.uv.verify()
    bm.faces.layers.int.new("grain")
    return bm


def box(bm, x0, x1, y0, y1, z0, z1, slot=0, bevel=0.0, grain="z"):
    """Axis aligned box; grain is the axis the wood runs along."""
    geom = bmesh.ops.create_cube(bm, size=1.0)
    verts = geom["verts"]
    for v in verts:
        v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    faces = {f for v in verts for f in v.link_faces}
    paint(bm, faces, slot, grain)  # before the bevel: it hands the grain on to the faces it makes
    if bevel > 0:
        edges = {e for f in faces for e in f.edges}
        made = bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=2, profile=0.6, affect="EDGES")
        paint(bm, [f for f in made["faces"] if f.is_valid], slot, grain)


def paint(bm, faces, slot, grain="z"):
    tag = bm.faces.layers.int.get("grain")
    for f in faces:
        f.material_index = slot
        f[tag] = {"x": 0, "y": 1, "z": 2}[grain]


def unwrap(bm):
    """Box projected UVs in metres with U along each piece's grain."""
    uv = bm.loops.layers.uv.verify()
    tag = bm.faces.layers.int.get("grain")
    for f in bm.faces:
        n, g = f.normal, f[tag]
        axes = [a for a in range(3) if a != max(range(3), key=lambda a: abs(n[a]))]
        u = g if g in axes else axes[0]
        v = [a for a in axes if a != u][0]
        for loop in f.loops:
            loop[uv].uv = (loop.vert.co[u], loop.vert.co[v])


def panel(bm, x0, x1, z0, z1):
    """Raised and fielded panel on both faces: a stepped moulding down into the leaf and up to the field."""
    half = THICK / 2
    # inset from the stile edge, depth under the stile's face
    steps = [(0.0, 0.0), (0.004, 0.0015), (0.010, 0.0035), (0.013, 0.009), (0.022, 0.0125), (0.028, 0.0125), (0.066, 0.0055), (0.070, 0.0035), (0.074, 0.0035)]
    for side in (-1, 1):
        rings = []
        for inset, depth in steps:
            y = side * (half - depth)
            rings.append([bm.verts.new(c) for c in ((x0 + inset, y, z0 + inset), (x1 - inset, y, z0 + inset), (x1 - inset, y, z1 - inset), (x0 + inset, y, z1 - inset))])
        faces = []
        for a, b in zip(rings, rings[1:]):
            for k in range(4):
                q = [a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]]
                f = bm.faces.new(q if side < 0 else q[::-1])
                paint(bm, [f], 0, "x" if k % 2 == 0 else "z")
        f = bm.faces.new(rings[-1] if side < 0 else rings[-1][::-1])
        paint(bm, [f], 0, "z")


def cylinder(bm, centre, axis, radius, length, slot, segments=20, bevel=0.0):
    rot = Vector((0, 0, 1)).rotation_difference(Vector(axis)).to_matrix().to_4x4()
    geom = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=length,
                                 matrix=Matrix.Translation(centre) @ rot)
    faces = {f for v in geom["verts"] for f in v.link_faces}
    paint(bm, faces, slot, "x")
    if bevel > 0:
        rims = {e for f in faces if len(f.verts) > 4 for e in f.edges}
        made = bmesh.ops.bevel(bm, geom=list(rims), offset=bevel, segments=2, profile=0.5, affect="EDGES")
        paint(bm, [f for f in made["faces"] if f.is_valid], slot, "x")


def hinges(bm):
    for z in (0.22, HEIGHT / 2 + 0.1, HEIGHT - 0.22):
        for side in (1,):
            cylinder(bm, (0.004, side * (THICK / 2 + 0.004), z), (0, 0, 1), 0.0075, 0.1, 1, 14, 0.0015)
            for dz in (-0.053, 0.053):
                cylinder(bm, (0.004, side * (THICK / 2 + 0.004), z + dz), (0, 0, 1), 0.0055, 0.008, 1, 12, 0.002)
            box(bm, -0.032, 0.0, side * (THICK / 2 - 0.0005), side * (THICK / 2 + 0.0015), z - 0.05, z + 0.05, 1)


def leaf_width(opening):
    """Half of what the linings leave, with 3 mm at the hinges and 4 mm where the leaves meet."""
    return (opening / 100.0 - 2 * JAMB - 0.010) / 2


def leaf_panel(opening):
    bm = new_mesh()
    w, half = leaf_width(opening), THICK / 2
    stile, top, lock, bottom = 0.115, 0.13, 0.15, 0.23
    lock_z = SPINDLE - 0.18
    box(bm, -w, -w + stile, -half, half, 0.0, HEIGHT, 0, 0.0015, "z")
    box(bm, -stile, 0.0, -half, half, 0.0, HEIGHT, 0, 0.0015, "z")
    for z0, z1 in ((0.0, bottom), (lock_z - lock / 2, lock_z + lock / 2), (HEIGHT - top, HEIGHT)):
        box(bm, -w + stile, -stile, -half, half, z0, z1, 0, 0.0008, "x")
    panel(bm, -w + stile, -stile, bottom, lock_z - lock / 2)
    panel(bm, -w + stile, -stile, lock_z + lock / 2, HEIGHT - top)
    # lock face plate in the closing edge
    box(bm, -w - 0.0008, -w + 0.001, -0.011, 0.011, SPINDLE - 0.12, SPINDLE + 0.06, 1)
    hinges(bm)
    return bm


def leaf_service(opening):
    bm = new_mesh()
    w, half = leaf_width(opening), THICK / 2
    gx0, gx1, gz0, gz1 = -w + 0.17, -w + 0.33, 1.25, 1.95
    for x0, x1, z0, z1 in ((-w, gx0, 0, HEIGHT), (gx1, 0.0, 0, HEIGHT), (gx0, gx1, 0, gz0), (gx0, gx1, gz1, HEIGHT)):
        box(bm, x0, x1, -half, half, z0, z1, 0, 0.0)
    for side in (-1, 1):  # glazing bead, kick plate
        for x0, x1, z0, z1 in ((gx0 - 0.018, gx0 + 0.006, gz0 - 0.018, gz1 + 0.018), (gx1 - 0.006, gx1 + 0.018, gz0 - 0.018, gz1 + 0.018),
                               (gx0, gx1, gz0 - 0.018, gz0 + 0.006), (gx0, gx1, gz1 - 0.006, gz1 + 0.018)):
            y = side * half
            box(bm, x0, x1, min(y, y + side * 0.006), max(y, y + side * 0.006), z0, z1, 1, 0.001)
        y = side * half
        box(bm, -w + 0.03, -0.03, min(y, y + side * 0.0015), max(y, y + side * 0.0015), 0.03, 0.3, 1)
    box(bm, gx0, gx1, -0.003, 0.003, gz0, gz1, 3)
    box(bm, -w - 0.0008, -w + 0.001, -0.011, 0.011, SPINDLE - 0.12, SPINDLE + 0.06, 1)
    hinges(bm)
    return bm


def lever(bm, side):
    """One face's lever: a round neck out of the rose, a soft bend, and a flattened grip that returns to the door."""
    face = side * THICK / 2
    path = [(0, 0.004), (0, 0.030), (0.002, 0.040), (0.008, 0.0475), (0.018, 0.0515), (0.035, 0.0525), (0.060, 0.0525), (0.085, 0.052),
            (0.105, 0.051), (0.118, 0.048), (0.1255, 0.042), (0.1275, 0.034), (0.1275, 0.026)]
    sizes = [(0.0095, 0.0095)] * 3 + [(0.0095, 0.0093), (0.0098, 0.0085), (0.0105, 0.0075), (0.011, 0.007), (0.011, 0.0068), (0.0108, 0.0066),
             (0.0102, 0.0064), (0.0095, 0.0062), (0.0088, 0.0058), (0.0078, 0.005)]
    rings, n = [], 14
    for i, (x, out) in enumerate(path):
        a, b = path[max(0, i - 1)], path[min(len(path) - 1, i + 1)]
        t = Vector((b[0] - a[0], 0, 0)) + Vector((0, b[1] - a[1], 0))
        t.normalize()
        across = Vector((-t.y, t.x, 0))  # in the bend's plane
        tall, flat = sizes[i]
        ring = []
        for k in range(n):
            ang = 2 * math.pi * k / n
            c, s = math.cos(ang), math.sin(ang)
            p = Vector((x, out, 0)) + across * (flat * math.copysign(abs(c) ** 0.8, c)) + Vector((0, 0, tall * math.copysign(abs(s) ** 0.8, s)))
            ring.append(bm.verts.new((p.x, face + side * p.y, p.z)))
        rings.append(ring)
    faces = []
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            faces.append(bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k])))
    faces.append(bm.faces.new(rings[-1]))
    paint(bm, faces, 1, "x")


def handle():
    """The turning part: both levers on one spindle, pointing towards the hinges (Blender +x)."""
    bm = new_mesh()
    for side in (-1, 1):
        lever(bm, side)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def lockset():
    """The fixed part: roses, key escutcheons with cylinders on one face and a thumb turn on the other."""
    bm = new_mesh()
    for side in (-1, 1):
        y = side * (THICK / 2 + 0.004)
        cylinder(bm, (0, y, 0), (0, side, 0), 0.026, 0.008, 1, 32, 0.002)
        cylinder(bm, (0, side * (THICK / 2 + 0.010), 0), (0, side, 0), 0.0135, 0.006, 1, 28, 0.0015)
        cylinder(bm, (0, y, -0.072), (0, side, 0), 0.026, 0.008, 1, 32, 0.002)
        cylinder(bm, (0, side * (THICK / 2 + 0.009), -0.069), (0, side, 0), 0.0085, 0.006, 1, 24, 0.001)
        if side > 0:
            box(bm, -0.0012, 0.0012, side * (THICK / 2 + 0.0118), side * (THICK / 2 + 0.0124), -0.0745, -0.064, 2)
            cylinder(bm, (0, side * (THICK / 2 + 0.0119), -0.069), (0, side, 0), 0.0026, 0.0012, 2, 12)
        else:
            cylinder(bm, (0, side * (THICK / 2 + 0.018), -0.069), (0, side, 0), 0.005, 0.014, 1, 16, 0.001)
            box(bm, -0.004, 0.004, side * (THICK / 2 + 0.036), side * (THICK / 2 + 0.022), -0.085, -0.053, 1, 0.0025)
    return bm


def profile(bm, along, length_from, length_to, slot=0):
    """Jamb lining with a stop and an architrave on each wall face, run along z (jamb) or x (head)."""
    half = WALL / 2
    for side in (-1, 1):
        # architrave in section: a flat band, a bead and a thicker outer edge
        for a0, a1, out in ((-0.012, 0.052, 0.014), (0.052, 0.060, 0.010), (0.060, 0.082, 0.020)):
            y0, y1 = side * (half - 0.004), side * (half + out)
            lo, hi = min(y0, y1), max(y0, y1)
            if along == "z":
                box(bm, a0, a1, lo, hi, length_from, length_to + a1, slot, 0.0025, "z")
            else:
                box(bm, length_from, length_to, lo, hi, a0, a1, slot, 0.0025, "x")
    if along == "z":
        box(bm, -0.022, 0.004, -half, half, length_from, length_to, slot, 0.001, "z")
        box(bm, -0.034, -0.020, -THICK / 2 - 0.034, -THICK / 2 - 0.004, length_from, length_to - 0.02, slot, 0.0015, "z")
    else:
        box(bm, length_from, length_to, -half, half, -0.022, 0.004, slot, 0.001, "x")
        box(bm, length_from, length_to, -THICK / 2 - 0.034, -THICK / 2 - 0.004, -0.034, -0.020, slot, 0.0015, "x")


def jamb():
    bm = new_mesh()
    profile(bm, "z", 0.0, 2.4)
    for v in bm.verts:
        if v.co.z > 2.0:
            v.co.z = 2.4 + v.co.x  # mitred into the head
    return bm


def head(opening):
    bm = new_mesh()
    half = opening / 200.0
    profile(bm, "x", -half, half)
    for v in bm.verts:
        v.co.x = math.copysign(half + v.co.z, v.co.x)
    return bm


def astragal():
    """Cover strip on one leaf's meeting edge, so no light shows between the two."""
    bm = new_mesh()
    box(bm, -0.014, 0.012, -THICK / 2 - 0.009, -THICK / 2 + 0.001, 0.0, HEIGHT, 0, 0.003, "z")
    return bm


# ── Items ────────────────────────────────────────────────────────────────


def ring(bm, centre, radius, thick, slot, squash=1.0, normal="z"):
    n, m = 28, 8
    loops = []
    for i in range(n):
        a = 2 * math.pi * i / n
        loop = []
        for k in range(m):
            b = 2 * math.pi * k / m
            r = radius + thick * math.cos(b)
            p = Vector((r * math.cos(a), r * math.sin(a) * squash, thick * math.sin(b)))
            if normal == "y":
                p = Vector((p.x, -p.z, p.y))
            loop.append(bm.verts.new(Vector(centre) + p))
        loops.append(loop)
    faces = [bm.faces.new((loops[i][k], loops[(i + 1) % n][k], loops[(i + 1) % n][(k + 1) % m], loops[i][(k + 1) % m])) for i in range(n) for k in range(m)]
    paint(bm, faces, slot, "x")


def key():
    """A cut cylinder key lying flat, 7 cm long, on a split ring."""
    bm = new_mesh()
    cylinder(bm, (-0.022, 0, 0.0012), (0, 0, 1), 0.013, 0.0022, METAL, 24, 0.0005)
    box(bm, -0.010, 0.038, -0.0042, 0.0042, 0.0001, 0.0023, METAL, 0.0003)
    for k, (x, deep) in enumerate(((0.006, 0.0016), (0.012, 0.0026), (0.018, 0.0012), (0.024, 0.0022), (0.030, 0.0017))):
        box(bm, x, x + 0.0035, 0.0038, 0.0042 + deep, 0.0001, 0.0023, METAL)
    box(bm, -0.006, 0.036, -0.0006, 0.0006, 0.0022, 0.0027, DARK)
    cylinder(bm, (-0.030, 0, 0.0024), (0, 0, 1), 0.003, 0.0004, DARK, 14)
    ring(bm, (-0.041, 0, 0.0016), 0.0125, 0.0008, METAL)
    return bm


def key_fob():
    """Car key: a soft black remote with three buttons and its blade."""
    bm = new_mesh()
    box(bm, -0.018, 0.018, -0.035, 0.035, 0.0, 0.013, DARK, 0.0045)
    for k, slot in enumerate((STEEL, STEEL, RED)):
        box(bm, -0.009, 0.009, 0.016 - k * 0.018, 0.027 - k * 0.018, 0.0122, 0.0142, slot, 0.0008)
    box(bm, -0.004, 0.004, 0.033, 0.075, 0.0045, 0.0075, METAL, 0.0004)
    ring(bm, (0, -0.045, 0.006), 0.012, 0.0009, METAL)
    return bm


def access_card():
    """Contactless staff card in a clear holder with a clip."""
    bm = new_mesh()
    box(bm, -0.043, 0.043, -0.027, 0.027, 0.0, 0.0016, WHITE, 0.0005)
    box(bm, -0.043, 0.043, 0.012, 0.022, 0.00161, 0.0018, RED)
    box(bm, -0.037, -0.017, -0.020, 0.006, 0.00161, 0.0018, STEEL)
    for k in range(3):
        box(bm, -0.010, 0.030 - k * 0.008, 0.001 - k * 0.007, 0.004 - k * 0.007, 0.00161, 0.0018, DARK)
    box(bm, -0.006, 0.006, 0.027, 0.042, 0.0004, 0.0026, METAL, 0.0004)
    return bm


def phone():
    bm = new_mesh()
    box(bm, -0.0365, 0.0365, -0.0755, 0.0755, 0.0, 0.0078, DARK, 0.0022)
    box(bm, -0.0335, 0.0335, -0.0715, 0.0715, 0.0077, 0.0081, SCREEN)
    cylinder(bm, (0, 0.066, 0.0082), (0, 0, 1), 0.002, 0.0003, DARK, 12)
    return bm


def battery():
    """12 V car battery with a lid, handle, posts and terminal caps."""
    bm = new_mesh()
    box(bm, -0.13, 0.13, -0.085, 0.085, 0.0, 0.165, DARK, 0.005)
    box(bm, -0.132, 0.132, -0.087, 0.087, 0.163, 0.192, STEEL, 0.004)
    for x in (-0.085, -0.05, -0.015, 0.02, 0.055, 0.09):
        cylinder(bm, (x, 0.03, 0.194), (0, 0, 1), 0.011, 0.006, DARK, 16, 0.001)
    for x, slot in ((-0.095, RED), (0.095, DARK)):
        cylinder(bm, (x, -0.045, 0.196), (0, 0, 1), 0.017, 0.012, slot, 20, 0.002)
        cylinder(bm, (x, -0.045, 0.208), (0, 0, 1), 0.0085, 0.02, METAL, 18, 0.001)
    box(bm, -0.105, 0.105, -0.0875, -0.0853, 0.03, 0.14, YELLOW)
    box(bm, -0.095, 0.02, -0.0885, -0.0873, 0.095, 0.125, DARK)
    box(bm, -0.095, 0.06, -0.0885, -0.0873, 0.05, 0.062, DARK)
    for x in (-0.118, 0.118):
        box(bm, x - 0.006, x + 0.006, -0.012, 0.012, 0.18, 0.222, DARK, 0.002)
    box(bm, -0.124, 0.124, -0.012, 0.012, 0.216, 0.226, DARK, 0.003)
    return bm


def jack():
    """Hydraulic bottle jack with its pump handle."""
    bm = new_mesh()
    box(bm, -0.06, 0.06, -0.055, 0.055, 0.0, 0.016, RED, 0.003)
    cylinder(bm, (0, 0, 0.085), (0, 0, 1), 0.042, 0.14, RED, 32, 0.004)
    cylinder(bm, (0, 0, 0.163), (0, 0, 1), 0.036, 0.018, STEEL, 32, 0.003)
    cylinder(bm, (0, 0, 0.195), (0, 0, 1), 0.016, 0.05, METAL, 24)
    cylinder(bm, (0, 0, 0.224), (0, 0, 1), 0.021, 0.012, STEEL, 24, 0.002)
    cylinder(bm, (0.052, 0, 0.045), (0, 0, 1), 0.011, 0.06, STEEL, 18, 0.001)
    cylinder(bm, (0.052, 0, 0.085), (0, 0, 1), 0.007, 0.03, METAL, 14)
    box(bm, 0.036, 0.075, -0.011, 0.011, 0.088, 0.106, STEEL, 0.002)
    cylinder(bm, (0.17, 0, 0.12), (1, 0, 0.14), 0.0085, 0.2, METAL, 16, 0.001)
    cylinder(bm, (0.25, 0, 0.131), (1, 0, 0.14), 0.0115, 0.07, DARK, 16, 0.002)
    box(bm, -0.025, 0.025, -0.0432, -0.0405, 0.06, 0.12, YELLOW)
    return bm


def fuse():
    """Large cartridge fuse: a white ceramic body between two blade caps."""
    bm = new_mesh()
    cylinder(bm, (0, 0, 0.022), (1, 0, 0), 0.02, 0.075, WHITE, 28, 0.001)
    for s in (-1, 1):
        cylinder(bm, (s * 0.043, 0, 0.022), (1, 0, 0), 0.0215, 0.02, METAL, 28, 0.002)
        box(bm, min(s * 0.05, s * 0.085), max(s * 0.05, s * 0.085), -0.011, 0.011, 0.02, 0.024, METAL, 0.0006)
    box(bm, -0.022, 0.022, -0.0206, -0.0196, 0.012, 0.032, RED)
    return bm


def locker_body():
    """Steel cabinet 1.2 x 2.0 x 0.42 m, open at the front, with three shelves."""
    bm = new_mesh()
    w, d, h, t = 0.6, 0.21, 2.0, 0.018
    box(bm, -w, -w + t, -d, d, 0.0, h, STEEL, 0.002)
    box(bm, w - t, w, -d, d, 0.0, h, STEEL, 0.002)
    box(bm, -w, w, d - t, d, 0.0, h, STEEL)
    box(bm, -w + t, w - t, -d, d - t, 0.0, 0.08, STEEL, 0.002)
    box(bm, -w + t, w - t, -d, d - t, h - t, h, STEEL, 0.002)
    for z in (0.62, 1.08, 1.54):
        box(bm, -w + t, w - t, -d + 0.03, d - t, z - 0.012, z, STEEL, 0.002)
    return bm


def locker_door():
    """Its pair of doors: folded edges, louvres top and bottom, hinges and a locking lever. Closes the locker's front."""
    bm = new_mesh()
    y0, y1 = -0.232, -0.212
    for s in (-1, 1):
        x0, x1 = (-0.596, -0.002) if s < 0 else (0.002, 0.596)
        box(bm, x0, x1, y0, y1, 0.085, 1.99, STEEL, 0.004)
        mid = (x0 + x1) / 2
        for z in (0.28, 0.32, 0.36, 0.40, 1.62, 1.66, 1.70, 1.74):
            box(bm, mid - 0.14, mid + 0.14, y0 - 0.005, y0 + 0.002, z, z + 0.014, STEEL, 0.002)
            box(bm, mid - 0.13, mid + 0.13, y0 - 0.0005, y0 + 0.001, z - 0.008, z, DARK)
        for z in (0.35, 1.04, 1.72):
            cylinder(bm, (s * 0.599, y0 + 0.002, z), (0, 0, 1), 0.008, 0.09, METAL, 12, 0.001)
    box(bm, 0.028, 0.062, y0 - 0.006, y0 + 0.002, 0.96, 1.14, DARK, 0.003)
    box(bm, 0.037, 0.053, y0 - 0.034, y0 - 0.02, 0.975, 1.095, METAL, 0.004)
    cylinder(bm, (0.045, y0 - 0.014, 1.085), (0, -1, 0), 0.0075, 0.024, METAL, 16)
    cylinder(bm, (0.045, y0 - 0.0065, 1.118), (0, -1, 0), 0.0085, 0.003, METAL, 18)
    box(bm, 0.044, 0.046, y0 - 0.0085, y0 - 0.0075, 1.113, 1.123, DARK)
    return bm


def finish(name, bm, smooth=math.radians(40)):
    bm.normal_update()
    unwrap(bm)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    used = sorted({p.material_index for p in mesh.polygons})
    for p in mesh.polygons:
        p.material_index = used.index(p.material_index)
    for slot in used:
        mesh.materials.append(bpy.data.materials.get(SLOTS[slot]) or bpy.data.materials.new(SLOTS[slot]))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.shade_smooth_by_angle(angle=smooth)
    return obj


def export(obj):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, obj.name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    print(f"[hardware] {obj.name}: {sum(len(p.vertices) - 2 for p in obj.data.polygons)} tris, {tuple(round(d, 3) for d in obj.dimensions)}")


def preview(parts, path):
    """One leaf in its frame with the Poly Haven veneer, to check the joinery and the lever by eye."""
    scene = bpy.context.scene
    tex = os.path.join(OUT, "..", "..", "..", "..", "..", "SourceArt", "Downloads", "polyhaven", "american_walnut_veneer")
    diff = [f for f in os.listdir(tex) if "diff" in f and not f.startswith(".")][0]
    for slot, colour, metal, rough in (("wood", (0.3, 0.17, 0.09, 1), 0, 0.45), ("metal", (0.62, 0.6, 0.57, 1), 1, 0.28), ("dark", (0.01, 0.01, 0.01, 1), 0, 0.6), ("glass", (0.7, 0.8, 0.8, 1), 0, 0.05), ("steel", (0.2, 0.24, 0.25, 1), 0.3, 0.45),
                                       ("red", (0.5, 0.03, 0.02, 1), 0, 0.35), ("yellow", (0.8, 0.5, 0.03, 1), 0, 0.5), ("white", (0.85, 0.85, 0.82, 1), 0, 0.4), ("screen", (0.02, 0.03, 0.05, 1), 0, 0.08)):
        m = bpy.data.materials[slot]
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = colour
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
        if slot == "wood":
            t = m.node_tree.nodes.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(os.path.join(tex, diff))
            m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    for o in parts.values():
        o.hide_render = True
    def put(name, loc, rot=0.0, scale=(1, 1, 1)):
        o = parts[name].copy()
        o.hide_render = False
        o.location, o.rotation_euler, o.scale = loc, (0, 0, rot), scale
        scene.collection.objects.link(o)
    put("jamb", (0.8, 0, 0))
    put("jamb", (-0.8, 0, 0), math.pi)
    put("head_160", (0, 0, 2.4))
    w = leaf_width(160)
    for sign in (1, -1):
        hinge = Vector(((0.8 - JAMB - 0.003) * sign, 0, 0.01))
        rot = 0 if sign > 0 else math.pi
        put("leaf_panel_160", hinge, rot)
        lock = hinge + Vector(((-w + 0.06) * sign, 0, SPINDLE))
        put("handle", lock, rot)
        put("lockset", lock, rot)
        if sign > 0:
            put("astragal", hinge + Vector((-w, 0, 0)), rot)
    for i, name in enumerate(ITEMS):  # the items enlarged on a shelf beside the door
        size = max(parts[name].dimensions)
        o = parts[name].copy()
        o.hide_render = False
        o.scale = [0.55 / size] * 3
        flat = name in ("key", "key_fob", "access_card", "phone")
        o.location, o.rotation_euler = (1.5 + (i % 3) * 0.7, 0, 1.65 - (i // 3) * 0.75), (1.2 if flat else 0, 0, 0 if flat else 0.35)
        scene.collection.objects.link(o)
    light = bpy.data.lights.new("a", "AREA"); light.energy = 90; light.size = 2
    lo = bpy.data.objects.new("a", light); lo.location = (-1.5, -3, 2.6); lo.rotation_euler = (1.0, 0, -0.45); scene.collection.objects.link(lo)
    scene.world = bpy.data.worlds.new("w"); scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.8, 0.8, 0.85, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scene.render.engine = "CYCLES"; scene.cycles.samples = 48; scene.cycles.use_denoising = True
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); scene.collection.objects.link(co); scene.camera = co
    for i, (loc, look, lens, res) in enumerate((((-0.9, -3.6, 1.5), (0, 0, 1.2), 35, (760, 960)), ((-0.32, -0.62, 1.22), (0.02, 0, 1.0), 45, (960, 960)), ((2.2, -4.2, 1.4), (2.2, 0, 1.15), 55, (960, 960)))):
        co.location = loc
        co.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        cam.lens = lens
        scene.render.resolution_x, scene.render.resolution_y = res
        scene.render.filepath = path.replace(".png", f"_{i}.png")
        bpy.ops.render.render(write_still=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
parts = {}
for cm in OPENINGS:
    for kind, make in (("leaf_panel", leaf_panel), ("leaf_service", leaf_service), ("head", head)):
        parts[f"{kind}_{cm}"] = finish(f"{kind}_{cm}", make(cm))
ITEMS = {"key": key, "key_fob": key_fob, "access_card": access_card, "phone": phone, "battery": battery, "jack": jack, "fuse": fuse,
         "locker_body": locker_body, "locker_door": locker_door}
for name, make in {"handle": handle, "lockset": lockset, "jamb": jamb, "astragal": astragal, **ITEMS}.items():
    parts[name] = finish(name, make())
for part in parts.values():
    export(part)
with open(os.path.join(OUT, "hardware.json"), "w") as f:
    json.dump({"parts": [{"name": n, "slots": [m.name for m in o.data.materials]} for n, o in parts.items()]}, f, indent=1)
if "--preview" in sys.argv:
    preview(parts, sys.argv[sys.argv.index("--preview") + 1])
