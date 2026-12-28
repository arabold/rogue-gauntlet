"""Tests for reading playtest logs. Run with python -m unittest discover -s scripts/balance."""
import json
import tempfile
import unittest
from pathlib import Path

import simulate as S

HERO, RAT = "/root/Main/Level/RuntimeWorld/Player", "/root/Main/Level/RuntimeWorld/@CharacterBody3D@12"


class PlaytestTest(unittest.TestCase):
    def test_a_monster_that_never_died_is_named_by_its_hits(self):
        hits = [dict(actor=f"{RAT}/HurtBox", data=dict(owner=HERO, target_id="rat", damage=4)),
                dict(actor=f"{HERO}/HurtBox", data=dict(owner=RAT, source_id="rat", target_id=None, damage=6))]
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "log.jsonl"
            path.write_text("\n".join(json.dumps(dict(event="damage.resolved", time=i, **hit)) for i, hit in enumerate(hits)))
            fights, _, _ = S.read_fights(path)
        self.assertEqual([(f["name"], f["contacts"], f["dealt"]) for f in fights], [("Plague Rat", 1, 6)])


if __name__ == "__main__":
    unittest.main()
