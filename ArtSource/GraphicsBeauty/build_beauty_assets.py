"""Run inside the open Blender session through MCP. Own collection only."""
import bpy, math, random, json
from pathlib import Path
from mathutils import Vector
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


ROOT=(_project_root())
OUT=ROOT/'Assets/_Project/Art/Environment/Models/GraphicsBeauty';OUT.mkdir(parents=True,exist_ok=True)
source=ROOT/'ArtSource/GraphicsBeauty';source.mkdir(parents=True,exist_ok=True)
random.seed(4102026)
scene=bpy.data.scenes.get('Beauty Asset Studio') or bpy.data.scenes.new('Beauty Asset Studio')
if bpy.context.window:bpy.context.window.scene=scene
collection=bpy.data.collections.get('Beauty MCP Authored')
if collection:
 for obj in list(collection.objects):bpy.data.objects.remove(obj,do_unlink=True)
else:
 collection=bpy.data.collections.new('Beauty MCP Authored');scene.collection.children.link(collection)
palette={'WillowBark':(.22,.14,.10),'WillowLeaves':(.28,.48,.22),'LeafTips':(.48,.62,.29),'FernJade':(.18,.40,.27),'FlowerStem':(.21,.39,.19),'PetalIvory':(.98,.86,.55),'PetalLilac':(.60,.38,.69),'PollenGold':(.88,.55,.12),'PadJade':(.16,.39,.28),'LotusPink':(.94,.57,.62),'WeatheredStone':(.38,.44,.41),'StoneMoss':(.33,.44,.22)}
mats={}
for name,color in palette.items():
 mat=bpy.data.materials.get('Beauty_'+name) or bpy.data.materials.new('Beauty_'+name);mat.diffuse_color=(*color,1);mat.use_nodes=True
 bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=.7;mats[name]=mat
verts=[];faces=[];ids=[];stats={};built=[]
names=list(palette)
def poly(points,mat):
 start=len(verts);verts.extend([tuple(p) for p in points]);faces.append(tuple(range(start,start+len(points))));ids.append(names.index(mat))
def tube(points,radii,mat,sides=7):
 start=len(verts)
 for i,p in enumerate(points):
  p=Vector(p);axis=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])).normalized()
  cross=axis.cross(Vector((0,0,1))).normalized()
  if cross.length<.01:cross=Vector((1,0,0))
  other=axis.cross(cross).normalized()
  for j in range(sides):verts.append(tuple(p+(cross*math.cos(j*math.tau/sides)+other*math.sin(j*math.tau/sides))*radii[i]))
 for i in range(len(points)-1):
  for j in range(sides):
   a=start+i*sides+j;b=start+i*sides+(j+1)%sides;faces.append((a,b,b+sides,a+sides));ids.append(names.index(mat))
def leaf(center,direction,length,width,mat,tilt=.15):
 p=Vector(center);d=Vector(direction).normalized();side=d.cross(Vector((0,0,1))).normalized()
 if side.length<.01:side=Vector((1,0,0))
 # Curved lanceolate leaf with a raised midrib, a pointed tip and a soft faceted silhouette.
 points=[p,p+d*length*.35+side*width*.5,p+d*length*.72+side*width*.33,p+d*length+Vector((0,0,tilt)),p+d*length*.72-side*width*.33,p+d*length*.35-side*width*.5]
 mid=p+d*length*.48+Vector((0,0,.035))
 for j in range(6):poly([points[j],points[(j+1)%6],mid],mat)
def disk(center,radius,mat,n=12,notch=False):
 p=Vector(center)
 for j in range(n):
  if notch and j==0:continue
  a=j*math.tau/n;b=(j+1)*math.tau/n
  poly([p,p+Vector((math.cos(a)*radius,math.sin(a)*radius,.012)),p+Vector((math.cos(b)*radius,math.sin(b)*radius,.012))],mat)
def finish(name,layout):
 global verts,faces,ids
 mesh=bpy.data.meshes.new(name+' mesh');mesh.from_pydata(verts,[],faces);mesh.update()
 for key in names:mesh.materials.append(mats[key])
 for face,mid in zip(mesh.polygons,ids):face.material_index=mid
 obj=bpy.data.objects.new(name,mesh);collection.objects.link(obj)
 # Mesh colours support variation and root-weighted wind in native Unity graphs.
 colors=mesh.color_attributes.new(name='Col',type='BYTE_COLOR',domain='CORNER')
 for polygon in mesh.polygons:
  c=palette[names[polygon.material_index]];variation=random.uniform(.90,1.06)
  for loop in polygon.loop_indices:
   z=mesh.vertices[mesh.loops[loop].vertex_index].co.z
   colors.data[loop].color=(*[min(1,x*variation) for x in c],min(1,max(0,z/6)))
 bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
 # Stable metre units and axis convention match the shoreline library.
 bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
 stats[name]={'vertices':len(mesh.vertices),'triangles':sum(len(p.vertices)-2 for p in mesh.polygons),'bounds':list(obj.dimensions)}
 obj.location=layout;built.append(obj);verts=[];faces=[];ids=[];return obj

# A sculptural willow: curved trunk, arching branches and drooping sprays of broad leaves.
trunk=[(.0,0,0),(.14,0,1.1),(-.16,.1,2.2),(.12,.15,3.2),(.38,.15,4.2),(.42,.1,5.1)]
tube(trunk,[.36,.30,.24,.19,.13,.06],'WillowBark',10)
for j in range(9):
 a=j*math.tau/9+.13;reach=2.8+random.random()*.9;height=3.5+random.random()*1.1
 branch=[]
 for k in range(9):
  q=k/8;branch.append((math.cos(a)*reach*q+.2,math.sin(a)*reach*q,height+math.sin(q*math.pi)*1.7-q*.35))
 tube(branch,[.15*(1-k/9)**1.4+.013 for k in range(9)],'WillowBark')
 for k in range(2,9):
  base=Vector(branch[k]);q=k/8
  for side in [-1,1]:
   radial=Vector((math.cos(a+side*.5),math.sin(a+side*.5),0));hang=1+q*.95
   tip=base+radial*.48+Vector((0,0,-hang));twig=[base,base+radial*.35+Vector((0,0,-.3)),tip]
   tube(twig,[.025,.018,.008],'WillowBark',5)
   for m in range(8):
    v=m/8;location=base.lerp(tip,v)+radial*math.sin(v*math.pi)*.15
    for s in [-1,1]:
     direction=Vector((math.cos(a+s*.9),math.sin(a+s*.9),-.5))
     leaf(location,direction,.39+random.random()*.22,.15+random.random()*.10,'LeafTips' if m<2 else 'WillowLeaves',-.08)
# Fill the inner canopy with upward-facing leaves for a soft crown rather than sparse branches.
for j in range(160):
 a=random.random()*math.tau;r=random.random()*1.65;p=(math.cos(a)*r+.2,math.sin(a)*r,4.6+random.random()*.7)
 leaf(p,(math.cos(a),math.sin(a),.15),.65,.30,'LeafTips' if j%4==0 else 'WillowLeaves')
finish('HeroWillow',(0,0,0))

for j in range(7):
 a=j*math.tau/7;r=.65+random.random()*.3
 points=[]
 for k in range(12):
  q=k/11;points.append((math.cos(a)*r*q,math.sin(a)*r*q,.06+math.sin(q*math.pi*.9)*.48))
 tube(points,[.012*(1-k/12)+.002 for k in range(12)],'FlowerStem',4)
 for k in range(1,11):
  q=k/11;p=points[k];length=.25*math.sin(q*math.pi)+.04
  for s in [-1,1]:leaf(p,(math.cos(a+s*.8),math.sin(a+s*.8),.12),length,.065,'FernJade')
finish('FernCluster',(9,0,0))

for j in range(7):
 a=j*2.399;r=.1+random.random()*.5;p=Vector((math.cos(a)*r,math.sin(a)*r,0));height=.42+random.random()*.28
 bloom=p+Vector((.07,0,height));tube([p,p+Vector((0,0,height*.6)),bloom],[.012,.009,.005],'FlowerStem',5)
 leaf(p+Vector((0,0,height*.35)),(math.cos(a),math.sin(a),.5),.25,.08,'FernJade')
 for k in range(6):
  angle=k*math.tau/6;leaf(bloom,(math.cos(angle),math.sin(angle),.06),.13,.105,'PetalLilac' if j%3==0 else 'PetalIvory',.016)
 disk(bloom+Vector((0,0,.02)),.047,'PollenGold',9)
finish('Wildflowers',(11,0,0))

for j in range(5):
 a=j*2.399;r=.2+j*.27;p=Vector((math.cos(a)*r,math.sin(a)*r,.035));radius=.28+random.random()*.18
 disk(p,radius,'PadJade',20,True)
 for k in range(5):
  angle=k*math.tau/5+.2;tube([p+Vector((0,0,.015)),p+Vector((math.cos(angle)*radius*.88,math.sin(angle)*radius*.88,.028))],[.004,.003],'FernJade',3)
 if j in [1,4]:
  for ring in range(2):
   for k in range(7):
    angle=k*math.tau/7+ring*.32;leaf(p+Vector((0,0,.05)),(math.cos(angle),math.sin(angle),.65+ring),.21-ring*.06,.11,'LotusPink',.06)
  disk(p+Vector((0,0,.16)),.035,'PollenGold',8)
finish('LotusPads',(13,0,0))

for variant in range(3):
 # Weathered angular strata with a broad seated base, no perfect sphere silhouettes.
 start=len(verts);sides=11;rings=5;width=1.5+variant*.45;height=1.1+variant*.35
 for ring in range(rings):
  q=ring/(rings-1);radius=[.75,1,.93,.72,.32][ring]
  for k in range(sides):
   a=k*math.tau/sides;rough=random.uniform(.85,1.13)
   verts.append((math.cos(a)*width*radius*rough+q*.25,math.sin(a)*width*.72*radius*rough,q*height+random.uniform(-.045,.045)))
 for ring in range(rings-1):
  for k in range(sides):
   i=ring*sides+k;j=ring*sides+(k+1)%sides
   faces.append((i,j,j+sides,i+sides));ids.append(names.index('StoneMoss' if ring==3 and k%3!=0 else 'WeatheredStone'))
 faces.append(tuple(range((rings-1)*sides,rings*sides)));ids.append(names.index('StoneMoss'))
 finish('MossyStone'+str(variant),(9+variant*4,5,0))

scene.unit_settings.system='METRIC';scene.render.engine='BLENDER_WORKBENCH'
scene.world=scene.world or bpy.data.worlds.new('Beauty Studio World')
scene.display.shading.light='STUDIO';scene.display.shading.color_type='MATERIAL';scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  area.spaces.active.region_3d.view_distance=22;area.spaces.active.region_3d.view_location=(6,2,2)
bpy.ops.wm.save_as_mainfile(filepath=str(source/'BeautyAssets.blend'),copy=True)
(source/'mesh_qa.json').write_text(json.dumps(stats,indent=2))
result={'created':stats,'source':str(source/'BeautyAssets.blend'),'collection':collection.name,'original_scene_preserved':'Scene' in bpy.data.scenes}
