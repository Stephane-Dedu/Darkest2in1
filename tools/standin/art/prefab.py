import UnityPy,sys
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
f,want=sys.argv[1],sys.argv[2]
e=UnityPy.load('bundles/'+f)
for o in e.objects:
    if o.type.name=='AssetBundle':
        t=o.read_typetree()
        for k,v in t['m_Container']:
            if want in k: print(k,v['asset'])
            if k.endswith(want):
                pid=v['asset']['m_PathID']
objs={o.path_id:o for o in e.objects}
def go(pid,d):
    g=objs[pid].read_typetree(); cs=[c['component']['m_PathID'] for c in g['m_Component']]; tr=None; names=[]
    for c in cs:
        if c not in objs: names.append('ext'); continue
        o=objs[c]; n=o.type.name
        if n in('Transform','RectTransform'): tr=o.read_typetree()
        elif n=='MonoBehaviour':
            t=o.read_typetree(); names.append('Mono:'+str([k for k in t.keys() if not k.startswith('m_')or k in()][:6])+','.join(list(t.keys())[4:9]))
        elif n in('SkinnedMeshRenderer','MeshRenderer'):
            t=o.read_typetree(); names.append(n+' en='+str(t['m_Enabled'])+' mats='+str(len(t['m_Materials'])))
        else: names.append(n)
    p,r,s=tr['m_LocalPosition'],tr['m_LocalRotation'],tr['m_LocalScale']
    if d<3 or names: print(' '*d*2+g['m_Name'],'on' if g['m_IsActive'] else 'OFF','L',g['m_Layer'],'p(%.2f %.2f %.2f)'%(p['x'],p['y'],p['z']),'r(%.2f %.2f %.2f %.2f)'%(r['x'],r['y'],r['z'],r['w']),'s(%.2f %.2f %.2f)'%(s['x'],s['y'],s['z']),names)
    for k in tr['m_Children']: go(objs[k['m_PathID']].read_typetree()['m_GameObject']['m_PathID'],d+1)
go(pid,0)
