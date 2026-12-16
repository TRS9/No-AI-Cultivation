import bpy, math, random, bmesh, os
from mathutils import Matrix
root=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))
if not bpy.app.background or bpy.data.filepath: raise RuntimeError('Run in an empty Blender background process')
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
rng=random.Random(652)
palette=[("Basalt",(.22,.255,.29)),("Flagstone",(.265,.3,.34)),("Slate",(.25,.275,.31)),("Patina",(.16,.27,.25)),("Brass",(.72,.49,.21)),("Ink",(.12,.16,.18)),("PaleJade",(.37,.65,.56))]
mats=[]
for name,c in palette:
 m=bpy.data.materials.get(name) or bpy.data.materials.new(name)
 m.diffuse_color=(*c,1.0); mats.append(m)
def box(bm,x,y,z,w,h,d,m):
 verts=bmesh.ops.create_cube(bm,size=1,matrix=Matrix.Translation((x,y,z))@Matrix.Diagonal((w,h,d,1)))['verts']
 for v in verts:
  for f in v.link_faces:f.material_index=m
def mesh(name,bm,edge):
 if edge:
  bmesh.ops.bevel(bm,geom=list(bm.edges),offset=edge,segments=1,affect='EDGES',clamp_overlap=True)
 me=bpy.data.meshes.new(name)
 bm.to_mesh(me);bm.free()
 for m in mats:me.materials.append(m)
 uv=me.uv_layers.new(name='SurfaceUV')
 for p in me.polygons:
  for j in p.loop_indices:
   v=me.vertices[me.loops[j].vertex_index].co
   uv.data[j].uv=((v.x+21)/42,(v.y+16)/32)
 ob=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(ob)
 return ob
for part in range(4):
 bm=bmesh.new()
 for row in range(part*6,part*6+6):
  h=32/24
  y=(row+.5)*h-16
  x=-21.
  while x<20.999:
   w=rng.choice([1.5,2.,2.,2.5,3.])
   if x+w>20.2:w=21-x
   box(bm,x+w/2,y,-.053,w-.014,h-.014,.10+rng.random()*.003,rng.choice([0,1,2,2,2]))
   x+=w
 mesh('Moonwell paving %02d'%part,bm,.013)
bm=bmesh.new()
for ex in [-1,1]:
 for t,w,m in [(0,.18,5),(.145,.042,4),(.274,.068,3)]:
  box(bm,ex*(20.80-t),0,.003,w,31.8,.009,m)
  box(bm,0,ex*(15.8-t),.003,41.55,w,.009,m)
mesh('Sealed border',bm,0)
bm=bmesh.new()
def arc(x,y,r,w,a,b,n,m):
 prev=None
 for i in range(n+1):
  u=a+(b-a)*i/n
  pair=[bm.verts.new((x+math.sin(u)*v,y+math.cos(u)*v,.009)) for v in [r-w*.5,r+w*.5]]
  if prev:
   f=bm.faces.new((prev[1],prev[0],pair[0],pair[1]));f.material_index=m
  prev=pair
for x,y in [(-9,-7),(-2,0)]:
 for rad,w,m in [(2.64,.24,5),(2.8,.035,4),(2.50,.03,4),(2.38,.04,3),(1.54,.02,4)]:
  arc(x,y,rad,w,0,math.tau,96,m)
 for i in range(8):
  a=i*math.pi/4
  arc(x,y,2.64,.045,a+.06,a+.71,8,4)
  arc(x+math.sin(a)*2.64,y+math.cos(a)*2.64,.078,.035,0,math.tau,12,6)
  arc(x+math.sin(a)*1.84,y+math.cos(a)*1.84,.49,.021,0,math.tau,32,4)
mesh("Eight seals",bm,0)
os.makedirs(root+'/ArtSource/Moonwell',exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=root+'/ArtSource/Moonwell/Moonwell.blend')
bpy.ops.export_scene.fbx(filepath=root+'/Assets/_Project/Art/Environment/Models/JadeOutpost/Moonwell.fbx',object_types={'MESH'},axis_up='Y',axis_forward='-Z',bake_anim=False,apply_scale_options='FBX_SCALE_ALL',use_tspace=True)
result=dict(meshes=len(bpy.context.scene.objects),faces=sum(len(o.data.polygons) for o in bpy.context.scene.objects))
