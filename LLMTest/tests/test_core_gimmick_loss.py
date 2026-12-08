"""적 유닛이 전투가 아닌 일로 잃은 체력을 세는 도구(tools/core_gimmick_loss.py)의 시험.

설계 docs/2026-12-08-tac-core-port-design.md §12 H4. 손으로 만든 작은 전투 하나로, 체력이 준 것을 일의 종류로 가르는지 본다.
"""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))

import core_gimmick_loss as tool  # noqa: E402


def unit(uid: int, owner: str, hp: int, area: str = "Field") -> dict:
    return {"id": uid, "owner": owner, "area": area, "hp": hp, "maxHp": 10}


def board(*hps: int) -> list[dict]:
    """적 유닛 셋(번호 11 · 12 · 13)의 체력과 플레이어 유닛 하나. 0이면 필드에서 내린 것으로 둔다."""
    units = [unit(1, "Player", 10)]
    for index, hp in enumerate(hps):
        units.append(unit(11 + index, "Enemy", hp, "Field" if hp > 0 else "Dead"))
    return units


def line(round_number: int, ordinal: int, kind: str, units: list[dict]) -> dict:
    return {"stage": 1122, "script": "Hold", "round": round_number, "ordinal": ordinal, "decision": {"kind": kind}, "units": units}


def action(round_number: int, kind: str, before: list[dict], after: list[dict]) -> dict:
    return {"stage": 1122, "script": "Hold", "round": round_number, "kind": kind, "before": {"units": before}, "after": {"units": after}}


class MeasureTests(unittest.TestCase):
    def setUp(self):
        # 1라운드: 플레이어가 11번을 쳐서 3을 깎는다 → 플레이어 턴 끝에 12번이 1을 잃는다
        #          → 적 이동(13번이 이동 중에 2를 잃는다) → 적 공격(변화 없음) → 적 진영 종료(11번이 기차에 쓰러진다)
        #          (2라운드에 플레이어 행동이 없어서, 그 사이에 12번이 잃은 4도 적 진영 종료에 함께 든다)
        # 2라운드: 적 진영 종료(뒤 사진이 없어 세지 못한다)
        self.player = [action(1, "attack", board(10, 10, 10), board(7, 10, 10))]
        self.decisions = [
            line(1, 1, "Move", board(7, 9, 10)),
            line(1, 2, "Attack", board(7, 9, 8)),
            line(1, 3, "EndEnemyPhase", board(7, 9, 8)),
            line(2, 1, "EndEnemyPhase", board(0, 5, 8)),
        ]

    def test_drops_are_sorted_by_what_happened(self):
        result = tool.measure(self.decisions, self.player)
        self.assertEqual(result["battles"], 1)
        self.assertEqual(dict(result["lost"]), {"player_attack": 3, "player_end": 1, "enemy_move": 2, "enemy_end": 11})
        self.assertEqual(dict(result["died"]), {"enemy_end": 1})

    def test_a_battle_without_player_actions(self):
        # 플레이어 행동이 아예 없는 전투에서는 사진이 적 결정 줄뿐이다. 라운드 사이에 준 것은 enemy_end로 센다.
        result = tool.measure(self.decisions, [])
        self.assertEqual(dict(result["lost"]), {"enemy_move": 2, "enemy_end": 11})

    def test_non_combat_total_and_unit_turns(self):
        result = tool.measure(self.decisions, self.player)
        self.assertEqual(tool.non_combat(result), (14, 1))
        self.assertEqual(result["unit_turns"], 3 + 2)             # 1라운드 적 셋, 2라운드 적 둘
        self.assertEqual(result["stage_lost"], {1122: 14})
        self.assertEqual(result["stage_died"], {1122: 1})


if __name__ == "__main__":
    unittest.main()
