"""Cycles contact-occlusion bake for the authored UV0, packed into surface B."""
import bpy, numpy as np, json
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


ROOT=(_project_root())
SRC=ROOT/'ArtSource/CharacterCraft';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
scene=bpy.context.scene;previous_engine=scene.render.engine;scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.device='CPU'
scene.render.bake.margin=12;report=[]
try:
 for role in ('Player','Guard','Caster','Elder'):
  (SRC/'ao-progress.json').write_text(json.dumps({'role':role,'stage':'baking contact occlusion'}))
  body=scene.objects[role+'_Body'];body.hide_set(False);body.hide_render=False
  if body.data.shape_keys:
   for key in body.data.shape_keys.key_blocks:key.value=0
  bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
  body.data.uv_layers.active_index=0
  target=bpy.data.images.new(role+'ContactAO',width=1024,height=1024,alpha=True);target.colorspace_settings.name='Non-Color'
  material=body.data.materials[0];node=material.node_tree.nodes.new('ShaderNodeTexImage');node.image=target;material.node_tree.nodes.active=node
  bpy.ops.object.bake(type='AO',margin=12,use_clear=True)
  target.filepath_raw=str(SRC/(role+'ContactAO.png'));target.file_format='PNG';target.save()
  ao=np.array(target.pixels[:],dtype=np.float32).reshape(1024,1024,4)[:,:,0]
  # Occlusion is restrained to preserve anime skin and avoid dirty cloth shadows.
  ao=.72+.28*np.clip(ao,0,1)
  mask=bpy.data.images.load(str(OUT/(role+'Surface.png')),check_existing=False);mask.colorspace_settings.name='Non-Color'
  pixels=np.array(mask.pixels[:],dtype=np.float32).reshape(2048,2048,4)
  pixels[:,:,2]=np.repeat(np.repeat(ao,2,axis=0),2,axis=1)
  mask.pixels.foreach_set(pixels.ravel());mask.filepath_raw=str(OUT/(role+'Surface.png'));mask.file_format='PNG';mask.save()
  material.node_tree.nodes.remove(node)
  report.append({'role':role,'bake':'Cycles AO','resolution':1024,'samples':16,'min':float(ao.min()),'max':float(ao.max())})
finally:
 scene.render.engine=previous_engine
 for role in ('Player','Guard','Caster','Elder'):scene.objects[role+'_Body'].hide_set(False)
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'CharacterCraft.blend'),copy=True)
(SRC/'occlusion-audit.json').write_text(json.dumps(report,indent=2));(SRC/'ao-progress.json').write_text('{"stage":"complete"}')
result={'contactOcclusion':report}
