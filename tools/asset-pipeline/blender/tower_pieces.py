"""Generate the octagon tower pieces of story 045 and export them as FBX.

Run headless with Blender 4.5, one command regenerates every piece:

    blender -b -P tools/asset-pipeline/blender/tower_pieces.py -- --out Assets/Art/Buildings/Tower

Settings (world units, all optional): --bevel (top edge and underside edge), --segments (facets of that bevel), --corner-bevel
(width of the strip on each upright corner), --course-depth and --groove-width. Bevel and groove width are those of wall_modules.py.
The course depth is half of its 0.012: a wall piece is modelled 0.5 wide and squeezed to the real quarter, which is about 0.25 on the
game's grid, so its grooves are about 0.006 deep there. A tower piece is not squeezed.

Piece space (the same as DualTowerPieceSet.cs). A tower block is drawn as a bottom and a top half. A half is a regular octagon round
the y axis whose sides stand at distance 1 from it; the normal of side k points 45 * k degrees from x toward z, so corner k, between
sides k and k + 1, is at 45 * k + 22.5 degrees. The half's foot is the plane y = 0 and its top the plane y = 1. The game moves the
eight corners and the two planes to where the tower needs them; a vertex keeps its distance to its nearest corner and plane, in world
units. So bevels and grooves keep their modelled size at every tower width. Faces are shaded smooth across a bevel and flat elsewhere.

TowerBase is the sloped foot of a battered tower, a closed eight-sided skirt that the shaft stands through. Its foot line is modelled at
distance 2, which the game moves to the step-out of battered bases; its ledge keeps its distance to the shaft's side. Its profile and the
sizes of its rounded ledge are those of the walls' flares: flare_profile and the --ledge and --bevel defaults of wall_details.py. Its
corners have the shaft's corner bevel, down to a sharp edge on the ground.

TowerCrown and TowerCone are the caps, closed pieces that stand on the tower's flat top. Both stand out past the shaft by --cap-overhang.
The crown is a ring with a rounded lower edge (--crown-round) and a small bevel on top (--base-bevel, the bevel of story 044's details); the
game sets a TowerCrenel on each side: the crenel of wall_details.py with its bevel size, cut as one facet (--crenel-segments), because
eight of them share the triangle budget of one cap. The cone has an upright eave (--eave-height) with a bevelled lower and
upper edge (--eave-bevel) and a rounded tip (--tip-radius). Vertices less than half way out belong to the axis, so the tip keeps its size.

A half is open on a plane where the next half goes on (the course groove at mid level, the joint groove between two levels) and closed
where the tower ends. To add a piece: add a line to PIECES and its name to TowerPiece in DualTowerPieceSet.cs.
"""
import argparse
import hashlib
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import wall_details

EPS = 1e-6
SIDES = 8
HALF_TURN = math.pi / SIDES  # from the middle of a side to its corner


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--out", default="Assets/Art/Buildings/Tower")
    p.add_argument("--bevel", type=float, default=0.05, help="bevel radius of the top and underside edges, world units")
    p.add_argument("--segments", type=int, default=2, help="facets of that bevel")
    p.add_argument("--corner-bevel", type=float, default=0.05, help="width of the bevel strip on an upright corner, world units")
    p.add_argument("--course-depth", type=float, default=0.006, help="depth of the course and joint grooves, world units")
    p.add_argument("--groove-width", type=float, default=0.05, help="total width of a groove, half of it on each piece, world units")
    flare = wall_details.make_parser()
    p.add_argument("--base-ledge", type=float, default=flare.get_default("ledge"), help="depth of the foot's ledge; from wall_details.py")
    p.add_argument("--base-bevel", type=float, default=flare.get_default("bevel"), help="bevel of the foot's ledge; from wall_details.py")
    p.add_argument("--cap-overhang", type=float, default=0.06, help="how far a crown and a cone stand out past the shaft, world units")
    p.add_argument("--crown-round", type=float, default=0.05, help="radius of the crown's lower edge, world units")
    p.add_argument("--crenel-bevel", type=float, default=flare.get_default("bevel"), help="bevel of a crown's crenels; from wall_details.py")
    p.add_argument("--crenel-segments", type=int, default=1, help="facets of that bevel")
    p.add_argument("--eave-height", type=float, default=0.02, help="height of the cone's upright eave between its bevels, world units")
    p.add_argument("--eave-bevel", type=float, default=0.02, help="bevel of the cone's eave, world units")
    p.add_argument("--tip-radius", type=float, default=0.05, help="distance from the axis where the cone's rounded tip starts, world units")
    return p.parse_args(argv)


def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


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
        if dot(n, a[1]) + dot(n, b[1]) + dot(n, c[1]) < 0:
            b, c = c, b
        self.tris.append((self.vid(a), self.vid(b), self.vid(c)))

    def quad(self, a, b, c, d):
        self.tri(a, b, c)
        self.tri(a, c, d)


# A profile is a list of strips from the foot up. A strip is ((inset, y, tilt), (inset, y, tilt)): how far its lower and its upper edge
# lie inside the octagon, their height, and how far their normal leans up from level (radians).

def bevel_strips(bevel, segments, top, out=0.0):
    """The rounded edge between sides that stand `out` past the octagon and the roof (top) or the underside."""
    rows = []
    for k in range(segments + 1):
        tilt = math.radians(90.0 * k / segments)
        inset, rise = bevel * (1.0 - math.cos(tilt)) - out, bevel * math.sin(tilt)
        rows.append((inset, 1.0 - bevel + rise, tilt) if top else (inset, bevel - rise, -tilt))
    if not top:
        rows.reverse()
    return list(zip(rows, rows[1:]))


def groove_strip(s, top):
    """Half a groove: its deepest line is on the plane at the top or the foot of the half."""
    half = s.groove_width * 0.5
    tilt = math.atan2(s.course_depth, half)
    if top:
        return [((0.0, 1.0 - half, tilt), (s.course_depth, 1.0, tilt))]
    return [((s.course_depth, 0.0, -tilt), (0.0, half, -tilt))]


def half_piece(s, lower, upper):
    """lower and upper: how the half ends there: 'groove' (open), 'bevel' or 'flat' (both closed)."""
    foot = groove_strip(s, False) if lower == "groove" else bevel_strips(s.bevel, s.segments, False) if lower == "bevel" else []
    head = groove_strip(s, True) if upper == "groove" else bevel_strips(s.bevel, s.segments, True) if upper == "bevel" else []
    from_row = foot[-1][1][:2] if foot else (0.0, 0.0)
    to_row = head[0][0][:2] if head else (0.0, 1.0)
    return solid(s, foot + [(from_row + (0.0,), to_row + (0.0,))] + head, lower != "groove", upper != "groove")


def base_piece(s):
    """The foot of a battered tower: the walls' flare profile carried round the octagon, closed by its ledge and its underside."""
    class flare: bevel, ledge = s.base_bevel, s.base_ledge
    _, (edge, _), (top, slope), (foot, _), _ = wall_details.flare_profile(flare)
    tilt = math.atan2(slope[1], slope[0])
    row = lambda point, lean: (-point[0], point[1], lean)
    return solid(s, [(row(foot, tilt), row(top, tilt)), (row(top, tilt), row(edge, math.pi / 2))], True, True)


def crown_piece(s):
    """The ring of a crown: its crenels are the walls' own piece, placed by the game."""
    foot = bevel_strips(s.crown_round, s.segments, False, s.cap_overhang)
    head = bevel_strips(s.base_bevel, 1, True, s.cap_overhang)
    return solid(s, foot + [(foot[-1][1], head[0][0])] + head, True, True)


def crenel_piece(s):
    """One crenel of a crown, on the cage of the walls' crenel: the foot is open and stands in the ring."""
    class crenel: bevel, segments = s.crenel_bevel, s.crenel_segments
    return wall_details.crenel(crenel)


def cone_piece(s):
    """An eight-sided roof. The game works out the normals again, because its slope follows the tower's width."""
    foot = bevel_strips(s.eave_bevel, 1, False, s.cap_overhang)
    out, y = -s.cap_overhang, s.eave_bevel + s.eave_height
    dome, slope = math.radians(40.0), math.radians(45.0)  # the dome's steepest facet; the modelled slope, which the game changes
    radius = s.tip_radius / math.sin(dome)

    def tip(lean, tilt):
        apothem = radius * math.sin(lean)
        return (1.0 - apothem, 1.0 - radius * (math.cos(dome * 0.25) - math.cos(lean)), tilt, apothem * math.tan(HALF_TURN) * 0.5)

    rows = [foot[-1][1], (out, y, 0.0), (out + s.eave_bevel, y + s.eave_bevel, slope), tip(dome, slope), tip(dome * 0.6, math.radians(65.0)),
            tip(dome * 0.25, math.pi / 2)]
    return solid(s, foot + list(zip(rows, rows[1:])), True, True)


def solid(s, strips, closed_foot, closed_top):
    """Carry a profile round the octagon, with a bevel strip on every corner."""
    setback = s.corner_bevel * 0.5 / math.cos(HALF_TURN)  # along each side, from the sharp corner to where the strip starts

    def vertex(side, end, row):
        """The end (-1 or 1) of a side's flat part on a profile row."""
        inset, y, tilt = row[:3]
        strip = row[3] if len(row) > 3 else setback  # near the axis the strips of the corners run together
        out = (math.cos(2 * HALF_TURN * side), math.sin(2 * HALF_TURN * side))
        apothem = 1.0 - inset
        along = end * (apothem * math.tan(HALF_TURN) - strip)
        position = (out[0] * apothem - out[1] * along, y, out[1] * apothem + out[0] * along)
        return position, (out[0] * math.cos(tilt), math.sin(tilt), out[1] * math.cos(tilt))

    mesh = Mesh()
    for side in range(SIDES):
        for low, high in strips:
            mesh.quad(vertex(side, -1, low), vertex(side, 1, low), vertex(side, 1, high), vertex(side, -1, high))
            mesh.quad(vertex(side, 1, low), vertex(side + 1, -1, low), vertex(side + 1, -1, high), vertex(side, 1, high))
    for closed, row, up in ((closed_foot, strips[0][0], -1.0), (closed_top, strips[-1][1], 1.0)):
        if not closed:
            continue
        ring = [(vertex(side, end, row)[0], (0.0, up, 0.0)) for side in range(SIDES) for end in (-1, 1)]
        for a, b in zip(ring[1:], ring[2:]):
            mesh.tri(ring[0], a, b)
    return mesh.verts, mesh.normals, mesh.tris


# File name, how the half ends at its foot and at its top; "base", "crown" and "cone" are no halves but whole parts.
PIECES = [
    ("TowerFoot", "flat", "groove"),        # stands on the ground, or on a wall or house (closed, so an overhang shows no hole)
    ("TowerUnderside", "bevel", "groove"),  # nothing below
    ("TowerJoint", "groove", "groove"),     # the tower goes on: the lower or the upper half, they are the same
    ("TowerRoof", "groove", "bevel"),
    ("TowerTopFlat", "groove", "flat"),     # a wider block stands on it
    ("TowerBase", "base", "base"),          # battered towers
    ("TowerCrown", "crown", "crown"),       # the cap of a tower that a wall-walk reaches
    ("TowerCrenel", "crenel", "crenel"),    # eight of these stand on a crown; its foot is open
    ("TowerCone", "cone", "cone"),          # the cap of every other tower
]


WHOLE = {"base": base_piece, "crown": crown_piece, "crenel": crenel_piece, "cone": cone_piece}


def check_piece(verts, tris, lower, upper):
    """No edge used twice in one direction, and closed everywhere but on the planes where the half ends in a groove, or a crenel stands in its ring."""
    weld, directed = {}, set()
    ids = [weld.setdefault(tuple(round(c / EPS) for c in v), i) for i, v in enumerate(verts)]
    for t in tris:
        for e in range(3):
            edge = (ids[t[e]], ids[t[(e + 1) % 3]])
            if edge in directed:
                return "edge used twice in one direction"
            directed.add(edge)
    open_planes = [y for y, end in ((0.0, lower), (1.0, upper)) if end == "groove" or (end == "crenel" and y == 0.0)]
    for a, b in directed:
        if (b, a) not in directed and not any(abs(verts[a][1] - y) < EPS and abs(verts[b][1] - y) < EPS for y in open_planes):
            return "open edge %s - %s" % (verts[a], verts[b])
    return None


def main():
    s = parse_args()
    if min(s.bevel, s.corner_bevel, s.course_depth, s.groove_width) <= 0.0 or max(s.bevel, s.corner_bevel, s.groove_width, s.crown_round,
                                                                                                     s.cap_overhang, s.tip_radius) >= 0.25:
        raise SystemExit("every size must be above 0, and below 0.25: a vertex has to stay near its corner and its plane")
    import bpy
    os.makedirs(s.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    failures = 0
    for name, lower, upper in PIECES:
        verts, normals, tris = WHOLE[lower](s) if lower in WHOLE else half_piece(s, lower, upper)
        error = check_piece(verts, tris, lower, upper)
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
    print("EXPORTED %d pieces to %s, %d invalid" % (len(PIECES), s.out, failures))
    if failures:
        sys.exit(1)


main()
