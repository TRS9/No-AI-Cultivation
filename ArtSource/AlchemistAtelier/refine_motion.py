"""Full motion library: anatomical IK, foot rolls, counter-rotation, asymmetric flight."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector,Quaternion,Matrix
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


ROOT=(_project_root());SRC=ROOT/'ArtSource/AlchemistAtelier';OLD=ROOT/'ArtSource/PrisonAlchemist';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
sc=bpy.context.scene;targetrig=bpy.data.objects[sc['rig']];targetbody=bpy.data.objects[sc['low_body']]
base=(OLD/'animate_character.py').read_text().split('rig.animation_data_create()')[0]
exec(compile(base[base.index('def reset_pose():'):],'anatomical_helpers','exec'))
actions=(OLD/'add_action_clips.py').read_text();helpers=actions[actions.index('UPPER, LOWER ='):actions.index('DEFINITIONS =')];exec(compile(helpers,'arm_and_leg_ik','exec'))
rig=targetrig;body=targetbody;scene=sc
exec(compile(actions[actions.index('def clamp_to_floor():'):actions.index('def selected():')],'floor_contact','exec'))
def grip(label,curl):
 # The palms lie in XY in the rest pose. Curl through their thickness (Z),
 # rather than bending the fingers sideways across the palm.
 s=side_of(label)
 for finger,factor in [('Index',.82),('Middle',1),('Ring',1.12),('Little',1.22)]:
  for suffix,deg in [('Proximal',15),('Intermediate',22),('Distal',12)]:
   n=label+finger+suffix;rig.pose.bones[n].rotation_quaternion=Quaternion();turn(n,(0,1,0),s*deg*curl*factor)
 for suffix,deg in [('Proximal',12),('Intermediate',17),('Distal',12)]:
  n=label+'Thumb'+suffix;rig.pose.bones[n].rotation_quaternion=Quaternion();turn(n,(0,1,0),s*deg*curl)
 turn(label+'ThumbProximal',(0,0,1),s*18*curl)
def leg_target(label,y,z):
 solve_leg(label,(side_of(label)*.115,y,z),(0,-1,0));orient_foot(label,0,0)
def neutral():
 reset_pose()
 for s,label in ((1,'Left'),(-1,'Right')):
  solve_arm(label,(s*.305,-.016,.983),(s,.25,-.3));grip(label,.85)
def gait(t,run):
 neutral();p=t*math.tau;stance=.46 if run else .60;span=1.02 if run else .82
 hip_offset((-.16-.024*math.sin(2*p)) if run else (-.10+.012*math.cos(2*p-1.2)))
 hips=rig.pose.bones['Hips'];hips.location+=hips.bone.matrix_local.to_3x3().inverted()@Vector((.010*math.sin(p),0,0))
 turn('Hips',(0,0,1),(5.5 if run else 4.0)*math.sin(p));turn('Hips',(0,1,0),(2 if run else 1.4)*math.sin(p))
 torso(pitch=(9+2.2*math.sin(2*p-.5)) if run else (2+1.1*math.sin(2*p-.5)),yaw=-(12 if run else 8)*math.sin(p),roll=-(2.4 if run else 1.6)*math.sin(p));look(pitch=-4 if run else -1,yaw=3*math.sin(p))
 for s,label in ((1,'Left'),(-1,'Right')):
  u=(t+(0 if s>0 else .5))%1
  if u<stance:
   v=u/stance;y=-span/2+span*v;z=.135+.025*ss((v-.78)/.22);pitch=curve(v,[(0,-7 if not run else 2),(.14,0),(.75,0),(1,15)])
  else:
   v=(u-stance)/(1-stance);vel=span/stance*(1-stance)
   y=(2*v**3-3*v*v+1)*span/2+(v**3-2*v*v+v)*vel+(-2*v**3+3*v*v)*(-span/2)+(v**3-v*v)*vel
   z=.135+(.18 if run else .085)*math.sin(math.pi*v)**1.3+.025*(1-v)**2;pitch=curve(v,[(0,15),(.35,8),(.75,-6),(1,2 if run else -7)])
  solve_leg(label,(s*.115,y,z),(0,-1,0));orient_foot(label,s*2,pitch)
  # Shoulder roll stays anatomical, elbow flexion varies gently over the cycle.
  for part in ('UpperArm','LowerArm'):rig.pose.bones[label+part].rotation_quaternion=Quaternion()
  turn(label+'UpperArm',(0,1,0),s*82);turn(label+'UpperArm',(0,0,1),s*(26 if run else 15)*math.cos(math.tau*u))
  turn(label+'LowerArm',(0,0,1),-s*((72+10*math.sin(math.tau*u+.3)) if run else 17+7*math.sin(math.tau*u+.3)));turn(label+'Shoulder',(0,0,1),s*(3 if run else 1.5)*math.cos(math.tau*u));hand_flex(label,3*math.sin(math.tau*u));grip(label,1.35 if run else .85)
def flight(name,t):
 neutral()
 if name=='Jump':
  tuck=curve(t,[(0,0),(.16,.15),(.6,1),(1,.75)]);torso(pitch=4+2*tuck);look(pitch=-3)
  for s,label in ((1,'Left'),(-1,'Right')):
   legs_bend(label,-(12+18*tuck)*(1 if s==1 else .6),18+30*tuck*(1 if s==1 else .7),-5-10*tuck)
   solve_arm(label,(s*.29,-.12-.12*tuck,1.10+.16*tuck),(s,.25,-.6))
 elif name=='Fall':
  for s,label in ((1,'Left'),(-1,'Right')):
   legs_bend(label,-12 if s==1 else -4,28 if s==1 else 17,-4);solve_arm(label,(s*.36,-.035,1.13+.01*math.sin(math.tau*t)),(s,.25,-.5))
  torso(pitch=3);look(pitch=6)
 else:
  compress=curve(t,[(0,.08),(.2,1),(.5,.55),(.82,.06),(1,0)]);hip_offset(-.13*compress)
  for s,label in ((1,'Left'),(-1,'Right')):solve_leg(label,(s*.115,0,.135),(0,-1,0));orient_foot(label,s*2,0);solve_arm(label,(s*(.305+.025*compress),-.08*compress,.983+.08*compress),(s,.2,-.5))
  torso(pitch=9*compress);look(pitch=-3*compress)
definitions={'Idle':(91,True),'Walk':(31,True),'Run':(25,True),'Jump':(13,False),'Fall':(31,True),'Land':(14,False),'Attack':(16,False),'Attack2':(17,False),'HeavyCharge':(37,True),'HeavyAttack':(20,False),'Interact':(20,False),'Mine':(27,False),'DrinkPill':(30,False),'Cast':(23,False),'Dodge':(16,False),'QiLeap':(24,False),'Breakthrough':(48,False),'GetUp':(40,False),'IdleFidget':(76,False),'IdleLook':(100,False),'IdleStretch':(100,False),'Meditate':(121,True),'Craft':(49,True),'Hurt':(13,False),'Death':(40,False),'TurnLeft':(20,False),'TurnRight':(20,False),'Pivot':(18,False)}
def motion(name,t):
 if name in ('Walk','Run'):gait(t,name=='Run');return
 if name in ('Jump','Fall','Land'):flight(name,t);return
 if name in ('IdleLook','IdleStretch'):
  neutral();pulse=math.sin(math.pi*t)**2;hip_offset(-.012*pulse)
  if name=='IdleLook':
   torso(pitch=3*pulse,yaw=5*pulse);look(pitch=8*pulse,yaw=curve(t,[(0,0),(.28,-20),(.64,17),(1,0)]));solve_arm('Right',(-.24,-.13*pulse-.016,.983+.13*pulse),(-1,.25,-.4));grip('Right',.85)
  else:
   torso(pitch=-3*pulse,yaw=2*pulse);look(pitch=-6*pulse)
   for s,label in [(1,'Left'),(-1,'Right')]:solve_arm(label,(s*(.305+.12*pulse),-.02+.025*pulse,.983+.40*pulse),(s,.3,-.2));grip(label,.85*(1-pulse)+.2*pulse)
  return
 if name in ('Idle','Hurt','Death','Craft','TurnLeft','TurnRight','Pivot'):
  neutral();phase=math.tau*t
  if name=='Idle':
   torso(pitch=1.2*math.sin(phase),yaw=.8*math.sin(phase),roll=.4*math.cos(phase));look(pitch=-.55*math.sin(phase),yaw=1.3*math.sin(phase));hip_offset(.0025*math.sin(phase));turn('Chest',(0,1,0),.3*math.cos(phase))
  elif name=='Hurt':torso(pitch=-8*math.sin(math.pi*t),yaw=4*math.sin(math.pi*t));look(pitch=-5*math.sin(math.pi*t))
  elif name=='Death':
   f=curve(t,[(0,0),(.18,.12),(.55,.7),(1,1)]);turn('Hips',(1,0,0),82*f);torso(pitch=15*f);look(pitch=12*f)
  elif name=='Craft':
   torso(pitch=3);look(pitch=8)
   for s,label in ((1,'Left'),(-1,'Right')):solve_arm(label,(s*.14,-.33+.025*math.sin(phase+s),1.16+.024*math.cos(phase+s)),(s,.25,-.6));grip(label,.4)
  else:
   s=-1 if name=='TurnLeft' else 1;pivot=name=='Pivot';pulse=math.sin(math.pi*t);torso(pitch=5*pulse if pivot else 0,yaw=s*8*pulse);look(yaw=s*12*pulse)
   hip_offset(-.035*pulse)
   for side,label in ((1,'Left'),(-1,'Right')):
    solve_leg(label,(side*.115,-.07*pulse*side*s,.135+.035*pulse*max(0,side*s)),(0,-1,0));orient_foot(label,side*2+s*16*pulse,0)
 else:
  action_pose(name,t)
  # Preserve anatomical action contacts while reducing abrupt head/chest extremes.
  for n in ('Head','Neck','Chest'):
   q=rig.pose.bones[n].rotation_quaternion.copy();rig.pose.bones[n].rotation_quaternion=Quaternion().slerp(q,.85)
 if name in ('Death','GetUp','Dodge','Meditate'):clamp_to_floor()
rig.animation_data_create();rig.animation_data.action=None
for track in list(rig.animation_data.nla_tracks):rig.animation_data.nla_tracks.remove(track)
start=1;report=[]
for name,(end,loop) in definitions.items():
 action=bpy.data.actions.new('Refined_'+name);action.use_fake_user=True;rig.animation_data.action=action
 for frame in range(1,end+1):
  scene.frame_set(frame);motion(name,(frame-1)/(end-1))
  for bone in rig.pose.bones:
   if bone.name.startswith('Spring_'):continue
   bone.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=bone.name)
   if bone.name=='Hips':bone.keyframe_insert(data_path='location',frame=frame,group=bone.name)
 rig.animation_data.action=None;track=rig.animation_data.nla_tracks.new();track.name='Refined_'+name;strip=track.strips.new('Refined_'+name,start,action);strip.extrapolation='NOTHING';strip.blend_type='REPLACE';strip.use_auto_blend=False
 report.append({'name':name,'frames':end,'loop':loop,'duration':(end-1)/30});start+=end+4
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);body.hide_set(False);body.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(OUT/'RefinedMotion.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=True,bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
body.data.shape_keys.key_blocks['Blink'].value=0;scene.frame_start=1;scene.frame_end=start;scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));(SRC/'refined-motion-report.json').write_text(json.dumps(report,indent=2));result={'clips':len(report),'definitions':report}
