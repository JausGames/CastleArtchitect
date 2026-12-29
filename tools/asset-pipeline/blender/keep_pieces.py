"""Generate the square keep pieces of story 049 and export them as FBX.

Run headless with Blender (4.5, or 3.0 on the second PC), one command regenerates every piece:

    blender -b -P tools/asset-pipeline/blender/keep_pieces.py -- --out Assets/Art/Buildings/Keep

Settings (world units, all optional): --bevel (the top edge of a storey, where the next storey stands), --segments (facets of that
bevel), --course-depth and --groove-width (the stone courses, as tower_pieces.py), --step-bevel (the foot's two ledges), --turret-bevel
(the corner turrets), --roof-rim, --roof-bevel and --roof-inset (the roof's rim: its height, the bevel of its edge, and how far in from
its edge the roof's slopes start). Every piece has a bevel, so changing a bevel setting changes each piece that uses it.

Piece space (the same as DualKeepPieceSet.cs and the wall details of wall_details.py). A piece is modelled on a cage: planes at the whole
numbers 0, 1... on each axis. The game moves each plane to where the keep needs it; a vertex keeps its distance to its nearest plane, in
world units. So a bevel or a groove keeps its modelled size at every keep size. y is up. Faces are shaded smooth across a bevel and flat
elsewhere, through the normals, which the game keeps.

A storey of the keep is a square body of two halves, as a tower block is: KeepCourse below, with a closed flat foot and half the course
groove on top, and KeepLedge above, with the other half of the groove and a bevelled closed top, the ledge the next, narrower storey stands
on. Their upright corners are sharp: a corner turret covers each. KeepStep is one ledge of the keep's foot, a slab with a flat closed foot
and bevelled top edges and corners; the game stands two of them round the ground storey. KeepTurret is the post at each corner, with its
foot closed and every top and upright edge bevelled. The crenels round the top storey are the walls' own crenel piece. KeepRoof is the
steep four-sided roof inside them: a bevelled rim on a closed flat underside, and four flat slopes up to the tip. Its cage has three planes
across (the tip on the middle one) and two up (the foot and the tip), so the tip stays in the middle and the rim keeps its size.

To add a piece: write a function that returns (vertices, normals, triangles), add a line to PIECES, and add its name and cage to KeepPiece in
DualKeepPieceSet.cs.
"""
import argparse
import hashlib
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import wall_details

EPS = 1e-6
MOST_PIECES = 12  # story 049: above this, stop and ask the owner


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--out", default="Assets/Art/Buildings/Keep")
    p.add_argument("--bevel", type=float, default=0.05, help="bevel radius of a storey's top edge, world units")
    p.add_argument("--segments", type=int, default=2, help="facets of that bevel")
    p.add_argument("--course-depth", type=float, default=0.006, help="depth of the course groove, world units; as tower_pieces.py")
    p.add_argument("--groove-width", type=float, default=0.05, help="total width of a groove, half of it on each half, world units")
    p.add_argument("--step-bevel", type=float, default=0.02, help="bevel radius of the foot's ledges, world units")
    p.add_argument("--turret-bevel", type=float, default=0.02, help="bevel radius of a corner turret's edges, world units")
    p.add_argument("--roof-rim", type=float, default=0.05, help="height of the roof's rim, world units")
    p.add_argument("--roof-bevel", type=float, default=0.02, help="bevel radius of the rim's outer edge, world units")
    p.add_argument("--roof-inset", type=float, default=0.035, help="how far in from the rim's edge the slopes start, world units")
    return p.parse_args(argv)


# The square of a body half: corners counter-clockwise from above (x, z); side i runs from corner i to corner i + 1.
SQUARE = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]


def outward(i):
    """The outward normal (x, z) of side i of SQUARE."""
    (ax, az), (bx, bz) = SQUARE[i], SQUARE[(i + 1) % 4]
    return (bz - az, ax - bx)


def body(strips, closed_foot, closed_top):
    """Carry a profile round the square. A strip is ((inset, y, tilt), (inset, y, tilt)): how far its lower and upper edge lie inside the
    square, their height, and how far their normal leans up from level (radians). The corners are mitred, sharp."""
    mesh = wall_details.Mesh()

    def vertex(i, corner, row):
        """Corner `corner` (i or i + 1) of side i on a profile row: moved in from both sides that meet there."""
        inset, y, tilt = row
        x, z = SQUARE[corner % 4]
        before, after = outward((corner - 1) % 4), outward(corner % 4)
        position = (x - inset * (before[0] + after[0]), y, z - inset * (before[1] + after[1]))
        out = outward(i)
        return position, (out[0] * math.cos(tilt), math.sin(tilt), out[1] * math.cos(tilt))

    for i in range(4):
        for low, high in strips:
            mesh.quad(vertex(i, i, low), vertex(i, i + 1, low), vertex(i, i + 1, high), vertex(i, i, high))
    for closed, row, up in ((closed_foot, strips[0][0], -1.0), (closed_top, strips[-1][1], 1.0)):
        if not closed:
            continue
        ring = [(vertex(i, i, row)[0], (0.0, up, 0.0)) for i in range(4)]
        mesh.tri(ring[0], ring[1], ring[2])
        mesh.tri(ring[0], ring[2], ring[3])
    return mesh.verts, mesh.normals, mesh.tris


def groove_strip(s, top):
    """Half a course groove: its deepest line is on the plane at the top or the foot of the half."""
    half = s.groove_width * 0.5
    tilt = math.atan2(s.course_depth, half)
    if top:
        return [((0.0, 1.0 - half, tilt), (s.course_depth, 1.0, tilt))]
    return [((s.course_depth, 0.0, -tilt), (0.0, half, -tilt))]


def bevel_strips(bevel, segments):
    """The rounded edge between the sides and the closed top."""
    rows = []
    for k in range(segments + 1):
        tilt = math.radians(90.0 * k / segments)
        rows.append((bevel * (1.0 - math.cos(tilt)), 1.0 - bevel + bevel * math.sin(tilt), tilt))
    return list(zip(rows, rows[1:]))


def course(s):
    """The lower half of a storey: a closed flat foot on the ledge below or the ground, half the course groove on top (open)."""
    head = groove_strip(s, True)
    return body([((0.0, 0.0, 0.0), head[0][0][:2] + (0.0,))] + head, True, False)


def ledge(s):
    """The upper half of a storey: the other half of the course groove at its foot (open), a bevelled closed top."""
    foot, head = groove_strip(s, False), bevel_strips(s.bevel, s.segments)
    return body(foot + [(foot[-1][1][:2] + (0.0,), head[0][0][:2] + (0.0,))] + head, False, True)


def step(s):
    """One ledge of the keep's foot: a slab with a sharp closed foot, every top edge and upright corner bevelled."""
    mesh = wall_details.bevelled_prism(wall_details.Mesh(), SQUARE, s.step_bevel, 1, foot_cap=True)
    return mesh.verts, mesh.normals, mesh.tris


def turret(s):
    """A corner turret: a square post with a closed foot, every top edge and upright corner bevelled."""
    mesh = wall_details.bevelled_prism(wall_details.Mesh(), SQUARE, s.turret_bevel, 1, foot_cap=True)
    return mesh.verts, mesh.normals, mesh.tris


def roof(s):
    """The roof: a rim with a sharp flat underside and a bevelled outer edge, and four flat slopes from just inside the rim to the tip. The
    square spans planes 0 to 2 across; the tip stands on plane 1 across and 1 up."""
    mesh = wall_details.Mesh()
    corners = [(0.0, 0.0), (2.0, 0.0), (2.0, 2.0), (0.0, 2.0)]
    sides = [(0.0, -1.0), (1.0, 0.0), (0.0, 1.0), (-1.0, 0.0)]  # outward normal of side i, from corner i to corner i + 1

    def vertex(i, corner, row):
        inset, y, tilt = row
        x, z = corners[corner % 4]
        before, after = sides[(corner - 1) % 4], sides[corner % 4]
        position = (x - inset * (before[0] + after[0]), y, z - inset * (before[1] + after[1]))
        out = sides[i]
        return position, (out[0] * math.cos(tilt), math.sin(tilt), out[1] * math.cos(tilt))

    rim, bevel = s.roof_rim, s.roof_bevel
    rows = [(0.0, 0.0, 0.0), (0.0, rim - bevel, 0.0)]
    for k in range(1, s.segments + 1):
        tilt = math.radians(90.0 * k / s.segments)
        rows.append((bevel * (1.0 - math.cos(tilt)), rim - bevel + bevel * math.sin(tilt), tilt))
    rows.append((s.roof_inset, rim, math.radians(90.0)))
    for i in range(4):
        for low, high in zip(rows, rows[1:]):
            mesh.quad(vertex(i, i, low), vertex(i, i + 1, low), vertex(i, i + 1, high), vertex(i, i, high))
        # The slope: one flat face. Its normal is the face's own here; the game sets it again for the roof's real height and width.
        a, b = vertex(i, i, (s.roof_inset, rim, 0.0))[0], vertex(i, i + 1, (s.roof_inset, rim, 0.0))[0]
        tip = (1.0, 1.0, 1.0)
        n = wall_details.cross(wall_details.sub(b, a), wall_details.sub(tip, a))
        length = math.sqrt(wall_details.dot(n, n))
        n = tuple(c / length for c in n)
        if n[1] < 0.0:
            n = tuple(-c for c in n)
        mesh.tri((a, n), (b, n), (tip, n))
    ring = [(vertex(i, i, rows[0])[0], (0.0, -1.0, 0.0)) for i in range(4)]
    mesh.tri(ring[0], ring[1], ring[2])
    mesh.tri(ring[0], ring[2], ring[3])
    return mesh.verts, mesh.normals, mesh.tris


# File name, generator, the plane where the piece is left open (None: closed), most triangles allowed, cage planes (x, y, z).
PIECES = [
    ("KeepCourse", course, 1.0, 100, (2, 2, 2)),
    ("KeepLedge", ledge, 0.0, 100, (2, 2, 2)),
    ("KeepStep", step, None, 100, (2, 2, 2)),
    ("KeepTurret", turret, None, 100, (2, 2, 2)),
    ("KeepRoof", roof, None, 100, (3, 2, 3)),
]


def check_piece(verts, tris, open_plane, cage):
    """No edge used twice in one direction, and closed everywhere but on its open plane; returns an error or None."""
    weld, directed = {}, set()
    ids = [weld.setdefault(tuple(round(c / EPS) for c in v), i) for i, v in enumerate(verts)]
    for t in tris:
        for e in range(3):
            edge = (ids[t[e]], ids[t[(e + 1) % 3]])
            if edge in directed:
                return "edge used twice in one direction"
            directed.add(edge)
    for a, b in directed:
        on_open = open_plane is not None and abs(verts[a][1] - open_plane) < EPS and abs(verts[b][1] - open_plane) < EPS
        if (b, a) not in directed and not on_open:
            return "open edge %s - %s" % (verts[a], verts[b])
    lows, highs = [min(v[k] for v in verts) for k in range(3)], [max(v[k] for v in verts) for k in range(3)]
    ends = [planes - 1.0 for planes in cage]
    if any(abs(c) > EPS for c in lows) or any(abs(c - end) > EPS for c, end in zip(highs, ends)):
        return "spans %s to %s instead of its cage, (0, 0, 0) to %s" % (lows, highs, tuple(ends))
    return None


def main():
    s = parse_args()
    if not all(0.0 < value < 0.25 for value in (s.bevel, s.course_depth, s.groove_width, s.step_bevel, s.turret_bevel, s.roof_rim,
                                                s.roof_bevel, s.roof_inset)):
        raise SystemExit("every size must be above 0, and below 0.25: a vertex has to stay near its cage plane")
    if s.roof_bevel >= s.roof_rim or s.roof_bevel > s.roof_inset:
        raise SystemExit("the roof's bevel must be lower than its rim and no wider than its inset")
    if len(PIECES) > MOST_PIECES:
        raise SystemExit("%d pieces, more than the %d the story allows: ask the owner" % (len(PIECES), MOST_PIECES))
    import bpy
    os.makedirs(s.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    failures, most = 0, 0
    for name, build, open_plane, budget, cage in PIECES:
        verts, normals, tris = build(s)
        most = max(most, len(tris))
        error = check_piece(verts, tris, open_plane, cage) or ("%d triangles, budget %d" % (len(tris), budget) if len(tris) > budget else None)
        if error:
            failures += 1
            print("PIECE INVALID %s: %s" % (name, error))
        # Blender's axes are (-x, -z, y) of the piece's, and the handedness change reverses the winding, as in wall_modules.py.
        conv = lambda p: (-p[0], -p[2], p[1])
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([conv(v) for v in verts], [], [(t[0], t[2], t[1]) for t in tris])
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        if hasattr(mesh, "use_auto_smooth"):
            mesh.use_auto_smooth = True  # Blender before 4.1 keeps custom normals only with it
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
    print("EXPORTED %d pieces to %s (bevel %.4f, step bevel %.4f, turret bevel %.4f, roof bevel %.4f, most triangles %d); %d invalid" %
          (len(PIECES), s.out, s.bevel, s.step_bevel, s.turret_bevel, s.roof_bevel, most, failures))
    if failures:
        sys.exit(1)


main()
