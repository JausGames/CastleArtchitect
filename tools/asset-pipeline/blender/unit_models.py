"""Generate the seven siege unit models of story 076 and export them as FBX.

Run headless with Blender (3.0 or 4.x), one command regenerates every unit:

    blender -b -P tools/asset-pipeline/blender/unit_models.py -- --out Assets/Art/Units

Unit space. A unit is modelled in walker heights: the basic walker is 1 tall, and the game scales every unit by the walker height
(two body scales, art bible 3.3), so the meshes carry their sizes relative to the walker. The feet stand on the plane y = 0 and the
origin is the centre of the unit's footprint: where the game puts a walker's visual root. The unit faces +z of the game (-y in
Blender) and stands upright: the game adds the forward lean and the waddle (SiegeLookData.json, story 010), so the lean is not modelled,
except the runner's extra lean, which is its trait.

Shape grammar (art bible 3.3 and 5): every unit is a Siege Indigo rounded pebble with a flat foot and exactly one trait, which carries its
hard point. Pebbles, barrels, cones and the log are lathed profiles; the ladder is bevelled boxes; the bow is a tube swept along an arc.
Parts are closed shells that may pass into each other; nothing floats. Faces are shaded smooth, with sharp edges where two faces meet at
more than --sharp-angle.

    Walker   the pebble of story 010 and its eight-sided spike helmet.
    Runner   narrow, leaning deep forward like a sprinter; the pebble itself runs up into a point.
    Brute    wide and squat, a big round shield in front with a spiked boss.
    Ram      two small carriers with a log on their heads, its iron nose pointing forward: the one long unit.
    Climber  a ladder on its back, taller than the unit, leaning back.
    Sapper   a powder keg slung across its back, its fuse sticking up.
    Archer   a bow held up at its left side, taller than the unit.

The game's camera looks down steeply (62 degrees), which shortens what stands upright to half and hides it inside the body's outline, while
what reaches out sideways, forward or back keeps nearly its length. So every trait but the walker's spike (story 010) reaches out.

To add a unit: add a builder and a line to UNITS.
"""
import argparse
import math
import os
import sys

EPS = 1e-6


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--out", default="Assets/Art/Units")
    p.add_argument("--segments", type=int, default=16, help="facets round a pebble")
    p.add_argument("--rows", type=int, default=8, help="profile rows of a pebble, foot to top")
    p.add_argument("--box-segments", type=int, default=1, help="facets of a bevelled box's edges (the ladder)")
    p.add_argument("--sharp-angle", type=float, default=50.0, help="faces meeting at more than this, degrees, get a hard edge")
    p.add_argument("--max-triangles", type=int, default=1000, help="a unit with more triangles is reported invalid")
    return p.parse_args(argv)


# ---------------------------------------------------------------------------------------------------------------------- primitives
# Each primitive adds one closed shell to the bmesh, in unit space (Blender axes: x left of the unit, -y forward, z up), placed by a
# 4x4 matrix. Face winding is fixed once for the whole unit by recalc_face_normals.

def place(bm, verts, matrix):
    import bmesh
    bmesh.ops.transform(bm, matrix=matrix, verts=list(verts))


def lathe(bm, profile, segments, matrix, sx=1.0, sy=1.0, phase=0.0):
    """Revolve a profile of (radius, height) rows, foot to top, round the local z axis. A row of radius 0 is a pole; an end row with a
    radius is closed by a flat cap. sx and sy stretch the round cross-section into an ellipse."""
    rows = []
    for r, z in profile:
        if r <= EPS:
            rows.append([bm.verts.new((0.0, 0.0, z))])
        else:
            rows.append([bm.verts.new((r * sx * math.cos(phase + 2 * math.pi * k / segments),
                                       r * sy * math.sin(phase + 2 * math.pi * k / segments), z)) for k in range(segments)])
    for low, high in zip(rows, rows[1:]):
        for k in range(segments):
            a, b = low[k % len(low)], low[(k + 1) % len(low)]
            c, d = high[(k + 1) % len(high)], high[k % len(high)]
            quad = [a, b, c, d]
            unique = [v for i, v in enumerate(quad) if v not in quad[:i]]
            bm.faces.new(unique)
    for row in (rows[0], rows[-1]):
        if len(row) > 1:
            bm.faces.new(row)
    place(bm, [v for row in rows for v in row], matrix)


def pebble(bm, s, width, depth, height, matrix, foot=0.35, top_power=1.0, low_power=1.0, shear=0.0):
    """The rounded pebble body: a half ellipse in profile, cut flat at the foot to a ring of `foot` times its radius. top_power above 1
    draws the top into a point (2 is a cone tip), below 1 flattens it; low_power does the same below the widest row. shear leans the
    body forward by that much per unit of height."""
    t0 = -math.acos(foot)
    profile = []
    for i in range(s.rows + 1):
        t = t0 + (math.pi / 2 - t0) * i / s.rows
        power = top_power if t > 0 else low_power
        r = abs(math.cos(t)) ** power if i < s.rows else 0.0
        profile.append((r, (math.sin(t) - math.sin(t0)) / (1.0 - math.sin(t0)) * height))
    before = set(bm.verts)
    lathe(bm, profile, s.segments, matrix, width * 0.5, depth * 0.5, phase=math.pi / s.segments)
    for v in [v for v in bm.verts if v not in before]:
        v.co.y -= shear * v.co.z


def box(bm, s, size, bevel, matrix):
    """A box of size (x, y, z) standing on its foot centre, with every edge bevelled."""
    import bmesh
    from mathutils import Matrix
    before = set(bm.verts)
    made = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    place(bm, made, Matrix.Diagonal((size[0], size[1], size[2], 1.0)) @ Matrix.Translation((0.0, 0.0, 0.5)))
    edges = list({e for v in made for e in v.link_edges})
    bmesh.ops.bevel(bm, geom=list(made) + edges, offset=bevel, offset_type="OFFSET", segments=s.box_segments, profile=0.5,
                    affect="EDGES", clamp_overlap=True)
    place(bm, [v for v in bm.verts if v not in before], matrix)


def tube(bm, points, radii, sides, phase=0.0):
    """A tube swept along a path of points with a radius at each, capped flat at both ends (parallel-transported rings)."""
    from mathutils import Vector
    points = [Vector(p) for p in points]
    tangents = []
    for i in range(len(points)):
        a, b = points[max(i - 1, 0)], points[min(i + 1, len(points) - 1)]
        tangents.append((b - a).normalized())
    normal = tangents[0].orthogonal().normalized()
    rings = []
    for i, (p, t) in enumerate(zip(points, tangents)):
        normal = (normal - t * normal.dot(t)).normalized()
        binormal = t.cross(normal)
        rings.append([bm.verts.new(p + radii[i] * (math.cos(phase + 2 * math.pi * k / sides) * normal +
                                                    math.sin(phase + 2 * math.pi * k / sides) * binormal)) for k in range(sides)])
    for low, high in zip(rings, rings[1:]):
        for k in range(sides):
            bm.faces.new([low[k], low[(k + 1) % sides], high[(k + 1) % sides], high[k]])
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])


def aim(origin, direction):
    """A matrix that moves the local z axis onto `direction`, starting at `origin`."""
    from mathutils import Matrix, Vector
    rotation = Vector((0.0, 0.0, 1.0)).rotation_difference(Vector(direction).normalized()).to_matrix().to_4x4()
    return Matrix.Translation(origin) @ rotation


def at(x, y, z):
    from mathutils import Matrix
    return Matrix.Translation((x, y, z))


FORWARD = (0.0, -1.0, 0.0)


# ---------------------------------------------------------------------------------------------------------------------- the units

def walker(bm, s):
    """Story 010's walker as SiegeLookData.json draws it: spike 0.4 of the height, body 0.6 wide, helmet seated at 0.9 of the body."""
    body = (1.0 - 0.4) / 0.9
    pebble(bm, s, 0.6, 0.6, body, at(0, 0, 0))
    lathe(bm, [(0.21, 0.0), (0.0, 0.4)], 8, at(0, 0, body * 0.9), phase=math.pi / 8)


def runner(bm, s):
    """Narrow; the body runs up into a point and leans like a sprinter, 30 degrees further forward than the others (42 with the game's
    lean). The game's camera looks down steeply and hides what stands upright, so the lean is what makes it a dart seen from above."""
    pebble(bm, s, 0.36, 0.5, 1.0, at(0, 0.25, 0), foot=0.45, top_power=2.0, shear=math.tan(math.radians(30.0)))


def brute(bm, s):
    """Wide and squat with a flattened top; a round shield in front, its spiked boss the hard point."""
    pebble(bm, s, 0.95, 0.8, 0.9, at(0, 0.04, 0), foot=0.5, top_power=0.75, low_power=0.8)
    shield = aim((0.0, -0.36, 0.47), FORWARD)
    lathe(bm, [(0.4, 0.0), (0.43, 0.03), (0.43, 0.07), (0.39, 0.11)], 20, shield)
    lathe(bm, [(0.12, 0.08), (0.0, 0.26)], 8, shield)


def ram(bm, s):
    """Two carriers in file with a log on their heads; an iron nose cone on the front end."""
    for y in (0.5, -0.28):
        pebble(bm, s, 0.5, 0.5, 0.62, at(0, y, 0))
    length = 1.5
    log = [(0.11, 0.0), (0.13, 0.03), (0.13, length), (0.155, length), (0.155, length + 0.06), (0.0, length + 0.3)]
    lathe(bm, log, 12, aim((0.0, 0.92, 0.64), FORWARD))


def climber(bm, s):
    """A ladder on its back, leaning back, its top well above the unit."""
    pebble(bm, s, 0.55, 0.55, 0.66, at(0, 0, 0))
    from mathutils import Matrix
    length, rail, rungs = 1.32, 0.09, 4
    frame = Matrix.Translation((0.0, 0.3, 0.1)) @ Matrix.Rotation(math.radians(-22.0), 4, "X")
    for x in (-0.2, 0.2):
        box(bm, s, (rail, rail, length), 0.02, frame @ at(x, 0, 0))
    for i in range(rungs):
        box(bm, s, (0.36, 0.06, 0.07), 0.015, frame @ at(0, 0, length * (0.18 + 0.22 * i)))


def sapper(bm, s):
    """A powder keg slung across its back, wider than the unit, a short pointed fuse sticking up and back from its middle."""
    pebble(bm, s, 0.6, 0.6, 0.62, at(0, -0.06, 0))
    length = 0.74
    keg = [(0.17, 0.0), (0.2, 0.03), (0.215, 0.1), (0.23, 0.1), (0.23, 0.15), (0.24, length / 2), (0.23, length - 0.15),
           (0.23, length - 0.1), (0.215, length - 0.1), (0.2, length - 0.03), (0.17, length)]
    lathe(bm, keg, 14, aim((-length / 2, 0.24, 0.6), (1.0, 0.0, 0.0)))
    lathe(bm, [(0.04, -0.02), (0.04, 0.2), (0.0, 0.28)], 6, aim((0.0, 0.3, 0.8), (0.0, 0.5, 1.0)))


def archer(bm, s):
    """A bow held up at its left side (+x in Blender), bulging forward, with its string and a stubby raised arm."""
    pebble(bm, s, 0.55, 0.55, 0.68, at(0, 0, 0))
    x, radius, half, centre_y, centre_z, steps = 0.36, 0.8, math.radians(52.0), 0.42, 0.7, 12
    arc, radii = [], []
    for i in range(steps + 1):
        phi = -half + 2 * half * i / steps
        arc.append((x, centre_y - radius * math.cos(phi), centre_z + radius * math.sin(phi)))
        radii.append(0.04 + 0.03 * math.cos(math.pi * (i / steps - 0.5)))
    tube(bm, arc, radii, 8)
    tube(bm, [arc[0], arc[-1]], [0.018, 0.018], 4)
    grip = arc[steps // 2]
    shoulder = (0.17, -0.02, 0.42)
    direction = tuple(g - sh for g, sh in zip(grip, shoulder))
    reach = math.sqrt(sum(d * d for d in direction))
    lathe(bm, [(0.0, -0.06), (0.05, -0.04), (0.065, 0.0), (0.065, reach), (0.05, reach + 0.04), (0.0, reach + 0.06)], 8,
          aim(shoulder, direction))


# File name and builder; the names are the unit types of story 071 (WaveData.json).
UNITS = [
    ("Walker", walker),
    ("Runner", runner),
    ("Brute", brute),
    ("Ram", ram),
    ("Climber", climber),
    ("Sapper", sapper),
    ("Archer", archer),
]


# ---------------------------------------------------------------------------------------------------------------------- build & check

def build(s, builder):
    """Build one unit: triangulated, every shell wound outward, sharp edges marked. Returns the bmesh."""
    import bmesh
    bm = bmesh.new()
    builder(bm, s)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    sharp = math.radians(s.sharp_angle)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > sharp:
            e.smooth = False
    return bm


def check_unit(s, bm):
    """Every shell closed and wound one way, no degenerate triangle, the feet on the ground, within the triangle limit."""
    for e in bm.edges:
        if len(e.link_faces) != 2:
            return "edge with %d faces at %s" % (len(e.link_faces), tuple(round(c, 3) for c in e.verts[0].co))
        if not e.is_contiguous:
            return "faces wound against each other at %s" % (tuple(round(c, 3) for c in e.verts[0].co),)
    for f in bm.faces:
        if f.calc_area() < 1e-8:
            return "degenerate triangle at %s" % (tuple(round(c, 3) for c in f.calc_center_median()),)
    low = min(v.co.z for v in bm.verts)
    if abs(low) > 1e-4:
        return "lowest point at %.4f, not on the ground" % low
    if len(bm.faces) > s.max_triangles:
        return "%d triangles, limit %d" % (len(bm.faces), s.max_triangles)
    return None


def to_object(name, bm):
    import bpy
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    if hasattr(mesh, "use_auto_smooth"):  # Blender before 4.1 splits normals at sharp edges only with auto smooth on
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.pi
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def main():
    s = parse_args()
    import bpy
    os.makedirs(s.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    failures, largest = 0, (0, "")
    for name, builder in UNITS:
        bm = build(s, builder)
        error = check_unit(s, bm)
        if error:
            failures += 1
            print("UNIT INVALID %s: %s" % (name, error))
        tris = len(bm.faces)
        largest = max(largest, (tris, name))
        size = [max(v.co[i] for v in bm.verts) - min(v.co[i] for v in bm.verts) for i in range(3)]
        obj = to_object(name, bm)
        bm.free()
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(s.out, name + ".fbx"), use_selection=True, object_types={"MESH"},
            global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
            axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF",
            add_leaf_bones=False, use_mesh_modifiers=False)
        mesh = obj.data
        bpy.data.objects.remove(obj)
        bpy.data.meshes.remove(mesh)
        print("%s: %d triangles, %.2f wide, %.2f long, %.2f tall (walker heights)" % (name, tris, size[0], size[1], size[2]))
    print("EXPORTED %d units to %s, largest %d triangles (%s), %d invalid" % (len(UNITS), s.out, largest[0], largest[1], failures))
    if failures:
        sys.exit(1)


if __name__ == "__main__":
    main()
