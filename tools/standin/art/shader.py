# shader.py <bundle> <shader name> [pass index] : lists the D3D11 programs of a pass with their keywords; saves them to dx/
import UnityPy,sys,struct,lz4.block,os,json
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1]); want=sys.argv[2]; pi=int(sys.argv[3]) if len(sys.argv)>3 else 0
def flat(x): return [z for y in x for z in y] if x and isinstance(x[0],list) else list(x)
for o in e.objects:
    if o.type.name!='Shader': continue
    t=o.read_typetree(); f=t['m_ParsedForm']
    if f['m_Name']!=want: continue
    blob=bytes(t['compressedBlob']); i=t['platforms'].index(4); off,cl,dl=t['offsets'][i],t['compressedLengths'][i],t['decompressedLengths'][i]
    segs=[lz4.block.decompress(blob[a:a+b],uncompressed_size=c) for a,b,c in zip(off,cl,dl)]
    n=struct.unpack_from('<i',segs[0],0)[0]; ent=[struct.unpack_from('<iii',segs[0],4+12*k) for k in range(n)]
    data=[segs[s][a:a+l] for a,l,s in ent]
    names=f['m_KeywordNames']; p=f['m_SubShaders'][0]['m_Passes'][pi]; print('entries',n,'pass',p['m_State']['m_Name'])
    nm={x[1]:x[0] for x in p['m_NameIndices']} if p['m_NameIndices'] and not isinstance(p['m_NameIndices'][0],dict) else {}
    tag=want.replace('/','_').replace(' ','_')
    for kind in('progVertex','progFragment'):
        q=p[kind]; subs=q['m_PlayerSubPrograms']; par=q['m_ParameterBlobIndices']
        for tier,(l,pl) in enumerate(zip(subs,par)):
            for s,pb in zip(l,pl):
                kw=[names[k] for k in s['m_KeywordIndices']]; d=data[s['m_BlobIndex']]; j=d.find(b'DXBC'); print(kind,tier,'blob',s['m_BlobIndex'],'param',pb,'type',s['m_GpuProgramType'],len(d),j,' '.join(kw))
                if j>=0: size=struct.unpack_from('<I',d,j+24)[0]; open(f"dx/{tag}-{pi}-{kind[4:8]}-{s['m_BlobIndex']}.dxbc",'wb').write(d[j:j+size])
                open(f"dx/{tag}-{pi}-param-{pb}.bin",'wb').write(data[pb])
        json.dump({'common':q['m_CommonParameters'],'names':p['m_NameIndices']},open(f"dx/{tag}-{pi}-{kind[4:8]}-common.json",'w'),default=str)
