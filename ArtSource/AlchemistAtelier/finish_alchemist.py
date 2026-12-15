"""Final silhouette and face paint refinements in the open Blender scene."""
import bpy,bmesh,json,math,numpy as np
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
scene=bpy.context.scene;body=bpy.data.objects[scene['low_body']];rig=bpy.data.objects[scene['rig']]
manifest=json.loads((SRC/'model-report.json').read_text())['parts'];ridges={i+1 for i,p in enumerate(manifest) if 'topknot folded lock' in p['name']};neck={i+1 for i,p in enumerate(manifest) if 'long slender neck' in p['name']}
lods=[body]+[o for o in scene.objects if o.name in ('Atelier_Player_Medium','Atelier_Player_Far')]
for bone in rig.pose.bones:bone.matrix_basis.identity()
for obj in lods:
 bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
 bpy.ops.object.mode_set(mode='EDIT');bm=bmesh.from_edit_mesh(obj.data);part=bm.faces.layers.int['Part'];bmesh.ops.delete(bm,geom=[f for f in bm.faces if f[part] in ridges],context='FACES');bmesh.update_edit_mesh(obj.data);bpy.ops.object.mode_set(mode='OBJECT')
 for vertex in obj.data.vertices:
  if obj.data.attributes['Face'].data[vertex.index].value<.5:continue
  x,y,z=vertex.co
  amount=.12*math.exp(-((abs(x)-.046)/.037)**4-((z-1.825)/.024)**4)
  for key in obj.data.shape_keys.key_blocks:
   p=key.data[vertex.index].co;p.z=1.825+(p.z-1.825)*(1-amount)
  vertex.co=obj.data.shape_keys.key_blocks['Basis'].data[vertex.index].co
 obj.data.shape_keys.key_blocks['Blink'].value=0
# Paint the face accents and inner jade collar into the existing packed UVs.
image=next(m for m in body.data.materials if m.name=='Atelier Player').node_tree.nodes.get('Image Texture').image
image.colorspace_settings.name='Non-Color';image.reload();N=image.size[0];pixels=np.empty(N*N*4,np.float32);image.pixels.foreach_get(pixels);pixels=pixels.reshape(N,N,4)
surface=bpy.data.images.get('Atelier Player Surface');mask=np.empty(N*N*4,np.float32);surface.pixels.foreach_get(mask);mask=mask.reshape(N,N,4)
def srgb(c):return np.where(c<=.0031308,c*12.92,1.055*np.power(np.maximum(c,0),1/2.4)-.055)
coords=np.array([v.co[:] for v in body.data.vertices],np.float32);body.data.calc_loop_triangles();uv=body.data.uv_layers[0].data
for tri in body.data.loop_triangles:
 p=body.data.polygons[tri.polygon_index];region=body.data.attributes['Region'].data[p.index].value;part=body.data.attributes['Part'].data[p.index].value
 if region not in (2,12):continue
 if region==2 and not any(body.data.attributes['Face'].data[i].value>.5 for i in tri.vertices) and part not in neck:continue
 t=np.array([uv[i].uv[:] for i in tri.loops])*N;lo=np.maximum(0,np.floor(t.min(0)).astype(int));hi=np.minimum(N-1,np.ceil(t.max(0)).astype(int))
 xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5);den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
 if abs(den)<1e-9:continue
 a=((t[1,1]-t[2,1])*(xx-t[2,0])+(t[2,0]-t[1,0])*(yy-t[2,1]))/den;b=((t[2,1]-t[0,1])*(xx-t[2,0])+(t[0,0]-t[2,0])*(yy-t[2,1]))/den;c=1-a-b;inside=(a>=0)&(b>=0)&(c>=0)
 xyz=a[...,None]*coords[tri.vertices[0]]+b[...,None]*coords[tri.vertices[1]]+c[...,None]*coords[tri.vertices[2]];x,y,z=np.moveaxis(xyz,-1,0);iy,ix=np.where(inside);iy+=lo[1];ix+=lo[0]
 rgb=pixels[iy,ix,:3].copy()
 if region==12:
  dx=(x-np.sign(x)*.046)/.0092;dz=(z-1.825)/.0094
  glint=np.exp(-((dx+.27)/.20)**4-((dz-.35)/.17)**4)*.95
  rgb=rgb*(1-glint[inside,None])+np.array((.93,.99,1))*glint[inside,None]
 elif part in neck:
  cloth=(z<1.638+.019*np.clip(abs(x)/.044,0,1)).astype(float);rgb=rgb*(1-cloth[inside,None])+srgb(np.array((.022,.125,.085)))*cloth[inside,None];mask[iy,ix,0]*=1-cloth[inside]
 else:
  # A narrow, softly painted nose edge provides definition in flat anime light.
  line=np.exp(-((x-.007)/.004)**4-((z-1.782)/.0016)**4)*(y<-.075)*.30
  rgb=rgb*(1-line[inside,None])+srgb(np.array((.43,.23,.14)))*line[inside,None]
 pixels[iy,ix,:3]=rgb
image.pixels.foreach_set(pixels.ravel());image.save();image.colorspace_settings.name='sRGB';surface.pixels.foreach_set(mask.ravel());surface.save()
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for obj in lods:obj.hide_set(False);obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
for obj in lods:obj.data.shape_keys.key_blocks['Blink'].value=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'))
report=json.loads((SRC/'bake-report.json').read_text());report['lod_triangles']=[sum(len(p.vertices)-2 for p in o.data.polygons) for o in lods];report['vertices']=len(body.data.vertices);(SRC/'bake-report.json').write_text(json.dumps(report,indent=2))
(SRC/'progress.json').write_text(json.dumps({'stage':'final face, collar and topknot refinement exported'}));result=report
