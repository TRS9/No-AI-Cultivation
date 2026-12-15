"""Build metre-scale shoreline props in Blender, preserving the open artist session."""
import bpy, math, json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Art/Environment/Models/WorldExpansion';OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
colors={'Cedar':(.24,.12,.065),'Bronze':(.64,.40,.13),'Limestone':(.58,.56,.44),'JadeDark':(.035,.18,.18),'Reed':(.31,.39,.14),'ReedHead':(.30,.19,.09)}
mats={}
for name,color in colors.items():
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);mats[name]=m
parts=[];stats={}
def box(name,pos,size,mat,bevel=.025):
 bpy.ops.mesh.primitive_cube_add(size=1,location=pos);o=bpy.context.object;o.name=name;o.scale=size
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mats[mat])
 if bevel:
  mod=o.modifiers.new('Weathered edges','BEVEL');mod.width=bevel;mod.segments=2;bpy.ops.object.modifier_apply(modifier=mod.name)
 parts.append(o);return o
def pole(name,pos,radius,height,mat):
 bpy.ops.mesh.primitive_cylinder_add(vertices=10,radius=radius,depth=height,location=pos);o=bpy.context.object;o.name=name;o.data.materials.append(mats[mat]);parts.append(o);return o
def export(name):
 global parts
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
 bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
 bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
 stats[name]={'vertices':len(o.data.vertices),'triangles':sum(len(p.vertices)-2 for p in o.data.polygons)}
 o.hide_set(True);parts=[]
# Deck top sits at local zero; support piles continue down into the lake.
for i in range(24):
 y=-4.8+(i+.5)*.4
 box('Separate cedar deck plank',(0,y,-.07),(2.8,.37,.14),'Cedar')
for x in [-1.15,1.15]:
 box('Deck beam',(x,0,-.25),(.18,9.8,.26),'Cedar')
 for y in [-4.5,-1.5,1.5,4.5]:
  pole('Piled support',(x,y,-1.65),.14,3.5,'Cedar');pole('Bronze post collar',(x,y,.1),.17,.10,'Bronze')
 for y in [-1.5,1.5,4.5]:box('Rail post',(x,y,.5),(.14,.14,1.2),'Cedar')
 box('Low handrail',(x,1.6,1),(.14,6.3,.16),'Cedar')
export('LakeJetty')
for i in range(13):
 a=i*2.399;r=.17+((i*17)%7)*.055;x=math.cos(a)*r;y=math.sin(a)*r;h=.8+(i%5)*.15
 pole('Reed stem',(x,y,h/2),.014,h,'Reed');pole('Cattail head',(x,y,h+.09),.045,.25,'ReedHead')
 leaf=box('Reed blade',(x+.07,y,.35),(.025,.07,.65),'Reed',0);leaf.rotation_euler[1]=.22
export('ShoreReeds')
box('Waystone foot',(0,0,.10),(.9,.7,.2),'Limestone',.07)
box('Rounded trail marker',(0,0,.7),(.65,.4,1.1),'Limestone',.08)
box('Inset jade plaque',(0,-.215,.75),(.42,.04,.48),'JadeDark',.018)
for z,w in [(.63,.19),(.76,.26),(.89,.13)]:box('Bronze path carving',(0,-.242,z),(w,.015,.025),'Bronze',.005)
export('TrailMarker')
pole('Floating cedar log',(0,0,0),.22,2.2,'Cedar');parts[-1].rotation_euler[1]=math.pi/2
export('FloatingLog')
bpy.context.scene.unit_settings.system='METRIC'
for name,pos in {'LakeJetty':(0,0,0),'ShoreReeds':(5,0,0),'TrailMarker':(7,0,0),'FloatingLog':(5,3,.4)}.items():
 obj=bpy.data.objects.get(name);obj.hide_set(False);obj.location=pos
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('ShoreProps.blend')))
Path(__file__).with_name('mesh_qa.json').write_text(json.dumps(stats,indent=2))
print(json.dumps(stats))
