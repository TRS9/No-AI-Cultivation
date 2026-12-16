"""Jade Outpost architecture: metre-scale, beveled joinery, curved ceramic roofs.
Run in a separate Blender process; never modifies the user's open .blend.
"""
import bpy, math, json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Art/Environment/Models/JadeOutpost'; OUT.mkdir(parents=True,exist_ok=True)
SRC=Path(__file__).resolve().parent
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
bpy.context.scene.unit_settings.system='METRIC'
colors={'Limestone':(.58,.56,.44),'StoneShade':(.32,.37,.34),'Plaster':(.83,.77,.60),'Cedar':(.24,.12,.065),
'JadeTile':(.065,.29,.25),'JadeLight':(.12,.39,.31),'JadeDark':(.035,.18,.18),'Bronze':(.64,.40,.13),'Paper':(1,.69,.28),'Ink':(.035,.055,.052)}
mats={}
for name,c in colors.items():
 m=bpy.data.materials.new(name);m.diffuse_color=(*c,1);m.use_nodes=True
 bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*c,1);bs.inputs['Roughness'].default_value=.42 if 'Jade' in name else .7
 if name=='Bronze':bs.inputs['Metallic'].default_value=.65
 if name=='Paper':bs.inputs['Emission Color'].default_value=(*c,1);bs.inputs['Emission Strength'].default_value=.65
 mats[name]=m
parts=[];roots=[];stats={}
def finish(o,n,mat,bevel=0):
 o.name=n;o.data.materials.append(mats[mat]);bpy.context.view_layer.objects.active=o
 if bevel:
  mod=o.modifiers.new('Soft crafted edges','BEVEL');mod.width=bevel;mod.segments=3;bpy.ops.object.modifier_apply(modifier=mod.name)
 for poly in o.data.polygons:poly.use_smooth=True
 if o.type=='MESH':
  mod=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');mod.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=mod.name)
 parts.append(o);return o
def box(n,p,s,mat='Limestone',bevel=.045):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.scale=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,n,mat,bevel)
def cyl(n,p,r,d,mat='Bronze',verts=24):
 bpy.ops.mesh.primitive_cylinder_add(vertices=verts,radius=r,depth=d,location=p);return finish(bpy.context.object,n,mat,.025)
def line(n,pts,r,mat):
 curve=bpy.data.curves.new(n,'CURVE');curve.dimensions='3D';curve.bevel_depth=r;curve.bevel_resolution=2
 spline=curve.splines.new('POLY');spline.points.add(len(pts)-1)
 for a,p in zip(spline.points,pts):a.co=(*p,1)
 o=bpy.data.objects.new(n,curve);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True)
 bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.select_set(False);return finish(o,n,mat)
def roof(n,width,depth,z):
 # Barrel tiles follow a concave slope into raised eaves, with an extended corner lip.
 count=max(14,round(width/.26));step=width/count
 for i in range(count):
  x0=-width/2+i*step
  for side in [-1,1]:
   v=[];faces=[]
   for row in range(9):
    t=row/8; y=side*t*depth/2
    corner=(abs(x0)/(width/2))**8
    h=z+1.05*(1-t)**1.65+.32*t**7+corner*.17*t**3
    for k in range(5):
     q=k/4
     v.append((x0+step*q,y,h+math.sin(q*math.pi)*.042))
   for row in range(8):
    for k in range(4):
     a=row*5+k;faces.append((a,a+1,a+6,a+5) if side>0 else (a+5,a+6,a+1,a))
   mesh=bpy.data.meshes.new(n);mesh.from_pydata(v,[],faces);mesh.update();o=bpy.data.objects.new(n,mesh);bpy.context.collection.objects.link(o)
   finish(o,n,['JadeTile','JadeLight','JadeTile','JadeDark'][i%4])
   # A thin shadow line delineates the ceramic courses.
 for side in [-1,1]:
  pts=[(-width/2+j*width/32,side*depth/2,z+.32+.17*(abs(-1+j/16)**8)) for j in range(33)]
  line('Raised bronze eave',pts,.065,'Bronze')
  for end in [-1,1]:
   line('Carved gable',[(end*width/2,side*t*depth/2,z+1.05*(1-t)**1.65+.32*t**7+.17*t**3-.045) for t in [j/16 for j in range(17)]],.12,'Cedar')
 line('Ceramic ridge',[(-width/2,0,z+1.12),(-width/2+.55,0,z+1.06),(width/2-.55,0,z+1.06),(width/2,0,z+1.12)],.14,'JadeDark')
 for sign in [-1,1]:
  line('Swept ridge finial',[(sign*(width/2-.1),0,z+1.12),(sign*(width/2+.22),0,z+1.22),(sign*(width/2+.34),0,z+1.58)],.075,'Bronze')
def lamp(x,y,z,scale=1):
 cyl('Lamp foot',(x,y,z-.44*scale),.29*scale,.12*scale,'Bronze')
 cyl('Warm paper lantern',(x,y,z),.24*scale,.76*scale,'Paper',32)
 cyl('Lantern cap',(x,y,z+.44*scale),.31*scale,.12*scale,'JadeDark')
 for a in range(6):
  theta=a*math.tau/6
  box('Lantern rib',(x+math.cos(theta)*.243*scale,y+math.sin(theta)*.243*scale,z),(.026*scale,.026*scale,.76*scale),'Bronze',.008)
 cyl('Tassel',(x,y,z-.73*scale),.038*scale,.4*scale,'Cedar',12)
def export(name):
 global parts
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();obj=bpy.context.object;obj.name=name
 bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
 bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,use_mesh_modifiers=True)
 obj.data.calc_loop_triangles();stats[name]={'triangles':len(obj.data.loop_triangles),'materials':len(obj.data.materials)}
 roots.append(obj);parts=[];obj.hide_render=True;obj.hide_set(True)
# Monumental, open gateway aligned with the existing six-metre progression barrier.
for sign in [-1,1]:
 x=sign*3.4
 box('Stepped stone footing',(x,0,.25),(1.35,1.65,.5))
 box('Pedestal',(x,0,.85),(1.03,1.35,.75),'StoneShade')
 box('Cedar gate column',(x,0,3.35),(.76,.94,4.7),'Cedar',.075)
 for h in [1.1,4.8,5.65]:box('Bronze column collar',(x,0,h),(.85,1.03,.15),'Bronze',.025)
 for y in [-.5,.5]:box('Carved column inset',(x,y,3.2),(.17,.045,2.2),'JadeLight',.02)
 for j in range(3):box('Stacked bracket',(x-sign*j*.20,0,5.3+j*.22),(1.25+j*.42,1.45+j*.24,.22),'Cedar')
 lamp(x-sign*.65,-.85,4.48,.8)
box('Main lintel',(0,0,5.85),(8.3,1.45,.52),'Cedar',.09)
box('Inset jade tablet',(0,-.78,5.86),(2.05,.16,.68),'JadeDark')
# Bronze lozenge rather than illegible fake lettering.
plaque=box('Gate sigil',(0,-.88,5.86),(.40,.07,.40),'Bronze',.035);plaque.rotation_euler.y=math.pi/4
roof('Gate roof tile',10.6,4.2,6.15)
export('JadeGate')
# Repeating plaster-and-stone enclosure with shaded recesses and ceramic coping.
box('Wall plinth',(0,0,.3),(5.25,1.5,.6),'StoneShade')
box('Warm plaster wall',(0,0,2.2),(5.15,1.04,3.25),'Plaster',.08)
for x in [-2.48,2.48]:box('Buttress',(x,0,2.1),(.28,1.35,3.55),'Limestone')
for y in [-.55,.55]:
 for x in [-1.65,0,1.65]:
  box('Wall recess',(x,y,2.2),(1.1,.06,1.25),'StoneShade',.08)
  for u in [-.32,0,.32]:box('Jade lattice',(x+u,y*1.045,2.2),(.05,.04,1.05),'JadeDark',.012)
 for i in range(7):box('Stone base course',(-2.2+i*.73,y,.75),(.70,.1,.32),'Limestone',.025)
box('Coping beam',(0,0,3.93),(5.3,1.48,.25),'Cedar')
roof('Wall roof tile',5.3,1.9,3.96)
export('CourtyardWall')
# Small route markers, kept off the building plot and combat path.
box('Lantern foundation',(0,0,.12),(.64,.64,.24),'StoneShade')
box('Lantern column',(0,0,1.25),(.19,.19,2.2),'Cedar',.035)
box('Lantern arm',(0,-.22,2.35),(.14,.74,.14),'Cedar',.03)
lamp(0,-.5,1.95,.58)
roof('Marker cap',.75,.65,2.5)
export('WayLantern')
# Open study shelter: four columns, decorative beams, and a broad curved roof.
for x in [-2.8,2.8]:
 for y in [-2.1,2.1]:
  box('Shelter foot',(x,y,.18),(.65,.65,.36),'Limestone')
  cyl('Shelter column',(x,y,2.1),.16,3.85,'Cedar')
  for h in [.44,3.7]:cyl('Column ring',(x,y,h),.21,.1,'Bronze')
for y in [-2.1,2.1]:box('Long beam',(0,y,3.98),(6.4,.27,.35),'Cedar')
for x in [-2.8,2.8]:box('Cross beam',(x,0,3.98),(.27,4.9,.35),'Cedar')
roof('Shelter roof tile',7.1,5.8,4.12)
lamp(-2,-1.9,3.3,.55);lamp(2,-1.9,3.3,.55)
export('ScholarShelter')
# Retain the authored kit in a inspectable source scene, arranged apart.
for index,obj in enumerate(roots):obj.hide_set(False);obj.hide_render=False;obj.location.x=index*15
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'JadeOutpost.blend'))
(SRC/'mesh-stats.json').write_text(json.dumps(stats,indent=2))
print(json.dumps(stats))
