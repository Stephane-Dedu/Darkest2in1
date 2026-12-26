import re,sys
pat=sys.argv[1]; lim=int(sys.argv[2]) if len(sys.argv)>2 else 40; n=0
import glob
for f in sorted(glob.glob('/home/user/dd1/localization/*.string_table.xml')):
    s=open(f,encoding='utf-8',errors='replace').read(); m=re.search(r'<language id="english">(.*?)</language>',s,re.S)
    for i,t in re.findall(r'<entry id="([^"]*)"><!\[CDATA\[(.*?)\]\]>',m.group(1) if m else '',re.S):
        if re.search(pat,i) and n<lim: print(f.split('/')[-1][:10],i,'=',t[:160].replace('\n',' ')); n+=1
