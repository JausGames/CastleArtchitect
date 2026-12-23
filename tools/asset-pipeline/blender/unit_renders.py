"""Grey look-gate renders of the story 076 units, from the FBX files unit_models.py wrote.

    blender -b --python-exit-code 1 -P tools/asset-pipeline/blender/unit_renders.py -- --units Assets/Art/Units --out production/qa/evidence/story-076-unit-models

The units stand at their game size (walker height, art bible 3.3), leaning forward as the game leans them, in two rows
across the screen, left to right walker, runner, brute, ram, climber, sapper, archer. The back row walks across the screen, to the right;
the front row and the close-ups face three quarters toward the camera, halfway between screen right and the viewer. The camera is the game's default view
(OrbitCamera: yaw 28, pitch 62, distance 25 clamped to its maximum of 20; vertical field of view 42, DualGridPreviewBuild.cs). The sun
comes from the game's: Euler(50, -30, 0).

Writes:
    01-lineup-default-camera.png        the game's default view, 1280x720, untouched
    02-lineup-default-camera-x4.png     the units' part of 01, each pixel enlarged four times (nearest neighbour)
    03-silhouette-default-camera-x4.png the same crop with the units flat black on white: art bible 3.1's silhouette test
    04-lineup-nearest-zoom.png          the same angle at the camera's nearest zoom (distance 4)
    05-lineup-nearest-zoom-x2.png       the units' part of 04, each pixel enlarged twice
    1N-<unit>.png                       a close-up of each unit
"""
import argparse
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import unit_models

GAME_YAW, GAME_PITCH, GAME_DISTANCE, NEAREST_DISTANCE, GAME_FOV = 28.0, 62.0, 20.0, 4.0, 42.0
SUN_EULER = (50.0, -30.0)


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--units", default="Assets/Art/Units")
    p.add_argument("--out", default="production/qa/evidence/story-076-unit-models")
    p.add_argument("--walker-height", type=float, default=0.18, help="world units; two body scales of WaveData.json (0.09)")
    p.add_argument("--lean", type=float, default=12.0, help="degrees; lean_degrees of SiegeLookData.json")
    p.add_argument("--gap", type=float, default=0.55, help="space between two units in the row, walker heights")
    p.add_argument("--engine", default="BLENDER_EEVEE")
    p.add_argument("--samples", type=int, default=32)
    return p.parse_args(argv)


def unity_to_blender(v):
    """Game (Unity) world axes to Blender's, as the FBX export maps them."""
    return (-v[0], -v[2], v[1])


def camera_offset(yaw, pitch, distance):
    """Where OrbitCamera puts the camera, from its focus: focus + Euler(pitch, yaw, 0) * back * distance."""
    y, p = math.radians(yaw), math.radians(pitch)
    return unity_to_blender((-math.cos(p) * math.sin(y) * distance, math.sin(p) * distance, -math.cos(p) * math.cos(y) * distance))


def grey(name, value):
    import bpy
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (value, value, value, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.6
    if "Specular" in bsdf.inputs:
        bsdf.inputs["Specular"].default_value = 0.25
    return m


def flat(name, value):
    import bpy
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nodes = m.node_tree.nodes
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    emit = nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (value, value, value, 1.0)
    m.node_tree.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return m


def set_material(obj, material):
    obj.data.materials.clear()
    obj.data.materials.append(material)


def look_at(obj, target):
    from mathutils import Vector
    direction = Vector(target) - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def render(path, width, height):
    import bpy
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED %s" % path)


def crop_enlarged(source, target, box, factor):
    """Cut box (left, bottom, right, top in pixels) out of a PNG and enlarge every pixel factor times."""
    import bpy
    import numpy as np
    image = bpy.data.images.load(source)
    w, h = image.size
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(h, w, 4)
    left, bottom, right, top = max(box[0], 0), max(box[1], 0), min(box[2], w), min(box[3], h)
    part = pixels[bottom:top, left:right].repeat(factor, axis=0).repeat(factor, axis=1)
    out = bpy.data.images.new(os.path.basename(target), part.shape[1], part.shape[0], alpha=True)
    out.pixels.foreach_set(part.ravel())
    out.filepath_raw = target
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(image)
    bpy.data.images.remove(out)
    print("RENDERED %s (%dx%d pixels of %s, x%d)" % (target, right - left, top - bottom, os.path.basename(source), factor))


def pixel_box(scene, camera, objects, pad):
    from bpy_extras.object_utils import world_to_camera_view
    xs, ys = [], []
    for obj in objects:
        for corner in obj.bound_box:
            p = world_to_camera_view(scene, camera, obj.matrix_world @ __import__("mathutils").Vector(corner))
            xs.append(p.x * scene.render.resolution_x)
            ys.append(p.y * scene.render.resolution_y)
    return int(min(xs)) - pad, int(min(ys)) - pad, int(math.ceil(max(xs))) + pad, int(math.ceil(max(ys))) + pad


def main():
    s = parse_args()
    import bpy
    from mathutils import Vector
    s.out, s.units = os.path.abspath(s.out), os.path.abspath(s.units)  # Blender reads a relative render path against its own folder
    os.makedirs(s.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = s.engine
    scene.view_settings.view_transform = "Standard"
    scene.render.film_transparent = False
    if s.engine == "BLENDER_EEVEE":
        scene.eevee.taa_render_samples = s.samples
        scene.eevee.use_gtao = True
        scene.eevee.gtao_distance = 0.05
        scene.eevee.use_soft_shadows = True
        scene.eevee.shadow_cascade_size = "4096"
        scene.eevee.shadow_cube_size = "2048"
    elif s.engine == "CYCLES":
        scene.cycles.samples = s.samples
    world = bpy.data.worlds.new("World")
    world.color = (0.32, 0.32, 0.32)
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.32, 0.32, 0.32, 1.0)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
    scene.world = world

    unit_grey, ground_grey = grey("Unit", 0.16), grey("Ground", 0.34)  # linear: about L* 47 and 64 under this light
    black, white = flat("Black", 0.0), flat("White", 1.0)

    bpy.ops.mesh.primitive_plane_add(size=60.0)
    ground = bpy.context.active_object
    set_material(ground, ground_grey)

    sun_data = bpy.data.lights.new("Sun", "SUN")
    sun_data.energy = 3.2
    sun_data.angle = math.radians(3.0)
    sun = bpy.data.objects.new("Sun", sun_data)
    scene.collection.objects.link(sun)
    sx, sy = math.radians(SUN_EULER[0]), math.radians(SUN_EULER[1])
    light_dir = unity_to_blender((math.cos(sx) * math.sin(sy), -math.sin(sx), math.cos(sx) * math.cos(sy)))
    sun.rotation_euler = Vector(light_dir).to_track_quat("-Z", "Y").to_euler()

    cam_data = bpy.data.cameras.new("Camera")
    cam_data.sensor_fit = "VERTICAL"
    cam_data.angle_y = math.radians(GAME_FOV)
    cam_data.clip_start, cam_data.clip_end = 0.05, 200.0
    camera = bpy.data.objects.new("Camera", cam_data)
    scene.collection.objects.link(camera)
    scene.camera = camera

    yaw = math.radians(GAME_YAW)
    right = Vector((-math.cos(yaw), math.sin(yaw), 0.0))
    toward_camera = Vector((math.sin(yaw), math.cos(yaw), 0.0))
    headings = []
    for facing in (right, (right + toward_camera).normalized()):  # back row walks across the screen, front row comes toward the camera
        headings.append(math.atan2(facing.x, -facing.y))
    heading = headings[1]

    units = []
    for name, _ in unit_models.UNITS:
        before = set(scene.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(s.units, name + ".fbx"))
        obj = [o for o in scene.objects if o not in before and o.type == "MESH"][0]
        obj.name = name
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        lo = [min(v.co[i] for v in obj.data.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in obj.data.vertices) for i in range(3)]
        print("IMPORTED %s: x %.2f..%.2f, y %.2f..%.2f (forward is -y), z %.2f..%.2f" % (name, lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))
        obj.scale = (s.walker_height,) * 3
        obj.rotation_euler = (math.radians(s.lean), 0.0, heading)
        set_material(obj, unit_grey)
        units.append(obj)

    # The lineup: two rows of the seven, the back one walking across the screen. Each unit's reach along the row sets the spacing.
    across = []
    for obj in units:
        twin = obj.copy()
        twin.name = obj.name + " across"
        twin.rotation_euler = (math.radians(s.lean), 0.0, headings[0])
        scene.collection.objects.link(twin)
        across.append(twin)
    bpy.context.view_layer.update()
    for row, depth in ((across, -1.0), (units, 1.0)):
        reach = []
        for obj in row:
            along = [right.dot(obj.matrix_world @ Vector(c) - obj.matrix_world.translation) for c in obj.bound_box]
            reach.append((min(along), max(along)))
        total = sum(b - a for a, b in reach) + s.gap * s.walker_height * (len(row) - 1)
        cursor = -total * 0.5
        for obj, (a, b) in zip(row, reach):
            obj.location = right * (cursor - a) + toward_camera * depth * s.walker_height
            cursor += (b - a) + s.gap * s.walker_height
    lineup = across + units
    bpy.context.view_layer.update()

    focus = Vector((0.0, 0.0, s.walker_height * 0.4))
    camera.location = focus + Vector(camera_offset(GAME_YAW, GAME_PITCH, GAME_DISTANCE))
    look_at(camera, focus)
    first = os.path.join(s.out, "01-lineup-default-camera.png")
    render(first, 1280, 720)
    box = pixel_box(scene, camera, lineup, 6)
    crop_enlarged(first, os.path.join(s.out, "02-lineup-default-camera-x4.png"), box, 4)

    for obj in units:
        set_material(obj, black)
    set_material(ground, white)
    silhouette = os.path.join(s.out, "_silhouette-default-camera.png")
    render(silhouette, 1280, 720)
    crop_enlarged(silhouette, os.path.join(s.out, "03-silhouette-default-camera-x4.png"), box, 4)
    os.remove(silhouette)
    for obj in units:
        set_material(obj, unit_grey)
    set_material(ground, ground_grey)

    camera.location = focus + Vector(camera_offset(GAME_YAW, GAME_PITCH, NEAREST_DISTANCE))
    look_at(camera, focus)
    near = os.path.join(s.out, "04-lineup-nearest-zoom.png")
    render(near, 1280, 720)
    crop_enlarged(near, os.path.join(s.out, "05-lineup-nearest-zoom-x2.png"), pixel_box(scene, camera, lineup, 12), 2)

    # Close-ups: the same heading and sun, a lower camera so the outline shows against the ground.
    for index, obj in enumerate(units):
        for other in lineup:
            other.hide_render = other is not obj
        corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
        centre = sum(corners, Vector()) / 8.0
        radius = max((c - centre).length for c in corners)
        distance = radius / math.sin(math.radians(GAME_FOV) * 0.5) * 1.3
        camera.location = centre + Vector(camera_offset(GAME_YAW, 32.0, distance))
        look_at(camera, centre)
        render(os.path.join(s.out, "%d-%s.png" % (10 + index, obj.name.lower())), 900, 900)
    print("RENDERS DONE: %s" % s.out)


if __name__ == "__main__":
    main()
