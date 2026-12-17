"""
Props of the main-menu workbench (Scenes/MainMenu.unity, built by Editor/MainMenuSceneBuilder.cs).

Everything is modelled at real size in metres, resting on z = 0, front (the side that faces the pilot) towards -Y.
The scene builder scales the whole bench by one factor, so relative sizes stay true. Textures (bench planks, the
topographic map, the cutting mat, the radio screen) are painted here with numpy, embedded in the .glb and then moved
out by Tools/glb_extract_textures.py so Unity compresses them.

  Blender (UI, MCP or background):  exec(open("Tools/Blender/menu_props.py").read(), {"OUT": "<folder>"})
  blender -b --factory-startup --python Tools/Blender/menu_props.py -- <out folder>

Out: bench.glb, map.glb, mat.glb, goggles.glb, radio.glb, wrench.glb, logbook.glb, estop.glb, screwdriver.glb,
receiver.glb

Reference sizes (catalogue figures): 2300 x 1400 mm (planks 140 mm); map sheet 520 x 368 mm (B3-ish); A2 cutting mat 600 x 450 mm; A4 book 210 x 297 mm;
combination wrench 19 mm ~ 260 mm long; analog FPV box goggles ~185 x 85 x 70 mm; 16-channel gimbal radio
(TX16S class) ~190 x 150 mm without antenna; emergency-stop enclosure 100 x 100 mm with a 40 mm mushroom head; portable transistor radio ~220 x 130 x 55 mm
(FM 88-108 MHz, AM 530-1610 kHz dial).
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

OUT = globals().get("OUT")
if OUT is None:
    OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "menu_props_out")
os.makedirs(OUT, exist_ok=True)

TAU = math.tau


# ------------------------------------------------------------------ scene / materials

def reset():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.curves):
        for block in list(coll):
            coll.remove(block)
    for img in list(bpy.data.images):
        if img.name.startswith("MP_"):
            bpy.data.images.remove(img)
    for c in list(bpy.data.collections):
        if c.name.startswith("MP_"):
            bpy.data.collections.remove(c)


def lin(c):
    """sRGB 0..1 -> linear (Principled BSDF and glTF factors are linear)."""
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)


_mats = {}


def mat(name, color=(0.5, 0.5, 0.5), metal=0.0, rough=0.5, image=None, emit=None, emit_strength=1.0):
    key = name
    if key in _mats:
        return _mats[key]
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*lin(color), 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*lin(color), 1.0)
    if image is not None:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = image
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if emit is not None:
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = emit_strength
    elif emit is not None:
        bsdf.inputs["Emission Color"].default_value = (*lin(emit), 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit_strength
    _mats[key] = m
    return m


def image_from(name, rgb):
    """rgb: (h, w, 3) float array, row 0 = top of the picture."""
    h, w, _ = rgb.shape
    img = bpy.data.images.new("MP_" + name, w, h, alpha=False)
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = np.clip(rgb[::-1], 0.0, 1.0)
    img.pixels.foreach_set(px.ravel())
    img.file_format = "PNG"
    img.pack()
    return img


# ------------------------------------------------------------------ geometry helpers

class Prop:
    def __init__(self, name):
        self.name = name
        self.coll = bpy.data.collections.new("MP_" + name)
        bpy.context.scene.collection.children.link(self.coll)
        self.root = bpy.data.objects.new(name, None)
        self.coll.objects.link(self.root)

    def add(self, name, bm, material, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.0, segs=2, smooth="auto", parent=None):
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(material)
        o = bpy.data.objects.new(name, me)
        self.coll.objects.link(o)
        o.parent = parent or self.root
        o.location = loc
        o.rotation_euler = rot
        if smooth == "all" or (smooth == "auto" and bevel > 0):
            for p in me.polygons:
                p.use_smooth = True
        elif smooth == "auto":
            # cylinders: smooth sides, flat caps
            for p in me.polygons:
                p.use_smooth = abs(p.normal.z) < 0.5 and len(p.vertices) == 4 and not _axis_aligned_xy(p.normal)
        if bevel > 0:
            b = o.modifiers.new("Bevel", "BEVEL")
            b.width = bevel
            b.segments = segs
            b.limit_method = "ANGLE"
            b.angle_limit = math.radians(35)
            b.harden_normals = True
        return o


def _axis_aligned_xy(n):
    return abs(abs(n.x) - 1) < 1e-3 or abs(abs(n.y) - 1) < 1e-3


def bm_box(sx, sy, sz, taper_x=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
        if taper_x:  # taper_x(x) -> width factor along y
            v.co.y *= taper_x(v.co.x / sx + 0.5)
    return bm


def bm_cyl(r, depth, segs=24, r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r,
                          radius2=r if r2 is None else r2, depth=depth)
    return bm


def bm_sphere(r, sx=1.0, sy=1.0, sz=1.0, u=24, v=12):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r)
    for vert in bm.verts:
        vert.co = Vector((vert.co.x * sx, vert.co.y * sy, vert.co.z * sz))
    return bm


def bm_plane(sx, sy, nx=1, ny=1, height=None):
    """Grid in XY with UVs 0..1 (v = 1 at +Y). height(x, y) -> z."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    verts = [[bm.verts.new(((i / nx - 0.5) * sx, (j / ny - 0.5) * sy, 0.0)) for i in range(nx + 1)] for j in range(ny + 1)]
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i]))
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv].uv = (co.x / sx + 0.5, co.y / sy + 0.5)
    if height:
        for v in bm.verts:
            v.co.z = height(v.co.x, v.co.y)
    return bm


def bm_ribbon(points, width, thick):
    """Flat strap lying on the table along a polyline of (x, y)."""
    bm = bmesh.new()
    rows = []
    n = len(points)
    for k, (x, y) in enumerate(points):
        x0, y0 = points[max(0, k - 1)]
        x1, y1 = points[min(n - 1, k + 1)]
        tx, ty = x1 - x0, y1 - y0
        ln = math.hypot(tx, ty) or 1.0
        nx_, ny_ = -ty / ln * width / 2, tx / ln * width / 2
        rows.append([bm.verts.new((x + nx_, y + ny_, 0)), bm.verts.new((x - nx_, y - ny_, 0)),
                     bm.verts.new((x - nx_, y - ny_, thick)), bm.verts.new((x + nx_, y + ny_, thick))])
    for k in range(n - 1):
        a, b = rows[k], rows[k + 1]
        for i in range(4):
            bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    bm.faces.new(rows[0][::-1])
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bm_tube(points, r, segs=10):
    """Round cable along a 3D polyline."""
    bm = bmesh.new()
    rings = []
    n = len(points)
    for k, p in enumerate(points):
        p = Vector(p)
        a = Vector(points[max(0, k - 1)])
        b = Vector(points[min(n - 1, k + 1)])
        t = (b - a).normalized()
        up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        u = t.cross(up).normalized()
        w = t.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(TAU * i / segs) + w * math.sin(TAU * i / segs)) * r) for i in range(segs)])
    for k in range(n - 1):
        for i in range(segs):
            bm.faces.new((rings[k][i], rings[k][(i + 1) % segs], rings[k + 1][(i + 1) % segs], rings[k + 1][i]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def boolean(obj, operand, op):
    m = obj.modifiers.new("Bool_" + operand.name, "BOOLEAN")
    m.operation = op
    m.object = operand
    try:
        m.solver = "EXACT"
    except Exception:
        pass
    operand.display_type = "WIRE"
    operand.hide_render = True
    # bevel must come after the booleans
    for mod in list(obj.modifiers):
        if mod.type == "BEVEL":
            obj.modifiers.move(obj.modifiers.find(mod.name), len(obj.modifiers) - 1)
    return m


def export(prop):
    bpy.ops.object.select_all(action="DESELECT")
    prop.root.select_set(True)
    for o in prop.root.children_recursive:
        if not o.name.startswith("OP_"):
            o.select_set(True)
    bpy.context.view_layer.objects.active = prop.root
    path = os.path.join(OUT, prop.name.lower() + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True,
                              export_yup=True, export_materials="EXPORT", export_image_format="AUTO",
                              export_cameras=False, export_lights=False)
    return path


# ------------------------------------------------------------------ painting helpers (numpy, row 0 = top)

def vnoise(h, w, cy, cx, rng):
    g = rng.random((cy + 2, cx + 2)).astype(np.float32)
    ys = np.linspace(0, cy, h, dtype=np.float32)
    xs = np.linspace(0, cx, w, dtype=np.float32)
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy = ys - y0
    fx = xs - x0
    fy = fy * fy * (3 - 2 * fy)
    fx = fx * fx * (3 - 2 * fx)
    a = g[y0][:, x0]
    b = g[y0][:, x0 + 1]
    c = g[y0 + 1][:, x0]
    d = g[y0 + 1][:, x0 + 1]
    top = a + (b - a) * fx[None, :]
    bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]


def fbm(h, w, cy, cx, rng, octaves=4):
    total = np.zeros((h, w), np.float32)
    amp, norm = 1.0, 0.0
    for i in range(octaves):
        total += vnoise(h, w, cy * 2 ** i, cx * 2 ** i, rng) * amp
        norm += amp
        amp *= 0.5
    return total / norm


def blend(img, mask, col):
    m = np.clip(mask, 0, 1)[..., None]
    img[:] = img * (1 - m) + np.asarray(col, np.float32) * m


def seg(img, p0, p1, w, col, a=1.0):
    h, wd, _ = img.shape
    pad = w / 2 + 2
    x0 = int(max(0, min(p0[0], p1[0]) - pad))
    x1 = int(min(wd, max(p0[0], p1[0]) + pad + 1))
    y0 = int(max(0, min(p0[1], p1[1]) - pad))
    y1 = int(min(h, max(p0[1], p1[1]) + pad + 1))
    if x1 <= x0 or y1 <= y0:
        return
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32) + 0.5
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    ll = dx * dx + dy * dy
    t = np.clip(((xx - p0[0]) * dx + (yy - p0[1]) * dy) / ll, 0, 1) if ll > 0 else 0
    d = np.hypot(xx - (p0[0] + t * dx), yy - (p0[1] + t * dy))
    m = np.clip(w / 2 - d + 0.5, 0, 1) * a
    sub = img[y0:y1, x0:x1]
    sub[:] = sub * (1 - m[..., None]) + np.asarray(col, np.float32) * m[..., None]


def polyline(img, pts, w, col, a=1.0, dash=None):
    if dash is None:
        for p, q in zip(pts, pts[1:]):
            seg(img, p, q, w, col, a)
        return
    on, off = dash
    acc, drawing = 0.0, True
    for p, q in zip(pts, pts[1:]):
        p, q = np.array(p, float), np.array(q, float)
        ln = np.linalg.norm(q - p)
        s = 0.0
        while s < ln:
            step = min((on if drawing else off) - acc, ln - s)
            if drawing:
                seg(img, p + (q - p) * (s / ln), p + (q - p) * ((s + step) / ln), w, col, a)
            s += step
            acc += step
            if acc >= (on if drawing else off) - 1e-6:
                acc, drawing = 0.0, not drawing


def disc(img, c, r, col, a=1.0):
    seg(img, c, c, 2 * r, col, a)


def ring(img, c, r, w, col, a=1.0, n=64, wobble=0.0, rng=None):
    pts = []
    for i in range(n + 1):
        ang = TAU * i / n
        rr = r * (1 + (wobble * math.sin(3 * ang + 1.3) if wobble else 0))
        pts.append((c[0] + math.cos(ang) * rr, c[1] + math.sin(ang) * rr))
    polyline(img, pts, w, col, a)


def rect(img, x0, y0, x1, y1, col, a=1.0):
    h, w, _ = img.shape
    x0, x1 = int(max(0, x0)), int(min(w, x1))
    y0, y1 = int(max(0, y0)), int(min(h, y1))
    if x1 > x0 and y1 > y0:
        sub = img[y0:y1, x0:x1]
        sub[:] = sub * (1 - a) + np.asarray(col, np.float32) * a


def meander(p0, p1, n, amp, rng, freq=2.5):
    pts = []
    for i in range(n + 1):
        t = i / n
        x = p0[0] + (p1[0] - p0[0]) * t
        y = p0[1] + (p1[1] - p0[1]) * t
        nx_, ny_ = -(p1[1] - p0[1]), p1[0] - p0[0]
        ln = math.hypot(nx_, ny_)
        off = amp * (math.sin(t * TAU * freq) * 0.6 + math.sin(t * TAU * freq * 2.3 + 1.0) * 0.3) + rng.normal() * amp * 0.04
        pts.append((x + nx_ / ln * off, y + ny_ / ln * off))
    return pts


# ------------------------------------------------------------------ textures

def paint_bench(w=3072, h=1870, plank_m=0.14, size_m=(2.3, 1.4)):
    rng = np.random.default_rng(7)
    img = np.zeros((h, w, 3), np.float32)
    px_per_m = h / size_m[1]
    ph = plank_m * px_per_m
    rows = int(math.ceil(h / ph))
    grain = fbm(h, w, 220, 7, rng, 4)
    fine = vnoise(h, w, 900, 30, rng)
    tone = fbm(h, w, 5, 9, rng, 3)
    yy = np.arange(h)[:, None]
    for r in range(rows):
        y0, y1 = int(r * ph), int(min(h, (r + 1) * ph))
        base = np.array([0.26, 0.20, 0.135]) * (0.82 + 0.3 * rng.random())
        base = base * np.array([1.0, 1.0 + 0.05 * rng.normal(), 1.0])
        sl = slice(y0, y1)
        g = grain[sl] * 0.55 + fine[sl] * 0.25 + tone[sl] * 0.2
        bands = 0.5 + 0.5 * np.sin((yy[sl] - y0) * 0.11 + g * 20.0)
        shade = 0.78 + 0.34 * g + 0.08 * bands
        img[sl] = base[None, None, :] * shade[..., None]
        # end joints
        x = rng.integers(200, 1400)
        while x < w:
            seg(img, (x, y0), (x, y1), 3, (0.06, 0.045, 0.03), 0.9)
            for dy in (0.25, 0.75):  # screw holes
                disc(img, (x + 18, y0 + (y1 - y0) * dy), 4, (0.05, 0.04, 0.03))
                disc(img, (x - 18, y0 + (y1 - y0) * dy), 4, (0.05, 0.04, 0.03))
            x += rng.integers(900, 2100)
        seg(img, (0, y0), (w, y0), 4, (0.05, 0.04, 0.028), 0.95)
        # knots
        for _ in range(rng.integers(0, 3)):
            c = (rng.uniform(0, w), rng.uniform(y0 + 25, y1 - 25))
            for k in range(5):  # knots are stretched along the grain
                rx, ry = 10 + k * 9, 5 + k * 3.2
                pts = [(c[0] + math.cos(TAU * i / 48) * rx, c[1] + math.sin(TAU * i / 48) * ry) for i in range(49)]
                polyline(img, pts, 2.0, (0.11, 0.075, 0.045), 0.28)
            disc(img, c, 5, (0.08, 0.05, 0.03), 0.7)
    # wear: lighter along the front edge (bottom), darker grime at the back
    wear = np.clip((yy / h - 0.72) / 0.28, 0, 1) * fbm(h, w, 12, 40, rng, 3)
    img *= (1 + 0.35 * wear[..., None])
    img *= (0.88 + 0.12 * fbm(h, w, 8, 14, rng, 3))[..., None]
    # scratches
    for _ in range(420):
        x, y = rng.uniform(0, w), rng.uniform(0, h)
        ang = rng.normal(0, 0.35) + (math.pi if rng.random() < 0.5 else 0)
        ln = rng.uniform(15, 160)
        seg(img, (x, y), (x + math.cos(ang) * ln, y + math.sin(ang) * ln), rng.uniform(0.8, 1.8), (0.48, 0.40, 0.30), rng.uniform(0.15, 0.4))
    # coffee rings, paint drops, solder burns
    for c in ((w * 0.82, h * 0.30), (w * 0.86, h * 0.36), (w * 0.18, h * 0.72)):
        r = rng.uniform(38, 48)
        ring(img, c, r, 5, (0.11, 0.07, 0.04), 0.45, wobble=0.03)
        disc(img, c, r, (0.13, 0.09, 0.05), 0.12)
    for _ in range(36):
        c = (rng.uniform(0, w), rng.uniform(0, h))
        col = [(0.62, 0.43, 0.13), (0.30, 0.33, 0.20), (0.5, 0.12, 0.09), (0.7, 0.7, 0.66)][rng.integers(0, 4)]
        disc(img, c, rng.uniform(2, 7), col, 0.85)
    for _ in range(60):
        c = (w * 0.25 + rng.normal(0, 120), h * 0.4 + rng.normal(0, 90))
        disc(img, c, rng.uniform(1.5, 4.5), (0.03, 0.025, 0.02), 0.8)
    return img


MAP_PINS = [(0.30, 0.62), (0.44, 0.36), (0.57, 0.55), (0.70, 0.30), (0.80, 0.66)]  # (u, v from top)


def paint_map(w=2048, h=1448):
    rng = np.random.default_rng(11)
    paper = np.array([0.90, 0.87, 0.77], np.float32)
    img = np.ones((h, w, 3), np.float32) * paper
    m = 64  # white margin
    inner = (slice(m, h - m), slice(m, w - m))
    ih, iw = h - 2 * m, w - 2 * m
    # field patchwork on a grid rotated by 12 degrees, split by windbreak tree lines
    yy, xx = np.mgrid[0:ih, 0:iw].astype(np.float32)
    a = math.radians(12)
    ru = xx * math.cos(a) + yy * math.sin(a)
    rv = -xx * math.sin(a) + yy * math.cos(a)
    cw, ch = 230.0, 150.0
    ci, cj = np.floor(ru / cw), np.floor(rv / ch)
    hsh = (np.sin(ci * 12.9898 + cj * 78.233) * 43758.5453) % 1.0
    palette = np.array([[0.93, 0.91, 0.76], [0.88, 0.91, 0.76], [0.92, 0.88, 0.78], [0.86, 0.89, 0.80]], np.float32)
    field = palette[(hsh * 4).astype(int).clip(0, 3)]
    sub = img[inner]
    sub[:] = field
    # forests
    forest = fbm(ih, iw, 6, 8, rng, 4)
    blend(sub, np.clip((forest - 0.62) * 30, 0, 1), (0.66, 0.79, 0.58))
    # windbreak belts on field edges (some edges only)
    fu, fv = (ru / cw) % 1.0, (rv / ch) % 1.0
    keep_u = ((np.sin(ci * 3.7 + 1.1) * 999.0) % 1.0) > 0.25
    keep_v = ((np.sin(cj * 5.3 + 2.7) * 999.0) % 1.0) > 0.2
    belt = ((fu < 0.035) & keep_u) | ((fv < 0.05) & keep_v)
    blend(sub, belt * 0.9, (0.42, 0.62, 0.38))
    # contour lines from a height field
    hgt = fbm(ih, iw, 3, 4, rng, 4)
    gy, gx = np.gradient(hgt)
    grad = np.hypot(gx, gy) + 1e-6
    k = 22.0
    f = (hgt * k) % 1.0
    dist = np.minimum(f, 1 - f) / (k * grad)
    index = (np.floor(hgt * k).astype(int) % 5 == 0)
    blend(sub, np.clip(1.2 - dist, 0, 1) * 0.55, (0.66, 0.45, 0.26))
    blend(sub, np.clip(2.0 - dist, 0, 1) * index * 0.45, (0.60, 0.38, 0.20))
    img[inner] = sub

    def P(u, v):
        return (u * w, v * h)

    # river with a lighter fill
    river = meander(P(0.03, 0.80), P(0.97, 0.42), 120, 70, rng, 1.6)
    polyline(img, river, 20, (0.28, 0.50, 0.72))
    polyline(img, river, 13, (0.62, 0.80, 0.93))
    # main road + secondary roads
    road = meander(P(0.05, 0.18), P(0.95, 0.90), 80, 40, rng, 1.0)
    polyline(img, road, 13, (0.12, 0.10, 0.08))
    polyline(img, road, 8, (0.96, 0.66, 0.24))
    for p0, p1 in ((P(0.20, 0.05), P(0.36, 0.95)), (P(0.62, 0.06), P(0.50, 0.95)), (P(0.05, 0.50), P(0.70, 0.22))):
        polyline(img, meander(p0, p1, 50, 18, rng, 1.3), 3.2, (0.35, 0.22, 0.12), 0.9, dash=(16, 8))
    # villages along the main road
    for t0 in (0.25, 0.68):
        c = road[int(t0 * (len(road) - 1))]
        for _ in range(34):
            x, y = c[0] + rng.normal(0, 55), c[1] + rng.normal(0, 38)
            bw, bh = rng.uniform(9, 16), rng.uniform(7, 11)
            rect(img, x, y, x + bw, y + bh, (0.12, 0.11, 0.10))
    # power line
    pl = [P(0.08, 0.30), P(0.92, 0.62)]
    polyline(img, pl, 1.6, (0.15, 0.13, 0.12))
    for i in range(1, 30):
        t = i / 30
        x, y = pl[0][0] + (pl[1][0] - pl[0][0]) * t, pl[0][1] + (pl[1][1] - pl[0][1]) * t
        disc(img, (x, y), 3, (0.15, 0.13, 0.12))
    # kilometre grid
    step = (w - 2 * m) / 9
    for i in range(10):
        x = m + i * step
        seg(img, (x, m), (x, h - m), 1.6, (0.20, 0.20, 0.22), 0.55)
    for j in range(int((h - 2 * m) / step) + 1):
        y = m + j * step
        seg(img, (m, y), (w - m, y), 1.6, (0.20, 0.20, 0.22), 0.55)
    # frame with scale ticks
    for d, wd in ((m, 3.0), (m - 14, 1.5)):
        polyline(img, [(d, d), (w - d, d), (w - d, h - d), (d, h - d), (d, d)], wd, (0.08, 0.08, 0.08))
    for i in range(0, int((w - 2 * m) / (step / 10)) + 1):
        x = m + i * step / 10
        seg(img, (x, m - 14), (x, m - (6 if i % 10 else 0)), 1.2, (0.08, 0.08, 0.08))
        seg(img, (x, h - m + 14), (x, h - m + (6 if i % 10 else 0)), 1.2, (0.08, 0.08, 0.08))
    # tactical overlay: enemy front line (red with ticks), own route (blue dashed), targets
    front = meander(P(0.10, 0.08), P(0.88, 0.16), 60, 26, rng, 1.8)
    polyline(img, front, 6, (0.78, 0.12, 0.10))
    for i in range(2, len(front) - 2, 3):
        x, y = front[i]
        ring(img, (x, y + 9), 8, 3, (0.78, 0.12, 0.10), n=20)
    launch = P(0.16, 0.88)
    for p in MAP_PINS:
        polyline(img, [launch, P(*p)], 3.5, (0.15, 0.32, 0.72), 0.85, dash=(22, 14))
    tri = [(launch[0], launch[1] - 22), (launch[0] + 20, launch[1] + 14), (launch[0] - 20, launch[1] + 14), (launch[0], launch[1] - 22)]
    polyline(img, tri, 5, (0.15, 0.32, 0.72))
    for i, p in enumerate(MAP_PINS):
        c = P(*p)
        ring(img, c, 46, 4.5, (0.78, 0.12, 0.10), 0.9, wobble=0.05)
        # NATO-style armour symbol beside each target
        x, y = c[0] + 52, c[1] - 52
        polyline(img, [(x, y), (x + 40, y), (x + 40, y + 26), (x, y + 26), (x, y)], 3, (0.78, 0.12, 0.10))
        ring(img, (x + 20, y + 13), 9, 2.5, (0.78, 0.12, 0.10), n=24)
    # pencil notes: wobbly circle and an arrow
    ring(img, P(0.57, 0.55), 80, 2.2, (0.30, 0.30, 0.32), 0.7, wobble=0.08)
    a0, a1 = P(0.40, 0.75), P(0.53, 0.62)
    seg(img, a0, a1, 2.2, (0.30, 0.30, 0.32), 0.7)
    seg(img, a1, (a1[0] - 22, a1[1] + 4), 2.2, (0.30, 0.30, 0.32), 0.7)
    seg(img, a1, (a1[0] - 4, a1[1] + 22), 2.2, (0.30, 0.30, 0.32), 0.7)
    # folds and ageing
    for x in (w * 0.25, w * 0.5, w * 0.75):
        seg(img, (x, 0), (x, h), 5, (0.35, 0.32, 0.26), 0.16)
        seg(img, (x + 4, 0), (x + 4, h), 3, (1, 1, 1), 0.18)
    seg(img, (0, h * 0.5), (w, h * 0.5), 5, (0.35, 0.32, 0.26), 0.16)
    age = fbm(h, w, 6, 9, rng, 4)
    img *= (0.90 + 0.12 * age)[..., None]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy))
    img *= (0.80 + 0.20 * np.clip(edge / 40.0, 0, 1))[..., None]
    return img


def paint_mat(w=1600, h=1200, size_m=(0.6, 0.45)):
    rng = np.random.default_rng(5)
    img = np.ones((h, w, 3), np.float32) * np.array([0.13, 0.30, 0.22], np.float32)
    img *= (0.92 + 0.1 * fbm(h, w, 10, 12, rng, 3))[..., None]
    ppm = w / size_m[0]
    border = int(0.02 * ppm)
    line = (0.60, 0.76, 0.66)
    x, i = border, 0
    while x <= w - border:
        seg(img, (x, border), (x, h - border), 2.4 if i % 5 == 0 else 1.1, line, 0.75 if i % 5 == 0 else 0.4)
        x += 0.01 * ppm
        i += 1
    y, j = border, 0
    while y <= h - border:
        seg(img, (border, y), (w - border, y), 2.4 if j % 5 == 0 else 1.1, line, 0.75 if j % 5 == 0 else 0.4)
        y += 0.01 * ppm
        j += 1
    # angle lines from the lower-left corner
    for deg in (30, 45, 60):
        a = math.radians(deg)
        seg(img, (border, h - border), (border + math.cos(a) * 2000, h - border - math.sin(a) * 2000), 1.6, (0.85, 0.85, 0.7), 0.5)
    # millimetre ruler ticks along the edges
    for k in range(int((w - 2 * border) / (0.001 * ppm)) + 1):
        x = border + k * 0.001 * ppm
        ln = 10 if k % 10 == 0 else 6 if k % 5 == 0 else 3
        seg(img, (x, 4), (x, 4 + ln), 1.0, (0.85, 0.9, 0.85), 0.8)
        seg(img, (x, h - 4), (x, h - 4 - ln), 1.0, (0.85, 0.9, 0.85), 0.8)
    # knife cuts and wear in the middle
    for _ in range(260):
        cx, cy = rng.normal(w / 2, w / 6), rng.normal(h / 2, h / 6)
        ang = rng.uniform(0, math.pi)
        ln = rng.uniform(20, 140)
        seg(img, (cx, cy), (cx + math.cos(ang) * ln, cy + math.sin(ang) * ln), 1.0, (0.36, 0.52, 0.44), rng.uniform(0.2, 0.55))
    return img


def paint_screen(w=320, h=200):
    img = np.ones((h, w, 3), np.float32) * np.array([0.02, 0.025, 0.02], np.float32)
    amber = (0.95, 0.62, 0.20)
    dim = (0.45, 0.30, 0.10)
    rect(img, 0, 0, w, 26, dim, 0.8)                      # title bar
    for i in range(4):                                     # telemetry bars
        y = 44 + i * 30
        rect(img, 16, y, 16 + 180, y + 14, dim, 0.6)
        rect(img, 16, y, 16 + [150, 110, 170, 60][i], y + 14, amber)
    rect(img, 220, 44, 300, 156, dim, 0.5)                 # model picture box
    polyline(img, [(230, 140), (260, 70), (290, 140)], 4, amber)
    rect(img, 16, 172, 304, 186, dim, 0.7)                 # timer strip
    rect(img, 16, 172, 120, 186, amber)
    return img



GLYPHS = {
    "0": ("111", "101", "101", "101", "111"), "1": ("010", "110", "010", "010", "111"),
    "2": ("111", "001", "111", "100", "111"), "3": ("111", "001", "111", "001", "111"),
    "4": ("101", "101", "111", "001", "001"), "5": ("111", "100", "111", "001", "111"),
    "6": ("111", "100", "111", "101", "111"), "7": ("111", "001", "001", "001", "001"),
    "8": ("111", "101", "111", "101", "111"), "9": ("111", "101", "111", "001", "111"),
    "F": ("111", "100", "110", "100", "100"), "M": ("101", "111", "111", "101", "101"),
    "A": ("010", "101", "111", "101", "101"), "S": ("111", "100", "111", "001", "111"),
    "W": ("101", "101", "111", "111", "101"), " ": ("000", "000", "000", "000", "000"),
    "H": ("101", "101", "111", "101", "101"), "z": ("111", "001", "010", "100", "111"),
    "k": ("101", "110", "100", "110", "101"), "-": ("000", "000", "111", "000", "000"),
    "Э": ("111", "001", "011", "001", "111"), "Ф": ("010", "111", "101", "111", "010"),
    "И": ("101", "101", "011", "101", "101"), "Р": ("111", "101", "111", "100", "100"),
}


def text(img, s, x, y, px, col, center=True):
    """Tiny 3x5 pixel font (dial figures): x, y = centre (or left) of the string, px = pixel size."""
    w = len(s) * 4 * px - px
    x0 = x - w / 2 if center else x
    for k, ch in enumerate(s):
        g = GLYPHS.get(ch, GLYPHS[" "])
        for r, row in enumerate(g):
            for c, bit in enumerate(row):
                if bit == "1":
                    gx, gy = x0 + (k * 4 + c) * px, y - 2.5 * px + r * px
                    rect(img, gx, gy, gx + px, gy + px, col)


def paint_receiver(w=1600, h=940):
    """Face of a portable receiver: perforated grille on the left, the glazed dial on the right, worn with use."""
    rng = np.random.default_rng(3)
    ivory = np.array([0.82, 0.79, 0.68], np.float32)
    img = np.ones((h, w, 3), np.float32) * ivory
    img *= (0.92 + 0.10 * fbm(h, w, 10, 16, rng, 4))[..., None]          # moulded plastic, unevenly aged
    grime = fbm(h, w, 5, 7, rng, 3)
    blend(img, np.clip((grime - 0.55) * 1.6, 0, 1) * 0.35, (0.45, 0.42, 0.33))

    ink, red, steel = (0.11, 0.10, 0.09), (0.74, 0.15, 0.10), (0.55, 0.55, 0.53)

    # ---- speaker grille: a sunk panel of holes, each with a lit rim and a dark throat
    gx0, gy0, gx1, gy1 = 70, 96, 735, 872
    rect(img, gx0, gy0, gx1, gy1, (0.58, 0.56, 0.49))
    rect(img, gx0 + 8, gy0 + 8, gx1 - 8, gy1 - 8, (0.52, 0.50, 0.44))
    polyline(img, [(gx0, gy0), (gx1, gy0), (gx1, gy1), (gx0, gy1), (gx0, gy0)], 6, (0.30, 0.29, 0.25))
    step = 26
    for j, y in enumerate(range(gy0 + 30, gy1 - 18, step)):
        for x in range(gx0 + 30 + (13 if j % 2 else 0), gx1 - 18, step):
            disc(img, (x + 1.2, y + 1.4), 7.4, (0.72, 0.70, 0.62), 0.85)  # rim catching the bench light
            disc(img, (x, y), 6.6, (0.05, 0.05, 0.05))
            disc(img, (x - 1.4, y - 1.6), 3.4, (0.12, 0.12, 0.12), 0.7)
    # a dent in the grille: the thing has been dropped
    blend(img, np.clip(1 - ((np.arange(h)[:, None] - 300) ** 2 + (np.arange(w)[None] - 250) ** 2) / 5200, 0, 1) * 0.5,
          (0.20, 0.20, 0.18))

    # ---- dial window: the scales the needle rides over
    dx0, dy0, dx1, dy1 = 800, 108, 1530, 520
    rect(img, dx0, dy0, dx1, dy1, (0.94, 0.90, 0.74))
    rect(img, dx0, dy0, dx1, dy0 + 26, (0.88, 0.84, 0.68))               # glass shading at the top edge
    polyline(img, [(dx0, dy0), (dx1, dy0), (dx1, dy1), (dx0, dy1), (dx0, dy0)], 7, (0.18, 0.18, 0.17))
    left, right = dx0 + 118, dx1 - 52

    def scale(y, lo, hi, major, minor, labels, colour, unit):
        seg(img, (left, y), (right, y), 3, colour)
        v = lo
        while v <= hi + 1e-6:
            x = left + (v - lo) / (hi - lo) * (right - left)
            big = abs((v - lo) / major - round((v - lo) / major)) < 1e-6
            seg(img, (x, y), (x, y - (28 if big else 14)), 3 if big else 2, colour)
            v += minor
        for v in labels:
            x = left + (v - lo) / (hi - lo) * (right - left)
            text(img, str(v), x, y - 50, 5, colour)
        text(img, unit, right + 26, y - 14, 4, colour)

    scale(214, 88, 108, 4, 1, (88, 92, 96, 100, 104, 108), ink, "MHz")
    text(img, "FM", dx0 + 44, 186, 6, red)
    scale(386, 530, 1610, 180, 60, (530, 890, 1250, 1610), (0.22, 0.27, 0.42), "kHz")
    text(img, "AM", dx0 + 44, 358, 6, red)
    for x in (left + 0.30 * (right - left), left + 0.62 * (right - left)):  # two stations marked in pencil
        seg(img, (x, 228), (x, 250), 2, (0.35, 0.33, 0.30))

    # ---- band plate and nameplate below the dial
    rect(img, 800, 566, 1530, 872, (0.70, 0.67, 0.57))
    polyline(img, [(800, 566), (1530, 566), (1530, 872), (800, 872), (800, 566)], 5, (0.40, 0.38, 0.32))
    for k, lab in enumerate(("FM", "AM", "SW")):
        text(img, lab, 884 + k * 150, 614, 5, ink)
        seg(img, (884 + k * 150, 648), (884 + k * 150, 664), 3, ink)
    seg(img, (860, 700), (1480, 700), 3, (0.44, 0.42, 0.36))             # the slider's track
    text(img, "ЭФИР-204", 930, 800, 8, (0.22, 0.21, 0.18))

    # ---- wear: paint worn off the edges and around everything a hand reaches for
    edge = np.minimum.outer(np.minimum(np.arange(h), h - 1 - np.arange(h)),
                            np.minimum(np.arange(w), w - 1 - np.arange(w))).astype(np.float32)
    blend(img, np.clip(1 - edge / 26, 0, 1) * 0.55, (0.62, 0.60, 0.54))
    for _ in range(90):                                                  # scratches
        x, y = rng.integers(40, w - 40), rng.integers(40, h - 40)
        a = rng.random() * TAU
        ln = 10 + rng.random() * 70
        seg(img, (x, y), (x + ln * math.cos(a), y + ln * math.sin(a)), 1.6,
            (0.90, 0.88, 0.80), 0.35)
    return img


# ------------------------------------------------------------------ props

def build_bench():
    p = Prop("Bench")
    sx, sy, t = 2.3, 1.4, 0.05
    top = image_from("bench", paint_bench())
    wood = mat("BenchTop", image=top, rough=0.72)
    side = mat("BenchEdge", (0.16, 0.12, 0.08), rough=0.8)
    steel = mat("BenchSteel", (0.42, 0.43, 0.42), metal=1.0, rough=0.45)
    p.add("Slab", bm_box(sx, sy, t), side, loc=(0, 0, -t / 2), bevel=0.004)
    p.add("Top", bm_plane(sx - 0.008, sy - 0.008), wood, loc=(0, 0, 0.0004), smooth="none")
    p.add("EdgeFront", bm_box(sx + 0.02, 0.03, t + 0.01), steel, loc=(0, -sy / 2 - 0.012, -t / 2 + 0.003), bevel=0.003)
    p.add("EdgeBack", bm_box(sx + 0.02, 0.03, t + 0.01), steel, loc=(0, sy / 2 + 0.012, -t / 2 + 0.003), bevel=0.003)
    return p


def build_map():
    p = Prop("Map")
    sx, sy = 0.520, 0.368
    tex = image_from("map", paint_map())
    paper = mat("MapPaper", image=tex, rough=0.88)

    def h(x, y):
        u = (x / sx + 0.5) * 4.0                           # folded in eight: valleys and ridges alternate
        tri = abs((u % 2.0) - 1.0)
        z = 0.0012 + 0.0028 * tri
        z += 0.0015 * (1 - abs(((y / sy + 0.5) * 2.0 % 2.0) - 1.0))
        cx, cy = sx / 2 - 0.07, sy / 2 - 0.05                # the top-right corner curls up a little
        d = max(0.0, (x - cx) / 0.07) * max(0.0, (y - cy) / 0.05)
        return z + 0.012 * d * d
    p.add("Sheet", bm_plane(sx, sy, 32, 24, h), paper, smooth="all")
    # push pins at the targets drawn on the map
    cols = [(0.32, 0.62, 0.28)] * 3 + [(0.95, 0.66, 0.24), (0.86, 0.85, 0.80)]
    for i, ((u, v), c) in enumerate(zip(MAP_PINS, cols)):
        x, y = (u - 0.5) * sx, (0.5 - v) * sy
        z = h(x, y)
        m = mat(f"Pin{i}", c, rough=0.35)
        p.add(f"PinBase{i}", bm_cyl(0.0068, 0.003, 20), m, loc=(x, y, z + 0.0015), bevel=0.0008)
        p.add(f"PinBody{i}", bm_cyl(0.0042, 0.008, 20, 0.0036), m, loc=(x, y, z + 0.007), bevel=0.0006)
        p.add(f"PinHead{i}", bm_cyl(0.0062, 0.0035, 20), m, loc=(x, y, z + 0.0125), bevel=0.0012)
    # a red marker pen across the lower-left corner
    pen = mat("PenBody", (0.86, 0.84, 0.80), rough=0.4)
    cap = mat("PenCap", (0.78, 0.12, 0.10), rough=0.35)
    ang = math.radians(-28)
    px_, py_ = -0.17, -0.12
    p.add("Pen", bm_cyl(0.0065, 0.12, 16), pen, loc=(px_, py_, 0.0105), rot=(0, math.pi / 2, ang), bevel=0.001)
    off = Vector((math.cos(ang), math.sin(ang), 0)) * 0.075
    p.add("PenCap", bm_cyl(0.0072, 0.04, 16), cap, loc=(px_ + off.x, py_ + off.y, 0.0105), rot=(0, math.pi / 2, ang), bevel=0.0015)
    p.add("PenClip", bm_box(0.03, 0.003, 0.002), cap, loc=(px_ + off.x * 0.95, py_ + off.y * 0.95, 0.0185), rot=(0, 0, ang), bevel=0.0006)
    return p


def build_mat():
    p = Prop("Mat")
    sx, sy = 0.6, 0.45
    tex = image_from("mat", paint_mat())
    p.add("Base", bm_box(sx, sy, 0.003), mat("MatEdge", (0.10, 0.22, 0.16), rough=0.9), loc=(0, 0, 0.0015), bevel=0.0012)
    p.add("Top", bm_plane(sx - 0.002, sy - 0.002), mat("MatTop", image=tex, rough=0.9), loc=(0, 0, 0.0032), smooth="none")
    return p


def build_goggles():
    p = Prop("Goggles")
    shell = mat("GogShell", (0.055, 0.058, 0.06), rough=0.45)
    face = mat("GogFace", (0.10, 0.105, 0.11), rough=0.25)
    foam = mat("GogFoam", (0.07, 0.07, 0.07), rough=1.0)
    strap = mat("GogStrap", (0.11, 0.11, 0.10), rough=0.95)
    accent = mat("GogAccent", (0.91, 0.64, 0.24), rough=0.4)
    metal = mat("GogMetal", (0.78, 0.74, 0.55), metal=1.0, rough=0.3)
    rubber = mat("GogAnt", (0.05, 0.05, 0.05), rough=0.7)
    p.add("Housing", bm_box(0.180, 0.068, 0.062), shell, loc=(0, 0.004, 0.031), bevel=0.014, segs=4)
    p.add("Faceplate", bm_box(0.168, 0.010, 0.052), face, loc=(0, -0.031, 0.031), bevel=0.004, segs=3)
    foam_o = p.add("Foam", bm_box(0.170, 0.028, 0.054), foam, loc=(0, 0.046, 0.028), bevel=0.011, segs=4)
    nose = p.add("OP_Nose", bm_cyl(0.024, 0.08, 24), foam, loc=(0, 0.046, 0.0), rot=(math.pi / 2, 0, 0))
    boolean(foam_o, nose, "DIFFERENCE")
    # top: fan grille, buttons, five-way joystick
    for i in range(6):
        p.add(f"Vent{i}", bm_box(0.002, 0.030, 0.002), face, loc=(-0.045 + i * 0.006, 0.012, 0.0625), bevel=0.0006)
    for i, x in enumerate((0.040, 0.052, 0.064)):
        p.add(f"Btn{i}", bm_cyl(0.0035, 0.003, 16), face, loc=(x, 0.015, 0.0625), bevel=0.0008)
    p.add("Joy", bm_cyl(0.0042, 0.006, 16), accent, loc=(0.052, -0.004, 0.064), bevel=0.0012)
    # receiver bay on the front-top with two antennas (stubby omni + patch)
    p.add("Bay", bm_box(0.064, 0.026, 0.014), shell, loc=(0, -0.020, 0.067), bevel=0.003)
    for i, s in enumerate((-1, 1)):
        p.add(f"SMA{i}", bm_cyl(0.0035, 0.008, 16), metal, loc=(s * 0.022, -0.026, 0.078), bevel=0.0006)
    p.add("Stubby", bm_cyl(0.0058, 0.040, 16, 0.0046), rubber, loc=(-0.032, -0.038, 0.090), rot=(math.radians(-55), math.radians(-25), 0), bevel=0.002)
    p.add("PatchStem", bm_cyl(0.004, 0.022, 16), rubber, loc=(0.025, -0.034, 0.086), rot=(math.radians(-60), 0, 0), bevel=0.001)
    p.add("Patch", bm_box(0.040, 0.008, 0.040), rubber, loc=(0.025, -0.052, 0.094), rot=(math.radians(-60), 0, 0), bevel=0.005, segs=3)
    # head strap lying on the table behind, with its buckle and a label
    pts = []
    for i in range(41):
        a = math.radians(-12 + i * (204 / 40))
        pts.append((math.cos(a) * 0.100, 0.060 + math.sin(a) * 0.095))
    pts = [(-x, y) for x, y in pts]
    p.add("Strap", bm_ribbon(pts, 0.030, 0.0035), strap, smooth="none")
    p.add("Buckle", bm_box(0.034, 0.016, 0.006), shell, loc=(0.0, 0.155, 0.003), bevel=0.002)
    p.add("Label", bm_box(0.026, 0.012, 0.001), accent, loc=(0.072, 0.128, 0.0037), rot=(0, 0, math.radians(-45)), bevel=0.0003)
    return p


def build_radio():
    p = Prop("Radio")
    body = mat("RadBody", (0.075, 0.078, 0.08), rough=0.55)
    plate = mat("RadPlate", (0.13, 0.135, 0.14), rough=0.4)
    alu = mat("RadAlu", (0.72, 0.72, 0.70), metal=1.0, rough=0.28)
    boot = mat("RadBoot", (0.04, 0.04, 0.04), rough=0.9)
    accent = mat("RadAccent", (0.91, 0.64, 0.24), rough=0.4)
    glass = mat("RadGlass", (0.02, 0.02, 0.02), rough=0.05)
    screen_img = image_from("screen", paint_screen())
    screen = mat("RadScreen", image=screen_img, rough=0.15, emit=True, emit_strength=1.6)
    p.add("Body", bm_box(0.172, 0.112, 0.042), body, loc=(0, 0.008, 0.021), bevel=0.014, segs=4)
    for i, s in enumerate((-1, 1)):
        p.add(f"Grip{i}", bm_cyl(0.034, 0.044, 32), body, loc=(s * 0.064, -0.046, 0.022), bevel=0.010, segs=3)
    p.add("Plate", bm_box(0.150, 0.092, 0.004), plate, loc=(0, 0.004, 0.0435), bevel=0.003)
    # gimbals: left one (throttle) sits low, right one centred
    for i, (s, tilt) in enumerate(((-1, (math.radians(-18), 0, 0)), (1, (math.radians(-4), math.radians(6), 0)))):
        x, y = s * 0.050, -0.012
        p.add(f"GimbalPlate{i}", bm_box(0.046, 0.046, 0.003), body, loc=(x, y, 0.0465), bevel=0.003)
        p.add(f"Boot{i}", bm_cyl(0.019, 0.007, 32, 0.006), boot, loc=(x, y, 0.0515), smooth="all")
        stick = bpy.data.objects.new(f"Stick{i}", None)
        p.coll.objects.link(stick)
        stick.parent = p.root
        stick.location = (x, y, 0.052)
        stick.rotation_euler = tilt
        p.add(f"Shaft{i}", bm_cyl(0.0024, 0.026, 12), alu, loc=(0, 0, 0.013), parent=stick)
        p.add(f"End{i}", bm_cyl(0.0068, 0.015, 20), alu, loc=(0, 0, 0.031), parent=stick, bevel=0.0012)
        for k in range(2):  # trims
            p.add(f"Trim{i}{k}", bm_box(0.004 if k else 0.020, 0.020 if k else 0.004, 0.002), boot,
                  loc=(x + (s * 0.028 if k else 0), y + (0 if k else -0.028), 0.0465), bevel=0.0006)
    p.add("Bezel", bm_box(0.074, 0.048, 0.003), glass, loc=(0, 0.031, 0.0465), bevel=0.002)
    p.add("Screen", bm_plane(0.066, 0.041), screen, loc=(0, 0.031, 0.0482), smooth="none")
    for i in range(3):
        p.add(f"Key{i}", bm_cyl(0.004, 0.003, 16), boot, loc=(-0.014 + i * 0.014, -0.004, 0.0465), bevel=0.0008)
    p.add("Roller", bm_cyl(0.007, 0.004, 24), accent, loc=(0, -0.026, 0.047), bevel=0.0012)
    # shoulder switches and pots along the top edge
    for i, x in enumerate((-0.068, -0.052, 0.052, 0.068)):
        p.add(f"SwBase{i}", bm_cyl(0.0042, 0.004, 6), alu, loc=(x, 0.060, 0.040), rot=(math.radians(-70), 0, 0))
        p.add(f"Sw{i}", bm_cyl(0.0017, 0.014, 10, 0.0021), alu, loc=(x, 0.067, 0.044), rot=(math.radians(-55 if i % 2 else -110), 0, 0))
    for i, x in enumerate((-0.026, 0.026)):
        p.add(f"Pot{i}", bm_cyl(0.0075, 0.008, 18), boot, loc=(x, 0.058, 0.045), bevel=0.0012)
    # folding antenna paddle laid back over the table
    p.add("Hinge", bm_cyl(0.006, 0.020, 16), body, loc=(0, 0.066, 0.034), rot=(0, math.pi / 2, 0), bevel=0.0015)
    p.add("Antenna", bm_box(0.017, 0.080, 0.006), body, loc=(0, 0.108, 0.031), rot=(math.radians(-4), 0, 0), bevel=0.0028, segs=3)
    p.add("Lanyard", bm_cyl(0.005, 0.004, 16), alu, loc=(0, -0.048, 0.0445), bevel=0.001)
    return p


def build_wrench():
    p = Prop("Wrench")
    steel = mat("Chrome", (0.86, 0.86, 0.84), metal=1.0, rough=0.34)
    L = 0.260  # 19 mm combination wrench
    shaft = p.add("Wrench", bm_box(0.178, 0.019, 0.0075, taper_x=lambda t: 0.82 + 0.25 * t), steel, loc=(0, 0, 0.0052), bevel=0.0014, segs=3)
    ring = p.add("OP_Ring", bm_cyl(0.0205, 0.0098, 48), steel, loc=(L / 2 - 0.021, 0, 0.0052))
    head = p.add("OP_Head", bm_cyl(0.0240, 0.0078, 48), steel, loc=(-L / 2 + 0.024, 0, 0.0052))
    hole = p.add("OP_Hole", bm_cyl(0.0112, 0.03, 12), steel, loc=(L / 2 - 0.021, 0, 0.0052), rot=(0, 0, math.radians(15)))
    slot = p.add("OP_Slot", bm_box(0.046, 0.0150, 0.03), steel, loc=(-L / 2 + 0.003, 0, 0.0052), rot=(0, 0, math.radians(15)))
    throat = p.add("OP_Throat", bm_cyl(0.0076, 0.03, 24), steel, loc=(-L / 2 + 0.026, 0, 0.0052))
    for operand, op in ((ring, "UNION"), (head, "UNION"), (hole, "DIFFERENCE"), (slot, "DIFFERENCE"), (throat, "DIFFERENCE")):
        boolean(shaft, operand, op)
    for o in (ring, head, hole, slot, throat):
        o.hide_set(True)
    return p


def build_logbook():
    p = Prop("Logbook")
    cloth = mat("BookCloth", (0.22, 0.24, 0.16), rough=0.95)
    pages = mat("BookPages", (0.88, 0.85, 0.74), rough=0.95)
    label = mat("BookLabel", (0.90, 0.88, 0.80), rough=0.8)
    ink = mat("BookInk", (0.10, 0.10, 0.10), rough=0.8)
    elastic = mat("BookBand", (0.05, 0.05, 0.05), rough=0.85)
    ribbon = mat("BookRibbon", (0.70, 0.12, 0.10), rough=0.8)
    W, H = 0.215, 0.300
    p.add("Back", bm_box(W, H, 0.003), cloth, loc=(0, 0, 0.0015), bevel=0.001)
    p.add("Pages", bm_box(W - 0.010, H - 0.008, 0.013), pages, loc=(0.003, 0, 0.0095), bevel=0.0008)
    p.add("Front", bm_box(W, H, 0.003), cloth, loc=(0, 0, 0.0175), bevel=0.001)
    p.add("Spine", bm_box(0.008, H, 0.019), cloth, loc=(-W / 2 + 0.002, 0, 0.0095), bevel=0.003, segs=3)
    p.add("Label", bm_box(0.120, 0.052, 0.0006), label, loc=(0, 0.070, 0.0192), bevel=0.0002)
    for i in range(3):
        p.add(f"Line{i}", bm_box(0.090 - i * 0.02, 0.003, 0.0003), ink, loc=(-0.005 - i * 0.01, 0.084 - i * 0.012, 0.0197))
    p.add("Band", bm_box(0.008, H + 0.004, 0.0205), elastic, loc=(W / 2 - 0.022, 0, 0.0099), bevel=0.0012)
    p.add("Ribbon", bm_box(0.007, 0.050, 0.0008), ribbon, loc=(0.03, -H / 2 - 0.018, 0.0004), rot=(0, 0, math.radians(8)))
    # pencil lying on the cover
    paint = mat("Pencil", (0.91, 0.64, 0.24), rough=0.45)
    wood = mat("PencilWood", (0.80, 0.66, 0.46), rough=0.8)
    lead = mat("PencilLead", (0.12, 0.12, 0.12), rough=0.4)
    ferrule = mat("PencilFerrule", (0.75, 0.72, 0.60), metal=1.0, rough=0.35)
    eraser = mat("PencilEraser", (0.86, 0.50, 0.46), rough=0.9)
    pen = bpy.data.objects.new("PencilRig", None)
    p.coll.objects.link(pen)
    pen.parent = p.root
    pen.location = (0.01, -0.04, 0.0232)
    pen.rotation_euler = (0, math.pi / 2, math.radians(26))
    p.add("PencilBody", bm_cyl(0.0039, 0.150, 6), paint, parent=pen, bevel=0.0005)
    p.add("PencilCone", bm_cyl(0.0039, 0.016, 6, 0.0011), wood, loc=(0, 0, 0.083), parent=pen)
    p.add("PencilTip", bm_cyl(0.0011, 0.004, 8, 0.0002), lead, loc=(0, 0, 0.093), parent=pen)
    p.add("Ferrule", bm_cyl(0.0042, 0.010, 16), ferrule, loc=(0, 0, -0.080), parent=pen, bevel=0.0005)
    p.add("Eraser", bm_cyl(0.0038, 0.008, 16), eraser, loc=(0, 0, -0.089), parent=pen, bevel=0.0012)
    return p


def build_estop():
    p = Prop("EStop")
    yellow = mat("EStopBox", (0.95, 0.72, 0.10), rough=0.45)
    plate = mat("EStopPlate", (0.98, 0.82, 0.18), rough=0.35)
    red = mat("EStopRed", (0.78, 0.10, 0.08), rough=0.3)
    black = mat("EStopBlack", (0.05, 0.05, 0.05), rough=0.6)
    screws = mat("EStopScrew", (0.70, 0.70, 0.68), metal=1.0, rough=0.35)
    p.add("Box", bm_box(0.100, 0.100, 0.070), yellow, loc=(0, 0, 0.035), bevel=0.008, segs=3)
    p.add("Lid", bm_box(0.094, 0.094, 0.004), yellow, loc=(0, 0, 0.071), bevel=0.003)
    p.add("Plate", bm_cyl(0.044, 0.0015, 48), plate, loc=(0, 0, 0.0735))
    p.add("PlateRing", bm_cyl(0.045, 0.0012, 48), black, loc=(0, 0, 0.0728))
    p.add("Collar", bm_cyl(0.019, 0.012, 32), black, loc=(0, 0, 0.080), bevel=0.0015)
    p.add("Stem", bm_cyl(0.013, 0.010, 32), red, loc=(0, 0, 0.090), bevel=0.001)
    p.add("Head", bm_cyl(0.022, 0.010, 40, 0.020), red, loc=(0, 0, 0.099), bevel=0.0045, segs=4)
    p.add("Dome", bm_sphere(0.020, 1, 1, 0.25), red, loc=(0, 0, 0.104), smooth="all")
    for i, (x, y) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
        p.add(f"Screw{i}", bm_cyl(0.0035, 0.002, 12), screws, loc=(x * 0.039, y * 0.039, 0.0735), bevel=0.0006)
    # cable gland and cable running off the back of the bench
    p.add("Gland", bm_cyl(0.010, 0.016, 6), black, loc=(0, 0.056, 0.022), rot=(math.pi / 2, 0, 0), bevel=0.001)
    pts = [(0, 0.064, 0.022), (0, 0.085, 0.018), (0.01, 0.12, 0.007), (0.04, 0.17, 0.0055), (0.11, 0.21, 0.0055),
           (0.20, 0.23, 0.0055), (0.30, 0.26, 0.0055), (0.36, 0.33, 0.0055)]
    p.add("Cable", bm_tube(pts, 0.0055, 12), black, smooth="all")
    return p


def build_screwdriver():
    p = Prop("Screwdriver")
    grip = mat("SdGrip", (0.72, 0.12, 0.10), rough=0.5)
    grip2 = mat("SdGrip2", (0.06, 0.06, 0.06), rough=0.8)
    steel = mat("SdSteel", (0.80, 0.80, 0.78), metal=1.0, rough=0.25)
    rig = bpy.data.objects.new("SdRig", None)
    p.coll.objects.link(rig)
    rig.parent = p.root
    rig.location = (0, 0, 0.012)
    rig.rotation_euler = (0, math.pi / 2, 0)
    p.add("Handle", bm_cyl(0.012, 0.085, 8), grip, loc=(0, 0, -0.04), parent=rig, bevel=0.003, segs=3)
    p.add("Band", bm_cyl(0.0125, 0.02, 8), grip2, loc=(0, 0, -0.03), parent=rig, bevel=0.002)
    p.add("Collar", bm_cyl(0.007, 0.012, 16), grip2, loc=(0, 0, 0.008), parent=rig, bevel=0.001)
    p.add("Shaft", bm_cyl(0.0022, 0.075, 12), steel, loc=(0, 0, 0.050), parent=rig)
    p.add("Bit", bm_cyl(0.0022, 0.008, 6, 0.0012), steel, loc=(0, 0, 0.0915), parent=rig)
    return p


def build_receiver():
    """Portable receiver lying face up (~235 x 142 x 62 mm, the VEF 202 class); its lamp 'PlayLed' is lit by the menu."""
    p = Prop("Receiver")
    case = mat("RxCase", (0.28, 0.29, 0.21), rough=0.72)
    shell = mat("RxShell", (0.21, 0.22, 0.16), rough=0.78)
    chrome = mat("RxChrome", (0.84, 0.84, 0.82), metal=1.0, rough=0.22)
    steel = mat("RxSteel", (0.56, 0.57, 0.55), metal=1.0, rough=0.40)
    black = mat("RxBlack", (0.05, 0.05, 0.05), rough=0.55)
    rubber = mat("RxRubber", (0.09, 0.09, 0.09), rough=0.9)
    leather = mat("RxStrap", (0.29, 0.17, 0.09), rough=0.85)
    face = mat("RxFace", image=image_from("receiver", paint_receiver()), rough=0.5)
    led_off = mat("RxLedOff", (0.20, 0.08, 0.05), rough=0.3)
    led_on = mat("RxLedOn", (1.0, 0.55, 0.18), rough=0.3, emit=(1.0, 0.55, 0.18), emit_strength=6.0)

    W, H, T = 0.235, 0.142, 0.062
    p.add("Case", bm_box(W, H, T), case, loc=(0, 0, T / 2), bevel=0.011, segs=4)
    # the two halves of the shell meet in a seam a third of the way up
    p.add("Seam", bm_box(W + 0.0012, H + 0.0012, 0.0035), shell, loc=(0, 0, T * 0.34), bevel=0.0008)
    for i, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1))):   # corner caps, as field gear carries
        p.add(f"Corner{i}", bm_box(0.026, 0.026, T * 0.52), steel,
              loc=(sx * (W / 2 - 0.012), sy * (H / 2 - 0.012), T * 0.26), bevel=0.004, segs=3)
    p.add("Face", bm_plane(W - 0.024, H - 0.024), face, loc=(0, 0, T + 0.0005), smooth="none")

    # grille: the holes are in the paint, so only the frame and the ribs stand over it
    gw, gh, gx = 0.098, 0.115, -0.051
    for i, (sx, sy, x, y) in enumerate(((gw + 0.007, 0.0030, gx, gh / 2), (gw + 0.007, 0.0030, gx, -gh / 2),
                                        (0.0030, gh + 0.007, gx + gw / 2, 0), (0.0030, gh + 0.007, gx - gw / 2, 0))):
        p.add(f"GrilleFrame{i}", bm_box(sx, sy, 0.0030), chrome, loc=(x, y, T + 0.0012), bevel=0.0008)
    for i in range(3):
        p.add(f"Rib{i}", bm_box(gw - 0.006, 0.0018, 0.0012), chrome,
              loc=(gx, (i - 1) * gh / 3.4, T + 0.0011), bevel=0.0004)

    # dial: glazed window in a chrome bezel, with the needle standing over the printed scale
    dw, dh, dx, dy = 0.104, 0.058, 0.057, 0.030
    for i, (sx, sy, x, y) in enumerate(((dw + 0.008, 0.0035, dx, dy + dh / 2), (dw + 0.008, 0.0035, dx, dy - dh / 2),
                                        (0.0035, dh + 0.008, dx + dw / 2, dy), (0.0035, dh + 0.008, dx - dw / 2, dy))):
        p.add(f"Bezel{i}", bm_box(sx, sy, 0.0040), chrome, loc=(x, y, T + 0.0016), bevel=0.0010)
    needle_x = dx - dw / 2 + 0.0165 + 0.62 * (dw - 0.0245)                # over 101.5 MHz on the painted scale
    p.add("Needle", bm_box(0.0018, dh - 0.006, 0.0014), mat("RxNeedle", (0.76, 0.13, 0.09), rough=0.35),
          loc=(needle_x, dy, T + 0.0026))
    p.add("NeedleCarrier", bm_box(0.0075, 0.0055, 0.0022), chrome, loc=(needle_x, dy + dh / 2 - 0.004, T + 0.0028),
          bevel=0.0006)

    # knobs: volume and tone on the face, the tuning wheel standing out of the right-hand edge
    for i, (x, y, r) in enumerate(((0.095, -0.044, 0.0155), (0.050, -0.044, 0.0120))):
        p.add(f"Knob{i}", bm_cyl(r, 0.013, 32), black, loc=(x, y, T + 0.0062), bevel=0.0022, segs=3)
        p.add(f"KnobGrip{i}", bm_cyl(r * 1.02, 0.004, 16), black, loc=(x, y, T + 0.0075))
        p.add(f"KnobCap{i}", bm_cyl(r * 0.60, 0.0022, 32), chrome, loc=(x, y, T + 0.0130), bevel=0.0006)
        p.add(f"KnobMark{i}", bm_box(0.0016, r * 0.80, 0.0016), chrome, loc=(x, y + r * 0.45, T + 0.0128))
    p.add("TuneWheel", bm_cyl(0.026, 0.011, 40), black, loc=(W / 2 - 0.004, -0.012, T * 0.56),
          rot=(0, math.pi / 2, 0), bevel=0.0016, segs=3)
    for i in range(14):                                                   # the wheel's knurling
        a = TAU * i / 14
        p.add(f"Knurl{i}", bm_box(0.0011, 0.0011, 0.0112), black,
              loc=(W / 2 - 0.004, -0.012 + 0.0258 * math.cos(a), T * 0.56 + 0.0258 * math.sin(a)),
              rot=(0, math.pi / 2, 0))

    # band slider and the two sockets a headset goes into
    p.add("BandLever", bm_box(0.0085, 0.012, 0.0070), chrome, loc=(0.026, -0.029, T + 0.0040), bevel=0.0014)
    for i, y in enumerate((0.030, 0.050)):
        p.add(f"Socket{i}", bm_cyl(0.0042, 0.004, 16), black, loc=(-W / 2 + 0.001, y, T * 0.45),
              rot=(0, math.pi / 2, 0), bevel=0.0008)

    # lamp beside the dial: dark glass, lit while a song plays
    p.add("LedBase", bm_cyl(0.0052, 0.0032, 20), led_off, loc=(0.110, 0.063, T + 0.0016), bevel=0.0008)
    p.add("PlayLed", bm_cyl(0.0044, 0.0038, 20), led_on, loc=(0.110, 0.063, T + 0.0024), bevel=0.0012)

    # telescopic whip hinged at the top-right corner, half drawn out across the bench
    hinge = (W / 2 - 0.016, H / 2 - 0.006, T - 0.009)
    p.add("AntMount", bm_box(0.016, 0.012, 0.012), steel, loc=hinge, bevel=0.0022)
    p.add("AntHinge", bm_cyl(0.0048, 0.014, 16), chrome, loc=hinge, rot=(0, math.pi / 2, 0), bevel=0.001)
    ang = math.radians(54)
    d = Vector((math.cos(ang), math.sin(ang), -0.055)).normalized()
    pos, r = Vector(hinge), 0.0036
    for k, ln in enumerate((0.060, 0.054, 0.047, 0.040)):
        mid = pos + d * (ln / 2)
        rot = Vector((0, 0, 1)).rotation_difference(d).to_euler()
        p.add(f"Ant{k}", bm_cyl(r, ln, 12), chrome, loc=mid, rot=rot)
        p.add(f"AntStep{k}", bm_cyl(r * 1.25, 0.0022, 12), chrome, loc=pos + d * 0.001, rot=rot)
        pos = pos + d * ln
        r *= 0.82
    p.add("AntTip", bm_sphere(0.0032), chrome, loc=pos, smooth="all")

    # carry strap off the left-hand side, through two lugs
    pts = [(-W / 2 + 0.008, 0.038), (-W / 2 - 0.024, 0.044), (-W / 2 - 0.050, 0.022), (-W / 2 - 0.056, -0.012),
           (-W / 2 - 0.044, -0.038), (-W / 2 - 0.016, -0.046), (-W / 2 + 0.008, -0.038)]
    p.add("Strap", bm_ribbon(pts, 0.015, 0.0032), leather, smooth="none")
    for i, y in enumerate((0.038, -0.038)):
        p.add(f"Lug{i}", bm_box(0.011, 0.009, 0.013), chrome, loc=(-W / 2 + 0.002, y, 0.012), bevel=0.0016)
    for i, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1))):   # feet, so it stands off the boards
        p.add(f"Foot{i}", bm_cyl(0.0075, 0.0030, 16), rubber,
              loc=(sx * (W / 2 - 0.022), sy * (H / 2 - 0.020), 0.0012), bevel=0.0008)
    return p


# ------------------------------------------------------------------ run

BUILDERS = [build_bench, build_map, build_mat, build_goggles, build_radio, build_wrench, build_logbook, build_estop,
            build_screwdriver, build_receiver]

reset()
written = []
props = {}
for build in BUILDERS:
    prop = build()
    props[prop.name] = prop
    written.append(export(prop))

# lay the props out on the bench as the menu does (real metres; the scene builder places them in Unity)
LAYOUT = {"Map": (0.02, 0.18, -4), "Mat": (-0.58, 0.04, 3), "Goggles": (-0.76, -0.42, 8), "Radio": (-0.30, -0.42, -6),
          "Wrench": (0.24, -0.42, 24), "Logbook": (0.71, 0.15, -9), "EStop": (0.74, -0.43, 0), "Screwdriver": (0.00, -0.16, 20),
          "Receiver": (0.43, 0.24, 6)}
for name, (x, y, yaw) in LAYOUT.items():
    props[name].root.location = (x, y, 0)
    props[name].root.rotation_euler = (0, 0, math.radians(yaw))

result = {"written": written}
print("MENU_PROPS", written)
