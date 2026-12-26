import UnityPy,sys
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.0f1'
e=UnityPy.load('bundles/'+sys.argv[1])
for o in e.objects:
    if o.type.name=='Avatar':
        t=o.read_typetree(); a=t['m_Avatar']; tos=dict(t['m_TOS']); sk=a['m_AvatarSkeleton']['data'] if 'data' in a['m_AvatarSkeleton'] else a['m_AvatarSkeleton']
        i=a['m_RootMotionBoneIndex']; ids=sk['m_ID']; print(t['m_Name'],'root index',i,'path',tos.get(ids[i]) if 0<=i<len(ids) else None,'X',a['m_RootMotionBoneX']); rs=a['m_RootMotionSkeleton']; rs=rs.get('data',rs); print('  root skeleton',[tos.get(x) for x in rs['m_ID']][:8],len(rs['m_ID']), 'bones',len(ids)); 
        dp=a['m_DefaultPose']; dp=dp.get('data',dp); print('  default pose of it',dp['m_X'][i] if 0<=i<len(dp['m_X']) else None)
