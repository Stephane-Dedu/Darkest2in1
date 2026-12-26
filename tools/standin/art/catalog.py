import json,base64,struct,pickle,sys
c=json.load(open('/home/user/dd2/Darkest Dungeon II_Data/StreamingAssets/aa/catalog.json'))
kd=base64.b64decode(c['m_KeyDataString']); bd=base64.b64decode(c['m_BucketDataString']); ed=base64.b64decode(c['m_EntryDataString'])
def obj(o):
    t=kd[o]; o+=1
    if t==0: n=struct.unpack_from('<i',kd,o)[0]; return kd[o+4:o+4+n].decode('ascii')
    if t==1: n=struct.unpack_from('<i',kd,o)[0]; return kd[o+4:o+4+n].decode('utf-16-le')
    if t==4: return struct.unpack_from('<i',kd,o)[0]
    return ('t',t)
n=struct.unpack_from('<i',bd,0)[0]; p=4; keys=[];buckets=[]
for _ in range(n):
    off,cnt=struct.unpack_from('<ii',bd,p); p+=8; e=struct.unpack_from('<%di'%cnt,bd,p); p+=4*cnt; keys.append(obj(off)); buckets.append(e)
m=struct.unpack_from('<i',ed,0)[0]; ents=[struct.unpack_from('<7i',ed,4+28*i) for i in range(m)]
pre=c.get('m_InternalIdPrefixes') or []; ids=c['m_InternalIds']; types=[t['m_ClassName'] for t in c['m_resourceTypes']]
out={}   # path -> [(type, main bundle, all bundles)]
def bundles(dep):
    if dep<0: return []
    return [ids[ents[e][0]].split('\\',1)[-1].split('RuntimePath}')[-1].strip('\\/') for e in buckets[dep]]
memo={}
for e in ents:
    path=ids[e[0]]
    if path.endswith('.bundle'): continue
    b=memo.setdefault(e[2],bundles(e[2])); out.setdefault(path,[]).append((types[e[6]],b))
pickle.dump(out,open('catalog.pkl','wb')); print(len(keys),'keys',len(ents),'entries',len(out),'paths')
