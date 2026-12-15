"""Contact-driven gait clips for the longer robe, authored in Blender."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector,Quaternion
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


ROOT=(_project_root());SRC=ROOT/'ArtSource/AlchemistAtelier';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
scene=bpy.context.scene;rig=bpy.data.objects[scene['rig']];body=bpy.data.objects[scene['low_body']]
def reset():
 for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.matrix_basis.identity()
def turn(name,axis,angle):
 p=rig.pose.bones[name];local=p.bone.matrix_local.to_3x3().inverted()@Vector(axis);p.rotation_quaternion=p.rotation_quaternion@Quaternion(local,math.radians(angle))
def pose(t,run):
 reset();phase=t*math.tau;s=math.sin(phase);height=-.08 if run else -.09
 p=rig.pose.bones['Hips'];p.location=p.bone.matrix_local.to_3x3().inverted()@Vector((0,0,height))
 turn('Chest',(1,0,0),-6 if run else -1.5);turn('Chest',(0,0,1),2.4*s)
 for side,label in ((1,'Left'),(-1,'Right')):
  turn(label+'UpperArm',(0,1,0),side*77);turn(label+'LowerArm',(0,0,1),-side*(54 if run else 18))
  for finger in ('Index','Middle','Ring','Little'):
   for suffix,angle in (('Proximal',12),('Intermediate',16),('Distal',8)):turn(label+finger+suffix,(0,0,1),-side*angle)
  u=(t+(0 if side>0 else .5))%1;stance=.4 if run else .6;span=.82 if run else .76
  if u<stance:y=-span/2+span*u/stance;z=.135
  else:
   progress=(u-stance)/(1-stance);ease=progress*progress*(3-2*progress);y=span/2-span*ease;z=.135+(.14 if run else .075)*math.sin(math.pi*progress)
  a=math.hypot(.47,.012);b=math.hypot(.405,.012);down=1.01+height-z;d=min(a+b-.002,max(abs(a-b)+.002,math.hypot(y,down)))
  phi=math.atan2(y,down);alpha=math.acos(max(-1,min(1,(a*a+d*d-b*b)/(2*a*d))));knee=math.pi-math.acos(max(-1,min(1,(a*a+b*b-d*d)/(2*a*b))))
  upper=math.degrees(phi-alpha)-math.degrees(math.atan2(-.012,.47));lower=math.degrees(knee)-(math.degrees(math.atan2(.012,.405))-math.degrees(math.atan2(-.012,.47)))
  turn(label+'UpperLeg',(1,0,0),upper);turn(label+'LowerLeg',(1,0,0),lower);turn(label+'Foot',(1,0,0),-upper-lower)
  turn(label+'UpperArm',(0,0,1),side*(29 if run else 22)*math.sin(math.tau*u))
rig.animation_data_create();rig.animation_data.action=None
for track in list(rig.animation_data.nla_tracks):rig.animation_data.nla_tracks.remove(track)
clips=[]
for name,end,start,run in (('AtelierWalk',25,1,False),('AtelierRun',21,33,True)):
 action=bpy.data.actions.new(name);action.use_fake_user=True;rig.animation_data.action=action
 for frame in range(1,end+1):
  scene.frame_set(frame);pose((frame-1)/(end-1),run)
  for bone in rig.pose.bones:
   if bone.name.startswith('Spring_'):continue
   bone.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=bone.name)
   if bone.name=='Hips':bone.keyframe_insert(data_path='location',frame=frame,group=bone.name)
 rig.animation_data.action=None;track=rig.animation_data.nla_tracks.new();track.name=name;strip=track.strips.new(name,start,action);strip.extrapolation='NOTHING';strip.blend_type='REPLACE';strip.use_auto_blend=False
 clips.append({'name':name,'frames':end,'fps':30,'contact_speed':(.82/(.4*(20/30))) if run else (.76/(.6*.8)),'foot_lift':.14 if run else .075})
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);body.hide_set(False);body.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(OUT/'AtelierMotion.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=True,bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
body.data.shape_keys.key_blocks['Blink'].value=0;scene.frame_start=1;scene.frame_end=53;scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));(SRC/'motion-report.json').write_text(json.dumps(clips,indent=2));result={'clips':clips}
