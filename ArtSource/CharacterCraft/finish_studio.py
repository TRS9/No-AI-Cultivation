"""Configure a textured, editable Blender review studio without changing the exported rest rig."""
import bpy, math
from pathlib import Path
from mathutils import Vector, Quaternion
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


ROOT=(_project_root())
SRC=ROOT/'ArtSource/CharacterCraft';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
scene=bpy.context.scene
for role in ('Player','Guard','Caster','Elder'):
 body=scene.objects[role+'_Body'];rig=body.parent;body.hide_set(False);body.hide_render=False
 for key in body.data.shape_keys.key_blocks:key.value=0
 for side,angle in (('Left',25),('Right',-25)):
  bone=rig.pose.bones[side+'UpperArm'];rest=bone.bone.matrix_local.to_quaternion()
  bone.rotation_quaternion=rest.inverted()@Quaternion(Vector((0,1,0)),math.radians(angle))@rest
 mat=body.data.materials[0];nodes=mat.node_tree.nodes;links=mat.node_tree.links;nodes.clear()
 out=nodes.new('ShaderNodeOutputMaterial');bs=nodes.new('ShaderNodeBsdfPrincipled');links.new(bs.outputs['BSDF'],out.inputs['Surface'])
 for suffix in ('Albedo','Normal','Surface'):
  tex=nodes.new('ShaderNodeTexImage');tex.label=suffix;tex.image=bpy.data.images.load(str(OUT/(role+suffix+'.png')),check_existing=False)
  tex.image.colorspace_settings.name='sRGB' if suffix=='Albedo' else 'Non-Color';tex.image.pack()
  if suffix=='Albedo':links.new(tex.outputs['Color'],bs.inputs['Base Color'])
  elif suffix=='Normal':
   normal=nodes.new('ShaderNodeNormalMap');normal.inputs['Strength'].default_value=.55;links.new(tex.outputs['Color'],normal.inputs['Color']);links.new(normal.outputs['Normal'],bs.inputs['Normal'])
  else:
   split=nodes.new('ShaderNodeSeparateColor');links.new(tex.outputs['Color'],split.inputs['Color']);links.new(split.outputs['Green'],bs.inputs['Metallic'])
   rough=nodes.new('ShaderNodeMath');rough.operation='SUBTRACT';rough.inputs[0].default_value=1;links.new(tex.outputs['Alpha'],rough.inputs[1]);links.new(rough.outputs[0],bs.inputs['Roughness'])
 bs.inputs['Specular IOR Level'].default_value=.28
def area(name,position,energy,size):
 data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.shape='DISK';data.size=size
 obj=bpy.data.objects.new(name,data);scene.collection.objects.link(obj);obj.location=position;obj.rotation_euler=(Vector((0,0,1.1))-obj.location).to_track_quat('-Z','Y').to_euler()
area('Character studio key',(-3,-4,5),800,5)
area('Character studio fill',(4,-2,3),450,4)
area('Character studio rim',(1,3,4),650,3)
world=bpy.data.worlds.new('Character studio atmosphere');world.use_nodes=True;world.node_tree.nodes['Background'].inputs['Color'].default_value=(.12,.16,.21,1);world.node_tree.nodes['Background'].inputs['Strength'].default_value=.5;scene.world=world
cam=bpy.data.cameras.new('Cast review camera');camera=bpy.data.objects.new('Cast review camera',cam);scene.collection.objects.link(camera);camera.location=(3,-9,3.1);camera.rotation_euler=(Vector((0,0,1.02))-camera.location).to_track_quat('-Z','Y').to_euler();cam.type='ORTHO';cam.ortho_scale=5.6;scene.camera=camera
scene.render.engine='BLENDER_EEVEE';scene.render.resolution_x=1800;scene.render.resolution_y=1000;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.filepath=str(SRC/'cast-studio.png')
for screen in bpy.data.screens:
 for area_ui in screen.areas:
  if area_ui.type=='VIEW_3D':
   area_ui.spaces.active.shading.type='MATERIAL';area_ui.spaces.active.region_3d.view_perspective='CAMERA'
bpy.context.view_layer.update();bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'CharacterCraft.blend'),copy=True)
bpy.ops.render.render(write_still=True)
result={'studio':str(SRC/'CharacterCraft.blend'),'preview':str(SRC/'cast-studio.png')}
