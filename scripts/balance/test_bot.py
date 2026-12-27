"""Tests for the hero bot's bookkeeping. Run with python -m unittest discover -s scripts/balance."""
import json
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import bot as B


def attack(name, landed):
    return dict(name=name, landed=landed)


class BotTest(unittest.TestCase):
    def test_playtests_from_before_the_current_rules_are_left_out(self):
        old, new = "playtest-2026-11-14T12-23-00.jsonl", "playtest-2026-11-14T14-18-00.jsonl"
        self.assertEqual([path.name for path in B.recordings([new, old])], [new])

    def test_check_compares_only_monsters_people_met_often_enough(self):
        people = [attack("Rat", i < 6) for i in range(10)] + [attack("Ghoul", True)]
        fights = [dict(Monsters=[attack("Rat", True), attack("Rat", False), attack("Ghoul", False)])]
        with mock.patch.object(B, "read", return_value=people), mock.patch.object(B, "play", return_value=fights):
            (row,) = B.check([], 1)
        self.assertEqual((row[0], row[1], row[4], row[5]), ("Rat", 10, 2, 0.5))
        self.assertAlmostEqual(row[2], 0.4)

    def test_an_attack_names_a_monster_that_never_dies(self):
        attack = dict(monster="Skeleton Minion", execution=1, execution_source=7, homing=False, delivery="DirectMelee",
                      contact_start=0.3, duration=1.0, style="Slash")
        record = dict(event="attack.started", actor="/root/Level/@CharacterBody3D@12/AttackController", time=1.0, data=attack)
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "trace.jsonl"
            path.write_text(json.dumps(record) + "\n")
            (read,) = B.read([path])
        self.assertEqual(read["name"], "Skeleton Minion")

    def test_a_class_move_is_worth_the_health_it_saves_up_to_a_full_bar(self):
        def fight(move, lost):
            return dict(kit=("mage", "wand"), move=move, lost=lost, seconds=4.0)
        (row,) = B.worth([fight(True, [0.2, 0.4]), fight(False, [0.4, 3.0])])
        self.assertAlmostEqual(row["saved"], 0.4)
        self.assertEqual((row["died"], row["moved_died"]), (0.5, 0.0))


if __name__ == "__main__":
    unittest.main()
