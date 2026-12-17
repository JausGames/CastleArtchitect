"""Generate story 046's authored gatehouse stone and export every piece as FBX.

Run with Blender 4.5 (the single regeneration command for slice 1):

    blender -b -P tools/asset-pipeline/blender/gate_pieces.py -- --out Assets/Art/Buildings/Gate

The canonical block spans x -1..1 along the wall, y 0..1, and z -0.5..0.5 through it. The game fits that frame to each
irregular opening. The opening is a round arch: straight jambs to --spring and a semicircle of --opening-radius. The block's
outer edges and the arch reveal share --bevel; the shallow half-height groove makes the art bible's two courses per level.
GateStoneRing is a raised round moulding, --ring-width wide and --ring-rise proud of each face, continuing down both jambs.

The five pieces are the stone block, arch ring, three-plank door, its two iron bands, and one bevelled portcullis bar which the game
fits and repeats. Five is below the story's limit of fifteen.
"""
import argparse
import hashlib
import math
import os
import sys

MAX_PIECES = 15
GATEHOUSE_TRIANGLE_BUDGET = 1200
PLAIN_GATE_TRIANGLE_BUDGET = 800
MAX_PORTCULLIS_BARS = 7  # at most five uprights and two crossbars
PIECE_NAMES = ("GateStoneBlock", "GateStoneRing", "GateStoneDoor", "GateStoneDoorBands", "GateStonePortcullisBar")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", default="Assets/Art/Buildings/Gate")
    parser.add_argument("--bevel", type=float, default=0.05)
    parser.add_argument("--segments", type=int, default=1)
    parser.add_argument("--opening-radius", type=float, default=0.45)
    parser.add_argument("--spring", type=float, default=0.40)
    parser.add_argument("--course-depth", type=float, default=0.012)
    parser.add_argument("--groove-width", type=float, default=0.05)
    parser.add_argument("--ring-width", type=float, default=0.07)
    parser.add_argument("--ring-rise", type=float, default=0.03)
    parser.add_argument("--feature-bevel", type=float, default=0.006,
                        help="bevel shared by the timber, bands and portcullis bar")
    parser.add_argument("--arch-segments", type=int, default=12)
    return parser.parse_args(argv)


def apply_modifier(obj, name):
    import bpy
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.modifier_apply(modifier=name)


def cube(name, location, scale):
    import bpy
    bpy.ops.mesh.primitive_cube_add(location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    # FBX mesh bounds are local to the object. Bake the location as well as scale so the canonical y range in Unity is
    # ground..top (Blender z 0..1), rather than a centred -0.5..0.5 cube with an object transform the runtime fitter never reads.
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)
    return obj


def boolean(target, cutter, operation="DIFFERENCE"):
    import bpy
    modifier = target.modifiers.new("gate_boolean", "BOOLEAN")
    modifier.operation = operation
    modifier.solver = "EXACT"
    modifier.object = cutter
    apply_modifier(target, modifier.name)
    bpy.data.objects.remove(cutter, do_unlink=True)


def build_block(settings):
    import bpy
    block = cube("GateStoneBlock", (0.0, 0.0, 0.5), (1.0, 0.5, 0.5))

    # Blender coordinates are (x along the gate, y through it, z up). The lower cutter reaches under the block; the cylinder makes
    # the semicircular crown and overlaps it at the spring line.
    lower = cube("opening_jambs", (0.0, 0.0, settings.spring * 0.5 - 0.05),
                 (settings.opening_radius, 0.75, settings.spring * 0.5 + 0.05))
    boolean(block, lower)
    bpy.ops.mesh.primitive_cylinder_add(vertices=settings.arch_segments * 2, radius=settings.opening_radius, depth=1.5,
                                       location=(0.0, 0.0, settings.spring), rotation=(math.pi * 0.5, 0.0, 0.0))
    boolean(block, bpy.context.object)

    bevel = block.modifiers.new("shared_bevel", "BEVEL")
    bevel.width = settings.bevel
    bevel.segments = settings.segments
    bevel.limit_method = "ANGLE"
    apply_modifier(block, bevel.name)
    # Inset grooves only at the two visible faces. Cut them after the shared outer/reveal bevel: the wall sheet's grooves are crisp
    # seams, and beveling all four sides of every shallow cut spends hundreds of triangles without changing their game-scale read.
    if settings.groove_width > 0.0:
        for z in (0.5,):
            for face in (-1.0, 1.0):
                groove = cube("course_groove", (0.0, face * (0.5 + settings.course_depth * 0.25), z),
                              (1.2, settings.course_depth * 0.75, settings.groove_width * 0.5))
                boolean(block, groove)
    # Boolean cuts split broad coplanar faces into many triangles. Dissolve only coplanar divisions before the final triangulation;
    # the approved silhouette, bevels and groove edges stay unchanged while the plain-gate budget counts the useful geometry.
    import bmesh
    simplified = bmesh.new()
    simplified.from_mesh(block.data)
    bmesh.ops.dissolve_limit(simplified, angle_limit=math.radians(0.1), use_dissolve_boundaries=False,
                            verts=simplified.verts, edges=simplified.edges, delimit=set())
    simplified.to_mesh(block.data)
    simplified.free()
    triangulate = block.modifiers.new("triangulate", "TRIANGULATE")
    apply_modifier(block, triangulate.name)
    for polygon in block.data.polygons:
        polygon.use_smooth = False
    return block


def ring_path(settings, face):
    """One continuous polyline from the left foot, over the arch, to the right foot."""
    points = [(-settings.opening_radius - settings.ring_width * 0.5, face, 0.0),
              (-settings.opening_radius - settings.ring_width * 0.5, face, settings.spring)]
    radius = settings.opening_radius + settings.ring_width * 0.5
    for i in range(1, settings.arch_segments):
        angle = math.pi - math.pi * i / settings.arch_segments
        points.append((math.cos(angle) * radius, face, settings.spring + math.sin(angle) * radius))
    points.extend([(settings.opening_radius + settings.ring_width * 0.5, face, settings.spring),
                   (settings.opening_radius + settings.ring_width * 0.5, face, 0.0)])
    return points


def build_ring(settings):
    import bpy
    curves = []
    # The tube's outermost point, rather than its centre, stands ring-rise proud of the wall face.
    centre_depth = 0.5 + settings.ring_rise - settings.ring_width * 0.5
    for face in (-centre_depth, centre_depth):
        curve = bpy.data.curves.new("GateStoneRing", "CURVE")
        curve.dimensions = "3D"
        curve.resolution_u = 1
        curve.bevel_depth = settings.ring_width * 0.5
        # A four-sided moulding section with smoothed normals reads rounded at game scale and leaves the triangle budget for the
        # authored door and portcullis; the twelve arch facets remain exactly as approved at look gate 1.
        curve.bevel_resolution = max(0, settings.segments - 1)
        curve.use_fill_caps = True
        curve.resolution_u = 1
        spline = curve.splines.new("POLY")
        points = ring_path(settings, face)
        spline.points.add(len(points) - 1)
        for point, value in zip(spline.points, points):
            point.co = (*value, 1.0)
        obj = bpy.data.objects.new("GateStoneRing", curve)
        bpy.context.scene.collection.objects.link(obj)
        curves.append(obj)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in curves:
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.convert(target="MESH")
    bpy.context.view_layer.objects.active = curves[0]
    bpy.ops.object.join()
    ring = bpy.context.object
    ring.name = "GateStoneRing"
    # Curve conversion writes its end caps with duplicate boundary vertices. Weld them so the imported piece is genuinely closed,
    # rather than merely looking capped while failing the same welded-edge contract the Unity importer enforces.
    import bmesh
    welded = bmesh.new()
    welded.from_mesh(ring.data)
    bmesh.ops.remove_doubles(welded, verts=welded.verts, dist=1e-5)
    welded.to_mesh(ring.data)
    welded.free()
    triangulate = ring.modifiers.new("triangulate", "TRIANGULATE")
    apply_modifier(ring, triangulate.name)
    return ring


def extruded_polygon(name, outline, depth):
    """Closed prism from a counter-clockwise outline in x/up, centred through Blender's depth axis."""
    import bpy
    count = len(outline)
    vertices = [(x, -depth * 0.5, z) for x, z in outline] + [(x, depth * 0.5, z) for x, z in outline]
    faces = [tuple(range(count)), tuple(reversed(range(count, count * 2)))]
    for i in range(count):
        after = (i + 1) % count
        # The front face uses i -> after. A closed side must use that boundary in the reverse direction, otherwise the welded
        # Unity check sees the edge twice in one direction even though Blender can still display the prism.
        faces.append((i, count + i, count + after, after))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def bevel_object(obj, width):
    bevel = obj.modifiers.new("feature_bevel", "BEVEL")
    bevel.width = width
    bevel.segments = 1
    bevel.limit_method = "ANGLE"
    apply_modifier(obj, bevel.name)
    triangulate = obj.modifiers.new("triangulate", "TRIANGULATE")
    apply_modifier(obj, triangulate.name)
    return obj


def join_objects(name, objects):
    import bpy
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    objects[0].name = name
    return objects[0]


def arch_height(settings, x):
    return settings.spring + math.sqrt(max(0.0, settings.opening_radius ** 2 - x ** 2))


def build_door(settings):
    """Three chunky timber planks with a shared round-arch silhouette and narrow modelled seams."""
    gap = 0.012
    edges = (-settings.opening_radius, -settings.opening_radius / 3.0,
             settings.opening_radius / 3.0, settings.opening_radius)
    planks = []
    for i in range(3):
        left, right = edges[i] + gap * 0.5, edges[i + 1] - gap * 0.5
        middle = (left + right) * 0.5
        outline = [(left, 0.0), (right, 0.0), (right, arch_height(settings, right)),
                   (middle, arch_height(settings, middle)), (left, arch_height(settings, left))]
        planks.append(bevel_object(extruded_polygon("GateStoneDoor", outline, 0.035), settings.feature_bevel))
    return join_objects("GateStoneDoor", planks)


def build_door_bands(settings):
    """Two iron straps, each at least the art bible's 0.05 feature minimum."""
    bands = []
    for height in (0.16, 0.32):
        # FBX converts Blender -Y to Unity +Z: the straps belong on the outward/front surface of the timber, whose centre is Z=0.
        band = cube("GateStoneDoorBands", (0.0, -0.0325, height),
                    (settings.opening_radius - 0.025, 0.015, 0.025))
        bands.append(bevel_object(band, settings.feature_bevel))
    return join_objects("GateStoneDoorBands", bands)


def build_portcullis_bar(settings):
    """One 0.05-square iron bar, fitted and repeated vertically or horizontally by the game."""
    return bevel_object(cube("GateStonePortcullisBar", (0.0, 0.0, 0.5), (0.025, 0.025, 0.5)), settings.feature_bevel)


def export_piece(obj, path):
    import bpy
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, global_scale=1.0,
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False, use_mesh_modifiers=False)


def bounds(obj):
    """World-space Blender bounds; FBX maps (x, y depth, z up) to Unity (x, y up, z depth)."""
    points = [obj.matrix_world @ vertex.co for vertex in obj.data.vertices]
    return tuple(min(point[axis] for point in points) for axis in range(3)), \
        tuple(max(point[axis] for point in points) for axis in range(3))


def manifold_problem(obj):
    """Return the first open/non-manifold edge; Unity repeats this after import and additionally checks winding."""
    import bmesh
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    problem = next((edge for edge in mesh.edges if not edge.is_manifold), None)
    winding = next((edge for edge in mesh.edges if edge.is_manifold and not edge.is_contiguous), None)
    result = None if problem is None else f"non-manifold edge {tuple(problem.verts[0].co)} - {tuple(problem.verts[1].co)}"
    if result is None and winding is not None:
        result = f"faces use edge in the same direction {tuple(winding.verts[0].co)} - {tuple(winding.verts[1].co)}"
    mesh.free()
    return result


def main():
    settings = parse_args()
    if len(PIECE_NAMES) > MAX_PIECES:
        raise SystemExit(f"{len(PIECE_NAMES)} pieces exceed the story limit of {MAX_PIECES}; ask the owner")
    if not (0.0 < settings.bevel <= 0.05 and 0.0 < settings.feature_bevel < 0.025 and
            0.05 <= settings.ring_width < 0.2 and settings.ring_rise > 0.0):
        raise SystemExit("stone bevel must be 0..0.05, feature bevel 0..0.025, ring width at least 0.05, and ring rise positive")
    import bpy
    os.makedirs(settings.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pieces = (build_block(settings), build_ring(settings), build_door(settings), build_door_bands(settings), build_portcullis_bar(settings))
    block_min, block_max = bounds(pieces[0])
    expected_min, expected_max = (-1.0, -0.5, 0.0), (1.0, 0.5, 1.0)
    if any(abs(actual - expected) > 1e-4 for actual, expected in zip(block_min + block_max, expected_min + expected_max)):
        raise SystemExit(f"GateStoneBlock canonical bounds are {block_min} to {block_max}, expected {expected_min} to {expected_max}")
    largest = 0
    counts = []
    for obj, name in zip(pieces, PIECE_NAMES):
        problem = manifold_problem(obj)
        if problem:
            raise SystemExit(f"{name}: {problem}")
        triangles = len(obj.data.polygons)
        largest = max(largest, triangles)
        counts.append(triangles)
        # FBX embeds export metadata. Compare canonical geometry rather than file bytes when proving that a setting reaches
        # every affected piece: rerunning unchanged settings must have the same digest.
        geometry = repr(([(tuple(vertex.co), tuple(vertex.normal)) for vertex in obj.data.vertices],
                         [tuple(polygon.vertices) for polygon in obj.data.polygons])).encode("utf-8")
        geometry_digest = hashlib.sha256(geometry).hexdigest()[:16]
        output = os.path.join(settings.out, name + ".fbx")
        export_piece(obj, output)
        with open(output, "rb") as exported:
            digest = hashlib.sha256(exported.read()).hexdigest()[:16]
        print(f"{name}: {len(obj.data.vertices)} vertices, {triangles} triangles, sha256 {digest}, geometry_sha256 {geometry_digest}")
    plain = sum(counts[:-1])
    complete = plain + counts[-1] * MAX_PORTCULLIS_BARS
    if plain > PLAIN_GATE_TRIANGLE_BUDGET:
        raise SystemExit(f"plain gate has {plain} triangles, over the budget of {PLAIN_GATE_TRIANGLE_BUDGET}")
    if complete > GATEHOUSE_TRIANGLE_BUDGET:
        raise SystemExit(f"complete gatehouse has {complete} triangles, over the budget of {GATEHOUSE_TRIANGLE_BUDGET}")
    print(f"EXPORTED {len(pieces)} gate pieces to {settings.out}; largest {largest} triangles; "
          f"plain gate {plain} / {PLAIN_GATE_TRIANGLE_BUDGET}; complete gatehouse {complete} / {GATEHOUSE_TRIANGLE_BUDGET}; "
          f"canonical bounds pass; 0 problems")


if __name__ == "__main__":
    main()
