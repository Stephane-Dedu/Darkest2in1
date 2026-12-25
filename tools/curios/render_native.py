"""Render production DD2 curio states from the owner's native kit. Run in Blender; finish_native.py fits PNGs.

Native source meshes and textures remain private. New geometry is restricted to curio silhouettes, fittings,
interiors and searchable openings absent from the native kit. No encounter rules or art rolls are evaluated.
"""
import argparse
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--kit", type=Path, required=True)
parser.add_argument("--sources", type=Path, required=True)
parser.add_argument("--out", type=Path, required=True)
parser.add_argument("--ids", nargs="*")
parser.add_argument("--regions", nargs="*", default=["dd2_city", "dd2_farm", "dd2_forest", "dd2_coast"])
parser.add_argument("--threads", type=int, default=2)
parser.add_argument("--refresh", action="store_true")
args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
sys.path.insert(0, str(args.kit / "tools"))
import bl_lib as L
HERE = Path(__file__).resolve().parent
registry = json.loads((HERE.parents[1] / "data/native_curios.json").read_text())
designs = {x["id"]: x for x in json.loads((HERE / "designs.json").read_text())["designs"]}
REGION = {"Ruins": "dd2_city", "Warrens": "dd2_farm", "Weald": "dd2_forest", "Cove": "dd2_coast"}
TINTS = {"dd2_city": (1.06, .93, .84), "dd2_farm": (.97, 1.0, .83),
         "dd2_forest": (.85, .98, .91), "dd2_coast": (.82, .96, 1.05)}
FAMILY_REPRESENTATIVES = set(registry["fallbacks"].values())
NATIVE, CUSTOM, MAT, current_region = set(), set(), {}, "dd2_city"


def native(key, width, pos=(0, 0, 0), yaw=0, stretch=(1, 1, 1), used=False):
    folder = args.sources / "parts" / key
    lo, hi = L.bbox(folder)
    scale = width / max(float(hi[0] - lo[0]), float(hi[2] - lo[2]))
    x, y, z = pos
    transform, _ = L.place_matrix(folder, (x, z, y), rot=yaw, scale=scale)
    # A slight regional surface cast, keeping DD2's original painted texture and mesh UVs.
    objects, _, _ = L.build(folder, place=transform, shade=.94 if used else 1.03)
    NATIVE.add(key)
    for ob in objects:
        if stretch != (1, 1, 1):
            around = Matrix.Translation(Vector(pos))
            ob.matrix_world = around @ Matrix.Diagonal((*stretch, 1)) @ around.inverted() @ ob.matrix_world
    return objects


def mat(kind="wood", shade=1):
    key = kind, shade
    if key in MAT:
        return MAT[key]
    part = {"wood": "crate", "stone": "pillar", "iron": "cage", "cloth": "cloth", "bone": "gravestone",
            "flesh": "meat", "shell": "fish", "paper": "books", "black": "crate", "water": "fish"}[kind]
    folder = args.sources / "parts" / part
    doc = json.loads((folder / "scene.json").read_text())
    data = next(m for m in doc["materials"].values() if m.get("texture"))
    data = dict(data, tint=list(data["tint"]), cutout=False)
    tone = {"wood": (.85, .86, .87), "stone": (1.07, 1.1, 1.08), "iron": (1.8, 1.9, 2.0),
            "cloth": (.95, .9, .86), "bone": (1.8, 1.7, 1.4), "flesh": (.9, .7, .7),
            "shell": (1.25, 1.3, 1.18), "paper": (1.1, 1.04, .9), "black": (.11, .12, .13),
            "water": (.27, .42, .46)}[kind]
    for axis in range(3):
        data["tint"][axis] *= tone[axis] * TINTS[current_region][axis] * shade
    material = L.make_mat(folder, "curio_" + kind + str(shade), data)
    MAT[key] = material
    NATIVE.add(part)
    return material


def finish(ob, kind="wood", shade=1):
    ob.data.materials.append(mat(kind, shade))
    # Primitive smart projection covers the native material, preserving painted wear rather than a flat fill.
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    if len(ob.data.polygons):
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.cube_project(cube_size=1, correct_aspect=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        for loop in ob.data.uv_layers.active.data:
            loop.uv = (loop.uv.x * .46 + .06, loop.uv.y * .46 + .08)
    ob.select_set(False)
    return ob


def box(name, pos, scale, kind="wood", shade=1, rot=(0, 0, 0), bevel=.035):
    CUSTOM.add(name)
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos, rotation=rot)
    ob = bpy.context.object; ob.name = name; ob.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = ob.modifiers.new("chipped edge", "BEVEL"); mod.width = bevel; mod.segments = 1
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(ob, kind, shade)


def ellipsoid(name, pos, scale, kind="bone", shade=1, rot=(0, 0, 0), segments=12, rings=8):
    CUSTOM.add(name)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1, location=pos, rotation=rot)
    ob = bpy.context.object; ob.name = name; ob.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(ob, kind, shade)


def rod(name, start, end, radius, kind="wood", shade=1, vertices=8):
    CUSTOM.add(name)
    a, b = Vector(start), Vector(end)
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius, radius2=radius * .77,
                                    depth=(b - a).length, location=(a + b) / 2)
    ob = bpy.context.object; ob.name = name
    ob.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler()
    return finish(ob, kind, shade)


def lathe(name, profile, kind="stone", shade=1, segments=16, pos=(0, 0, 0)):
    CUSTOM.add(name)
    verts, faces = [], []
    for radius, height in profile:
        for i in range(segments):
            ang = 2 * math.pi * i / segments
            verts.append((radius * math.cos(ang) + pos[0], radius * math.sin(ang) + pos[1], height + pos[2]))
    for layer in range(len(profile) - 1):
        for i in range(segments):
            faces.append((layer * segments + i, layer * segments + (i + 1) % segments,
                          (layer + 1) * segments + (i + 1) % segments, (layer + 1) * segments + i))
    mesh = bpy.data.meshes.new(name); mesh.from_pydata(verts, [], faces); mesh.update()
    ob = bpy.data.objects.new(name, mesh); bpy.context.collection.objects.link(ob)
    return finish(ob, kind, shade)


def frame(name, x, y, z, w, h, thick=.09, kind="wood", open_angle=0):
    objects = [box(name + " side", (x - w/2, y, z + h/2), (thick, thick, h), kind),
               box(name + " side", (x + w/2, y, z + h/2), (thick, thick, h), kind),
               box(name + " crown", (x, y, z + h), (w + thick, thick, thick), kind),
               box(name + " sill", (x, y, z), (w + thick, thick, thick), kind)]
    return objects


def lock(x=0, y=-.61, z=.75, used=False):
    box("broken lock" if used else "iron lock", (x + (.48 if used else 0), y, z - (.4 if used else 0)),
        (.22, .09, .26), "iron", 1.2, rot=(0, 0, .3 if used else 0))


def cavity(width=1.9, depth=1, height=.8, kind="wood", used=False, lid=True, coffin=False):
    box("container floor", (0, 0, .12), (width, depth, .19), kind, .55)
    for side in [-1, 1]:
        box("container side", (side * (width/2 - .08), 0, height/2), (.17, depth, height), kind)
        box("container front back", (0, side * (depth/2 - .07), height/2), (width, .15, height), kind)
    if lid:
        ob = box("opened lid" if used else "closed lid", (0, .34 if used else 0, height + (.28 if used else .04)),
                 (width + .07, depth + .07, .15), kind, rot=(-1.12 if used else 0, 0, 0))
    if not used:
        # A closed cover remains an ordinary object until the existing curio outcome resolves it.
        return


def chest(key, used):
    if key == "unlocked_strongbox" or key in ["tutorial_shovel", "thanks_chest"]:
        cavity(1.8, .93, .78, used=used)
    else:
        # Native painted coffer, with a real open interior and separate hinged cover for the searched state.
        if not used:
            native("coast_chest" if key == "barnacle_crusted_chest" else "camp_chest", 2.05)
        else:
            cavity(2.05, 1.05, .8, used=True)
    if key in ["locked_strongbox", "heirloom_chest", "goal_strongbox", "bandits_trapped_chest"]:
        lock(used=used)
    if key in ["heirloom_chest", "goal_strongbox", "thanks_chest"]:
        box("reliquary iron band", (-.66, -.54, .47), (.12, .07, .7), "iron", 1.2)
        box("reliquary iron band", (.66, -.54, .47), (.12, .07, .7), "iron", 1.2)
    if key == "barnacle_crusted_chest":
        for i in range(7):
            ellipsoid("salt crust", (-.85 + i*.28, -.55, .21 + .11*(i % 3)), (.14, .1, .13), "bone", .85)
    if key == "bandits_trapped_chest":
        rod("trip cord", (-.9, -.6, .25), (.9, -.6, .7), .018, "cloth")
    if key == "secret_stash":
        native("cloth", .9, (1.04, .15, 0), yaw=85, stretch=(1, .9, .5))


def pack(key, used):
    if key in ["discarded_pack", "tutorial_key", "tutorial_food"]:
        native("sack", 1.1, stretch=(1.3, .9, .72), yaw=-12, used=used)
        flap = box("leather flap", (0, -.38, .71 if not used else .98), (.9, .16, .38), "cloth",
                   rot=(.1 if not used else -.9, 0, 0))
        for x in [-.34, .34]: box("pack strap", (x, -.5, .42), (.09, .06, .7), "iron")
    else:
        cavity(1.65, .82, .55, used=used)
        for x in [-.54, .54]: box("travel case strap", (x, -.43, .3), (.12, .08, .5), "cloth")
        frame("case handle", 0, -.5, .4, .35, .15, .05, "iron")
    if key == "chirurgeons_satchel":
        box("medical patch", (0, -.51, .41), (.42, .025, .32), "bone", 1.5)
        box("medical mark", (0, -.535, .41), (.07, .03, .25), "flesh", .7)
        box("medical mark", (0, -.54, .41), (.26, .03, .07), "flesh", .7)
    if key in ["ancestors_knapsack", "incursion_knapsack"]:
        native("books", .6, (.79, -.02, .04), yaw=20, used=used)


def crate(key, used):
    if key == "shipment_crates":
        native("crate", 1.2, (-.55, .24, 0), yaw=-6)
        native("crate", 1.0, (-.55, .24, 1.05), yaw=3)
        cavity(1.1, .95, .95, used=used)
        for ob in list(bpy.context.scene.objects):
            if "container" in ob.name or "lid" in ob.name: ob.location.x += .65; ob.location.y -= .15
    elif used:
        cavity(1.6, 1.25, 1.22, used=True)
    else:
        native("crate", 1.65, yaw=5)
    if key == "foodstuff_crate":
        native("cloth", .9, (.31, -.25, 1.1), stretch=(1, 1, .45), yaw=12)
        if not used: native("meat", .63, (.0, -.15, 1.18))


def coffin(key, used):
    stone = key != "ancient_coffin"
    kind = "stone" if stone else "wood"
    cavity(2.7, 1.05, .55, kind, used, True, True)
    if stone:
        box("coffin plinth", (0, 0, .1), (2.95, 1.23, .2), "stone", .74)
        # Quiet carved figure, not a chest silhouette.
        z = .95 if used else .74
        ellipsoid("sleeping effigy head", (-.86, .0 if not used else .34, z), (.21, .16, .13), "stone", 1.1)
        box("sleeping effigy body", (.05, .0 if not used else .34, z-.04), (1.45, .31, .13), "stone")
    else:
        for x in [-.92, .92]:
            rod("coffin binding", (x, -.57, .15), (x, -.57, .65), .045, "iron")
        native("stump", .72, (1.22, .35, 0), yaw=-30, stretch=(.8, 1, .63))
    if key == "locked_sarcophagus":
        for x in [-.75, .75]:
            rod("tomb chain", (x, -.59, .11), (x, -.59, .75), .048, "iron")
        lock(y=-.62, z=.55, used=used)


def urn(used):
    lathe("chipped funeral urn", [(.42,.05),(.47,.18),(.28,.27),(.53,.66),(.64,1.0),(.52,1.33),(.3,1.48),(.34,1.56),(.29,1.59)], "stone", 1.25)
    for side in [-1, 1]:
        rod("urn handle", (side*.45, 0, .77), (side*.77, 0, 1.18), .07, "stone")
        rod("urn handle", (side*.77, 0, 1.18), (side*.37, 0, 1.38), .07, "stone")
    if used:
        lathe("removed urn lid", [(0,0),(.42,.04),(.33,.14),(.0,.25)], "stone", 1.1, pos=(.8,-.1,0))
    else:
        lathe("urn lid", [(.39,1.59),(.45,1.64),(.32,1.75),(0,1.88)], "stone", 1.1)


def armor(used, figurehead=False):
    kind = "wood" if figurehead else "iron"
    box("broken display plinth", (0,.1,.13), (1.45,.9,.25), "stone", .9)
    ellipsoid("hollow breastplate", (0,.1,1.3), (.45,.24,.62), kind, 1.2)
    ellipsoid("visor helmet", (.06,-.02,2.17), (.28,.26,.33), kind, 1.45, rot=(0,-.08,.12 if used else -.05))
    box("black visor slit", (.06,-.273,2.22), (.39,.03,.065), "black")
    for side in [-1, 1]:
        ellipsoid("shoulder plate", (side*.5,.09,1.68), (.28,.27,.19), kind, .95)
        rod("empty arm", (side*.55,.08,1.58), (side*.67,-.13,1.0), .13, kind)
        rod("cuirass leg", (side*.22,.08,.94), (side*.3,-.02,.21), .13, kind)
    if figurehead:
        for i in range(5):
            rod("figurehead flowing hair", (-.1+i*.06,.16,2.3), (-.44+i*.13,.35,1.62), .065, "wood")
        box("ship prow spar", (0,.4,.75), (.18,.38,1.5), "wood", rot=(0,-.12,0))
    else:
        rod("guard sword", (.65,-.22,.16), (.65,-.22,1.2), .045, "iron", 1.4)
        box("sword cross guard", (.65,-.22,1.06), (.37,.09,.07), "iron")


def iron_maiden(used):
    box("iron maiden base", (0,0,.12), (1.2,.8,.24), "iron")
    # Tapered human shell, independently hinged front panels and visible interior spikes.
    lathe("torture shell", [(.47,.23),(.55,.48),(.5,1.2),(.62,1.68),(.4,2.04),(.23,2.24),(.26,2.45),(0,2.58)], "iron", 1.35, segments=10)
    ellipsoid("maiden face", (0,-.23,2.25), (.18,.12,.23), "iron", 1.6)
    for x in [-.08,.08]: box("maiden eye", (x,-.342,2.28), (.07,.035,.045), "black")
    box("maiden aperture", (0,-.49,1.19), (.78,.09,1.5), "black")
    for side in [-1,1]:
        ang = side*(.9 if used else .04)
        ob = box("hinged torture door", (side*(.78 if used else .23),-.5,1.16), (.49,.12,1.75), "iron", 1.1, rot=(0,0,ang))
        if used:
            for z in [.56,1.0,1.47,1.9]:
                rod("interior spike", (side*.81,-.59,z), (side*.66,-.78,z+.025), .065,"iron",1.7)
    if not used: lock(y=-.62,z=1.07)


def cabinet(key, used):
    if key == "bookshelf":
        native("bookcase", 2.0, yaw=-3, used=used)
        if used: native("books", .75, (.89,-.32,.03), yaw=-20, used=True)
        return
    w, h = (1.55, 2.5) if key == "confession_booth" else (1.7, 2.25)
    box("cabinet back", (0,.35,h/2), (w,.13,h), "wood", .6)
    for x in [-w/2,w/2]: box("carved cabinet upright", (x,0,h/2), (.18,.8,h), "wood")
    for z in [0,.75,1.5,h]: box("cabinet shelf", (0,0,z+.08), (w,.8,.13), "wood")
    if key == "confession_booth":
        box("booth pointed canopy", (0,.0,h+.15), (w+.1,.9,.25), "wood", rot=(0,.0,0))
        for s in [-1,1]: rod("booth roof slope", (s*.91,-.46,h), (0,-.46,h+.72), .08, "wood")
        box("drawn curtain" if used else "confessional curtain", (.57 if used else 0,-.46,1.07),
            (.32 if used else 1.25,.06,1.75), "cloth", 1.0)
        frame("confessional lattice", 0,-.5,1.8,.7,.47,.04,"iron")
        for x in [-.2,0,.2]: box("lattice",(x,-.51,2.02),(.025,.03,.45),"iron")
    else:
        for x,z in [(-.4,.9),(.35,1.63),(.5,.18)]: native("books", .52,(x,-.05,z),yaw=x*12,used=used)
        if not used:
            frame("collector iron door", 0,-.45,.11,1.47,2.04,.06,"iron")
            for x in [-.48,0,.48]: box("cabinet iron glazing",(x,-.47,1.14),(.025,.04,1.97),"iron")
            lock(y=-.5,z=1.12)
        else:
            frame("open collector door", 1.13,-.56,.11,.7,2.04,.06,"iron")


def altar(key, used):
    if key in ["sacrificial_stone", "skull_altar", "eldritch_altar", "shamblers_altar", "corrupted_altar", "animalistic_shrine"]:
        box("altar bottom step", (0,0,.11),(2.6,1.25,.22),"stone",.8)
        box("altar pedestal", (0,.0,.5),(1.9,.87,.72),"stone",.72)
        box("altar slab", (0,0,.97),(2.35,1.1,.2),"stone",1.15)
        if key == "sacrificial_stone":
            if not used: native("meat", .9,(-.2,-.03,1.1))
            native("dagger", .6,(.65,-.03,1.12),yaw=-20)
        elif key in ["skull_altar", "animalistic_shrine"]:
            native("skulls", 1.3,(0,0,1.09),used=used)
            if key == "animalistic_shrine":
                for side in [-1,1]: rod("tusk",(side*.25,0,1.5),(side*.58,0,2.1),.09,"bone")
        else:
            # Broken occult geometry is a low native stone sculpture, never the full shrine building.
            for s in [-1,1]: rod("occult altar fork", (s*.45,.25,1.1),(s*.72,.25,2.0),.17,"stone",.8)
            ellipsoid("empty occult socket", (0,-.57,.57),(.3,.04,.25),"black")
            if key == "shamblers_altar":
                for i in range(4):
                    rod("altar tendril",(-1.0+i*.6,.25,0),(-1.1+i*.7,.12,.7),.085,"flesh",.5)
        native("candles", .63,(.84,-.05,1.1),used=used)
    elif key == "altar_of_light":
        native("hope_altar", 1.45,used=used)
        native("candles", .5,(.75,-.1,.03),used=used)
    elif key == "reliquary":
        box("reliquary stone base",(0,0,.14),(1.65,1,.28),"stone")
        cavity(1.25,.66,.73,"iron",used)
        for s in [-1,1]: rod("reliquary pinnacle",(s*.56,0,.73),(s*.56,0,1.37),.045,"iron",1.5)
        rod("reliquary cross",(0,0,1.06),(0,0,1.52),.04,"iron",1.5)
        box("reliquary crossbar",(0,0,1.38),(.38,.09,.07),"iron",1.5)
    elif key in ["protective_ward", "beacon"]:
        lathe("ward obelisk",[(.53,0),(.56,.15),(.3,.2),(.25,1.7),(.0,2.25)],"stone",1.18,segments=4)
        for z in [.56,.92,1.28]:
            box("ward etched rune",(0,-.254,z),(.18,.025,.06),"black",rot=(0,.0,.35))
        if used: native("candles", .52,(.1,-.1,1.68))
    else:
        # Fractured teleport ring, explicitly not used as an unrelated ordinary altar.
        box("threshold base",(0,0,.14),(2.3,1.0,.28),"stone")
        for i in range(11):
            a = math.pi*.10 + i*math.pi*1.8/10
            box("broken threshold arch",(math.cos(a)*.9,0,1.16+math.sin(a)*.92),(.33,.45,.42),"stone",1,
                rot=(0,a,0))


def water(key, used):
    if key == "holy_fountain":
        native("fountain", 2.45,used=used)
        return
    kind = "stone"
    lathe("spring stone basin",[(1.06,.06),(1.13,.2),(1.02,.45),(.92,.55),(.8,.49),(.75,.18)],kind,.95,segments=14)
    ellipsoid("settled spring surface",(0,0,.19 if used else .3),(.78,.72,.018),"water",.6 if key == "brackish_tidepool" else 1.7)
    for i in range(7):
        a=i*math.pi*2/7
        ellipsoid("spring worn rock",(math.cos(a)*1.01,math.sin(a)*.85,.16),(.25,.22,.19),"stone",.8+i*.04)
    if key == "brackish_tidepool": native("fish_small",.47,(.45,.1,.27),yaw=30,used=used)


def shell(used):
    # Radial, scalloped valves with thick pale lips. Separate upper valve pivots at the rear hinge.
    for upper in [False, True]:
        verts, faces = [(0,.3,.18)], []
        for ring in range(1,6):
            r=ring/5
            for i in range(25):
                a=math.pi*2*i/24
                scallop=1+.075*math.cos(a*12)
                z=.18+(-1 if upper else 1)*.25*(1-r*r)
                point=Vector((math.cos(a)*1.05*r*scallop, math.sin(a)*.7*r+.3, z))
                if upper:
                    point.z=.22+.25*(1-r*r)
                    if used:
                        point=Vector((0,.5,.2))+Matrix.Rotation(math.radians(-56),3,"X")@(point-Vector((0,.5,.2)))
                verts.append(tuple(point))
        for i in range(24): faces.append((0,1+i,2+i))
        for r in range(4):
            for i in range(24):
                n=1+r*25+i;faces.append((n,n+1,n+26,n+25))
        mesh=bpy.data.meshes.new("scalloped oyster valve");mesh.from_pydata(verts,[],faces);mesh.update()
        ob=bpy.data.objects.new("open oyster valve" if upper else "lower oyster valve",mesh);bpy.context.collection.objects.link(ob)
        finish(ob,"bone",1.2 if upper else .8);CUSTOM.add("oyster shell")
    if used: ellipsoid("oyster flesh",(0,-.03,.2),(.68,.43,.12),"flesh",.6)


def coral(used):
    def branch(start, end, radius, depth, phase):
        rod("coral branch",start,end,radius,"bone",1.05+depth*.04,vertices=6)
        if depth <= 0:return
        a,b=Vector(start),Vector(end);direction=(b-a)*.65
        for side in [-1,1]:
            tip=b+Vector((side*(.21+depth*.055),.03*phase,direction.z*.7))
            branch(b,tip,radius*.66,depth-1,-phase)
    branch((0,0,.02),(0,0,.75),.13,3,1)
    branch((-.1,.12,.05),(-.5,.12,.55),.1,2,-1)
    if not used: branch((.1,.1,.05),(.53,.1,.6),.1,2,1)
    ellipsoid("coral root rock",(0,.1,.09),(.59,.37,.13),"stone",.8)


def tree(key, used):
    if key == "old_tree":
        native("stump",2.05,yaw=16,stretch=(1,.7,1.05),used=used)
        ellipsoid("searchable tree hollow",(.12,-.47,.74),(.37,.04,.48),"black")
        if used: box("fallen bark",(.64,-.55,.12),(.55,.13,.47),"wood",rot=(0,.6,.1))
    elif key == "cosmic_spiderweb":
        native("tree",1.25,(-.75,.12,0),stretch=(1,1,.72))
        native("tree",1.1,(.82,.15,0),yaw=180,stretch=(1,1,.65))
        center=Vector((0,-.12,.97))
        for i in range(12):
            a=i*math.pi*2/12;end=center+Vector((math.cos(a)*.9,0,math.sin(a)*.87))
            rod("web radial strand",center,end,.009,"bone",1.6)
        for ring in [.3,.56,.83]:
            for i in range(12):
                if used and i in [1,2,3]:continue
                a=i*math.pi*2/12;b=(i+1)*math.pi*2/12
                rod("web spiral",center+Vector((math.cos(a)*ring,0,math.sin(a)*ring)),
                    center+Vector((math.cos(b)*ring,0,math.sin(b)*ring)),.009,"bone",1.5)
    elif key == "troubling_effigy":
        rod("effigy post",(0,0,.02),(.1,0,2.4),.12,"wood")
        rod("effigy arms",(-.9,0,1.83),(.85,0,1.96),.085,"wood")
        ellipsoid("effigy skull",(.08,-.03,2.17),(.2,.18,.25),"bone",1.5)
        for side in [-1,1]:
            rod("effigy hanging limb",(side*.65,0,1.83),(side*.55,0,.7 if used else 1.05),.025,"cloth")
        native("cloth",.7,(0,0,.47),stretch=(1,1,.8))
    else:coral(used)


def grave(key, used):
    ellipsoid("grave disturbed earth",(0,0,.09),(1.35,.7,.16),"wood",.38)
    native("gravestone",.82,(.86,.23,.02),used=used)
    if used or key == "open_grave":
        ellipsoid("grave dark opening",(0,-.04,.16),(.93,.42,.015),"black")
        native("bones",1.25,(.0,-.04,.15),used=used)
    else:
        for i in range(4):box("burial plank",(-.7+i*.45,-.06,.18),(.17,1.15,.08),"wood",rot=(0,0,.05*(i-1)))


def table(key, used):
    if key == "dinner_cart":
        native("meat_cart",2.6,used=used)
        if used: native("cloth",.9,(.3,0,.5),stretch=(1,1,.6))
    elif key == "knife_rack":
        for side in [-1,1]:rod("butcher rack leg",(side*.82,0,0),(side*.74,0,1.92),.085,"wood")
        rod("butcher rack beam",(-.9,0,1.84),(.9,0,1.84),.09,"wood")
        for i in range(3 if used else 5):
            x=-.65+i*.32
            native("dagger",.53,(x,-.08,1.0),yaw=-10+i*5)
            rod("butcher hook",(x,0,1.8),(x,-.06,1.55),.025,"iron")
    elif key == "occult_scrawlings":
        box("broken glyph slab",(0,0,.85),(1.8,.17,1.5),"stone",.8,rot=(-.11,0,0))
        for i in range(4):
            rod("scratched glyph",(-.55+i*.37,-.115,.5),(-.65+i*.37,-.13,1.24),.025,"flesh",.7)
            rod("scratched glyph",(-.73+i*.37,-.145,.83),(-.4+i*.37,-.15,.97),.022,"black")
    else:
        native("table",2.2,used=used)
        if key == "alchemy_table":
            for i in range(4):
                lathe("alchemy bottle",[(.13,0),(.16,.27),(.06,.4),(.06,.58)],"water",1.8,
                      pos=(-.65+i*.42,0,.86))
            if not used:native("books",.62,(.65,-.1,.88),yaw=20)
        elif not used:
            native("meat",.67,(-.42,-.1,.87),yaw=-12)
            native("dagger",.5,(.55,-.13,.9),yaw=17)


def miscellaneous(key, used):
    if key in ["sack", "tutorial_holy"]:
        native("sack",1.15,stretch=(1,1,.72 if used else 1),used=used)
        if used:box("opened sack mouth",(0,-.15,.68),(.47,.12,.18),"black")
    elif key in ["stack_of_books", "pile_of_scrolls"]:
        if key == "stack_of_books":
            for w,x,y,z,yaw in [(1.0,-.4,.0,0,-12),(.7,.55,.13,0,28),(.6,.0,-.21,.04 if used else .4,-18)]:
                native("books",w,(x,y,z),yaw=yaw,used=used)
        else:
            for i in range(6 if used else 9):
                rod("rolled parchment",(-.8+(i%3)*.46,-.14*(i//3),.13+(i//3)*.19),
                    (-.5+(i%3)*.46,.3-.14*(i//3),.13+(i//3)*.19),.105,"paper",1.3)
    elif key in ["pile_of_bones", "beast_carcass", "mummified_remains", "infected_corpse", "giant_fish_carcass"]:
        if key == "pile_of_bones":native("bones",2.05,used=used)
        elif key == "giant_fish_carcass":native("fish",2.65,yaw=-7,used=used)
        elif key == "beast_carcass":
            native("meat",1.45,yaw=-20,used=used);native("bones",1.9,(.2,0,.03),used=used)
        else:
            native("corpse",2.35,yaw=12,used=used)
            for i in range(5):
                box("burial binding" if key == "mummified_remains" else "infected cloth",(-.6+i*.3,-.09,.19),(.1,.46,.1),
                    "cloth",.7 if used else 1)
    elif key in ["travellers_tent", "travellers_tent_tutorial"]:
        native("tent",2.55,yaw=-7,used=used)
        if used: native("cloth",.9,(.7,-.2,.12),stretch=(1,.4,.25),yaw=70)
        else:native("sack",.64,(1.1,-.55,.02),yaw=-15)
        native("firepit",.76,(-.8,-.66,.0),used=used)
    elif key == "moonshine_barrel":
        native("barrel",1.5,yaw=90,stretch=(.9,.8,1.4),used=used)
        if used:box("open bung",(0,-.62,.6),(.24,.03,.18),"black")
        rod("tap",(.15,-.5,.43),(.15,-.85,.43),.045,"iron")
    elif key in ["sconce", "tutorial_shovel"]:
        native("ruin",.82,stretch=(1,.65,1.45))
        rod("torch bracket",(.0,-.24,.68),(.2,-.7,.97),.045,"iron")
        rod("torch body",(.2,-.69,.8),(.2,-.69,1.58),.065,"wood")
        if not used:
            ellipsoid("unspent torch wick",(.2,-.69,1.64),(.1,.1,.2),"bone",1.8)


def build(key, used):
    family = next(e["family"] for e in registry["entries"] if e["id"] == key)
    if family == "container":chest(key,used)
    elif family == "pack":pack(key,used)
    elif family == "crate":crate(key,used)
    elif key in ["sarcophagus","locked_sarcophagus","ancient_coffin"]:coffin(key,used)
    elif key == "decorative_urn":urn(used)
    elif key == "suit_of_armor":armor(used)
    elif key == "ships_figurehead":armor(used,True)
    elif key == "iron_maiden":iron_maiden(used)
    elif family == "cabinet":cabinet(key,used)
    elif family == "altar":altar(key,used)
    elif family == "water":water(key,used)
    elif family == "tree":tree(key,used)
    elif family == "grave":grave(key,used)
    elif family == "table":table(key,used)
    elif key == "giant_oyster":shell(used)
    elif key == "fish_idol":
        box("marine idol base",(0,0,.12),(1.8,.95,.24),"stone")
        native("sea_shrine",1.7,(0,0,.2),used=used)
    elif key == "bas_relief":
        box("carved marine panel",(0,.1,.68),(2.2,.28,1.28),"stone")
        native("fish_small",1.65,(0,-.08,.52),yaw=0,stretch=(1,.3,1))
    else:miscellaneous(key,used)
    objects=[ob for ob in bpy.context.scene.objects if ob.type == "MESH"]
    if not objects:raise ValueError("No native curio geometry for "+key)
    return objects


def bounds(objects):
    points=[ob.matrix_world@Vector(corner) for ob in objects for corner in ob.bound_box]
    return np.array(points).min(axis=0),np.array(points).max(axis=0)


out=args.out / "raw";out.mkdir(parents=True,exist_ok=True)
manifest={"version":1,"camera":{"elevationDegrees":6,"projection":"orthographic","resolution":[600,600]},"renders":[]}
manifest_path=args.out/"render-manifest.json"
if manifest_path.exists():manifest=json.loads(manifest_path.read_text())
for region in args.regions:
    current_region=region
    for entry in registry["entries"]:
        key=entry["id"]
        if args.ids and key not in args.ids:continue
        source_region=designs[key]["region"]
        # Every real encounter has an exact presentation in its paired region. Universal props vary by biome.
        if key not in FAMILY_REPRESENTATIVES and source_region not in ["ALL", "All", "All regions", "Quest"] and REGION.get(source_region)!=region:
            continue
        for used in [False,True]:
            state="used" if used else "closed"
            name=region+"/"+key+"-"+state+".png"
            path=out/name
            if path.exists() and not args.refresh:continue
            L.reset();MAT.clear();NATIVE.clear();CUSTOM.clear()
            objects=build(key,used)
            lo,hi=bounds(objects)
            center=(lo+hi)/2
            size=max(hi[0]-lo[0],hi[2]-lo[2])*1.2
            dist=12
            L.camera((center[0]+.85,center[1]-dist,center[2]+dist*math.tan(math.radians(6))),
                     tuple(center),ortho=float(size),res=(600,600))
            scene=bpy.context.scene;scene.render.threads_mode="FIXED";scene.render.threads=max(1,min(2,args.threads))
            path.parent.mkdir(parents=True,exist_ok=True)
            L.render(path,samples=1,transparent=True)
            manifest["renders"]=[r for r in manifest["renders"] if r["file"]!=name]
            manifest["renders"].append({"file":name,"id":key,"region":region,"state":state,
                "nativeParts":sorted(NATIVE),"adaptedGeometry":sorted(CUSTOM),"bounds":[lo.tolist(),hi.tolist()],
                "source":"Owner's native DD2 kit; no generated imagery"})
            manifest_path.write_text(json.dumps(manifest,indent=2)+"\n",encoding="utf-8")
            print("NATIVE_CURIO",name,"parts",len(NATIVE),"custom",len(CUSTOM),flush=True)
