import bpy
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


SOURCE=(_project_root() / 'ArtSource/PrisonAlchemist')
rig=bpy.data.objects['PrisonAlchemist_Rig'];rig.animation_data.action=bpy.data.actions['Idle'];bpy.context.scene.frame_set(1)
scene=bpy.context.scene;scene.render.filepath=str(SOURCE/'PrisonAlchemist_Preview.png')
scene.render.resolution_x=1200;scene.render.resolution_y=1400
scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX'
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'PrisonAlchemist.blend'))
RESULT={'preview':scene.render.filepath}
