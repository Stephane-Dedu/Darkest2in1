import UnityPy,sys,json,zlib
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/hero_highwayman_assets_basegame.bundle')
art=None
for o in e.objects:
    if o.type.name in('AnimatorController','AnimatorOverrideController'):
        t=o.read_typetree(); print(o.type.name,t['m_Name'],list(t.keys()))
        if 'm_TOS' in t:
            tos=dict(t['m_TOS']); c=t['m_Controller']; sm=c['m_StateMachineArray']
            for i,s in enumerate(sm):
                d=s['data']; print(' machine',i,'default',d['m_DefaultState'],'states',len(d['m_StateConstantArray']))
                for st in d['m_StateConstantArray'][:60]:
                    x=st['data']; bt=x['m_BlendTreeConstantArray']; cl=[n['data']['m_ClipID'] for b in bt for n in b['data']['m_NodeArray']]
                    print('   ',tos.get(x['m_NameID']),cl,'loop',x['m_Loop'],'speed',x['m_Speed'],end=';')
                print()
        else: print(t['m_Controller'],len(t['m_Clips']))
n=0
for o in e.objects:
    if o.type.name=='AnimationClip':
        t=o.read_typetree(); 
        if 'idle' in t['m_Name'].lower() and n<6:
            n+=1; m=t['m_MuscleClip']; c=m['m_Clip']['data']; print(t['m_Name'],'legacy',t['m_Legacy'],'rate',t['m_SampleRate'],'stop',m['m_StopTime'],'loop',m['m_LoopTime'],'streamed',c['m_StreamedClip']['curveCount'],len(c['m_StreamedClip']['data']),'dense',c['m_DenseClip']['m_CurveCount'],c['m_DenseClip']['m_FrameCount'],'const',len(c['m_ConstantClip']['data']),'bind',len(t['m_ClipBindingConstant']['genericBindings']),t['m_ClipBindingConstant']['genericBindings'][:2])
