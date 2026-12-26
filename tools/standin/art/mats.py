import UnityPy,sys,json
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1])
for o in e.objects:
    if o.type.name=='Material':
        t=o.read_typetree(); p=t['m_SavedProperties']
        print('##',t['m_Name'],'shader',t['m_Shader'],'queue',t['m_CustomRenderQueue'],'kw',t.get('m_ValidKeywords'))
        print('  tex',{k:(v['m_Texture']['m_PathID']!=0) for k,v in p['m_TexEnvs'] if v['m_Texture']['m_PathID']!=0})
        print('  f',{k:round(v,3) for k,v in p['m_Floats']})
        print('  c',{k:tuple(round(x,3) for x in v.values()) for k,v in p['m_Colors']})
