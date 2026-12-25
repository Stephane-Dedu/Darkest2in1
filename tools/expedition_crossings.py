"""Private, texture-exact native DD2 roads for the expedition camera.

Use an existing local dd2-native-kit and a fresh private destination on
the same volume. No artwork is resampled or generated. The scene exporter
retains original UVs and material tints. Do not edit the linked images.
"""
from pathlib import Path
import math
import os
import json
import argparse
import numpy as np
from export_expedition_3d import Source, Stage, digest

ROADS = {
    'city': 'road_city_straight_large_01',
    'farm': 'road_farm_bridge_01',
    'forest': 'road_forest_brambles_straight_large_01',
    'coast': 'road_coast_4way'
}


def entry(stage, source, region):
    # The side-on view looks down the mouth of a road at each connected exit.
    # Never use the enclosed passage or the painted gate on an outdoor tile.
    road = {'city': 'road_city_straight_single',
            'farm': 'road_farm_crops_straight_single',
            'forest': 'road_forest_brambles_straight_single',
            'coast': 'road_coast_straight_single_03'}[region]
    stage.add(source.geometry('roads/'+road), scale=.385, offset=(0, .079, 1.48))
    def flank(asset, x, scale, y, z, only=()):
        pieces=source.geometry(asset, only=only)
        stage.add(pieces, scale=scale, offset=(x,y,z), center=True)
    if region=='city':
        flank('exp/city_ruins_01', -1.99, .66, -.03, .15)
        flank('exp/city_ruins_03', 2.11, .46, -.02, .44)
    elif region=='farm':
        flank('roads/farm_tile_05', -1.81, .39, -.02, -.27)
        flank('roads/farm_tile_06', 1.98, .44, -.02, -.27)
    elif region=='forest':
        flank('roads/forest_tile_06', -1.94, .221, -.18, -.35)
        flank('roads/forest_tile_05', 1.77, .163, -.06, -.24)


    lamp(stage,source,-1.34,.0,-.045,1.32)

# Only light and extinction use vertex alpha. All visible surfaces carry
# the unmodified prefab materials. The renderer reads coverage from UV.x.
def veil(stage,layer,rgb,opacity):
    def polygon(points,faces,strength):
        uv=np.array([(v,0) for v in strength],float)
        stage.add([(np.array(points),uv,np.array(faces),(None,tuple(c/255 for c in rgb),(layer,opacity)))])
    return polygon


def distance(stage,region):
    # World-space atmospheric perspective. Back-lit silhouettes at every depth.
    hot,low={
        'city':((236,89,36),(133,47,37)),
        'farm':((221,177,76),(163,101,44)),
        'forest':((117,169,172),(38,89,92)),
        'coast':((120,185,173),(47,107,114))
    }[region]
    for z,col,k in [(47,hot,.48),(34,low,.33),(24,hot,.245),(17,low,.16)]:
        sheet=veil(stage,'Mist',col,k)
        yy=[-11,-3.3,1.3,6,16,43]
        vv=[.03,.21,1,.86,.54,.27]
        pts=[(x,y,z) for y in yy for x in (-89,89)]
        sheet(pts,[(i,i+1,i+3) if j==0 else (i,i+3,i+2) for i in range(0,10,2) for j in (0,1)],
              [v for v in vv for _ in range(2)])


def lamp(stage,source,x,y,z,size):
    stage.add(source.geometry('exp/common_prop_lamppost'),scale=size,offset=(x,y,z))
    for radius,colour,alpha in ((1.38,(255,115,22),.55),(.68,(255,149,32),.68),
                                (.28,(255,175,49),.95),(.105,(255,236,133),1)):
        disc=veil(stage,'Halo',colour,alpha)
        def ring(i,j):
            a=i*math.pi/10
            return (x+(.359+math.cos(a)*radius*j/5)*size,
                    y+(2.316+math.sin(a)*radius*j/5)*size,z-.116-.012*radius)
        pts=[ring(i,j) for i in range(21) for j in range(6)]
        tri=[face for i in range(20) for j in range(5) for k in (6*i+j,) for face in
             ((k,k+6,k+7),(k,k+7,k+1))]
        disc(pts,tri,[(1-j/5)**2 for i in range(21) for j in range(6)])

def split_for_lighting(parts):
    """Subdivide broad road faces so the vertex lights reach the centre of the vault.

    Midpoints are on the original triangles. Interpolate the native UVs at the
    same fraction so neither the surface shape nor texture coordinates drift.
    """
    for points,uv,faces,material in parts:
        if points[:,1].min() > 3 or points[:,2].min() > 19 or points[:,2].max() < -19:
            yield points,uv,faces,material
            continue
        coords = list(points)
        tex = list(uv)
        mids = {}
        result = []
        stack = list(map(tuple,faces.tolist()))
        while stack:
            a,b,c = stack.pop()
            v = (coords[a],coords[b],coords[c])
            edges = [v[i] - v[(i+1)%3] for i in range(3)]
            lengths = [e.dot(e) for e in edges]
            longest = max(lengths)
            if (longest <= 1.15**2 or min(p[1] for p in v)>3 or
                min(p[2] for p in v)>19 or max(p[2] for p in v)<-19):
                result.append((a,b,c))
                continue
            index = lengths.index(longest)
            if index == 1: a,b,c = b,c,a
            if index == 2: a,b,c = c,a,b
            key = min(a,b),max(a,b)
            if key not in mids:
                mids[key] = len(coords)
                coords.append((coords[a]+coords[b])*.5)
                tex.append((tex[a]+tex[b])*.5)
            m = mids[key]
            stack.extend(((a,m,c),(m,b,c)))
        yield np.asarray(coords),np.asarray(tex),np.asarray(result),material


def landing(stage,source):
    asset = 'roads/road_coast_straight_double_01'
    surfaces = {source.named_material(asset,name)[0] for name in
                ('coast_road_02_boards','coast_road_01_mix_alt','coast_road_01_mix')}
    # Quarter-turn the original pier across the room. Keep full horizontal
    # scale and the original cutouts. Compress only the unevenness at feet.
    turn = np.array([[0,0,-1],[0,.30,0],[1,0,0]])
    deck = [(xyz@turn,uv,faces,mat) for xyz,uv,faces,mat in source.geometry(asset)
            if mat[0] in surfaces]
    if {m[0] for _,_,_,m in deck} != surfaces:
        raise ValueError('Incomplete native landing')
    stage.add(deck,offset=(-5,-.025,.18))


def travel(stage,source,region):
    # Darkening in the city is a shader-only overlay, never an opaque wall.
    if region=='coast':
        # The boardwalk and its junction use whole linked road tiles.
        for n,z in [('straight_single_01',-30),('straight_single_02',-20),('straight_single_01',-10),('4way',0),
                    ('straight_single_02',20),('straight_single_01',30)]:
            stage.add(source.geometry('roads/road_coast_'+n),offset=(0,0,z))
        # Extend both arms of the native crossroads to the piers.
        for side in (-1,1):
            turn=np.array([[0,0,-side],[0,1,0],[side,0,0]])
            parts=source.geometry("roads/road_coast_straight_single_02")
            stage.add([(p@turn,uv,tri,mat) for p,uv,tri,mat in parts],offset=(side*10,0,5))
        for n,x,z in [(1,-10,-14),(2,9,-7),(6,-9,-3),(1,9,10),(2,-9,16)]:
            stage.add(source.geometry('roads/coast_tile_%02d'%n),scale=1.07,
                      offset=(x,-.85,z),center=True)
    else:
        parts=source.geometry('roads/'+ROADS[region],exclude=('resist_node_darkening',))
        stage.add(split_for_lighting(parts) if region=='city' else parts)
        key={'city':'road_city_straight_single','farm':'road_farm_crops_straight_single',
             'forest':'road_forest_straight_single'}[region]
        # The farm bridge is centred on z=10 and covers -5..25. The other
        # two long roads are centred on zero and cover -25..25.
        for z in ((-20,-10,30,40) if region=='farm' else (-40,-30,30,40)):
            stage.add(source.geometry('roads/'+key),offset=(0,0,z))
    if region=='city':
        for x,z in [(-9,-16),(9,-14),(-10,14),(11,17)]:
            stage.add(source.geometry('exp/city_bigwall_main'),scale=.95,offset=(x,-1.7,z),center=True)
    # Native material below the road covers gaps between terrain and distant hills.
    surface={
        'city':('roads/road_city_4way','road_city_cobblestone_01'),
        'farm':('roads/farm_tile_01','farm_footpath'),
        'forest':('roads/road_forest_brambles_diagonal_quad_01','forest_road_roots_01'),
        'coast':('roads/road_coast_diagonal_corner_01','coast_road_01_mix_alt')
    }
    stage.floor(source.named_material(*surface[region]),width=150,near=-35,far=81,
                height={'city':-3.63,'forest':-.26,'farm':-3.8,'coast':-1.6}[region])
    if region=='forest':
        for side in (-1,1):
            for z in (-19,-7,4,15):
                stage.add(source.geometry('roads/forest_tile_05'),scale=.67,
                          offset=(side*10.48,-.64,z),center=True)
    if region=='farm':
        for side in (-1,1):
            for index,z in enumerate((-20,-10,30,40)):
                tile = 'farm_tile_05' if (index+(side>0))%2 else 'farm_tile_06'
                stage.add(source.geometry('roads/'+tile),offset=(side*10,0,z))
        # One surviving shed on the approach back toward the village.
        stage.add(source.geometry('exp/farm_shed'),
                  scale=1.1,offset=(-9,0,-14),center=True)
    if region=='city':
        # The previous lights sat behind the stonework. Keep both rows on
        # the walkable side of the curb. Their bulb positions drive relief.
        for side in (-1,1):
            for z in (-10,-4,4,10):
                lamp(stage,source,side*2.7-.359,-2.86,z,1)
        return
    for i,z in enumerate({'coast':[-12,-6,5,14,24],
                          'farm':[.4,7,14,20],'forest':[-11,-5,2,9,16]}[region]):
        x=(-1 if i%2==0 else 1)*{'farm':3.85,'coast':3.24,'forest':2.8}[region]
        floor={'farm':.31 if i in (1,2) else -.12,
               'forest':-.091,'coast':-.21}[region]
        lamp(stage,source,x,floor,z,1.08)


def save(stage, folder, name, kit):
    folder.mkdir(exist_ok=True,parents=True)
    if any((folder/(name+suffix)).exists() for suffix in ('.gltf','.bin')):
        raise FileExistsError(name)
    records={}
    for path,tint,mask in stage.batches:
        if path is None:continue
        rel=path.resolve(strict=True).relative_to(kit)
        if rel.parts[0] not in ('exp','roads','arenas') or path.suffix!='.png':
            raise ValueError(rel)
        h=digest(path)
        key='paint-'+h[:24]+'.png'
        if key not in records:
            original=folder/key
            if not original.exists():
                os.link(path,original)
            if not original.samefile(path) and digest(original)!=h:
                raise ValueError('Texture mismatch: '+key)
            records[key]={'file':rel.as_posix(),'sha256':h,'bytes':path.stat().st_size}
    if sum(a['bytes'] for a in records.values())>64*1024**2:
        raise ValueError('Over budget '+name)
    file,stats=stage.export(folder,name)
    scene=folder/file
    gltf=json.loads(scene.read_text())
    for material,(texture,tint,blend) in zip(gltf['materials'],stage.batches):
        if texture is None:
            material['name'],opacity=blend
            material['alphaMode']='BLEND'
            material['pbrMetallicRoughness']['baseColorFactor'][3]=opacity
    if stats['vertices'] > 600000:
        raise ValueError('Runtime mesh budget exceeded')
    scene.write_text(json.dumps(gltf,separators=(',',':')))
    print(folder.name, name,stats['vertices'],len(records))
    return dict(model=file,geometry=stats,textures=records)


def export(kit,target,what,approaches=False):
    kit=kit.resolve(strict=True)
    target=target.resolve()
    repo=Path(__file__).resolve().parents[1]
    if any(root==target or root in target.parents for root in (kit,repo)):
        raise ValueError('Use private output outside the kit and repository')
    for region in ROADS:
        folder=target/('dd2_'+region)
        s=Source(kit)
        for k in what:
            if k=='landing' and region!='coast':
                continue
            if approaches and k=='skyline' and region!='farm':
                continue
            stage=Stage()
            if k=='skyline':
                from expedition_skyline import add_skyline
                add_skyline(stage,s,region)
                distance(stage,region)
            elif k=='landing':
                landing(stage,s)
            else:
                {'entry':entry,'travel':travel}[k](stage,s,region)
            record=save(stage,folder,k,kit)
            record['sources']={p.relative_to(kit).as_posix():digest(p) for p in s.paths}
            with (folder/(k+'.json')).open('x') as out:
                json.dump(record,out,indent=2)
            s.paths.clear()
        s.geometry.cache_clear()


if __name__=='__main__':
    args=argparse.ArgumentParser()
    args.add_argument('kit',type=Path)
    args.add_argument('destination',type=Path)
    args.add_argument('--layers',nargs='+',default=['entry','travel','skyline'])
    args.add_argument('--approaches',action='store_true',
                      help='Export only the two-way road pack, revised farm skyline and coastal landing')
    a=args.parse_args()
    export(a.kit,a.destination,['travel','skyline','landing'] if a.approaches else a.layers,a.approaches)
