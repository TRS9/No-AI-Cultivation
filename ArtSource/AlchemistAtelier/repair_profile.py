"""Volume-preserving fringe fitting, apron overlap and clean neck surface paint."""
import bpy,math,json,numpy as np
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
if sc.get('profile_revision')==1:raise RuntimeError('Already repaired')
body=bpy.data.objects[sc['low_body']];rig=bpy.data.objects[sc['rig']];sc.frame_set(0)
for p in rig.pose.bones:p.matrix_basis.identity()
with bpy.data.libraries.load(str(SRC/'BeforeArticulation.blend'),link=False) as (src,dst):dst.meshes=[body.data.name]
old=dst.meshes[0];manifest=json.loads((SRC/'model-report.json').read_text());names={i+1:p['name'] for i,p in enumerate(manifest['parts'])}
fringes=[i for i,n in names.items() if 'parted swept fringe' in n];aprons={i for i,n in names.items() if 'utility apron' in n};neck=next(i for i,n in names.items() if 'long slender neck' in n)
def parts(me):
 d={}
 for p,a in zip(me.polygons,me.attributes['Part'].data):
  for i in p.vertices:d[i]=a.value
 return d
oldtags=parts(old);reference={p:[old.vertices[i].co.copy() for i,t in oldtags.items() if t==p] for p in fringes}
lods=[body,bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']]
for ob in lods:
 for i,part in parts(ob.data).items():
  if part in fringes:
   current=ob.data.vertices[i].co;ref=min(reference[part],key=lambda p:(p.x-current.x)**2+(p.z-current.z)**2+(.02*(p.y-current.y))**2)
   for key in ob.data.shape_keys.key_blocks:
    p=key.data[i].co;u=max(0,min(1,(1.985-ref.z)/.050));offset=(.028+.019*min(1,abs(ref.x)/.1))*u*u*(3-2*u);p.y=ref.y+offset
   ob.data.vertices[i].co=ob.data.shape_keys.key_blocks['Basis'].data[i].co
  if part in aprons:
   for key in ob.data.shape_keys.key_blocks:
    p=key.data[i].co;t=max(0,min(1,(p.z-.94)/.158));t=t*t*(3-2*t);p.x*=1-.10*t;target=-.113*math.sqrt(max(.02,1-(p.x/.168)**2));p.y=p.y*(1-t)+target*t;p.z+=.032*t
   ob.data.vertices[i].co=ob.data.shape_keys.key_blocks['Basis'].data[i].co
  if part==neck:ob.data.color_attributes['FaceMask'].data[i].color=(1,1,1,1)
 ob.data.normals_split_custom_set([(0,0,0)]*len(ob.data.loops));ob.data.update()
# Repaint the neck; the old texture-painted collar produced broken triangular
# green patches on its side. The actual collar mesh supplies the cloth edge.
body.data.calc_loop_triangles();uv=body.data.uv_layers[0].data;images={};arrays={}
for key,file in [('Albedo','PlayerAlbedo.png'),('Surface','PlayerSurface.png')]:
 im=bpy.data.images.load(str(OUT/file),check_existing=True);im.colorspace_settings.name='Non-Color';im.reload();images[key]=im
 N=im.size[0];a=np.empty(N*N*4,np.float32);im.pixels.foreach_get(a);arrays[key]=a.reshape(N,N,4)
N=images['Albedo'].size[0];painted=np.zeros((N,N),bool)
for tri in body.data.loop_triangles:
 if body.data.attributes['Part'].data[tri.polygon_index].value!=neck:continue
 t=np.array([uv[i].uv[:] for i in tri.loops])*N;lo=np.maximum(0,np.floor(t.min(0)).astype(int));hi=np.minimum(N-1,np.ceil(t.max(0)).astype(int));xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5)
 den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
 if abs(den)<1e-10:continue
 a=((t[1,1]-t[2,1])*(xx-t[2,0])+(t[2,0]-t[1,0])*(yy-t[2,1]))/den;b=((t[2,1]-t[0,1])*(xx-t[2,0])+(t[0,0]-t[2,0])*(yy-t[2,1]))/den;inside=(a>=-.005)&(b>=-.005)&(a+b<=1.005);iy,ix=np.where(inside);painted[iy+lo[1],ix+lo[0]]=True
for _ in range(4):painted|=np.roll(painted,1,0)|np.roll(painted,-1,0)|np.roll(painted,1,1)|np.roll(painted,-1,1)
arrays['Albedo'][painted,:3]=(.84,.71,.59);arrays['Surface'][painted]=(1,0,1,.2)
for key,im in images.items():im.pixels.foreach_set(arrays[key].ravel());im.save();im.colorspace_settings.name='sRGB' if key=='Albedo' else 'Non-Color'
sc['profile_revision']=1;bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for ob in lods:ob.select_set(True);ob.data.shape_keys.key_blocks['Blink'].value=0
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));result={'fringe_volume_preserved':True,'apron_tucked':True,'neck_repainted':True}
