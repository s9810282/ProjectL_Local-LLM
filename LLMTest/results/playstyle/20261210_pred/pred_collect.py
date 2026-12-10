"""상대 턴 예측 관문 실험(PR-a)의 판 모으기. 설계 docs/2026-12-10-llm-opponent-turn-prediction-gate-design.md.

새 룰 tac(기준)으로 전투를 돌리면서, 적이 턴을 넘긴 직후의 판마다 다음을 한 줄(JSON)로 남긴다.
엔진 · 정책 코드(sim/)는 고치지 않는다. 읽기만 한다.

  사실      우리(적 편) 유닛마다: 닿는 상대 수(reach), 새 룰의 손실 어림(lost ‰), 합으로 잡히는가(lethal),
            상대 포병의 한 방에 함께 덮이는 다른 우리 유닛 수(blastWith), 닿는 상대마다의 예상 피해(reachedBy).
            모두 새 룰이 "제자리에 선다" 후보에 매기는 값 그대로다(_Context.loss · together, class_reach, estimate).
  상대 모델  플레이어 자리에 smart를 놓고 그 판에서 플레이어 턴을 끝까지 둬 본 뒤 유닛마다 잃은 체력 몫(model).
            실제 상대(rush · plan8:…)와 다른 정책이다. 기준선 K4의 재료다.
  정답      이어진 실제 플레이어 턴에서 유닛마다 잃은 체력 몫(actual), 맞음(hit = 체력이 줄었다), 쓰러짐(killed),
            공격의 대상이 됐나(targeted), 친 상대의 병종(hitBy).

체력은 플레이어가 턴을 넘기기 직전에 잰다(턴 경계의 회복 · 증원 · 무너짐을 넣지 않는다). 상대 모델도 같게 잰다.
플레이어 턴 도중에 전투가 끝난 턴은 남기지 않는다. 우리 유닛이 하나뿐인 판도 남긴다(지난 턴 기록에 쓴다. 지표에서는 뺀다).

사용(LLMTest에서): python results/playstyle/20261210_pred/pred_collect.py <씨앗> <상대,상대> <출력 jsonl> [--verify] [--stages=P22,P25]
  --verify  같은 판을 sim/run.py의 run_battle로 한 번 더 돌려 결과와 라운드가 같은지 본다(판을 읽는 일이 전투를 바꾸지 않았는가).
  --stages  연기 확인용. 없으면 일반 15판 전부다.
출력 파일이 이미 있으면 멈춘다(결과를 덮어쓰지 않는다).
"""
from pathlib import Path
import json
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.player import SmartPlayerPolicy, deployment, make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply, start_battle  # noqa: E402
from sim.run import DEFAULT_STAGES, MAX_ACTIONS_PER_TURN, run_battle  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.tac_ai import _Context, class_reach, estimate, tac_from_name  # noqa: E402
from sim.targeting import Side  # noqa: E402

MAX_ROUNDS = 20


def kind(unit):
    return unit.defn.category.name.lower()


def snapshot(reader, state):
    """적이 턴을 넘긴 직후의 판. reader = 사실을 읽는 데만 쓰는 기준 tac 정책(전투를 두는 정책과 다른 객체)."""
    reaches = class_reach(state, Side.PLAYER)
    units = []
    for unit in sorted(state.living(Side.ENEMY), key=lambda u: u.uid):
        context = _Context(reader, state, unit, reaches)
        _, facts = context.loss(state, unit.cell)
        _, shared = context.together(state, unit.cell)
        reached = []
        for reach in reaches:
            percent = reach.cells.get(unit.cell, 0)
            if percent <= 0:
                continue
            damage = estimate(state, reach.unit, unit.uid, percent)
            if damage <= 0:
                continue
            reached.append({"by": reach.unit.uid, "damage": damage, "kills": damage >= unit.hp})
        if len(reached) != facts["reach"]:
            raise SystemExit(f"닿는 상대 수가 새 룰의 사실과 다릅니다: {unit.name} {len(reached)} != {facts['reach']}")
        units.append({"uid": unit.uid, "name": unit.name, "kind": kind(unit), "hp": unit.hp, "maxHp": unit.max_hp,
                      "victoryTarget": bool(unit.victory_target), "reach": facts["reach"], "lost": facts["lost"],
                      "lethal": bool(facts["lethal"]), "blastWith": shared, "reachedBy": reached})
    armed = {reach.unit.uid for reach in reaches}
    players = [{"uid": u.uid, "name": u.name, "kind": kind(u), "hp": u.hp, "maxHp": u.max_hp, "main": bool(u.is_main),
                "armed": u.uid in armed}
               for u in sorted(state.living(Side.PLAYER), key=lambda u: u.uid)]
    hq = next((s for s in state.structures.values() if s.alive and s.side is Side.ENEMY), None)
    base = None
    if hq is not None:
        base = {"hp": hq.hp, "maxHp": hq.max_hp,
                "reachedBy": [reach.unit.uid for reach in reaches if any(reach.cells.get(c, 0) > 0 for c in hq.cells)]}
    return {"round": state.round, "units": units, "players": players, "hq": base}


def model_turn(state, seed):
    """상대 모델(smart)로 플레이어 턴을 끝까지 둬 본 판. 턴을 넘기기 직전의 판을 돌려준다(전투가 끝났으면 끝난 판)."""
    policy = SmartPlayerPolicy()
    policy.begin_battle(seed)
    probe, count = state, 0
    while probe.outcome is None:
        action = policy.act(probe)
        count += 1
        if isinstance(action, EndTurn) or count > MAX_ACTIONS_PER_TURN:
            break
        probe = apply(probe, action)
    return probe


def lost_share(row, world):
    unit = world.units.get(row["uid"])
    after = max(0, unit.hp) if unit is not None else 0
    return round((row["hp"] - after) / row["maxHp"], 4), after <= 0


def play(stage, assets, player_name, seed):
    loadout = assets.player_loadout()
    state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
    enemy, reader = tac_from_name("tac"), tac_from_name("tac")
    policies = {Side.PLAYER: make_player_policy(player_name), Side.ENEMY: enemy}
    for policy in policies.values():
        policy.begin_battle(seed)
    boards, pending, mark, turn_actions, turns = [], None, 0, 0, 0
    while state.outcome is None and state.round <= MAX_ROUNDS:
        side = state.turn_side
        action = policies[side].act(state)
        turn_actions += 1
        if turn_actions > MAX_ACTIONS_PER_TURN and not isinstance(action, EndTurn):
            action = EndTurn()
        if isinstance(action, EndTurn) and side is Side.PLAYER and pending is not None:
            # 플레이어가 턴을 넘기기 직전: 정답을 잰다
            # targeted = 공격(attack)의 대상 목록에 있었나. chained = 처치 연쇄의 추가 타격을 받았나.
            # hitBy = 그 유닛을 친(또는 끌어온) 상대의 병종. 2026-12-10 PR-b에서 처치 연쇄와 끌어오기를 더했다
            # (지난 턴 기록에 "누가 쳤나"를 적기 위해서다. 사실 · 상대 모델 · 정답의 값은 바뀌지 않는다).
            struck, attacked, chained = {}, set(), set()
            for entry in state.log[mark:]:
                attacker = state.units.get(entry.get("uid"))
                if attacker is None or attacker.side is not Side.PLAYER:
                    continue
                if entry["type"] == "attack":
                    for hit in entry["hits"]:
                        if hit.get("kind") == "unit":
                            struck.setdefault(hit["target"], []).append(kind(attacker))
                            attacked.add(hit["target"])
                elif entry["type"] == "kill_chain":
                    target = entry.get("hit", {}).get("target")
                    struck.setdefault(target, []).append(kind(attacker))
                    chained.add(target)
                elif entry["type"] == "pull":
                    struck.setdefault(entry.get("target"), []).append(kind(attacker))
            for row in pending["units"]:
                row["actual"], row["killed"] = lost_share(row, state)
                row["hit"] = row["actual"] > 0
                row["targeted"] = row["uid"] in attacked
                row["chained"] = row["uid"] in chained
                row["hitBy"] = struck.get(row["uid"], [])
            boards.append(pending)
            pending = None
        state = apply(state, action)
        if not isinstance(action, EndTurn):
            continue
        turn_actions = 0
        if side is Side.ENEMY and state.outcome is None and state.round <= MAX_ROUNDS:
            turns += 1
            pending, mark = snapshot(reader, state), len(state.log)
            world = model_turn(state, seed)
            for row in pending["units"]:
                row["model"], _ = lost_share(row, world)
            pending.update(seed=seed, stage=stage.name, player=player_name, turn=turns)
    outcome = state.outcome.value if state.outcome is not None else "timeout"
    return boards, {"stage": stage.name, "player": player_name, "seed": seed, "outcome": outcome,
                    "rounds": min(state.round, MAX_ROUNDS), "enemyTurns": turns, "boards": len(boards)}


def main():
    seed, players, out = int(sys.argv[1]), sys.argv[2].split(","), Path(sys.argv[3])
    extra = sys.argv[4:]
    verify = "--verify" in extra
    stages = DEFAULT_STAGES          # --stages=P22,P25 는 연기 확인용이다(측정은 일반 15판 전부)
    for item in extra:
        if item.startswith("--stages="):
            stages = [f"Combat_LD_{name}" for name in item.split("=", 1)[1].split(",")]
    if out.exists():
        raise SystemExit(f"출력 파일이 이미 있습니다: {out}")
    assets = GameAssets()
    started = time.perf_counter()
    rows, battles = [], []
    for stage_name in stages:
        for player in players:
            boards, battle = play(assets.stage(stage_name), assets, player, seed)
            rows += boards
            battles.append(battle)
    with out.open("w", encoding="utf-8", newline="\n") as handle:
        for row in rows:
            handle.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")
    print(f"# 판 모으기: 씨앗 {seed}, 상대 {', '.join(players)}, 전투 {len(battles)}판, 판 {len(rows)}개, "
          f"{time.perf_counter() - started:.0f}초")
    wins = sum(b["outcome"] == "enemy_win" for b in battles)
    print(f"- 결과: {json.dumps({o: sum(b['outcome'] == o for b in battles) for o in sorted({str(b['outcome']) for b in battles})}, ensure_ascii=False)}"
          f" (적 승 {wins})")
    for battle in battles:
        print(f"  {battle['stage']} {battle['player']}: {battle['outcome']} r{battle['rounds']} "
              f"적 턴 {battle['enemyTurns']} 판 {battle['boards']}")
    if verify:
        started = time.perf_counter()
        differ = []
        for battle in battles:
            record, _ = run_battle(assets.stage(battle["stage"]), assets, make_player_policy(battle["player"]),
                                   tac_from_name("tac"), seed, max_rounds=MAX_ROUNDS)
            if record.outcome != battle["outcome"] or record.rounds != battle["rounds"]:
                differ.append((battle["stage"], battle["player"], battle["outcome"], battle["rounds"],
                               record.outcome, record.rounds))
        print(f"# 확인: run_battle과 결과 · 라운드가 다른 판 {len(differ)} / {len(battles)} "
              f"({time.perf_counter() - started:.0f}초)")
        for item in differ:
            print(f"  다름: {item}")
        if differ:
            raise SystemExit(1)


if __name__ == "__main__":
    main()
