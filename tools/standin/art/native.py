# native.py <shader name> [keywords...] : turns the wanted variant of a game shader into GLSL for my stand-in; private, never leaves this machine
import sys,os,struct,json,re,subprocess,hashlib,pickle,tempfile
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from params import parse
D=os.path.dirname(os.path.abspath(__file__)); name=sys.argv[1]; kw=sorted(set(sys.argv[2:])); safe=re.sub(r'\W+','_',name)
def load():
    p=f'{D}/dx/{safe}.pkl'
    if os.path.exists(p): return pickle.load(open(p,'rb'))
    import UnityPy,lz4.block
    UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'; got=None
    for b in ('shaders_assets_all.bundle','c54ec5a455bda9e73475662a238974c8_unitybuiltinshaders.bundle','globalgamemanagers.assets','resources.assets','characters_shared_assets_all.bundle'):
        for o in UnityPy.load(f'{D}/bundles/{b}').objects:
            if o.type.name!='Shader': continue
            t=o.read_typetree(); f=t['m_ParsedForm']; blob=bytes(t['compressedBlob']); i=t['platforms'].index(4); q=lambda k: t[k][i] if isinstance(t[k][i],list) else [t[k][i]]
            segs=[lz4.block.decompress(blob[a:a+n],uncompressed_size=c) for a,n,c in zip(q('offsets'),q('compressedLengths'),q('decompressedLengths'))]; n=struct.unpack_from('<i',segs[0],0)[0]; ent=[struct.unpack_from('<iii',segs[0],4+12*k) for k in range(n)]
            r=dict(form=f,data=[segs[s][a:a+l] for a,l,s in ent]); pickle.dump(r,open(f"{D}/dx/{re.sub(r'\W+','_',f['m_Name'])}.pkl",'wb'))
            if f['m_Name']==name: got=r
    return got
R=load()
if R is None: print('no such shader',name); sys.exit(2)
F,data=R['form'],R['data']; names=F['m_KeywordNames']
def signature(d,tag):
    n=struct.unpack_from('<I',d,28)[0]
    for k in range(n):
        o=struct.unpack_from('<I',d,32+4*k)[0]
        if d[o:o+4]==tag:
            b=o+8; c=struct.unpack_from('<I',d,b)[0]; r=[]
            for j in range(c): so,idx,sv,ct,reg,mask=struct.unpack_from('<6I',d,b+8+24*j); e=d.index(b'\0',b+so); r.append((d[b+so:e].decode().upper(),idx,reg,mask&255))
            return r
    return []
def glsl(d,stage):
    with tempfile.TemporaryDirectory() as t:
        open(t+'/a','wb').write(d); subprocess.run(['vkd3d-compiler','-x','dxbc-tpf','-b','spirv-binary','-o',t+'/b',t+'/a'],check=True,stderr=subprocess.DEVNULL); s=subprocess.run(['spirv-cross','--version','450','--no-es','--relax-nan-checks',t+'/b'],check=True,capture_output=True,text=True).stdout
    size={}
    def cb(m): size[int(m[2])]=int(m[1]); return f'uniform vec4 {stage}{m[2]}[{m[1]}];'
    s=re.sub(r'layout\(binding = \d+, std140\) uniform \w+\s*\{\s*vec4 _m0\[(\d+)\];\s*\} cb(\d+)_\d+;',cb,s); s=re.sub(r'\bcb(\d+)_\d+\._m0\[',lambda m:f'{stage}{m[1]}[',s); s=re.sub(r'layout\(binding = \d+\) uniform','uniform',s); return s,size
def stage(q,c):
    want=set(kw); best=None
    for l,pl in zip(q['m_PlayerSubPrograms'],q['m_ParameterBlobIndices']):
        for s,p in zip(l,pl):
            v={names[k] for k in s['m_KeywordIndices']}; score=len(v&want)-16*len(v-want)
            if best is None or score>best[0]: best=(score,s,p,v)
    if best is None: return None
    _,s,p,v=best; d=data[s['m_BlobIndex']]; j=d.find(b'DXBC'); d=d[j:j+struct.unpack_from('<I',d,j+24)[0]]; src,size=glsl(d,c); inv={x[1]:x[0] for x in PASS['m_NameIndices']}; com=q['m_CommonParameters']; slot={}; bufs={}; tex=[]; buf=[]
    def add(cbn,cbsize,ps): bufs.setdefault(cbn,[]).extend(ps)
    for b in com['m_ConstantBuffers']: add(inv[b['m_NameIndex']],b['m_Size'],[dict(name=inv[x['m_NameIndex']],offset=x['m_Index'],rows=1,cols=x['m_Dim'],matrix=0,array=x['m_ArraySize'],type=x['m_Type']) for x in b['m_VectorParams']]+[dict(name=inv[x['m_NameIndex']],offset=x['m_Index'],rows=x['m_RowCount'],cols=4,matrix=1,array=x['m_ArraySize'],type=x['m_Type']) for x in b['m_MatrixParams']])
    for b in com['m_ConstantBufferBindings']: slot[inv[b['m_NameIndex']]]=b['m_Index']
    for x in com['m_TextureParams']: tex.append([inv[x['m_NameIndex']],x['m_Index'],x['m_Dim']])
    for x in com['m_BufferParams']: buf.append([inv[x['m_NameIndex']],x['m_Index']])
    if p>=0:
        _,cbs,res,left=parse(data[p])
        for b in cbs: add(b['name'],b['size'],b['params'])
        for n,t,i,x in res:
            if t==1: slot[n]=i
            elif t==0: tex.append([n,i,x&255 if x>=0 else 2])
            elif t==2: buf.append([n,i])
    lost=[n for n in bufs if n and n not in slot]; free=[k for k in size if k not in slot.values()]
    if len(lost)==len(free)==1: slot[lost[0]]=free[0]  # a block whose binding the file leaves out
    return dict(keywords=sorted(v),src=src,sizes={str(k):n for k,n in size.items()},buffers=[dict(name=n,slot=slot.get(n,-1),params=ps) for n,ps in bufs.items() if n],textures=tex,structured=buf,inputs=signature(d,b'ISGN'),outputs=signature(d,b'OSGN'))
out=dict(name=name,keywords=kw,passes=[],props=[dict(name=x['m_Name'],type=x['m_Type'],flags=x['m_Flags'],value=[x[f'm_DefValue_{i}_'] if f'm_DefValue_{i}_' in x else x.get('m_DefValue[%d]'%i,0) for i in range(4)],tex=x['m_DefTexture']['m_DefaultName']) for x in F['m_PropInfo']['m_Props']])
for PASS in F['m_SubShaders'][0]['m_Passes']:
    st=PASS['m_State']; tags={x[0].upper():x[1] for x in st['m_Tags']['tags']}; lm=tags.get('LIGHTMODE','')
    if lm not in('','UniversalForward','UniversalForwardOnly','SRPDefaultUnlit') and not (len(sys.argv)>2 and lm in kw): continue
    if PASS['progVertex']['m_PlayerSubPrograms']==[]: continue
    val=lambda x:[x['val'],x['name']]
    try: v,f=stage(PASS['progVertex'],'V'),stage(PASS['progFragment'],'F')
    except subprocess.CalledProcessError as e: print('not turned:',st['m_Name'],lm,e.cmd[0]); continue
    if v is None or f is None: continue
    b=st['rtBlend0']; out['passes'].append(dict(name=st['m_Name'],light=lm,queue=tags.get('QUEUE'),state=dict(src=val(b['srcBlend']),dst=val(b['destBlend']),srcA=val(b['srcBlendAlpha']),dstA=val(b['destBlendAlpha']),op=val(b['blendOp']),mask=val(b['colMask']),ztest=val(st['zTest']),zwrite=val(st['zWrite']),cull=val(st['culling']),offsetFactor=val(st['offsetFactor']),offsetUnits=val(st['offsetUnits'])),vertex=v,fragment=f))
key=hashlib.md5((name+'|'+' '.join(kw)).encode()).hexdigest()[:16]; os.makedirs(D+'/glsl',exist_ok=True); json.dump(out,open(f'{D}/glsl/{key}.json','w')); print(key,[(p['name'],p['light'],p['vertex']['keywords'],p['fragment']['keywords']) for p in out['passes']])
