"""Regression tests for the survival reports. Run with python -m unittest discover -s scripts/balance."""
import io
import unittest
from contextlib import redirect_stdout

import simulate as sim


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
