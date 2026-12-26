import UnityPy,sys,glob,os
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
for f in sorted(glob.glob('bundles/hero_*_assets_basegame.bundle')):
    e=UnityPy.load(f); objs={o.path_id:o for o in e.objects}
    out=[]
    for o in e.objects:
        if o.type.name!='SkinnedMeshRenderer': continue
        t=o.read_typetree(); g=objs[t['m_GameObject']['m_PathID']].read_typetree(); n=g['m_Name']
        # climb to the top
        tr=[objs[c['component']['m_PathID']] for c in g['m_Component'] if objs[c['component']['m_PathID']].type.name=='Transform'][0].read_typetree()
        while tr['m_Father']['m_PathID']: tr=objs[tr['m_Father']['m_PathID']].read_typetree()
        top=objs[tr['m_GameObject']['m_PathID']].read_typetree()['m_Name']
        if top.endswith('_art_prefab') and 'wpn' not in top and 'wpn' not in n: out.append((top,n,t['m_UpdateWhenOffscreen']))
    print(os.path.basename(f)[:28],out[:4])
