import sys,glob,re,collections
base='/home/user/dd2/Darkest Dungeon II_Data/StreamingAssets/'
text={}
for l in open(base+'Localization/Sources/subtitles.txt',encoding='utf-8-sig',errors='replace'):
    if '=' in l:
        k,v=l.rstrip('\r\n').split('=',1); text[k]=v
kinds=sys.argv[1]; most=int(sys.argv[2]) if len(sys.argv)>2 else 60
n=0
for f in sorted(glob.glob(base+'Excel/narration_entry_*.csv')):
    cur=None
    for l in open(f,encoding='utf-8-sig',errors='replace'):
        p=[x.strip() for x in l.rstrip('\r\n').split(',')]
        if p[0]=='element_start': cur={'id':p[1]}
        elif p[0]=='element_end' and cur:
            if re.fullmatch(kinds,cur.get('m_type','')):
                key=cur.get('m_audioEventId','')
                base_key=re.sub(r'[^a-z0-9]+','_',key.replace('event:/','').lower()).strip('_')
                said=[text.get(base_key+'_'+str(i)) for i in range(8)]
                said=' // '.join(s for s in said if s)
                print(cur['m_type'],'|',cur['id'],'|',{k:v for k,v in cur.items() if k not in('id','m_type','m_audioEventId')},'|',key,'|',said[:150])
                n+=1
                if n>=most: sys.exit()
            cur=None
        elif cur is not None and len(p)>1 and p[0]: cur[p[0]]=','.join(x for x in p[1:] if x)
