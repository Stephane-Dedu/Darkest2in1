import UnityPy,sys
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1]); objs={o.path_id:o for o in e.objects}; want=sys.argv[2]
def path(t):
    n=[]
    while True:
        n.append(objs[t['m_GameObject']['m_PathID']].read_typetree()['m_Name']); f=t['m_Father']['m_PathID']
        if f==0: break
        t=objs[f].read_typetree()
    return '/'.join(reversed(n))
k=0
for o in e.objects:
    if o.type.name=='SkinnedMeshRenderer':
        t=o.read_typetree(); g=objs[t['m_GameObject']['m_PathID']].read_typetree()['m_Name']
        if want not in g: continue
        r=objs[t['m_RootBone']['m_PathID']].read_typetree(); print(g,'root',path(r),'rot',{a:round(b,3) for a,b in r['m_LocalRotation'].items()},'pos',{a:round(b,3) for a,b in r['m_LocalPosition'].items()},'dirty',t['m_DirtyAABB'],'offscreen',t['m_UpdateWhenOffscreen'],{a:{x:round(y,1) for x,y in b.items()} for a,b in t['m_AABB'].items()}); k+=1
        if k>3: break
