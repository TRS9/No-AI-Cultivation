"""Fit the waist/hair, rebuild articulated hands and split the hair into curved chains.
Run in the connected Blender, preserving the previous atelier source checkpoint.
"""
import bpy,bmesh,math,json,numpy as np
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


ROOT=(_project_root());SRC=ROOT/'ArtSource/AlchemistAtelier';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
sc=next(s for s in bpy.data.scenes if s.get('low_body')=='Atelier_Player_Body');bpy.context.window.scene=sc
if sc.get('fit_revision')==3:raise RuntimeError('Fitting already applied. Use BeforeArticulation.blend to rebuild.')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'BeforeArticulation.blend'),copy=True)
body=bpy.data.objects[sc['low_body']];rig=bpy.data.objects[sc['rig']];sc.frame_set(0)
for p in rig.pose.bones:p.matrix_basis.identity()
manifest=json.loads((SRC/'model-report.json').read_text());names={i+1:p['name'] for i,p in enumerate(manifest['parts'])}
lods=[body,bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']]
robes={i for i,n in names.items() if any(w in n for w in ('under-skirt','front robe','side robe','back robe')) and not any(w in n for w in ('hem','embroidered','embroidery'))}
fringes=[i for i,n in names.items() if 'parted swept fringe' in n];locks=[i for i,n in names.items() if 'long flowing back lock' in n];wisps=[i for i,n in names.items() if 'loose silhouette strand' in n]
rows=[(1.828,.110,.096,.009),(1.847,.112,.095,.010),(1.865,.113,.094,.013),(1.888,.114,.091,.017),(1.910,.104,.085,.020),(1.935,.082,.070,.023),(1.955,.055,.051,.025),(1.975,.020,.020,.025)]
def forehead(x,z):
 z=min(1.975,max(1.828,z))
 for a,b in zip(rows,rows[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);w,d,cy=[a[k]*(1-t)+b[k]*t for k in (1,2,3)]
   return cy-d*math.sqrt(max(.04,1-(x/w)**2))
def vparts(ob):
 result={}
 for p,a in zip(ob.data.polygons,ob.data.attributes['Part'].data):
  for i in p.vertices:result[i]=a.value
 return result
for ob in lods:
 tags=vparts(ob)
 for i,part in tags.items():
  name=names.get(part,'')
  for key in ob.data.shape_keys.key_blocks:
   p=key.data[i].co;x,y,z=p
   if part in robes:
    t=max(0,min(1,(z-.88)/.225));t=t*t*(3-2*t)
    p.x=x*(1-.25*t)
    cinched=math.copysign(.116*math.sqrt(max(.02,1-(p.x/.170)**2)),y)
    p.y=y*(1-t)+cinched*t;p.z=z+.030*t
   if part in fringes:
    t=max(0,min(1,(1.985-z)/.04));target=forehead(x,z)-.012
    p.y=y*(1-t)+target*t
  ob.data.vertices[i].co=ob.data.shape_keys.key_blocks['Basis'].data[i].co
  if 'long slender neck' in name:
   p=ob.data.vertices[i].co;t=max(0,min(1,(p.z-1.61)/.09))
   for g in list(ob.data.vertices[i].groups):ob.vertex_groups[g.group].remove([i])
   for n,w in [('Chest',1-t),('Head',t)]:
    if w>.00001:ob.vertex_groups[n].add([i],w,'REPLACE')
 # Pin the cinched rows. Freedom begins below the belt overlap.
 for p,a in zip(ob.data.polygons,ob.data.attributes['Part'].data):
  if a.value in robes:
   for li in p.loop_indices:
    z=ob.data.vertices[ob.data.loops[li].vertex_index].co.z
    ob.data.uv_layers['PhysicsUV3'].data[li].uv=(1,max(0,1.092-z)*.72)

# Use each clump's actual curve, rather than eleven parallel straight chains.
tags=vparts(body);chain_parts={};chains={}
for prefix,parts,count in [('Lock',locks,5),('Wisp',wisps,5),('Fringe',fringes,2)]:
 for j,part in enumerate(parts):
  ps=[body.data.vertices[i].co.copy() for i,p in tags.items() if p==part]
  top=1.94 if prefix!='Fringe' else max(p.z for p in ps)-.03;bottom=min(p.z for p in ps)+.003
  points=[]
  for z in np.linspace(top,bottom,count+1):
   closest=sorted(ps,key=lambda p:abs(p.z-z))[:max(10,len(ps)//30)]
   p=sum(closest,Vector())/len(closest);p.z=float(z);points.append(p)
  name=f'Spring_{prefix}{j:02d}_';chains[name]=points;chain_parts[part]=(name,count,top,bottom)
bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
for prefix,points in chains.items():
 for k in range(len(points)-1):
  n=prefix+str(k);b=rig.data.edit_bones.get(n) or rig.data.edit_bones.new(n);b.head=points[k];b.tail=points[k+1];b.parent=rig.data.edit_bones['Head'] if k==0 else rig.data.edit_bones[prefix+str(k-1)];b.use_connect=k>0
bpy.ops.object.mode_set(mode='OBJECT')
for ob in lods:
 for i,part in vparts(ob).items():
  if part not in chain_parts:continue
  prefix,count,top,bottom=chain_parts[part];z=ob.data.vertices[i].co.z;t=max(0,min(count,(top-z)/(top-bottom)*count))
  idx=int(t);f=t-idx;weights={'Head':1-f,prefix+'0':f} if idx==0 else {prefix+str(min(idx-1,count-1)):1-f,prefix+str(min(idx,count-1)):f}
  for g in list(ob.data.vertices[i].groups):ob.vertex_groups[g.group].remove([i])
  for n,w in weights.items():
   if w>1e-5:(ob.vertex_groups.get(n) or ob.vertex_groups.new(name=n)).add([i],w,'REPLACE')

# Rebuild the inherited decimated hands as smooth, joint-aware surfaces.
images={};arrays={}
for key,file in [('Albedo','PlayerAlbedo.png'),('Surface','PlayerSurface.png'),('Normal','PlayerNormal.png')]:
 im=bpy.data.images.load(str(OUT/file),check_existing=True);im.colorspace_settings.name='Non-Color';im.reload();a=np.empty(im.size[0]*im.size[1]*4,np.float32);im.pixels.foreach_get(a);images[key]=im;arrays[key]=a.reshape(im.size[1],im.size[0],4)
N=images['Albedo'].size[0];occupied=arrays['Albedo'][:,:,:3].max(2)>.01;slots=[]
for y in range(8,N-260,264):
 for x in range(8,N-68,72):
  if not occupied[y:y+256,x:x+64].any():slots.append((x,y));occupied[y:y+256,x:x+64]=True
  if len(slots)>=12:break
 if len(slots)>=12:break
if len(slots)<12:raise RuntimeError('Not enough free atlas area for the new hand islands')
hand_parts=[]
def make_surface(name,side,rings,bonefn,slot):
 verts=[];faces=[];n=12
 for x,y,z,ry,rz in rings:
  for k in range(n):a=2*math.pi*k/n;verts.append((side*x,y+ry*math.cos(a),z+rz*math.sin(a)))
 for j in range(len(rings)-1):
  for k in range(n):a=j*n+k;b=j*n+(k+1)%n;faces.append((a,b,b+n,a+n))
 faces+=[tuple(range(n-1,-1,-1)),tuple((len(rings)-1)*n+k for k in range(n))]
 me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();ob=bpy.data.objects.new(name,me);sc.collection.objects.link(ob)
 if side<0:
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
 for p in me.polygons:p.use_smooth=True
 region=me.attributes.new('Region','INT','FACE');part=me.attributes.new('Part','INT','FACE');partid=len(manifest['parts'])+1
 for p in me.polygons:region.data[p.index].value=2;part.data[p.index].value=partid
 for key in ['Face','Closure']:me.attributes.new(key,'FLOAT','POINT')
 color=me.color_attributes.new(name='FaceMask',type='FLOAT_COLOR',domain='POINT')
 for c in color.data:c.color=(1,1,1,0)
 me.color_attributes.active_color=color
 layers=[me.uv_layers.new(name=k) for k in ['SurfaceUV0','FaceProjectionUV1','SemanticUV2','PhysicsUV3']];ox,oy=slot
 for p in me.polygons:
  for li in p.loop_indices:
   vi=me.loops[li].vertex_index;j,k=divmod(vi,n)
   if p.index>=len(me.polygons)-2:
    a=2*math.pi*k/n;layers[0].data[li].uv=((ox+32+22*math.cos(a))/N,(oy+(20 if p.index==len(me.polygons)-2 else 235)+12*math.sin(a))/N)
   else:
    seam=p.index%n==n-1;ku=n if seam and k==0 else k
    layers[0].data[li].uv=((ox+5+54*ku/n)/N,(oy+5+246*j/(len(rings)-1))/N)
   layers[1].data[li].uv=(0,0);layers[2].data[li].uv=(.625,.125);layers[3].data[li].uv=(0,0)
 for i,v in enumerate(me.vertices):
  for group,w in bonefn(v.co).items():
   if w>1e-6:(ob.vertex_groups.get(group) or ob.vertex_groups.new(name=group)).add([i],w,'REPLACE')
 ob.data.materials.append(body.data.materials[0]);hand_parts.append(ob);manifest['parts'].append({'name':name,'region':'Skin','quads':(len(rings)-1)*n,'triangles':sum(len(p.vertices)-2 for p in me.polygons)})
 # Painted skin with subtle transverse knuckle creases; flat tangent normals.
 xx,yy=np.meshgrid(np.arange(64),np.arange(256));v=yy/255;crease=sum(np.exp(-((v-c)/.008)**2) for c in [.34,.62]);tone=1-.035*crease
 arrays['Albedo'][oy:oy+256,ox:ox+64,:3]=np.array([.79,.63,.48])*tone[:,:,None];arrays['Albedo'][oy:oy+256,ox:ox+64,3]=1
 for key,value in [('Surface',(1,0,1,.20)),('Normal',(.5,.5,1,1))]:
  a=arrays[key];scale=a.shape[0]/N;x0=int(ox*scale);x1=math.ceil((ox+64)*scale);y0=int(oy*scale);y1=math.ceil((oy+256)*scale);a[y0:y1,x0:x1]=value
 return ob
slot=iter(slots)
for side,label in [(1,'Left'),(-1,'Right')]:
 def palm_weights(p,label=label):return {label+'Hand':1}
 make_surface('Atelier '+label+' shaped palm',side,[(.769,0,1.510,.018,.014),(.785,0,1.510,.023,.016),(.808,.001,1.511,.030,.017),(.834,.001,1.511,.033,.015),(.859,.001,1.510,.029,.012)],palm_weights,next(slot))
 for finger,y,length,r in [('Index',-.029,.090,.0072),('Middle',-.010,.104,.008),('Ring',.010,.095,.0075),('Little',.028,.073,.0063),('Thumb',-.037,.070,.0085)]:
  root=.846 if finger!='Thumb' else .794;rings=[]
  for u in [0,.10,.27,.37,.49,.62,.72,.86,.96,1]:
   x=root+length*u;cy=y if finger!='Thumb' else y-.043*u;z=1.510-.003*u if finger!='Thumb' else 1.503
   radius=r*(1-.45*u)*(1+.10*math.exp(-((u-.35)/.1)**2));radius*=1 if u<.96 else .75 if u<1 else .20
   rings.append((x,cy,z,radius,radius*.83))
  def finger_weights(p,label=label,finger=finger,root=root,length=length):
   u=max(0,min(1,(abs(p.x)-root)/length));bones=[label+finger+k for k in ['Proximal','Intermediate','Distal']]
   if u<.13:return {label+'Hand':1-u/.13,bones[0]:u/.13}
   if u<.42:return {bones[0]:1}
   if u<.55:return {bones[0]:1-(u-.42)/.13,bones[1]:(u-.42)/.13}
   if u<.72:return {bones[1]:1}
   return {bones[1]:1-min(1,(u-.72)/.15),bones[2]:min(1,(u-.72)/.15)}
  make_surface('Atelier '+label+' articulated '+finger,side,rings,finger_weights,next(slot))
for ob in lods:
 bpy.ops.object.select_all(action='DESELECT');ob.hide_set(False);ob.select_set(True);bpy.context.view_layer.objects.active=ob;ob.active_shape_key_index=0;bpy.ops.object.mode_set(mode='EDIT')
 bm=bmesh.from_edit_mesh(ob.data);doomed=[v for v in bm.verts if abs(v.co.x)>.764 and v.co.z>1.39];bmesh.ops.delete(bm,geom=doomed,context='VERTS');bmesh.update_edit_mesh(ob.data);bpy.ops.object.mode_set(mode='OBJECT')
 for hand in hand_parts:
  copy=hand.copy();copy.data=hand.data.copy();sc.collection.objects.link(copy);copy.select_set(True)
 bpy.context.view_layer.objects.active=ob;bpy.ops.object.join();ob.data.uv_layers.active_index=0;ob.data.color_attributes.active_color=ob.data.color_attributes['FaceMask']
 for p in ob.data.polygons:p.use_smooth=True
for hand in hand_parts:bpy.data.objects.remove(hand,do_unlink=True)
for key,im in images.items():im.pixels.foreach_set(arrays[key].ravel());im.save();im.colorspace_settings.name='sRGB' if key=='Albedo' else 'Non-Color'
(SRC/'model-report.json').write_text(json.dumps(manifest,indent=2));sc['fit_revision']=3
sc.frame_set(0)
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for ob in lods:ob.hide_set(False);ob.select_set(True);ob.data.shape_keys.key_blocks['Blink'].value=0
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'))
result={'bones':len(rig.data.bones),'independent_chains':len(chains),'hands_rebuilt':12,'waist_fitted':True,'forehead_fitted':True}
