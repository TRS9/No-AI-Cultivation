"""Rebuild only the extractor from the canonical workshop authoring source."""
from pathlib import Path
source=Path(__file__).with_name('build_workshop.py').read_text()
exec(source[:source.index('# Rounded refractory kiln')])
exec(source[source.index('# Extractor with'):source.index('# Storage:')])
world=scene.world or bpy.data.worlds.new('Extractor Studio');scene.world=world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.12,.16,.20,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.5
for name,p,power,size in [('Key',(4,-4,8),1300,5),('Fill',(11,2,6),1000,4)]:
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.size=size
    o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=p;o.rotation_euler=(Vector((7,0,1.3))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(12,-7,6));camera=bpy.context.object
camera.rotation_euler=(Vector((7,0,1.3))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=5.2;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=1000;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.render.filepath=str(SOURCE/'Extractor-Open-Base.png')
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'ExtractorOpenBase.blend'))
bpy.ops.render.render(write_still=True)
