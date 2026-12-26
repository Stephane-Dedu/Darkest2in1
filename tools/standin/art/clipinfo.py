import UnityPy,sys
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1]); want=sys.argv[2]
for o in e.objects:
    if o.type.name=='AnimationClip':
        t=o.read_typetree()
        if want not in t['m_Name']: continue
        m=t['m_MuscleClip']; b=t['m_ClipBindingConstant']['genericBindings']; print(t['m_Name'],'bindings',len(b),'hasGenericRoot',t.get('m_HasGenericRootTransform'),'hasMotionFloat',t.get('m_HasMotionFloatCurves'),{k:(v if not isinstance(v,(list,dict)) else '..') for k,v in m.items()})
        for x in b[:12]: print('   ',x['path'],x['attribute'],x['typeID'],x['customType'])
        print('  start',m['m_StartX']); break
