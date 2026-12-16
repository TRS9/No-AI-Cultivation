"""Apply once to the atelier source through Blender MCP. Preserve the packed UV atlas."""
import bpy, math, json, numpy as np
from pathlib import Path
from mathutils import Vector, Quaternion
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
SRC=ROOT/'ArtSource/AlchemistAtelier';OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
sc=bpy.context.scene;body=bpy.data.objects[sc['low_body']];rig=bpy.data.objects[sc['rig']]
if sc.get('structure_revision')==2:raise RuntimeError('Refinement already applied; use BeforeStructuralRefinement.blend to rebuild.')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'BeforeStructuralRefinement.blend'),copy=True)
for p in rig.pose.bones:p.matrix_basis.identity()
mf=json.loads((SRC/'model-report.json').read_text())['parts'];names={i+1:p['name'] for i,p in enumerate(mf)}
fringes=[i for i,n in names.items() if 'parted swept fringe' in n]
locks=[i for i,n in names.items() if 'long flowing back lock' in n]
robes={i for i,n in names.items() if any(w in n for w in ('under-skirt','front robe','side robe','back robe','botanical embroidery','embroidered leaf'))}
aprons={i for i,n in names.items() if any(w in n for w in ('utility apron','apron embroidered','apron corner'))}
lods=[body,bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']]
def cat(points,t):
 pts=[Vector(p) for p in points];u=min(t*(len(pts)-1),len(pts)-1-1e-7);j=int(u);a=u-j
 p0,p1,p2,p3=pts[max(0,j-1)],pts[j],pts[j+1],pts[min(j+2,len(pts)-1)]
 return .5*((2*p1)+(-p0+p2)*a+(2*p0-5*p1+4*p2-p3)*a*a+(-p0+3*p1-3*p2+p3)*a*a*a)
bangs={}
for idx,part in enumerate(fringes):
 side=-1 if idx<3 else 1;j=idx if idx<3 else idx-3;x=side*(.034+j*.030)
 old=[(side*.011,-.034,1.990),(x*.70,-.073,1.965),(x,-.103,1.918),(x-side*.013,-.089,1.867+j*.009)]
 tipz=[1.870,1.891,1.828,1.882,1.846][idx]
 tipx=[-.018,-.065,-.108,.038,.102][idx]
 new=[(side*.010,-.048,2.012),(side*(.030+j*.018),-.091,1.990-j*.006),(side*(.045+j*.023),-.112,1.930-j*.008),(tipx,-.103 if j<2 else -.059,tipz)]
 bangs[part]=(old,new)
def change(p,part):
 x,y,z=p;name=names.get(part,'')
 if part in bangs:
  old,new=bangs[part];samples=[cat(old,k/96) for k in range(97)];k=min(range(97),key=lambda k:(p-samples[k]).length_squared);t=k/96
  off=p-samples[k];fade=1 if t<.56 else max(.025,(1-t)/.44)**.68
  p=cat(new,t)+Vector((off.x*1.10*fade,off.y*1.12*fade,off.z*.85*fade))
 elif 'fitted parted scalp' in name:
  p=Vector((x*1.13,(y-.027)*1.13+.027,1.85+(z-1.85)*1.14))
 elif any(w in name for w in ('sculpted topknot','hair pin')):p.z+=.024
 elif any(w in name for w in ('concave iris','cornea lens','pupil')):
  center=math.copysign(.046,x);p.x=center+(x-center)*1.24;p.z=1.825+(z-1.825)*1.24
 elif 'upper lash' in name:
  side=math.copysign(1,x);u=np.clip((abs(x)-.018)/.056,0,1)
  # Broader navy graphic stroke, tapered inner corner and lifted outer wing.
  centerz=1.826+.011*math.sin(float(u)*math.pi)+.002*float(u)
  p.z=centerz+(z-centerz)*1.75+.0014*math.sin(float(u)*math.pi)
  p.y-=.0017
  if u>.83:p.x+=side*.004*((float(u)-.83)/.17);p.z+=.0025*((float(u)-.83)/.17)
 elif 'subtle mouth' in name:p.y-=.0006;p.z=1.7435+(z-1.7435)*1.18
 elif any(w in name for w in ('waist belt','belt braided border','belt buckle','buckle inset')):
  if abs(x)<.15 and y<0:p.y-=.012
  else:p.x*=1.07;p.y*=1.105
 elif 'jade sleeve' in name or 'leather bracer' in name or 'bracer embossed' in name:
  t=np.clip((abs(x)-.52)/.24,0,1);factor=1-.16*float(t)
  p.y*=factor;p.z=1.501+(z-1.501)*factor
 if part in robes:
  t=np.clip((1.105-z)/.755,0,1);sgn=1 if y>0 else -1
  p.y+=sgn*(.026+.009*math.sin(abs(x)*66+z*21)*math.exp(-((z-1.02)/.14)**2)+.006*math.sin(abs(x)*80+z*7)*float(t))
  if abs(x)<.053:p.x=math.copysign(abs(x)+.020*float(t)**1.5,x)
  p.x*=1+.085*float(t)
 return p
# Independent clumps retain separate roots and frequencies in the runtime solver.
bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
for j,part in enumerate(locks):
 x=(j-5)*.022
 for k in range(3):
  b=rig.data.edit_bones.new(f'Spring_Lock{j:02d}_{k}');b.head=(x,.132+k*.043,1.94-k*.235);b.tail=(x,.175+k*.043,1.705-k*.235)
  b.parent=rig.data.edit_bones['Head'] if k==0 else rig.data.edit_bones[f'Spring_Lock{j:02d}_{k-1}'];b.use_connect=k>0
bpy.ops.object.mode_set(mode='OBJECT')
for ob in lods:
 bypart={};vpart={}
 for poly,a in zip(ob.data.polygons,ob.data.attributes['Part'].data):
  for i in poly.vertices:vpart[i]=a.value
 for i,part in vpart.items():bypart.setdefault(part,[]).append(i)
 for i,part in vpart.items():
  for key in ob.data.shape_keys.key_blocks:key.data[i].co=change(key.data[i].co.copy(),part)
  ob.data.vertices[i].co=ob.data.shape_keys.key_blocks['Basis'].data[i].co
 for j,part in enumerate(locks):
  for i in bypart.get(part,[]):
   for g in list(ob.data.vertices[i].groups):ob.vertex_groups[g.group].remove([i])
   t=np.clip((1.94-ob.data.vertices[i].co.z)/.705,0,1)*3
   weights={'Head':1-t,f'Spring_Lock{j:02d}_0':t} if t<1 else ({f'Spring_Lock{j:02d}_0':2-t,f'Spring_Lock{j:02d}_1':t-1} if t<2 else {f'Spring_Lock{j:02d}_1':3-t,f'Spring_Lock{j:02d}_2':t-2})
   for n,w in weights.items():
    if w>1e-6:(ob.vertex_groups.get(n) or ob.vertex_groups.new(name=n)).add([i],float(w),'REPLACE')
 # Robe skinning is its moving waist anchor; actual cloth solves the lower surface.
 for part in robes:
  for i in bypart.get(part,[]):
   for g in list(ob.data.vertices[i].groups):ob.vertex_groups[g.group].remove([i])
   ob.vertex_groups['Hips'].add([i],1,'REPLACE')
 layer=ob.data.uv_layers.get('PhysicsUV3') or ob.data.uv_layers.new(name='PhysicsUV3')
 for poly,tag in zip(ob.data.polygons,ob.data.attributes['Part'].data):
  kind=1 if tag.value in robes else 2 if tag.value in aprons else 0
  for li in poly.loop_indices:
   z=ob.data.vertices[ob.data.loops[li].vertex_index].co.z
   distance=max(0,1.075-z)*1.08 if kind==1 else max(0,1.055-z)*.28 if kind==2 else 0
   layer.data[li].uv=(kind,distance)
 ob.data.uv_layers.active_index=0;ob.data.uv_layers[0].active_render=True
 ob.data.normals_split_custom_set([(0,0,0)]*len(ob.data.loops));ob.data.update()
 ob.data.shape_keys.key_blocks['Blink'].value=0
# Paint stronger lash/lip framing and precise iris glints into the original UV islands.
im=bpy.data.materials['Atelier Player'].node_tree.nodes.get('Image Texture').image;im.colorspace_settings.name='Non-Color';im.reload();N=im.size[0];pix=np.empty(N*N*4,np.float32);im.pixels.foreach_get(pix);pix=pix.reshape(N,N,4)
body.data.calc_loop_triangles();uv=body.data.uv_layers[0].data;coords=np.array([v.co[:] for v in body.data.vertices])
for tri in body.data.loop_triangles:
 poly=body.data.polygons[tri.polygon_index];part=body.data.attributes['Part'].data[poly.index].value;name=names.get(part,'');region=body.data.attributes['Region'].data[poly.index].value
 if not any(s in name for s in ('upper lash','subtle mouth','concave iris')) and region!=2:continue
 t=np.array([uv[i].uv[:] for i in tri.loops])*N;lo=np.maximum(0,np.floor(t.min(0)).astype(int));hi=np.minimum(N-1,np.ceil(t.max(0)).astype(int));xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5)
 den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
 if abs(den)<1e-9:continue
 a=((t[1,1]-t[2,1])*(xx-t[2,0])+(t[2,0]-t[1,0])*(yy-t[2,1]))/den;b=((t[2,1]-t[0,1])*(xx-t[2,0])+(t[0,0]-t[2,0])*(yy-t[2,1]))/den;c=1-a-b;inside=(a>=0)&(b>=0)&(c>=0)
 xyz=a[...,None]*coords[tri.vertices[0]]+b[...,None]*coords[tri.vertices[1]]+c[...,None]*coords[tri.vertices[2]];x,y,z=np.moveaxis(xyz,-1,0);iy,ix=np.where(inside);iy+=lo[1];ix+=lo[0];rgb=pix[iy,ix,:3].copy()
 if 'upper lash' in name:rgb[:]=(.047,.074,.089)
 elif 'subtle mouth' in name:
  center=np.exp(-(x/.014)**2)[inside];rgb=rgb*(1-center[:,None]*.8)+np.array((.34,.15,.13))*center[:,None]*.8
 elif 'concave iris' in name:
  dx=(x-np.sign(x)*.046)/(.0092*1.24);dz=(z-1.825)/(.0094*1.24);glint=np.exp(-((dx+.30)/.18)**4-((dz-.35)/.17)**4)[inside]
  rgb=rgb*(1-glint[:,None])+np.array((.98,1,1))*glint[:,None]
 else:
  nose=np.exp(-(x/.003)**4-((z-1.780)/.0013)**4)*(y<-.075);lip=np.exp(-(x/.0027)**2-((z-1.736)/.0010)**2)*(y<-.05)
  amount=(nose*.48+lip*.35)[inside];rgb=rgb*(1-amount[:,None])+np.array((.48,.25,.19))*amount[:,None]
 pix[iy,ix,:3]=rgb
im.pixels.foreach_set(pix.ravel());im.save();im.colorspace_settings.name='sRGB'
sc['structure_revision']=2
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for ob in lods:ob.hide_set(False);ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'))
result={'revision':2,'separate_hair_chains':11,'bones':len(rig.data.bones),'robe_parts':len(robes),'packed_uv_preserved':True}
