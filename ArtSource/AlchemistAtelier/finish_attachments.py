"""Blend the rebuilt wrists under their cuffs and anchor the fabric at the belt."""
import bpy,bmesh,json,math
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
sc=next(s for s in bpy.data.scenes if s.get('low_body')=='Atelier_Player_Body');bpy.context.window.scene=sc
if sc.get('attachment_revision'):raise RuntimeError('Attachments already fitted')
rig=bpy.data.objects[sc['rig']];sc.frame_set(0)
for p in rig.pose.bones:p.matrix_basis.identity()
names={i+1:p['name'] for i,p in enumerate(json.loads((SRC/'model-report.json').read_text())['parts'])}
lods=[bpy.data.objects[sc['low_body']],bpy.data.objects['Atelier_Player_Medium'],bpy.data.objects['Atelier_Player_Far']]
for ob in lods:
 me=ob.data;tags={};fabric={}
 for poly,a in zip(me.polygons,me.attributes['Part'].data):
  for i in poly.vertices:tags[i]=a.value
 for li,l in enumerate(me.loops):
  if me.uv_layers['PhysicsUV3'].data[li].uv.x>.5:fabric[l.vertex_index]=True
 for i,part in tags.items():
  name=names.get(part,'');co=me.vertices[i].co.copy()
  if 'shaped palm' in name:
   side=1 if co.x>0 else -1;t=max(0,min(1,(.808-abs(co.x))/.039))
   for key in me.shape_keys.key_blocks:key.data[i].co.x-=side*.049*t
   # A generous overlap follows the lower arm into the hand; there is no
   # unsupported gap if the humanoid retargeter rotates the wrist.
   for group in ob.vertex_groups:
    try:group.remove([i])
    except RuntimeError:pass
   label='Left' if side>0 else 'Right'
   for bone,w in [(label+'LowerArm',t*.70),(label+'Hand',1-t*.70)]:
    if w>0:(ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)).add([i],w,'REPLACE')
  if i in fabric and co.z>1.025:
   t=max(0,min(1,(co.z-1.025)/.055));t=t*t*(3-2*t)
   prior=[(g.group,g.weight) for g in me.vertices[i].groups]
   for group in ob.vertex_groups:
    try:group.remove([i])
    except RuntimeError:pass
   hips=ob.vertex_groups.get('Hips') or ob.vertex_groups.new(name='Hips')
   for gi,w in prior:
    if w*(1-t)>1e-6:ob.vertex_groups[gi].add([i],w*(1-t),'REPLACE')
   old=next((w*(1-t) for gi,w in prior if gi==hips.index),0)
   hips.add([i],old+t,'REPLACE')
  # Give the anime profile an actual nose, rather than relying on painted ink.
  if part==59 and co.y<-.025:
   amount=.012*math.exp(-(co.x/.019)**2)*math.exp(-((co.z-1.790)/.026)**2)
   for key in me.shape_keys.key_blocks:key.data[i].co.y-=amount
 for i,v in enumerate(me.vertices):v.co=me.shape_keys.key_blocks['Basis'].data[i].co
 # Remove the remaining slivers of the old wrist mesh, hidden under the cuff.
 bpy.ops.object.select_all(action='DESELECT');ob.hide_set(False);ob.select_set(True);bpy.context.view_layer.objects.active=ob;ob.active_shape_key_index=0;bpy.ops.object.mode_set(mode='EDIT')
 bm=bmesh.from_edit_mesh(me);part_layer=bm.faces.layers.int.get('Part')
 doomed=[v for v in bm.verts if abs(v.co.x)>.71 and v.co.z>1.39 and v.link_faces and all(f[part_layer]==0 for f in v.link_faces)]
 bmesh.ops.delete(bm,geom=doomed,context='VERTS');bmesh.update_edit_mesh(me);bpy.ops.object.mode_set(mode='OBJECT');me.normals_split_custom_set([(0,0,0)]*len(me.loops));me.update()
sc['attachment_revision']=1
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for ob in lods:ob.select_set(True);ob.data.shape_keys.key_blocks['Blink'].value=0
bpy.ops.export_scene.fbx(filepath=str(OUT/'Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,use_armature_deform_only=False,bake_anim=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'))
result={'wrists_overlapped':True,'waist_anchored_to_hips':True,'nose_profile':True}
