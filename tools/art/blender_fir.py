"""Game versions of the Poly Haven CC0 firs (fir_tree_01, fir_sapling_medium) for the snow mountain (D-154).

The originals are modelled needle by needle (up to 4 million triangles). Each keeps its own trunk and the place, length
and bend of every one of its branches; the needles of a branch become a bent card that shows a bough of fir_tree_01
itself, rendered from above without light (colour, cut-out and normal map in one atlas of 4 x 2 cells).

Run: Blender -b --factory-startup -P tools/art/blender_fir.py
Writes Assets/_Game/Art/World/Nature/fir_tree_01/: fir_<n>.fbx, fir_<n>_far.fbx (slots trunk, boughs), T_FirBoughs_*.png, bark.
"""
import math
import os
import random
import shutil

import bpy
import numpy as np
from mathutils import Matrix, Vector, kdtree

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Nature", "fir_tree_01")
CW, CH, COLS, ROWS = 512, 1024, 4, 2
os.makedirs(OUT, exist_ok=True)


def components(n, tri):
    """Connected part of every vertex (smallest vertex index in it)."""
    e = np.concatenate([tri[:, :2], tri[:, 1:]])
    l = np.arange(n)
    while True:
        m = np.minimum(l[e[:, 0]], l[e[:, 1]])
        k = l.copy()
        np.minimum.at(k, e[:, 0], m)
        np.minimum.at(k, e[:, 1], m)
        k = k[k]
        if (k == l).all():
            return l
        l = k


class Tree:
    """Branches of one source tree: spine points from the trunk outward and the needles that belong to each."""

    def __init__(self, obj):
        me = obj.data
        me.calc_loop_triangles()
        nt = len(me.loop_triangles)
        tri = np.empty(nt * 3, "i4"); me.loop_triangles.foreach_get("vertices", tri); tri = tri.reshape(-1, 3)
        mat = np.empty(nt, "i4"); me.loop_triangles.foreach_get("material_index", mat)
        v = np.empty(len(me.vertices) * 3, "f4"); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3).astype("f8")
        names = [m.name for m in me.materials]
        _, weld = np.unique(np.round(v * 20000).astype("i8"), axis=0, return_inverse=True)
        weld = weld.ravel()
        loops = np.empty(nt * 3, "i4"); me.loop_triangles.foreach_get("loops", loops)
        uv = np.empty(len(me.loops) * 2, "f4"); me.uv_layers.active.data.foreach_get("uv", uv)
        self.uv = uv.reshape(-1, 2)[loops.reshape(-1, 3)]
        self.obj, self.v, self.tri, self.mat, self.names = obj, v, tri, mat, names
        twig = next(i for i, n in enumerate(names) if "twig" in n)
        wood = [i for i, n in enumerate(names) if "twig" not in n and "dead" not in n]

        def islands(mask):
            idx = np.nonzero(mask)[0]
            w = weld[tri[idx]]
            used, inv = np.unique(w, return_inverse=True)
            inv = inv.reshape(-1, 3)
            return idx, components(len(used), inv)[inv[:, 0]]

        idx, lab = islands(np.isin(mat, wood))
        parts = {}
        for l in np.unique(lab):
            t = idx[lab == l]
            parts[l] = (t, v[np.unique(tri[t])])
        self.height = v[:, 2].max()
        trunk = max(parts, key=lambda l: np.ptp(parts[l][1][:, 2]))
        self.trunk_tris = parts[trunk][0]
        tp = parts[trunk][1]
        zs = np.linspace(0, tp[:, 2].max(), 60)
        self.axis = np.array([tp[np.abs(tp[:, 2] - z) < 0.25].mean(0)[:2] if (np.abs(tp[:, 2] - z) < 0.25).any() else tp[:, :2].mean(0) for z in zs])
        self.zs = zs
        mains, subs = [], []
        for l, (t, p) in parts.items():
            if l == trunk or np.ptp(p, axis=0).max() < 0.12:
                continue
            d = np.linalg.norm(p[:, :2] - self.at(p[:, 2]), axis=1)
            (mains if d.min() < 0.22 and d.max() > 0.25 else subs).append((t, p, d))
        self.spines, self.wood = [], []
        kd_points = []
        for b, (t, p, d) in enumerate(mains):
            self.spines.append(spine(p, d))
            self.wood.append([t])
            kd_points += [(q, b) for q in p[:: max(1, len(p) // 60)]]
        # Side branches join the main branch they grow from.
        kd = tree_of(kd_points)
        for t, p, d in subs:
            near = p[np.argmin([kd.find(Vector(q))[2] for q in p[:: max(1, len(p) // 12)]]) * max(1, len(p) // 12)]
            _, i, dist = kd.find(Vector(near))
            if dist < 0.35:
                b = kd_points[i][1]
                self.wood[b].append(t)
                kd_points += [(q, b) for q in p[:: max(1, len(p) // 20)]]
        kd = tree_of(kd_points)
        idx, lab = islands(mat == twig)
        order = np.argsort(lab, kind="stable")
        idx, lab = idx[order], lab[order]
        starts = np.nonzero(np.r_[True, lab[1:] != lab[:-1]])[0]
        centre = np.add.reduceat(v[tri[idx]].mean(1), starts) / np.diff(np.r_[starts, len(idx)])[:, None]
        owner = np.empty(len(starts), "i4")
        for k, c in enumerate(centre):
            owner[k] = kd_points[kd.find(Vector(c))[1]][1]
        self.centre, self.owner = centre, owner
        self.needles = [None] * len(self.spines)
        ends = np.r_[starts[1:], len(idx)]
        per = np.repeat(owner, ends - starts)
        for b in range(len(self.spines)):
            self.needles[b] = idx[per == b]
        print(f"[fir] {obj.name}: {len(tri)} tris, {len(mains)} branches, {len(subs)} side branches, {self.height:.1f} m", flush=True)

    def at(self, z):
        return np.stack([np.interp(z, self.zs, self.axis[:, k]) for k in (0, 1)], -1)

    def bough(self, b):
        """Frame and extent of a branch with its needles: base, outward, sideways, up, length, half width."""
        s, c = self.spines[b], self.centre[self.owner == b]
        if len(c) < 12:
            return None
        base = s[0]
        out = s[-1] - base
        out /= np.linalg.norm(out)
        side = np.cross(out, (0, 0, 1.0)); side /= np.linalg.norm(side)
        up = np.cross(side, out)
        rel = c - base
        return base, out, side, up, max(np.percentile(rel @ out, 99), 0.2) + 0.05, np.percentile(np.abs(rel @ side), 98) + 0.06


def tree_of(points):
    kd = kdtree.KDTree(len(points))
    for i, (q, _) in enumerate(points):
        kd.insert(Vector(q), i)
    kd.balance()
    return kd


def spine(p, d):
    """Five points along a branch, by distance from the trunk."""
    edges = np.linspace(d.min(), d.max(), 6)
    pts = [p[(d >= a - 1e-6) & (d <= b + 1e-6)].mean(0) for a, b in zip(edges[:-1], edges[1:]) if ((d >= a - 1e-6) & (d <= b + 1e-6)).any()]
    return np.array([p[np.argmin(d)]] + pts + [p[np.argmax(d)]])


# ── Bough atlas ──────────────────────────────────────────────────────────────

def stage():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = CW, CH
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.clip_end = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    for m in bpy.data.materials:
        bsdf = m.node_tree and m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            nt, out = m.node_tree, next(x for x in m.node_tree.nodes if x.type == "OUTPUT_MATERIAL")
            em = nt.nodes.new("ShaderNodeEmission")  # the photographed colour itself, no light
            photo = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image and "_diff" in n.image.filepath), None)
            if photo:  # straight from the photograph: the glTF mixes in a vertex colour the cut parts do not have
                nt.links.new(photo.outputs[0], em.inputs[0])
            nt.links.new(em.outputs[0], out.inputs[0])
    return sc, cam


def view_normals(m):
    n = m.copy()
    nt = n.node_tree
    out = next(x for x in nt.nodes if x.type == "OUTPUT_MATERIAL")
    geo, vec = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeVectorTransform")
    vec.vector_type, vec.convert_from, vec.convert_to = "NORMAL", "WORLD", "CAMERA"
    mul = nt.nodes.new("ShaderNodeVectorMath")
    mul.operation = "MULTIPLY_ADD"
    mul.inputs[1].default_value = (0.5, 0.5, -0.5)
    mul.inputs[2].default_value = (0.5, 0.5, 0.5)
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(geo.outputs["Normal"], vec.inputs[0])
    nt.links.new(vec.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    return n


def part(tree, tris, name):
    """A mesh object of some triangles of a tree with its UVs and materials."""
    me, src = bpy.data.meshes.new(name), tree.obj.data
    t = tree.tri[tris]
    used, inv = np.unique(t, return_inverse=True)
    me.from_pydata(tree.v[used].tolist(), [], inv.reshape(-1, 3).tolist())
    for m in src.materials:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", tree.mat[tris])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", tree.uv[tris].ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def shoot(sc, cam, obj, others, frame):
    base, out, side, up, length, half = frame
    for o in others:
        o.hide_render = o is not obj
    size = max(length, 2 * half * CH / CW) * 1.02
    cam.data.ortho_scale = size
    centre = Vector(base + out * size * 0.5)
    right, top, back = Vector(side), Vector(out), Vector(up)
    cam.matrix_world = Matrix.Translation(centre + back * 8) @ Matrix((right, top, right.cross(top))).transposed().to_4x4()
    path = os.path.join(OUT, "tmp.png")
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(CH, CW, 4)
    bpy.data.images.remove(img)
    os.remove(path)
    return a, length / size, half * 2 / (size * CW / CH)


def bleed(a):
    col, w = a[..., :3] * a[..., 3:], a[..., 3:].copy()
    out, done = np.where(w > 0.5, a[..., :3], 0), w[..., 0] > 0.5
    for r in (1, 1, 2, 4, 8, 16, 32, 64, 128):
        for ax in (0, 1):
            col = col + np.roll(col, r, ax) + np.roll(col, -r, ax)
            w = w + np.roll(w, r, ax) + np.roll(w, -r, ax)
        new = ~done & (w[..., 0] > 1e-3)
        out[new] = col[new] / w[new]
        done |= new
    return np.concatenate([out, a[..., 3:]], -1)


def save(a, name, data):
    img = bpy.data.images.new(name, a.shape[1], a.shape[0], alpha=True, is_data=data)
    img.pixels = a.astype(np.float32).ravel()
    img.file_format = "PNG"
    img.filepath_raw = os.path.join(OUT, name)
    img.save()


def load(asset):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, asset, f"{asset}_1k.gltf"))
    return [Tree(o) for o in sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)]


# ── Trees ────────────────────────────────────────────────────────────────────

def build(tree, name, cells, far):
    """Trunk plus one bent card per branch, whorls of short cards for the tip."""
    rng = random.Random(name)
    trunk = part(tree, tree.trunk_tris, name)
    bpy.context.view_layer.objects.active = trunk
    trunk.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0005)
    bpy.ops.object.mode_set(mode="OBJECT")
    budget = 110 if far else 900
    for _ in range(5):
        n = len(trunk.data.polygons)
        if n <= budget * 1.15:
            break
        mod = trunk.modifiers.new("d", "DECIMATE")
        mod.ratio = max(0.04, budget / n)
        bpy.ops.object.modifier_apply(modifier="d")
    trunk.data.polygons.foreach_set("material_index", [0] * len(trunk.data.polygons))
    trunk.data.materials.clear()
    trunk.data.materials.append(bpy.data.materials.new("trunk"))
    trunk.data.materials.append(bpy.data.materials.new("boughs"))
    verts, faces, uvs = [], [], []

    def strip(points, sides, half, cell, sag, rows, taper=0.0):
        """A card along points: three columns (the middle one raised by sag) and a row per point."""
        c, r, used_v, used_u = cell
        first = len(verts)
        for i, (p, s) in enumerate(zip(points, sides)):
            t = i / (rows - 1)
            for k in (-1, 0, 1):
                verts.append(tuple(p + s * half * k * (1 - taper * t) - np.array((0, 0, sag * half * abs(k)))))
                uvs.append(((c + 0.5 + k * 0.5 * used_u) / COLS, (r + t * used_v) / ROWS))
        for i in range(rows - 1):
            for k in range(2):
                a = first + i * 3 + k
                faces.append((a, a + 1, a + 4, a + 3))

    order = sorted(range(len(tree.spines)), key=lambda b: -len(tree.needles[b]))
    count = 0
    for rank, b in enumerate(order):
        f = tree.bough(b)
        if f is None or (far and rank % 5 in (2, 4)):
            continue
        base, out, side, up, length, half = f
        s = tree.spines[b]
        along = (s - base) @ out
        rows = 2 if far else 4
        keep = np.maximum.accumulate(along)
        pts = []
        for t in np.linspace(0, 1, rows):
            q = np.array([np.interp(t * length, keep + np.arange(len(keep)) * 1e-5, s[:, k]) for k in range(3)])
            beyond = t * length - keep[-1]
            pts.append(q + out * max(0.0, beyond) - np.array((0, 0, 0.10 * length * t * t)))  # needles and snow weigh it down
        cell = cells[rng.randrange(len(cells))]
        half = max(half, length * 0.24) * (1.45 if far else 1.12)
        strip(pts, [side] * rows, half, cell, 0.28, rows)
        count += 1
        if not far and length > 0.8:  # the hanging twigs under a big bough, seen from below and from the side
            low = [p - np.array((0, 0, 0.1 + 0.16 * length * t)) for p, t in zip(pts, np.linspace(0, 1, rows))]
            strip(low, [side] * rows, half * 0.8, cells[rng.randrange(len(cells))], 0.75, rows)
    # The tip: whorls of short young boughs round the leader, shorter and steeper towards the top.
    tall = min(3.6, tree.height * 0.3)
    whorls, around = (4, 4) if far else (9, 6)
    axis = np.append(tree.at(np.array([tree.height - 0.7]))[0], 0)
    for w in range(whorls):
        t = w / (whorls - 1)
        length = tall * (0.34 * (1 - t) + 0.07) * (1.25 if far else 1.0)
        rise = math.radians(8 + 62 * t ** 1.6)
        for k in range(around - (1 if t > 0.8 else 0)):
            a = 2 * math.pi * (k / around + 0.382 * w) + rng.uniform(-0.2, 0.2)
            out = np.array((math.cos(a), math.sin(a), 0))
            s = np.array((-math.sin(a), math.cos(a), 0))
            foot = axis + (0, 0, tree.height - tall + tall * 0.95 * t)
            reach = length * rng.uniform(0.85, 1.15)
            pts = [foot + (out * math.cos(rise) + np.array((0, 0, math.sin(rise)))) * reach * u for u in (0.0, 0.5, 1.0)]
            strip(pts, [s] * 3, reach * 0.33, cells[rng.randrange(len(cells))], 0.3, 3, 0.35)
    me = bpy.data.meshes.new(name + "_b")
    me.from_pydata(verts, [], faces)
    layer = me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        layer.data[loop.index].uv = uvs[loop.vertex_index]
    me.materials.append(trunk.data.materials[0])
    me.materials.append(trunk.data.materials[1])
    me.polygons.foreach_set("material_index", [1] * len(me.polygons))
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    up_side = sum(1 for p in me.polygons if p.normal.z > 0) / max(1, len(me.polygons))
    if up_side < 0.5:
        me.flip_normals()
    leaves = bpy.data.objects.new(name + "_b", me)
    bpy.context.scene.collection.objects.link(leaves)
    bpy.ops.object.select_all(action="DESELECT")
    leaves.select_set(True)
    trunk.select_set(True)
    bpy.context.view_layer.objects.active = trunk
    bpy.ops.object.join()
    x, y = tree.at(np.array([0.2]))[0]
    trunk.location = (-x, -y, 0)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP")
    trunk.data.calc_loop_triangles()
    print(f"[fir] {name}: {count} boughs, {len(trunk.data.loop_triangles)} tris, {tree.height:.1f} m", flush=True)
    bpy.data.objects.remove(trunk)


trees = load("fir_tree_01")
sc, cam = stage()
shots = []
wanted = [(t, b) for t in trees for b in range(len(t.spines)) if (f := t.bough(b)) is not None and f[4] > 1.1 and 0.5 < 2 * f[5] / f[4] < 1.0]


def fullness(tb):
    """Needles per area, less for boughs that lean to one side or have a long bare foot."""
    t, b = tb
    base, out, side, up, length, half = t.bough(b)
    rel = t.centre[t.owner == b] - base
    return -len(t.needles[b]) / (length * half) * (1 - min(0.9, abs((rel @ side).mean()) / half * 2)) * (1 - min(0.9, np.percentile(rel @ out, 8) / length * 1.5))


wanted.sort(key=fullness)
picked, seen = [], set()
for t, b in wanted:
    if len(picked) < 8:
        picked.append((t, b))
for t, b in picked:
    shots.append((part(t, np.concatenate([t.needles[b]] + t.wood[b]), "bough"), t.bough(b)))
objs = [o for o, _ in shots] + [t.obj for t in trees]
atlas, info = np.zeros((CH * ROWS, CW * COLS, 4), np.float32), []
for k, (o, f) in enumerate(shots):
    a, used_v, used_u = shoot(sc, cam, o, objs, f)
    c, r = k % COLS, k // COLS
    atlas[r * CH:(r + 1) * CH, c * CW:(c + 1) * CW] = a
    info.append((c, r, used_v, min(1.0, used_u)))
save(bleed(atlas), "T_FirBoughs_diff.png", False)
print("[fir] atlas cover", float((atlas[..., 3] > 0.5).mean()), info, flush=True)
sc.view_settings.view_transform = "Raw"
table = {m.name: view_normals(m) for m in list(bpy.data.materials) if m.node_tree}
nor = np.zeros_like(atlas)
for k, (o, f) in enumerate(shots):
    for s in o.material_slots:
        s.material = table.get(s.material.name, s.material)
    a, _, _ = shoot(sc, cam, o, objs, f)
    c, r = k % COLS, k // COLS
    nor[r * CH:(r + 1) * CH, c * CW:(c + 1) * CW] = a
nor = bleed(nor)
nor[..., 3] = 1
save(nor, "T_FirBoughs_nor.png", True)

for n, t in enumerate(trees):
    build(t, f"fir_{n}", info, False)
    build(t, f"fir_{n}_far", info, True)
for n, t in enumerate(load("fir_sapling_medium"), 3):
    build(t, f"fir_{n}", info, False)
    build(t, f"fir_{n}_far", info, True)
for k in ("diff", "nor_gl"):
    shutil.copyfile(os.path.join(SRC, "fir_tree_01", "textures", f"fir_tree_01_bark_{k}_1k.jpg"), os.path.join(OUT, f"fir_bark_{k}_1k.jpg"))
