import UnityPy,sys
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1]); want=sys.argv[2]
for o in e.objects:
    if o.type.name=='Shader':
        t=o.read_typetree(); f=t['m_ParsedForm']
        if want not in f['m_Name']: 
            if want=='?': print(o.path_id,f['m_Name'])
            continue
        print(o.path_id,f['m_Name'],'platforms',t['platforms'],'blob',len(t['compressedBlob']))
        for s in f['m_SubShaders']:
            for p in s['m_Passes']:
                st=p['m_State']; print('  pass',st['m_Name'],{x['first']if isinstance(x,dict) else x[0]:(x['second'] if isinstance(x,dict) else x[1]) for x in st['m_Tags']['tags']} if st['m_Tags']['tags'] else '', 'keys',list(p.keys())[:0])
                for k in('progVertex','progFragment'):
                    q=p[k]; print('    ',k,{a:(len(b) if hasattr(b,'__len__') else b) for a,b in q.items()})
