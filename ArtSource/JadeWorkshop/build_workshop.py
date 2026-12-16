"""Author a reusable jade/bronze workshop set in Blender. Metres, Z-up source, Y-up FBX.
Static surfaces are joined; mechanical parts retain deliberate local pivots.
The user's open Blender workspace is not touched by this background build.
"""
import bpy, math, json
from mathutils import Vector
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Art/Environment/Models/JadeWorkshop';OUT.mkdir(parents=True,exist_ok=True)
SOURCE=Path(__file__).resolve().parent
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
palette={'Porcelain':(.12,.39,.31),'Bronze':(.57,.32,.12),'Iron':(.075,.115,.14),
         'Stone':(.30,.36,.34),'Wood':(.22,.095,.041),'Qi':(.10,.65,.48),'Ember':(.95,.20,.035),'Ivory':(.68,.62,.45)}
mats={}
for name,color in palette.items():
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Metallic'].default_value=.65 if name=='Bronze' else (.45 if name=='Iron' else 0)
    bs.inputs['Roughness'].default_value=.30 if name=='Porcelain' else .42
    if name in ('Qi','Ember'):bs.inputs['Emission Color'].default_value=(*color,1);bs.inputs['Emission Strength'].default_value=1.1
    mats[name]=m
parts=[];moving=[];assets=[]
def finish(o,name,material,bevel=0):
    o.name=name;o.data.materials.clear();o.data.materials.append(mats[material])
    bpy.context.view_layer.objects.active=o
    if bevel:
        m=o.modifiers.new('Crafted edges','BEVEL');m.width=bevel;m.segments=3
        bpy.ops.object.modifier_apply(modifier=m.name)
    for p in o.data.polygons:p.use_smooth=True
    m=o.modifiers.new('Surface normals','WEIGHTED_NORMAL');m.keep_sharp=True
    bpy.ops.object.modifier_apply(modifier=m.name)
    parts.append(o);return o
def cube(name,p,s,mat='Iron',bevel=.055):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.scale=s
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return finish(o,name,mat,bevel)
def sphere(name,p,s,mat='Qi'):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,location=p);o=bpy.context.object;o.scale=s
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,name,mat)
def lathe(name,p,profile,mat='Porcelain',sides=40):
    v=[];faces=[]
    for r,z in profile:
        for i in range(sides):
            a=i*2*math.pi/sides;v.append((r*math.cos(a),r*math.sin(a),z))
    for j in range(len(profile)-1):
        for i in range(sides):a=j*sides+i;b=j*sides+(i+1)%sides;faces.append((a,b,b+sides,a+sides))
    me=bpy.data.meshes.new(name);me.from_pydata(v,[],faces);me.update();o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);o.location=p
    return finish(o,name,mat)
def cylinder(name,p,r,h,mat='Bronze'):
    return lathe(name,p,[(0,-h/2),(r*.9,-h/2),(r,-h/2+.04),(r,h/2-.04),(r*.9,h/2),(0,h/2)],mat)
def ring(name,p,r,thick=.05,mat='Bronze',axis='Z'):
    bpy.ops.mesh.primitive_torus_add(major_segments=48,minor_segments=8,location=p,major_radius=r,minor_radius=thick)
    o=bpy.context.object
    if axis=='Y':o.rotation_euler.x=math.pi/2
    if axis=='X':o.rotation_euler.y=math.pi/2
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True);return finish(o,name,mat)
def tube(name,points,r=.06,mat='Bronze'):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=2 if len(points)>20 else 12;curve.bevel_depth=r;curve.bevel_resolution=2
    sp=curve.splines.new('BEZIER');sp.bezier_points.add(len(points)-1)
    for b,p in zip(sp.bezier_points,points):b.co=p;b.handle_left_type='AUTO';b.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,curve);scene.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True)
    bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.select_set(False);return finish(o,name,mat)
def join(name,objects,pivot=(0,0,0)):
    for o in bpy.context.selected_objects:o.select_set(False)
    me=bpy.data.meshes.new(name);o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);o.location=pivot;o.select_set(True)
    for ob in objects:ob.select_set(True)
    bpy.context.view_layer.objects.active=o;bpy.ops.object.join();o.name=name
    return o
def mechanism(name,start,pivot):
    group=parts[start:];del parts[start:];o=join(name,group,pivot);moving.append(o);return o
def base(w=3.15,d=3.15):
    cube('Carved stone plinth',(0,0,.16),(w,d,.30),'Stone',.12)
    cube('Bronze foot rim',(0,0,.30),(w-.06,d-.06,.075),'Bronze',.04)
    for x in (-w*.39,w*.39):
        for y in (-d*.39,d*.39):cylinder('Foot stud',(x,y,.37),.09,.1)
def vessel(p=(0,0,.42),r=1,h=1.7):
    x,y,z=p
    lathe('Glazed vessel',p,[(0,0),(.62*r,0),(.88*r,.12*h),(r,.4*h),(.94*r,.73*h),(.72*r,.90*h),(.74*r,h),(.66*r,h),(.64*r,.9*h),(.84*r,.7*h),(.88*r,.4*h),(.66*r,.18*h),(0,.16*h)],'Porcelain')
    for height,rad in ((.12,.88),(.73,.94),(1,.74)):ring('Bound rim',(x,y,z+h*height),r*rad,.055)
def port(p,axis='X',r=.23):
    x,y,z=p
    tube('Socket feed',[(x,y,.34),(x,y,z-.12)],.075,'Bronze')
    o=cylinder('Qi socket',p,r,.22,'Iron');o.rotation_euler.y=math.pi/2 if axis=='X' else 0;o.rotation_euler.x=math.pi/2 if axis=='Y' else 0
    ring('Socket collar',p,r,.04,'Bronze',axis)
    o=cylinder('Socket jade',p,r*.70,.24,'Qi');o.rotation_euler.y=math.pi/2 if axis=='X' else 0;o.rotation_euler.x=math.pi/2 if axis=='Y' else 0
def gear(p,r=.55,axis='Y'):
    x,y,z=p;start=len(parts)
    v=[];f=[];n=64
    for side in (-.09,.09):
        for i in range(n):
            a=i*2*math.pi/n;rad=r*(1 if i%4 in(1,2) else .83);v.append((rad*math.cos(a),rad*math.sin(a),side))
    f.extend([tuple(range(n-1,-1,-1)),tuple(range(n,n*2))])
    for i in range(n):j=(i+1)%n;f.append((i,j,j+n,i+n))
    me=bpy.data.meshes.new('Cog');me.from_pydata(v,[],f);me.update();o=bpy.data.objects.new('Cog',me);scene.collection.objects.link(o);o.location=p
    if axis=='Y':o.rotation_euler.x=math.pi/2
    if axis=='X':o.rotation_euler.y=math.pi/2
    bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=False,rotation=True,scale=True);o.select_set(False);finish(o,'Cut bronze cog','Bronze',.015)
    ring('Cog inlay',p,r*.60,.045,'Iron',axis);sphere('Hub jewel',p,(r*.19,r*.19,r*.19),'Qi')
    mechanism('Spin_'+axis+'_Gear',start,p)
def rune_band(z,r):
    for i in range(12):
        a=i*math.pi/6
        o=cube('Inlaid sigil',(math.cos(a)*r,math.sin(a)*r,z),(.10,.035,.20),'Qi',.015);o.rotation_euler.z=a+math.pi/2
def export(name):
    lenses=[p for p in parts if p.name.startswith(('Socket jade','Chest seal','Barrel seal','Qi heart'))]
    static=join('WorkshopBody',[p for p in parts if p not in lenses]);objects=[static]+moving
    if lenses:objects.append(join('StatusLens',lenses))
    # UV unwrap the authored mesh geometry for editable Shader Graph noise/grain.
    for ob in objects:
        for o in bpy.context.selected_objects:o.select_set(False)
        ob.select_set(True);bpy.context.view_layer.objects.active=ob
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
    for o in bpy.context.selected_objects:o.select_set(False)
    for o in objects:o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,mesh_smooth_type='FACE',bake_anim=False)
    collection=bpy.data.collections.new(name);scene.collection.children.link(collection)
    for o in objects:
        for c in list(o.users_collection):c.objects.unlink(o)
        collection.objects.link(o)
    tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects)
    assets.append({'name':name,'triangles':tris,'parts':len(objects),'motion':[o.name for o in moving]})
    offset=Vector((len(assets)%4*7,(len(assets)//4)*8,0))
    for o in objects:o.location+=offset
    parts.clear();moving.clear()

# Rounded refractory kiln with an inset fire mouth, ribbed flue and ceramic cap.
base();vessel(r=1.28,h=1.75)
sphere('Fire chamber',(0,-1.19,1.05),(.55,.10,.47),'Ember');ring('Arched furnace mouth',(0,-1.23,1.05),.54,.09,'Iron','Y')
for x in (-.31,0,.31):cube('Fire grate',(x,-1.32,1.03),(.045,.045,.67),'Bronze',.015)
lathe('Pagoda lid',(0,0,2.17),[(0,0),(1.30,0),(1.40,.10),(1.15,.22),(.78,.36),(.5,.43),(0,.43)],'Iron')
cylinder('Chimney',(0,.25,2.77),.28,.62,'Iron')
for z in (2.5,2.72,3.0):ring('Flue collar',(0,.25,z),.29,.045)
rune_band(1.55,1.23);port((1.5,0,.95));export('Furnace')

# Open roll crusher: toothed rollers, a flared hopper and visible paired gears.
base();cube('Machine saddle',(0,0,.78),(2.8,2.55,.78),'Iron',.18)
for x in (-1.05,1.05):cube('Bearing pedestal',(x,0,1.38),(.28,2.42,1.22),'Porcelain',.08)
for x in (-.52,.52):
    start=len(parts);o=cylinder('Roller',(x,0,1.65),.42,1.8,'Iron');o.rotation_euler.x=math.pi/2
    for k in range(12):
        a=k*math.pi/6;o=cube('Roller flute',(x+math.cos(a)*.42,0,1.65+math.sin(a)*.42),(.12,1.64,.12),'Bronze',.025);o.rotation_euler.y=-a
    mechanism('Spin_Y_Roller',start,(x,0,1.65));gear((x,-1.11,1.65),.46)
for x in (-1,1):
    o=cube('Hopper wall',(x*.86,0,2.07),(.12,2.02,.63),'Porcelain',.04);o.rotation_euler.y=x*-.42
port((1.5,0,.95));port((-1.5,0,.95));export('Crusher')

# Alchemical mixer: open ceramic cauldron, suspended paddle and an external flywheel.
base(3.15,5.12);vessel((0,.45,.45),1.12,1.65)
cylinder('Infusion',(0,.45,1.74),.87,.035,'Qi')
for x in (-1.23,1.23):cube('Mixer upright',(x,.45,1.75),(.16,.20,2.65),'Iron',.04)
tube('Arched support',[(-1.23,.45,2.7),(-.7,.45,2.98),(.7,.45,2.98),(1.23,.45,2.7)],.12)
start=len(parts);cylinder('Paddle spindle',(0,.45,2.05),.075,1.65)
for a in (0,math.pi/2):o=cube('Mixing paddle',(0,.45,1.6),(1.45,.16,.24),'Bronze',.035);o.rotation_euler.z=a
mechanism('Spin_Z_Paddle',start,(0,.45,2.05));gear((0,-1.37,1.50),.65)
vessel((0,-1.6,.4),.5,1.2);port((1.5,.5,.95));export('Mixer')

# Distillery with a hammered copper alembic and an actual helical cooling coil.
base(3.15,5.12);vessel((0,-.78,.48),.96,1.6)
lathe('Alembic dome',(0,-.78,2.02),[(0,0),(.76,0),(.80,.08),(.70,.25),(.42,.40),(.14,.49),(.13,.64)],'Bronze')
tube('Swan neck',[(0,-.78,2.53),(0,-.78,2.87),(0,-.4,3.18),(.35,.65,3.18),(.51,1.52,2.69),(.51,1.38,2.50)],.12)
ring('Alembic neck collar',(0,-.78,2.66),.14,.035)
ring('Cooling inlet union',(.51,1.38,2.50),.09,.035,'Bronze','Y')
vessel((0,1.38,.43),.69,1.35)
points=[]
for i in range(181):a=i/180*math.pi*8;points.append((math.cos(a)*.51,1.38+math.sin(a)*.51,1.12+i/180*1.38))
tube('Cooling helix',points,.055)
gear((1.03,-.8,1.1),.34,'X');port((1.50,1.35,.95));export('Distiller')

# Condenser: finned twin columns and an orbital Qi separator.
base()
for x in (-.74,.74):
    cylinder('Cooling column',(x,.3,1.47),.37,2.1,'Porcelain')
    for i in range(11):ring('Cooling fin',(x,.3,.55+i*.185),.41,.035,'Bronze')
    tube('Manifold',[(x,.3,2.52),(x,0,2.72),(0,-.3,2.55)],.09)
start=len(parts);ring('Armillary',(0,-.59,1.57),.58,.07,'Bronze','Y');mechanism('Spin_Z_Armillary',start,(0,-.59,1.57))
sphere('Condensing heart',(0,-.59,1.57),(.33,.33,.33));port((1.5,0,.95));export('Condenser')

# Pill press: elegant arch, threaded spindle and reciprocating engraved die.
base(5.10,5.10)
for x in (-1.22,1.22):
    cylinder('Press column',(x,.55,1.69),.18,2.55,'Iron')
    for z in (.49,2.95):ring('Column capital',(x,.55,z),.24,.065)
tube('Press crown',[(-1.22,.55,2.94),(-.65,.55,3.14),(.65,.55,3.14),(1.22,.55,2.94)],.16,'Porcelain')
cylinder('Die pedestal',(0,.55,.66),.79,.55,'Porcelain');ring('Die lip',(0,.55,.95),.66,.06)
start=len(parts);cylinder('Ram',(0,.55,1.98),.13,1.35);cylinder('Press stamp',(0,.55,1.38),.59,.22,'Iron');ring('Stamp trim',(0,.55,1.27),.55,.04)
mechanism('Piston_Z_Ram',start,(0,.55,1.98));gear((0,.55,2.83),.57,'Z')
cube('Pill tray',(-1.18,-.88,.49),(1.32,1.20,.20),'Porcelain',.14)
for i in range(3):sphere('Finished pill',(-1.55+i*.37,-.9,.66),(.12,.12,.12),'Ivory')
port((2.42,.55,.95));export('PillPress')

# Extractor with sweeping gantry legs and a true spiral auger.
for i in range(3):
    a=i*math.pi*2/3;x=math.cos(a)*1.28;y=math.sin(a)*1.28
    cube('Independent stone footing',(x,y,.16),(.72,.72,.30),'Stone',.09)
    cube('Bronze foot cap',(x,y,.32),(.65,.65,.075),'Bronze',.035)
for i in range(3):
    a=i*math.pi*2/3;tube('Swept gantry',[(math.cos(a)*1.28,math.sin(a)*1.28,.4),(math.cos(a)*1.06,math.sin(a)*1.06,1.7),(math.cos(a)*.4,math.sin(a)*.4,2.82)],.14,'Iron')
lathe('Drill housing',(0,0,2.49),[(0,0),(.61,0),(.66,.15),(.56,.47),(.4,.60),(0,.60)],'Porcelain')
start=len(parts);cylinder('Drill shaft',(0,0,1.27),.13,2.56,'Iron')
points=[]
for i in range(161):a=i/160*math.pi*10;r=.10+.27*i/160;points.append((math.cos(a)*r,math.sin(a)*r,.08+i/160*2.09))
tube('Spiral auger',points,.085,'Bronze');mechanism('Spin_Z_Auger',start,(0,0,1.59))
rune_band(2.76,.60);port((1.5,0,.95));export('ResourceExtractor')

# Storage: fitted hardwood panels, curved lid, corner straps and a Qi seal.
base();cube('Chest',(0,0,1.10),(2.76,2.72,1.56),'Wood',.16)
for x in (-1.19,1.19):
    cube('Corner binding',(x,0,1.06),(.13,2.82,1.42),'Bronze',.035)
    tube('Lid strap',[(x,-1.37,1.75),(x,-.7,2.09),(x,.7,2.09),(x,1.37,1.75)],.07)
for i in range(7):cube('Lid plank',(-1.14+i*.38,0,1.85),(.34,2.63,.18),'Wood',.045)
sphere('Chest seal',(0,-1.39,1.31),(.28,.06,.28));ring('Seal setting',(0,-1.43,1.31),.29,.045,'Bronze','Y');export('Storage')

# Compact item barrel, with turned staves and raised metal hoops.
base(1.5,1.5);lathe('Barrel',(0,0,.36),[(0,0),(.56,0),(.64,.15),(.72,.65),(.66,1.18),(.56,1.35),(0,1.35)],'Wood')
for z,r in ((.55,.64),(.95,.72),(1.55,.64)):ring('Barrel hoop',(0,0,z),r,.055)
sphere('Barrel seal',(0,-.68,1.04),(.18,.05,.18));export('ItemBarrel')

# Qi distribution shrine, with independently orbiting armillary rings.
base(1.48,1.48);lathe('Shrine pedestal',(0,0,.34),[(0,0),(.56,0),(.4,.20),(.23,.38),(.19,1.45),(.42,1.64),(.45,1.74),(0,1.74)],'Porcelain')
for z,r in ((.56,.39),(1.93,.42)):ring('Pedestal band',(0,0,z),r,.055)
sphere('Qi heart',(0,0,2.50),(.31,.31,.31))
for axis,r in (('X',.57),('Y',.66)):
    start=len(parts);ring('Orbit',(0,0,2.50),r,.045,'Bronze',axis);mechanism('Orbit_'+axis+'_Ring',start,(0,0,2.50))
export('QiConduit')

for name in ('Splitter','Merger'):
    base(1.65,1.65);vessel((0,0,.38),.64,.83)
    sphere('Socket jade',(0,-.63,.83),(.13,.05,.13));ring('Gauge setting',(0,-.66,.83),.15,.035,'Bronze','Y')
    start=len(parts);ring('Flow dial',(0,0,1.30),.48,.05,'Bronze');cube('Dial needle',(0,0,1.33),(.64,.055,.055),'Qi',.015);mechanism('Orbit_Z_Dial',start,(0,0,1.30))
    for a in (0,math.pi*.66,math.pi*1.33):
        tube('Curved outlet',[(math.cos(a)*.4,math.sin(a)*.4,.72),(math.cos(a)*.66,math.sin(a)*.66,.84),(math.cos(a)*.79,math.sin(a)*.79,.93)],.14)
    export(name)

# Hand-alchemy station shares the same craft language as the automated workshop.
base(2.8,1.7)
for x in (-1.0,1.0):
    for y in (-.5,.5):tube('Carved table leg',[(x,y,.34),(x*.91,y*.9,.8),(x,y,1.25)],.09,'Wood')
cube('Table top',(0,0,1.24),(2.65,1.54,.18),'Wood',.10)
vessel((.48,0,1.34),.43,.57)
for i in range(3):
    x=-.94+i*.27;lathe('Reagent flask',(x,.35,1.33),[(0,0),(.09,0),(.11,.08),(.10,.21),(.035,.27),(.035,.37),(0,.37)],'Qi' if i!=1 else 'Ivory')
cube('Recipe folio',(-.65,-.25,1.37),(.64,.51,.045),'Ivory',.018)
ring('Mortar engraving',(.48,0,1.75),.34,.02)
export('AlchemyTable')

# Studio scene for inspection; each exported asset is isolated at its original origin.
world=scene.world or bpy.data.worlds.new('Workshop Studio');scene.world=world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.12,.16,.20,1);world.node_tree.nodes['Background'].inputs[1].default_value=.45
for name,p,power,size in [('Key',(-3,-4,15),2300,9),('Fill',(23,-2,10),1800,11),('Rim',(8,30,13),2800,10)]:
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=p;o.rotation_euler=(Vector((10,14,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(30,-20,27));camera=bpy.context.object;camera.rotation_euler=(Vector((10,13,1))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=37;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=1500;scene.render.resolution_y=1200;scene.render.resolution_percentage=100
scene.render.filepath=str(SOURCE/'Workshop-Lineup.png')
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'JadeWorkshop.blend'))
(SOURCE/'asset_manifest.json').write_text(json.dumps(assets,indent=2));print(json.dumps(assets))
bpy.ops.render.render(write_still=True)
