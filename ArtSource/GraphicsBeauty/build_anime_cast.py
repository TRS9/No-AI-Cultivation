"""Anime-inspired faces and tailored costumes on the calibrated existing rest rig.
Executed by Blender MCP in the running editor; original scenes remain available.
"""
import bpy,bmesh,math,json,shutil
from pathlib import Path
from mathutils import Vector
from mathutils.kdtree import KDTree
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
OUT=ROOT/'Assets/_Project/Art/Characters/StyleCast';SOURCE=ROOT/'ArtSource/GraphicsBeauty'
backup=SOURCE/'BeforeCharacters';backup.mkdir(parents=True,exist_ok=True)
for role in ('Player','Guard','Caster','Elder'):
 for suffix in ('.fbx','Palette.png'):
  p=OUT/(role+suffix)
  if p.exists() and not (backup/p.name).exists():shutil.copy2(p,backup/p.name)
scene=bpy.data.scenes.get('Anime Character Atelier') or bpy.data.scenes.new('Anime Character Atelier')
bpy.context.window.scene=scene
for obj in list(scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
with bpy.data.libraries.load(str(ROOT/'ArtSource/PrisonAlchemist/PainterlyAlchemist.blend'),link=False) as (src,dst):
 dst.objects=['PrisonAlchemist_Rig','PrisonAlchemist_Body']
rig,original=dst.objects
scene.collection.objects.link(rig);scene.collection.objects.link(original)
rig.name='PrisonAlchemist_Rig';original.name='Tailoring Source';rig.animation_data.action=None
for pb in rig.pose.bones:pb.rotation_quaternion=(1,0,0,0);pb.location=(0,0,0);pb.scale=(1,1,1)
rig.hide_set(False);original.hide_set(False)
weight_tree=KDTree(len(original.data.vertices))
for vertex in original.data.vertices:weight_tree.insert(vertex.co,vertex.index)
weight_tree.balance()
original_groups={g.index:g.name for g in original.vertex_groups}
def calibrated_weights(p):
 samples=weight_tree.find_n(p,4);result={};total=0
 for _,index,distance in samples:
  factor=1/max(distance,.002)**2;total+=factor
  for group in original.data.vertices[index].groups:
   name=original_groups[group.group];result[name]=result.get(name,0)+group.weight*factor
 return {name:weight/total for name,weight in result.items()}
# Reuse the original project's weighted mesh and curve primitives, not its old face.
old=(ROOT/'ArtSource/StyleCast/build_cast.py').read_text()
helpers=old[old.index('swatches='):old.index('manifest=[]')]
exec(compile(helpers,'<shared-character-primitives>','exec'),globals())
swatches += [{'name':n,'r':0,'g':0,'b':0} for n in ('Lip','Iris','HairHighlight','EyeDark','SkinShadow')]
indices={s['name']:i for i,s in enumerate(swatches)}
def palette(role):
 colors={s['name']:(s['r'],s['g'],s['b']) for s in swatches}
 colors.update(Skin=(.72,.49,.34),Eyes=(.96,.94,.88),Copper=(.78,.55,.24),Jade=(.12,.39,.34),DeepJade=(.055,.20,.23),Linen=(.88,.84,.70),Ink=(.028,.041,.064),Hair=(.025,.031,.046),HairHighlight=(.075,.10,.15),Lip=(.52,.24,.22),Iris=(.10,.49,.45),EyeDark=(.02,.07,.10),SkinShadow=(.62,.37,.27))
 if role=='Guard':colors.update(Jade=(.32,.10,.12),DeepJade=(.15,.055,.08),Linen=(.72,.65,.50),Sash=(.07,.08,.11),Copper=(.58,.46,.28),Iris=(.37,.31,.17),Skin=(.65,.43,.29))
 if role=='Caster':colors.update(Jade=(.25,.19,.43),DeepJade=(.10,.08,.24),Sash=(.39,.24,.40),Qi=(.50,.40,.90),Iris=(.48,.36,.79),Copper=(.77,.68,.45),Skin=(.76,.54,.40))
 if role=='Elder':colors.update(Jade=(.32,.43,.45),DeepJade=(.14,.26,.29),Hair=(.74,.76,.73),HairHighlight=(.89,.91,.88),Sash=(.28,.19,.13),Skin=(.65,.43,.30),Iris=(.32,.36,.26))
 image=bpy.data.images.new('Anime '+role+' Palette',width=512,height=512,alpha=True);image.colorspace_settings.name='Non-Color';pixels=[]
 for y in range(512):
  for x in range(512):
   k=(y//128)*4+x//128;c=colors[swatches[k]['name']]
   pixels.extend((*c,1))
 image.pixels.foreach_set(pixels);image.filepath_raw=str(OUT/(role+'Palette.png'));image.file_format='PNG';image.save()
 mat=bpy.data.materials.new(role+'Palette');mat.use_nodes=True;bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.7
 tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']);return mat
manifest=[];cast=[]
def reweight(obj,weights):
 for group in list(obj.vertex_groups):obj.vertex_groups.remove(group)
 groups={}
 for v in obj.data.vertices:
  for bone,weight in weights(v.co).items():
   if bone not in groups:groups[bone]=obj.vertex_groups.new(name=bone)
   groups[bone].add([v.index],weight,'REPLACE')
def torso_weights(p):
 z=p.z
 if z<1.19:
  q=max(0,min(1,(z-1.07)/.12));return {'Hips':1-q,'Spine':q}
 if z<1.37:
  q=max(0,min(1,(z-1.19)/.18));return {'Spine':1-q,'Chest':q}
 return {'Chest':1}
def tailored_sleeve(side,label):
 points=[];faces=[];rings=18;sides=32
 for ring in range(rings):
  q=ring/(rings-1);x=.09+q*.645;radius=.073+.010*math.sin(q*math.pi)-q*.020;cy=0;cz=1.505
  for k in range(sides):
   a=k*math.tau/sides;points.append((side*x,math.cos(a)*radius,cz+math.sin(a)*radius*.94))
 for ring in range(rings-1):
  for k in range(sides):i=ring*sides+k;n=ring*sides+(k+1)%sides;faces.append((i,n,n+sides,i+sides) if side>0 else (i,i+sides,n+sides,n))
 faces.extend([tuple(range(sides-1,-1,-1)),tuple((rings-1)*sides+i for i in range(sides))])
 obj=mesh('Continuous tailored sleeve',points,faces,'Jade',label+'UpperArm')
 def weights(p):
  x=abs(p.x)
  if x<.31:
   q=max(0,min(1,(x-.175)/.135));return {'Chest':1-q,label+'UpperArm':q}
  q=max(0,min(1,(x-.47)/.085));return {label+'UpperArm':1-q,label+'LowerArm':q}
 reweight(obj,weights)
for role in ('Player','Guard','Caster','Elder'):
 material=palette(role);parts=[]
 body=original.copy();body.data=original.data.copy();scene.collection.objects.link(body);body.hide_set(False);body.name=role+'_Body'
 head_index=body.vertex_groups['Head'].index
 doomed={v.index for v in body.data.vertices if any(g.group==head_index and g.weight>.8 for g in v.groups)}
 # Replace the old separately capped sleeve/jacket geometry with an open,
 # overlapping shoulder seam. The calibrated cuffs, hands and lapels stay.
 uv_layer=body.data.uv_layers.active
 for polygon in body.data.polygons:
  uv=uv_layer.data[polygon.loop_indices[0]].uv;region=int(uv.x*4)+int(uv.y*4)*4
  if region==indices['Jade']:
   doomed.update(i for i in polygon.vertices if body.data.vertices[i].co.z>1.11)
  if region==indices['Skin']:
   doomed.update(i for i in polygon.vertices if 1.58<body.data.vertices[i].co.z<1.651 and abs(body.data.vertices[i].co.x)<.10)
 bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index in doomed],context='VERTS');bm.to_mesh(body.data);bm.free()
 # Slim the loose sleeves and torso without moving a single joint or bone.
 group_names={g.index:g.name for g in body.vertex_groups}
 for v in body.data.vertices:
  if any(group_names[g.group].endswith('UpperArm') for g in v.groups):
   v.co.y*=.86;v.co.z=1.51+(v.co.z-1.51)*.86
  elif 1.15<v.co.z<1.53 and abs(v.co.x)<.23:v.co.x*=.94
 body.data.materials.clear();body.data.materials.append(material)
 jacket=loft('Tailored jacket',[(1.108,.194,.116,0),(1.19,.19,.12,0),(1.30,.213,.133,0),(1.41,.239,.138,0),(1.48,.235,.12,0),(1.53,.180,.099,0),(1.575,.087,.076,0)],'Jade','Chest',64)
 reweight(jacket,torso_weights)
 for side,label in ((1,'Left'),(-1,'Right')):tailored_sleeve(side,label)
 # Fuse the coat and sleeves before transferring the calibrated original weights.
 # This creates a continuous shoulder surface in every animation pose.
 bpy.ops.object.select_all(action='DESELECT')
 for garment in parts:garment.select_set(True)
 bpy.context.view_layer.objects.active=jacket;bpy.ops.object.join();parts=[jacket]
 remesh=jacket.modifiers.new('Continuous cloth surface','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.008;remesh.use_smooth_shade=True
 bpy.ops.object.modifier_apply(modifier=remesh.name)
 smooth=jacket.modifiers.new('Relax tailoring','SMOOTH');smooth.factor=.65;smooth.iterations=3;bpy.ops.object.modifier_apply(modifier=smooth.name)
 simplify=jacket.modifiers.new('Efficient cloth topology','DECIMATE');simplify.ratio=.35;bpy.ops.object.modifier_apply(modifier=simplify.name)
 if jacket.data.uv_layers:jacket.data.uv_layers.remove(jacket.data.uv_layers.active)
 atlas_uv(jacket.data,'Jade');reweight(jacket,calibrated_weights)
 loft('Smooth neck',[(1.575,.066,.053,0),(1.61,.064,.055,0),(1.654,.055,.050,-.002)],'Skin','Neck',48)
 # A tapered jaw, smaller bridge and large almond eyes give an adult anime face.
 rows=[(1.646,.031,.043,-.013),(1.658,.052,.053,-.018),(1.681,.075,.065,-.014),(1.710,.095,.077,-.009),(1.741,.113,.087,-.001),(1.778,.124,.096,.004),(1.814,.126,.100,.008),(1.850,.122,.099,.011),(1.884,.106,.086,.014),(1.911,.077,.065,.014),(1.929,.032,.035,.014)]
 loft('Anime face',rows,'Skin',n=64)
 for side in (-1,1):
  ellipsoid('Soft ear',(side*.127,.007,1.778),(.017,.015,.029),segments=28,rings=16)
  ellipsoid('Inner ear',(side*.140,-.001,1.778),(.004,.005,.016),'SkinShadow',segments=20,rings=12)
  eye_z=1.794;eye_h=.014 if role=='Elder' else .021
  ellipsoid('Almond eye',(side*.051,-.101,eye_z),(.031,.008,eye_h),'Eyes',segments=40,rings=20)
  ellipsoid('Coloured iris',(side*.050,-.109,eye_z),(.0135,.0025,eye_h*.91),'Iris',segments=36,rings=20)
  ellipsoid('Iris centre',(side*.050,-.1112,eye_z+.002),(.0063,.0015,eye_h*.76),'EyeDark',segments=28,rings=16)
  ellipsoid('Eye catchlight',(side*.045,-.113,eye_z+.009),(.0038,.001,.0045),'Eyes',segments=20,rings=12)
  ellipsoid('Lower catchlight',(side*.055,-.1127,eye_z-.008),(.0015,.0008,.0018),'Eyes',segments=16,rings=8)
  strand('Upper lash',[(side*.022,-.105,eye_z+.004),(side*.040,-.1095,eye_z+eye_h),(side*.061,-.1085,eye_z+eye_h*.96),(side*.083,-.096,eye_z+.010)],[.0017,.0024,.0022,.0012],'Hair',flat=.38)
  strand('Eye corner',[(side*.078,-.099,eye_z+.010),(side*.087,-.094,eye_z+.013)],[.0017,.0001],'Hair',flat=.4)
  strand('Fine lower lid',[(side*.024,-.105,eye_z-.003),(side*.049,-.109,eye_z-eye_h*.89),(side*.077,-.10,eye_z-.007)],[.0005,.0009,.0004],'SkinShadow',flat=.5)
  brow_z=1.830+(role=='Guard')*.001
  strand('Brow',[(side*.024,-.106,brow_z),(side*.048,-.108,brow_z+.006),(side*.082,-.096,brow_z+.004)],[.0023,.0032,.0007],'Hair',flat=.4)
  strand('Temple ribbon',[(side*.108,.015,1.899),(side*.133,-.021,1.842),(side*.126,-.029,1.743)],[.025,.016,.0009],'Hair',flat=.30)
 ellipsoid('Small nose bridge',(0,-.105,1.768),(.008,.012,.022),segments=32,rings=20)
 ellipsoid('Nose tip',(0,-.116,1.749),(.010,.008,.007),segments=28,rings=16)
 strand('Quiet mouth',[(-.015,-.098,1.716),(0,-.103,1.715),(.014,-.098,1.716)],[.0011,.0015,.0005],'Lip',flat=.38)
 ellipsoid('Lower lip',(0,-.102,1.710),(.011,.002,.002),'Skin',segments=24,rings=12)
 loft('Silken hair crown',[(1.839,.130,.104,.020),(1.879,.127,.103,.021),(1.917,.095,.086,.026),(1.946,.054,.058,.028),(1.953,.004,.007,.028)],'Hair',n=48)
 # Swept ribbon locks rather than rounded sausage-like bangs.
 for i in range(10):
  x=-.114+i*.025;end_z=1.834+(i%4)*.008
  points=[(x*.48-.021,-.035,1.939),(x*.80-.014,-.078,1.913),(x+.012,-.108,1.866),(x+.022,-.105,end_z)]
  strand('Swept silk lock',points,[.018,.022,.017,.0005],'Hair',flat=.22)
  if i in (2,5,8):strand('Subtle hair sheen',[(points[0][0],points[0][1]-.003,points[0][2]),(points[1][0],points[1][1]-.005,points[1][2]),(points[2][0],points[2][1]-.004,points[2][2])],[.002,.003,.0003],'HairHighlight',flat=.25)
 for i in range(8):
  a=i/7*math.pi;x=math.cos(a)*.128;y=math.sin(a)*.09+.022
  strand('Back layered lock',[(x*.6,y*.65,1.935),(x,y,1.877),(x*.88,y*1.03,1.778)],[.022,.025,.0007],'Hair',flat=.35)
 if role in ('Player','Elder'):
  ellipsoid('Tied knot',(0,.077,1.947),(.041,.043,.039),'Hair',segments=36,rings=20)
  strand('Hairpin',[(-.054,.074,1.946),(.04,.045,1.948),(.061,.050,1.947)],[.003,.003,.003],'Copper')
  ellipsoid('Pin jade',(-.057,.074,1.946),(.006,.005,.007),'Qi',segments=24,rings=12)
 for side,label in ((1,'Left'),(-1,'Right')):
  strand('Collar piping',[(side*.07,-.065,1.601),(side*.108,-.095,1.560),(side*.158,-.119,1.495)],[.0026,.0028,.001],'Copper','Chest')
 if role=='Player':
  ellipsoid('Jade insignia',(-.124,-.147,1.407),(.012,.004,.018),'Qi','Chest',32,16)
  for side in (-1,1):strand('Tailored coat embroidery',[(side*.155,-.15,1.09),(side*.167,-.157,.98),(side*.175,-.16,.86)],[.0018,.0018,.0018],'Copper','Hips')
 if role=='Guard':
  armor('Fitted breastplate',(0,-.130,1.36),(.202,.020,.163),'Ink','Chest')
  for side,label in ((1,'Left'),(-1,'Right')):
   armor('Curved shoulder armor',(side*.267,0,1.525),(.100,.112,.032),'Copper',label+'Shoulder')
   for j in range(3):armor('Lacquered scale',(side*(.29+j*.027),-.085,1.50-j*.020),(.049,.034,.043),'Ink',label+'UpperArm')
  loft('Slim circlet',[(1.854,.127,.105,.021),(1.868,.127,.105,.021)],'Copper',n=48)
 if role=='Caster':
  loft('Tailored mantle',[(1.438,.25,.151,0),(1.482,.255,.149,0),(1.555,.185,.120,0),(1.610,.10,.079,0)],'DeepJade','Chest',48)
  for side in (-1,1):strand('Mantle filigree',[(side*.08,-.080,1.603),(side*.16,-.125,1.55),(side*.235,-.130,1.483)],[.0025,.003,.002],'Copper','Chest')
  ellipsoid('Forehead gem',(0,-.101,1.846),(.007,.003,.012),'Qi',segments=28,rings=16)
 if role=='Elder':
  for i in range(9):
   x=(i-4)*.008;strand('Silver beard',[(x,-.093,1.702),(x*1.1,-.097,1.659),(x*.30,-.083,1.589)],[.0065,.008,.0005],'Hair',flat=.4)
  for side in (-1,1):strand('Moustache',[(side*.004,-.105,1.723),(side*.021,-.104,1.719),(side*.034,-.091,1.708)],[.003,.004,.0005],'Hair',flat=.4)
 bpy.ops.object.select_all(action='DESELECT');body.select_set(True)
 for ob in parts:ob.select_set(True)
 bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
 for p in body.data.polygons:p.use_smooth=True
 # Root-weighted blush and cloth variation are subtle, and default to white elsewhere.
 colors=body.data.color_attributes.get('AnimeTint') or body.data.color_attributes.new(name='AnimeTint',type='BYTE_COLOR',domain='CORNER')
 for loop in body.data.loops:
  v=body.data.vertices[loop.vertex_index];uv=body.data.uv_layers.active.data[loop.index].uv;index=int(uv.x*4)+int(uv.y*4)*4
  cheek=math.exp(-((abs(v.co.x)-.075)**2/.001+(v.co.z-1.749)**2/.0007)) if index==indices['Skin'] and v.co.y<-.05 else 0
  colors.data[loop.index].color=(1,1-cheek*.09,1-cheek*.07,1)
 lods=[body]
 for suffix,ratio in (('Medium',.40),('Far',.13)):
  ob=body.copy();ob.data=body.data.copy();ob.name=role+'_'+suffix;scene.collection.objects.link(ob);bpy.context.view_layer.objects.active=ob
  mod=ob.modifiers.new('Anime distance silhouette','DECIMATE');mod.ratio=ratio
  while list(ob.modifiers).index(mod)>0:bpy.ops.object.modifier_move_up(modifier=mod.name)
  bpy.ops.object.modifier_apply(modifier=mod.name);lods.append(ob)
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for ob in lods:ob.select_set(True)
 bpy.ops.export_scene.fbx(filepath=str(OUT/(role+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',bake_anim=False,use_mesh_modifiers=True)
 manifest.append({'role':role,'triangles':[sum(len(p.vertices)-2 for p in ob.data.polygons) for ob in lods],'unweighted':sum(not v.groups for v in body.data.vertices),'bones':len(rig.data.bones)})
 for ob in lods:ob.hide_set(True);ob.hide_render=True
 cast.append(body)
original.hide_set(True);original.hide_render=True
for i,body in enumerate(cast):
 posed=rig.copy();posed.data=rig.data.copy();scene.collection.objects.link(posed);posed.location.x=(i-1.5)*1.1;body.parent=posed;body.location=(0,0,0)
 for mod in body.modifiers:
  if mod.type=='ARMATURE':mod.object=posed
 body.hide_set(False);body.hide_render=False
rig.hide_set(True);scene.unit_settings.system='METRIC'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'AnimeCast.blend'),copy=True)
(SOURCE/'anime_cast_qa.json').write_text(json.dumps(manifest,indent=2));result={'cast':manifest,'source':str(SOURCE/'AnimeCast.blend')}
