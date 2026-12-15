import json, glob
dec = json.JSONDecoder()
def objects(path):
    txt = open(path, encoding='utf-8').read(); i = 0; out = []
    while i < len(txt):
        while i < len(txt) and txt[i].isspace(): i += 1
        if i >= len(txt): break
        o, j = dec.raw_decode(txt, i); out.append(o); i = j
    return out
blocks, propnodes, targets = {}, {}, {}
for f in glob.glob('Assets/_Project/Art/Shaders/**/*.shadergraph', recursive=True):
    objs = objects(f); by = {o['m_ObjectId']: o for o in objs if 'm_ObjectId' in o}
    for o in objs:
        t = o.get('m_Type', '')
        if t.endswith('.BlockNode'):
            d = o['m_SerializedDescriptor']
            if d not in blocks:
                blocks[d] = {'node': o, 'slots': [by[s['m_Id']] for s in o['m_Slots']]}
        if t.endswith('.PropertyNode'):
            prop = by.get(o['m_Property']['m_Id'])
            if prop:
                pt = prop['m_Type'].split('.')[-1]
                if pt not in propnodes:
                    propnodes[pt] = {'node': o, 'slots': [by[s['m_Id']] for s in o['m_Slots']], 'prop': prop}
        if t.endswith('.UniversalTarget'):
            sub = by.get(o['m_ActiveSubTarget']['m_Id'])
            key = (sub['m_Type'].split('.')[-1] if sub else '?') + '/surf' + str(o['m_SurfaceType'])
            targets.setdefault(key, {'target': o, 'sub': sub, 'src': f})
json.dump({'blocks': blocks, 'propnodes': propnodes, 'targets': targets}, open('Temp/sg/templates2.json', 'w'), indent=1)
print('BLOCKS:')
for d, v in sorted(blocks.items()):
    s = v['slots'][0]; print('  %-34s slot=%s id=%d out=%s' % (d, s['m_Type'].split('.')[-1], s['m_Id'], s['m_ShaderOutputName']))
print('PROPERTY NODE SLOTS:')
for pt, v in propnodes.items():
    print('  %-28s slot=%s' % (pt, v['slots'][0]['m_Type'].split('.')[-1]))
print('TARGETS:')
for k, v in targets.items():
    tg = v['target']
    print('  %-40s alphaMode=%s zwrite=%s alphaClip=%s renderFace=%s castShadows=%s src=%s' % (k, tg['m_AlphaMode'], tg['m_ZWriteControl'], tg['m_AlphaClip'], tg['m_RenderFace'], tg['m_CastShadows'], v['src']))
