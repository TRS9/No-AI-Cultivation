"""Reset the fitted cloth lab saved in AlchemistAtelier.blend. Run frames 1-180."""
import bpy
scene=bpy.data.scenes.get('Alchemist fabric simulation')
if scene is None:
 raise RuntimeError('Open AlchemistAtelier.blend containing its fitted cloth lab.')
bpy.context.window.scene=scene
fabric=next(o for o in scene.objects if o.type=='MESH' and any(m.type=='CLOTH' for m in o.modifiers))
cloth=next(m for m in fabric.modifiers if m.type=='CLOTH')
collision=next(o for o in scene.objects if any(m.type=='COLLISION' for m in o.modifiers))
assert cloth.settings.vertex_group_mass in fabric.vertex_groups
assert any(m.type=='ARMATURE' for m in collision.modifiers)
scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT')
fabric.hide_set(False);fabric.select_set(True);bpy.context.view_layer.objects.active=fabric
result={'scene':scene.name,'vertices':len(fabric.data.vertices),'quality':cloth.settings.quality,
        'self_collision':cloth.collision_settings.use_self_collision,'collision':collision.name,
        'waist_pins':cloth.settings.vertex_group_mass,'frames':[scene.frame_start,scene.frame_end]}
