"""Lay the upper bang roots over the crown while preserving each lock's volume."""
import bpy,math,numpy as np
from pathlib import Path
from mathutils import Vector
def _project_root():
    # Also works when a script is executed via Blender's text editor or MCP.
    import bpy
    import sys
    script = Path(sys._getframe().f_code.co_filename)
    for start in (script, Path(bpy.data.filepath), Path.cwd()):
        for folder in (start, *start.parents):
            if (folder / "ProjectSettings/ProjectVersion.txt").is_file():
                return folder.resolve()
    raise RuntimeError("Run from the Unity project or open a blend file under ArtSource.")


ROOT=(_project_root());SRC=ROOT/'ArtSource/AlchemistAtelier';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
sc=next(s for s in bpy.data.scenes if s.get('low_body')=='Atelier_Player_Body');bpy.context.window.scene=sc
if sc.get('fringe_root_revision'):raise RuntimeError('Fringe roots already laid')
sc.frame_set(0);rig=bpy.data.objects[sc['rig']];body=bpy.data.objects[sc['low_body']]
for p in rig.pose.bones:p.matrix_basis.identity()
lods=[body,bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']];parts=[80,81,82,85,86]
for ob in lods:
 me=ob.data;tags={}
 for p,a in zip(me.polygons,me.attributes['Part'].data):
  for i in p.vertices:tags[i]=a.value
 for part in parts:
  ids=[i for i,p in tags.items() if p==part];points=[me.vertices[i].co.copy() for i in ids]
  for i,p in zip(ids,points):
   if p.z<1.950:continue
   near=sorted(points,key=lambda a:abs(a.z-p.z))[:max(10,len(points)//30)]
   cx=sum(a.x for a in near)/len(near);cy=sum(a.y for a in near)/len(near)
   target=.029-.111*math.sqrt(max(0,1-(cx/.1333)**2-((p.z-1.890)/.123)**2))-.008
   t=max(0,min(1,(p.z-1.950)/.035));t=t*t*(3-2*t)
   for key in me.shape_keys.key_blocks:key.data[i].co.y+=(target-cy)*t
   me.vertices[i].co=me.shape_keys.key_blocks['Basis'].data[i].co
 me.normals_split_custom_set([(0,0,0)]*len(me.loops));me.update()
sc['fringe_root_revision']=1;bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for ob in lods:ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
# The cloth lab shares the same visible hair shape without changing its cloth.
lab=bpy.data.objects['ClothLab body collision and solid costume'];tags={}
for p,a in zip(lab.data.polygons,lab.data.attributes['Part'].data):
 for i in p.vertices:tags[i]=a.value
for part in parts:
 ref=set(i for p,a in zip(body.data.polygons,body.data.attributes['Part'].data) if a.value==part for i in p.vertices)
 points=[body.data.vertices[i].co for i in ref]
 for i,p in tags.items():
  if p==part:
   co=lab.data.vertices[i].co;nearest=min(points,key=lambda p:(p.x-co.x)**2+(p.z-co.z)**2)
   for key in lab.data.shape_keys.key_blocks:key.data[i].co.y=nearest.y
   co.y=nearest.y
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));result={'roots_laid_over_crown':True}
