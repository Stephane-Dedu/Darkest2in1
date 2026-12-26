# prints a UI prefab's rectangles on a 1920x1080 page (top-left origin); rows below a height only
import sys
sys.path.insert(0,'/home/user/look/fight')
import UnityPy
from tree import load,scripts
def run(f,roots=None,depth=7,low=0,high=1080):
    env=load(f); S=scripts(); byid={o.path_id:o for o in env.objects}
    tr={o.path_id:o.read_typetree() for o in env.objects if o.type.name in('Transform','RectTransform')}
    go={o.path_id:o.read_typetree() for o in env.objects if o.type.name=='GameObject'}
    def comps(g):
        r=[]
        for c in g['m_Component']:
            o=byid.get(c['component']['m_PathID'])
            if o is None or o.type.name in('Transform','RectTransform','CanvasRenderer'): continue
            if o.type.name=='MonoBehaviour':
                try: r.append(S.get(o.parse_monobehaviour_head().m_Script.path_id,'mono?'))
                except Exception: r.append('mono')
            else: r.append(o.type.name)
        return r
    def walk(p,d,parent):
        t=tr[p]; g=go.get(t['m_GameObject']['m_PathID']); n=g['m_Name']
        x0,y0,w,h=parent
        if 'm_AnchorMin' in t:
            a,b,s,q,v=t['m_AnchorMin'],t['m_AnchorMax'],t['m_SizeDelta'],t['m_AnchoredPosition'],t['m_Pivot']
            W=(b['x']-a['x'])*w+s['x']; H=(b['y']-a['y'])*h+s['y']
            ax=x0+(a['x']+(b['x']-a['x'])*v['x'])*w+q['x']; ay=y0+(a['y']+(b['y']-a['y'])*v['y'])*h+q['y']
            sc=t['m_LocalScale']; W*=sc['x']; H*=sc['y']
            r=(ax-v['x']*W,ay-v['y']*H,W,H)
        else: r=parent
        top=1080-(r[1]+r[3]); bottom=1080-r[1]
        if d<=depth and bottom>=low and top<=high: print('  '*d+f"{n}{'' if g['m_IsActive'] else ' (off)'} [{r[0]:.0f},{top:.0f} {r[2]:.0f}x{r[3]:.0f}] {' '.join(comps(g))}"[:230])
        for c in t['m_Children']:
            if c['m_PathID'] in tr: walk(c['m_PathID'],d+1,r)
    for p,t in tr.items():
        if t['m_Father']['m_PathID']==0:
            n=go[t['m_GameObject']['m_PathID']]['m_Name']
            if roots is None: print('ROOT',n)
            elif roots in n: walk(p,0,(0,0,1920,1080))
if __name__=='__main__':
    a=sys.argv; run(a[1],a[2] if len(a)>2 else None,int(a[3]) if len(a)>3 else 7,float(a[4]) if len(a)>4 else 0)
