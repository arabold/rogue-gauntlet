"""Regression tests for the survival reports. Run with python -m unittest discover -s scripts/balance."""
import io
import random
import unittest
from contextlib import redirect_stdout
from dataclasses import replace

import simulate as sim


class RageTest(unittest.TestCase):
    def test_rage_spares_the_barbarian_health_against_a_melee_pack(self):
        """Melee monsters close in by themselves, so the hero works up a rage without walking up to anyone."""
        hero, monster = sim.M.hero("barbarian", 3), sim.M.monster("standard", 3)
        skill = dict(sim.P.SKILL[sim.P.REFERENCE_SKILL], move=1.0)  # a player who always thinks of it

        def lost(move):
            h, total = replace(hero, move=move), 0.0
            for seed in range(200):
                state = dict(hp=1e6, potions=[])
                sim.fight(h, state, [monster] * 3, skill, random.Random(seed))
                total += 1e6 - state["hp"]
            return total
        self.assertLess(lost("war_cry"), 0.97 * lost(None))


class SurvivalParityTest(unittest.TestCase):
    def test_a_death_on_the_gatekeeper_floor_does_not_clear_the_realm(self):
        first = sim.GATEKEEPER_DEPTHS[0]
        last = sim.P.DEPTHS
        runs = [first, first + 1, last, last + 1]
        rows = list(sim.survival_parity({name: runs for name in sim.CLASS_NAMES}))
        self.assertEqual([gate for gate, *_ in rows], sim.GATEKEEPER_DEPTHS)
        self.assertEqual(rows[0][1], .75)
        self.assertEqual(sim.arrival(runs, last), .5)
        self.assertEqual(rows[-1][1], .25)
        self.assertEqual(sim.milestone(last + 1), "victory")

    def test_five_points_is_inclusive_and_reference_does_not_count(self):
        # The four rates average 50%. The reference hero wins every run.
        rates = dict(knight=45, barbarian=55, rogue=56, mage=44, reference=100)
        reached = {name: [sim.P.VICTORY] * wins + [1] * (100 - wins) for name, wins in rates.items()}
        for _, mean, _, outside in sim.survival_parity(reached):
            self.assertEqual(mean, .5)
            self.assertCountEqual(outside, ["rogue", "mage"])

    def test_partial_class_selection_cannot_pass_parity(self):
        with redirect_stdout(io.StringIO()) as output:
            sim.report_survival_parity({"knight": [sim.P.VICTORY]})
        self.assertIn("skipped", output.getvalue())
