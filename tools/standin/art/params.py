import struct
def parse(b):
    p=[0]
    def i(): v=struct.unpack_from('<i',b,p[0])[0]; p[0]+=4; return v
    def s(): n=i(); v=b[p[0]:p[0]+n].decode(); p[0]+=(n+3)&~3; return v
    ver=i(); n=i(); cbs=[]
    for _ in range(n):
        name=s(); size=i(); c=i(); ps=[]
        for _ in range(c): q=s(); t,r,co,m,a,o=i(),i(),i(),i(),i(),i(); ps.append(dict(name=q,type=t,rows=r,cols=co,matrix=m,array=a,offset=o))
        st=i(); structs=[]
        for _ in range(st):
            q=s(); idx,arr,size2,c2=i(),i(),i(),i(); mem=[]
            for _ in range(c2): r=s(); t,rr,co,m,a,o=i(),i(),i(),i(),i(),i(); mem.append(dict(name=r,type=t,rows=rr,cols=co,matrix=m,array=a,offset=o))
            structs.append(dict(name=q,index=idx,array=arr,size=size2,members=mem))
        cbs.append(dict(name=name,size=size,params=ps,structs=structs))
    n=i(); res=[]
    for _ in range(n): q=s(); t=i(); res.append((q,t,i(),i()))
    return ver,cbs,res,len(b)-p[0]
if __name__=='__main__':
    import sys
    v,c,r,left=parse(open(sys.argv[1],'rb').read()); print(v,'left',left)
    for x in c: print(x['name'],x['size'],' '.join(f"{q['name']}:{q['type']}/{q['rows']}x{q['cols']}{'M' if q['matrix'] else ''}[{q['array']}]@{q['offset']//16}.{q['offset']%16//4}" for q in x['params'])[:1500], x['structs'])
    print(r)
