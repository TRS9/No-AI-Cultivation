"""Run in the AlchemistAtelier.blend source. Retain the original and write the fitting as a separate file."""
import bpy, json, math
from pathlib import Path
from math import sin, cos, pi
src = Path(bpy.data.filepath).parent
assert Path(bpy.data.filepath).stem == 'AlchemistAtelier'
output = {'repairs': [], 'points': [], 'faces': []}
models = [bpy.data.objects['Atelier_Player_'+level] for level in ('Body','Medium','Far')]
rig = models[0].parent
for body in models:
    mesh = body.data
    neighbors = [set() for v in mesh.vertices]
    for e in mesh.edges:
        i,j = e.vertices
        neighbors[i].add(j)
        neighbors[j].add(i)
    def influences(i):
        return {body.vertex_groups[w.group].name:w.weight for w in mesh.vertices[i].groups
                if w.weight>.0001 and body.vertex_groups[w.group].name in rig.data.bones
                and body.vertex_groups[w.group].name!='Root'}
    missing = {v.index for v in mesh.vertices if not influences(v.index)}
    while missing:
        ready = {}
        for i in missing:
            adjacent = neighbors[i]-missing
            if adjacent:
                j = min(adjacent,key=lambda j:((mesh.vertices[i].co-mesh.vertices[j].co).length,j))
                ready[i] = influences(j)
        if not ready:
            raise ValueError(f'Isolated unweighted points: {len(missing)}')
        for i, groups in ready.items():
            for n,w in groups.items():
                body.vertex_groups[n].add([i], w, 'REPLACE')
            output['repairs'].append(dict(lod=body.name.split('_')[-1], xyz=mesh.vertices[i].co[:],
                                         names=list(groups), weights=list(groups.values())))
        missing -= ready.keys()
    # Four separate long panels. The accessory apron already has its own chain.
    seen = set()
    for loop in mesh.loops:
        if abs(mesh.uv_layers[3].data[loop.index].uv.x-1)>.25: continue
        i = loop.vertex_index
        if i in seen: continue
        seen.add(i)
        x,y,z = mesh.vertices[i].co
        prefix = 'Spring_Coat'+('Front' if y<0 else 'Back')+('L' if x>0 else 'R')+'_'
        t = min(3,max(0,(1.085-z)/.25))
        names = ['Hips']+[prefix+str(k) for k in range(3)]
        for n in list(influences(i)): body.vertex_groups[n].remove([i])
        for k,n in enumerate(names):
            if abs(k-t)<1:
                group = body.vertex_groups.get(n) or body.vertex_groups.new(name=n)
                group.add([i],1-abs(k-t),'REPLACE')
# Cylindrical pattern pieces. Duplicate the back seam for UV unwrap.
def pattern(rows, bands, shape, steps):
    off = len(output['points'])
    for j,row in enumerate(rows):
        for i in range(steps+1):
            t = (i/steps-.5)*2*pi
            xyz,weights = shape(t,*row)
            output['points'].append(dict(xyz=xyz,names=list(weights),weights=list(weights.values()),
                                         uv=[i/steps,j/(len(rows)-1)]))
            a=off+j*(steps+1)+i
            if i and j:
                output['faces'].append(dict(ids=[a-steps-2,a-steps-1,a,a-1],tile=bands[j-1]))
def lining(t,z,x,y):
    amount = max(0,(1.11-z)/.25)
    fold = amount*(.005*cos(12*t+.3)+.003*cos(7*t+1))
    w = min(.38,max(0,(z-1.08)*7.6))
    return ((x+fold)*sin(t),-(y+fold)*cos(t),z-.021*amount*cos(t*2)),{'Hips':1-w,'Spine':w}
pattern([(.852,.179,.133),(.86,.186,.139),(.868,.19,.143),(.94,.193,.146),
         (1.025,.18,.137),(1.064,.174,.128),(1.083,.169,.12),(1.131,.162,.116)],
        [7,5,7,7,7,3,7],lining,48)
def collar(t,z,x,y):
    return (x*sin(t),-y*cos(t),z-.025*max(cos(t),0)**3),{'Chest':.84,'Neck':.16}
pattern([(1.55,.103,.094),(1.602,.078,.081),(1.613,.078,.079),(1.618,.077,.078),
         (1.625,.075,.075),(1.624,.058,.054)],[7,0,5,0,1],collar,36)
# Rounded shoulder welts, spanning the torso-to-sleeve join.
for s,side in [(1,'Left'),(-1,'Right')]:
    def shoulder(t,x,r):
        w = min(1,max(0,(x-.134)/.13))
        return (s*x,-cos(t)*r,1.505+s*sin(t)*r*.97),{'Chest':1-w,side+'Shoulder':w*.82,side+'UpperArm':w*.18}
    pattern([(.128,.058),(.17,.082),(.207,.086),(.215,.087),(.221,.087),(.228,.083),(.248,.062)],
            [7,7,7,5,4,0],shoulder,28)
mesh = bpy.data.meshes.new('Robe fitting')
mesh.from_pydata([v['xyz'] for v in output['points']],[],[f['ids'] for f in output['faces']])
mesh.update()
obj=bpy.data.objects.new('Atelier / lining and bindings',mesh)
bpy.context.scene.collection.objects.link(obj)
obj.parent=rig
obj.modifiers.new('Skin','ARMATURE').object=rig
uv=mesh.uv_layers.new(name='SurfaceUV0')
tiles=[7,5,3,0,1,4]
for tile,name in zip(tiles,['DeepJade','Copper','Sash','Jade','Linen','Leather']):
    mat=bpy.data.materials.get('Atelier '+name) or bpy.data.materials.new(name)
    mesh.materials.append(mat)
for f,source in zip(mesh.polygons,output['faces']):
    f.use_smooth=True
    f.material_index=tiles.index(source['tile'])
    for l in f.loop_indices: uv.data[l].uv=output['points'][mesh.loops[l].vertex_index]['uv']
for i,p in enumerate(output['points']):
    for name,w in zip(p['names'],p['weights']):
        if w>0: (obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)).add([i],w,'REPLACE')
(src/'Fitting.json').write_text(json.dumps(output,separators=(',',':')),encoding='utf-8')
bpy.data.libraries.write(str(src/'AlchemistFitting.blend'),{*models,rig,obj},fake_user=True,compress=True)
result=dict(repaired=len(output['repairs']),quads=len(output['faces']))
