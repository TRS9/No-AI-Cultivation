"""Author a new editable cast in the open Blender session through Blender MCP.
Existing Blender scenes, original animations, and Unity asset GUIDs are preserved.
"""
import bpy, bmesh, math, json, shutil, numpy as np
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
SRC=ROOT/'ArtSource/CharacterCraft'; OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
SRC.mkdir(parents=True,exist_ok=True); (SRC/'Before').mkdir(exist_ok=True)
def progress(role,stage):
 (SRC/'build-progress.json').write_text(json.dumps({'role':role,'stage':stage}))
for role in ('Player','Guard','Caster','Elder'):
 for suffix in ('.fbx','.mat','Palette.png'):
  p=OUT/(role+suffix)
  if p.exists() and not (SRC/'Before'/p.name).exists(): shutil.copy2(p,SRC/'Before'/p.name)
scene=bpy.data.scenes.new('Character Craft Studio')
bpy.context.window.scene=scene
for role in ('Player','Guard','Caster','Elder'):
 for suffix in ('Body','Medium','Far'):
  previous=bpy.data.objects.get(role+'_'+suffix)
  if previous:previous.name='Previous '+role+' '+suffix
with bpy.data.libraries.load(str(ROOT/'ArtSource/PrisonAlchemist/PainterlyAlchemist.blend'),link=False) as (src,dst):
 dst.objects=['PrisonAlchemist_Rig','PrisonAlchemist_Body']
rig,original=dst.objects
scene.collection.objects.link(rig); scene.collection.objects.link(original)
previous=bpy.data.objects.get('PrisonAlchemist_Rig')
if previous and previous!=rig:previous.name='Archived calibrated rig'
rig.name='PrisonAlchemist_Rig'; original.name='Craft_WeightReference'; rig.animation_data_clear()
for pb in rig.pose.bones:
 pb.rotation_mode='QUATERNION'; pb.rotation_quaternion=(1,0,0,0); pb.location=(0,0,0); pb.scale=(1,1,1)
old=(ROOT/'ArtSource/StyleCast/build_cast.py').read_text()
exec(compile(old[old.index('swatches='):old.index('manifest=[]')],'<project-primitives>','exec'),globals())
swatches += [{'name':n,'r':0,'g':0,'b':0} for n in ('Lip','Iris','HairHighlight','EyeDark','SkinShadow')]
indices={s['name']:i for i,s in enumerate(swatches)}
def clamp(x): return max(0,min(1,x))
def reweight(obj,fn):
 for g in list(obj.vertex_groups): obj.vertex_groups.remove(g)
 groups={}
 for v in obj.data.vertices:
  weights=fn(v.co); total=sum(weights.values())
  for name,w in weights.items():
   if w<.0001: continue
   if name not in groups: groups[name]=obj.vertex_groups.new(name=name)
   groups[name].add([v.index],w/total,'REPLACE')
def chain_weights(prefix,z,top,length,parent):
 q=clamp((top-z)/length)*3
 if q<1:return {parent:1-q,prefix+'0':q}
 if q<2:return {prefix+'0':2-q,prefix+'1':q-1}
 return {prefix+'1':3-q,prefix+'2':q-2}
chains=[]
def chain(prefix,parent,points):
 previous=rig.data.edit_bones[parent]
 for i in range(3):
  b=rig.data.edit_bones.new(prefix+str(i));b.head=points[i];b.tail=points[i+1];b.parent=previous;b.use_deform=True;previous=b
 chains.append(prefix)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
for side in (-1,1):
 for face,y in (('Front',-.143),('Back',.143)):
  chain('Spring_Coat'+face+('L' if side>0 else 'R')+'_','Hips',[(side*.125,y,z) for z in (1.075,.885,.695,.505)])
 chain('Spring_Temple'+('L' if side>0 else 'R')+'_','Head',[(side*.117,-.013,1.866),(side*.125,-.026,1.79),(side*.123,-.028,1.714),(side*.112,-.021,1.638)])
chain('Spring_Tail_','Head',[(0,.113,1.932),(0,.161,1.805),(0,.18,1.678),(0,.195,1.551)])
chain('Spring_Sash_','Hips',[(.065,-.161,1.085),(.065,-.171,.945),(.065,-.18,.805),(.065,-.19,.665)])
bpy.ops.object.mode_set(mode='OBJECT')
def coat_weights(p):
 side='L' if p.x>0 else 'R';face='Front' if p.y<0 else 'Back'
 return chain_weights('Spring_Coat'+face+side+'_',p.z,1.075,.57,'Hips')
def jacket_weights(p):
 x=abs(p.x); label='Left' if p.x>0 else 'Right'
 if x>.22 and p.z>1.415:
  if x<.31:
   q=clamp((x-.205)/.105);return {label+'Shoulder':1-q,label+'UpperArm':q}
  q=clamp((x-.465)/.10);return {label+'UpperArm':1-q,label+'LowerArm':q}
 if p.z>1.43 and x>.09:
  q=clamp((x-.09)/.14)*clamp((p.z-1.40)/.10)
  return {'Chest':1-q,label+'Shoulder':q}
 if p.z<1.21:
  q=clamp((p.z-1.09)/.12);return {'Hips':1-q,'Spine':q}
 q=clamp((p.z-1.21)/.17);return {'Spine':1-q,'Chest':q}
def color_set(role):
 c={s['name']:(s['r'],s['g'],s['b']) for s in swatches}
 c.update(Skin=(.76,.55,.40),Eyes=(.92,.93,.90),Copper=(.71,.49,.23),Jade=(.105,.36,.31),DeepJade=(.045,.16,.19),Linen=(.81,.79,.65),Ink=(.023,.032,.055),Hair=(.025,.040,.068),HairHighlight=(.075,.13,.21),Lip=(.48,.20,.19),Iris=(.05,.43,.39),EyeDark=(.009,.035,.047),SkinShadow=(.60,.34,.25),Leather=(.065,.042,.033))
 if role=='Guard':c.update(Jade=(.29,.073,.098),DeepJade=(.11,.031,.046),Linen=(.64,.59,.45),Skin=(.68,.45,.30),Hair=(.055,.035,.032),HairHighlight=(.16,.091,.061),Iris=(.35,.25,.10),Copper=(.59,.43,.21),Sash=(.045,.042,.048))
 if role=='Caster':c.update(Jade=(.23,.14,.37),DeepJade=(.077,.047,.17),Linen=(.80,.73,.83),Skin=(.81,.61,.49),Hair=(.023,.017,.059),HairHighlight=(.11,.073,.22),Iris=(.37,.18,.64),Copper=(.68,.57,.37),Qi=(.57,.39,.93),Sash=(.32,.13,.26))
 if role=='Elder':c.update(Jade=(.30,.39,.40),DeepJade=(.12,.21,.24),Hair=(.60,.63,.66),HairHighlight=(.84,.87,.89),Skin=(.69,.48,.34),Iris=(.25,.30,.16),Sash=(.18,.094,.035))
 return c
def material_for(role):
 m=bpy.data.materials.new('Craft '+role);m.use_nodes=True
 m.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.68
 return m
def panel(name,side,back=False):
 v=[];f=[];nr=18;nc=16
 for j in range(nr):
  t=j/(nr-1);z=1.082-.57*t
  for k in range(nc):
   u=k/(nc-1);x=side*(.035+u*(.165+.045*t))
   # Tapered opening and a rippling hem produce visible cloth volume.
   y=(1 if back else -1)*(.135+.014*t+.025*math.sin(u*math.pi)+.006*math.sin(u*math.tau*3)*t)
   v.append((x,y,z+.022*math.sin(u*math.pi)*t*t))
 for j in range(nr-1):
  for k in range(nc-1):
   a=j*nc+k;f.append((a,a+1,a+1+nc,a+nc))
 o=mesh(name,v,f,'DeepJade','Hips');reweight(o,coat_weights)
 sol=o.modifiers.new('Lined cloth thickness','SOLIDIFY');sol.thickness=.003;sol.offset=0
 bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=sol.name)
 return o
def face_surface(role):
 # Closely spaced jaw/eye/nose rows are shaped rather than stacked spheres.
 rows=[(1.647,.026,.031,-.016),(1.658,.046,.045,-.023),(1.675,.066,.055,-.023),(1.700,.084,.066,-.016),(1.726,.099,.076,-.006),(1.752,.111,.087,.002),(1.779,.117,.096,.006),(1.804,.118,.098,.010),(1.830,.115,.098,.013),(1.858,.108,.092,.016),(1.885,.095,.082,.018),(1.910,.070,.061,.020),(1.932,.028,.026,.022)]
 o=loft('Anatomical anime face',rows,'Skin',n=64)
 for v in o.data.vertices:
  p=v.co
  if role=='Guard':p.x*=1.045 if p.z<1.73 else 1.00
  if role=='Caster':p.x*=.96
  if p.y<0:
   # Bridge, nose tip, lip cushion and slight eye sockets form one facial surface.
   p.y-=.010*math.exp(-(p.x/.018)**2-((p.z-1.773)/.043)**2)
   p.y-=.016*math.exp(-(p.x/.016)**2-((p.z-1.752)/.010)**2)
   p.y-=.006*math.exp(-(p.x/.021)**2-((p.z-1.708)/.018)**2)
   p.y+=.003*math.exp(-((abs(p.x)-.047)/.03)**2-((p.z-1.795)/.02)**2)
 # Smooth subdivided facial topology, with no eyes/nose glued onto the cheek.
 sub=o.modifiers.new('Facial surface continuity','SUBSURF');sub.levels=1
 bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=sub.name)
 return o
def eye(side,role):
 z=1.795;half=.027 if role!='Guard' else .025;h=.0155 if role not in ('Guard','Elder') else .0135
 # An almond outline, not a spherical eyeball: iris is clipped inside it.
 v=[(side*.048,-.100,z)];f=[];n=48
 for i in range(n):
  a=i*math.tau/n;xx=math.cos(a);zz=math.sin(a)*h*(.80+.20*abs(math.sin(a)))
  v.append((side*(.048+half*xx),-.100+.014*abs(xx)**1.5,z+zz+.003*xx))
 for i in range(n):f.append((0,i+1,(i+1)%n+1))
 mesh('Almond sclera',v,f,'Eyes')
 ellipsoid('Iris',(side*.048,-.102,z),(.0105,.0013,h*.91),'Iris',segments=32,rings=16)
 ellipsoid('Pupil',(side*.048,-.1034,z+.001),(.0046,.0008,h*.57),'EyeDark',segments=24,rings=12)
 ellipsoid('Specular eye light',(side*.044,-.1045,z+.0065),(.0027,.0005,.0033),'Eyes',segments=16,rings=8)
 strand('Upper eyelid',[(side*.021,-.087,z),(side*.039,-.099,z+h),(side*.060,-.096,z+h*.95),(side*.076,-.086,z+.004)],[.0010,.0021,.0022,.0005],'Hair',flat=.42)
 strand('Lower eyelid',[(side*.022,-.087,z-.002),(side*.048,-.099,z-h*.92),(side*.075,-.086,z+.002)],[.0005,.0008,.0003],'SkinShadow',flat=.45)
 strand('Brow',[(side*.025,-.096,1.827),(side*.046,-.100,1.833),(side*.080,-.086,1.829)],[.0018,.0029,.0004],'Hair',flat=.32)
def hair(role):
 cap=loft('Fitted hair cap',[(1.836,.122,.106,.025),(1.871,.121,.102,.025),(1.912,.092,.083,.027),(1.943,.046,.050,.030),(1.950,.002,.003,.030)],'Hair',n=48)
 for vertex in cap.data.vertices:
  if vertex.co.z<1.84:
   angle=math.atan2(vertex.co.y-.025,vertex.co.x)
   vertex.co.z+=.017+.007*math.sin(angle*7)+.004*math.sin(angle*13)
 for i in range(8):
  x=-.105+i*.029
  # Swept part, broken lengths and overlapping tapered layers.
  start=x*.32-.042;end=1.813+.031*abs(i-2)/5+.019*(i%3==0)
  strand('Swept sculpted fringe',[(start,-.014,1.944),(x*.65-.019,-.070,1.916),(x+.015,-.105,1.871),(x+.035,-.094,end)],[.011,.022,.014,.00025],'Hair',flat=.24)
 for side in (-1,1):
  prefix='Spring_Temple'+('L' if side>0 else 'R')+'_'
  length=.19 if role=='Guard' else .225
  o=strand('Layered temple lock',[(side*.096,.011,1.905),(side*.128,-.014,1.842),(side*.124,-.023,1.755),(side*.108,-.014,1.866-length)],[.020,.020,.011,.0004],'Hair',flat=.42)
  reweight(o,lambda p,pre=prefix:chain_weights(pre,p.z,1.866,.228,'Head'))
 for i in range(11):
  a=i/10*math.pi;x=math.cos(a)*.122;y=math.sin(a)*.092+.024
  strand('Nape hair layer',[(x*.48,y*.52,1.935),(x*.92,y*.95,1.877),(x*.95,y*1.02,1.801+(i%3)*.012)],[.016,.027,.0004],'Hair',flat=.42)
 if role in ('Player','Caster','Elder'):
  ellipsoid('Tied crown',(0,.092,1.949),(.035,.037,.031),'Hair',segments=28,rings=16)
  for i in range(5):
   x=(i-2)*.013;end=1.61+.013*abs(i-2)
   o=strand('Flowing tied hair',[(x,.117,1.931),(x*1.15,.160,1.814),(x*.83,.182,1.701),(x*.60,.194,end)],[.014,.019,.014,.0004],'Hair',flat=.58)
   reweight(o,lambda p:chain_weights('Spring_Tail_',p.z,1.932,.381,'Head'))
  strand('Hair clasp',[(-.043,.08,1.945),(0,.063,1.951),(.045,.08,1.945)],[.003,.003,.003],'Copper')

def hands():
 # Closed finger tubes are fused into the palm, then smoothly weighted across
 # every knuckle. The source's separate rigid phalange boxes are replaced.
 for side,label in ((1,'Left'),(-1,'Right')):
  first=len(parts);verts=[];faces=[];n=24
  rows=[(.751,.020,.013),(.772,.025,.016),(.797,.038,.019),(.826,.042,.018),(.846,.043,.016),(.859,.038,.013)]
  for x,ry,rz in rows:
   for k in range(n):
    a=k*math.tau/n;verts.append((side*x,ry*math.cos(a),1.510+rz*math.sin(a)))
  for j in range(len(rows)-1):
   for k in range(n):a=j*n+k;b=j*n+(k+1)%n;faces.append((a,b,b+n,a+n))
  faces.extend([tuple(range(n-1,-1,-1)),tuple((len(rows)-1)*n+k for k in range(n))])
  palm=mesh('Continuous palm',verts,faces,'Skin',label+'Hand')
  digit_info=[]
  for finger,radius in (('Index',.0087),('Middle',.0091),('Ring',.0087),('Little',.0074),('Thumb',.0102)):
   bones=[rig.data.bones[label+finger+s] for s in ('Proximal','Intermediate','Distal')]
   start=bones[0].head_local.copy();end=bones[-1].tail_local.copy();direction=(end-start).normalized();length=(end-start).length
   u=direction.cross(Vector((0,0,1))).normalized();v=direction.cross(u).normalized();verts=[];faces=[];nr=23
   for j in range(nr):
    q=j/(nr-1);distance=-.012+(length+.015)*q
    taper=1-.26*clamp(distance/length)
    if distance>length-.008:taper*=max(.055,math.sqrt(max(0,1-((distance-(length-.008))/.011)**2)))
    center=start+direction*distance
    for k in range(20):
     a=k*math.tau/20;point=center+u*(math.cos(a)*radius*taper)+v*(math.sin(a)*radius*taper*.91);verts.append(tuple(point))
   for j in range(nr-1):
    for k in range(20):a=j*20+k;b=j*20+(k+1)%20;faces.append((a,b,b+20,a+20))
   faces.extend([tuple(range(19,-1,-1)),tuple((nr-1)*20+k for k in range(20))])
   mesh('Continuous '+finger,verts,faces,'Skin',bones[0].name)
   digit_info.append((finger,start,direction,length,bones))
  bpy.ops.object.select_all(action='DESELECT')
  for obj in parts[first:]:obj.select_set(True)
  bpy.context.view_layer.objects.active=palm;bpy.ops.object.join();parts[first:]=[palm]
  mod=palm.modifiers.new('Connected finger webs','REMESH');mod.mode='VOXEL';mod.voxel_size=.0023;mod.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=mod.name)
  mod=palm.modifiers.new('Soft hand contours','SMOOTH');mod.factor=.45;mod.iterations=3;bpy.ops.object.modifier_apply(modifier=mod.name)
  mod=palm.modifiers.new('Hand topology budget','DECIMATE');mod.ratio=.48;bpy.ops.object.modifier_apply(modifier=mod.name)
  for uv in list(palm.data.uv_layers):palm.data.uv_layers.remove(uv)
  atlas_uv(palm.data,'Skin')
  def weights(p):
   nearest=None;best=100
   for info in digit_info:
    finger,start,direction,length,bones=info;distance=(p-start).dot(direction);closest=start+direction*max(0,min(length,distance));gap=(p-closest).length
    if gap<best:best=gap;nearest=(info,distance)
   info,distance=nearest;finger,start,direction,length,bones=info
   if finger!='Thumb' and side*p.x<.841:return {label+'Hand':1}
   if best>.019 or distance<-.012:return {label+'Hand':1}
   hand=1-clamp((distance+.010)/.020)
   j1=(bones[1].head_local-start).dot(direction);j2=(bones[2].head_local-start).dot(direction)
   a=clamp((distance-j1+.006)/.012);b=clamp((distance-j2+.006)/.012)
   return {label+'Hand':hand,bones[0].name:(1-hand)*(1-a),bones[1].name:(1-hand)*a*(1-b),bones[2].name:(1-hand)*b}
  reweight(palm,weights)
def unwrap(body):
 # Separate semantic UV1 from real non-overlapping UV0 islands.
 semantic=body.data.uv_layers.active
 region=[min(15,int(semantic.data[p.loop_indices[0]].uv.x*4)+4*int(semantic.data[p.loop_indices[0]].uv.y*4)) for p in body.data.polygons]
 keep=[tuple(d.uv) for d in semantic.data]
 for u in list(body.data.uv_layers):body.data.uv_layers.remove(u)
 surface=body.data.uv_layers.new(name='SurfaceUV0')
 sem=body.data.uv_layers.new(name='SemanticUV1')
 for i,uv in enumerate(keep):sem.data[i].uv=uv
 body.data.uv_layers.active_index=0;surface.active_render=True
 bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
 bpy.context.tool_settings.mesh_select_mode=(False,False,True)
 bpy.ops.object.mode_set(mode='EDIT')
 for tile in range(16):
  bpy.ops.mesh.select_all(action='DESELECT')
  bm=bmesh.from_edit_mesh(body.data);bm.faces.ensure_lookup_table()
  for face,r in zip(bm.faces,region):
   if r==tile:face.select_set(True)
  bm.select_flush_mode();bmesh.update_edit_mesh(body.data)
  bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.027,area_weight=.55,correct_aspect=True,scale_to_bounds=True)
  bm=bmesh.from_edit_mesh(body.data);layer=bm.loops.layers.uv.get('SurfaceUV0')
  for face,r in zip(bm.faces,region):
   if r==tile:
    for loop in face.loops:
     uv=loop[layer].uv;uv.x=((tile%4)+.025+.95*uv.x)/4;uv.y=((tile//4)+.025+.95*uv.y)/4
  bmesh.update_edit_mesh(body.data)
 bpy.ops.object.mode_set(mode='OBJECT')
 body.data.uv_layers.active_index=0
 return region
def srgb(c):return np.where(c<=.0031308,c*12.92,1.055*np.power(np.maximum(c,0),1/2.4)-.055)
def bake_atlas(body,role,regions):
 """Rasterize smooth position-based paint into the actual packed UV islands.
 Surface normals are authored as subtle tangent detail, never scene lighting.
 """
 N=2048;colors=color_set(role);tex=np.zeros((N,N,4),np.float32);tex[:,:,3]=1
 normals=np.zeros((N,N,4),np.float32);normals[:]=(0.5,0.5,1,1)
 mask=np.zeros((N,N,4),np.float32);mask[:]=(0,0,1,.20)
 body.data.calc_loop_triangles();uv=body.data.uv_layers[0].data
 coords=np.array([v.co[:] for v in body.data.vertices],np.float32)
 for tri in body.data.loop_triangles:
  p=body.data.polygons[tri.polygon_index];tile=regions[p.index];name=swatches[tile]['name'];base=np.array(colors[name])
  t=np.array([uv[i].uv[:] for i in tri.loops])*N
  lo=np.maximum(0,np.floor(t.min(axis=0)).astype(int));hi=np.minimum(N-1,np.ceil(t.max(axis=0)).astype(int))
  if np.any(hi<lo):continue
  xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5)
  den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
  if abs(den)<1e-8:continue
  a=((t[1,1]-t[2,1])*(xx-t[2,0])+(t[2,0]-t[1,0])*(yy-t[2,1]))/den
  b=((t[2,1]-t[0,1])*(xx-t[2,0])+(t[0,0]-t[2,0])*(yy-t[2,1]))/den;c=1-a-b
  inside=(a>=-.002)&(b>=-.002)&(c>=-.002)
  if not inside.any():continue
  xyz=a[...,None]*coords[tri.vertices[0]]+b[...,None]*coords[tri.vertices[1]]+c[...,None]*coords[tri.vertices[2]]
  x,y,z=np.moveaxis(xyz,-1,0);paint=np.ones_like(x)*.96;rgb=np.broadcast_to(base,x.shape+(3,)).copy()
  rough=.22;metal=0;skin=0;nx=np.zeros_like(x);ny=np.zeros_like(x)
  if name in ('Jade','DeepJade','Linen','Sash'):
   # Woven thread and softly painted seam/hem depth survive mip filtering.
   weave=np.sin(x*1600)*np.sin(z*1600);paint=.97+.021*weave+.035*np.cos(z*30+x*9)
   fold=np.cos(x*91+y*18+z*2);paint*=1-.075*(.5+.5*fold)**6
   hem=np.exp(-((z-.54)/.020)**2);paint*=1-.10*hem
   embroidery=(np.sin(x*108+np.sin(z*41)*1.2)>.72)&(z>.56)&(z<.68)&(np.abs(x)>.055)
   if name=='DeepJade':rgb[embroidery]=base*.73+np.array(colors['Copper'])*.27
   nx=.014*np.cos(xx*.8);ny=.014*np.cos(yy*.8);rough=.18
  elif name in ('Hair','HairHighlight'):
   stripes=.5+.5*np.sin((x+.10)*780+z*40)
   shine=np.exp(-((z-1.897)/.030)**2)*.15
   rgb=rgb*(.72+.35*stripes)[...,None]+np.array(colors['HairHighlight'])*shine[...,None]
   nx=.035*np.cos((xx-lo[0])*.31);rough=.37
  elif name=='Skin':
   skin=1;rough=.29
   cheek=np.exp(-((np.abs(x)-.073)/.030)**2-((z-1.751)/.026)**2)*(y<-.035)
   rgb*=np.stack([np.ones_like(x),1-.10*cheek,1-.08*cheek],-1)
   paint*=.94+.06*np.clip((z-1.64)/.18,0,1)
  elif name=='Copper':metal=.65;rough=.53;paint=.85+.15*np.cos(z*53+x*39)**2
  elif name=='Leather':rough=.25;paint=.90+.055*np.sin(z*650+x*441)*np.sin(y*358)
  elif name=='Iris':rough=.58;paint=.83+.23*np.sin(x*1800+z*1600)**2
  rgb=srgb(np.clip(rgb*paint[...,None],0,1))
  iy,ix=np.where(inside);iy+=lo[1];ix+=lo[0]
  tex[iy,ix,:3]=rgb[inside];normals[iy,ix,0]=.5+nx[inside];normals[iy,ix,1]=.5+ny[inside]
  mask[iy,ix,:]=(skin,metal,1,rough)
 # Eight texels of edge dilation protects UV seams under bilinear/mip sampling.
 occupied=np.max(tex[:,:,:3],axis=2)>0
 for step in range(8):
  before=occupied.copy()
  for dy,dx in ((0,1),(0,-1),(1,0),(-1,0)):
   available=np.roll(before,(dy,dx),(0,1))&~occupied
   if dy==1:available[0]=False
   if dy==-1:available[-1]=False
   if dx==1:available[:,0]=False
   if dx==-1:available[:,-1]=False
   for arr in (tex,normals,mask):arr[available]=np.roll(arr,(dy,dx),(0,1))[available]
   occupied|=available
 images=[]
 for suffix,arr in (('Albedo',tex),('Normal',normals),('Surface',mask)):
  im=bpy.data.images.new(role+suffix,width=N,height=N,alpha=True);im.colorspace_settings.name='Non-Color'
  im.pixels.foreach_set(arr.ravel());im.filepath_raw=str(OUT/(role+suffix+'.png'));im.file_format='PNG';im.save()
  if suffix=='Albedo':im.colorspace_settings.name='sRGB'
  images.append(im)
 return images,float(before.mean())
manifest=[];models=[]
for role in ('Player','Guard','Caster','Elder'):
 progress(role,'modeling')
 material=material_for(role);parts=[]
 body=original.copy();body.data=original.data.copy();scene.collection.objects.link(body);body.hide_set(False);body.name=role+'_Body'
 semantic=body.data.uv_layers.active;head=body.vertex_groups['Head'].index;doomed=set()
 for p in body.data.polygons:
  uv=semantic.data[p.loop_indices[0]].uv;region=int(uv.x*4)+int(uv.y*4)*4
  for i in p.vertices:
   v=body.data.vertices[i];z=v.co.z
   if any(g.group==head and g.weight>.8 for g in v.groups) or (region==indices['Jade'] and z>1.10) or (region==indices['DeepJade'] and z<1.10) or (region==indices['Leather'] and z<.43) or (region==indices['Copper'] and z<.30) or (region==indices['Ink'] and z<.16) or (region==indices['Linen'] and (z<.53 or (z>1.53 and abs(v.co.x)<.18))) or (region==indices['Skin'] and ((1.58<z<1.651 and abs(v.co.x)<.1) or abs(v.co.x)>.745)):doomed.add(i)
 bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index in doomed],context='VERTS');bm.to_mesh(body.data);bm.free()
 body.data.materials.clear();body.data.materials.append(material)
 jacket=loft('Contoured tunic',[(1.102,.190,.113,0),(1.17,.181,.114,0),(1.25,.197,.122,0),(1.35,.217,.128,0),(1.435,.232,.122,0),(1.49,.211,.103,0),(1.536,.135,.080,0),(1.578,.071,.062,0)],'Jade','Chest',64)
 for side,label in ((1,'Left'),(-1,'Right')):
  v=[];f=[];n=32;nr=22
  for j in range(nr):
   q=j/(nr-1);x=.13+.60*q;rad=.076-.023*q+.009*math.sin(q*math.pi)
   for k in range(n):a=k*math.tau/n;v.append((side*x,math.cos(a)*rad,1.505+math.sin(a)*rad*.93))
  for j in range(nr-1):
   for k in range(n):a=j*n+k;b=j*n+(k+1)%n;f.append((a,b,b+n,a+n))
  f.extend([tuple(range(n-1,-1,-1)),tuple((nr-1)*n+k for k in range(n))]);mesh('Articulated sleeve',v,f,'Jade',label+'UpperArm')
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=jacket;bpy.ops.object.join();parts=[jacket]
 mod=jacket.modifiers.new('Continuous shoulder tailoring','REMESH');mod.mode='VOXEL';mod.voxel_size=.009;mod.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=mod.name)
 mod=jacket.modifiers.new('Relax shoulder arcs','SMOOTH');mod.factor=.7;mod.iterations=7;bpy.ops.object.modifier_apply(modifier=mod.name)
 mod=jacket.modifiers.new('Costume topology','DECIMATE');mod.ratio=.30;bpy.ops.object.modifier_apply(modifier=mod.name)
 mod=jacket.modifiers.new('Soft garment surface','SUBSURF');mod.levels=1;bpy.ops.object.modifier_apply(modifier=mod.name)
 for uv in list(jacket.data.uv_layers):jacket.data.uv_layers.remove(uv)
 atlas_uv(jacket.data,'Jade');reweight(jacket,jacket_weights)
 for side,label in ((1,'Left'),(-1,'Right')):
  for back in (False,True):panel('Split flowing coat',side,back)
  # Anatomically rounded instep and a defined sole replace rectangular boots.
  o=loft('Continuous leather boot',[(.026,.065,.14,-.08),(.044,.066,.142,-.08),(.065,.065,.137,-.078),(.096,.063,.127,-.07),(.126,.060,.101,-.042),(.16,.057,.061,-.004),(.24,.060,.057,0),(.36,.057,.052,-.005)],'Leather',label+'Foot',48)
  for vertex in o.data.vertices:vertex.co.x+=side*.115
  reweight(o,lambda p,l=label:{l+'Foot':1-clamp((p.z-.13)/.075),l+'LowerLeg':clamp((p.z-.13)/.075)})
  o=loft('Rounded boot sole',[(.022,.066,.141,-.08),(.030,.068,.144,-.08),(.040,.066,.141,-.08)],'Ink',label+'Foot',48)
  for vertex in o.data.vertices:vertex.co.x+=side*.115
  strand('Boot stitching',[(side*.171,-.005,.17),(side*.173,-.09,.13),(side*.156,-.204,.095)],[.0015,.0015,.0006],'Copper',label+'Foot')
  for z in (.325,.353):
   o=loft('Boot cuff welt',[(z,.058,.053,-.005),(z+.006,.058,.053,-.005)],'Linen',label+'LowerLeg',32);o.location.x=side*.115
 loft('Graceful neck',[(1.57,.061,.050,0),(1.62,.059,.049,0),(1.653,.050,.044,-.006)],'Skin','Neck',40)
 loft('Curved standing collar',[(1.552,.082,.066,0),(1.578,.072,.061,-.002),(1.602,.068,.058,-.002)],'Linen','Chest',48)
 hands();face_surface(role)
 for side in (-1,1):
  ellipsoid('Contoured ear',(side*.119,.005,1.774),(.013,.013,.025),segments=24,rings=16)
  ellipsoid('Ear concha',(side*.128,-.004,1.774),(.003,.004,.012),'SkinShadow',segments=16,rings=10)
  eye(side,role)
 strand('Defined mouth',[(-.014,-.095,1.714),(0,-.102,1.713),(.014,-.095,1.714)],[.0006,.0011,.0004],'Lip',flat=.35)
 hair(role)
 for side in (-1,1):
  strand('Lapel braid',[(side*.066,-.055,1.596),(side*.101,-.089,1.559),(side*.147,-.120,1.48)],[.0018,.0022,.0007],'Copper','Chest')
  strand('Coat edge binding',[(side*.034,-.143,1.068),(side*.041,-.163,.88),(side*.044,-.177,.535)],[.0021,.0021,.0021],'Copper','Hips')
  reweight(parts[-1],coat_weights)
 o=strand('Flowing silk sash',[(.066,-.168,1.085),(.064,-.174,.96),(.073,-.182,.80),(.052,-.186,.70)],[.022,.024,.019,.001],'Sash','Hips',flat=.17)
 reweight(o,lambda p:chain_weights('Spring_Sash_',p.z,1.085,.42,'Hips'))
 if role=='Player':ellipsoid('Jade brooch',(-.123,-.134,1.410),(.012,.004,.017),'Qi','Chest',24,16)
 if role=='Guard':
  armor('Contoured cuirass',(0,-.126,1.36),(.187,.016,.149),'Ink','Chest')
  for side,label in ((1,'Left'),(-1,'Right')):
   armor('Bronze pauldron',(side*.256,0,1.526),(.078,.092,.024),'Copper',label+'Shoulder')
   for j in range(3):armor('Lamellar sleeve',(side*(.285+j*.023),-.072,1.49-j*.018),(.041,.024,.031),'Ink',label+'UpperArm')
  loft('Bronze circlet',[(1.861,.122,.106,.025),(1.872,.122,.106,.025)],'Copper',n=40)
 if role=='Caster':
  # An open shawl exposes the collar rather than covering the whole chest.
  for side in (-1,1):
   o=strand('Silken shoulder shawl',[(side*.073,.040,1.599),(side*.186,.092,1.53),(side*.237,.057,1.460)],[.023,.047,.025],'DeepJade','Chest',flat=.50)
   strand('Shawl embroidery',[(side*.075,.027,1.612),(side*.181,.071,1.552),(side*.246,.042,1.466)],[.0018,.0021,.0007],'Copper','Chest')
  ellipsoid('Violet focus',(0,-.101,1.842),(.005,.002,.008),'Qi',segments=20,rings=12)
 if role=='Elder':
  for i in range(7):
   x=(i-3)*.008;strand('Silver beard',[(x,-.089,1.702),(x*1.1,-.096,1.653),(x*.22,-.08,1.59)],[.005,.007,.0004],'Hair',flat=.38)
  for side in (-1,1):strand('Silver moustache',[(side*.004,-.101,1.725),(side*.020,-.098,1.720),(side*.030,-.089,1.71)],[.002,.003,.0004],'Hair',flat=.4)
 bpy.ops.object.select_all(action='DESELECT');body.select_set(True)
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
 # Remove collapsed inherited bevel faces before UV packing and LOD reduction.
 bm=bmesh.new();bm.from_mesh(body.data)
 bmesh.ops.dissolve_degenerate(bm,dist=.000002,edges=list(bm.edges))
 bad=[f for f in bm.faces if f.calc_area()<1e-12]
 if bad:bmesh.ops.delete(bm,geom=bad,context='FACES')
 bm.to_mesh(body.data);bm.free();body.data.validate(clean_customdata=False)
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
 for p in body.data.polygons:p.use_smooth=True
 # The old source carried custom normals. Empty vectors request new smooth
 # normals for the rebuilt geometry instead of retaining inherited facets.
 body.data.normals_split_custom_set([(0,0,0)]*len(body.data.loops))
 progress(role,'UV unwrap');regions=unwrap(body)
 progress(role,'baking atlases');images,coverage=bake_atlas(body,role,regions)
 material.node_tree.nodes.clear();nodes=material.node_tree.nodes;bs=nodes.new('ShaderNodeBsdfPrincipled');bs.inputs['Roughness'].default_value=.65;out=nodes.new('ShaderNodeOutputMaterial');material.node_tree.links.new(bs.outputs[0],out.inputs[0]);tx=nodes.new('ShaderNodeTexImage');tx.image=images[0];material.node_tree.links.new(tx.outputs['Color'],bs.inputs['Base Color'])
 tint=body.data.color_attributes.get('AnimeTint') or body.data.color_attributes.new(name='AnimeTint',type='BYTE_COLOR',domain='CORNER')
 for d in tint.data:d.color=(1,1,1,1)
 # Blink is a real deformation shape, shared by all distance meshes.
 body.shape_key_add(name='Basis');blink=body.shape_key_add(name='Blink');blink.value=0
 for p,r in zip(body.data.polygons,regions):
  name=swatches[r]['name']
  for vi in p.vertices:
   co=body.data.vertices[vi].co
   if name in ('Eyes','Iris','EyeDark') and 1.768<co.z<1.817 and co.y<-.07:blink.data[vi].co.z=1.794+(co.z-1.794)*.045
   is_lid=(name=='Hair' and 1.793<co.z<1.814) or (name=='SkinShadow' and 1.774<co.z<1.802)
   if is_lid and co.y<-.079 and .018<abs(co.x)<.084:blink.data[vi].co.z=1.795+(co.z-1.795)*.09
 lods=[body]
 for suffix,ratio in (('Medium',.35),('Far',.10)):
  o=body.copy();o.data=body.data.copy();o.name=role+'_'+suffix;scene.collection.objects.link(o);bpy.context.view_layer.objects.active=o
  # Decimation cannot apply to shape keys: retain a static low-distance silhouette.
  o.shape_key_clear();mod=o.modifiers.new('Distance silhouette','DECIMATE');mod.ratio=ratio
  while list(o.modifiers).index(mod)>0:bpy.ops.object.modifier_move_up(modifier=mod.name)
  bpy.ops.object.modifier_apply(modifier=mod.name);lods.append(o)
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in lods:o.select_set(True)
 blink.value=0
 bpy.ops.export_scene.fbx(filepath=str(OUT/(role+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',bake_anim=False,use_mesh_modifiers=True)
 blink.value=0
 body.data.calc_loop_triangles();nonzero=0
 for tri in body.data.loop_triangles:
  a,b,c=[body.data.uv_layers[0].data[i].uv for i in tri.loops]
  if abs((b-a).cross(c-a))>1e-10:nonzero+=1
 manifest.append({'role':role,'triangles':[sum(len(p.vertices)-2 for p in o.data.polygons) for o in lods],'bones':len(rig.data.bones),'unweighted':sum(not v.groups for v in body.data.vertices),'UV0_nonzero_triangles':nonzero,'UV0_triangles':len(body.data.loop_triangles),'atlasCoverage':coverage,'maps':'2048x2048 Albedo, tangent Normal, Surface masks','secondaryChains':len(chains),'blinkShapes':1})
 for o in lods:o.hide_set(True);o.hide_render=True
 models.append(body)
original.hide_set(True);original.hide_render=True
for i,body in enumerate(models):
 posed=rig.copy();posed.data=rig.data.copy();scene.collection.objects.link(posed);posed.location.x=(i-1.5)*1.1;body.parent=posed;body.location=(0,0,0)
 for mod in body.modifiers:
  if mod.type=='ARMATURE':mod.object=posed
 body.hide_set(False);body.hide_render=False
rig.hide_set(True);scene.unit_settings.system='METRIC'
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'CharacterCraft.blend'),copy=True)
(SRC/'model-audit.json').write_text(json.dumps(manifest,indent=2))
progress('All','complete')
result={'source':str(SRC/'CharacterCraft.blend'),'models':manifest}
