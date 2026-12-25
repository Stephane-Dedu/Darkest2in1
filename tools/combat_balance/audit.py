"""Summarize installed combat budgets without copying or changing game resources.

HP is weighted by the actual mash tables. Direct pressure is an envelope, not an
AI simulation: the strongest direct skill midpoint per actor times base turns.
It excludes accuracy, crits, tokens, protection, DoTs, extra targets and effects.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import re
from collections import defaultdict
from pathlib import Path


REGIONS = ("dd2_city", "dd2_farm", "dd2_forest", "dd2_coast", "dd2_cave")
HEROES = (("crusader", "crusader"), ("highwayman", "highwayman"),
          ("plague_doctor", "plague_doctor"), ("man_at_arms", "man_at_arms"))


def group_blocks(path):
    current = None
    for row in csv.reader(path.read_text(encoding="utf-8-sig").splitlines()):
        if not row:
            continue
        if row[0] == "element_start":
            current = (row[1], row[2], [])
        elif row[0] == "element_end":
            if current:
                yield current
            current = None
        elif current:
            current[2].append(row)


def stats(rows):
    fields = {row[0]: [v for v in row[1:] if v] for row in rows}
    return dict(zip(fields.get("key_map", []), map(float, fields.get("add_stats", []))))


def read_catalog(root):
    blocks, source, used = {}, {}, {}
    # Root exports are the native base definitions. Do not accidentally overlay
    # the Kingdoms/Expedition-specific trees in directory enumeration order.
    paths = sorted(root.glob("*.csv"))
    paths += sorted((root / "dlc_dul_cru").rglob("*.csv"))
    for path in paths:
        for name, kind, rows in group_blocks(path):
            key = (name, kind)
            blocks[key] = rows
            source[key] = path
        used[path.relative_to(root).as_posix()] = hashlib.sha256(path.read_bytes()).hexdigest()
    return blocks, source, used


def fields(blocks, name, kind):
    return {row[0]: [v for v in row[1:] if v] for row in blocks.get((name, kind), [])}


def table_outcomes(blocks, name, ancestors=()):
    if name in ancestors:
        raise ValueError(f"Table cycle: {ancestors + (name,)}")
    f = fields(blocks, name, "BattleConfigurationTable")
    if any(f.get("m_conditions", [])):
        raise ValueError(f"Conditional table needs explicit native context: {name}")
    result = defaultdict(float)
    weights = list(zip(f.get("m_chances", []), f.get("m_ids", []), f.get("m_types", [])))
    total = sum(float(w) for w, _, _ in weights)
    if total <= 0:
        raise ValueError(f"No positive weights: {name}")
    for weight, child, kind in weights:
        probability = float(weight) / total
        if kind == "sub_table":
            for chance, config in table_outcomes(blocks, child, ancestors + (name,)):
                result[config] += probability * chance
        elif kind == "battle_config":
            result[child] += probability
        else:
            raise ValueError(f"Unknown native table entry type: {kind}")
    return [(p, name) for name, p in sorted(result.items())]


def native_actor(blocks, source, actor):
    values = stats(blocks[(actor, "ActorDataStats")])
    path = source[(actor, "ActorDataClass")]
    hostile = []
    for skill, kind, rows in group_blocks(path):
        if kind != "ActorDataSkill":
            continue
        info = {row[0]: row[1:] for row in rows}
        if info.get("m_IsFriendly") != ["False", ""]:
            continue
        skill_stats = stats(blocks.get((skill, "ActorDataStats"), []))
        low = skill_stats.get("health_damage", 0)
        # DD2's range is an amount ADDED to the low endpoint, not the high.
        high = low + skill_stats.get("health_damage_range", 0)
        if low > 0 or high > 0:
            hostile.append((skill, low, high))
    return {
        "hp": values["health_max"],
        "turns": values.get("speed_number_of_turns", 1),
        "direct_midpoint_ceiling": max(((a + b) / 2 for _, a, b in hostile), default=0),
        "direct_skill_ranges": sorted(set(hostile)),
    }


def dd1_actor(root, actor):
    family = actor.rsplit("_", 1)[0]
    path = root / "monsters" / family / actor / f"{actor}.info.darkest"
    text = path.read_text(encoding="utf-8-sig")
    skills = []
    for line in text.splitlines():
        if not line.startswith("skill:"):
            continue
        match = re.search(r"\.dmg\s+([\d.]+)\s+([\d.]+)", line)
        if match:
            skills.append(tuple(map(float, match.groups())))
    turns = re.search(r"\.number_of_turns_per_round\s+([\d.]+)", text)
    return {"hp": float(re.search(r"\.hp\s+([\d.]+)", text)[1]),
            "turns": float(turns[1]) if turns else 1,
            "direct_midpoint_ceiling": max(((a + b) / 2 for a, b in skills), default=0)}


def dd1_mashes(root, zone, tier, slot):
    entries = []
    path = root / "dungeons" / zone / f"{zone}.{tier}.mash.darkest"
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if line.startswith(slot + ":"):
            weight = float(re.search(r"\.chance\s+([\d.]+)", line)[1])
            actors = re.search(r"\.types\s+(.+)", line)[1].split()
            entries.append((weight, [dd1_actor(root, a) for a in actors]))
    total = sum(w for w, _ in entries)
    if total <= 0:
        raise ValueError(f"No DD1 {slot} mashes for {zone}/{tier}")
    return [(w / total, actors) for w, actors in entries]


def weighted(mashes):
    return {"hp": sum(w * sum(a["hp"] for a in actors) for w, actors in mashes),
            "actors": sum(w * len(actors) for w, actors in mashes),
            "turns": sum(w * sum(a["turns"] for a in actors) for w, actors in mashes),
            "direct_pressure_ceiling": sum(w * sum(a["turns"] * a["direct_midpoint_ceiling"]
                                                       for a in actors) for w, actors in mashes)}


def hero_health(dd1_root, blocks, tier):
    # Reference loadout, not a claim that all players have exactly these upgrades.
    rank = {1: 0, 3: 2, 5: 4}[tier]
    dd1, dd3 = 0, 0
    for dd1_id, dd2_id in HEROES:
        text = (dd1_root / "heroes" / dd1_id / f"{dd1_id}.info.darkest").read_text()
        armour = [line for line in text.splitlines() if line.startswith("armour:")][rank]
        dd1 += float(re.search(r"\.hp\s+([\d.]+)", armour)[1])
        native_hp = stats(blocks[(dd2_id, "ActorDataStats")])["health_max"]
        dd3 += native_hp * {0: 1, 2: 1.2, 4: 1.45}[rank]
    return dd1, dd3


def audit(dd1_root, dd2_root, zones_path):
    blocks, source, hashes = read_catalog(dd2_root)
    zones = json.loads(zones_path.read_text())["zones"]
    rows = []
    for region in REGIONS:
        for tier in (1, 3, 5):
            hero_dd1, hero_dd3 = hero_health(dd1_root, blocks, tier)
            for slot in ("hall", "room"):
                targets = zones[region]["battles"][str(tier)][slot]
                outcomes = []
                for target in targets:
                    if not target.startswith("table:"):
                        raise ValueError(f"Unsupported comparison input: {target}")
                    for weight, config in table_outcomes(blocks, target[6:]):
                        actors = fields(blocks, config, "BattleConfiguration")["m_EnemyActors"]
                        outcomes.append((weight / len(targets), [native_actor(blocks, source, a) for a in actors]))
                a = weighted(dd1_mashes(dd1_root, zones[region]["dd1_zone"], tier, slot))
                b = weighted(outcomes)
                rows.append({"region": region, "tier": tier, "slot": slot,
                             "dd1": a, "dd3": b, "hp_ratio": b["hp"] / a["hp"],
                             "reference_party_hp_dd1": hero_dd1, "reference_party_hp_dd3": hero_dd3,
                             "direct_pressure_per_party_hp_dd1": a["direct_pressure_ceiling"] / hero_dd1,
                             "direct_pressure_per_party_hp_dd3": b["direct_pressure_ceiling"] / hero_dd3})
    return {"definitions": "Base exports plus Crusader DLC; unconditional hall/room tables only",
            "rows": rows, "dd2_input_sha256": hashes,
            "limitations": ["Direct pressure uses the strongest listed single-target direct skill midpoint times turns; AI, skill validity and accuracy are not simulated.",
                            "No crits, multi-target multiplication, DoTs, tokens, protection, death armour, conditional buffs or spawn mechanics.",
                            "Reference party Crusader/Highwayman/Plague Doctor/Man-at-Arms, armour ranks 0/2/4. DD3 native Altar buffs, paths and trinkets excluded.",
                            "DD1 conditional mashes/plot maps and DD2 bosses/visitors are excluded. Quest fight frequency remains the installed DD1 map-generation rules."]}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--dd1", type=Path, required=True)
    p.add_argument("--dd2-excel", type=Path, required=True)
    p.add_argument("--zones", type=Path, default=Path(__file__).parents[2] / "data/zones.json")
    p.add_argument("--out", type=Path, required=True, help="Private JSON output, outside the repository")
    a = p.parse_args()
    result = audit(a.dd1, a.dd2_excel, a.zones)
    a.out.parent.mkdir(parents=True, exist_ok=True)
    a.out.write_text(json.dumps(result, indent=2) + "\n")
    print("region tier slot  DD1-HP DD3-HP ratio  DD1/direct%-partyHP DD3/direct%-partyHP")
    for r in result["rows"]:
        print(f'{r["region"]:11} {r["tier"]} {r["slot"]:4} {r["dd1"]["hp"]:7.2f} {r["dd3"]["hp"]:7.2f} {r["hp_ratio"]:5.2f}'
              f' {r["direct_pressure_per_party_hp_dd1"] * 100:9.2f} {r["direct_pressure_per_party_hp_dd3"] * 100:9.2f}')


if __name__ == "__main__":
    main()
