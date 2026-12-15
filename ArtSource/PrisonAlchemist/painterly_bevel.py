"""Non-destructive visual revision. Original blend, skeleton and action FBX remain intact."""
import bpy, json
from pathlib import Path
root=Path(__file__).resolve().parents[2]
body=bpy.data.objects['PrisonAlchemist_Body']
rig=bpy.data.objects['PrisonAlchemist_Rig']
rig.animation_data.action=None
for bone in rig.pose.bones:
    bone.rotation_quaternion=(1,0,0,0);bone.location=(0,0,0);bone.scale=(1,1,1)
bpy.context.scene.frame_set(1)
for ob in bpy.context.selected_objects: ob.select_set(False)
body.hide_set(False);body.select_set(True);bpy.context.view_layer.objects.active=body
before=len(body.data.vertices)
# Taper the sleeve's inner support ring into the torso so a lowered arm has a
# rounded shoulder rather than an exposed flat cylindrical cap.
names={g.index:g.name for g in body.vertex_groups}
for vertex in body.data.vertices:
    x=abs(vertex.co.x)
    if .20<x<.34 and any(names[g.group].endswith('UpperArm') for g in vertex.groups):
        factor=.52+.48*max(0,min(1,(x-.22)/.12))
        vertex.co.y*=factor
        vertex.co.z=1.51+(vertex.co.z-1.51)*factor
# Round the sleeve caps, cloth panels and hard accessory edges in rest space.
# Bevel interpolation retains the source UV atlas and deform groups.
mod=body.modifiers.new('Tailored soft edges','BEVEL')
mod.width=.012;mod.segments=3;mod.limit_method='ANGLE';mod.angle_limit=.62
mod.use_clamp_overlap=True
while list(body.modifiers).index(mod)>0:bpy.ops.object.modifier_move_up(modifier=mod.name)
bpy.ops.object.modifier_apply(modifier=mod.name)
for poly in body.data.polygons:poly.use_smooth=True
normals=body.modifiers.new('Tailored weighted normals','WEIGHTED_NORMAL')
normals.keep_sharp=True;normals.weight=30
while list(body.modifiers).index(normals)>0:bpy.ops.object.modifier_move_up(modifier=normals.name)
bpy.ops.object.modifier_apply(modifier=normals.name)
rig.hide_set(False);rig.select_set(True)
destination=root/'Assets/_Project/Art/Characters/PrisonAlchemist/PrisonAlchemistSculpt.fbx'
bpy.ops.export_scene.fbx(filepath=str(destination),use_selection=True,object_types={'ARMATURE','MESH'},
    global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',
    use_armature_deform_only=False,bake_anim=False,path_mode='AUTO',embed_textures=False)
rig.animation_data.action=bpy.data.actions.get('Idle');bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/PrisonAlchemist/PainterlyAlchemist.blend'))
report={'before_vertices':before,'vertices':len(body.data.vertices),'triangles':sum(len(p.vertices)-2 for p in body.data.polygons),
        'unweighted':sum(not v.groups for v in body.data.vertices),'bones':len(rig.data.bones),'export':str(destination)}
(root/'ArtSource/PrisonAlchemist/painterly_mesh_qa.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report))
