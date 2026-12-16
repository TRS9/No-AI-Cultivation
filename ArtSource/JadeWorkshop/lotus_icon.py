import bpy,math
from mathutils import Vector
from pathlib import Path
s=bpy.context.scene
for m in bpy.data.materials:
 if not m.node_tree: m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF')
 if p:
  p.inputs['Base Color'].default_value=m.diffuse_color
  p.inputs['Metallic'].default_value=m.metallic
  p.inputs['Roughness'].default_value=.32
for o in s.objects:o.hide_render=o.name not in ['LotusBasin','Decoction','StatusLens']
s.render.engine='CYCLES';s.cycles.samples=10;s.cycles.use_denoising=True
s.render.film_transparent=True;s.render.resolution_x=s.render.resolution_y=512;s.render.resolution_percentage=100
s.world=bpy.data.worlds.new("Sky");s.world.color=(.5,.58,.64)
for pos,w in [((-3,-4,6),520),((1,4,4),620),((4,-1,2),160)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=w;o.data.size=4;o.rotation_euler=(Vector((0,0,.7))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(3,-6,5.4));o=bpy.context.object;s.camera=o;o.data.type='ORTHO';o.data.ortho_scale=3.98
o.rotation_euler=(Vector((0,0,.74))-o.location).to_track_quat('-Z','Y').to_euler()
s.render.filepath=str(Path.cwd()/'Assets/_Project/Art/UI/Icons/Buildings/MedicineBath.png')
bpy.ops.render.render(write_still=True)
