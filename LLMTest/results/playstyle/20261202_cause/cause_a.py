"""원인 분석 증거 A: 저장된 기록만 읽는다(다시 돌리지 않음).

- 첫 적 턴은 설정이 달라도 같은 판에서 시작한다(플레이어 첫 턴은 적 설정과 무관). 그래서 첫 적 턴의 행동을 기준과 바로 견줄 수 있다.
- 전투 길이, 첫 공격 라운드, 승패도 기록에서 읽는다.
"""
import json
from collections import Counter, defaultdict
from pathlib import Path
import statistics
import sys

sys.stdout.reconfigure(encoding="utf-8")
ROOT = Path("results/sim")
SETS = {
    "기준": "20261202T000516Z_ms_i025vb", "복제": "20261202T000516Z_ms_game",
    "A_x1": "20261202T022652Z_pad_x1", "A_x1h1": "20261202T022652Z_pad_x1h1", "A_x1h1z1": "20261202T022652Z_pad_x1h1z1",
    "B_j1": "20261202T022652Z_pad_j1", "B_u1": "20261202T022652Z_pad_u1", "B_j1u1": "20261202T022652Z_pad_j1u1",
    "C_p1y1": "20261202T022652Z_pad_p1y1",
}


def load(prefix):
    out = {}
    for folder in sorted(ROOT.glob(prefix + "_g*")):
        if not folder.is_dir():
            continue
        for path in (folder / "battles").glob("*.json"):
            stage, _, player, seed = path.stem.split("__")
            data = json.loads(path.read_text(encoding="utf-8"))
            out[(stage, player, int(seed))] = data
    return out


def first_turns(data):
    """(플레이어 첫 턴 사건, 첫 적 턴 사건)."""
    log = data["actions"][-1]["log"]
    player, enemy, where = [], [], None
    for entry in log:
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


def names(segment):
    return {e["uid"]: e["unit"] for e in segment if "uid" in e and "unit" in e}


data = {name: load(prefix) for name, prefix in SETS.items()}
base = data["기준"]
print("판 수:", {name: len(d) for name, d in data.items()})

# 0. 플레이어 첫 턴이 설정마다 같은가(첫 적 턴이 같은 판에서 시작한다는 전제)
for name, d in data.items():
    if name == "기준":
        continue
    same = sum(1 for key in base if key in d and first_turns(base[key])[0] == first_turns(d[key])[0])
    print(f"플레이어 첫 턴이 기준과 같음 {name}: {same}/{len(base)}")

# 1. 첫 적 턴이 기준과 같은 비율
print("\n[1] 첫 적 턴(같은 시작 판)이 기준과 같은 비율")
print("설정 | 턴 전체 같음 | 유닛 단위 같음 | 기준에서 공격한 유닛: 같은 대상 공격 | 기준에서 이동만 한 유닛: 같은 칸")
unit_kind = {}
for name, d in data.items():
    if name == "기준":
        continue
    whole = units_same = units_all = 0
    by = defaultdict(lambda: [0, 0])
    by_cat = defaultdict(lambda: [0, 0])
    for key, b in base.items():
        seg_b, seg_p = first_turns(b)[1], first_turns(d[key])[1]
        sb, sp = unit_summary(seg_b), unit_summary(seg_p)
        whole += sb == sp
        unit_names = {**names(seg_b), **names(seg_p)}
        for uid in set(sb) | set(sp):
            rb, rp = sb.get(uid, (None, None)), sp.get(uid, (None, None))
            kind = "공격" if rb[1] is not None else ("이동만" if rb[0] is not None else "가만히")
            units_all += 1
            units_same += rb == rp
            if kind == "공격":
                by[kind][0] += rb[1][1] == (rp[1][1] if rp[1] is not None else None)
            else:
                by[kind][0] += rb == rp
            by[kind][1] += 1
            unit = unit_names.get(uid, "?")
            by_cat[unit][0] += rb == rp
            by_cat[unit][1] += 1
    n = len(base)
    line = f"{name} | {whole}/{n} = {whole / n:.3f} | {units_same}/{units_all} = {units_same / units_all:.3f}"
    for kind in ("공격", "이동만", "가만히"):
        s, a = by[kind]
        line += f" | {kind} {s}/{a} = {s / a:.3f}" if a else f" | {kind} -"
    print(line)
    if name in ("A_x1h1", "B_j1u1", "C_p1y1", "복제"):
        print("   유닛별 같음:", ", ".join(f"{unit.replace('Unit_', '')} {s}/{a}={s / a:.2f}" for unit, (s, a) in sorted(by_cat.items())))

# 2. 전투 길이와 첫 공격 라운드, 승패
print("\n[2] 전투 길이·첫 공격·승패(360판)")
for name, d in data.items():
    rounds = [x["record"]["rounds"] for x in d.values()]
    first_enemy = Counter(x["record"]["first_enemy_attack_round"] for x in d.values())
    first_any = Counter(x["record"]["first_attack_round"] for x in d.values())
    outcome = Counter(x["record"]["outcome"] for x in d.values())
    q = statistics.quantiles(rounds, n=4)
    print(f"{name}: 라운드 중앙 {statistics.median(rounds)} (사분위 {q[0]}~{q[2]}, 최대 {max(rounds)}), "
          f"첫 적 공격 라운드 {dict(sorted((k if k is not None else 0, v) for k, v in first_enemy.items()))}, "
          f"첫 공격(누구든) {dict(sorted((k if k is not None else 0, v) for k, v in first_any.items()))}, 결과 {dict(outcome)}")

# 3. 기준: 첫 적 턴에 적이 한 일
acts = Counter()
for b in base.values():
    summary = unit_summary(first_turns(b)[1])
    acts["공격한 유닛"] += sum(1 for v in summary.values() if v[1] is not None)
    acts["이동만 한 유닛"] += sum(1 for v in summary.values() if v[1] is None)
    acts["공격이 하나라도 있는 판"] += any(v[1] is not None for v in summary.values())
print("\n[3] 기준의 첫 적 턴:", dict(acts), "/ 판", len(base))
