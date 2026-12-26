import sys,struct,re
import UnityPy
env=UnityPy.load(sys.argv[1])
names={}
raw={}
for o in env.objects:
    if o.type.name=='MonoBehaviour':
        d=o.get_raw_data(); 
        # m_GameObject PPtr(12) m_Enabled(4) m_Script PPtr(12) name
        try:
            n=struct.unpack_from('<i',d,28)[0]
            nm=d[32:32+n].decode() if 0<=n<200 else '?'
        except Exception: nm='?'
        fid,pid=struct.unpack_from('<iq',d,16)
        names[o.path_id]=(nm,pid,d)
scripts={}
for o in env.objects:
    if o.type.name=='MonoScript':
        t=o.read_typetree(); scripts[o.path_id]=t['m_ClassName']
for k,(nm,pid,d) in names.items():
    if re.search('Renderer$|Renderer\\b',nm):
        # find pptrs to other monobehaviours in this file
        out=[]
        for off in range(32,len(d)-12,4):
            f,p=struct.unpack_from('<iq',d,off)
            if f==0 and p in names and p!=k: out.append(names[p][0]+('' if struct.unpack_from('<i',names[p][2],12)[0] else ' off'))
        print(nm,'|',scripts.get(pid,pid),'|',out)
