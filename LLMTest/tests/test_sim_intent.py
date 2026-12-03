"""적 AI 의도 평가 지표(설계 docs/2026-12-02-enemy-intent-evaluation-design.md EV5, 계획 EV-a Ta.8).

손 판은 test_sim_rules.battle()로 만든다(players[0]이 메인). 적 유닛은 전투 시작 판에서 Deferred이므로 적 턴으로 넘긴 판
(to_enemy_turn)에서 잰다. 사건은 대부분 손으로 만든 조각이다: 지표는 사건 기록에서 사실을 세고, 엔진을 다시 돌리지 않는다.
유닛 값은 tests/pinned_units.py로 고정된 값이다.
"""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import battle, to_enemy_turn, unit_named  # noqa: E402
from test_sim_playstyle import turn_of  # noqa: E402
from sim.playstyle import (ALL_METRICS, INTENT_METRICS, METRICS, PHASE_METRICS, battle_metrics,  # noqa: E402
                           reach_table, threat_cells)
from sim.playstyle_compare import distinct_wins, intent, judge_intent, persona_letter  # noqa: E402
from sim.look import BLIND_LETTERS, blind_labels, render  # noqa: E402
from sim.rules import apply, legal_attacks  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

RECORD = {"enemy_spawned": 0, "enemy_units_lost": 0}


def pair(row, name):
    return (row[f"{name}_num"], row[f"{name}_den"])


def attack(uid, *targets, kind="attack", damage=5):
    return {"type": kind, "uid": uid, "hits": [{"kind": "unit", "target": t, "damage": damage, "killed": False} for t in targets]}


def move(uid, *cells):
    return {"type": "move", "uid": uid, "path": [list(c) for c in cells]}


class TableTests(unittest.TestCase):
    def test_intent_metrics_stay_out_of_old_table(self):
        # 옛 명령(compare·profile·stages)은 METRICS만 돌아 옛 결과를 그대로 다시 만든다(계획 검증 4)
        self.assertEqual(set(INTENT_METRICS), {"D4", "D5", "D6", "A11", "A12", "B6", "B7", "B8", "C5"})
        self.assertFalse(set(INTENT_METRICS) & set(METRICS))
        # 2026-12-03: 돌입 턴만 센 D1r·D3r(PHASE_METRICS)도 옛 표 밖에 따로 둔다(의도 층 실증 계획 TP-13)
        self.assertEqual(ALL_METRICS, {**METRICS, **INTENT_METRICS, **PHASE_METRICS})

    def test_row_has_columns_for_all_metrics(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (4, 8))]))
        row = battle_metrics(state, [turn_of(state, state, [])], [[]], RECORD)
        for name in ALL_METRICS:
            if name != "Astar":
                self.assertIn(f"{name}_num", row)


class MissedKillTests(unittest.TestCase):
    """D4: 턴 시작에 함께 쳐서 잡을 수 있던 플레이어 유닛이 있었는데 그 턴에 하나도 못 잡았나."""

    def board(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 2)), ("Unit_ShotGun", (0, 0))], [("Unit_Demon", (4, 3))]))
        unit_named(state, "Unit_Akimbo").hp = 1
        return state

    def test_killable_but_not_killed(self):
        state = self.board()
        row = battle_metrics(state, [turn_of(state, state, [])], [[]], RECORD)
        self.assertEqual(pair(row, "D4"), (1, 1))

    def test_killed_counts_as_taken(self):
        state = self.board()
        demon = unit_named(state, "Unit_Demon")
        akimbo = unit_named(state, "Unit_Akimbo")
        action = next(a for a, plan in legal_attacks(state, demon) if any(h.target == akimbo.uid for h in plan.hits))
        end = apply(state, action)
        self.assertFalse(end.units[akimbo.uid].alive)
        row = battle_metrics(state, [turn_of(state, end)], [[(state, action)]], RECORD)
        self.assertEqual(pair(row, "D4"), (0, 1))

    def test_nothing_killable_or_only_fresh_reinforcements(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 2))], [("Unit_Demon", (4, 3))]))     # Akimbo가 한 대에 안 죽음
        self.assertEqual(pair(battle_metrics(state, [turn_of(state, state, [])], [[]], RECORD), "D4"), (0, 0))
        state = self.board()
        unit_named(state, "Unit_Demon").use = ActionUse.DEFERRED          # 방금 온 증원은 그 턴에 칠 수 없다(계획 TP-4)
        self.assertEqual(pair(battle_metrics(state, [turn_of(state, state, [])], [[]], RECORD), "D4"), (0, 0))


class SelfHarmTests(unittest.TestCase):
    """D5: 적 공격이 같은 편 유닛에 피해를 줬거나 적 유닛이 떨어진 턴. 자폭은 세지 않는다."""

    def row(self, segment_of):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadCannon", (4, 6)), ("Unit_Demon", (4, 5))]))
        cannon, demon = unit_named(state, "Unit_UndeadCannon"), unit_named(state, "Unit_Demon")
        akimbo = unit_named(state, "Unit_Akimbo")
        segment = segment_of(cannon.uid, demon.uid, akimbo.uid)
        return pair(battle_metrics(state, [turn_of(state, state, segment)], [[]], RECORD), "D5")

    def test_friendly_hit_and_fall_count(self):
        self.assertEqual(self.row(lambda c, d, a: [attack(c, a, d)]), (1, 1))
        self.assertEqual(self.row(lambda c, d, a: [{"type": "fall", "uid": d, "cell": [4, 5]}]), (1, 1))

    def test_clean_turn_zero_damage_and_self_destruct_do_not(self):
        self.assertEqual(self.row(lambda c, d, a: [attack(c, a)]), (0, 1))
        self.assertEqual(self.row(lambda c, d, a: [attack(c, d, damage=0)]), (0, 1))     # 옮기기만 한 같은 편 대상
        self.assertEqual(self.row(lambda c, d, a: [attack(d, c, kind="self_destruct")]), (0, 1))


class BackAndForthTests(unittest.TestCase):
    """D6: 공격 없이 이어진 두 자기 이동 뒤 처음 칸 1걸음 안으로 돌아오면 왕복."""

    def row(self, first, second, attack_second=False):
        state = to_enemy_turn(battle([("Unit_Akimbo", (8, 0))], [("Unit_Demon", (0, 8))]))
        uid = unit_named(state, "Unit_Demon").uid
        two = [move(uid, *second)] + ([attack(uid, unit_named(state, "Unit_Akimbo").uid)] if attack_second else [])
        turns = [turn_of(state, state, [move(uid, *first)]), turn_of(state, state, two)]
        return pair(battle_metrics(state, turns, [[], []], RECORD), "D6")

    def test_going_out_and_back(self):
        self.assertEqual(self.row([(0, 8), (0, 7), (0, 6)], [(0, 6), (0, 7), (0, 8)]), (1, 1))
        self.assertEqual(self.row([(0, 8), (0, 7), (0, 6)], [(0, 6), (0, 7)]), (1, 1))       # 처음 칸 1걸음 안

    def test_keeps_going(self):
        self.assertEqual(self.row([(0, 8), (0, 7), (0, 6)], [(0, 6), (0, 5), (0, 4)]), (0, 1))

    def test_not_counted(self):
        self.assertEqual(self.row([(0, 8), (0, 7)], [(0, 7), (0, 8)]), (0, 0))                       # 처음 이동 1걸음
        self.assertEqual(self.row([(0, 8), (0, 7), (0, 6)], [(1, 6), (0, 6), (0, 7)]), (0, 0))       # 사이에 밀려남
        self.assertEqual(self.row([(0, 8), (0, 7), (0, 6)], [(0, 6), (0, 7), (0, 8)], True), (0, 0))  # 공격한 턴


class HitShareTests(unittest.TestCase):
    """A11·A12: 플레이어 공격이 그 카테고리를 맞힌 수 ÷ 몫대로라면 맞았을 수(계획 TP-3)."""

    def test_share_against_exposure(self):
        start = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))],
                                     [("Unit_UndeadHeavy", (2, 6)), ("Unit_UndeadCannon", (4, 8)), ("Unit_Demon", (6, 6))]))
        heavy, demon = unit_named(start, "Unit_UndeadHeavy"), unit_named(start, "Unit_Demon")
        akimbo = unit_named(start, "Unit_Akimbo")
        final = start.clone(keep_log=True)
        final.log = [{"type": "turn_begin", "side": "player", "round": 1},
                     attack(akimbo.uid, heavy.uid), attack(akimbo.uid, heavy.uid), attack(akimbo.uid, demon.uid),
                     {"type": "turn_begin", "side": "enemy", "round": 1},
                     attack(demon.uid, akimbo.uid)]                    # 적 턴의 공격은 세지 않는다
        row = battle_metrics(start, [turn_of(start, start, [])], [[]], RECORD, final)
        # 셋이 한 턴씩 살아 있었다: 몫 1/3, 맞힌 수 3 → 몫대로라면 1. HEAVY 2번, CANNON 0번
        self.assertEqual(pair(row, "A11"), (2.0, 1.0))
        self.assertEqual(pair(row, "A12"), (0.0, 1.0))

    def test_no_player_hits(self):
        start = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (2, 6))]))
        final = start.clone(keep_log=True)
        final.log = [{"type": "turn_begin", "side": "player", "round": 1}]
        row = battle_metrics(start, [turn_of(start, start, [])], [[]], RECORD, final)
        self.assertEqual(pair(row, "A11"), (0, 0))
        self.assertEqual(pair(row, "A12"), (0, 0))      # CANNON이 없는 판


class EntryAndWaveTests(unittest.TestCase):
    """B6 첫 진입 동시성, B7 돌입 파도."""

    def test_first_entry_counted_once(self):
        far = to_enemy_turn(battle([("Unit_Akimbo", (0, 0))], [("Unit_Demon", (8, 8)), ("Unit_Demon", (8, 7))], size=(9, 9)))
        near = to_enemy_turn(battle([("Unit_Akimbo", (4, 2))], [("Unit_Demon", (4, 4)), ("Unit_Demon", (8, 8))]))
        handed_far = turn_of(far, far, []).handed
        handed_near = turn_of(near, near, []).handed
        self.assertFalse(any(u.cell in threat_cells(reach_table(handed_far, Side.PLAYER)) for u in handed_far.living(Side.ENEMY)))
        threat = threat_cells(reach_table(handed_near, Side.PLAYER))
        inside = sum(u.cell in threat for u in handed_near.living(Side.ENEMY))
        self.assertTrue(0 < inside < 2)
        turns = [turn_of(far, far, []), turn_of(near, near, []), turn_of(near, near, [])]
        row = battle_metrics(far, turns, [[], [], []], RECORD)
        self.assertEqual(pair(row, "B6"), (inside / 2, 1.0))

    def wave_row(self, second_turn):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (2, 6)), ("Unit_Demon", (6, 6))]))
        one, two = sorted(u.uid for u in state.living(Side.ENEMY))
        akimbo = unit_named(state, "Unit_Akimbo").uid
        turns = [turn_of(state, state, [attack(one, akimbo)])]
        if second_turn is not None:
            turns.append(turn_of(state, state, [attack(uid, akimbo) for uid in second_turn(one, two)]))
        return pair(battle_metrics(state, turns, [[]] * len(turns), RECORD), "B7")

    def test_wave_over_two_turns(self):
        self.assertEqual(self.wave_row(lambda one, two: [two]), (1.0, 1.0))
        self.assertEqual(self.wave_row(lambda one, two: [one]), (0.5, 1.0))
        self.assertEqual(self.wave_row(None), (0.5, 1.0))          # 첫 교전 뒤 적 턴이 없으면 그 턴만


class FocusFireTests(unittest.TestCase):
    """B8: 플레이어 유닛을 맞힌 공격 중 가장 많이 맞은 유닛이 맞은 공격 몫(2번 이상인 턴만, 자폭 빼고)."""

    def row(self, segment_of):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0)), ("Unit_ShotGun", (0, 0))],
                                     [("Unit_Demon", (2, 6)), ("Unit_Demon", (6, 6)), ("Unit_Demon", (4, 6))]))
        enemies = sorted(u.uid for u in state.living(Side.ENEMY))
        players = (unit_named(state, "Unit_Akimbo").uid, unit_named(state, "Unit_ShotGun").uid)
        return pair(battle_metrics(state, [turn_of(state, state, segment_of(enemies, players))], [[]], RECORD), "B8")

    def test_concentration(self):
        self.assertEqual(self.row(lambda e, p: [attack(e[0], p[0]), attack(e[1], p[0]), attack(e[2], p[1])]), (round(2 / 3, 4), 1.0))   # 판 기록은 넷째 자리까지
        self.assertEqual(self.row(lambda e, p: [attack(e[0], p[0]), attack(e[1], p[0])]), (1.0, 1.0))

    def test_needs_two_attacks_and_skips_self_destruct(self):
        self.assertEqual(self.row(lambda e, p: [attack(e[0], p[0])]), (0, 0))
        self.assertEqual(self.row(lambda e, p: [attack(e[0], p[0]), attack(e[1], p[1], kind="self_destruct")]), (0, 0))


class ExchangeTests(unittest.TestCase):
    """C5: 적이 준 정규화 피해 ÷ 받은 정규화 피해(공격·처치 연쇄·자폭, 같은 편 피해 빼고)."""

    def test_normalized_exchange(self):
        start = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (4, 6)), ("Unit_UndeadCannon", (2, 6))]))
        akimbo, demon = unit_named(start, "Unit_Akimbo"), unit_named(start, "Unit_Demon")
        cannon = unit_named(start, "Unit_UndeadCannon")
        a, d = akimbo.max_hp, demon.max_hp
        final = start.clone(keep_log=True)
        final.log = [
            {"type": "attack", "uid": akimbo.uid, "hits": [{"kind": "unit", "target": demon.uid, "name": demon.name,
                                                            "hp": [d, 0], "killed": True}]},
            {"type": "attack", "uid": demon.uid, "hits": [{"kind": "unit", "target": akimbo.uid, "name": akimbo.name,
                                                           "hp": [a, a // 2], "killed": False}]},
            {"type": "attack", "uid": cannon.uid, "hits": [{"kind": "unit", "target": demon.uid, "name": demon.name,
                                                            "hp": [d, d - 1], "killed": False}]},      # 같은 편: 빼기
            {"type": "self_destruct", "uid": demon.uid, "hits": [{"target": akimbo.uid, "name": akimbo.name,
                                                                  "hp": [a // 2, a // 2 - 1]}]},      # kind 칸 없음
        ]
        row = battle_metrics(start, [turn_of(start, start, [])], [[]], RECORD, final)
        dealt = (a - a // 2) / a + 1 / a
        num, den = pair(row, "C5")
        self.assertAlmostEqual(num, round(dealt, 4), places=4)
        self.assertEqual(den, 1.0)

    def test_no_damage_received_is_skipped(self):
        start = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (4, 6))]))
        final = start.clone(keep_log=True)
        final.log = []
        self.assertEqual(pair(battle_metrics(start, [turn_of(start, start, [])], [[]], RECORD, final), "C5"), (0, 0))


# ---------------------------------------------------------------- 판정(계획 EV-c Tc.5)
STAGES = [f"Combat_LD_P{20 + i}" for i in range(15)]
DEFAULTS = {"D1": 0.1, "D2": 0.0, "D3": 0.9, "D4": 0.2, "D5": 0.0, "D6": 0.0}


def table(tag, **spec):
    """15판 × 상대 하나 × 씨앗 하나의 가짜 판 기록. spec = 지표 → 값 또는 15판 값 목록. 정하지 않은 지표는 DEFAULTS·0.5."""
    rows = {}
    for i, stage in enumerate(STAGES):
        row = {"game": f"{tag}{i}", "outcome": "enemy_win", "turns": "3", "idle_turns": "0", "attacks": "5", "streak": "0",
               "Astar": ""}
        for name in ALL_METRICS:
            if name == "Astar":
                continue
            v = spec.get(name, DEFAULTS.get(name, 0.5))
            row[f"{name}_num"] = str(v[i] if isinstance(v, list) else v)
            row[f"{name}_den"] = "1"
        rows[(stage, 0, "p")] = row
    return rows


def shared(verdict, name):
    return next(item for item in verdict["shared"] if item["name"] == name)


def core(verdict, name):
    return next(item for item in verdict["core"] if item["name"] == name)


class JudgeTests(unittest.TestCase):
    def test_persona_letter(self):
        self.assertEqual([persona_letter(n) for n in ("A_x1h1", "B", "C-p1", "기준", "복제", "Ax")], ["A", "B", "C", None, None, None])

    def test_shared_needs_line_on_every_stage_and_not_worse(self):
        base = table("b")
        worse = judge_intent(base, table("n", D1=0.2), None)            # 선 0.35 안이지만 15묶음 모두 나빠짐
        self.assertTrue(shared(worse, "D1")["line_ok"])
        self.assertFalse(shared(worse, "D1")["ok"])
        one_stage = judge_intent(base, table("n", D1=[0.4] + [0.1] * 14), None)     # 한 판만 선 밖, 뚜렷이 나빠지지는 않음
        self.assertFalse(shared(one_stage, "D1")["line_ok"])
        self.assertTrue(shared(one_stage, "D1")["not_worse"])
        no_line = judge_intent(base, table("n", D4=0.9), None)        # D4: 선은 없고, 15묶음 모두 나빠지면 걸림
        self.assertTrue(shared(no_line, "D4")["line_ok"])
        self.assertFalse(shared(no_line, "D4")["ok"])
        same = judge_intent(table("b", D4=0.9), table("n", D4=0.9), None)
        self.assertTrue(shared(same, "D4")["ok"])

    def test_stage_without_value_is_not_a_miss(self):
        new = table("n")
        new[(STAGES[3], 0, "p")]["D6_den"] = "0"                        # 그 판에는 왕복을 셀 이동이 없었다
        new[(STAGES[3], 0, "p")]["D6_num"] = "0"
        item = shared(judge_intent(table("b"), new, None), "D6")
        self.assertTrue(item["line_ok"])
        self.assertEqual(item["met"][:2], (14, 14))

    def test_core_outside_needs_movement_and_twelve_stages(self):
        base = table("b", B1=3.0)                                     # 기준이 선(≤ 2.53) 밖
        moved = judge_intent(base, table("n", B1=2.0), "B")
        self.assertFalse(core(moved, "B1")["inside"])
        self.assertTrue(core(moved, "B1")["ok"])
        twelve = judge_intent(base, table("n", B1=[2.0] * 12 + [3.0] * 3), "B")
        self.assertTrue(core(twelve, "B1")["ok"])
        eleven = judge_intent(base, table("n", B1=[2.0] * 11 + [3.0] * 4), "B")
        self.assertFalse(core(eleven, "B1")["new"]["ok"])
        self.assertFalse(core(eleven, "B1")["ok"])

    def test_core_inside_only_needs_not_worse(self):
        base = table("b", A7=0.98)                                    # 기준이 이미 선(≥ 0.95) 안
        kept = judge_intent(base, table("n", A7=0.98), "A")
        self.assertTrue(core(kept, "A7")["inside"])
        self.assertTrue(core(kept, "A7")["ok"])                       # 움직이지 않아도 통과
        slipped = judge_intent(base, table("n", A7=0.96), "A")
        self.assertTrue(core(slipped, "A7")["new"]["ok"])             # 선은 넘지만
        self.assertFalse(core(slipped, "A7")["ok"])                   # 15묶음 모두 나빠져 걸림

    def test_distinct_uses_mean_rank_for_two_representatives(self):
        # 값 그대로 평균이면 A(0.4·2.0 → 1.2)가 이기지만, 지표별 순위 평균은 B(1·2 → 1.5)가 A(3·1 → 2)보다 앞선다(Q-EVb4)
        base = table("b", A9=0.35, A11=0.8)
        named = [("A_x", table("a", A9=0.4, A11=2.0)), ("B_y", table("bb", A9=0.9, A11=1.1)), ("C_z", table("c", A9=0.5, A11=1.05))]
        result = distinct_wins("A_x", named, base)
        self.assertEqual((result["wins"], result["total"], result["ok"]), (0, 15, False))
        named[0] = ("A_x", table("a", A9=0.95, A11=2.0))
        self.assertEqual(distinct_wins("A_x", named, base)["wins"], 15)

    def test_distinct_needs_every_persona(self):
        base = table("b")
        result = distinct_wins("B_y", [("A_x", table("a")), ("B_y", table("bb"))], base)
        self.assertFalse(result["ok"])
        self.assertIn("판정 못함", result["note"])

    def test_intent_passes_only_with_everything(self):
        base = table("b")
        named = [("기준", base), ("복제", table("g")),
                 ("A_x", table("a")), ("B_y", table("bb")), ("C_z", table("c"))]
        result = intent(named)
        self.assertNotIn("passed", result["columns"]["복제"])          # 복제는 값만
        self.assertFalse(result["columns"]["B_y"]["passed"])           # 기준과 같아 밖 항목이 움직이지 않음


# ---------------------------------------------------------------- 눈 점검(계획 EV-d Td.1)
class BlindTests(unittest.TestCase):
    def runs(self):
        start = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (4, 6))]))
        record = {"outcome": "enemy_win", "rounds": 7}
        return [(name, record, [(1, start, start, [])]) for name in ("기준", "A_x1h1", "B_j1u1", "C_p1y1")]

    def test_labels_are_a_shuffle_of_letters(self):
        import random
        labels = blind_labels(["기준", "A", "B", "C"], random.Random(3))
        self.assertEqual(sorted(labels.values()), list(BLIND_LETTERS))
        self.assertEqual(blind_labels(["기준", "A", "B", "C"], random.Random(3)), labels)     # 씨앗이 같으면 같은 답
        with self.assertRaises(ValueError):
            blind_labels(list("abcde"), random.Random(0))

    def test_blind_render_hides_names_and_results(self):
        runs = self.runs()
        labels = {"기준": "Y", "A_x1h1": "W", "B_j1u1": "Z", "C_p1y1": "X"}
        text = render("Combat_LD_P22", 1, "plan8:c1", runs, 1, labels)
        for hidden in ("기준", "A_x1h1", "B_j1u1", "C_p1y1", "결과", "enemy_win", "7라운드"):
            self.assertNotIn(hidden, text.split("판정(적어")[0])      # 질문 줄 전까지 이름·결과가 없다
        blocks = [line for line in text.splitlines() if "적 턴 끝" in line][0]
        self.assertLess(blocks.index("W ·"), blocks.index("X ·"))   # 글자 순으로 놓는다
        self.assertIn("답: W = , X = , Y = , Z = ", text)

    def test_open_render_keeps_names_and_results(self):
        text = render("Combat_LD_P22", 1, "plan8:c1", self.runs(), 1)
        self.assertIn("결과: 기준 enemy_win(7라운드)", text)
        self.assertNotIn("답:", text)


if __name__ == "__main__":
    unittest.main()
