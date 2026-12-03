"""돌입 규칙만 켠 설정(씨앗 16~23): 판정 표 밖에 함께 보고할 값. 저장된 기록만 읽는다.
설계 docs/2026-12-03-rush-rules-only-measurement.md §4의 "보고만".
사용(LLMTest에서): python results/playstyle/20261203_il3/il_report.py"""
import json
from collections import Counter
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.playstyle_compare import clusters, distinct_keys, load, pooled, present_line  # noqa: E402

SIM, STYLE = Path("results/sim"), Path("results/playstyle")
BASE, RUSH = "20261203T094937Z_il3_i025vb", "20261203T094937Z_il3_rushe0"


def records(prefix):
    out = {}
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                stage, _, player, seed = path.stem.split("__")
                out[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))
    return out


def first_turns(data):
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


base, rush = records(BASE), records(RUSH)
assert set(base) == set(rush) and len(base) == 360
print(f"판 수 {len(base)} · 플레이어 첫 턴이 기준과 같음 {sum(first_turns(base[k])[0] == first_turns(rush[k])[0] for k in base)}/360")
whole = units_same = units_all = 0
for key in base:
    sb, sp = unit_summary(first_turns(base[key])[1]), unit_summary(first_turns(rush[key])[1])
    whole += sb == sp
    for uid in set(sb) | set(sp):
        units_all += 1
        units_same += sb.get(uid, (None, None)) == sp.get(uid, (None, None))
print(f"[1] 첫 적 턴이 기준과 같은 비율: 턴 전체 {whole}/360 = {whole / 360:.3f} · 유닛 결정 {units_same}/{units_all} = {units_same / units_all:.3f}")

turns = [t for d in rush.values() for t in d["record"]["planner"]["enemy"]["intent"]["turns"]]
group = sum(t["group"] for t in turns)
loose = sum(len(t["relaxed"].get("R3", [])) for t in turns)
strikers = sum(t["strikers"] for t in turns)
print(f"[2] 적 턴 {len(turns)} · 유닛 턴 {group} · 칠 수 있던 유닛 {strikers}({strikers / group:.3f}) · R3이 풀린 유닛 {loose}({loose / group:.3f}) · "
      f"모으기 턴 {sum(t['phase'] == 'gather' for t in turns)}")

print("[3] 승패(360판)")
for name, d in (("기준", base), ("돌입 규칙만", rush)):
    count = Counter(x["record"]["outcome"] for x in d.values())
    first = Counter(x["record"]["first_enemy_attack_round"] for x in d.values())
    print(f"  {name}: 적 승 {count['enemy_win']} · 플레이어 승 {count['player_win']} · 시간 초과 {count['timeout']} · "
          f"라운드 중앙 {statistics.median(x['record']['rounds'] for x in d.values())} · 첫 적 공격 라운드 {dict(sorted(first.items()))}")
    ff = sum(x["record"]["friendly_fire"].get("enemy", 0) for x in d.values())
    falls = sum(x["record"]["falls"].get("enemy", 0) for x in d.values())
    print(f"    적이 제 편에 준 피해 합 {ff} · 적 추락 {falls}")

bm, rm = load(STYLE / "20261203_il3_base16"), load(STYLE / "20261203_il3_rushe0")
shared = sorted(set(bm) & set(rm))
own, pair = distinct_keys(shared, rm), distinct_keys(shared, bm, rm)
base_own = distinct_keys(list(bm), bm)
print("[4] 스테이지별 화력 집중 B8(선 0.80)")
met, total, missed = present_line(rm, own, "B8", 0.80)
print(f"  돌입 규칙만: 선 안 {met}/{total} · 못 미친 판: " + ", ".join(f"{label} {v:.3f}" for label, v in missed))
met, total, missed = present_line(bm, base_own, "B8", 0.80)
print(f"  기준: 선 안 {met}/{total}")
print("[5] 제자리 D2: 기준 %.4f → 돌입 규칙만 %.4f, 묶음 %s" % (pooled([bm[k] for k in base_own], "D2"), pooled([rm[k] for k in own], "D2"),
                                                       clusters(bm, rm, pair, "D2")))
num = sum(float(rm[k]["D2_num"]) for k in own); den = sum(float(rm[k]["D2_den"]) for k in own)
print(f"    돌입 규칙만의 제자리 유닛 턴 {num:g}/{den:g}")
