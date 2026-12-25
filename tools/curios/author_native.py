"""Asset-free runtime registry for native DD2 curio cutouts. No rules or save IDs change."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
# Native silhouettes are shared only within these visual families. Exact encounter IDs remain separate.
GROUPS = [
    ("container", 240, "unlocked_strongbox locked_strongbox goal_strongbox heirloom_chest barnacle_crusted_chest bandits_trapped_chest secret_stash thanks_chest"),
    ("pack", 190, "discarded_pack lost_luggage ancestors_knapsack incursion_knapsack chirurgeons_satchel tutorial_key tutorial_food"),
    ("crate", 220, "crate foodstuff_crate shipment_crates"),
    ("sack", 155, "sack tutorial_holy"),
    ("books", 220, "stack_of_books pile_of_scrolls"),
    ("bones", 250, "pile_of_bones beast_carcass mummified_remains infected_corpse giant_fish_carcass"),
    ("altar", 260, "eldritch_altar altar_of_light sacrificial_stone skull_altar shamblers_altar corrupted_altar animalistic_shrine protective_ward beacon teleporter reliquary"),
    ("stone", 260, "sarcophagus locked_sarcophagus ancient_coffin decorative_urn bas_relief"),
    ("cabinet", 250, "iron_maiden suit_of_armor locked_display_cabinet confession_booth bookshelf"),
    ("table", 290, "dinner_cart alchemy_table knife_rack makeshift_dining_table occult_scrawlings"),
    ("water", 280, "holy_fountain pristine_fountain brackish_tidepool"),
    ("tree", 250, "old_tree troubling_effigy cosmic_spiderweb eerie_coral"),
    ("grave", 260, "shallow_grave open_grave"),
    ("tent", 320, "travellers_tent travellers_tent_tutorial"),
    ("marine", 260, "fish_idol giant_oyster ships_figurehead"),
    ("barrel", 200, "moonshine_barrel"),
    ("light", 145, "sconce tutorial_shovel"),
]
FALLBACKS = {"container": "heirloom_chest", "pack": "discarded_pack", "crate": "crate", "sack": "sack",
             "books": "stack_of_books", "bones": "pile_of_bones", "altar": "eldritch_altar",
             "stone": "sarcophagus", "cabinet": "bookshelf", "table": "makeshift_dining_table",
             "water": "holy_fountain", "tree": "old_tree", "grave": "shallow_grave",
             "tent": "travellers_tent", "marine": "fish_idol", "barrel": "moonshine_barrel", "light": "sconce"}

def document():
    entries = []
    for family, width, keys in GROUPS:
        entries.extend({"id": key, "family": family, "width": width} for key in keys.split())
    assert len(entries) == len({e["id"] for e in entries}) == 70
    return {"version": 1, "regions": ["dd2_city", "dd2_farm", "dd2_forest", "dd2_coast"],
            "source": "Locally rendered native DD2 meshes, materials and adapted geometry; never distribute extracted art.",
            "states": ["closed", "used"], "fallbacks": FALLBACKS, "entries": entries}

if __name__ == "__main__":
    (ROOT / "data/native_curios.json").write_text(json.dumps(document(), indent=2) + "\n", encoding="utf-8")
