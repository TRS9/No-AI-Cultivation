"""Shared Shader Graph authoring library.

Builds .shadergraph JSON out of node, slot, block, property and target templates that
extract.py / extract2.py copy from the project's own working graphs, so every generated
object is structurally identical to one Unity already imports. Run scripts from the
Unity project root.
"""
import json, uuid, copy

dec = json.JSONDecoder()
TWO_PI = 6.2831853
F, C, X = 'Vector1ShaderProperty', 'ColorShaderProperty', 'Texture2DShaderProperty'


def objects(path):
    txt = open(path, encoding='utf-8').read()
    i, out = 0, []
    while i < len(txt):
        while i < len(txt) and txt[i].isspace():
            i += 1
        if i >= len(txt):
            break
        o, j = dec.raw_decode(txt, i)
        out.append(o)
        i = j
    return out


T = json.load(open('Temp/sg/templates.json'))
T2 = json.load(open('Temp/sg/templates2.json'))
SURF = objects('Assets/_Project/Art/Shaders/Workshop/WorkshopSurface.shadergraph')
MAT = ["e%d%d" % (i, j) for i in range(4) for j in range(4)]
VERTEX_BLOCKS = ('VertexDescription.Position', 'VertexDescription.Normal', 'VertexDescription.Tangent')

# UniversalTarget.m_AlphaMode
ALPHA, PREMULTIPLY, ADDITIVE = 0, 1, 2
# UniversalTarget.m_RenderFace
FACE_BOTH, FACE_BACK, FACE_FRONT = 0, 1, 2


def nid():
    return uuid.uuid4().hex


def rgba(r, g, b, a=1.0):
    return {"r": r, "g": g, "b": b, "a": a}


TEX_EMPTY = {"m_SerializedTexture": "", "m_Guid": ""}


def _reset(slot):
    if slot['m_SlotType'] == 0 and 'm_DefaultValue' in slot:
        slot['m_Value'] = copy.deepcopy(slot['m_DefaultValue'])


def _setlit(slot, v):
    t = slot['m_Type'].split('.')[-1]
    if t == 'DynamicValueMaterialSlot':
        slot['m_Value'] = {k: float(v) for k in MAT}
    elif t in ('DynamicVectorMaterialSlot', 'Vector4MaterialSlot'):
        slot['m_Value'] = {"x": float(v), "y": float(v), "z": float(v), "w": float(v)}
    elif t == 'Vector1MaterialSlot':
        slot['m_Value'] = float(v)
    else:
        raise Exception('no literal support for ' + t)


class Graph:
    """kind: 'lit' | 'lit_clip' | 'unlit' (transparent)."""

    def __init__(self, path, kind, alpha_mode=ALPHA, render_face=FACE_FRONT, cast_shadows=None):
        self.path, self.kind = path, kind
        self.alpha_mode, self.render_face, self.cast_shadows = alpha_mode, render_face, cast_shadows
        self.objs, self.props, self.nodes, self.edges, self.v, self.f = [], [], [], [], [], []
        self.vdescs = set()
        self.k = 0

    def _place(self, node):
        x = -1900 + (self.k % 8) * 260
        y = -300 + (self.k // 8) * 170
        self.k += 1
        node['m_DrawState'] = {"m_Expanded": True, "m_Position": {
            "serializedVersion": "2", "x": float(x), "y": float(y), "width": 220.0, "height": 120.0}}

    def _edge(self, out, inp):
        self.edges.append({"m_OutputSlot": {"m_Node": {"m_Id": out[0]}, "m_SlotId": out[1]},
                           "m_InputSlot": {"m_Node": {"m_Id": inp[0]}, "m_SlotId": inp[1]}})

    def prop(self, ptype, name, ref, value, **extra):
        p = copy.deepcopy(T2['propnodes'][ptype]['prop'])
        p['m_ObjectId'] = nid()
        p['m_Guid'] = {"m_GuidSerialized": str(uuid.uuid4())}
        p['m_Name'] = name
        p['m_RefNameGeneratedByDisplayName'] = name
        p['m_DefaultReferenceName'] = '_' + name.replace(' ', '_')
        p['m_OverrideReferenceName'] = ref
        p['m_Value'] = value
        if ptype == 'Vector1ShaderProperty':
            # Plain Float, not Slider: a 0-1 slider clamps scale/length values on edit.
            p['m_FloatType'] = 0
            p['m_LiteralFloatMode'] = False
        p.update(extra)
        self.objs.append(p)
        self.props.append(p['m_ObjectId'])
        tpl = T2['propnodes'][ptype]
        node = copy.deepcopy(tpl['node'])
        slot = copy.deepcopy(tpl['slots'][0])
        node['m_ObjectId'] = nid()
        slot['m_ObjectId'] = nid()
        slot['m_DisplayName'] = name
        node['m_Slots'] = [{"m_Id": slot['m_ObjectId']}]
        node['m_Property'] = {"m_Id": p['m_ObjectId']}
        self._place(node)
        self.objs += [node, slot]
        self.nodes.append(node['m_ObjectId'])
        return (node['m_ObjectId'], 0)

    def node(self, t, inputs=None, **fields):
        tpl = T['UnityEditor.ShaderGraph.' + t]
        node = copy.deepcopy(tpl['node'])
        slots = [copy.deepcopy(s) for s in tpl['slots']]
        node['m_ObjectId'] = nid()
        for s in slots:
            s['m_ObjectId'] = nid()
            _reset(s)
        node['m_Slots'] = [{"m_Id": s['m_ObjectId']} for s in slots]
        node.update(fields)
        byslot = {s['m_Id']: s for s in slots}
        for sid, v in (inputs or {}).items():
            if sid not in byslot:
                raise Exception('%s has no slot %d' % (t, sid))
            if isinstance(v, tuple):
                self._edge(v, (node['m_ObjectId'], sid))
            else:
                _setlit(byslot[sid], v)
        self._place(node)
        self.objs.append(node)
        self.objs += slots
        self.nodes.append(node['m_ObjectId'])
        return node['m_ObjectId']

    # ---- small helpers returning (node, outputSlot) tuples ----
    def mul(self, a, b): return (self.node('MultiplyNode', {0: a, 1: b}), 2)
    def add(self, a, b): return (self.node('AddNode', {0: a, 1: b}), 2)
    def sub(self, a, b): return (self.node('SubtractNode', {0: a, 1: b}), 2)
    def sine(self, a): return (self.node('SineNode', {0: a}), 1)
    def sat(self, a): return (self.node('SaturateNode', {0: a}), 1)
    def smooth(self, e1, e2, x): return (self.node('SmoothstepNode', {0: e1, 1: e2, 2: x}), 3)
    def lerp(self, a, b, t): return (self.node('LerpNode', {0: a, 1: b, 2: t}), 3)
    def power(self, a, b): return (self.node('PowerNode', {0: a, 1: b}), 2)
    def fresnel(self, power): return (self.node('FresnelNode', {2: power}), 3)
    def time(self): return (self.node('TimeNode'), 0)

    def block(self, desc, src=None):
        tpl = T2['blocks'][desc]
        node = copy.deepcopy(tpl['node'])
        slot = copy.deepcopy(tpl['slots'][0])
        node['m_ObjectId'] = nid()
        slot['m_ObjectId'] = nid()
        _reset(slot)
        node['m_Slots'] = [{"m_Id": slot['m_ObjectId']}]
        self.objs += [node, slot]
        self.nodes.append(node['m_ObjectId'])
        if desc.startswith('VertexDescription.'):
            self.v.append({"m_Id": node['m_ObjectId']})
            self.vdescs.add(desc)
        else:
            self.f.append({"m_Id": node['m_ObjectId']})
        if src is not None:
            self._edge(src, (node['m_ObjectId'], 0))

    def write(self, filename):
        for d in VERTEX_BLOCKS:
            if d not in self.vdescs:
                self.block(d)
        if self.kind in ('lit', 'lit_clip'):
            tgt = copy.deepcopy(next(o for o in SURF if o['m_Type'].endswith('.UniversalTarget')))
            sub = copy.deepcopy(next(o for o in SURF if o['m_Type'].endswith('.UniversalLitSubTarget')))
            tgt['m_AlphaClip'] = self.kind == 'lit_clip'
        else:
            e = T2['targets']['UniversalUnlitSubTarget/surf1']
            tgt, sub = copy.deepcopy(e['target']), copy.deepcopy(e['sub'])
            tgt['m_ZWriteControl'] = 0
            tgt['m_AlphaMode'] = self.alpha_mode
            tgt['m_CastShadows'] = False
        tgt['m_RenderFace'] = self.render_face
        if self.cast_shadows is not None:
            tgt['m_CastShadows'] = self.cast_shadows
        tgt['m_ObjectId'] = nid()
        sub['m_ObjectId'] = nid()
        tgt['m_ActiveSubTarget'] = {"m_Id": sub['m_ObjectId']}

        gd = copy.deepcopy(SURF[0])
        gd['m_ObjectId'] = nid()
        gd['m_Properties'] = [{"m_Id": p} for p in self.props]
        gd['m_Keywords'] = []
        gd['m_Dropdowns'] = []
        gd['m_CategoryData'] = []
        gd['m_Nodes'] = [{"m_Id": n} for n in self.nodes]
        gd['m_Edges'] = self.edges
        gd['m_GroupDatas'] = []
        gd['m_StickyNoteDatas'] = []
        gd['m_VertexContext']['m_Blocks'] = self.v
        gd['m_FragmentContext']['m_Blocks'] = self.f
        gd['m_Path'] = self.path
        gd['m_ActiveTargets'] = [{"m_Id": tgt['m_ObjectId']}]
        out = [gd] + self.objs + [tgt, sub]

        # Every edge must land on a slot that really exists on that node.
        ids = {o['m_ObjectId']: o for o in out}
        slotids = {}
        for o in out:
            if 'm_Slots' in o:
                slotids[o['m_ObjectId']] = {ids[s['m_Id']]['m_Id'] for s in o['m_Slots']}
        for e in self.edges:
            for end in ('m_OutputSlot', 'm_InputSlot'):
                n, s = e[end]['m_Node']['m_Id'], e[end]['m_SlotId']
                assert n in slotids and s in slotids[n], 'bad edge %s %s' % (n, s)

        with open(filename, 'w', encoding='utf-8', newline='\n') as fh:
            fh.write('\n\n'.join(json.dumps(o, indent=4) for o in out) + '\n')
        print('wrote %-60s nodes=%d edges=%d props=%d' % (filename, len(self.nodes), len(self.edges), len(self.props)))
