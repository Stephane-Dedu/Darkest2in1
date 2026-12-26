import sys,UnityPy,json
def find(d,path=''):
    if isinstance(d,dict):
        if 'm_ShadowColor' in d or 'm_ambientColor' in d: yield path,d
        for k,v in d.items(): yield from find(v,path+'/'+k)
    elif isinstance(d,list):
        for i,v in enumerate(d[:50]): yield from find(v,path+f'[{i}]')
def short(v):
    if isinstance(v,dict) and 'r' in v: return '(%.3f %.3f %.3f)'%(v['r'],v['g'],v['b'])
    if isinstance(v,(dict,list)): return '..'
    return v
for f in sys.argv[1:]:
    env=UnityPy.load(f); print('==',f.split('/')[-1])
    for o in env.objects:
        if o.type.name=='RenderSettings':
            t=o.read_typetree(); print('  RenderSettings mode',t['m_AmbientMode'],'int',t['m_AmbientIntensity'],'sky',short(t['m_AmbientSkyColor']),'probe' , [k for k in t if 'robe' in k], 'keys', [k for k in t][:30] if '-k' in sys.argv else '')
        if o.type.name!='MonoBehaviour': continue
        try: t=o.read_typetree()
        except Exception as e: continue
        for p,d in find(t): print('  ',(t.get('m_Name') or '?')[:50],p,{k:short(v) for k,v in d.items() if short(v)!='..'})
