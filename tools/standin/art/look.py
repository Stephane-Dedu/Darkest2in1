import UnityPy,sys,collections
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load(sys.argv[1]); c=collections.Counter(o.type.name for o in e.objects); print(c)
cont=e.container; l=list(cont.items()); print(len(l),'named');
for k,v in l:
    if len(sys.argv)<3 or sys.argv[2].lower() in k.lower() or sys.argv[2]==v.type.name: print(v.type.name,k)
