import bpy
from pathlib import Path
source=Path(__file__).with_name('ShoreProps.blend')
bpy.ops.wm.open_mainfile(filepath=str(source))
bpy.context.scene.unit_settings.system='METRIC'
for name,pos in {'LakeJetty':(0,0,0),'ShoreReeds':(5,0,0),'TrailMarker':(7,0,0),'FloatingLog':(5,3,.4)}.items():
 obj=bpy.data.objects.get(name);obj.hide_set(False);obj.location=pos
bpy.ops.wm.save_as_mainfile(filepath=str(source))
