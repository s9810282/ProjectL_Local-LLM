"""의도 층 실증, 모으기 상한 1턴(계획 §7.4): 20261203_il/il_split.py와 같은 가름을 씨앗 8~15 기록에 한다. 저장된 기록만 읽는다.

가르는 법과 읽는 규칙은 계획 docs/2026-12-03-enemy-intent-layer-prototype-plan.md §7.3에 세기 전에 적었다.
- 짝: 같은 열쇠(판·상대·씨앗)의 기준 판(12-02 확인 측정, 씨앗 8~15)과 의도 층 판(12-03). 같은 판을 하나로 세지 않는다.
- 짧은 판 = 기준에서 4라운드 이하로 끝난 판, 긴 판 = 5라운드 이상.
- 지표는 판 기록(battles.csv)의 분자·분모를 묶음 안에서 더해 나눈 값이다.
사용(LLMTest에서): python results/playstyle/20261203_il2/il_split.py <의도 층 기록 접두>
"""
import csv
import json
from collections import defaultdict
from pathlib import Path
import statistics
import sys

sys.stdout.reconfigure(encoding="utf-8")
SIM, STYLE = Path("results/sim"), Path("results/playstyle")
BASE, RUSH = "20261202T034821Z_pae_i025vb", sys.argv[1]     # 씨앗 8~15(12-02 확인 측정), 의도 층 기록 접두
SHORT_ROUNDS = 4


def records(prefix):
    out = {}
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                record = json.loads(path.read_text(encoding="utf-8"))["record"]
                out[(record["stage"].replace("Combat_LD_", ""), record["player"].replace("player-", ""), record["seed"])] = record
    return out


def metrics(folder):
    out = {}
    with open(STYLE / folder / "battles.csv", encoding="utf-8-sig") as handle:
        for row in csv.DictReader(handle):
            out[(row["stage"].replace("Combat_LD_", ""), row["player"], int(row["seed"]))] = row
    return out


base, rush = records(BASE), records(RUSH)
base_m, rush_m = metrics("20261202_ev_base8"), metrics("20261203_il2_rushe1")
assert set(base) == set(rush) == set(base_m) == set(rush_m) and len(base) == 360


def timetable(key):
    return rush[key]["planner"]["enemy"]["intent"]["turns"]


def gather_turns(key):
    return sum(1 for turn in timetable(key) if turn["phase"] == "gather")


def rushed(key):
    return any(turn["phase"] == "rush" for turn in timetable(key))


def pooled(rows, keys, name):
    num = sum(float(rows[k][f"{name}_num"]) for k in keys)
    den = sum(float(rows[k][f"{name}_den"]) for k in keys)
    return num / den if den else None


def fmt(v):
    return "-" if v is None else f"{v:.3f}"


def pair(keys, name):
    return f"{fmt(pooled(base_m, keys, name))} → {fmt(pooled(rush_m, keys, name))}"


def wins(table, keys):
    return sum(table[k]["outcome"] == "enemy_win" for k in keys)


def line(label, keys):
    """묶음 한 줄: 판 수, 적 승(기준 → 의도), 공격 없는 판, 돌입 없이 끝난 판, 모으기 평균, 지표."""
    if not keys:
        return f"| {label} | 0 | - | - | - | - | - | - | - | - | - |"
    never = sum(rush[k]["first_enemy_attack_round"] < 0 for k in keys)
    no_rush = sum(not rushed(k) for k in keys)
    return (f"| {label} | {len(keys)} | {wins(base, keys)} → {wins(rush, keys)} | {never} | {no_rush} | "
            f"{statistics.mean(gather_turns(k) for k in keys):.2f} | {pair(keys, 'B7')} | {pair(keys, 'B8')} | "
            f"{pair(keys, 'D2')} | {pair(keys, 'D6')} | {pair(keys, 'D5')} |")


HEAD = ("| 묶음 | 판 | 적 승(기준 → 의도) | 공격 없는 판 | 돌입 없이 끝남 | 모으기 평균 턴 | B7 | B8 | D2 | D6 | D5 |\n"
        "|---|---|---|---|---|---|---|---|---|---|---|")
keys = sorted(base)
short = [k for k in keys if base[k]["rounds"] <= SHORT_ROUNDS]
long_ = [k for k in keys if base[k]["rounds"] > SHORT_ROUNDS]

print("[1] 기준에서의 길이로 가른 판(짧은 판 = 기준 4라운드 이하)\n")
print(HEAD)
print(line("모든 판", keys))
print(line("짧은 판(기준 ≤ 4라운드)", short))
print(line("긴 판(기준 ≥ 5라운드)", long_))
for label, lo, hi in (("기준 2~3라운드", 0, 3), ("기준 4라운드", 4, 4), ("기준 5~6라운드", 5, 6), ("기준 7~9라운드", 7, 9), ("기준 10라운드 이상", 10, 99)):
    print(line(label, [k for k in keys if lo <= base[k]["rounds"] <= hi]))

print("\n[2] 모으기로 보낸 턴 수로 가른 판\n")
print(HEAD)
for turns in (0, 1, 2):
    print(line(f"모으기 {turns}턴", [k for k in keys if gather_turns(k) == turns]))

print("\n[3] 길이 × 모으기 턴\n")
print(HEAD)
for name, group in (("짧은 판", short), ("긴 판", long_)):
    for turns in (0, 1, 2):
        print(line(f"{name} · 모으기 {turns}턴", [k for k in group if gather_turns(k) == turns]))

print("\n[4] 긴 판에서 모으는 동안 잃은 것(모으고 나서 돌입한 판)\n")
print("| 묶음 | 판 | 무리 크기(첫 적 턴 → 첫 돌입 턴) | 돌입 턴의 D1r | 돌입 턴의 D3r |\n|---|---|---|---|---|")
for name, group in (("짧은 판", short), ("긴 판", long_)):
    for turns in (1, 2):
        ks = [k for k in group if gather_turns(k) == turns and rushed(k)]
        if not ks:
            continue
        first = statistics.mean(timetable(k)[0]["group"] for k in ks)
        at_rush = statistics.mean(next(t for t in timetable(k) if t["phase"] == "rush")["group"] for k in ks)
        print(f"| {name} · 모으기 {turns}턴 | {len(ks)} | {first:.2f} → {at_rush:.2f} | {fmt(pooled(rush_m, ks, 'D1r'))} | {fmt(pooled(rush_m, ks, 'D3r'))} |")

print("\n[5] 스테이지별\n")
print("| 판 | 기준 라운드 중앙 | 짧은 판 수 | 모으기 평균 턴 | G2 풀림 | G3 풀림 | 돌입 없이 끝남 | 공격 없는 판 | 적 승(기준 → 의도) | B7 | D2(의도) | D6(의도) |")
print("|---|---|---|---|---|---|---|---|---|---|---|---|")
by_stage = defaultdict(list)
for k in keys:
    by_stage[k[0]].append(k)
for stage, ks in sorted(by_stage.items()):
    units = sum(t["group"] for k in ks for t in timetable(k) if t["phase"] == "gather")
    g2 = sum(len(t["relaxed"].get("G2", [])) for k in ks for t in timetable(k))
    g3 = sum(len(t["relaxed"].get("G3", [])) for k in ks for t in timetable(k))
    share = lambda n: f"{n / units:.2f}" if units else "-"
    print(f"| {stage} | {statistics.median(base[k]['rounds'] for k in ks):g} | {sum(base[k]['rounds'] <= SHORT_ROUNDS for k in ks)} | "
          f"{statistics.mean(gather_turns(k) for k in ks):.2f} | {share(g2)} | {share(g3)} | {sum(not rushed(k) for k in ks)} | "
          f"{sum(rush[k]['first_enemy_attack_round'] < 0 for k in ks)} | {wins(base, ks)} → {wins(rush, ks)} | {pair(ks, 'B7')} | "
          f"{fmt(pooled(rush_m, ks, 'D2'))} | {fmt(pooled(rush_m, ks, 'D6'))} |")

print("\n[6] 상대별\n")
print(HEAD)
for player in sorted({k[1] for k in keys}):
    print(line(f"상대 {player}", [k for k in keys if k[1] == player]))
    print(line(f"상대 {player} · 긴 판", [k for k in long_ if k[1] == player]))
