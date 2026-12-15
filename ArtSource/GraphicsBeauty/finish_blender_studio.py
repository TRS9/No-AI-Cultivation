import bpy
from mathutils import Vector
from pathlib import Path
scene=bpy.data.scenes['Anime Character Atelier'];bpy.context.window.scene=scene
bpy.ops.object.select_all(action='DESELECT')
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  space=area.spaces.active;space.shading.type='SOLID';space.shading.light='STUDIO';space.shading.color_type='TEXTURE'
  space.shading.show_shadows=True;space.shading.show_cavity=True;space.overlay.show_floor=False
  space.region_3d.view_location=Vector((0,0,1.1));space.region_3d.view_distance=5.7
  space.region_3d.view_rotation=Vector((-.2,6,-1.1)).to_track_quat('-Z','Y');space.region_3d.view_perspective='PERSP'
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


path=(_project_root() / 'ArtSource/GraphicsBeauty/AnimeCast.blend')
bpy.ops.wm.save_as_mainfile(filepath=str(path),copy=True)
result={'studio':scene.name,'source':str(path),'original_scene_retained':'Scene' in bpy.data.scenes}
