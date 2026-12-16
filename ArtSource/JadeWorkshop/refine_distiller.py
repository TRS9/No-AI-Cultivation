"""Rebuild only the distiller FBX, preserving the original mesh naming sequence."""
from pathlib import Path
import bpy

builder = Path(__file__).with_name('build_workshop.py')
source = builder.read_text(encoding='utf-8')
source = source.split('# Studio scene for inspection;')[0]
# Build the full set in memory to preserve Blender's stable object name suffixes;
# only the repaired distiller is written into Unity's asset folder.
source = source.replace('    bpy.ops.export_scene.fbx(', "    if name == 'Distiller': bpy.ops.export_scene.fbx(")
exec(compile(source, str(builder), 'exec'), {'__file__': str(builder), '__name__': '__main__'})
bpy.ops.wm.save_as_mainfile(filepath=str(builder.with_name('DistillerRefined.blend')))
print('Re-exported Distiller.fbx with a continuous alembic-to-cooling-coil connection.')
