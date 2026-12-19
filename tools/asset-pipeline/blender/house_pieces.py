"""Story 047 plaster kit. Single command (launch Blender through tools/run-hidden.ps1):
blender -b -P tools/asset-pipeline/blender/house_pieces.py -- --out Assets/Art/Buildings/House
Reuses the wall generator's topology and export coordinates, with no stone courses.
"""
import argparse, os, sys, hashlib, types
import bpy
from pathlib import Path
wall = types.ModuleType("wall_core")
exec(Path(__file__).with_name("wall_modules.py").read_text().rsplit("main()", 1)[0], wall.__dict__)
a = argparse.ArgumentParser()
a.add_argument("--out", default="Assets/Art/Buildings/House")
a.add_argument("--bevel", type=float, default=0.05)
s = a.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
s.quarter_width=0.5; s.level_height=0.36; s.course_depth=0.0; s.groove_width=0.05
s.taper=0.12; s.groove_taper=0.04; s.corner_taper=0.12; s.segments=1
s.preserve_feature_columns=True
os.makedirs(s.out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
count=0; most=0
for basic in (0,1,2,3,7):
 for covered in (False,True):
  if basic == 0 and covered: continue
  code=basic | (80 if basic & 3 == 3 else 0) | (2048 if covered else 0)
  # Slots and filenames remain the original 18 halves. An uncovered source carries the complete .05 cap
  # profile; Unity selects/tapers it with the wall selector's endpoint bits, without adding authored pieces.
  build_code=code
  if not covered:
   if basic & wall.NEXT:
    build_code |= wall.NEXT_EDGE | wall.NEXT_CENTRE | wall.NEXT_EDGE_END | wall.NEXT_CENTRE_END | wall.NEXT_FEATURE
   if basic & wall.PREVIOUS:
    build_code |= wall.PREVIOUS_EDGE | wall.PREVIOUS_CENTRE | wall.PREVIOUS_EDGE_END | wall.PREVIOUS_CENTRE_END | wall.PREVIOUS_FEATURE
   if basic & wall.CORNER: build_code |= wall.CORNER_END
  for top in (False,True):
   verts,tris=wall.build_piece(build_code,top,s)
   error=wall.check_piece(build_code,top,verts,tris)
   if error: raise RuntimeError(error)
   name="House%s_%04X" % ("Top" if top else "Bottom",code)
   mesh=bpy.data.meshes.new(name)
   mesh.from_pydata([(-p[0],-p[2],p[1]) for p in verts],[],[(t[0],t[2],t[1]) for t in tris]);mesh.update()
   # Plaster has no course depth, so the wall core leaves redundant coplanar feature rows.
   # Dissolve only interior coplanar edges; joining boundary vertices and silhouette edges are retained.
   import bmesh
   bm=bmesh.new();bm.from_mesh(mesh);bm.normal_update()
   boundary=[v.co.copy() for v in bm.verts if v.is_boundary]
   before_tris=len(tris)
   bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.000001);bm.normal_update()

   # Uncovered sources keep their feature rows/columns, including coplanar ones: endpoint deformation needs
   # these vertices after export. Covered halves still simplify exactly as before.
   if covered:
    bmesh.ops.dissolve_limit(bm,angle_limit=0.001,use_dissolve_boundaries=False,verts=list(bm.verts),edges=list(bm.edges),delimit=set())
   # Blender dissolves redundant collinear boundary vertices as part of planar regions even with boundary
   # dissolution disabled. Restore every authored boundary sample before triangulating, so joins keep their vertices.
   for point in boundary:
    if any((v.co-point).length_squared<1e-14 for v in bm.verts):continue
    for edge in list(bm.edges):
     if not edge.is_boundary:continue
     a,b=edge.verts;delta=b.co-a.co
     if delta.length_squared<1e-14:continue
     share=(point-a.co).dot(delta)/delta.length_squared
     if 1e-6<share<1-1e-6 and (a.co+delta*share-point).length_squared<1e-14:
      _,vert=bmesh.utils.edge_split(edge,a,share);vert.co=point;break
   bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free();mesh.update()
   simplified=[tuple(v.co) for v in mesh.vertices]
   simplified_tri=[tuple(poly.vertices) for poly in mesh.polygons]
   # Convert back to the core's unit frame and winding for its existing topology check.
   checked=[(-v[0],v[2],-v[1]) for v in simplified]
   error=wall.check_piece(build_code,top,checked,[(t[0],t[2],t[1]) for t in simplified_tri])
   if error:raise RuntimeError("simplification: "+error)
   # Independent geometric preservation proof: every original triangle vertex remains on the simplified surface,
   # and every original open-boundary sample remains an actual exported vertex.
   from mathutils.bvhtree import BVHTree
   from mathutils import Vector
   surface=BVHTree.FromPolygons([Vector(v) for v in simplified],simplified_tri,all_triangles=True)
   max_error=0.0
   for v in verts:
    original=Vector((-v[0],-v[2],v[1]));hit=surface.find_nearest(original)
    if hit is None:raise RuntimeError("simplification lost surface")
    max_error=max(max_error,hit[3])
   original_positions=[Vector((-v[0],-v[2],v[1])) for v in verts]
   original_faces=[(t[0],t[2],t[1]) for t in tris]
   original_surface=BVHTree.FromPolygons(original_positions,original_faces,all_triangles=True)
   min_normal=1.0
   for tri in original_faces:
    a,b,c=(original_positions[i] for i in tri);middle=(a+b+c)/3;normal=(b-a).cross(c-a).normalized()
    hit=surface.find_nearest(middle)
    max_error=max(max_error,hit[3]);min_normal=min(min_normal,normal.dot(hit[1]))
   for tri in simplified_tri:
    a,b,c=(Vector(simplified[i]) for i in tri);middle=(a+b+c)/3
    max_error=max(max_error,original_surface.find_nearest(middle)[3])
   if min_normal<0.99999:raise RuntimeError("simplification changed exposed normals %.8f"%min_normal)
   if max_error>0.00001:raise RuntimeError("simplification changed silhouette %.8f"%max_error)
   if any(not any((Vector(v)-point).length_squared<1e-14 for v in simplified) for point in boundary):raise RuntimeError("simplification lost boundary sample")
   print("HOUSE DISSOLVE %s %d -> %d triangles; retained %d boundary samples; original surface max error %.9f"%(name,before_tris,len(simplified_tri),len(boundary),max_error))
   print("HOUSE NORMAL %s minimum original/simplified normal dot %.9f"%(name,min_normal))
   obj=bpy.data.objects.new(name,mesh);bpy.context.scene.collection.objects.link(obj)
   bpy.ops.object.select_all(action="DESELECT");obj.select_set(True);bpy.context.view_layer.objects.active=obj
   bpy.ops.export_scene.fbx(filepath=os.path.join(s.out,name+".fbx"),use_selection=True,object_types={"MESH"},global_scale=1.0,apply_unit_scale=True,apply_scale_options="FBX_SCALE_NONE",axis_forward="-Z",axis_up="Y",bake_space_transform=True,mesh_smooth_type="FACE",add_leaf_bones=False,use_mesh_modifiers=False)
   most=max(most,len(simplified_tri));count+=1
   print("HOUSE %s triangles=%d hash=%s" % (name,len(simplified_tri),hashlib.sha1(repr((checked,simplified_tri)).encode()).hexdigest()))
   bpy.data.objects.remove(obj);bpy.data.meshes.remove(mesh)
# Unit timber box: reused for posts, bands and later opening frames.
bpy.ops.mesh.primitive_cube_add(size=1,location=(0,0,0))
obj=bpy.context.object;obj.name="HouseTimber"
bevel=obj.modifiers.new("shared_bevel","BEVEL");bevel.width=s.bevel;bevel.segments=1
bpy.ops.object.modifier_apply(modifier=bevel.name)
obj.data.calc_loop_triangles()
timber_geometry=([tuple(v.co) for v in obj.data.vertices],[tuple(t.vertices) for t in obj.data.loop_triangles])
print("HOUSE HouseTimber triangles=%d hash=%s"%(len(timber_geometry[1]),hashlib.sha1(repr(timber_geometry).encode()).hexdigest()))
bpy.ops.export_scene.fbx(filepath=os.path.join(s.out,"HouseTimber.fbx"),use_selection=True,object_types={"MESH"},axis_forward="-Z",axis_up="Y",bake_space_transform=True,add_leaf_bones=False)
count+=1
# One canonical window mesh with frame/shutter/inset material subsets (not separate authored meshes).
# Frame bars are simple closed boxes; the two shutters share the authored feature bevel.
bpy.ops.object.select_all(action="SELECT");bpy.ops.object.delete(use_global=False)
materials=[bpy.data.materials.new(name) for name in ("WindowFrame","WindowShutters","WindowInset")]
parts=[]
def window_box(name,x,y,z,width,height,depth,part,bevel=0):
 bpy.ops.mesh.primitive_cube_add(size=1,location=(-x,-z,y))
 obj=bpy.context.object;obj.name=name;obj.scale=(width,depth,height)
 bpy.ops.object.transform_apply(location=True,rotation=False,scale=True)
 if bevel:
  mod=obj.modifiers.new("shared_feature_bevel","BEVEL");mod.width=bevel;mod.segments=1
  bpy.ops.object.modifier_apply(modifier=mod.name)
 obj.data.materials.append(materials[part]);parts.append(obj)
w=.12;h=.15;f=.05
for sign in (-1,1):
 window_box("frame_jamb",sign*(w+f)*.5,h*.5,.02,f,h+2*f,f,0)
 window_box("frame_lintel",0,h+f*.5 if sign>0 else -f*.5,.02,w,f,f,0)
 window_box("open_shutter",sign*(w*.5+f*1.5),h*.5,.035,f,h,.05,1,min(s.bevel*.1,.01))
# Closed inset: .05 depth, its front at .004 and back buried in plaster. Entire window stays within150 triangles.
window_box("WindowInset",0,h*.5,-.021,w,h,.05,2)
bpy.ops.object.select_all(action="DESELECT")
for obj in parts: obj.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();obj=bpy.context.object;obj.name="HouseWindow"
# Pin material slots to part IDs: the importer addresses these triangle subsets.
old=list(obj.data.materials)
ids=[old[poly.material_index] for poly in obj.data.polygons]
obj.data.materials.clear()
for mat in materials:obj.data.materials.append(mat)
for poly,mat in zip(obj.data.polygons,ids):poly.material_index=materials.index(mat)
obj.data.calc_loop_triangles();tris=len(obj.data.loop_triangles)
if tris>150: raise RuntimeError("window exceeds 150 triangles: %d"%tris)
bpy.ops.export_scene.fbx(filepath=os.path.join(s.out,"HouseWindow.fbx"),use_selection=True,object_types={"MESH"},global_scale=1.0,apply_unit_scale=True,apply_scale_options="FBX_SCALE_NONE",axis_forward="-Z",axis_up="Y",bake_space_transform=True,mesh_smooth_type="FACE",add_leaf_bones=False,use_mesh_modifiers=False)
count+=1
window_geometry=([tuple(v.co) for v in obj.data.vertices],[tuple(t.vertices) for t in obj.data.loop_triangles])
print("HOUSE HouseWindow triangles=%d hash=%s"%(tris,hashlib.sha1(repr(window_geometry).encode()).hexdigest()))
print("HOUSE HouseWindow one mesh, three triangle subsets: %d triangles (budget150)"%tris)
if count>20: raise RuntimeError("piece count exceeds owner's limit")
print("HOUSE EXPORTED %d pieces; largest plaster %d triangles; zero problems; bevel %.4f"%(count,most,s.bevel))
