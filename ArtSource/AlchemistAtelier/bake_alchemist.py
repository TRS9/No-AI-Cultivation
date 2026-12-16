"""Run inside the open Blender MCP session after model_alchemist.py.
UVs, position-painted colour, isolated high-to-low normal bakes and game LODs.
The original character scene and meshes are preserved.
"""
import bpy, bmesh, json, math, numpy as np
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
SRC=ROOT/'ArtSource/AlchemistAtelier'; OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast'
scene=bpy.context.scene; body=bpy.data.objects[scene['low_body']]; rig=bpy.data.objects[scene['rig']]
def progress(stage,**kw): (SRC/'progress.json').write_text(json.dumps(dict(stage=stage,**kw)))
def active(obj):
 if bpy.context.object and bpy.context.object.mode!='OBJECT':bpy.ops.object.mode_set(mode='OBJECT')
 bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
def srgb(c):return np.where(c<=.0031308,c*12.92,1.055*np.power(np.maximum(c,0),1/2.4)-.055)
regions=['Jade','Linen','Skin','Sash','Leather','Copper','Qi','DeepJade','Ink','Eyes','Hair','Lip','Iris','HairHighlight','EyeDark','SkinShadow']
palette=np.array([m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value[:3] for m in body.data.materials[:16]],np.float32)
# Dark boots and hair ridges that follow the topknot instead of projecting above it.
manifest=json.loads((SRC/'model-report.json').read_text())['parts']
ridge={i+1 for i,p in enumerate(manifest) if 'topknot folded lock' in p['name']}
ridgeverts={v for p,t in zip(body.data.polygons,body.data.attributes['Part'].data) if t.value in ridge for v in p.vertices}
for i in ridgeverts:
 v=body.data.vertices[i];v.co.z=min(v.co.z,2.037)
 for shape in body.data.shape_keys.key_blocks:shape.data[i].co.z=v.co.z
for p,t in zip(body.data.polygons,body.data.attributes['Region'].data):
 if max(body.data.vertices[i].co.z for i in p.vertices)<.37 and t.value==4:t.value=8
for bone in rig.pose.bones:bone.matrix_basis.identity()
bpy.context.view_layer.update()
progress('unwrapping separate cloth, face, hair and equipment islands')
region_ids=[x.value for x in body.data.attributes['Region'].data]
lens_ids={p.index for p in body.data.polygons if 'eye moisture' in body.data.materials[p.material_index].name}
for uv in list(body.data.uv_layers):body.data.uv_layers.remove(uv)
body.data.uv_layers.new(name='SurfaceUV0');body.data.uv_layers.new(name='FaceProjectionUV1');body.data.uv_layers.new(name='SemanticUV2')
body.data.uv_layers.active_index=0;body.data.uv_layers[0].active_render=True
active(body);bpy.context.tool_settings.mesh_select_mode=(False,False,True);bpy.ops.object.mode_set(mode='EDIT')
for tile in range(16):
 bpy.ops.mesh.select_all(action='DESELECT');bm=bmesh.from_edit_mesh(body.data);bm.faces.ensure_lookup_table()
 for f,r in zip(bm.faces,region_ids):
  if r==tile:f.select_set(True)
 bm.select_flush_mode();bmesh.update_edit_mesh(body.data)
 if any(r==tile for r in region_ids):bpy.ops.uv.smart_project(angle_limit=1.0,island_margin=.018,area_weight=.6,correct_aspect=True,scale_to_bounds=True)
 bm=bmesh.from_edit_mesh(body.data);layer=bm.loops.layers.uv.get('SurfaceUV0')
 for face,r in zip(bm.faces,region_ids):
  if r==tile:
   for loop in face.loops:
    uv=loop[layer].uv;uv.x=((tile%4)+.024+.952*uv.x)/4;uv.y=((tile//4)+.024+.952*uv.y)/4
 bmesh.update_edit_mesh(body.data)
bpy.ops.object.mode_set(mode='OBJECT')
face_attr=body.data.attributes['Face'];colors=body.data.color_attributes.new(name='FaceMask',type='FLOAT_COLOR',domain='POINT')
for vertex,mask,col in zip(body.data.vertices,face_attr.data,colors.data):col.color=(1,1,1,mask.value)
for polygon,tile in zip(body.data.polygons,region_ids):
 for li in polygon.loop_indices:
  vertex=body.data.vertices[body.data.loops[li].vertex_index];x,y,z=vertex.co
  body.data.uv_layers[1].data[li].uv=(.5+x/.24,(z-1.69)/.29)
  body.data.uv_layers[2].data[li].uv=((tile%4+.5)/4,(tile//4+.5)/4)
body.data.uv_layers.active_index=0
body.data.calc_loop_triangles()
degenerate=0
for t in body.data.loop_triangles:
 a,b,c=[body.data.uv_layers[0].data[i].uv for i in t.loops]
 if abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))<1e-15:degenerate+=1
if degenerate:raise RuntimeError('Degenerate UV triangles: '+str(degenerate))
progress('painting 4K colour and material atlases')
N=4096;tex=np.zeros((N,N,4),np.float32);tex[:,:,3]=1;surface=np.zeros_like(tex);surface[:]=(0,0,1,.18)
coords=np.array([v.co[:] for v in body.data.vertices],np.float32);uv=body.data.uv_layers[0].data
for tri in body.data.loop_triangles:
 polygon=body.data.polygons[tri.polygon_index];tile=region_ids[polygon.index];name=regions[tile];base=palette[tile]
 t=np.array([uv[i].uv[:] for i in tri.loops])*N;lo=np.maximum(0,np.floor(t.min(axis=0)).astype(int));hi=np.minimum(N-1,np.ceil(t.max(axis=0)).astype(int))
 if np.any(hi<lo):continue
 xx,yy=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5)
 den=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
 if abs(den)<1e-8:continue
 a=((t[1,1]-t[2,1])*(xx-t[2,0])+(t[2,0]-t[1,0])*(yy-t[2,1]))/den;b=((t[2,1]-t[0,1])*(xx-t[2,0])+(t[0,0]-t[2,0])*(yy-t[2,1]))/den;c=1-a-b
 inside=(a>=-.001)&(b>=-.001)&(c>=-.001)
 if not inside.any():continue
 xyz=a[...,None]*coords[tri.vertices[0]]+b[...,None]*coords[tri.vertices[1]]+c[...,None]*coords[tri.vertices[2]]
 x,y,z=np.moveaxis(xyz,-1,0);rgb=np.broadcast_to(base,x.shape+(3,)).copy();paint=np.ones_like(x);skin=0;metal=0;smooth=.18
 if name in ('Jade','DeepJade','Linen','Sash'):
  # Restrained woven detail and broad gradients, with geometric trim providing the ornament.
  paint=(.87+.13*np.clip(z/1.6,0,1))*(1-.09*(.5+.5*np.cos(x*82+y*17+z*3))**7)
  paint+=.008*np.sin(x*1500)*np.sin(z*1500)
  hem=np.exp(-((z-.36)/.013)**2);paint*=1-.12*hem
  if name=='Sash':paint*=1-.13*np.exp(-((abs(x)-.148)/.009)**2)
 elif name in ('Hair','HairHighlight'):
  strand=.5+.5*np.sin(x*970+z*47+y*116)
  paint=.79+.17*strand;shine=np.exp(-((z-1.914)/.032)**2)*.24*(y<.035)
  rgb+=palette[13]*shine[...,None];smooth=.38
 elif name=='Skin':
  skin=1;smooth=.24
  cheek=np.exp(-((abs(x)-.071)/.028)**2-((z-1.780)/.024)**2)*(y<-.04)
  nose=np.exp(-(x/.016)**2-((z-1.787)/.013)**2)*(y<-.074)
  rgb*=np.stack([1+.055*cheek,1-.11*cheek-.065*nose,1-.10*cheek-.06*nose],-1)
  paint=.94+.06*np.clip((z-1.68)/.16,0,1)
 elif name=='Copper':metal=.68;smooth=.56;paint=.91+.09*np.cos(z*50+x*34)**2
 elif name=='Leather':paint=.89+.045*np.sin(z*560+x*460)*np.sin(y*360);smooth=.24
 elif name=='Ink':paint=.82+.15*np.clip(z/.5,0,1);smooth=.26
 elif name=='Eyes':paint=.94+.06*np.clip((z-1.816)/.018,0,1);smooth=.3
 elif name=='Iris':
  cx=np.sign(x)*.046;dx=(x-cx)/.0092;dz=(z-1.825)/.0106;rr=np.sqrt(dx*dx+dz*dz)
  rim=np.clip((rr-.66)/.27,0,1);lower=np.clip(-dz,0,1)
  rgb=rgb*(.72+.42*lower-.44*rim)[...,None]
  rgb+=np.array((.02,.115,.06))*np.exp(-((rr-.52)/.18)**2)[...,None]*lower[...,None]
  streak=.5+.5*np.sin(np.arctan2(dz,dx)*32);rgb*= (.95+.05*streak)[...,None]
  glint=np.exp(-((dx+.30)/.14)**2-((dz-.32)/.13)**2);rgb=rgb*(1-glint[...,None])+np.array((.96,1,1))*glint[...,None];smooth=.54
 iy,ix=np.where(inside);iy+=lo[1];ix+=lo[0];tex[iy,ix,:3]=srgb(np.clip(rgb*paint[...,None],0,1))[inside];surface[iy,ix,:]=(skin,metal,1,smooth)
occupied=tex[:,:,:3].max(axis=2)>0;coverage=float(occupied.mean())
for step in range(14):
 before=occupied.copy()
 for dy,dx in ((0,1),(0,-1),(1,0),(-1,0)):
  available=np.roll(before,(dy,dx),(0,1))&~occupied
  if dy==1:available[0]=False
  if dy==-1:available[-1]=False
  if dx==1:available[:,0]=False
  if dx==-1:available[:,-1]=False
  for arr in (tex,surface):arr[available]=np.roll(arr,(dy,dx),(0,1))[available]
  occupied|=available
def image_from(name,arr):
 im=bpy.data.images.new('Atelier '+name,width=arr.shape[1],height=arr.shape[0],alpha=True);im.colorspace_settings.name='Non-Color';im.pixels.foreach_set(arr.ravel());return im
def save_image(im,suffix):
 im.filepath_raw=str(OUT/('Player'+suffix+'.png'));im.file_format='PNG';im.save()
albedo=image_from('Player Albedo',tex);save_image(albedo,'Albedo');albedo.colorspace_settings.name='sRGB';del tex
normal=bpy.data.images.new('Atelier Player baked tangent normals',width=2048,height=2048,alpha=True);normal.colorspace_settings.name='Non-Color';normal.pixels.foreach_set(np.tile(np.array([.5,.5,1,1],np.float32),2048*2048))
main=bpy.data.materials.new('Atelier Player');main.use_nodes=True;nodes=main.node_tree.nodes;bs=nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.68
tx=nodes.new('ShaderNodeTexImage');tx.image=albedo;main.node_tree.links.new(tx.outputs['Color'],bs.inputs['Base Color'])
target=nodes.new('ShaderNodeTexImage');target.image=normal;nodes.active=target
wet=next(m for m in body.data.materials if 'eye moisture' in m.name);body.data.materials.clear();body.data.materials.append(main);body.data.materials.append(wet)
for p in body.data.polygons:p.material_index=1 if p.index in lens_ids else 0
# Bake each high source only onto its own low part. Closely layered garments
# cannot accidentally project the vest or apron detail onto the skin beneath.
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=8;scene.render.threads_mode='FIXED';scene.render.threads=8
scene.render.bake.use_selected_to_active=True;scene.render.bake.use_clear=False;scene.render.bake.margin=8;scene.render.bake.cage_extrusion=.012;scene.render.bake.max_ray_distance=.03
highs=[o for o in scene.objects if 'bake_part' in o];body.hide_render=True
for index,high in enumerate(highs):
 progress('baking high-to-low tangent normals',part=index+1,total=len(highs),name=high['low_name'])
 low=body.copy();low.data=body.data.copy();low.shape_key_clear();scene.collection.objects.link(low);low.parent=None;low.name='BAKE isolated low part'
 for mod in list(low.modifiers):low.modifiers.remove(mod)
 bm=bmesh.new();bm.from_mesh(low.data);bm.faces.ensure_lookup_table();tag=bm.faces.layers.int['Part'];bmesh.ops.delete(bm,geom=[f for f in bm.faces if f[tag]!=high['bake_part']],context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(low.data);bm.free()
 low.hide_render=False;active(low);high.hide_set(False);high.hide_render=False;high.select_set(True);nodes.active=target
 bpy.ops.object.bake(type='NORMAL',normal_space='TANGENT')
 high.hide_render=True;high.hide_set(True);bpy.data.objects.remove(low,do_unlink=True)
save_image(normal,'Normal');body.hide_render=False
progress('baking ambient contact occlusion')
ao=bpy.data.images.new('Atelier actual contact AO',width=2048,height=2048,alpha=True);ao.colorspace_settings.name='Non-Color';target.image=ao;active(body)
scene.render.bake.use_selected_to_active=False;scene.render.bake.use_clear=True;bpy.ops.object.bake(type='AO')
ao_data=np.empty(2048*2048*4,np.float32);ao.pixels.foreach_get(ao_data);ao_data=ao_data.reshape(2048,2048,4)
surface[:,:,2]=.78+.22*np.clip(ao_data[:,:,0].repeat(2,0).repeat(2,1),0,1)
material_map=image_from('Player Surface',surface);save_image(material_map,'Surface');del surface,ao_data
target.image=normal;nm=nodes.new('ShaderNodeNormalMap');main.node_tree.links.new(target.outputs['Color'],nm.inputs['Color']);main.node_tree.links.new(nm.outputs['Normal'],bs.inputs['Normal'])
progress('building weighted medium and distant LODs')
lods=[body]
for suffix,ratio in (('Medium',.43),('Far',.145)):
 lod=body.copy();lod.data=body.data.copy();scene.collection.objects.link(lod);lod.name='Atelier_Player_'+suffix;lod.hide_render=True
 # Retain the Blink deltas across the same deterministic collapse operation.
 basis=np.array([v.co[:] for v in lod.data.shape_keys.key_blocks['Basis'].data]);blink_delta=np.array([v.co[:]-b for v,b in zip(lod.data.shape_keys.key_blocks['Blink'].data,basis)])
 lod.shape_key_clear();active(lod);mod=lod.modifiers.new('Game LOD budget','DECIMATE');mod.ratio=ratio;bpy.ops.object.modifier_apply(modifier=mod.name)
 lod.shape_key_add(name='Basis');key=lod.shape_key_add(name='Blink')
 closure=lod.data.attributes.get('Closure')
 for v in lod.data.vertices:key.data[v.index].co.z=v.co.z+(1.825-v.co.z)*(closure.data[v.index].value if closure else 0)
 lods.append(lod)
for obj in lods:
 for attr in list(obj.data.color_attributes):
  if attr.name!='FaceMask':obj.data.color_attributes.remove(attr)
 obj.data.color_attributes.active_color_index=0;obj.data.color_attributes.render_color_index=0
 for vertex in obj.data.vertices:
  groups=sorted(vertex.groups,key=lambda g:g.weight,reverse=True)
  for extra in groups[4:]:obj.vertex_groups[extra.group].remove([vertex.index])
  total=sum(g.weight for g in vertex.groups)
  if total<=0:raise RuntimeError('Unweighted vertex in '+obj.name)
  for g in list(vertex.groups):obj.vertex_groups[g.group].add([vertex.index],g.weight/total,'REPLACE')
# Preserve the previous source rig, while using its stable name for animation paths.
prior=bpy.data.objects.get('PrisonAlchemist_Rig')
if prior and prior!=rig:prior.name='Archived CharacterCraft calibrated rig'
rig.name='PrisonAlchemist_Rig';scene['rig']=rig.name
active(rig)
for obj in lods:obj.select_set(True);obj.hide_set(False)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE',use_tspace=True)
for obj in lods:obj.data.shape_keys.key_blocks['Blink'].value=0
report={'lod_triangles':[sum(len(p.vertices)-2 for p in o.data.polygons) for o in lods],'vertices':len(body.data.vertices),'bones':len(rig.data.bones),'high_to_low_baked_parts':len(highs),'uv_layers':[u.name for u in body.data.uv_layers],'degenerate_uv_triangles':degenerate,'atlas_coverage':coverage,'unweighted':sum(not v.groups for v in body.data.vertices),'maps':{'Albedo':4096,'Normal':2048,'Surface':4096},'materials':2}
(SRC/'bake-report.json').write_text(json.dumps(report,indent=2))
scene.render.engine='BLENDER_EEVEE';body.hide_render=False;active(body)
for side,angle in (('Left',28),('Right',-28)):
 bone=rig.pose.bones[side+'UpperArm'];rest=bone.bone.matrix_local.to_quaternion();bone.rotation_quaternion=rest.inverted()@Quaternion(Vector((0,1,0)),math.radians(angle))@rest
camera=scene.camera
for name,eye,targetpoint,scale in [('front',(0,-6,1.16),(0,0,1.08),2.29),('back',(0,6,1.16),(0,0,1.08),2.29),('face',(.20,-3,1.87),(0,0,1.84),.43)]:
 camera.location=eye;camera.rotation_euler=(Vector(targetpoint)-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=scale;scene.render.filepath=str(SRC/'QA'/('textured-'+name+'.png'));bpy.ops.render.render(write_still=True)
camera.location=(0,-6,1.16);camera.rotation_euler=(Vector((0,0,1.08))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=2.29
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'));progress('textured model exported; ready for Unity review');result=report


