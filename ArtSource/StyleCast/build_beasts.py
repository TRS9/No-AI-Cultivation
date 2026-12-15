import bpy,math,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast';OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
mats={}
for name,color in {'Fur':(.19,.24,.28),'FurLight':(.43,.49,.48),'JadeHorn':(.13,.40,.33),'Eyes':(.71,.87,.48),'StoneScale':(.28,.36,.31),'Dark':(.025,.034,.045)}.items():
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True;m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(*color,1);mats[name]=m
parts=[];assets=[]
def finish(o,name,mat):
    o.name=name;o.data.materials.clear();o.data.materials.append(mats[mat])
    for p in o.data.polygons:p.use_smooth=True
    parts.append(o);return o
def ell(name,p,s,mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=16,location=p);o=bpy.context.object;o.scale=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,name,mat)
def tube(name,points,r,mat):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=8;curve.bevel_depth=r;curve.bevel_resolution=2;curve.use_fill_caps=True
    sp=curve.splines.new('BEZIER');sp.bezier_points.add(len(points)-1)
    for b,p in zip(sp.bezier_points,points):b.co=p;b.handle_left_type='AUTO';b.handle_right_type='AUTO'
    bpy.ops.object.select_all(action='DESELECT');o=bpy.data.objects.new(name,curve);bpy.context.scene.collection.objects.link(o);o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');return finish(bpy.context.object,name,mat)
def cone(name,p,r,depth,mat,rotation=(0,0,0)):
    bpy.ops.mesh.primitive_cone_add(vertices=24,radius1=r,radius2=.004,depth=depth,location=p,rotation=rotation);return finish(bpy.context.object,name,mat)
def group(name,objects,pivot=(0,0,0)):
    bpy.ops.object.select_all(action='DESELECT');me=bpy.data.meshes.new(name);root=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(root);root.location=pivot;root.select_set(True)
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=root;bpy.ops.object.join();return root
def export(name,moving):
    body=group('CreatureBody',parts);objects=[body]+moving
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False)
    assets.append((name,objects));parts.clear()

# Spirit wolf: long muzzle, ruff, articulated limbs, jade horns and a feathered tail.
ell('Thorax',(0,.02,.86),(.31,.68,.36),'Fur');ell('Breast',(0,-.38,.91),(.34,.32,.43),'FurLight')
for i in range(9):
    a=2*math.pi*i/9;cone('Ruff tuft',(math.cos(a)*.27,-.22,1+math.sin(a)*.30),.095,.30,'FurLight',(math.sin(a)*.6,math.cos(a)*.6,0))
start=len(parts);ell('Skull',(0,-.64,1.14),(.255,.31,.27),'Fur');ell('Long muzzle',(0,-.94,1.035),(.15,.26,.13),'FurLight');ell('Nose',(0,-1.15,1.06),(.115,.06,.078),'Dark')
for side in (-1,1):
    cone('Upright ear',(side*.16,-.61,1.42),.12,.36,'Fur',(0,side*.20,0))
    ell('Eye',(side*.186,-.835,1.18),(.045,.05,.023),'Eyes')
    ell('Pupil',(side*.190,-.875,1.18),(.015,.013,.021),'Dark')
    cone('Jade horn',(side*.235,-.45,1.37),.07,.31,'JadeHorn',(0,side*.4,0))
head=group('BeastHead',parts[start:],(0,-.46,1.04));del parts[start:];moving=[head]
for side in (-1,1):
    for front in (True,False):
        y=-.42 if front else .46;x=side*.245;start=len(parts)
        ell('Upper limb',(x,y,.63),(.12,.15,.29),'Fur');tube('Shin',[(x,y,.56),(x,y+.06,.32),(x,y-.015,.13)],.068,'FurLight');ell('Paw',(x,y-.08,.10),(.12,.20,.09),'Fur')
        for toe in (-1,0,1):ell('Toe',(x+toe*.052,y-.23,.083),(.034,.064,.04),'Dark')
        moving.append(group(('Fore' if front else 'Hind')+('Left' if side>0 else 'Right'),parts[start:],(x,y,.85)));del parts[start:]
start=len(parts);tube('Plume tail',[(0,.55,.92),(0,.93,1.02),(0,1.18,1.28),(0,1.15,1.48)],.11,'Fur');ell('Tail tip',(0,1.16,1.40),(.12,.12,.22),'FurLight');moving.append(group('BeastTail',parts[start:],(0,.55,.92)));del parts[start:]
export('SpiritWolf',moving)

# Stone serpent: a single continuous coil, segmented jade plates and a raised head.
points=[]
for i in range(65):
    a=i/64*math.pi*3.7;r=.55*(1-i/64*.6);points.append((math.cos(a)*r,math.sin(a)*r,.18+i/64*.30))
points.extend([(0,-.22,.68),(0,-.30,1.03),(0,-.56,1.30)])
tube('Continuous stone coil',points,.17,'StoneScale')
for i in range(0,55,3):
    x,y,z=points[i];o=ell('Jade scale',(x,y,z+.135),(.17,.12,.066),'JadeHorn');o.rotation_euler.z=i/64*math.pi*3.7
start=len(parts);ell('Serpent head',(0,-.66,1.39),(.28,.34,.18),'StoneScale');ell('Jaw',(0,-.75,1.28),(.23,.30,.07),'FurLight')
for side in (-1,1):
    ell('Serpent eye',(side*.224,-.82,1.42),(.036,.06,.025),'Eyes');cone('Crest horn',(side*.18,-.40,1.56),.075,.30,'JadeHorn',(0,side*.35,0))
    ell('Serpent pupil',(side*.233,-.865,1.42),(.009,.017,.025),'Dark')
head=group('BeastHead',parts[start:],(0,-.30,1.07));del parts[start:];export('StoneSerpent',[head])
for i,(name,objects) in enumerate(assets):
    for o in objects:o.location.x+=i*3.0
scene=bpy.context.scene;scene.world.color=(.16,.2,.24)
bpy.ops.object.light_add(type='AREA',location=(1,-4,5));bpy.context.object.data.energy=600;bpy.context.object.data.size=5
bpy.ops.object.camera_add(location=(5,-6,3.5));camera=bpy.context.object;camera.rotation_euler=(Vector((1.4,0,.8))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=5.3;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=20;scene.render.resolution_x=1300;scene.render.resolution_y=850;scene.render.resolution_percentage=100;scene.render.filepath=str(Path(__file__).resolve().parent/'Beasts-Lineup.png');bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).resolve().parent/'SpiritBeasts.blend'))
print(json.dumps([{ 'name':n,'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in obs)} for n,obs in assets]))
