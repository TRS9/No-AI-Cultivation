"""A distant willow mesh keeps the sculpted foliage affordable at range."""
import bpy, json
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
collection=bpy.data.collections['Beauty MCP Authored'];hero=bpy.data.objects['HeroWillow']
old=bpy.data.objects.get('HeroWillow_LOD1')
if old:bpy.data.objects.remove(old,do_unlink=True)
lod=hero.copy();lod.data=hero.data.copy();collection.objects.link(lod);lod.name='HeroWillow_LOD1';lod.location=(0,0,0)
bpy.ops.object.select_all(action='DESELECT');lod.select_set(True);bpy.context.view_layer.objects.active=lod
merge=lod.modifiers.new('Weld leaf midribs','WELD');merge.merge_threshold=.0001;bpy.ops.object.modifier_apply(modifier=merge.name)
dec=lod.modifiers.new('Distant leaf silhouette','DECIMATE');dec.ratio=.32;bpy.ops.object.modifier_apply(modifier=dec.name)
bpy.ops.export_scene.fbx(filepath=str(ROOT/'Assets/_Project/Art/Environment/Models/GraphicsBeauty/HeroWillow_LOD1.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
lod.location=(0,10,0)
stats_path=ROOT/'ArtSource/GraphicsBeauty/mesh_qa.json';stats=json.loads(stats_path.read_text());stats[lod.name]={'vertices':len(lod.data.vertices),'triangles':sum(len(p.vertices)-2 for p in lod.data.polygons),'bounds':list(lod.dimensions)};stats_path.write_text(json.dumps(stats,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'ArtSource/GraphicsBeauty/BeautyAssets.blend'),copy=True)
result={'LOD':stats[lod.name],'total_meshes':len(stats),'source_saved':True}
