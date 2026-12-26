import UnityPy,sys
from PIL import Image
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/hero_highwayman_assets_basegame.bundle')
objs={o.path_id:o for o in e.objects}
n=0
for o in e.objects:
    if o.type.name=='Material':
        t=o.read_typetree()
        if 'wpn' in t['m_Name'] or 'vfx' in t['m_Name']: continue
        p=dict(t['m_SavedProperties']['m_TexEnvs'])
        print(t['m_Name'],t.get('m_ValidKeywords'),{k:v['m_Texture']['m_PathID']!=0 for k,v in p.items() if v['m_Texture']['m_PathID']})
        if n<1 and '_Base' in p:
            ims=[]
            for k in('_Base','_Ink'):
                q=objs[p[k]['m_Texture']['m_PathID']].read(); im=q.image; print(k,q.m_Name,im.size,im.mode,q.m_TextureFormat,q.m_ColorSpace); im=im.resize((900,900)); ims.append(im.convert('RGB'))
                if im.mode=='RGBA': ims.append(im.getchannel('A').convert('RGB'))
            o2=Image.new('RGB',(900*len(ims),900)); [o2.paste(i,(900*k,0)) for k,i in enumerate(ims)]; o2.save('/tmp/tex.jpg',quality=85); n+=1
