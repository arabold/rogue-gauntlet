"""Build and install the ordinary body armor and helmets, and the shields that match a suit: `python3 asset-studio/costumes/looks.py <workdir> [--install] [item ...]`.

Each item has a model of its own: a suit (`suits.py`), a piece of headgear (`headgear.py`), a shield (`shields.py`) or a
finished model restyled for its tier (`armor_grades.py`). `--install` writes the worn model to `assets/custom-heroes/armor/` and the pickup, which
is also the inventory icon, to `assets/custom-items/armor/`; a shield has one model for both."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

from core import blender
from core.wearables import ROOT, link_shared_atlas
from costumes.grade_styles import LOOKS

# Item: the suit it wears.
SUITS = {
    "hermit_robe": "hermit_robe", "astrologer_robe": "astrologer_robe", "tidescribe_robe": "scholar_robe",
    "druid_robe": "druid_robe", "regal_vestments": "regal_vestments",
    "studded_brigandine": "studded_brigandine", "emberfall_coat": "hunter_coat", "shadow_garb": "shadow_garb",
    "marauder_mail": "rusty_scales", "war_mail": "war_mail", "dragon_scale_mail": "dragon_hide",
    "oathbreaker_harness": "chieftain_harness",
    "scavenged_plate": "scavenged_plate", "captain_plate": "captain_plate", "reaver_plate": "reaver_plate",
    "gilded_full_plate": "paladin_plate", "blacksteel_full_plate": "black_knight_plate",
}
# Item: the piece of headgear it wears.
HEADGEAR = {
    "briarwood_cowl": "ragged_hood", "ashpath_hood": "ash_wrap", "emberfall_hood": "liripipe_hood",
    "mossrunner_hood": "leaf_hood", "cinderfox_cowl": "winter_hood", "serpentveil_hood": "serpent_hood",
    "windstag_hood": "antler_hood", "bloodthorn_cowl": "thorn_cowl",
    "veil_of_the_eclipse": "eclipse_hood",
    "briar_sage_hat": "patched_hat", "pyromancer_turban": "fire_turban", "midnight_hat": "crescent_hat",
    "boar_hood": "boar_pelt", "winter_wolf_hood": "wolf_pelt", "scarred_bear_hood": "scarred_bear", "frosthorn_skull": "ram_skull",
    "kettle_helm": "rusty_kettle", "horned_helm": "horned_helm", "visored_bascinet": "pointed_visor",
    "winged_helm": "winged_helm", "ironward_cathedral_helm": "crowned_helm",
}
# Item: the shield it is.
SHIELDS = {"shield_dragon_scale": "dragon_shield"}
RESTYLED = {item: item for item in LOOKS}
BUILDERS = {"suits.py": SUITS, "headgear.py": HEADGEAR, "shields.py": SHIELDS, "armor_grades.py": RESTYLED}
# What the inside of a hollow pickup is made of (`armor_display.socket`), unless the suit draws that cell itself.
LINING = {"0,0": "cloth"}
JOBS = 4


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("workdir", type=Path, help="Staging directory")
    parser.add_argument("items", nargs="*", help="Items to build; all by default")
    parser.add_argument("--install", action="store_true", help="Write the game models")
    args = parser.parse_args()
    if unknown := set(args.items) - {item for items in BUILDERS.values() for item in items}:
        parser.error(f"unknown items: {', '.join(sorted(unknown))}")

    work, jobs = args.workdir.resolve(), []
    for script, items in BUILDERS.items():
        names = [model for item, model in items.items() if not args.items or item in args.items]
        jobs += [(script, names[i::JOBS], work / f"{Path(script).stem}{i}") for i in range(JOBS) if names[i::JOBS]]
    with ThreadPoolExecutor(JOBS) as pool:
        list(pool.map(lambda job: blender.run({"output": str(work), "names": job[1]}, job[2], script=HERE / job[0]), jobs))

    if args.install:
        for script, items in BUILDERS.items():
            for item, model in items.items():
                if args.items and item not in args.items:
                    continue
                kinds = json.loads((work / f"{model}.json").read_text())
                if script == "shields.py":
                    link_shared_atlas(work / f"{model}.glb", ROOT / f"assets/custom-items/armor/shield/{item}.glb", kinds)
                    continue
                slot = "body" if (ROOT / f"scenes/items/armor/body/{item}.tres").is_file() else "helmet"
                link_shared_atlas(work / f"{model}.glb", ROOT / f"assets/custom-heroes/armor/{item}.glb", kinds)
                link_shared_atlas(work / f"{model}_display.glb", ROOT / f"assets/custom-items/armor/{slot}/{item}.glb", LINING | kinds)
    print(work)


if __name__ == "__main__":
    main()
