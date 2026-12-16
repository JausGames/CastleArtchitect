"""Generate the bevelled wall detail pieces of story 044 and export them as FBX.

Run headless with Blender 4.5, one command regenerates every piece:

    blender -b -P tools/asset-pipeline/blender/wall_details.py -- --out Assets/Art/Buildings/Wall

Settings (all optional): --bevel (crenels, door and flares), --frame-bevel (door frame), --step-bevel (steps and landings) and
--ledge (flare ledge depth), in world units, and
--segments (facets of one bevel). Every piece has a bevel, so changing a bevel setting changes each piece that uses it.

Piece space (the same as DualWallDetailSet.cs). The game stretches a piece between its bevels, so a piece is modelled on a cage:
planes at the whole numbers 0, 1, 2... on each axis. The game moves each plane to where the detail needs it; a vertex keeps its
distance to its nearest plane, which is in world units. So a bevel is modelled at its real size and stays that size, and the size
of the piece between the planes means nothing. y is up. Faces are shaded smooth across a bevel and flat elsewhere, through the
normals, which the game keeps.

To add a piece: write a function that returns (vertices, normals, triangles), add a line to PIECES, and add its name and cage to
WallDetail in DualWallDetailSet.cs. Pieces that stand against a face (door frame, door) are modelled as an upright prism and turned
by standing(), so their front is +z.
"""
import argparse
import hashlib
import math
import os
import sys

EPS = 1e-6


def make_parser():
    """The settings; tower_pieces.py reads the flare's --bevel and --ledge defaults from here for the foot of a tower."""
    p = argparse.ArgumentParser()
    p.add_argument("--out", default="Assets/Art/Buildings/Wall")
    p.add_argument("--bevel", type=float, default=0.025, help="bevel radius of crenels, door frame and door, world units")
    p.add_argument("--frame-bevel", type=float, default=0.012, help="bevel radius of the tower door frame, world units")
    p.add_argument("--ledge", type=float, default=0.04, help="depth of the ledge on top of a flare, from the wall face, world units")
    p.add_argument("--step-bevel", type=float, default=0.015, help="bevel radius of stair steps and landings, world units")
    p.add_argument("--segments", type=int, default=1, help="facets of one bevel; the normals round it, so 1 already reads as round")
    return p


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return make_parser().parse_args(argv)


def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


class Mesh:
    """Triangles with one normal per vertex; each triangle is wound so that cross(b - a, c - a) points along its normals."""

    def __init__(self):
        self.verts, self.normals, self.index, self.tris = [], [], {}, []

    def vid(self, vertex):
        key = tuple(round(c / EPS) for part in vertex for c in part)
        if key not in self.index:
            self.index[key] = len(self.verts)
            self.verts.append(vertex[0])
            self.normals.append(vertex[1])
        return self.index[key]

    def tri(self, a, b, c):
        n = cross(sub(b[0], a[0]), sub(c[0], a[0]))
        if dot(n, n) < 1e-16:
            return
        if dot(n, a[1]) + dot(n, b[1]) + dot(n, c[1]) < 0:
            b, c = c, b
        self.tris.append((self.vid(a), self.vid(b), self.vid(c)))

    def quad(self, a, b, c, d):
        self.tri(a, b, c)
        self.tri(a, c, d)


def triangulate(points):
    """Ear clipping of a simple polygon of (x, z) points, either way round: a list of index triples."""
    def area2(a, b, c): return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    def inside(p, a, b, c): return area2(a, b, p) >= -EPS and area2(b, c, p) >= -EPS and area2(c, a, p) >= -EPS

    left, tris = list(range(len(points))), []
    if sum(points[i - 1][0] * points[i][1] - points[i][0] * points[i - 1][1] for i in range(len(points))) < 0:
        left.reverse()  # clockwise: walk it the other way round; Mesh.tri winds each triangle by its normals
    while len(left) > 3:
        for k in range(len(left)):
            i0, i1, i2 = left[k - 1], left[k], left[(k + 1) % len(left)]
            area = area2(points[i0], points[i1], points[i2])
            if area < -EPS or (area > EPS and any(inside(points[j], points[i0], points[i1], points[i2])
                                                   for j in left if j not in (i0, i1, i2))):
                continue
            if area > EPS:
                tris.append((i0, i1, i2))
            left.pop(k)
            break
        else:
            raise SystemExit("cannot triangulate %s" % (points,))
    return tris + [tuple(left)]


def bevelled_prism(mesh, outline, b, n, bevelled=None, rounded=None, foot_cap=False, open_sides=()):
    """An upright prism on `outline` (counter-clockwise (x, z) cage points, sides along the axes), from y = 0 to the plane y = 1.

    bevelled[i]: whether the top edge of side i (outline[i] to outline[i + 1]) is bevelled (default all). rounded[i]: whether an
    outward corner whose two sides are bevelled also gets an upright bevel (default all); other corners stay sharp, the top
    bevels meeting in a mitre. foot_cap closes the foot; otherwise it is open and stands in the wall. open_sides: sides whose
    flat face is left out (the bevel of a bevelled one stays), where the piece rests on or against something.
    """
    count = len(outline)
    bevelled = bevelled or [True] * count

    def direction(i):
        a, c = outline[i % count], outline[(i + 1) % count]
        length = math.hypot(c[0] - a[0], c[1] - a[1])
        return ((c[0] - a[0]) / length, (c[1] - a[1]) / length)

    convex = [direction(i - 1)[0] * direction(i)[1] - direction(i - 1)[1] * direction(i)[0] > 0 for i in range(count)]
    rounds = [convex[i] and (rounded is None or rounded[i]) and bevelled[i - 1] and bevelled[i] for i in range(count)]

    def corner(i, k):
        """The vertices of corner i on bevel row k (0: foot of the top bevel, n: flat top), from the side before it to the side after it."""
        before, after = direction(i - 1), direction(i)
        out0, out1 = (before[1], -before[0]), (after[1], -after[0])  # outward directions of the two sides
        tilt = math.radians(90.0 * k / n)
        inset, y, flat, up = b * (1.0 - math.cos(tilt)), 1.0 - b + b * math.sin(tilt), math.cos(tilt), math.sin(tilt)
        x, z = outline[i]
        if not rounds[i]:  # a sharp corner: one position, a normal for each side
            in0, in1 = (inset if bevelled[i - 1] else 0.0), (inset if bevelled[i] else 0.0)
            p = (x - in0 * out0[0] - in1 * out1[0], y, z - in0 * out0[1] - in1 * out1[1])
            return [(p, (o[0] * flat, up, o[1] * flat) if bev else (o[0], 0.0, o[1])) for o, bev in ((out0, bevelled[i - 1]), (out1, bevelled[i]))]
        points = []
        for j in range(n - k + 1):
            turn = math.radians(90.0 * j / (n - k)) if k < n else 0.0
            o = (out0[0] * math.cos(turn) + out1[0] * math.sin(turn), out0[1] * math.cos(turn) + out1[1] * math.sin(turn))
            points.append(((x - b * (out0[0] + out1[0]) + b * flat * o[0], y, z - b * (out0[1] + out1[1]) + b * flat * o[1]),
                           (o[0] * flat, up, o[1] * flat)))
        return points

    def foot(vertex): return ((vertex[0][0], 0.0, vertex[0][2]), vertex[1])

    rows = [[corner(i, k) for i in range(count)] for k in range(n + 1)]
    for i in range(count):
        following = (i + 1) % count
        side = [] if i in open_sides else [(rows[0][i][-1], rows[0][following][0])]
        for a, c in side + (list(zip(rows[0][i], rows[0][i][1:])) if rounds[i] else []):
            mesh.quad(foot(a), foot(c), c, a)
        for lower, upper in zip(rows, rows[1:]):
            if i not in open_sides or bevelled[i]:
                mesh.quad(lower[i][-1], lower[following][0], upper[following][0], upper[i][-1])
            if not rounds[i]:
                continue
            wide, narrow = lower[i], upper[i]
            for j in range(len(narrow)):
                mesh.tri(wide[j], wide[j + 1], narrow[j])
            for j in range(len(narrow) - 1):
                mesh.tri(wide[j + 1], narrow[j + 1], narrow[j])
    # The flat top: a fan from the inward corner when there is at most one (it sees every other corner), else ear clipping.
    top = [(points[0][0], (0.0, 1.0, 0.0)) for points in rows[n]]
    if convex.count(False) <= 1:
        start = convex.index(False) if False in convex else 0
        top = top[start:] + top[:start]
        for a, c in zip(top[1:], top[2:]):
            mesh.tri(top[0], a, c)
    else:
        for t in triangulate([(v[0][0], v[0][2]) for v in top]):
            mesh.tri(*[top[i] for i in t])
    if foot_cap:
        ring = [((v[0][0], 0.0, v[0][2]), (0.0, -1.0, 0.0)) for i in range(count) for v in (rows[0][i] if rounds[i] else rows[0][i][:1])]
        for t in triangulate([(v[0][0], v[0][2]) for v in ring]):
            mesh.tri(*[ring[i] for i in t])
    return mesh


def standing(mesh):
    """The prism's mesh turned so that its outline stands upright: outline (x, z) becomes (x, y) and the prism's height runs along z.
    The front (prism top) faces +z, the outline side on z = 0 rests on the ground y = 0."""
    turn = lambda v: (v[0], v[2], v[1])
    return [turn(v) for v in mesh.verts], [turn(v) for v in mesh.normals], [(t[0], t[2], t[1]) for t in mesh.tris]


def moulded_block(outline, s):
    """A crenel-like block: every top edge and every upright outward edge bevelled, the foot open; it stands in the wall."""
    mesh = bevelled_prism(Mesh(), outline, s.bevel, s.segments)
    return mesh.verts, mesh.normals, mesh.tris


def crenel(s):
    """x runs along the wall, z from the outer face (0) to the inner face (1)."""
    return moulded_block([(0, 0), (1, 0), (1, 1), (0, 1)], s)


def crenel_corner(s):
    """Two legs along the axes from an outer corner at (0, 0): outer faces on 0, inner faces on 1, leg ends on 2."""
    return moulded_block([(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2)], s)


def stair_step(s):
    """One step: x from its front (0, where it is climbed) to its back (1), z across the stair, y from its foot to its tread.
    The nosing and the two outer top edges are bevelled; upright edges stay sharp, so the sides of a flight show no joints; closed."""
    mesh = bevelled_prism(Mesh(), [(0, 0), (1, 0), (1, 1), (0, 1)], s.step_bevel, s.segments,
                          bevelled=[True, False, True, True], rounded=[False] * 4, foot_cap=True)
    return mesh.verts, mesh.normals, mesh.tris


def stair_landing(s):
    """A landing: x from the flight (0) to its far end (1), z across, y up. Every top edge bevelled, upright edges sharp, closed."""
    mesh = bevelled_prism(Mesh(), [(0, 0), (1, 0), (1, 1), (0, 1)], s.step_bevel, s.segments, rounded=[False] * 4, foot_cap=True)
    return mesh.verts, mesh.normals, mesh.tris


def door_frame(s):
    """The stone frame of a tower door: x along the tower face (planes 0 and 3 outside, 1 and 2 at the opening), y from the walkway
    (0) to the top of the opening (1) and of the frame (2), z from inside the tower (0) to the front (1). The front edges are
    bevelled, the outer top corners rounded; the feet stand open on the walkway."""
    outline = [(0, 0), (1, 0), (1, 1), (2, 1), (2, 0), (3, 0), (3, 2), (0, 2)]
    mesh = bevelled_prism(Mesh(), outline, s.frame_bevel, s.segments, bevelled=[False, True, True, True, False, True, True, True],
                          rounded=[False] * 6 + [True, True], foot_cap=True, open_sides=(0, 4))
    return standing(mesh)


def door(s):
    """The timber door: three planks side by side between the x planes 0 to 3, y from the walkway (0) to the top (1), z from the
    back (0) to the front (1). Each plank's front edges are bevelled, so a groove runs between planks; the foot is open."""
    mesh = Mesh()
    for j in range(DOOR_PLANKS):
        inner = tuple(side for side, inside in ((1, j < DOOR_PLANKS - 1), (3, j > 0)) if inside)
        bevelled_prism(mesh, [(j, 0), (j + 1, 0), (j + 1, 1), (j, 1)], s.bevel, s.segments, bevelled=[False, True, True, True],
                       rounded=[False] * 4, foot_cap=True, open_sides=(0,) + inner)
    return standing(mesh)


def flare_profile(s):
    """The flare across the wall as (d, y, normal of the edge to the next point): d from the wall face (plane 0) to the foot line
    (plane 1), y from the ground (0) to the top of the ledge (1); small values next to a plane are world-unit offsets from it.
    A flat ledge, its rounded front (one facet; its two ends share their normals with the faces beside them, so the game's
    recalculated normals round it), the slope to a sharp foot, the open ground, and the back against the wall."""
    b, ledge = s.bevel, s.ledge
    foot, top = (1.0, 0.0), (ledge, 1.0 - b)
    run = math.hypot(foot[0] - top[0], foot[1] - top[1])
    slope = ((top[1] - foot[1]) / run, (foot[0] - top[0]) / run)  # outward: away from the wall and up
    return [((0.0, 1.0), (0.0, 1.0)), ((ledge - b, 1.0), None), (top, slope), (foot, (0.0, -1.0)), ((0.0, 0.0), (-1.0, 0.0))]


def flare_edge_normals(profile):
    """The normal of each profile point on the face from it to the next point, and on the face from the previous one."""
    after = []
    for i, (point, normal) in enumerate(profile):
        if normal is None:  # the ledge round: up at its start, the slope's at its end
            normal = profile[i + 1][1]
        after.append(normal)
    before = [after[i - 1] if profile[i - 1][1] is not None else (0.0, 1.0) for i in range(len(profile))]
    return before, after


def bevel_size(d, s):
    """How far the corner bevel cuts in at a profile point: the bevel, or less where the point is closer than that to the wall."""
    return s.bevel if d > 0.5 else min(s.bevel, d)


def flare_run(s, finished):
    """A flared side: x along the wall face from the edge midpoint (0) to the quad centre (1), z = d, y up. With `finished` the end at
    x = 1 has the corner bevel down its outer edge (a flare that stops there); otherwise both ends are flat and closed."""
    profile = flare_profile(s)
    before, after = flare_edge_normals(profile)
    mesh, count = Mesh(), len(profile)
    v = lambda x, d, y, n: ((x, y, d), n if len(n) == 3 else (0.0, n[1], n[0]))  # a profile normal is (d, y); a piece normal (x, y, z)
    for i in range(count):
        j = (i + 1) % count
        (d0, y0), (d1, y1) = profile[i][0], profile[j][0]
        if y0 < EPS and y1 < EPS:
            continue  # the ground stays open
        n0, n1 = after[i], before[j] if profile[i][1] is None else after[i]
        s0, s1 = (bevel_size(d0, s), bevel_size(d1, s)) if finished else (0.0, 0.0)
        mesh.quad(v(0.0, d0, y0, n0), v(0.0, d1, y1, n1), v(1.0 - s1, d1, y1, n1), v(1.0 - s0, d0, y0, n0))
        if finished and (s0 > 0.0 or s1 > 0.0):  # the corner bevel, from this face round to the end face
            end = (1.0, 0.0, 0.0)
            mesh.quad(v(1.0 - s0, d0, y0, n0), v(1.0 - s1, d1, y1, n1), v(1.0, d1 - s1, y1, end), v(1.0, d0 - s0, y0, end))
    for x, sign in ((0.0, -1.0), (1.0, 1.0)):
        ring = [v(x, d - (bevel_size(d, s) if finished and x > 0.5 else 0.0), y, (sign, 0.0, 0.0)) for (d, y), _ in profile]
        for t in triangulate([(p[0][2], p[0][1]) for p in ring]):
            mesh.tri(*[ring[k] for k in t])
    return mesh.verts, mesh.normals, mesh.tris


def flare_side(s): return flare_run(s, False)


def flare_end(s): return flare_run(s, True)


def flare_corner(s):
    """The outer corner of a flare: the profile turned round the wall's corner, with the corner bevel running down the ridge. x is d
    of the next side's flare (plane 0 through the corner, 1 at its foot), z the same for the previous side; both sides abut it."""
    profile = flare_profile(s)
    before, after = flare_edge_normals(profile)
    mesh, count = Mesh(), len(profile)
    for i in range(count):
        j = (i + 1) % count
        (d0, y0), (d1, y1) = profile[i][0], profile[j][0]
        if (y0 < EPS and y1 < EPS) or (d0 < EPS and d1 < EPS):
            continue  # open ground; the back folds into the line of the wall's corner
        n0, n1 = after[i], before[j] if profile[i][1] is None else after[i]
        s0, s1 = bevel_size(d0, s), bevel_size(d1, s)
        nx = lambda n: (n[0], n[1], 0.0)
        nz = lambda n: (0.0, n[1], n[0])
        a0, a1 = ((d0, y0, d0 - s0), nx(n0)), ((d1, y1, d1 - s1), nx(n1))
        b0, b1 = ((d0 - s0, y0, d0), nz(n0)), ((d1 - s1, y1, d1), nz(n1))
        mesh.quad(((d0, y0, 0.0), nx(n0)), ((d1, y1, 0.0), nx(n1)), a1, a0)
        mesh.quad(a0, a1, b1, b0)
        mesh.quad(b0, b1, ((0.0, y1, d1), nz(n1)), ((0.0, y0, d0), nz(n0)))
    for ring in ([((d, y, 0.0), (0.0, 0.0, -1.0)) for (d, y), _ in profile], [((0.0, y, d), (-1.0, 0.0, 0.0)) for (d, y), _ in profile]):
        for t in triangulate([(p[0][0] + p[0][2], p[0][1]) for p in ring]):
            mesh.tri(*[ring[k] for k in t])
    return mesh.verts, mesh.normals, mesh.tris


DOOR_PLANKS = 3  # also the cage of WallDetail.Door in DualWallDetailSet.cs: DOOR_PLANKS + 1 planes along x

# File name, generator, most triangles allowed (story 044 AC-6).
PIECES = [
    ("WallDetailCrenel", crenel, 64),
    ("WallDetailCrenelCorner", crenel_corner, 64),
    ("WallDetailStep", stair_step, 200),
    ("WallDetailLanding", stair_landing, 200),
    ("WallDetailDoorFrame", door_frame, 200),
    ("WallDetailDoor", door, 200),
    ("WallDetailFlareSide", flare_side, 200),
    ("WallDetailFlareEnd", flare_end, 200),
    ("WallDetailFlareCorner", flare_corner, 200),
]
MOST_PIECES = 20  # story 044: above this, stop and ask the owner


def check_piece(verts, tris):
    """Closed everywhere but on the foot plane y = 0, and no edge used twice in one direction; returns an error or None."""
    weld = {}
    ids = [weld.setdefault(tuple(round(c / EPS) for c in v), i) for i, v in enumerate(verts)]
    directed = set()
    for t in tris:
        for e in range(3):
            edge = (ids[t[e]], ids[t[(e + 1) % 3]])
            if edge in directed:
                return "edge used twice in one direction"
            directed.add(edge)
    for a, b in directed:
        if (b, a) not in directed and (verts[a][1] > EPS or verts[b][1] > EPS):
            return "open edge %s - %s" % (verts[a], verts[b])
    return None


def main():
    s = parse_args()
    if not all(0.0 < value < 0.25 for value in (s.bevel, s.step_bevel, s.frame_bevel, s.ledge)):
        raise SystemExit("--bevel, --step-bevel, --frame-bevel and --ledge must be between 0 and 0.25: a vertex has to stay near its cage plane")
    if s.ledge <= s.bevel:
        raise SystemExit("--ledge must be deeper than --bevel, which rounds its front")
    if len(PIECES) > MOST_PIECES:
        raise SystemExit("%d pieces, more than the %d the story allows: ask the owner" % (len(PIECES), MOST_PIECES))
    import bpy
    os.makedirs(s.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    failures, most = 0, 0
    for name, build, budget in PIECES:
        verts, normals, tris = build(s)
        most = max(most, len(tris))
        error = check_piece(verts, tris) or ("%d triangles, budget %d" % (len(tris), budget) if len(tris) > budget else None)
        if error:
            failures += 1
            print("PIECE INVALID %s: %s" % (name, error))
        # Blender's axes are (-x, -z, y) of the piece's, and the handedness change reverses the winding, as in wall_modules.py.
        conv = lambda p: (-p[0], -p[2], p[1])
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([conv(v) for v in verts], [], [(t[0], t[2], t[1]) for t in tris])
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        mesh.normals_split_custom_set_from_vertices([conv(v) for v in normals])
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(s.out, name + ".fbx"), use_selection=True, object_types={"MESH"},
            global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
            axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF",
            add_leaf_bones=False, use_mesh_modifiers=False)
        bpy.data.objects.remove(obj)
        bpy.data.meshes.remove(mesh)
        digest = hashlib.sha1(repr(([tuple(round(c, 6) for c in v) for v in verts], tris)).encode()).hexdigest()[:12]
        print("%s: %d vertices, %d triangles, geometry %s" % (name, len(verts), len(tris), digest))
    print("EXPORTED %d pieces to %s (bevel %.4f, step bevel %.4f, segments %d, most triangles %d); %d invalid" %
          (len(PIECES), s.out, s.bevel, s.step_bevel, s.segments, most, failures))
    if failures:
        sys.exit(1)


if __name__ == "__main__":
    main()
