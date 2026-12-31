"""Tests for reading playtest logs. Run with python -m unittest discover -s scripts/balance."""
import json
import tempfile
import unittest
from pathlib import Path

import simulate as S

HERO, RAT = "/root/Main/Level/RuntimeWorld/Player", "/root/Main/Level/RuntimeWorld/@CharacterBody3D@12"


class PlaytestTest(unittest.TestCase):
    def read(self, hits):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "log.jsonl"
            path.write_text("\n".join(json.dumps(dict(event="damage.resolved", time=i, **hit)) for i, hit in enumerate(hits)))
            return S.read_fights(path)[0]

    def test_a_monster_that_never_died_is_named_by_its_hits(self):
        hits = [dict(actor=f"{RAT}/HurtBox", data=dict(owner=HERO, target_id="rat", damage=4)),
                dict(actor=f"{HERO}/HurtBox", data=dict(owner=RAT, source_id="rat", target_id=None, damage=6))]
        self.assertEqual([(f["name"], f["contacts"], f["dealt"]) for f in self.read(hits)], [("Plague Rat", 1, 6)])

    def test_effects_that_outlive_their_makers_stay_apart(self):
        hits = [dict(actor=f"{HERO}/HurtBox", data=dict(owner="", source_id=source, target_id=None, damage=damage))
                for source, damage in (("rat", 2), ("imp", 5), ("rat", 2))]
        self.assertEqual([(f["name"], f["dealt"], f["lingering"]) for f in self.read(hits)],
                         [("Plague Rat", 4, True), ("Imp", 5, True)])

    def test_spoiled_food_is_no_monster(self):
        food = "res://scenes/items/food/food/food_meat_raw.tres"
        self.assertEqual(self.read([dict(actor=f"{HERO}/HurtBox", data=dict(owner="", cause="Item", source_id=food, damage=16))]), [])


if __name__ == "__main__":
    unittest.main()
