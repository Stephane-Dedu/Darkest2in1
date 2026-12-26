import UnityPy,struct
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('defaults.assets')
from collections import Counter

for o in []:
    n=o.type.name
    if n in('Font','Shader','Mesh','Material','Texture2D'):
        try: d=o.read(); print(n,o.path_id,getattr(d,'m_Name',None) or getattr(getattr(d,'m_ParsedForm',None),'m_Name',None), end='; ')
        except Exception as x: print(n,o.path_id,'?',end='; ')
print()
class R:
    def __init__(s,b): s.b=b; s.p=0
    def i(s): v=struct.unpack_from('<i',s.b,s.p)[0]; s.p+=4; return v
    def f(s): v=struct.unpack_from('<f',s.b,s.p)[0]; s.p+=4; return v
    def q(s): v=struct.unpack_from('<q',s.b,s.p)[0]; s.p+=8; return v
    def st(s): n=s.i(); v=s.b[s.p:s.p+n].decode('utf8','replace'); s.p+=n; s.p=(s.p+3)&~3; return v
    def pp(s): return (s.i(),s.q())
def style(r):
    d={'name':r.st()}
    for k in('normal','hover','active','focused','onNormal','onHover','onActive','onFocused'):
        bg=r.pp(); col=tuple(round(r.f(),3) for _ in range(4)); d[k]=(bg[1],col)
    for k in('border','margin','padding','overflow'): d[k]=[r.i() for _ in range(4)]
    d['font']=r.pp(); d['size']=r.i(); d['style']=r.i(); d['align']=r.i(); d['wrap']=r.b[r.p]; d['rich']=r.b[r.p+1]; r.p+=4; d['clip']=r.i(); d['image']=r.i(); d['offset']=(r.f(),r.f()); d['fw']=r.f(); d['fh']=r.f(); d['sw']=r.b[r.p]; d['sh']=r.b[r.p+1]; r.p+=4
    return d
for o in e.objects:
    if o.type.name=='MonoBehaviour':
        b=o.get_raw_data(); r=R(b); r.pp(); en=r.i(); sc=r.pp(); nm=r.st(); print(o.path_id,nm,len(b))
        try:
            print('font',r.pp())
            for k in('box','button','toggle','label','textField','textArea','window'):
                s=style(r); print(k,{x:s[x] for x in('name','normal','hover','active','onNormal','border','margin','padding','overflow','size','style','align','wrap','rich','clip','fw','fh','sw','sh')})
        except Exception as x: print('err',x)
