import UnityPy,sys,zlib
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1]); want=sys.argv[2]; objs={o.path_id:o for o in e.objects}
names={}
for o in e.objects:
    if o.type.name=='Avatar':
        for k,v in o.read_typetree()['m_TOS']: names[k]=v
for o in e.objects:
    if o.type.name=='AnimationClip':
        t=o.read_typetree()
        if want not in t['m_Name']: continue
        b=t['m_ClipBindingConstant']['genericBindings']; m=t['m_MuscleClip']; c=m['m_Clip']['data'] if 'data' in m['m_Clip'] else m['m_Clip']
        print(t['m_Name'],'streamed',c['m_StreamedClip']['curveCount'],'dense',c['m_DenseClip']['m_CurveCount'],'const',len(c['m_ConstantClip']['data']),'idx',len(m['m_IndexArray']),[x for x in m['m_IndexArray'] if x!=-1][:10])
        at=0
        from collections import Counter
        print(Counter((x['typeID'],x['attribute'],x['customType'],x['isPPtrCurve']) for x in b).most_common(12))
        for x in b:
            n=(4 if x['attribute']==2 else 3) if x['typeID']==4 else 1
            if x['typeID']==4 and names.get(x['path'],'?').count('/')<=2: print('  curve',at,names.get(x['path']),x['attribute'],x['customType'])
            at+=n
        break
