import UnityPy,sys,json
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/hero_highwayman_assets_basegame.bundle')
for k,v in e.container.items():
    if k.endswith('data/highwayman.asset') or k.endswith('mat_highwayman.mat') or k.endswith('hwm_wicked_slice.asset') or k.endswith('MaterialPropertySettings_pal_highwayman_rogue.asset'):
        try:
            t=v.read_typetree() if hasattr(v,'read_typetree') else v.deref().read_typetree()
            print(k,v.type.name,json.dumps(t,default=str)[:2600]); print()
        except Exception as x: print(k,'ERR',repr(x)[:300])
