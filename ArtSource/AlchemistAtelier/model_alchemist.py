"""Reference-led alchemist: editable quad surfaces, separate high-detail source,
and calibrated game rig. Run through the connected Blender MCP session."""
import bpy, bmesh, math, json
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
TAU=math.tau
def progress(stage): (SRC/'progress.json').write_text(json.dumps({'stage':stage}))
progress('building reference silhouette')
previous=bpy.context.scene
reference=bpy.data.objects['Player_Body'];reference_rig=bpy.data.objects['PrisonAlchemist_Rig']
earlier=bpy.data.objects.get('Atelier_Player_Body')
if earlier:earlier.name='Atelier earlier draft Body'
scene=bpy.data.scenes.new('Alchemist Atelier');bpy.context.window.scene=scene
rig=reference_rig.copy();rig.data=reference_rig.data.copy();scene.collection.objects.link(rig);rig.name='Atelier calibrated rig';rig.animation_data_clear();rig.hide_set(False)
for bone in rig.pose.bones:
 bone.rotation_mode='QUATERNION';bone.rotation_quaternion=(1,0,0,0);bone.location=(0,0,0);bone.scale=(1,1,1)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
for side in (-1,1):
 for face,y in (('Front',-.149),('Back',.149)):
  for i,z in enumerate((1.085,.835,.585)):
   bone=rig.data.edit_bones['Spring_Coat'+face+('L' if side>0 else 'R')+'_'+str(i)];bone.head=(side*.125,y,z);bone.tail=(side*.125,y,z-.25)
for i,z in enumerate((1.973,1.723,1.473)):
 bone=rig.data.edit_bones['Spring_Tail_'+str(i)];bone.head=(0,.130+i*.052,z);bone.tail=(0,.182+i*.052,z-.25)
bpy.ops.object.mode_set(mode='OBJECT')
regions=['Jade','Linen','Skin','Sash','Leather','Copper','Qi','DeepJade','Ink','Eyes','Hair','Lip','Iris','HairHighlight','EyeDark','SkinShadow']
colors=[(.022,.125,.085),(.63,.63,.48),(.69,.46,.31),(.027,.064,.052),(.105,.051,.024),(.55,.32,.105),(.036,.36,.25),(.021,.041,.073),(.010,.018,.029),(.85,.89,.83),(.012,.057,.052),(.34,.10,.070),(.023,.25,.20),(.041,.17,.138),(.008,.034,.029),(.43,.23,.14)]
materials=[]
for name,color in zip(regions,colors):
 mat=bpy.data.materials.new('Atelier '+name);mat.use_nodes=True;bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=.68 if name not in ('Copper','Eyes','Iris') else .28;materials.append(mat)
parts=[];high_sources=[];part_manifest=[]
def active(obj):
 bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
def clamp(x):return max(0,min(1,x))
def weight(obj,fn):
 for group in list(obj.vertex_groups):obj.vertex_groups.remove(group)
 groups={}
 for vertex in obj.data.vertices:
  weights=fn(vertex.co);total=sum(weights.values())
  for name,value in weights.items():
   if value<1e-5:continue
   group=groups.get(name)
   if group is None:group=groups[name]=obj.vertex_groups.new(name=name)
   group.add([vertex.index],value/total,'REPLACE')
def chain_weights(prefix,z,top,length,parent):
 t=clamp((top-z)/length)*3
 if t<1:return {parent:1-t,prefix+'0':t}
 if t<2:return {prefix+'0':2-t,prefix+'1':t-1}
 return {prefix+'1':3-t,prefix+'2':t-2}
def cloth_weights(p):return chain_weights('Spring_Coat'+('Front' if p.y<0 else 'Back')+('L' if p.x>0 else 'R')+'_',p.z,1.085,.75,'Hips')
def torso_weights(p):
 if p.z<1.21:
  t=clamp((p.z-1.08)/.13);return {'Hips':1-t,'Spine':t}
 t=clamp((p.z-1.21)/.14);return {'Spine':1-t,'Chest':t}
def sleeve_weights(p):
 x=abs(p.x);side='Left' if p.x>0 else 'Right'
 if x<.26:
  t=clamp((x-.15)/.11);return {'Chest':1-t,side+'Shoulder':t*.7,side+'UpperArm':t*.3}
 if x<.49:
  t=clamp((x-.26)/.05);return {side+'Shoulder':.7*(1-t),side+'UpperArm':1-.7*(1-t)}
 t=clamp((x-.495)/.040);return {side+'UpperArm':1-t,side+'LowerArm':t}
def finish(obj,region,bone='Head',closure=None,face=False,detail=False):
 obj.name='Atelier '+obj.name;index=regions.index(region);obj.data.materials.clear();obj.data.materials.append(materials[index])
 tag=obj.data.attributes.new('Region','INT','FACE')
 for data in tag.data:data.value=index
 part=obj.data.attributes.new('Part','INT','FACE')
 for data in part.data:data.value=len(parts)+1
 blink=obj.data.attributes.new('Closure','FLOAT','POINT')
 if closure:
  for data,value in zip(blink.data,closure):data.value=value
 face_attr=obj.data.attributes.new('Face','FLOAT','POINT')
 for data in face_attr.data:data.value=float(face)
 if callable(bone):weight(obj,bone)
 else:weight(obj,lambda p:{bone:1})
 for polygon in obj.data.polygons:polygon.use_smooth=True
 parts.append(obj);part_manifest.append({'name':obj.name,'region':region,'quads':sum(len(p.vertices)==4 for p in obj.data.polygons),'triangles':sum(len(p.vertices)-2 for p in obj.data.polygons)})
 if detail:high_sources.append(obj)
 return obj
def mesh(name,vertices,faces,region,bone='Head',**kwargs):
 data=bpy.data.meshes.new(name);data.from_pydata(vertices,[],faces);data.update();obj=bpy.data.objects.new(name,data);scene.collection.objects.link(obj);return finish(obj,region,bone,**kwargs)
def loft(name,rows,region,bone='Head',n=32,**kwargs):
 vertices=[];faces=[]
 for z,rx,ry,cy in rows:
  for k in range(n):a=k*TAU/n;vertices.append((rx*math.cos(a),cy+ry*math.sin(a),z))
 for j in range(len(rows)-1):
  for k in range(n):a=j*n+k;b=j*n+(k+1)%n;faces.append((a,b,b+n,a+n))
 faces.extend([tuple(range(n-1,-1,-1)),tuple((len(rows)-1)*n+k for k in range(n))]);return mesh(name,vertices,faces,region,bone,**kwargs)
def sphere(name,position,scale,region,bone='Head',n=20,rings=12,**kwargs):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=n,ring_count=rings,location=position);obj=bpy.context.object;obj.name=name;obj.scale=scale;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return finish(obj,region,bone,**kwargs)
def curve(name,points,radii,region,bone='Head',flat=1,n=8,steps=5,**kwargs):
 # Smooth Catmull-Rom centreline; elliptical volume and truly tapered tips.
 points=[Vector(p) for p in points];centers=[];widths=[]
 for j in range(len(points)-1):
  p0=points[max(0,j-1)];p1=points[j];p2=points[j+1];p3=points[min(len(points)-1,j+2)]
  for k in range(steps):
   t=k/steps;centers.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t));widths.append(radii[j]*(1-t)+radii[j+1]*t)
 centers.append(points[-1]);widths.append(radii[-1]);vertices=[];faces=[]
 for j,(center,radius) in enumerate(zip(centers,widths)):
  direction=(centers[min(j+1,len(centers)-1)]-centers[max(j-1,0)]).normalized();axis=direction.cross(Vector((0,1,0)))
  if axis.length<.05:axis=direction.cross(Vector((1,0,0)))
  axis.normalize();other=direction.cross(axis).normalized()
  for k in range(n):a=k*TAU/n;vertices.append(tuple(center+axis*(radius*math.cos(a))+other*(radius*flat*math.sin(a))))
 for j in range(len(centers)-1):
  for k in range(n):a=j*n+k;b=j*n+(k+1)%n;faces.append((a,b,b+n,a+n))
 faces.extend([tuple(range(n-1,-1,-1)),tuple((len(centers)-1)*n+k for k in range(n))]);return mesh(name,vertices,faces,region,bone,**kwargs)
def thickness(obj,value=.003):
 active(obj);mod=obj.modifiers.new('Physical hem thickness','SOLIDIFY');mod.thickness=value;mod.offset=0;bpy.ops.object.modifier_apply(modifier=mod.name)
def bevel_box(name,position,scale,region,bone='Hips',width=.004):
 bpy.ops.mesh.primitive_cube_add(size=2,location=position);obj=bpy.context.object;obj.name=name;obj.scale=scale;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);mod=obj.modifiers.new('Crafted edge radius','BEVEL');mod.width=width;mod.segments=2;bpy.ops.object.modifier_apply(modifier=mod.name);return finish(obj,region,bone)

face_rows=[(1.692,.020,.031,-.009),(1.705,.034,.040,-.009),(1.719,.051,.051,-.007),(1.737,.073,.063,-.004),(1.757,.089,.078,.004),(1.780,.099,.088,.008),(1.803,.106,.094,.009),(1.810333,.108,.095,.009),(1.817667,.109,.096,.009),(1.825,.110,.096,.009),(1.832333,.111,.096,.009),(1.839667,.112,.096,.009),(1.847,.112,.095,.010),(1.865,.113,.094,.013),(1.888,.114,.091,.017),(1.910,.104,.085,.020),(1.935,.082,.070,.023),(1.955,.055,.051,.025),(1.975,.020,.020,.025)]
def face_section(z):
 for a,b in zip(face_rows,face_rows[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);return tuple(a[i]*(1-t)+b[i]*t for i in range(1,4))
 return face_rows[-1][1:]
def face_y(x,z):
 width,depth,cy=face_section(z);y=cy-depth*math.sqrt(max(0,1-(x/width)**2))
 # Small anime bridge and lip cushion; cheek plane stays clean in directional light.
 y-=.0035*math.exp(-(x/.017)**2-((z-1.801)/.036)**2)
 y-=.007*math.exp(-(x/.012)**2-((z-1.785)/.009)**2)
 y-=.0020*math.exp(-(x/.025)**2-((z-1.744)/.009)**2)
 return y
def face_geometry():
 xs=[-.115,-.100,-.079,-.068,-.057,-.046,-.035,-.024,-.013,0,.013,.024,.035,.046,.057,.068,.079,.100,.115]
 zs=[row[0] for row in face_rows];v=[];f=[];closure=[];cols=len(xs)
 for z in zs:
  width,depth,cy=face_section(z)
  for x in xs:
   xx=x*width/.115;v.append((xx,face_y(xx,z),z));closure.append(0)
 for j in range(len(zs)-1):
  for k in range(cols-1):
   if zs[j]>=1.803-1e-5 and zs[j+1]<=1.847+1e-5 and ((xs[k]>=.013-1e-5 and xs[k+1]<=.079+1e-5) or (xs[k]>=-.079-1e-5 and xs[k+1]<=-.013+1e-5)):continue
   a=j*cols+k;f.append((a,a+1,a+1+cols,a+cols))
 # Connected half-cranium keeps face, jaw and side planes in one quad mesh.
 start=len(v);n=24
 for z in zs:
  width,depth,cy=face_section(z)
  for k in range(n+1):a=k*math.pi/n;v.append((width*math.cos(a),cy+depth*math.sin(a),z));closure.append(0)
 for j in range(len(zs)-1):
  for k in range(n):a=start+j*(n+1)+k;f.append((a,a+1,a+1+n+1,a+n+1))
 for side in (-1,1):
  # Four concentric quad rings around each physical eye aperture. The outer
  # rectangle joins the front grid; the inner rings deform as real eyelids.
  boundary=[]
  for k in range(6):boundary.append((.013+.011*k,1.803))
  for k in range(6):boundary.append((.079,1.803+(1.847-1.803)*k/6))
  for k in range(6):boundary.append((.079-.011*k,1.847))
  for k in range(6):boundary.append((.013,1.847-(1.847-1.803)*k/6))
  start=len(v)
  for t in (0,.38,.70,.91,1):
   for x,z in boundary:
    width,depth,cy=face_section(z);outer=Vector((side*x*width/.115,face_y(side*x*width/.115,z),z))
    angle=math.atan2((z-1.825)/.022,(x-.046)/.033);c=math.cos(angle);s=math.sin(angle)
    inner=Vector((side*(.046+.0282*c),-.082+.012*abs(c)**1.5,1.825+.0108*s+.0022*c))
    v.append(tuple(outer.lerp(inner,t)));closure.append(t**4)
  for j in range(4):
   for k in range(24):a=start+j*24+k;b=start+j*24+(k+1)%24;f.append((a,b,b+24,a+24))
 obj=mesh('adult face with orbital loops',v,f,'Skin',closure=closure,face=True,detail=True)
 bm=bmesh.new();bm.from_mesh(obj.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000002);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free()
 for side in (-1,1):
  sphere('ear',(side*.111,.017,1.823),(.012,.010,.024),'Skin',face=True,n=16,rings=10)
  sphere('ear concha',(side*.118,.006,1.824),(.003,.003,.012),'SkinShadow',face=True,n=12,rings=8)
  globe=sphere('sclera globe',(side*.046,-.0635,1.825),(.028,.018,.017),'Eyes',n=24,rings=14);globe.data.attributes['Closure'].data.foreach_set('value',[1]*len(globe.data.vertices))
  v=[(side*.046,-.0808,1.825)];f=[]
  for j in range(1,5):
   r=j/4
   for k in range(32):
    a=k*TAU/32;v.append((side*.046+.0092*r*math.cos(a),-.0808-.0010*r*r,1.825+.0106*r*math.sin(a)))
  for k in range(32):f.append((0,k+1,(k+1)%32+1))
  for j in range(3):
   for k in range(32):a=1+j*32+k;b=1+j*32+(k+1)%32;f.append((a,b,b+32,a+32))
  iris=mesh('concave iris',v,f,'Iris');iris.data.attributes['Closure'].data.foreach_set('value',[1]*len(iris.data.vertices))
  lens=sphere('cornea lens',(side*.046,-.0811,1.825),(.0098,.0044,.0112),'Eyes',n=20,rings=12);lens['lens']=True;lens.data.attributes['Closure'].data.foreach_set('value',[1]*len(lens.data.vertices))
  wet=bpy.data.materials.get('Atelier eye moisture')
  if wet is None:
   wet=bpy.data.materials.new('Atelier eye moisture');wet.use_nodes=True;wet.surface_render_method='DITHERED';bs=wet.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.95,.98,1,1);bs.inputs['Alpha'].default_value=.045;bs.inputs['Roughness'].default_value=.04
  lens.data.materials[0]=wet
  pupil=sphere('pupil',(side*.046,-.082,1.826),(.0036,.0004,.0068),'EyeDark',n=16,rings=8);pupil.data.attributes['Closure'].data.foreach_set('value',[1]*len(pupil.data.vertices))
  points=[(side*.018,-.069,1.823),(side*.034,-.080,1.835),(side*.053,-.081,1.837),(side*.074,-.068,1.828)]
  lash=curve('upper lash',points,[.0004,.0012,.0015,.00025],'Hair',flat=.32,n=6,face=True);lash.data.attributes['Closure'].data.foreach_set('value',[1]*len(lash.data.vertices))
  lash=curve('lower lid',[(side*.019,-.069,1.823),(side*.047,-.081,1.815),(side*.074,-.068,1.827)],[.0002,.00045,.00015],'SkinShadow',flat=.4,n=6,face=True);lash.data.attributes['Closure'].data.foreach_set('value',[1]*len(lash.data.vertices))
  curve('adult eyebrow',[(side*.022,face_y(side*.022,1.857)-.001,1.857),(side*.046,face_y(side*.046,1.865)-.001,1.865),(side*.078,face_y(side*.078,1.856)-.001,1.856)],[.001,.0022,.0004],'Hair',flat=.30,n=6,face=True)
 curve('subtle mouth',[(-.018,face_y(-.018,1.744)-.001,1.744),(0,face_y(0,1.743)-.001,1.743),(.018,face_y(.018,1.745)-.001,1.745)],[.00025,.0006,.0002],'Lip',flat=.45,n=6,face=True)

torso_rows=[(1.077,.143,.094,0),(1.130,.147,.091,0),(1.200,.151,.092,0),(1.290,.172,.103,0),(1.370,.193,.110,0),(1.440,.204,.113,0),(1.500,.206,.104,0),(1.550,.152,.084,0),(1.605,.060,.046,0),(1.622,.058,.047,0)]
def torso_section(z):
 for a,b in zip(torso_rows,torso_rows[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);return tuple(a[i]*(1-t)+b[i]*t for i in (1,2))
 return torso_rows[-1][1:3]
def front_y(x,z):
 width,depth=torso_section(z);return -depth*math.sqrt(max(.035,1-(x/width)**2))
def robe_panel(name,side,back,region,outer=False,strip=False):
 v=[];f=[];nr=14;nc=14
 for j in range(nr):
  t=j/(nr-1);z=1.105-.755*t
  for k in range(nc):
   u=k/(nc-1);inner=.007 if not strip else .172+.030*t;outer_x=.211+.043*t;x=side*(inner+(outer_x-inner)*u)
   y=(1 if back else -1)*(.131+.027*t+.024*math.sin(u*math.pi)+.0035*math.sin(u*TAU*3)*t)
   if outer:y+=(1 if back else -1)*.006
   z2=z+.025*math.sin(u*math.pi)*t*t;v.append((x,y,z2))
 for j in range(nr-1):
  for k in range(nc-1):a=j*nc+k;f.append((a,a+1,a+1+nc,a+nc))
 obj=mesh(name,v,f,region,cloth_weights,detail=True);thickness(obj,.0025)
 if not back:
  z=.381;y=-.165-(.006 if outer else 0)
  curve(name+' gold hem',[(side*(.010 if not strip else .194),y,z),(side*.124,y-.023,z+.013),(side*.249,y,z)],[.0009,.0009,.0009],'Copper',cloth_weights,n=6)
  if not strip:
   center=side*.142
   curve('botanical embroidery stem',[(center,y-.027,.399),(center-side*.012,y-.027,.438),(center+side*.010,y-.027,.486)],[.00065,.00065,.0003],'Copper',cloth_weights,n=5)
   for sign in (-1,1):
    for j in range(3):
     zz=.418+j*.021;xx=center+sign*(.018-j*.003)
     curve('embroidered leaf',[(center,y-.027,zz),(xx,y-.027,zz+.010),(xx-sign*.007,y-.027,zz+.020),(center,y-.027,zz+.005)],[.0005]*4,'Copper',cloth_weights,n=5,steps=3)
 return obj
def clothing():
 loft('tailored jade under-robe',torso_rows,'Jade',torso_weights,n=32,detail=True)
 for side in (-1,1):
  v=[];f=[];n=20
  sleeve_rows=[(.148,.046),(.170,.058),(.198,.066),(.235,.068),(.280,.066),(.340,.060),(.400,.056),(.470,.053),(.495,.054),(.515,.055),(.535,.054),(.550,.051),(.590,.047),(.630,.046),(.680,.045),(.720,.042),(.746,.040)]
  for j,(x,radius) in enumerate(sleeve_rows):
   for k in range(n):
    a=k*TAU/n;fold=.0018*math.cos(x*105+a*3)*math.exp(-((x-.53)/.13)**2);v.append((side*x,math.cos(a)*(radius+fold),1.501+math.sin(a)*(radius+fold)*.94))
  for j in range(len(sleeve_rows)-1):
   for k in range(n):a=j*n+k;b=j*n+(k+1)%n;f.append((a,b,b+n,a+n))
  f.extend([tuple(range(n-1,-1,-1)),tuple((len(sleeve_rows)-1)*n+k for k in range(n))]);mesh('articulated jade sleeve',v,f,'Jade',sleeve_weights,detail=True)
  # Full front and back vest panels follow the shirt, with a true open V neckline.
  for back in (False,True):
   v=[];f=[];nr=14;nc=10
   for j in range(nr):
    t=j/(nr-1);z=1.104+.514*t;w,d=torso_section(z)
    gap=max(0,(z-1.427)/.191)*.052 if not back else 0
    for k in range(nc):
     u=k/(nc-1);x=side*(gap+(w*.97-gap)*u);y=front_y(x,z)
     if back:y=-y
     y+=(1 if back else -1)*.006;v.append((x,y,z))
   for j in range(nr-1):
    for k in range(nc-1):a=j*nc+k;f.append((a,a+1,a+1+nc,a+nc))
   obj=mesh('navy sleeveless crossover vest',v,f,'DeepJade',torso_weights,detail=True);thickness(obj,.003)
   if not back:
    points=[]
    for z in (1.615,1.563,1.509,1.452,1.427):
     x=side*max(0,(z-1.427)/.191)*.052;points.append((x,front_y(x,z)-.009,z))
    curve('crossover vest piping',points,[.0017]*len(points),'Copper',torso_weights,n=6)
  for back in (False,True):robe_panel('jade under-skirt',side,back,'Jade')
  if side<0:robe_panel('navy front robe',side,False,'DeepJade',outer=True)
  else:robe_panel('navy side robe',side,False,'DeepJade',outer=True,strip=True)
  robe_panel('navy back robe',side,True,'DeepJade',outer=True)
  # Bracers are fitted to the arm, with wrist support and embossed end bands.
  v=[];f=[];n=20
  for x,r in ((.574,.050),(.585,.052),(.618,.051),(.692,.047),(.735,.044),(.751,.043)):
   for k in range(n):a=k*TAU/n;v.append((side*x,math.cos(a)*r,1.501+math.sin(a)*r))
  for j in range(5):
   for k in range(n):a=j*n+k;b=j*n+(k+1)%n;f.append((a,b,b+n,a+n))
  obj=mesh('fitted leather bracer',v,f,'Leather',('Left' if side>0 else 'Right')+'LowerArm',detail=True);thickness(obj,.003)
  for x in (.586,.733):
   points=[(side*x,math.cos(k*TAU/12)*.053,1.501+math.sin(k*TAU/12)*.053) for k in range(13)];curve('bracer embossed band',points,[.0013]*len(points),'Copper',('Left' if side>0 else 'Right')+'LowerArm',n=5,steps=2)
 loft('long slender neck',[(1.585,.045,.039,.012),(1.650,.044,.037,.015),(1.717,.038,.034,.017)],'Skin','Neck',n=24)
 for side in (-1,1):
  curve('layered robe collar',[(side*.040,-.014,1.707),(side*.059,-.058,1.613),(side*.049,-.112,1.520),(0,-.124,1.438)],[.005,.005,.004,.002],'Linen',torso_weights,flat=.32,n=8)
 # A broad cinching belt sits above a separate, curved utility apron.
 loft('wide leather waist belt',[(1.086,.163,.112,0),(1.096,.164,.114,0),(1.153,.158,.109,0),(1.161,.157,.108,0)],'Leather','Hips',n=48)
 for z in (1.093,1.154):loft('belt braided border',[(z,.165,.115,0),(z+.003,.165,.115,0)],'Copper','Hips',n=48)
 v=[];f=[];nr=10;nc=18
 for j in range(nr):
  t=j/(nr-1)
  for k in range(nc):
   u=k/(nc-1);x=(u-.5)*(.335-.025*t);z=1.098-.310*t+.020*math.cos((u-.5)*math.pi)*t;v.append((x,-.173-.015*math.cos((u-.5)*math.pi)-.004*t,z))
 for j in range(nr-1):
  for k in range(nc-1):a=j*nc+k;f.append((a,a+1,a+1+nc,a+nc))
 obj=mesh('olive utility apron',v,f,'Sash',cloth_weights,detail=True);thickness(obj,.0035)
 curve('apron embroidered lower edge',[(-.154,-.179,.791),(-.09,-.192,.805),(0,-.198,.810),(.09,-.192,.805),(.154,-.179,.791)],[.0012]*5,'Copper',cloth_weights,n=6)
 for side in (-1,1):
  curve('apron corner flourish',[(side*.135,-.187,.807),(side*.129,-.193,.825),(side*.109,-.196,.830),(side*.102,-.196,.820),(side*.114,-.195,.815)],[.00065]*5,'Copper',cloth_weights,n=5)

def hairstyle():
 cap=loft('fitted parted scalp',[(1.867,.112,.091,.027),(1.908,.118,.098,.029),(1.950,.092,.083,.031),(1.984,.048,.047,.033),(1.993,.005,.006,.033)],'Hair',n=32,detail=True)
 # Asymmetric 5-clump part exposes the forehead; tips frame the eyes.
 for side in (-1,1):
  for j in range(3 if side<0 else 2):
   x=side*(.034+j*.030)
   curve('parted swept fringe',[(side*.011,-.034,1.990),(x*.70,-.073,1.965),(x,-.103,1.918),(x-side*.013,-.089,1.867+j*.009)],[.008,.022-j*.003,.017,.0005],'Hair',flat=.38,n=10,detail=True)
  curve('fine temple framing lock',[(side*.097,.005,1.952),(side*.121,-.011,1.883),(side*.119,-.027,1.807),(side*.090,-.016,1.752)],[.018,.020,.010,.0003],'Hair',lambda p,s=side:chain_weights('Spring_Temple'+('L' if s>0 else 'R')+'_',p.z,1.866,.228,'Head'),flat=.45,n=10,detail=True)
  curve('ear-side wisps',[(side*.109,.024,1.891),(side*.132,.013,1.834),(side*.127,.016,1.774)],[.003,.005,.00015],'HairHighlight',flat=.3,n=6)
 sphere('sculpted topknot',(0,.047,2.010),(.047,.043,.040),'Hair',n=24,rings=14)
 for j in range(5):
  x=(j-2)*.017;curve('topknot folded lock',[(x,-.002,1.994),(x,.009,2.043),(x,.058,2.049),(x,.088,2.002)],[.0015,.0023,.0023,.0015],'HairHighlight',flat=.60,n=8)
 curve('carved hair pin',[(-.077,.044,2.019),(0,.044,2.022),(.095,.044,2.027)],[.003,.003,.002],'Copper',n=8)
 sphere('hair pin jade bead',(-.080,.044,2.019),(.008,.008,.008),'Qi',n=16,rings=8)
 # Broad winding volumes extend below the shoulders, with a broken silhouette.
 for j in range(11):
  x=(j-5)*.022;z_end=1.220+.04*abs(j-5)+(j%3)*.027
  curve('long flowing back lock',[(x*.61,.096,1.968),(x*.85+.022*math.sin(j*1.7),.153+.006*math.cos(j),1.832),(x*1.28+.036*math.sin(j*.9),.198+.020*math.cos(j),1.609),(x*.92+.030*math.sin(j*2),.254+.026*math.sin(j*.4),1.387),(x*.70+.046*math.sin(j*2),.260,z_end)],[.012,.029-.003*(j%3),.026,.013,.0003],'Hair',lambda p:chain_weights('Spring_Tail_',p.z,1.973,.75,'Head'),flat=.40,n=10,steps=6,detail=True)
 for side in (-1,1):
  for j in range(2):curve('loose silhouette strand',[(side*.105,.123,1.842),(side*(.159+j*.015),.190,1.629),(side*(.153+j*.021),.239,1.417),(side*.118,.230,1.306+j*.04)],[.002,.006,.004,.00015],'HairHighlight',lambda p:chain_weights('Spring_Tail_',p.z,1.973,.75,'Head'),flat=.35,n=6)

def equipment():
 # A curved cross-body leather strap has real thickness and raised stitch lines.
 strap_points=[(-.177,-.071,1.567),(-.115,-.117,1.452),(-.016,-.137,1.314),(.081,-.132,1.168),(.161,-.120,1.092)]
 curve('diagonal leather harness',strap_points,[.019,.020,.020,.020,.019],'Leather',torso_weights,flat=.10,n=8,steps=6)
 for offset in (-.016,.016):curve('harness saddle stitching',[(x+offset,y-.003,z) for x,y,z in strap_points],[.00065]*5,'Copper',torso_weights,n=5)
 for x,z in ((-.113,1.450),(-.066,1.380),(-.019,1.310)):
  sphere('bronze harness clasp',(x,-.148,z),(.014,.004,.004),'Copper','Chest',n=12,rings=8)
 bevel_box('engraved belt buckle',(.048,-.122,1.128),(.025,.007,.019),'Copper')
 bevel_box('buckle inset',(.048,-.130,1.128),(.016,.003,.011),'Ink',width=.003)
 # Apothecary necklace: six small bronze settings around a jade centre.
 curve('bronze necklace cord',[(-.05,-.065,1.630),(-.040,-.115,1.552),(0,-.124,1.503),(.040,-.115,1.552),(.05,-.065,1.630)],[.0012]*5,'Copper','Chest',n=6)
 for k in range(6):
  a=k*TAU/6;xx=.019*math.cos(a);zz=1.503+.019*math.sin(a)
  sphere('pendant setting',(xx,-.131,zz),(.006,.003,.006),'Copper','Chest',n=12,rings=8)
  sphere('pendant jade',(xx,-.134,zz),(.004,.002,.004),'Qi','Chest',n=12,rings=8)
 sphere('pendant central stone',(0,-.134,1.503),(.010,.003,.012),'Qi','Chest',n=16,rings=10)
 # Rounded waist pouch with a separate flap, two vial holsters and a clasp.
 bevel_box('soft leather satchel',(-.190,-.080,1.006),(.050,.036,.064),'Leather',width=.012)
 bevel_box('satchel flap',(-.190,-.116,1.043),(.049,.004,.029),'Leather',width=.008)
 bevel_box('satchel clasp',(-.190,-.122,1.021),(.007,.003,.010),'Copper',width=.002)
 for xx in (-.213,-.174):
  obj=loft('pouch vial holster',[(.957,.010,.009,-.125),(.969,.011,.010,-.125),(1.003,.010,.009,-.125),(1.015,.008,.008,-.125)],'DeepJade','Hips',n=16)
  for vertex in obj.data.vertices:vertex.co.x+=xx
  obj=loft('holster vial stopper',[(1.012,.009,.009,-.125),(1.025,.009,.009,-.125)],'Copper','Hips',n=12)
  for vertex in obj.data.vertices:vertex.co.x+=xx
 # Open mortar carried on the opposite hip; bowl walls and pestle are distinct.
 obj=loft('belt mortar',[(.979,.016,.017,-.091),(.990,.028,.029,-.091),(1.011,.038,.039,-.091),(1.057,.040,.041,-.091),(1.061,.037,.038,-.091),(1.043,.033,.034,-.091),(1.000,.017,.018,-.091)],'SkinShadow','Hips',n=24)
 for vertex in obj.data.vertices:vertex.co.x+=.197
 curve('stone pestle',[(.196,-.094,1.016),(.219,-.090,1.075),(.241,-.087,1.117)],[.009,.008,.007],'Linen','Hips',n=10)
 curve('mortar leather sling',[(.165,-.117,1.080),(.169,-.127,1.008),(.225,-.130,.983),(.236,-.118,1.059)],[.004]*4,'Leather','Hips',flat=.4,n=6)
 # Seven differently coloured, shaped bottles sit in the apron holster.
 liquid_regions=['Copper','Qi','Jade','Lip','DeepJade','HairHighlight','Iris']
 for j,region in enumerate(liquid_regions):
  xx=-.116+j*.037;zz=.875+(j%2)*.009;rr=.011 if j!=0 else .018
  obj=loft('sealed glass vial',[(zz-.051,rr*.62,rr*.62,-.205),(zz-.045,rr,rr,-.205),(zz-.003,rr,rr,-.205),(zz+.006,rr*.53,rr*.53,-.205),(zz+.017,rr*.53,rr*.53,-.205)],region,'Spring_CoatFrontR_0' if xx<0 else 'Spring_CoatFrontL_0',n=16)
  for vertex in obj.data.vertices:vertex.co.x+=xx
  obj=loft('cork stopper',[(zz+.010,rr*.59,rr*.59,-.205),(zz+.022,rr*.60,rr*.60,-.205)],'Leather','Spring_CoatFrontR_0' if xx<0 else 'Spring_CoatFrontL_0',n=12)
  for vertex in obj.data.vertices:vertex.co.x+=xx
  curve('glass reflection stroke',[(xx-rr*.35,-.205-rr*.93,zz-.038),(xx-rr*.35,-.205-rr*.96,zz-.009)],[.00065,.00045],'Linen','Spring_CoatFrontR_0' if xx<0 else 'Spring_CoatFrontL_0',n=5)
  curve('vial leather retaining band',[(xx-rr,-.210-rr*.70,zz-.013),(xx,-.212-rr,zz-.015),(xx+rr,-.210-rr*.70,zz-.013)],[.002]*3,'Leather','Spring_CoatFrontR_0' if xx<0 else 'Spring_CoatFrontL_0',flat=.45,n=6)
 # The dried sprigs are small articulated mesh volumes, with visible stems,
 # tied twine and alternating leaves; no opaque billboard rectangles.
 for j in range(6):
  xx=.094+(j-2.5)*.006
  curve('dried herb stem',[(.098,-.213,1.034),(xx,-.218,.968),(xx+.006*math.sin(j),-.226,.893)],[.0012,.0008,.00035],'Linen',cloth_weights,n=5)
  for k in range(5):
   zz=.965-k*.014;sign=-1 if k%2 else 1;center=xx+.006*math.sin(j)*((1.034-zz)/.14)
   curve('dried lanceolate leaf',[(center,-.219,zz),(center+sign*.012,-.224,zz-.004),(center+sign*.016,-.226,zz-.014)],[.0007,.0032,.0002],'Linen',cloth_weights,flat=.17,n=6,steps=3)
 curve('herb bundle twine',[(.079,-.215,1.021),(.097,-.225,1.019),(.115,-.215,1.021)],[.0014]*3,'Leather',cloth_weights,n=6)

def inherited_details():
 obj=reference.copy();obj.data=reference.data.copy();scene.collection.objects.link(obj);obj.name='Atelier inherited hands legs and boots';obj.parent=None;obj.location=(0,0,0);obj.rotation_euler=(0,0,0);obj.scale=(1,1,1);obj.shape_key_clear()
 for modifier in list(obj.modifiers):obj.modifiers.remove(modifier)
 semantic=obj.data.uv_layers['SemanticUV1'];keep=[];region_ids=[];group_names={g.index:g.name for g in obj.vertex_groups}
 for polygon in obj.data.polygons:
  uv=semantic.data[polygon.loop_indices[0]].uv;region=min(15,int(uv.x*4)+4*int(uv.y*4));verts=[obj.data.vertices[i] for i in polygon.vertices]
  legs=any(any('Leg' in group_names[g.group] or 'Foot' in group_names[g.group] for g in vertex.groups) for vertex in verts)
  retain=(region==2 and all(abs(vertex.co.x)>.745 for vertex in verts)) or (region==8 and legs) or (region in (4,5,8,1) and max(vertex.co.z for vertex in verts)<.37)
  keep.append(retain);region_ids.append(region)
 tag=obj.data.attributes.new('Region','INT','FACE')
 for data,value in zip(tag.data,region_ids):data.value=value
 for name,typ,domain in (('Part','INT','FACE'),('Face','FLOAT','POINT'),('Closure','FLOAT','POINT')):obj.data.attributes.new(name,typ,domain)
 bm=bmesh.new();bm.from_mesh(obj.data);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[face for face,retain in zip(bm.faces,keep) if not retain],context='FACES');bmesh.ops.delete(bm,geom=[vertex for vertex in bm.verts if not vertex.link_faces],context='VERTS');bm.to_mesh(obj.data);bm.free()
 active(obj);mod=obj.modifiers.new('Game hand and boot topology budget','DECIMATE');mod.ratio=.30;bpy.ops.object.modifier_apply(modifier=mod.name)
 obj.data.materials.clear()
 for material in materials:obj.data.materials.append(material)
 for polygon,tag in zip(obj.data.polygons,obj.data.attributes['Region'].data):polygon.material_index=tag.value
 for uv in list(obj.data.uv_layers):obj.data.uv_layers.remove(uv)
 return obj

body=inherited_details();clothing();face_geometry();hairstyle();equipment()
progress('creating high-detail baking source')
for obj in high_sources:
 high=obj.copy();high.data=obj.data.copy();scene.collection.objects.link(high);high.name='HIGH '+obj.name;high['bake_part']=obj.data.attributes['Part'].data[0].value;high['low_name']=obj.name
 active(high);mod=high.modifiers.new('Sculpt surface resolution','SUBSURF');mod.levels=2;bpy.ops.object.modifier_apply(modifier=mod.name)
 if any(word in obj.name for word in ('robe','sleeve','vest','apron','bracer')):
  # Fine compression folds are added only to the high source, then baked.
  high.data.update()
  for vertex in high.data.vertices:
   x,y,z=vertex.co;amount=.0010*math.sin(z*130+x*71)*math.sin(x*67+y*45)
   if 'sleeve' in obj.name:amount+=.0023*math.sin(x*165+y*14)*math.exp(-((abs(x)-.524)/.065)**2)
   if 'apron' in obj.name:amount+=.0015*math.sin(x*115+z*22)
   vertex.co+=vertex.normal*amount
 high.hide_render=True;high.hide_set(True)
active(body)
for obj in parts:obj.select_set(True)
bpy.ops.object.join();body.name='Atelier_Player_Body'
bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.dissolve_degenerate(bm,dist=.000001,edges=list(bm.edges));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free();body.data.validate(clean_customdata=False)
for polygon in body.data.polygons:polygon.use_smooth=True
body.data.normals_split_custom_set([(0,0,0)]*len(body.data.loops))
body.parent=rig;mod=body.modifiers.new('Calibrated deformation','ARMATURE');mod.object=rig
scene['low_body']=body.name;scene['rig']=rig.name
body.shape_key_add(name='Basis');blink=body.shape_key_add(name='Blink')
for vertex,amount in zip(body.data.vertices,body.data.attributes['Closure'].data):blink.data[vertex.index].co.z=vertex.co.z+(1.825-vertex.co.z)*amount.value
blink.value=0
# A-pose is a review pose; the calibrated export bind pose is retained.
for side,angle in (('Left',28),('Right',-28)):
 bone=rig.pose.bones[side+'UpperArm'];rest=bone.bone.matrix_local.to_quaternion();bone.rotation_quaternion=rest.inverted()@Quaternion(Vector((0,1,0)),math.radians(angle))@rest
scene.unit_settings.system='METRIC'
def light(name,p,energy,size):
 data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.shape='DISK';data.size=size;obj=bpy.data.objects.new(name,data);scene.collection.objects.link(obj);obj.location=p;obj.rotation_euler=(Vector((0,0,1.15))-obj.location).to_track_quat('-Z','Y').to_euler()
light('Atelier warm key',(-3,-4,4),480,4);light('Atelier fill',(3,-3,2.8),250,4);light('Atelier rim',(1,3,3.4),500,3)
world=bpy.data.worlds.new('Atelier blue-grey studio');world.use_nodes=True;world.node_tree.nodes['Background'].inputs['Color'].default_value=(.085,.11,.14,1);world.node_tree.nodes['Background'].inputs['Strength'].default_value=.5;scene.world=world
data=bpy.data.cameras.new('Atelier camera');camera=bpy.data.objects.new('Atelier camera',data);scene.collection.objects.link(camera);data.type='ORTHO';data.ortho_scale=2.29;scene.camera=camera
scene.render.engine='BLENDER_EEVEE';scene.render.resolution_x=900;scene.render.resolution_y=1050;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
for name,eye,target,scale in [('front',(0,-6,1.16),(0,0,1.08),2.29),('back',(0,6,1.16),(0,0,1.08),2.29),('face',(.25,-3,1.87),(0,0,1.84),.43)]:
 camera.location=eye;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler();data.ortho_scale=scale;scene.render.filepath=str(SRC/'QA'/('blockout-'+name+'.png'));bpy.ops.render.render(write_still=True)
data.ortho_scale=2.29;camera.location=(0,-6,1.16);camera.rotation_euler=(Vector((0,0,1.08))-camera.location).to_track_quat('-Z','Y').to_euler()
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='VIEW_3D':area.spaces.active.shading.type='MATERIAL';area.spaces.active.region_3d.view_perspective='CAMERA'
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'AlchemistAtelier.blend'),copy=True)
report={'triangles':sum(len(p.vertices)-2 for p in body.data.polygons),'vertices':len(body.data.vertices),'bones':len(rig.data.bones),'high_sources':len(high_sources),'parts':part_manifest}
(SRC/'model-report.json').write_text(json.dumps(report,indent=2));progress('blockout ready for review');result=report
