"""Bake graphic embroidery into the fabric atlas; clear the solid forehead hairline."""
import bpy,math,json,numpy as np
from pathlib import Path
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
sc=next(s for s in bpy.data.scenes if s.get('low_body')=='Atelier_Player_Body');bpy.context.window.scene=sc;body=bpy.data.objects[sc['low_body']];rig=bpy.data.objects[sc['rig']]
if not sc.get('polished_hairline'):
 for ob in [body,bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']]:
  ids={i for p,t in zip(ob.data.polygons,ob.data.attributes['Part'].data) if t.value==79 for i in p.vertices}
  for i in ids:
   for key in ob.data.shape_keys.key_blocks:
    p=key.data[i].co;front=max(0,min(1,(-p.y+.015)/.11));low=max(0,min(1,(1.965-p.z)/.10));p.z+=.042*front*low
   ob.data.vertices[i].co=ob.data.shape_keys.key_blocks['Basis'].data[i].co
 sc['polished_hairline']=True
names={i+1:p['name'] for i,p in enumerate(json.loads((SRC/'model-report.json').read_text())['parts'])}
image=bpy.data.materials['Atelier Player'].node_tree.nodes.get('Image Texture').image;image.colorspace_settings.name='Non-Color';image.reload();N=image.size[0];pixels=np.empty(N*N*4,np.float32);image.pixels.foreach_get(pixels);pixels=pixels.reshape(N,N,4)
surface=bpy.data.images.get('Atelier Player Surface') or bpy.data.images.load(str(OUT/'PlayerSurface.png'),check_existing=True);surface.colorspace_settings.name='Non-Color'
if surface.size[0]!=N:surface.scale(N,N)
mask=np.empty(N*N*4,np.float32);surface.pixels.foreach_get(mask);mask=mask.reshape(N,N,4)
body.data.calc_loop_triangles();coords=np.array([v.co[:] for v in body.data.vertices]);uv=body.data.uv_layers[0].data
for tri in body.data.loop_triangles:
 poly=body.data.polygons[tri.polygon_index];part=body.data.attributes['Part'].data[poly.index].value;name=names.get(part,'');region=body.data.attributes['Region'].data[poly.index].value
 garment=region in (0,7) and max(coords[i,2] for i in tri.vertices)<1.11
 brow='adult eyebrow' in name
 if not garment and not brow:continue
 t=np.array([uv[i].uv[:] for i in tri.loops])*N;lo=np.maximum(0,np.floor(t.min(0)).astype(int));hi=np.minimum(N-1,np.ceil(t.max(0)).astype(int));xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5)
 den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
 if abs(den)<1e-9:continue
 a=((t[1,1]-t[2,1])*(xx-t[2,0])+(t[2,0]-t[1,0])*(yy-t[2,1]))/den;b=((t[2,1]-t[0,1])*(xx-t[2,0])+(t[0,0]-t[2,0])*(yy-t[2,1]))/den;c=1-a-b;inside=(a>=0)&(b>=0)&(c>=0)
 xyz=a[...,None]*coords[tri.vertices[0]]+b[...,None]*coords[tri.vertices[1]]+c[...,None]*coords[tri.vertices[2]];x,y,z=np.moveaxis(xyz,-1,0);iy,ix=np.where(inside);iy+=lo[1];ix+=lo[0];rgb=pixels[iy,ix,:3].copy()
 if brow:rgb[:]=(.08,.11,.13)
 else:
  # Fine botanical hem stitching is physically part of the cloth surface.
  hem=.374+.025*np.sin(np.clip((abs(x)-.015)/.24,0,1)*math.pi)
  gold=np.exp(-((z-hem)/.0017)**4)
  stemx=.15+.009*np.sin((z-.40)*56);gold=np.maximum(gold,np.exp(-((abs(x)-stemx)/.0014)**4)*((z>.400)&(z<.495)))
  for k in range(4):
   zz=.412+k*.021;dx=(abs(x)-(.15+(-1 if k%2 else 1)*.009));dz=z-zz;leaf=((dx*.8+dz*.6)/.011)**2+((-dx*.6+dz*.8)/.0035)**2
   gold=np.maximum(gold,np.exp(-((leaf-1)/.24)**2)*.90)
  g=gold[inside];rgb=rgb*(1-g[:,None])+np.array((.78,.60,.30))*g[:,None];mask[iy,ix,1]=np.maximum(mask[iy,ix,1],g*.32)
 pixels[iy,ix,:3]=rgb
image.pixels.foreach_set(pixels.ravel());image.save();image.colorspace_settings.name='sRGB';surface.pixels.foreach_set(mask.ravel());surface.save()
sc.frame_set(0)
for p in rig.pose.bones:p.matrix_basis.identity()
lods=[body,bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']]
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for ob in lods:ob.hide_set(False);ob.select_set(True);ob.data.shape_keys.key_blocks['Blink'].value=0
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));result={'hairline_lifted':True,'embroidery_in_atlas':True,'eyebrow_graphic_framing':True}
