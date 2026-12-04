"""게임 AI 복제의 가름 실험용 설정(설계 docs/2026-12-04-rule-ai-improvement-design.md §4 RA-0).

`game:t{위협 회피 %}`는 조정 값 대신 그 값을 쓰고, `game:roles`는 유닛 종류마다 위협 회피 %를 다르게 준다(포병 60·중장 0).
토큰이 없으면 지금 게임과 같은 수를 둔다.
"""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import ASSETS  # noqa: E402
from sim.assets import Category  # noqa: E402
from sim.enemy import game_from_name, make_enemy_policy  # noqa: E402
from sim.game_ai import ROLE_THREAT_PERCENT, GameAIPolicy  # noqa: E402
from sim.player import deployment  # noqa: E402
from sim.rules import start_battle  # noqa: E402
from sim.state import new_battle  # noqa: E402

sys.path.insert(0, str(ROOT / "tools"))
from rule_game import terms  # noqa: E402


def enemy_turn_state(stage_name="Combat_LD_P22"):
    from sim.rules import EndTurn, apply
    stage = ASSETS.stage(stage_name)
    loadout = ASSETS.player_loadout()
    state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=0))
    return apply(state, EndTurn())


class NameTests(unittest.TestCase):
    def test_plain_name_keeps_the_asset_values(self):
        policy = game_from_name("game")
        self.assertEqual(policy.weights, GameAIPolicy().weights)
        self.assertEqual(policy.rows, {})
        self.assertEqual(policy.name, "enemy-game-asset")

    def test_threat_token_replaces_one_value(self):
        base = game_from_name("game").weights
        for percent in (0, 60):
            policy = game_from_name(f"game:t{percent}")
            self.assertEqual(policy.weights["threatPercent"], percent)
            self.assertEqual({k: v for k, v in policy.weights.items() if k != "threatPercent"},
                             {k: v for k, v in base.items() if k != "threatPercent"})
            self.assertEqual(policy.name, f"enemy-game-asset:t{percent}")

    def test_roles_token_gives_rows_by_unit_kind(self):
        policy = game_from_name("game:roles")
        self.assertEqual({category: row["threatPercent"] for category, row in policy.rows.items()}, ROLE_THREAT_PERCENT)
        self.assertEqual(policy.weights, GameAIPolicy().weights)       # 줄이 없는 종류는 조정 값 그대로
        self.assertEqual(policy.name, "enemy-game-asset:roles")

    def test_old_options_still_work_together(self):
        policy = game_from_name("game:g0:t60")
        self.assertFalse(policy.precise_gate)
        self.assertEqual(policy.weights["threatPercent"], 60)
        self.assertIsInstance(make_enemy_policy("game:roles"), GameAIPolicy)

    def test_unknown_or_repeated_options_are_refused(self):
        for name in ("game:t", "game:tx", "game:t0:t60", "game:roles:roles", "game:role", "game:t-1"):
            with self.assertRaises(ValueError):
                game_from_name(name)


class RowTests(unittest.TestCase):
    def test_weights_for_picks_the_row_of_the_unit_kind(self):
        state = enemy_turn_state()
        plain, roles = game_from_name("game"), game_from_name("game:roles")
        seen = set()
        for unit in state.living(roles.side):
            category = unit.defn.category
            seen.add(category)
            self.assertIs(plain.weights_for(unit), plain.weights)
            expected = ROLE_THREAT_PERCENT.get(category, plain.weights["threatPercent"])
            self.assertEqual(roles.weights_for(unit)["threatPercent"], expected)
        self.assertTrue({Category.CANNON, Category.HEAVY} <= seen)      # 줄이 걸리는 종류가 있는 판이다

    def test_threat_value_scales_the_risk_term(self):
        facts = {"attackBenefit": 0, "hazardLoss": 0, "threatPermille": 500, "threatLethal": False, "progress": 0,
                 "followup": 0, "nextTurnStrike": 0, "bind": False}
        base = game_from_name("game").weights
        self.assertEqual(terms(facts, base)["playerRisk"], -(base["threatPercent"] * 500 // 100))
        self.assertEqual(terms(facts, game_from_name("game:t0").weights)["playerRisk"], 0)
        self.assertEqual(terms(facts, game_from_name("game:t60").weights)["playerRisk"], -300)

    def test_lethal_cells_use_the_death_trade_value_whatever_the_threat_value(self):
        facts = {"attackBenefit": 0, "hazardLoss": 0, "threatPermille": 1000, "threatLethal": True, "progress": 0,
                 "followup": 0, "nextTurnStrike": 0, "bind": False}
        values = {terms(facts, game_from_name(name).weights)["playerRisk"] for name in ("game", "game:t0", "game:t60")}
        self.assertEqual(len(values), 1)


if __name__ == "__main__":
    unittest.main()
