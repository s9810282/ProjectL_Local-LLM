"""원인 분석 증거 B: 1라운드만 다시 돌려(첫 적 턴의 시작 판·끝 판) 판 값의 항 크기를 잰다. 판 구성도 센다.

- 성격 설정 P마다: 같은 시작 판에서 기준이 고른 끝 판과 P가 고른 끝 판을 P의 빠른 판 값으로 매겨 항별 차이를 본다.
- 빠른 판 값은 계획 AI가 후보를 거르는 값이다. 마지막 고르기는 한 턴 더 본 값이라 여기 값은 어림이다.
"""
import json
from collections import Counter, defaultdict
from pathlib import Path
import statistics
import sys

from sim.evaluate import Evaluator
from sim.main_focus import initial_state
from sim.planner import planner_from_name
from sim.playstyle import replay_steps
from sim.targeting import Side

sys.stdout.reconfigure(encoding="utf-8")
ROOT = Path("results/sim")
BASE = "20261202T000516Z_ms_i025vb"
PERSONAS = {"A_x1h1": "20261202T022652Z_pad_x1h1", "B_j1u1": "20261202T022652Z_pad_j1u1", "C_p1y1": "20261202T022652Z_pad_p1y1"}


def load(prefix):
    out = {}
    for folder in sorted(ROOT.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                stage, _, player, seed = path.stem.split("__")
                out[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))
    return out


def first_enemy_turn(data):
    record = data["record"]
    actions = [a for a in data["actions"][:-1] if a["round"] == 1]
    turns, _, _ = replay_steps(initial_state(record), actions)
    return turns[0] if turns else None


def config_of(data):
    return planner_from_name(Side.ENEMY, data["record"]["enemy"].replace("enemy-", "")).config


def terms(breakdown, config):
    """판 값을 더해지는 몫으로: 전력 차, 위험, 기회, 거리, 목표, 성격."""
    if "assets" not in breakdown:
        return None
    out = {"전력차": breakdown["assets"] - breakdown["opponentAssets"],
           "위험": -config.fear * breakdown["risk"], "기회": config.opportunity * breakdown["opportunity"],
           "거리": -breakdown["stepPenalty"], "목표": breakdown["goalStep"] + breakdown["goalTogether"],
           "뭉침": -breakdown.get("cohesion", 0.0), "전열": breakdown.get("frontLine", 0.0),
           "별동대": breakdown.get("detachment", 0.0)}
    out["합"] = breakdown["total"]
    return out


base = load(BASE)
base_turn = {key: first_enemy_turn(d) for key, d in base.items()}
base_config = config_of(next(iter(base.values())))
print("기준 설정:", next(iter(base.values()))["record"]["enemy"])

# 판 구성(스테이지마다 한 번)
print("\n[4] 판 구성(첫 적 턴 시작 판, 씨앗 0 · plan8-c1)")
seen = set()
for (stage, player, seed), turn in sorted(base_turn.items()):
    if stage in seen or seed != 0 or player != "plan8-c1" or turn is None:
        continue
    seen.add(stage)
    start = turn.start
    st = start.board.stage
    enemy = Counter(u.defn.category.name for u in start.living(Side.ENEMY))
    players = start.living(Side.PLAYER)
    gap = min(abs(e.cell[0] - p.cell[0]) + abs(e.cell[1] - p.cell[1]) for e in start.living(Side.ENEMY) for p in players)
    pool = ",".join(f"{d.category.name}x{n}" for d, n in st.reinforcement.pool) if st.reinforcement else "-"
    print(f"{stage.replace('Combat_LD_', '')} {st.width}x{st.height} 적 {dict(enemy)} 플레이어 {len(players)} 가장 가까운 거리 {gap} 증원 {pool}")

for name, prefix in PERSONAS.items():
    persona = load(prefix)
    config = config_of(next(iter(persona.values())))
    print(f"\n[5] {name}: {next(iter(persona.values()))['record']['enemy']}")
    size = defaultdict(list)       # 끝 판의 항 크기(절댓값)
    delta = defaultdict(list)      # 첫 적 턴이 다른 판에서, P 끝 판 − 기준 끝 판
    same_material = differ = base_value_drop = 0
    drops = []
    for key, turn_b in base_turn.items():
        turn_p = first_enemy_turn(persona[key])
        if turn_b is None or turn_p is None:
            continue
        evaluator = Evaluator(turn_b.start, config, Side.ENEMY)
        tb = terms(evaluator.breakdown(turn_b.end, Side.ENEMY), config)
        tp = terms(evaluator.breakdown(turn_p.end, Side.ENEMY), config)
        if tb is None or tp is None:
            continue
        for term, value in tp.items():
            size[term].append(abs(value))
        moved_b = {u.uid: (u.cell, u.hp) for u in turn_b.end.units.values()}
        moved_p = {u.uid: (u.cell, u.hp) for u in turn_p.end.units.values()}
        if moved_b == moved_p:
            continue
        differ += 1
        for term in tp:
            delta[term].append(tp[term] - tb[term])
        hp_b = {uid: hp for uid, (_, hp) in moved_b.items()}
        hp_p = {uid: hp for uid, (_, hp) in moved_p.items()}
        same_material += hp_b == hp_p
        plain = Evaluator(turn_b.start, base_config, Side.ENEMY)
        vb = plain.breakdown(turn_b.end, Side.ENEMY).get("total")
        vp = plain.breakdown(turn_p.end, Side.ENEMY).get("total")
        if vb is not None and vp is not None and abs(vb) < 1e8 and abs(vp) < 1e8:
            drops.append(vp - vb)
    print("끝 판의 항 크기(절댓값 중앙값):", ", ".join(f"{t} {statistics.median(v):.0f}" for t, v in size.items()))
    print(f"첫 적 턴 끝 판이 기준과 다른 판 {differ}/{len(base_turn)}, 그중 모든 유닛의 체력이 같은 판(자리만 다름) {same_material}")
    print("다른 판에서 항별 차이(P 끝 판 − 기준 끝 판, P의 판 값으로) 중앙값 / 절댓값 중앙값:")
    for term, values in delta.items():
        print(f"  {term}: {statistics.median(values):+.0f} / {statistics.median(abs(v) for v in values):.0f}")
    if drops:
        print(f"기준의 판 값으로 본 차이(P 끝 − 기준 끝): 중앙 {statistics.median(drops):+.0f}, "
              f"P가 더 낮은 판 {sum(1 for d in drops if d < 0)}/{len(drops)}")
