"""Keep the apron and its equipment together as one articulated cloth panel."""
import bpy,json
from pathlib import Path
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
scene=bpy.context.scene;rig=bpy.data.objects[scene['rig']];body=bpy.data.objects[scene['low_body']]
manifest=json.loads((SRC/'model-report.json').read_text())['parts']
cloth={i+1 for i,p in enumerate(manifest) if any(k in p['name'] for k in ('utility apron','apron embroidered','apron corner','dried','herb bundle'))}
gear={i+1 for i,p in enumerate(manifest) if any(k in p['name'] for k in ('sealed glass vial','cork stopper','glass reflection stroke','vial leather retaining'))}
# Export the bind pose without evaluating an NLA gait.
tracks=list(rig.animation_data.nla_tracks) if rig.animation_data else []
for track in tracks:track.mute=True
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
for i,z in enumerate((1.092,.982,.872)):
 bone=rig.data.edit_bones['Spring_Sash_'+str(i)];bone.head=(0,-.195,z);bone.tail=(0,-.195,z-.110)
bpy.ops.object.mode_set(mode='OBJECT')
lods=[body]+[o for o in scene.objects if o.name in ('Atelier_Player_Medium','Atelier_Player_Far')]
for obj in lods:
 touched={v for face,part in zip(obj.data.polygons,obj.data.attributes['Part'].data) if part.value in cloth|gear for v in face.vertices}
 rigid={v for face,part in zip(obj.data.polygons,obj.data.attributes['Part'].data) if part.value in gear for v in face.vertices}
 for index in touched:
  vertex=obj.data.vertices[index]
  for g in list(vertex.groups):obj.vertex_groups[g.group].remove([index])
  if index in rigid:weights={'Spring_Sash_1':1}
  else:
   t=max(0,min(3,(1.092-vertex.co.z)/.330*3))
   if t<1:weights={'Hips':1-t,'Spring_Sash_0':t}
   elif t<2:weights={'Spring_Sash_0':2-t,'Spring_Sash_1':t-1}
   else:weights={'Spring_Sash_1':3-t,'Spring_Sash_2':t-2}
  for name,value in weights.items():
   if value>1e-5:(obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)).add([index],value,'REPLACE')
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for obj in lods:obj.hide_set(False);obj.select_set(True);obj.data.shape_keys.key_blocks['Blink'].value=0
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
for track in tracks:track.mute=False
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);body.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(OUT/'AtelierMotion.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=True,bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
for obj in lods:obj.data.shape_keys.key_blocks['Blink'].value=0
scene.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));result={'apron':'single centre chain','gear':'rigid attachment to apron chain','bones':len(rig.data.bones)}
