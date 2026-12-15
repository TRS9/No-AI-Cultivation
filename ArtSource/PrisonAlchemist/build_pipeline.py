"""Run in Blender after opening PreCharacterWorkspace.blend to rebuild cleanly.
The default scene is preserved; the character gets its own studio scene.
"""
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


source=(_project_root() / 'ArtSource/PrisonAlchemist')
for filename in ['build_character.py','refine_weights.py','refine_silhouette.py',
                 'final_fit.py','shoulder_seam.py','coat_weights.py','animate_gameplay.py',
                 'optimize_character.py','export_character.py']:
    exec(compile((source/filename).read_text(encoding='utf-8'),str(source/filename),'exec'),globals())
