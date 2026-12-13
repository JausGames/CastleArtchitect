"""Generate the bevelled wall pieces of story 042 and export them as FBX.

Run headless, one command regenerates every piece:

    blender -b -P tools/asset-pipeline/blender/wall_modules.py -- --out Assets/Art/Buildings/Wall

Settings (world units, all optional): --bevel, --course-depth, --groove-width, --taper, --segments,
--quarter-width, --level-height. Changing --bevel changes every piece.

Piece space (the same as DualWallModuleSet.cs): a wall quarter is the unit box. x runs from the quarter's corner toward the
next edge midpoint, z toward the previous one, y is one level. A piece is a half (bottom: y 0..0.5, top: y 0.5..1). It is open
on the quad-edge planes x = 0 and z = 0, on x = 1 when no wall stands there (NEXT unset), on z = 1 likewise (PREVIOUS unset),
and on the cut plane y = 0.5. Underside and roof are flat and closed. One groove is centred on y = 0.5, so both halves meet in the groove bottom.

A piece code (7 bits, the same as DualWallModuleSet.cs):
    1 NEXT        wall on plane x = 1          2 PREVIOUS    wall on plane z = 1
    4 CORNER      vertical corner bevel where the two walls meet
    8 NEXT_EDGE   next wall's bevel/courses run to plane z = 0 (unset: taper to sharp before it)
    16 NEXT_CENTRE  ... run to the z = 1 end (unset: taper)       32 PREVIOUS_EDGE (plane x = 0)   64 PREVIOUS_CENTRE (x = 1 end)
Mirrored pieces (NEXT only vs PREVIOUS only) are generated here, never flipped at runtime.
"""
import argparse
import hashlib
import math
import os
import sys

NEXT, PREVIOUS, CORNER, NEXT_EDGE, NEXT_CENTRE, PREVIOUS_EDGE, PREVIOUS_CENTRE = 1, 2, 4, 8, 16, 32, 64
EPS = 1e-6


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    p = argparse.ArgumentParser()
    p.add_argument("--out", default="Assets/Art/Buildings/Wall")
    p.add_argument("--bevel", type=float, default=0.05, help="bevel radius, world units (art bible 8.4)")
    p.add_argument("--course-depth", type=float, default=0.012, help="depth of the course-line groove, world units")
    p.add_argument("--groove-width", type=float, default=0.05, help="total width of the groove, world units")
    p.add_argument("--taper", type=float, default=0.12, help="length over which a bevel tapers to sharp, world units")
    p.add_argument("--groove-taper", type=float, default=0.04, help="length over which the groove ramps in at a tapered end, world units")
    p.add_argument("--segments", type=int, default=2, help="facets of one bevel")
    p.add_argument("--quarter-width", type=float, default=0.5, help="reference world width of a quarter")
    p.add_argument("--level-height", type=float, default=0.36, help="reference world height of one level")
    p.add_argument("--flip-winding", type=int, default=1, help="1: reverse winding for the Blender to Unity handedness change")
    p.add_argument("--mirror-axes", type=int, default=1, help="1: write Blender coords (-x, -z, y)")
    return p.parse_args(argv)


def valid_codes():
    out = []
    for code in range(128):
        n, p = code & NEXT, code & PREVIOUS
        if code & CORNER and not (n and p):
            continue
        if not n and code & (NEXT_EDGE | NEXT_CENTRE):
            continue
        if not p and code & (PREVIOUS_EDGE | PREVIOUS_CENTRE):
            continue
        if n and p and (code & (NEXT_CENTRE | PREVIOUS_CENTRE)) != (NEXT_CENTRE | PREVIOUS_CENTRE):
            continue
        out.append(code)
    return out


def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


class Mesh:
    """Welded triangle soup in piece space; each triangle is oriented so cross(b - a, c - a) points along its hint."""

    def __init__(self):
        self.verts, self.index, self.tris = [], {}, []

    def vid(self, p):
        key = (round(p[0] / EPS), round(p[1] / EPS), round(p[2] / EPS))
        if key not in self.index:
            self.index[key] = len(self.verts)
            self.verts.append(p)
        return self.index[key]

    def tri(self, a, b, c, hint):
        ia, ib, ic = self.vid(a), self.vid(b), self.vid(c)
        if len({ia, ib, ic}) < 3:
            return
        n = cross(sub(b, a), sub(c, a))
        if dot(n, n) < 1e-14:
            return
        if dot(n, hint) < 0:
            ib, ic = ic, ib
        self.tris.append((ia, ib, ic))


def ear_clip(points):
    """Triangulate a simple polygon given as (x, z) points; returns index triples."""
    idx = list(range(len(points)))
    area = sum(points[i][0] * points[(i + 1) % len(points)][1] - points[(i + 1) % len(points)][0] * points[i][1]
               for i in range(len(points)))
    if area < 0:
        idx.reverse()
    out = []

    def cr(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    guard = 0
    while len(idx) > 3 and guard < 1000:
        guard += 1
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = points[i0], points[i1], points[i2]
            if cr(a, b, c) < -1e-12:
                continue  # reflex
            inside = False
            for j in idx:
                if j in (i0, i1, i2):
                    continue
                q = points[j]
                if cr(a, b, q) > 1e-12 and cr(b, c, q) > 1e-12 and cr(c, a, q) > 1e-12:
                    inside = True
                    break
            if inside:
                continue
            if cr(a, b, c) > 1e-12:
                out.append((i0, i1, i2))
            idx.pop(k)
            break
        else:
            break
    if len(idx) == 3:
        out.append((idx[0], idx[1], idx[2]))
    return out


def build_piece(code, top, s):
    """Return (vertices, triangles) of one half piece in piece space."""
    w, h = s.quarter_width, s.level_height
    bx, by = s.bevel / w, s.bevel / h          # bevel in module units across and up
    vc = bx                                    # vertical corner bevel
    depth = s.course_depth / w
    half_groove = s.groove_width / h * 0.5
    taper = s.taper / w
    g = s.groove_taper / w                     # the groove ramps in over this length, the bevel over the longer taper
    y_lo, y_hi = (0.5, 1.0) if top else (0.0, 0.5)
    if top and 0.5 + half_groove >= 1.0 - by:
        raise SystemExit("groove runs into the bevel: reduce --groove-width or --bevel")

    def profile(t):
        """Rows (y, inset) of an exposed face, bottom to top; a tapered end is a flat two-point line."""
        if t == 0:
            return [(y_lo, 0.0), (y_hi, 0.0)]
        if t == 0.5 and top:  # groove only, the bevel has not begun
            return [(0.5, depth), (0.5 + half_groove, 0.0), (1.0, 0.0)]
        # One groove centred on the half-height split (art bible 8.4: two courses per level, one groove between them).
        if top:
            rows = [(0.5, depth), (0.5 + half_groove, 0.0)]
            for k in range(s.segments + 1):
                th = math.radians(90.0 * (1.0 - k / s.segments))
                rows.append((1.0 - by * (1.0 - math.cos(th)), bx * (1.0 - math.sin(th))))
        else:
            rows = [(0.0, 0.0), (0.5 - half_groove, 0.0), (0.5, depth)]
        return rows

    nxt, prv = bool(code & NEXT), bool(code & PREVIOUS)
    corner = bool(code & CORNER)
    z_end = 1.0 - vc if corner else 1.0
    x_start = 1.0 - vc if corner else 1.0
    n_next, n_prev, n_v = (1.0, 0.0), (0.0, 1.0), (math.sqrt(0.5), math.sqrt(0.5))

    # Path vertices: [x, z, t, n_in, n_out]
    path = []
    if nxt:
        cols = [(0.0, 1)] if code & NEXT_EDGE else [(0.0, 0), (g, 0.5), (taper, 1)]
        if prv:
            cols.append((z_end, 1))
        elif code & NEXT_CENTRE:
            cols.append((z_end, 1))
        else:
            cols += [(z_end - taper, 1), (z_end - g, 0.5), (z_end, 0)]
        for z, t in cols:
            path.append([1.0, z, t, n_next, n_next])
    if prv:
        cols = []
        if nxt:
            cols.append((x_start, 1))
        elif code & PREVIOUS_CENTRE:
            cols.append((x_start, 1))
        else:
            cols += [(x_start, 0), (x_start - g, 0.5), (x_start - taper, 1)]
        cols += [(0.0, 1)] if code & PREVIOUS_EDGE else [(taper, 1), (g, 0.5), (0.0, 0)]
        first = True
        for x, t in cols:
            path.append([x, 1.0, t, n_prev, n_prev])
    if nxt and prv:
        # the join: with a vertical bevel the N-face end and the P-face start are two vertices on the V face
        i = next(k for k, v in enumerate(path) if v[0] == 1.0 and v[1] == z_end and v[3] == n_next and k >= 0)
        j = i + 1
        if corner:
            path[i][4] = n_v
            path[j][3] = n_v
        else:
            # same point: merge into one mitre vertex
            path[i][4] = n_prev
            path.pop(j)

    def mitre(v):
        a, b = v[3], v[4]
        d = 1.0 + a[0] * b[0] + a[1] * b[1]
        return ((a[0] + b[0]) / d, (a[1] + b[1]) / d)

    def point(v, row):
        m = mitre(v)
        return (v[0] - m[0] * row[1], row[0], v[1] - m[1] * row[1])

    mesh = Mesh()
    # Exposed face strips. Two columns with the same rows zip into planar quads. A tapered end runs plane (flat, two points) ->
    # groove only (short ramp) -> full bevel (long ramp). Where one column has fewer rows, its last (tall, flat) segment is held
    # back until the other column has passed its flat rows, so the flat wall between the groove and the bevel stays one flat
    # piece and only the groove and the bevel fan into the end points (no skewed facets across the flat face).
    def split_of(rows):
        if top:
            for k, (y, _) in enumerate(rows):
                if y >= 1.0 - by - 1e-9:
                    return k
            return len(rows) - 1
        return max(len(rows) - 2, 0)

    for a, b in zip(path, path[1:]):
        pa, pb = profile(a[2]), profile(b[2])
        ns = a[4]
        ns3 = (ns[0], 0.0, ns[1])
        i = j = 0
        while i < len(pa) - 1 or j < len(pb) - 1:
            # The shorter column's last segment: held until the other column reaches its split row, then taken at once, so the
            # bevel fans from the roof vertex and not from the groove vertex (which drew a wedge down the whole course).
            last_a = len(pa) < len(pb) and i == len(pa) - 2
            last_b = len(pb) < len(pa) and j == len(pb) - 2
            if last_a:
                adv_a = j >= split_of(pb)
            elif last_b:
                adv_a = i < split_of(pa)
            else:
                adv_a = j == len(pb) - 1 or (i < len(pa) - 1 and pa[i + 1][0] <= pb[j + 1][0] + 1e-9)
            if adv_a:
                dy, di = pa[i + 1][0] - pa[i][0], pa[i + 1][1] - pa[i][1]
                mesh.tri(point(a, pa[i]), point(a, pa[i + 1]), point(b, pb[j]), (ns3[0] * dy, di, ns3[2] * dy))
                i += 1
            else:
                dy, di = pb[j + 1][0] - pb[j][0], pb[j + 1][1] - pb[j][1]
                mesh.tri(point(b, pb[j]), point(a, pa[i]), point(b, pb[j + 1]), (ns3[0] * dy, di, ns3[2] * dy))
                j += 1

    # Roof (top half) or underside (bottom half): the polygon of the footprint at that height.
    ring = [point(v, profile(v[2])[-1] if top else profile(v[2])[0]) for v in path]
    flat = [(p[0], p[2]) for p in ring]
    if nxt and prv:
        flat += [(0.0, 0.0)]
    elif nxt:
        flat += [(0.0, 1.0), (0.0, 0.0)]
    elif prv:
        flat += [(0.0, 0.0), (1.0, 0.0)]
    else:
        flat = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
    y = 1.0 if top else 0.0
    hint = (0.0, 1.0 if top else -1.0, 0.0)
    for a, b, c in ear_clip(flat):
        mesh.tri((flat[a][0], y, flat[a][1]), (flat[b][0], y, flat[b][1]), (flat[c][0], y, flat[c][1]), hint)
    return mesh.verts, mesh.tris


def check_piece(code, top, verts, tris):
    """Closure check mirroring DualWallModuleSet.CheckClosure; returns an error string or None."""
    directed, uses = set(), {}
    for t in tris:
        for e in range(3):
            a, b = t[e], t[(e + 1) % 3]
            if (a, b) in directed:
                return "edge used twice in one direction"
            directed.add((a, b))
            uses[frozenset((a, b))] = uses.get(frozenset((a, b)), 0) + 1
    nxt, prv = code & NEXT, code & PREVIOUS
    for edge, count in uses.items():
        if count != 1:
            continue
        p, q = (verts[i] for i in edge)
        on = lambda k, v: abs(p[k] - v) < 1e-5 and abs(q[k] - v) < 1e-5
        if on(0, 0) or on(2, 0) or on(1, 0.5) or (not nxt and on(0, 1)) or (not prv and on(2, 1)):
            continue
        return "open edge %s - %s" % (p, q)
    return None


def main():
    s = parse_args()
    min_bevel = 0.08 * min(s.quarter_width, s.level_height * 0.5)
    if s.bevel < min_bevel:
        raise SystemExit("bevel %.4f is under 8%% of the piece's shortest dimension (%.4f): art bible 3.1" % (s.bevel, min_bevel))
    if s.groove_taper >= s.taper:
        raise SystemExit("--groove-taper must be shorter than --taper")
    if 2 * s.taper / s.quarter_width >= 1.0:
        raise SystemExit("taper too long for the piece")
    import bpy
    os.makedirs(s.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    count, failures = 0, 0
    for top in (False, True):
        for code in valid_codes():
            verts, tris = build_piece(code, top, s)
            name = "WallPiece%s_%02X" % ("Top" if top else "Bottom", code)
            error = check_piece(code, top, verts, tris)
            if error:
                failures += 1
                print("PIECE INVALID %s: %s" % (name, error))
            mesh = bpy.data.meshes.new(name)
            if s.mirror_axes:
                conv = lambda p: (-p[0], -p[2], p[1])
            else:
                conv = lambda p: p
            faces = [(t[0], t[2], t[1]) if s.flip_winding else t for t in tris]
            mesh.from_pydata([conv(v) for v in verts], [], faces)
            mesh.update()
            for poly in mesh.polygons:
                poly.use_smooth = False
            obj = bpy.data.objects.new(name, mesh)
            bpy.context.scene.collection.objects.link(obj)
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.export_scene.fbx(
                filepath=os.path.join(s.out, name + ".fbx"), use_selection=True, object_types={"MESH"},
                global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
                axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                add_leaf_bones=False, use_mesh_modifiers=False)
            bpy.data.objects.remove(obj)
            bpy.data.meshes.remove(mesh)
            count += 1
            digest = hashlib.sha1(repr(([tuple(round(c, 6) for c in v) for v in verts], tris)).encode()).hexdigest()[:12]
            print("%s: %d vertices, %d triangles, geometry %s" % (name, len(verts), len(tris), digest))
    print("EXPORTED %d pieces to %s (bevel %.4f, course depth %.4f, taper %.4f); %d invalid" %
          (count, s.out, s.bevel, s.course_depth, s.taper, failures))
    if failures:
        sys.exit(1)


main()
