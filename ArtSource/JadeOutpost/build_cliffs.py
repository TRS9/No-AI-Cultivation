import bpy, random, math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Assets/_Project/Art/Environment/Models/JadeOutpost'
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
materials=[]
for name,color in [('Slate',(.43,.48,.46)),('StoneShade',(.32,.37,.34)),('Moss',(.29,.37,.20))]:
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);materials.append(m)
for variant in range(2):
 rng=random.Random(2981+variant);parts=[]
 for column,(cx,cy,r,h) in enumerate([(-1.5,0,2.1,6.3),(1.4,.7,1.8,4.8),(.1,-1.4,1.9,3.3),(-2.3,-1.6,1.1,2.1)]):
  count=7;verts=[];faces=[]
  outline=[(1+rng.uniform(-.16,.16),rng.uniform(-.11,.11)) for i in range(count)]
  for level,z in enumerate([0,.3,h*.48,h*.8,h]):
   taper=[1,1.08,.96,.83,.69][level]
   for i,(radius,offset) in enumerate(outline):
    angle=math.tau*i/count+offset
    verts.append((cx+math.cos(angle)*r*radius*taper+level*.14,cy+math.sin(angle)*r*.7*radius*taper+level*.05,z+(rng.random()*.25 if level>1 else 0)))
  faces.append(tuple(reversed(range(count))))
  for level in range(4):
   for i in range(count):faces.append((level*count+i,level*count+(i+1)%count,(level+1)*count+(i+1)%count,(level+1)*count+i))
  faces.append(tuple(range(4*count,5*count)))
  mesh=bpy.data.meshes.new('Weathered strata');mesh.from_pydata(verts,[],faces);mesh.update()
  o=bpy.data.objects.new('Stratified rock',mesh);bpy.context.collection.objects.link(o)
  for m in materials:o.data.materials.append(m)
  for polygon in o.data.polygons:polygon.material_index=2 if polygon.normal.z>.65 else (1 if rng.random()<.2 else 0)
  bpy.context.view_layer.objects.active=o;o.select_set(True)
  bevel=o.modifiers.new('Weathered edges','BEVEL');bevel.width=.16;bevel.segments=3;bpy.ops.object.modifier_apply(modifier=bevel.name)
  normal=o.modifiers.new('Broad face normals','WEIGHTED_NORMAL');normal.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=normal.name)
  o.select_set(False);parts.append(o)
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();o=bpy.context.object;o.name='Cliff'+str(variant)
 bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
 bpy.ops.export_scene.fbx(filepath=str(OUT/(o.name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',bake_anim=False,object_types={'MESH'})
 o.location.x=variant*12
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).parent/'OutpostCliffs.blend'))
