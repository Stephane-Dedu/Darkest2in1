# lists the scene's game objects with their transforms and components
import UnityPy,sys,re
A='/mnt/user-data/uploads/game/Darkest Dungeon II_Data/StreamingAssets/aa/'
def load(f): return UnityPy.load(A+f)
def scripts():
    env=UnityPy.load('/home/user/sim/art/bundles/c54ec5a455bda9e73475662a238974c8_monoscripts.bundle'); d={}
    for o in env.objects:
        if o.type.name=='MonoScript':
            t=o.read_typetree(); d[o.path_id]=t['m_ClassName']
    return d
def tree(f,depth=6,pat=None):
    env=load(f); S=scripts(); byid={}
    for o in env.objects: byid[o.path_id]=o
    names={}; tr={}
    for o in env.objects:
        if o.type.name in('Transform','RectTransform'): tr[o.path_id]=o.read_typetree()
    go={}
    for o in env.objects:
        if o.type.name=='GameObject': go[o.path_id]=o.read_typetree()
    def comps(g):
        r=[]
        for c in g['m_Component']:
            o=byid.get(c['component']['m_PathID'])
            if o is None: r.append('?'); continue
            if o.type.name in('Transform','RectTransform'): continue
            if o.type.name=='MonoBehaviour':
                h=o.parse_monobehaviour_head() if hasattr(o,'parse_monobehaviour_head') else None
                sid=h.m_Script.path_id if h else 0
                r.append(S.get(sid,'mono?'))
            else: r.append(o.type.name)
        return r
    out=[]
    def walk(p,d):
        t=tr[p]; g=go.get(t['m_GameObject']['m_PathID'])
        q=t['m_LocalPosition']; s=t['m_LocalScale']; e=t['m_LocalRotation']
        line='  '*d+f"{g['m_Name']} act={g['m_IsActive']} L{g['m_Layer']} p=({q['x']:.2f},{q['y']:.2f},{q['z']:.2f}) q=({e['x']:.3f},{e['y']:.3f},{e['z']:.3f},{e['w']:.3f}) s=({s['x']:.2f},{s['y']:.2f},{s['z']:.2f}) {comps(g)}"
        out.append((d,line))
        for c in t['m_Children']:
            if c['m_PathID'] in tr: walk(c['m_PathID'],d+1)
    for p,t in tr.items():
        if t['m_Father']['m_PathID']==0: walk(p,0)
    for d,l in out:
        if d<=depth and (pat is None or re.search(pat,l,re.I)): print(l[:260])
if __name__=='__main__': tree(sys.argv[1],int(sys.argv[2]),sys.argv[3] if len(sys.argv)>3 else None)
