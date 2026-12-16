import bpy, math, random
from math import sin,cos,pi,tau
from mathutils import Vector
from pathlib import Path
root=Path.cwd()
if not (root/'Assets/_Project').exists(): root=Path(bpy.data.filepath).parents[2]
assert (root/'Assets/_Project').exists() and bpy.app.background
bpy.ops.wm.read_factory_settings(use_empty=True)
mats={}
for k,c in dict(Iron='182931',Stone='546761',Bronze='bc7335',Ivory='f6d69a',Wood='60291e',Porcelain='196d5b',Qi='5affd2',Liquid='2ec3a2',Leaf='95d83e',Stem='30643b',Flower='fff3af',Red='c43821').items():
 m=bpy.data.materials.new(k);m.diffuse_color=tuple((int(c[i:i+2],16)/255)**2.2 for i in [0,2,4])+(1,);m.metallic=.55 if k in ['Bronze','Iron'] else .08;m.roughness=.32;mats[k]=m
parts=[]; models=[]
def part(m,loc,rot=(0,0,0),bevel=0):
 o=bpy.context.object;o.location=loc;o.rotation_euler=rot;o.data.materials.append(mats[m])
 if bevel:
  mod=o.modifiers.new('Edges','BEVEL');mod.width=bevel;mod.segments=2
  bpy.ops.object.modifier_apply(modifier=mod.name)
 parts.append(o)
def box(m,p,s,rz=0,b=.014,ry=0):
 bpy.ops.mesh.primitive_cube_add(size=1);o=bpy.context.object
 for v in o.data.vertices:
  for i in range(3):v.co[i]*=s[i]
 part(m,p,(0,ry,rz),b)
def ring(m,r,z,w,p=(0,0),rot=(0,0,0),n=48):
 bpy.ops.mesh.primitive_torus_add(major_segments=n,minor_segments=8,major_radius=r,minor_radius=w)
 part(m,(*p,z),rot)
def drum(m,r,z,h,p=(0,0),rot=(0,0,0),n=48):
 bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=h)
 part(m,(*p,z),rot,min(.015,h*.2))
def leaf(m,p,s,a=0,t=0):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=10,ring_count=6,radius=1)
 for v in bpy.context.object.data.vertices:
  for i in range(3):v.co[i]*=s[i]
 part(m,p,(0,t,a))
def bowl(m,profile):
 vs=[];fs=[];n=64
 for i in range(n):
  a=tau*i/n
  for r,z in profile:vs.append((r*cos(a),r*sin(a),z))
 k=len(profile)
 for i in range(n):
  for j in range(k):
   u=i*k;v=((i+1)%n)*k;l=(j+1)%k
   fs.append((u+j,v+j,v+l,u+l))
 mesh=bpy.data.meshes.new(m);mesh.from_pydata(vs,[],fs);mesh.update()
 o=bpy.data.objects.new(m,mesh);bpy.context.collection.objects.link(o);o.data.materials.append(mats[m]);parts.append(o)
def finish(name):
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();o=bpy.context.object
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 o.name=name;o.data.name=name
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False)
 bpy.ops.uv.smart_project(angle_limit=1.04,island_margin=.002)
 bpy.ops.object.mode_set(mode='OBJECT')
 models.append(o);parts.clear()
# Vessel and carved foot
for mat,r,z,h in [('Stone',1.51,.10,.2),('Bronze',1.45,.22,.07),('Iron',1.33,.30,.15),('Bronze',1.38,.38,.06)]:
 drum(mat,r,z,h,n=16)
bowl('Porcelain',[(1.28,.33),(1.44,.52),(1.54,.99),(1.6,1.08),(1.58,1.16),(1.38,1.16),(1.33,1.07),(1.18,.35)])
for m,r,z,w in [('Bronze',1.45,.53,.04),('Ivory',1.49,.74,.018),('Bronze',1.55,1,.046),('Bronze',1.58,1.14,.047),('Ivory',1.37,1.14,.029),('Qi',1.53,.92,.013)]:ring(m,r,z,w)
for i in range(16):
 a=tau*i/16;x,y=cos(a),sin(a)
 box('Bronze',(1.493*x,1.493*y,.735),(.06,.18,.18),a,.012,0)
 leaf('Ivory',(1.54*x,1.54*y,.735),(.035,.065,.09),a)
 for j in [-1,1]:
  f=a+j*.106;leaf('Bronze',(1.47*cos(f),1.47*sin(f),.64),(.036,.16,.042),f)
# steps and side handles
for i in range(3):
 y=-1.74+.19*i;h=.19*(i+1)
 box('Stone',(0,y,h/2),(1.38-i*.13,.43,h),b=.035)
 box('Bronze',(0,y-.215,h-.06),(1.32-i*.13,.03,.044))
for x in [-1,1]:
 ring('Bronze',.27,1.19,.052,(x*1.52,0),(0,pi/2,0),28)
 for y in [-.24,.24]:drum('Iron',.095,1.17,.145,(x*1.48,y),n=12)
# jade screen and water inlet
for i in range(-2,3):
 a=pi/2+i*.205;h=1.86-.21*abs(i)
 box('Iron',(1.47*cos(a),1.47*sin(a),h/2),(.26,.285,h),a,.035)
 box('Bronze',(1.47*cos(a),1.47*sin(a),h),(.32,.33,.09),a)
 box('Qi',(1.327*cos(a),1.327*sin(a),h-.23),(.025,.055,.32),a,.008)
for m,y,r,d in [('Bronze',1.62,.24,.31),('Iron',1.79,.18,.10),('Bronze',1.85,.21,.08),('Iron',1.893,.14,.012)]:
 drum(m,r,.83,d,(0,y),(pi/2,0,0),24)
ring('Bronze',.245,1.68,.04,(0,1.21),(pi/2,0,0))
for j in range(5):
 a=tau*j/5
 leaf('Porcelain',(.64+.17*cos(a),-.25+.17*sin(a),1.045),(.20,.11,.025),a)
for j in range(8):
 a=tau*j/8
 leaf('Ivory',(.64+.12*cos(a),-.25+.12*sin(a),1.1),(.14,.059,.046),a,-.4)
leaf('Bronze',(.64,-.25,1.135),(.085,.085,.08))
finish('LotusBasin')
drum('Liquid',1.35,1.01,.04)
for r in [.17,.325,.49]:ring('Qi',r,1.032,.008,(-.37,.42))
finish('Decoction')
leaf('Qi',(0,1.215,1.68),(.18,.09,.18))
finish('StatusLens')
# wrecked travelling coffer
box('Iron',(0,0,.09),(1.25,.84,.16))
for x in [-1,1]:
 box('Wood',(.55*x,0,.405),(.1,.8,.55))
 box('Bronze',(.55*x,0,.68),(.15,.86,.06))
 ring('Bronze',.108,.43,.021,(x*.624,0),(0,pi/2,0),18)
 for y in [-1,1]:
  box('Bronze',(.565*x,.386*y,.37),(.11,.11,.645))
  box('Iron',(.38*x,.395*y,.385),(.09,.06,.57))
for y in [-1,1]:
 for j in range(3):box('Wood',(0,y*.356,.245+j*.164),(1.08,.085,.156))
 box('Bronze',(0,.39*y,.68),(1.22,.092,.055))
for i in range(4):box('Wood',(-.78+i*.49,.56,.05),(.17,.95,.1),-.6+i*.25)
finish('RelicCoffer')
for i in range(-3,4):
 z=.866-.012*i*i
 box('Porcelain',(0,i*.125,z),(1.26,.131,.12))
 for x in [-.38,.38]:box('Bronze',(x,i*.125,z+.075),(.105,.135,.045))
for y in [-1,1]:
 box('Red',(0,.45*y,.65),(.155,.026,.38))
 ring('Bronze',.129,.66,.032,(0,.47*y),(pi/2,0,0),16)
 leaf('Qi',(0,.49*y,.66),(.09,.04,.09))
for i in [-1,1]:box('Ivory',(i*.17,0,.945),(.18,.07,.036))
finish('RelicLid')
# tapered, arching leaves
for i in range(24):
 a=i*2.4;h=.32+.27*(i%7)/6;r=.13+.33*(i%5)/4
 vs=[];fs=[]
 for j in range(8):
  t=j/7;w=.004+.045*sin(pi*t)**.75;d=.038+r*t**1.5
  for k in range(4):
   u=w*cos(k*pi/2);z=h*(1.9*t-1.13*t*t)+.32*w*sin(k*pi/2)-.075
   vs.append((d*cos(a)-u*sin(a),d*sin(a)+u*cos(a),z))
   if j:
    b=j*4;k1=(k+1)%4;fs.append((b+k-4,b+k1-4,b+k1,b+k))
 mesh=bpy.data.meshes.new('Blade');mesh.from_pydata(vs,[],fs);mesh.update()
 o=bpy.data.objects.new('Blade',mesh);bpy.context.collection.objects.link(o);o.data.materials.append(mats['Stem' if i%3==0 else 'Leaf']);parts.append(o)
for i in range(3):
 x=.125*cos(i*2.1);y=.125*sin(i*2.1);h=.49+i*.066
 drum('Stem',.011,h/2,h,(x,y),n=6)
 for j in range(5):leaf('Flower',(x+.04*cos(j*tau/5),y+.04*sin(j*tau/5),h),(.052,.026,.023),j*tau/5,-.4)
 leaf('Qi',(x,y,h+.03),(.032,.032,.04))
finish('SpiritGrass')
for o in models:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.export_scene.fbx(filepath=str(root/'Assets/_Project/Art/Environment/Models/JadeWorkshop'/(o.name+'.fbx')),use_selection=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',bake_anim=False,add_leaf_bones=False)
for o in models[3:5]:o.location.x=3
models[5].location.x=-2.6
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/JadeWorkshop/LotusWorkshop.blend'))
result={o.name:len(o.data.vertices) for o in models}

