"""PR-a의 곁 확인: 플레이어 턴에 체력이 줄었는데 공격(attack)의 대상 목록에 없던 우리 유닛은 무엇에 맞았나. 읽기만 한다.

pred_collect.py와 같은 전투(새 룰 tac × 상대 × 일반 15판)를 다시 돌리고, 적이 턴을 넘긴 뒤부터 플레이어가 턴을 넘기기
직전까지의 전투 기록에서 그 유닛이 나오는 줄의 종류를 센다.

사용(LLMTest에서): python results/playstyle/20261210_pred/pred_cause_check.py <씨앗> <상대,상대>
"""
from collections import Counter
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply, start_battle  # noqa: E402
from sim.run import DEFAULT_STAGES, MAX_ACTIONS_PER_TURN  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.tac_ai import tac_from_name  # noqa: E402
from sim.targeting import Side  # noqa: E402


def mentions(entry, uid):
    """그 기록 줄이 그 유닛을 가리키나(대상 쪽으로)."""
    if entry["type"] == "attack":
        return any(h.get("kind") == "unit" and h["target"] == uid for h in entry["hits"])
    if entry["type"] == "kill_chain":
        return entry.get("hit", {}).get("target") == uid
    if entry["type"] in ("move", "turn_begin", "turn_end", "outcome", "reinforce"):
        return False
    return uid in (entry.get("uid"), entry.get("target")) or uid in entry.get("uids", [])


def main():
    seed, players = int(sys.argv[1]), sys.argv[2].split(",")
    assets = GameAssets()
    causes, lost_units, attack_only = Counter(), 0, 0
    for stage_name in DEFAULT_STAGES:
        for player in players:
            stage = assets.stage(stage_name)
            loadout = assets.player_loadout()
            state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
            policies = {Side.PLAYER: make_player_policy(player), Side.ENEMY: tac_from_name("tac")}
            for policy in policies.values():
                policy.begin_battle(seed)
            mark, before, count = None, {}, 0
            while state.outcome is None and state.round <= 20:
                side = state.turn_side
                action = policies[side].act(state)
                count += 1
                if count > MAX_ACTIONS_PER_TURN and not isinstance(action, EndTurn):
                    action = EndTurn()
                if isinstance(action, EndTurn) and side is Side.PLAYER and mark is not None:
                    entries = state.log[mark:]
                    for uid, hp in before.items():
                        if max(0, state.units[uid].hp) >= hp:
                            continue
                        lost_units += 1
                        kinds = sorted({e["type"] for e in entries if mentions(e, uid)})
                        if "attack" in kinds:
                            attack_only += 1
                        else:
                            causes[" + ".join(kinds) or "기록에 없음"] += 1
                    mark = None
                state = apply(state, action)
                if isinstance(action, EndTurn):
                    count = 0
                    if side is Side.ENEMY and state.outcome is None and state.round <= 20:
                        mark = len(state.log)
                        before = {u.uid: u.hp for u in state.living(Side.ENEMY)}
    print(f"# 씨앗 {seed}, 상대 {', '.join(players)}: 플레이어 턴에 체력이 준 우리 유닛 {lost_units}개")
    print(f"- 공격(attack)의 대상 목록에 있던 것: {attack_only}")
    print(f"- 대상 목록에 없던 것: {sum(causes.values())}")
    for name, value in causes.most_common():
        print(f"  - {name}: {value}")


if __name__ == "__main__":
    main()
