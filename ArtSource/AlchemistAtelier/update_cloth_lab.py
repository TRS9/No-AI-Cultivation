"""Keep the editable Blender cloth lab in sync with the fitted game character."""
import bpy,bmesh,math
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


SRC=(_project_root() / 'ArtSource/AlchemistAtelier')
source=next(s for s in bpy.data.scenes if s.get('low_body')=='Atelier_Player_Body');lab=bpy.data.scenes['Alchemist fabric simulation']
if lab.get('attachment_revision'):raise RuntimeError('Cloth lab already updated')
bpy.context.window.scene=source;source.frame_set(0)
body=bpy.data.objects[source['low_body']];rig=bpy.data.objects[source['rig']]
for p in rig.pose.bones:p.matrix_basis.identity()
labrig=bpy.data.objects['ClothLab animated skeleton'];labrig.data=rig.data.copy();labrig.animation_data_clear();labrig.animation_data_create()
run=next(x.action for t in rig.animation_data.nla_tracks if t.name=='Refined_Run' for x in t.strips)
track=labrig.animation_data.nla_tracks.new();strip=track.strips.new('Run cloth preview',1,run);strip.action_frame_start=run.frame_range[0];strip.action_frame_end=run.frame_range[1];strip.repeat=8
old=bpy.data.objects['ClothLab body collision and solid costume'];solid=body.copy();solid.data=body.data.copy();lab.collection.objects.link(solid);solid.parent=labrig;solid.matrix_parent_inverse=old.matrix_parent_inverse.copy();solid.matrix_basis=old.matrix_basis.copy()
for mod in solid.modifiers:
 if mod.type=='ARMATURE':mod.object=labrig
bpy.data.objects.remove(old,do_unlink=True);solid.name='ClothLab body collision and solid costume'
bpy.context.window.scene=lab;lab.frame_set(1);bpy.ops.object.select_all(action='DESELECT');solid.hide_set(False);solid.select_set(True);bpy.context.view_layer.objects.active=solid
bpy.ops.object.mode_set(mode='EDIT');bm=bmesh.from_edit_mesh(solid.data);uv=bm.loops.layers.uv.get('PhysicsUV3');faces=[p for p in bm.faces if any(l[uv].uv.x>.5 for l in p.loops)];bmesh.ops.delete(bm,geom=faces,context='FACES');bmesh.update_edit_mesh(solid.data);bpy.ops.object.mode_set(mode='OBJECT')
fabric=bpy.data.objects['ClothLab actual robe and apron cloth'];me=fabric.data;tags={}
for p,a in zip(me.polygons,me.attributes['Part'].data):
 for i in p.vertices:tags[i]=a.value
pins=fabric.vertex_groups.get('Waist pins');hips=fabric.vertex_groups.get('Hips')
for i,v in enumerate(me.vertices):
 p=v.co;z=p.z
 if tags.get(i)==55:
  t=max(0,min(1,(z-.94)/.158));t=t*t*(3-2*t);p.x*=1-.10*t;target=-.113*math.sqrt(max(.02,1-(p.x/.168)**2));p.y=p.y*(1-t)+target*t;p.z+=.032*t
 elif z>.88:
  t=max(0,min(1,(z-.88)/.225));t=t*t*(3-2*t);p.x*=1-.25*t;target=math.copysign(.116*math.sqrt(max(.02,1-(p.x/.170)**2)),p.y);p.y=p.y*(1-t)+target*t;p.z+=.030*t
 if p.z>1.025:
  t=max(0,min(1,(p.z-1.025)/.055));t=t*t*(3-2*t);weights=[(g.group,g.weight) for g in v.groups if g.group!=pins.index]
  for gi,w in weights:fabric.vertex_groups[gi].remove([i])
  for gi,w in weights:
   if w*(1-t)>1e-6:fabric.vertex_groups[gi].add([i],w*(1-t),'REPLACE')
  old=next((w*(1-t) for gi,w in weights if gi==hips.index),0);hips.add([i],old+t,'REPLACE')
 if p.z>=1.08:pins.add([i],1,'REPLACE')
me.update();lab['attachment_revision']=1;lab.frame_set(1)
bpy.ops.object.select_all(action='DESELECT');fabric.hide_set(False);fabric.select_set(True);bpy.context.view_layer.objects.active=fabric
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'))
result={'lab_bones':len(labrig.data.bones),'source_animation':run.name,'fabric_vertices':len(me.vertices),'real_cloth':any(m.type=='CLOTH' for m in fabric.modifiers),'waist_fitted':True}
