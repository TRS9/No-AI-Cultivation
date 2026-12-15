import json, glob, os, collections
dec = json.JSONDecoder()
def objects(path):
    txt = open(path, encoding='utf-8').read(); i = 0; out = []
    while i < len(txt):
        while i < len(txt) and txt[i].isspace(): i += 1
        if i >= len(txt): break
        o, j = dec.raw_decode(txt, i); out.append(o); i = j
    return out
lib = {}
files = glob.glob('Assets/_Project/Art/Shaders/**/*.shadergraph', recursive=True)
for f in files:
    objs = objects(f); by = {o['m_ObjectId']: o for o in objs if 'm_ObjectId' in o}
    for o in objs:
        t = o.get('m_Type', '')
        if 'm_Slots' in o and t not in lib:
            slots = [by[s['m_Id']] for s in o['m_Slots'] if s['m_Id'] in by]
            lib[t] = {'node': o, 'slots': slots, 'src': f}
        elif t.startswith('UnityEditor.ShaderGraph.Internal.') and t not in lib:
            lib[t] = {'node': o, 'slots': [], 'src': f}
        elif ('UniversalTarget' in t or 'SubTarget' in t) and t not in lib:
            lib[t] = {'node': o, 'slots': [], 'src': f}
json.dump(lib, open('Temp/sg/templates.json', 'w'), indent=1)
for t in sorted(lib):
    short = t.split('.')[-1]
    sig = ', '.join('%d:%s(%s,%s)' % (s['m_Id'], s['m_DisplayName'], s['m_Type'].split('.')[-1].replace('MaterialSlot',''), 'in' if s['m_SlotType']==0 else 'out') for s in lib[t]['slots'])
    extra = ''
    if short == 'BlockNode': extra = ' desc=' + lib[t]['node'].get('m_SerializedDescriptor','')
    print('%-32s %s%s' % (short, sig, extra))
