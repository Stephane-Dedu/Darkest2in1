import sys,UnityPy
env=UnityPy.load(sys.argv[1])
names={}; go={}
def path(tr):
    out=[]
    while tr:
        g=tr['m_GameObject']['m_PathID']; out.append(go.get(g,{}).get('m_Name','?')); f=tr['m_Father']['m_PathID']; tr=trs.get(f)
    return '/'.join(reversed(out))
trs={}; own={}
objs=list(env.objects)
for o in objs:
    if o.type.name=='GameObject': go[o.path_id]=o.read_typetree()
    elif o.type.name in('Transform','RectTransform'):
        t=o.read_typetree(); trs[o.path_id]=t; own[t['m_GameObject']['m_PathID']]=t
for o in objs:
    n=o.type.name
    if n=='Light':
        t=o.read_typetree(); g=t['m_GameObject']['m_PathID']; c=t['m_Color']; tr=own.get(g)
        p=tr['m_LocalPosition'] if tr else None
        print('LIGHT',path(tr) if tr else '?', 'on' if t['m_Enabled'] and go[g]['m_IsActive'] else 'off','type',t['m_Type'],'col %.2f %.2f %.2f'%(c['r'],c['g'],c['b']),'int %.2f range %.1f spot %.0f'%(t['m_Intensity'],t['m_Range'],t['m_SpotAngle']),'mask %x'%(t['m_CullingMask']['m_Bits']&0xffffffff), 'shadow',t['m_Shadows']['m_Type'],'pos',{k:round(v,1) for k,v in p.items()} if p else None)
    elif n=='RenderSettings':
        t=o.read_typetree(); print('RS',{k:v for k,v in t.items() if 'mbient' in k or 'Fog' in k})
