"""Generate the bevelled wall pieces of stories 042 and 043 (slice 1: stacks on the ground) and export them as FBX.

Run headless, one command regenerates every piece:

    blender -b -P tools/asset-pipeline/blender/wall_modules.py -- --out Assets/Art/Buildings/Wall

Settings (world units, all optional): --bevel, --course-depth, --groove-width, --taper, --groove-taper, --corner-taper,
--segments, --quarter-width, --level-height, --pieces. Changing --bevel or --course-depth changes every piece that has one.
The pieces to write are listed in --pieces (default wall_pieces.txt beside this script, one "Top 0x1A2B" or "Bottom 0x00A2" per
line), which the Unity importer writes from WallPieceSelector.RequiredSlots (menu Castle Architect/Dual Grid/Export Wall Piece List).

Piece space (the same as DualWallModuleSet.cs): a wall quarter is the unit box. x runs from the quarter's corner toward the
next edge midpoint, z toward the previous one, y is one level. A piece is a half (bottom: y 0..0.5, top: y 0.5..1). It is open
on the quad-edge planes x = 0 and z = 0, on x = 1 when no wall stands there (NEXT unset), on z = 1 likewise (PREVIOUS unset),
and on the cut plane y = 0.5. Underside and roof are flat and closed. One groove is centred on y = 0.5, so both halves meet in the groove bottom.

A piece code (15 bits, the names and values of DualWallModuleSet.cs). Each half has its own code:
    1 NEXT  2 PREVIOUS  4 CORNER (vertical corner bevel)
    8 NEXT_EDGE  16 NEXT_CENTRE  32 PREVIOUS_EDGE  64 PREVIOUS_CENTRE      course grooves run to that plane (unset: taper to sharp)
    128 NEXT_EDGE_END  256 NEXT_CENTRE_END  512 PREVIOUS_EDGE_END  1024 PREVIOUS_CENTRE_END   the end feature runs to that plane
    2048 COVERED  a block lies above (top) or below (bottom): no roof or underside, open on the joint plane (y = 1 top, y = 0 bottom)
    4096 NEXT_FEATURE  8192 PREVIOUS_FEATURE  the face has the half's end feature: roof bevel (uncovered top) or joint groove half (covered)
    16384 CORNER_END  the corner bevel runs to the roof, underside or joint plane (unset: it tapers to sharp over --corner-taper)
Mirrored pieces (NEXT only vs PREVIOUS only) are generated here, never flipped at runtime.
"""
import argparse
import hashlib
import json
import math
import os
import sys

NEXT, PREVIOUS, CORNER, NEXT_EDGE, NEXT_CENTRE, PREVIOUS_EDGE, PREVIOUS_CENTRE = 1, 2, 4, 8, 16, 32, 64
NEXT_EDGE_END, NEXT_CENTRE_END, PREVIOUS_EDGE_END, PREVIOUS_CENTRE_END = 128, 256, 512, 1024
COVERED, NEXT_FEATURE, PREVIOUS_FEATURE, CORNER_END = 2048, 4096, 8192, 16384
CODE_COUNT = 1 << 15
TRIANGLE_BUDGET = 200  # DualWallModuleSet._triangleBudget
EPS = 1e-6

with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "groove.json"), encoding="utf-8") as _groove_file:
    GROOVE = json.load(_groove_file)


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    p = argparse.ArgumentParser()
    p.add_argument("--out", default="Assets/Art/Buildings/Wall")
    p.add_argument("--bevel", type=float, default=0.05, help="bevel radius, world units (art bible 8.4)")
    p.add_argument("--course-depth", type=float, default=GROOVE["course_depth"], help="depth of the course-line groove, world units (default: groove.json)")
    p.add_argument("--groove-width", type=float, default=GROOVE["groove_width"], help="total width of the groove, world units (default: groove.json)")
    p.add_argument("--taper", type=float, default=0.12, help="length over which a bevel tapers to sharp, world units")
    p.add_argument("--groove-taper", type=float, default=0.04, help="length over which the groove ramps in at a tapered end, world units")
    p.add_argument("--corner-taper", type=float, default=0.12, help="height over which a corner bevel tapers to sharp where it does not continue, world units")
    p.add_argument("--pieces", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "wall_pieces.txt"), help="list of the pieces to write")
    p.add_argument("--segments", type=int, default=2, help="facets of one bevel")
    p.add_argument("--quarter-width", type=float, default=0.5, help="reference world width of a quarter")
    p.add_argument("--level-height", type=float, default=0.36, help="reference world height of one level")
    p.add_argument("--flip-winding", type=int, default=1, help="1: reverse winding for the Blender to Unity handedness change")
    p.add_argument("--mirror-axes", type=int, default=1, help="1: write Blender coords (-x, -z, y)")
    return p.parse_args(argv)


def is_valid_code(code):
    """Mirror of DualWallModuleSet.IsValidCode."""
    n, p = bool(code & NEXT), bool(code & PREVIOUS)
    if code & CORNER and not (n and p):
        return False
    if code & CORNER_END and not code & CORNER:
        return False
    next_bits = NEXT_EDGE | NEXT_CENTRE | NEXT_EDGE_END | NEXT_CENTRE_END | NEXT_FEATURE
    prev_bits = PREVIOUS_EDGE | PREVIOUS_CENTRE | PREVIOUS_EDGE_END | PREVIOUS_CENTRE_END | PREVIOUS_FEATURE
    if not n and code & next_bits:
        return False
    if not p and code & prev_bits:
        return False
    if n and p and (code & (NEXT_CENTRE | PREVIOUS_CENTRE)) != (NEXT_CENTRE | PREVIOUS_CENTRE):
        return False
    for course, end, feature in ((NEXT_EDGE, NEXT_EDGE_END, NEXT_FEATURE), (NEXT_CENTRE, NEXT_CENTRE_END, NEXT_FEATURE),
                                 (PREVIOUS_EDGE, PREVIOUS_EDGE_END, PREVIOUS_FEATURE), (PREVIOUS_CENTRE, PREVIOUS_CENTRE_END, PREVIOUS_FEATURE)):
        if code & end and not (code & course and code & feature):
            return False
    return True


def read_pieces(path):
    """Parse the piece list: (top, code) pairs."""
    out = []
    with open(path) as f:
        for line in f:
            if line.strip():
                half, value = line.split()
                out.append((half == "Top", int(value, 16)))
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
    """Return (vertices, triangles) of one half piece in piece space (see build_piece_tagged)."""
    verts, tris, _ = build_piece_tagged(code, top, s)
    return verts, tris


def build_piece_tagged(code, top, s):
    """Return (vertices, triangles, groove) of one half piece in piece space.

    groove[i] = (dx, dz) is the piece-space groove inset of vertex i: where the vertex would stand without any groove, minus where
    it stands (x and z only). It is (0, 0) on every vertex that no groove moves. The importer's runtime uses it to give the groove one
    fixed world depth on every cell, whatever the cell's size or warp (story 048 rework 4h).

    Every column of a face carries the same rows (the union of the half's feature rows), so pieces that meet on a plane have the
    same vertices there. A feature is a depth added to a row's inset: the course groove (centred on y = 0.5), the roof bevel or
    joint groove at the top, the joint groove at the bottom. Each feature is scaled by an intensity that ramps from 0 at a tapered
    end to 1, so a tapered end is flat on its plane.
    """
    w, h = s.quarter_width, s.level_height
    bx, by = s.bevel / w, s.bevel / h          # bevel in module units across and up
    vc = bx                                    # vertical corner bevel
    depth = s.course_depth / w
    hg = s.groove_width / h * 0.5
    taper = s.taper / w
    g = s.groove_taper / w
    ty = s.corner_taper / h
    covered = bool(code & COVERED)
    nxt, prv = bool(code & NEXT), bool(code & PREVIOUS)
    join = nxt and prv
    if top and 0.5 + hg >= 1.0 - by:
        raise SystemExit("groove runs into the bevel: reduce --groove-width or --bevel")
    if ty > 0.5:
        raise SystemExit("--corner-taper is longer than half a level")

    bevel_pts = []
    for k in range(s.segments + 1):
        th = math.radians(90.0 * (1.0 - k / s.segments))
        bevel_pts.append((1.0 - by * (1.0 - math.cos(th)), bx * (1.0 - math.sin(th))))

    def bevel_inset(y):
        if y <= bevel_pts[0][0]:
            return 0.0
        for (y0, d0), (y1, d1) in zip(bevel_pts, bevel_pts[1:]):
            if y <= y1 + 1e-12:
                return d0 + (d1 - d0) * (y - y0) / (y1 - y0)
        return bevel_pts[-1][1]

    if top:
        rows = {0.5, 0.5 + hg, 1.0 - ty, 1.0 - hg, 1.0} | {p[0] for p in bevel_pts}
    else:
        rows = {0.0, hg, ty, 0.5 - hg, 0.5} | {1.0 - p[0] for p in bevel_pts}
    rows = sorted({round(r, 9) for r in rows})

    def inset(y, m, e, kind):
        """Depth of a face at row y; m: course groove intensity, e: end feature intensity, kind: 'bevel', 'groove' or None."""
        d = m * depth * max(0.0, 1.0 - abs(y - 0.5) / hg)
        if kind == "bevel":
            d += e * bevel_inset(y if top else 1.0 - y)  # the underside bevel mirrors the roof bevel
        elif kind == "groove":
            d += e * depth * max(0.0, 1.0 - ((1.0 - y) if top else y) / hg)
        return d

    kinds = {}
    for name, bit in (("N", NEXT_FEATURE), ("P", PREVIOUS_FEATURE)):
        kinds[name] = None if not code & bit else ("groove" if covered else "bevel")

    def corner_factor(y):
        if code & CORNER_END:
            return 1.0
        return max(0.0, min(1.0, ((1.0 - y) if top else y) / ty))

    def ramp(d, continues, bevel=False):
        if continues:
            return 1.0
        if bevel:
            return max(0.0, min(1.0, (d - g) / (taper - g)))
        return max(0.0, min(1.0, d / g))

    def face_columns(face):
        """Columns of one face along t in [0, 1] (t = z for the next wall, 1 - x for the previous one)."""
        if face == "N":
            m0, m1, e0, e1, kind = code & NEXT_EDGE, code & NEXT_CENTRE, code & NEXT_EDGE_END, code & NEXT_CENTRE_END, kinds["N"]
        else:
            m0, m1, e0, e1, kind = code & PREVIOUS_CENTRE, code & PREVIOUS_EDGE, code & PREVIOUS_CENTRE_END, code & PREVIOUS_EDGE_END, kinds["P"]
        cut0 = not m0 or (kind and not e0)
        cut1 = not m1 or (kind and not e1)
        start, end = 0.0, 1.0
        ts = {0.0, 1.0}
        # House sources retain these columns for the same piece's selective cap-end deformation in Unity.
        # Unset for the wall pipeline: its topology and exported coordinates remain unchanged.
        if getattr(s, "preserve_feature_columns", False):
            ts |= {g, taper, 1.0 - taper, 1.0 - g}
        if cut0:
            ts |= {start, start + g, start + taper}
        if cut1:
            ts |= {end, end - g, end - taper}
        out = []
        for t in sorted(ts):
            bev = kind == "bevel"
            d0, d1 = max(t - start, 0.0), max(end - t, 0.0)
            m = min(ramp(d0, bool(m0)), ramp(d1, bool(m1)))
            e = min(ramp(d0, bool(e0), bev), ramp(d1, bool(e1), bev)) if kind else 0.0
            out.append((t, m, e))
        return out, kind

    def plain(face, t, m, e, kind):
        return [((1.0 - inset(y, m, e, kind), y, t) if face == "N" else (t_to_x(t), y, 1.0 - inset(y, m, e, kind))) for y in rows]

    def t_to_x(t):
        return 1.0 - t

    def corner_columns():
        n_col, p_col = [], []
        for y in rows:
            # An end feature that tapers short of the join has the intensity of a column the corner bevel's distance from its plane.
            c = vc * corner_factor(y) if code & CORNER else 0.0
            dn = inset(y, 1.0, 1.0 if code & NEXT_CENTRE_END else ramp(c, False, kinds["N"] == "bevel"), kinds["N"])
            dp = inset(y, 1.0, 1.0 if code & PREVIOUS_CENTRE_END else ramp(c, False, kinds["P"] == "bevel"), kinds["P"])
            e = max(0.0, c - (2.0 - math.sqrt(2.0)) * (dn + dp) * 0.5)
            n_col.append((1.0 - dn, y, 1.0 - dp - e))
            p_col.append((1.0 - dn - e, y, 1.0 - dp))
        return n_col, p_col

    def make_path():
        # The path: columns (lists of points by row) with the outward direction of the strip that follows each.
        path = []   # (column, hint of the strip from the previous column)
        if join:
            n_corner, p_corner = corner_columns()
        if nxt:
            cols, kind = face_columns("N")
            for idx, (t, m, e) in enumerate(cols):
                col = n_corner if (join and idx == len(cols) - 1) else plain("N", t, m, e, kind)
                if join and col is not n_corner:  # a column the corner bevel has moved past folds onto the corner column
                    col = [(c[0], c[1], min(c[2], n_corner[i][2])) for i, c in enumerate(col)]
                path.append((col, (1.0, 0.0)))
        if prv:
            cols, kind = face_columns("P")
            for idx, (t, m, e) in enumerate(cols):
                if join and idx == 0:
                    path.append((p_corner, (math.sqrt(0.5), math.sqrt(0.5))))
                else:
                    col = plain("P", t, m, e, kind)
                    if join:
                        col = [(min(c[0], p_corner[i][0]), c[1], c[2]) for i, c in enumerate(col)]
                    path.append((col, (0.0, 1.0)))
        return path

    path = make_path()
    depth_grooved = depth
    depth = 0.0   # the same path without any groove: where each vertex would stand
    path_plain = make_path()
    depth = depth_grooved

    mesh = Mesh()
    for (ca, _), (cb, hint) in zip(path, path[1:]):
        for i in range(len(rows) - 1):
            a0, a1, b0, b1 = ca[i], ca[i + 1], cb[i], cb[i + 1]
            mesh.tri(a0, a1, b1, (hint[0], 0.0, hint[1]))
            mesh.tri(a0, b1, b0, (hint[0], 0.0, hint[1]))

    # Roof (uncovered top) or underside (bottom standing on the ground): the footprint polygon at that height.
    if (top and not covered) or (not top and not covered):
        r = len(rows) - 1 if top else 0
        flat = [(col[r][0], col[r][2]) for col, _ in path]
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
    # The groove tag of every vertex: ungrooved position minus grooved position, in x and z. Points weld by position as in Mesh.vid.
    tag_of = {}
    for (col, _), (col0, _) in zip(path, path_plain):
        for p, p0 in zip(col, col0):
            d = (p0[0] - p[0], p0[2] - p[2])
            if abs(d[0]) > EPS or abs(d[1]) > EPS:
                tag_of[(round(p[0] / EPS), round(p[1] / EPS), round(p[2] / EPS))] = d
    groove = [tag_of.get((round(v[0] / EPS), round(v[1] / EPS), round(v[2] / EPS)), (0.0, 0.0)) for v in mesh.verts]
    return mesh.verts, mesh.tris, groove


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
    nxt, prv, covered = code & NEXT, code & PREVIOUS, code & COVERED
    joint = 1.0 if top else 0.0
    for edge, count in uses.items():
        if count != 1:
            continue
        p, q = (verts[i] for i in edge)
        on = lambda k, v: abs(p[k] - v) < 1e-5 and abs(q[k] - v) < 1e-5
        if on(0, 0) or on(2, 0) or on(1, 0.5) or (not nxt and on(0, 1)) or (not prv and on(2, 1)) or (covered and on(1, joint)):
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
    most = 0
    for top, code in read_pieces(s.pieces):
        if not is_valid_code(code):
            raise SystemExit("piece list holds an invalid code %04X" % code)
        if True:
            verts, tris, groove = build_piece_tagged(code, top, s)
            most = max(most, len(tris))
            if len(tris) > TRIANGLE_BUDGET:
                failures += 1
                print("PIECE OVER BUDGET %04X: %d triangles" % (code, len(tris)))
            name = "WallPiece%s_%04X" % ("Top" if top else "Bottom", code)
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
            uv = mesh.uv_layers.new(name="Groove")  # the groove tag: (dx, dz) per vertex, read back by DualCellMeshBuilder
            for loop in mesh.loops:
                uv.data[loop.index].uv = groove[loop.vertex_index]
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
    print("EXPORTED %d pieces to %s (bevel %.4f, course depth %.4f, taper %.4f, most triangles %d); %d invalid" %
          (count, s.out, s.bevel, s.course_depth, s.taper, most, failures))
    if failures:
        sys.exit(1)


main()
