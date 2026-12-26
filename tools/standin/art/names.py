import UnityPy,sys,collections
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load(sys.argv[1]); s=collections.OrderedDict()
for k,v in e.container.items(): s.setdefault((k,v.type.name),0); s[(k,v.type.name)]+=1
skip=sys.argv[2:] 
for (k,t),n in s.items():
    if not any(x in k for x in skip): print(t,k.replace('Assets/Data/Characters/Heroes/',''),n if n>1 else '')
