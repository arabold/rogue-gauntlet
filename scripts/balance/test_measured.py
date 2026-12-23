"""Tests for the measured threat bookkeeping. Run with python -m unittest discover -s scripts/balance."""
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import measured as X


class MeasuredTest(unittest.TestCase):
    def measure(self, folder, **options):
        """Measures the rat with a stand-in for the game, returning the measured parties and the trials it was given."""
        played = []

        def play(trials):
            played.extend(trials)
            return [dict(Seconds=10, Killed=trial["Hit"] > 0, Damage=20 + trial["Seed"], Kinds={"DirectMelee": [5, 20]},
                         Sources={"res://scenes/enemies/rat/rat.tscn": 20}) for trial in trials]

        with mock.patch.object(X, "PATH", Path(folder) / "m.json"), mock.patch.object(X, "_play", play):
            return X.measure(["Plague Rat"], seeds=2, **options), X.load(), X.stale(), played

    def test_a_measured_party_is_not_measured_again_until_asked(self):
        with tempfile.TemporaryDirectory() as folder:
            keys, saved, stale, played = self.measure(folder)
            self.assertEqual(keys, ["rat"])
            self.assertNotIn("rat", stale)
            self.assertEqual(saved["rat"]["phases"][0]["dps"], 2.15)
            self.assertEqual([f["speed"] for f in saved["rat"]["fights"]], list(X.SPEEDS))
            self.assertEqual(len(played), 2 * 2 + 2 * len(X.SPEEDS))
            self.assertEqual(self.measure(folder)[0], [])
            self.assertEqual(self.measure(folder, everything=True)[0], ["rat"])

    def test_every_health_phase_of_a_gatekeeper_is_its_own_trial(self):
        key, party = next((k, p) for k, p in X.parties().items() if k == "forsaken_warden")
        leads = [t["LeadHealth"] for t in X._trials(party["scenes"], 1) if t["Hit"] == 0 and not t["Approach"]]
        shares = X.phase_shares(party["scenes"][0])
        self.assertEqual(len(leads), 3)
        self.assertTrue(all(lead <= share for lead, share in zip(leads, shares)))

    def test_every_catalog_pack_is_a_party_with_its_escorts(self):
        names = {name for party in X.parties().values() for name in party["names"]}
        self.assertIn("skeleton_warband", names)
        self.assertGreater(len(X.parties()["forsaken_warden+skeleton_minion+skeleton_minion"]["scenes"]), 1)

    def test_a_party_is_priced_against_the_typical_standard_fight(self):
        parties = {key: dict(scenes=[key], names=[key]) for key in ("standard", "double", "harmless")}
        fights = {"standard": (40, 20, 10), "double": (80, 40, 20), "harmless": (0, 0, 0)}
        measured = {key: dict(fights=[dict(taken=taken) for taken in fights[key]]) for key in parties}
        roles = {"standard": "standard", "double": "brute", "harmless": "caster"}
        with mock.patch.object(X, "parties", lambda: parties), mock.patch.object(X, "load", lambda: measured), \
                mock.patch.object(X, "balance_depth", lambda scenes: 8.0), \
                mock.patch.object(X.C, "_member", lambda scene: (scene, roles[scene])):
            prices = X.prices.__wrapped__()
        self.assertAlmostEqual(prices["standard"]["cost"], 1)
        self.assertAlmostEqual(prices["standard"]["level"], 8)
        self.assertAlmostEqual(prices["double"]["cost"], 2)
        # What the game charges on the party's own depth (ThreatProfile.Cost) is the measured cost again.
        self.assertAlmostEqual(X.M.cost_growth() ** (prices["double"]["level"] - 8), 2)
        self.assertEqual(prices["harmless"]["cost"], X.MINIMUM_COST)

    def test_derive_writes_only_amounts_into_monsters(self):
        """Timing, movement and moves are authored (docs/balance-model.md, "Authored, derived, measured")."""
        written = {value.key for value in X.C.monsters().values if value.file.script_class != "ThreatProfile"}
        self.assertEqual(written,
                         {"MaxHealth", "Armor", "MinDamage", "MaxDamage", "MaxPoise", "BreakGrowth", "BreakMemory"})
        self.assertEqual({v.key for v in X.C.threat().values}, {"ThreatLevel"})

    def test_the_game_holds_the_measured_threat(self):
        group = X.C.threat()
        self.assertEqual([note for note in group.notes], [])
        self.assertEqual([value.item for value in group.values if abs(value.current - value.target) > 0.011], [])
