"""Original character revision on the existing humanoid rest skeleton.
Preserves the player's original avatar and action FBX; exports replacement meshes and NPC variants.
"""
import bpy,bmesh,math,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];SOURCE=Path(__file__).resolve().parent
OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast';OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/PrisonAlchemist/PainterlyAlchemist.blend'))
scene=bpy.context.scene;rig=bpy.data.objects['PrisonAlchemist_Rig'];original=bpy.data.objects['PrisonAlchemist_Body']
rig.animation_data.action=None
for pb in rig.pose.bones:pb.rotation_quaternion=(1,0,0,0);pb.location=(0,0,0);pb.scale=(1,1,1)
for ob in list(bpy.data.objects):
    if ob not in (rig,original):bpy.data.objects.remove(ob,do_unlink=True)
rig.hide_set(False);original.hide_set(False)
swatches=json.loads((ROOT/'Assets/_Project/Art/Characters/PrisonAlchemist/palette_swatches.json').read_text())['swatches']
indices={s['name']:i for i,s in enumerate(swatches)}
parts=[];material=None
def atlas_uv(mesh,region):
    uv=mesh.uv_layers.new(name='PaletteUV0');k=indices[region]
    for face in mesh.polygons:
        for loop in face.loop_indices:uv.data[loop].uv=((k%4+.5)/4,(k//4+.5)/4)
def finish(o,region,bone):
    o.data.materials.clear();o.data.materials.append(material);atlas_uv(o.data,region)
    g=o.vertex_groups.new(name=bone);g.add(list(range(len(o.data.vertices))),1,'REPLACE')
    for p in o.data.polygons:p.use_smooth=True
    parts.append(o);return o
def ellipsoid(name,p,s,region='Skin',bone='Head',segments=40,rings=24):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,location=p)
    o=bpy.context.object;o.name=name;o.scale=s;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return finish(o,region,bone)
def mesh(name,v,f,region,bone='Head'):
    m=bpy.data.meshes.new(name);m.from_pydata(v,[],f);m.update();o=bpy.data.objects.new(name,m);scene.collection.objects.link(o);return finish(o,region,bone)
def loft(name,rows,region,bone='Head',n=40):
    v=[];f=[]
    for z,rx,ry,cy in rows:
        for i in range(n):a=2*math.pi*i/n;v.append((rx*math.cos(a),cy+ry*math.sin(a),z))
    for j in range(len(rows)-1):
        for i in range(n):a=j*n+i;b=j*n+(i+1)%n;f.append((a,b,b+n,a+n))
    f.extend([tuple(range(n-1,-1,-1)),tuple((len(rows)-1)*n+i for i in range(n))]);return mesh(name,v,f,region,bone)
def strand(name,points,radii,region='Hair',bone='Head',flat=1):
    # Catmull-Rom interpolation gives the locks and seams continuous curvature.
    smooth=[];widths=[]
    for j in range(len(points)-1):
        p0=Vector(points[max(0,j-1)]);p1=Vector(points[j]);p2=Vector(points[j+1]);p3=Vector(points[min(len(points)-1,j+2)])
        for step in range(4):
            t=step/4;smooth.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t));widths.append(radii[j]*(1-t)+radii[j+1]*t)
    smooth.append(Vector(points[-1]));widths.append(radii[-1]);points=smooth;radii=widths
    v=[];f=[];n=10
    for j,p in enumerate(points):
        direction=Vector(points[min(j+1,len(points)-1)])-Vector(points[max(j-1,0)])
        direction.normalize();side=direction.cross(Vector((0,1,0)))
        if side.length<.001:side=direction.cross(Vector((1,0,0)))
        side.normalize();up=direction.cross(side).normalized()
        for i in range(n):
            a=i*math.pi*2/n;v.append(Vector(p)+radii[j]*(side*math.cos(a)+up*math.sin(a)*flat))
    for j in range(len(points)-1):
        for i in range(n):a=j*n+i;b=j*n+(i+1)%n;f.append((a,b,b+n,a+n))
    f.extend([tuple(range(n-1,-1,-1)),tuple((len(points)-1)*n+i for i in range(n))]);return mesh(name,v,f,region,bone)
def armor(name,p,s,region,bone):
    return ellipsoid(name,p,s,region,bone,32,16)
def palette(name):
    colors={s['name']:(s['r'],s['g'],s['b']) for s in swatches}
    colors.update(Skin=(.66,.43,.29),Eyes=(.92,.87,.74),Copper=(.64,.42,.19),Jade=(.055,.35,.30),Linen=(.77,.69,.52))
    if name=='Guard':colors.update(Jade=(.33,.065,.075),DeepJade=(.14,.035,.05),Linen=(.58,.48,.32),Sash=(.055,.07,.10),Copper=(.43,.34,.23))
    if name=='Caster':colors.update(Jade=(.19,.12,.33),DeepJade=(.075,.055,.15),Sash=(.31,.22,.42),Qi=(.59,.36,.91),Copper=(.56,.51,.36))
    if name=='Elder':colors.update(Jade=(.28,.37,.40),DeepJade=(.14,.23,.25),Hair=(.65,.67,.62),Sash=(.28,.17,.075),Skin=(.57,.37,.24))
    image=bpy.data.images.new(name+'Palette',width=128,height=128,alpha=True);image.colorspace_settings.name='Non-Color';pixels=[]
    for y in range(128):
        for x in range(128):
            k=(y//32)*4+x//32;c=colors[swatches[k]['name']] if k<len(swatches) else (0,0,0)
            pixels.extend((*c,1))
    image.pixels.foreach_set(pixels);image.filepath_raw=str(OUT/(name+'Palette.png'));image.file_format='PNG';image.save()
    m=bpy.data.materials.new(name+'Palette');m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Roughness'].default_value=.64
    tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';m.node_tree.links.new(tex.outputs['Color'],p.inputs['Base Color']);return m
manifest=[];cast=[]
for role in ('Player','Guard','Caster','Elder'):
    material=palette(role);parts=[]
    body=original.copy();body.data=original.data.copy();scene.collection.objects.link(body);body.hide_set(False);body.name=role+'_Body'
    # Remove the previous head and accessories by deform group; keep torso, neck,
    # hands and their carefully tuned weights and palette UVs unchanged.
    idx=body.vertex_groups['Head'].index;doomed={v.index for v in body.data.vertices if any(g.group==idx and g.weight>.8 for g in v.groups)}
    bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index in doomed],context='VERTS');bm.to_mesh(body.data);bm.free()
    body.data.materials.clear();body.data.materials.append(material)
    rows=[(1.636,.043,.046,-.005),(1.65,.062,.059,-.014),(1.675,.083,.071,-.014),(1.70,.105,.082,-.011),(1.73,.119,.089,-.005),(1.765,.132,.096,0),(1.80,.135,.103,.001),(1.84,.13,.104,.005),(1.875,.113,.092,.008),(1.905,.085,.071,.01),(1.926,.037,.04,.01)]
    loft('Sculpted face',rows,'Skin')
    for side in (-1,1):
        ellipsoid('Ear',(side*.136,.006,1.769),(.023,.021,.037))
        ellipsoid('Ear shadow',(side*.152,-.008,1.769),(.007,.009,.021),'Sash')
        ellipsoid('Eye almond',(side*.053,-.101,1.792),(.033,.013,.015),'Eyes')
        ellipsoid('Jade iris',(side*.052,-.1135,1.791),(.0115,.003,.012),'Jade',segments=32,rings=16)
        ellipsoid('Pupil',(side*.052,-.116,1.791),(.0045,.0017,.008),'Ink',segments=24,rings=12)
        ellipsoid('Eye highlight',(side*.048,-.1175,1.796),(.0028,.001,.0028),'Eyes',segments=16,rings=8)
        strand('Upper eyelid',[(side*.023,-.108,1.795),(side*.043,-.114,1.805),(side*.065,-.112,1.804),(side*.084,-.098,1.796)],[.0025,.0028,.0025,.001],'Hair')
        strand('Brow',[(side*.022,-.107,1.819),(side*.046,-.112,1.825),(side*.081,-.097,1.821)],[.004,.004,.001],'Hair',flat=.65)
        strand('Temple lock',[(side*.12,.007,1.869),(side*.142,-.023,1.824),(side*.131,-.04,1.741)],[.020,.016,.001],'Hair',flat=.5)
    ellipsoid('Nose bridge',(0,-.106,1.775),(.012,.021,.031));ellipsoid('Nose tip',(0,-.12,1.750),(.017,.012,.011))
    ellipsoid('Upper lip',(0,-.099,1.715),(.026,.005,.0035),'Sash',segments=32,rings=12)
    ellipsoid('Lower lip',(0,-.10,1.710),(.023,.005,.004),'Skin',segments=32,rings=12)
    # Fitted hair shell: smooth crown, tapered overlapping locks and swept fringe.
    loft('Hair crown',[(1.84,.137,.108,.017),(1.876,.133,.108,.017),(1.911,.106,.093,.02),(1.941,.066,.066,.024),(1.952,.008,.008,.024)],'Hair')
    for i in range(9):
        x=-.118+i*.028
        strand('Swept fringe',[(x*.65,-.040,1.929),(x*.95,-.088,1.902),(x+.014,-.111,1.854),(x+.024,-.109,1.819+(i%3)*.009)],[.023,.026,.019,.001],'Hair',flat=.50)
    for i in range(7):
        a=i/6*math.pi
        x=math.cos(a)*.13;y=math.sin(a)*.09+.015
        strand('Back hair',[(x*.65,y*.7,1.924),(x,y,1.86),(x*.87,y*1.03,1.776)],[.025,.027,.001],'Hair',flat=.65)
    if role in ('Player','Elder'):
        ellipsoid('Tied hair',(0,.078,1.946),(.052,.048,.053),'Hair')
        strand('Hair clasp',[(-.042,.06,1.948),(0,.036,1.953),(.043,.06,1.948)],[.006,.006,.006],'Copper')
    if role=='Player':
        # A structured layered collar and shoulder stitching, weighted to the existing torso.
        for side in (-1,1):
            strand('Embroidered shoulder',[(side*.10,-.099,1.548),(side*.18,-.115,1.493),(side*.24,-.101,1.455)],[.005,.004,.002],'Copper','Chest')
        ellipsoid('Jade pendant',(-.13,-.164,1.401),(.013,.005,.023),'Qi','Chest',24,16)
    if role=='Guard':
        armor('Lamellar breastplate',(0,-.135,1.36),(.217,.032,.18),'Ink','Chest')
        for side,label in ((1,'Left'),(-1,'Right')):
            armor('Layered pauldron',(side*.265,0,1.535),(.125,.14,.045),'Copper',label+'Shoulder')
            for j in range(3):armor('Laminated shoulder scale',(side*(.29+j*.033),-.087,1.51-j*.026),(.06,.047,.057),'Ink',label+'UpperArm')
        loft('Bronze circlet',[(1.838,.14,.113,.014),(1.863,.14,.113,.014)],'Copper')
        strand('Helm crest',[(0,.025,1.90),(0,.035,1.988),(0,.08,2.015)],[.038,.03,.004],'Sash',flat=.4)
    if role=='Caster':
        loft('Raised mantle',[(1.435,.27,.158,0),(1.475,.29,.16,0),(1.55,.205,.13,0),(1.612,.12,.083,0)],'DeepJade','Chest')
        for side in (-1,1):strand('Mantle filigree',[(side*.10,-.081,1.604),(side*.18,-.14,1.55),(side*.265,-.139,1.475)],[.005,.006,.005],'Copper','Chest')
        ellipsoid('Forehead seal',(0,-.113,1.835),(.014,.005,.024),'Qi')
    if role=='Elder':
        for i in range(7):
            x=(i-3)*.011
            strand('Silver beard',[(x,-.091,1.699),(x*1.2,-.098,1.653),(x*.45,-.083,1.577)],[.010,.012,.001],'Hair')
        for side in (-1,1):strand('Moustache',[(side*.005,-.115,1.729),(side*.025,-.111,1.723),(side*.04,-.093,1.710)],[.006,.006,.001],'Hair')
    for ob in bpy.context.selected_objects:ob.select_set(False)
    body.select_set(True)
    for ob in parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
    # Recalculate coherent normals before exporting. Keep all skinning groups.
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
    lods=[body]
    for suffix,ratio in (('Medium',.42),('Far',.16)):
        ob=body.copy();ob.data=body.data.copy();ob.name=role+'_'+suffix;scene.collection.objects.link(ob);bpy.context.view_layer.objects.active=ob
        mod=ob.modifiers.new('Distance detail','DECIMATE');mod.ratio=ratio
        while list(ob.modifiers).index(mod)>0:bpy.ops.object.modifier_move_up(modifier=mod.name)
        bpy.ops.object.modifier_apply(modifier=mod.name);lods.append(ob)
    for ob in bpy.context.selected_objects:ob.select_set(False)
    rig.select_set(True)
    for ob in lods:ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(OUT/(role+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',bake_anim=False,use_mesh_modifiers=True)
    manifest.append({'role':role,'triangles':[sum(len(p.vertices)-2 for p in ob.data.polygons) for ob in lods],'unweighted':sum(not v.groups for v in body.data.vertices),'bones':len(rig.data.bones)})
    for ob in lods:ob.hide_set(True);ob.hide_render=True
    cast.append(body)
# Studio: share the source armature for an actual relaxed Idle pose, not a T-pose mockup.
original.hide_render=True;original.hide_set(True)
rig.animation_data.action=bpy.data.actions['Idle'];scene.frame_set(1)
for i,body in enumerate(cast):
    posed=rig.copy();posed.data=rig.data.copy();scene.collection.objects.link(posed);posed.location.x=(i-1.5)*1.15
    body.parent=posed;body.location=(0,0,0)
    for mod in body.modifiers:
        if mod.type=='ARMATURE':mod.object=posed
    body.hide_set(False);body.hide_render=False
world=scene.world;world.node_tree.nodes['Background'].inputs['Color'].default_value=(.13,.17,.22,1);world.node_tree.nodes['Background'].inputs['Strength'].default_value=.5
for p,energy,size in [((1,-4,5),550,5),((-4,-2,3),400,4),((1,3,4),750,3)]:
    bpy.ops.object.light_add(type='AREA',location=p);light=bpy.context.object;light.data.energy=energy;light.data.shape='DISK';light.data.size=size;light.rotation_euler=(Vector((0,0,1))-light.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(3.5,-7,2.9));camera=bpy.context.object;camera.rotation_euler=(Vector((0,0,1.0))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=5.2;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=1600;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.render.filepath=str(SOURCE/'Cast-Lineup.png');bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'StyleCast.blend'));(SOURCE/'manifest.json').write_text(json.dumps(manifest,indent=2));print(json.dumps(manifest))
