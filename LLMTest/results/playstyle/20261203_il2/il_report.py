"""의도 층 실증, 모으기 상한 1턴(계획 §7.4): 판정 표 밖에 함께 보고할 것. 저장된 기록만 읽는다(다시 돌리지 않음).
20261203_il/il_report.py와 같은 셈이고, 비교 기록만 씨앗 8~15의 것으로 바꿨다.

- 첫 적 턴이 기준과 같은 비율은 원인 분석(results/playstyle/20261202_cause/cause_a.py)과 같은 셈이다.
- 국면 시간표는 판 기록의 planner.enemy.intent에서 읽는다.
사용(LLMTest에서): python results/playstyle/20261203_il2/il_report.py <의도 층 기록 접두(예: 20261203T…Z_il2_rushe1)>
"""
import json
from collections import Counter, defaultdict
from pathlib import Path
import statistics
import sys

sys.stdout.reconfigure(encoding="utf-8")
ROOT = Path("results/sim")
BASE, WEIGHTS = "20261202T034821Z_pae_i025vb", "20261202T034821Z_pae_j1u1"     # 씨앗 8~15(12-02 확인 측정)


def load(prefix):
    out = {}
    for folder in sorted(ROOT.glob(prefix + "_g*")):
        if not folder.is_dir():
            continue
        for path in (folder / "battles").glob("*.json"):
            stage, _, player, seed = path.stem.split("__")
            out[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))
    return out


def first_turns(data):
    """(플레이어 첫 턴 사건, 첫 적 턴 사건)."""
    player, enemy, where = [], [], None
    for entry in data["actions"][-1]["log"]:
        if entry["type"] == "turn_begin":
            if entry["side"] == "player" and entry["round"] == 1:
                where = player
            elif entry["side"] == "enemy" and entry["round"] == 1:
                where = enemy
            else:
                break
            continue
        if where is not None:
            where.append(entry)
    return player, enemy


def unit_summary(segment):
    """적 턴의 유닛별 요약: uid → (도착 칸 또는 None, 공격 대상들 또는 None)."""
    out = {}
    for entry in segment:
        if entry["type"] == "move" and entry.get("path"):
            end, attack = out.get(entry["uid"], (None, None))
            out[entry["uid"]] = (tuple(entry["path"][-1]), attack)
        elif entry["type"] in ("attack", "self_destruct"):
            end, _ = out.get(entry["uid"], (None, None))
            targets = tuple(sorted(h["target"] for h in entry.get("hits", []) if h.get("kind", "unit") == "unit"))
            out[entry["uid"]] = (end, (tuple(entry.get("aim") or ()), targets))
    return out


def same_first_turn(base, other):
    whole = units_same = units_all = 0
    for key, b in base.items():
        sb, sp = unit_summary(first_turns(b)[1]), unit_summary(first_turns(other[key])[1])
        whole += sb == sp
        for uid in set(sb) | set(sp):
            units_all += 1
            units_same += sb.get(uid, (None, None)) == sp.get(uid, (None, None))
    return whole, len(base), units_same, units_all


def timetable(data):
    return data["record"]["planner"]["enemy"]["intent"]["turns"]


def outcomes(d):
    count = Counter(x["record"]["outcome"] for x in d.values())
    rounds = [x["record"]["rounds"] for x in d.values()]
    first = Counter(x["record"]["first_enemy_attack_round"] for x in d.values())
    return (f"적 승 {count['enemy_win']} · 플레이어 승 {count['player_win']} · 시간 초과 {count['timeout']} "
            f"(적 승률 {count['enemy_win'] / len(d):.3f}) · 라운드 중앙 {statistics.median(rounds)} · "
            f"첫 적 공격 라운드 {dict(sorted(first.items()))}")


prefix = sys.argv[1]
base, weights, rush = load(BASE), load(WEIGHTS), load(prefix)
print(f"판 수: 기준 {len(base)}, 가중치 j1:u1 {len(weights)}, 의도 rush:e1 {len(rush)} (같은 열쇠 {len(set(base) & set(rush))})")
for name, d in (("가중치 j1:u1", weights), ("의도 rush:e1", rush)):
    same = sum(1 for key in base if first_turns(base[key])[0] == first_turns(d[key])[0])
    print(f"플레이어 첫 턴이 기준과 같음 {name}: {same}/{len(base)}")

print("\n[1] 첫 적 턴(같은 시작 판)이 기준과 같은 비율")
for name, d in (("가중치 j1:u1", weights), ("의도 rush:e1", rush)):
    whole, n, same, total = same_first_turn(base, d)
    print(f"{name}: 턴 전체 같음 {whole}/{n} = {whole / n:.3f} · 유닛 결정 같음 {same}/{total} = {same / total:.3f}")

print("\n[2] 모으기 턴 수의 분포(판마다 모으기로 보낸 적 턴 수)")
gather = {key: sum(1 for t in timetable(d) if t["phase"] == "gather") for key, d in rush.items()}
dist = Counter(gather.values())
print("전체:", " · ".join(f"{turns}턴 {dist[turns]}판" for turns in sorted(dist)))
by_stage = defaultdict(Counter)
for (stage, _, _), turns in gather.items():
    by_stage[stage][turns] += 1
for stage in sorted(by_stage):
    print(f"  {stage.replace('Combat_LD_', '')}: " + " · ".join(f"{turns}턴 {by_stage[stage][turns]}" for turns in sorted(by_stage[stage])))
by_player = defaultdict(Counter)
for (_, player, _), turns in gather.items():
    by_player[player][turns] += 1
for player in sorted(by_player):
    print(f"  상대 {player}: " + " · ".join(f"{turns}턴 {by_player[player][turns]}" for turns in sorted(by_player[player])))

print("\n[3] 돌입으로 넘어간 조건(첫 돌입 턴에 참이던 조건)")
triggers = Counter()
for d in rush.values():
    first = next((t for t in timetable(d) if t["phase"] == "rush"), None)
    triggers["돌입 없이 끝남" if first is None else "+".join(first["triggers"]) or "(조건 기록 없음)"] += 1
print(" · ".join(f"{name} {count}판" for name, count in triggers.most_common()))

print("\n[4] 규칙이 풀린 비율(유닛 턴 = 그 국면의 턴마다 무리 크기의 합)")
units = Counter()
loose = Counter()
for d in rush.values():
    for t in timetable(d):
        units[t["phase"]] += t["group"]
        for rule, uids in t["relaxed"].items():
            loose[rule] += len(uids)
for rule, phase in (("G3", "gather"), ("G2", "gather"), ("R3", "rush")):
    total = units[phase]
    print(f"{rule}: {loose[rule]}/{total} = {loose[rule] / total:.3f}" if total else f"{rule}: -")
strikers = [(t["strikers"], t["group"]) for d in rush.values() for t in timetable(d) if t["phase"] == "gather"]
if strikers:
    print(f"모으는 턴에 칠 수 있었지만 치지 않은 유닛(G1): {sum(s for s, _ in strikers)}/{sum(g for _, g in strikers)} = "
          f"{sum(s for s, _ in strikers) / sum(g for _, g in strikers):.3f}")

print("\n[5] 무리 크기(공격할 수 있고 그 턴에 행동할 수 있는 적 유닛)")
first_size, rush_size = [], []
for d in rush.values():
    turns = timetable(d)
    first = next((t for t in turns if t["phase"] == "rush"), None)
    if turns and turns[0]["phase"] == "gather" and first is not None:
        first_size.append(turns[0]["group"])
        rush_size.append(first["group"])
if first_size:
    print(f"모으고 나서 돌입한 판 {len(first_size)}: 첫 적 턴 평균 {statistics.mean(first_size):.2f} → 첫 돌입 턴 평균 {statistics.mean(rush_size):.2f} "
          f"(증원이 들어오면 늘 수 있다)")

print("\n[6] 승패(360판, 같은 판을 하나로 세지 않은 값)")
for name, d in (("기준", base), ("가중치 j1:u1", weights), ("의도 rush:e1", rush)):
    print(f"{name}: {outcomes(d)}")
