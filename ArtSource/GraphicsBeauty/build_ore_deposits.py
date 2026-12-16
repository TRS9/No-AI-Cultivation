"""Build ore clusters and weathered host rock in Blender MCP, in metre units."""
import bpy,math,json,random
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


ROOT=(_project_root());OUT=ROOT/'Assets/_Project/Art/Environment/Models/GraphicsBeauty';SOURCE=ROOT/'ArtSource/GraphicsBeauty'
scene=bpy.data.scenes.get('Ore Deposit Atelier') or bpy.data.scenes.new('Ore Deposit Atelier');bpy.context.window.scene=scene
for obj in list(scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
random.seed(8130);stats={}
def save(name,verts,faces,pos=(0,0,0)):
 mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update();obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
 bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
 bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
 stats[name]={'vertices':len(mesh.vertices),'triangles':sum(len(p.vertices)-2 for p in mesh.polygons),'bounds':list(obj.dimensions)};obj.location=pos;return obj
for kind in ('Iron','Copper','Spirit'):
 verts=[];faces=[]
 if kind!='Spirit':
  for j in range(11):
   a=j*2.399;r=.10+(j%4)*.15
   bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1)
   nugget=bpy.context.object;rx=random.uniform(.16,.26);ry=random.uniform(.13,.22);height=random.uniform(.21,.36)
   centre=Vector((math.cos(a)*r,math.sin(a)*r,.23+height*.35));rotation=Quaternion(Vector((0,0,1)),random.random()*math.tau)
   start=len(verts)
   for vertex in nugget.data.vertices:
    p=vertex.co.copy();noise=1+random.uniform(-.075,.075);p=rotation@Vector((p.x*rx*noise,p.y*ry*noise,p.z*height*noise));p+=centre
    verts.append((p.x,p.y,max(.16,p.z)))
   faces.extend(tuple(start+i for i in polygon.vertices) for polygon in nugget.data.polygons)
   bpy.data.objects.remove(nugget,do_unlink=True)
  save(kind+'OreCrown',verts,faces,(0 if kind=='Iron' else 3,0,0));continue
 for j in range(8 if kind=='Spirit' else 11):
  a=j*2.399;r=.12+(j%4)*.13;center=Vector((math.cos(a)*r,math.sin(a)*r,.24))
  sides=6 if kind=='Spirit' else 5;height=(.62+random.random()*.55) if kind=='Spirit' else (.33+random.random()*.42);radius=.11+random.random()*.09
  axis=Vector((math.cos(a)*.30,math.sin(a)*.30,1)).normalized();rotation=Vector((0,0,1)).rotation_difference(axis);start=len(verts)
  for k in range(3):
   z=[0,height*.77,height][k];scale=[.88,1,.40 if kind=='Copper' else .04][k]
   for s in range(sides):
    theta=s*math.tau/sides;point=Vector((math.cos(theta)*radius*scale,math.sin(theta)*radius*scale,z));verts.append(tuple(center+rotation@point))
  for k in range(2):
   for s in range(sides):i=start+k*sides+s;n=start+k*sides+(s+1)%sides;faces.append((i,n,n+sides,i+sides))
  faces.append(tuple(start+2*sides+s for s in range(sides)))
 save(kind+'OreCrown',verts,faces,(0 if kind=='Iron' else 3 if kind=='Copper' else 6,0,0))
# A low crag with fractured strata and small peripheral fragments; ore grows from its centre.
verts=[];faces=[]
for stone in range(8):
 a=stone*2.399;r=0 if stone==0 else .60+random.random()*.32;cx=math.cos(a)*r;cy=math.sin(a)*r;width=.80 if stone==0 else .15+random.random()*.22;h=.35 if stone==0 else .12+random.random()*.17;start=len(verts);sides=9
 for ring in range(3):
  for k in range(sides):
   angle=k*math.tau/sides;scale=[.90,1,.60][ring];n=random.uniform(.88,1.13)
   verts.append((cx+math.cos(angle)*width*scale*n,cy+math.sin(angle)*width*.73*scale*n,ring*h*.5+random.uniform(-.015,.015)))
 for ring in range(2):
  for k in range(sides):i=start+ring*sides+k;n=start+ring*sides+(k+1)%sides;faces.append((i,n,n+sides,i+sides))
 faces.append(tuple(start+2*sides+k for k in range(sides)))
save('OreHostRock',verts,faces,(3,3,0));scene.unit_settings.system='METRIC'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'OreDeposits.blend'),copy=True);(SOURCE/'ore_mesh_qa.json').write_text(json.dumps(stats,indent=2));result=stats
