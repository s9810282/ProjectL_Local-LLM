"""룰 AI 다시 짜기의 값 도구(계획 docs/2026-12-06-rule-ai-rebuild-plan.md TP-20·TP-23). 저장된 기록만 읽는다.

**본 측정(검증용 씨앗)의 기록에는 사용자의 눈 점검을 받은 뒤에만 돌린다.** 조정용 씨앗의 기록에는 도구를 끝까지 돌려 보는 데 쓴다.
선과 읽는 법은 계획 TP-20에 재기 전에 적은 것을 그대로 쓴다. D5는 계획 TP-26의 2(2026-12-07, 본 측정 전)대로 두 가지로 센다:
빼지 않은 값(sim.playstyle의 D5)과, 전투를 끝낸 이기는 수의 제 편 피해만으로 든 적 턴을 뺀 값. 선은 뺀 값으로 읽는다.

사용(LLMTest에서):
  python results/playstyle/20261207_rbc/rb_report.py --data <자료 폴더> game=<접두> tac=<접두> [reckless=<접두>] [cautious=<접두>]
         [c0=<접두>] [k0=<접두>] [--seeds 0,1] [--part persona]
    접두 = results/sim 아래 폴더 이름의 앞부분. 접두_g* 폴더를 모두 읽는다.
    자료 폴더에 이름마다 성격 지표 재집계(ps_<이름>/)와 새 값 셈(k_<이름>.csv)을 만든다. 이미 있으면 다시 만들지 않는다.
    이름 game = 복제(기준), tac = 새 기준, reckless·cautious = 성격, 그 밖 = 끄고 켜 본 설정.
첫 적 턴 견줌(P1)과 묶음 검정은 12-04 가름 실험의 값 도구(results/playstyle/20261204_ra0/ra0_report.py)와 같은 방법이다.
"""
import argparse
from collections import defaultdict
import csv
import json
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
RBA = HERE.parent / "20261206_rba"
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(RBA))
sys.stdout.reconfigure(encoding="utf-8")

import rb_metrics as km  # noqa: E402
from sim import outcome_compare as oc  # noqa: E402
from sim.playstyle_compare import distinct_keys, load as load_style, pooled  # noqa: E402

SIM = Path("results/sim")
ENV = {**os.environ, "PYTHONIOENCODING": "utf-8"}
ALPHA = 0.05
QUALITY = (("D1", "칠 수 있는데 안 침", lambda v: v <= 0.15, "0.15 이하"),
           ("D2", "제자리", lambda v: v < 0.10, "0.10 미만"),
           ("D3", "칠 수 없을 때 접근", lambda v: v >= 0.75, "0.75 이상"),
           ("D5", "제 편 맞힘·추락(이기는 한 방은 뺌)", lambda v: v <= 0.01, "0.01 이하"))
K1_RATIO, K2_RATIO = 0.80, 0.75
P1_LINE = 0.20
P2_LINES = {"cannon": 0.10}
P2_DEFAULT = 0.20
P2_BAND = "100"
PERSONA_METRICS = (("C2", "노출"), ("D3", "칠 수 없을 때 접근"), ("B5", "교전 뒤 후퇴"), ("C1t", "적 턴당 잃은 적"))
KIND_LABEL = {"cannon": "포병", "heavy": "중장", "rider": "기병", "main": "메인 직군"}


# ---------------------------------------------------------------- 자료
class Run:
    def __init__(self, name, prefix, data, seeds):
        self.name, self.prefix = name, prefix
        self.folders = sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir())
        if not self.folders:
            raise SystemExit(f"결과 폴더가 없습니다: results/sim/{prefix}_g*")
        style = data / f"ps_{name}"
        if not (style / "battles.csv").exists():
            subprocess.run([sys.executable, "-m", "sim.playstyle", *map(str, self.folders), "--jobs", "4",
                            "--out", str(style)], check=True, env=ENV, stdout=subprocess.DEVNULL)
        counted = data / f"k_{name}.csv"
        if not counted.exists():
            subprocess.run([sys.executable, str(RBA / "rb_metrics.py"), "count", prefix, "--out", str(counted),
                            "--jobs", "4"], check=True, env=ENV, stdout=subprocess.DEVNULL)
        keep = (lambda seed: True) if seeds is None else (lambda seed: seed in seeds)
        self.style = {k: v for k, v in load_style(style).items() if keep(k[1])}
        self.same = json.loads((style / "run.json").read_text(encoding="utf-8"))
        self.k = [r for r in km.load(counted) if keep(r["seed"])]
        outcome, self.enemy = oc.load([prefix + "_g*"], SIM)
        self.outcome = {k: v for k, v in outcome.items() if keep(k[1])}
        self.seeds = seeds

    def records(self):
        found = {}
        for folder in self.folders:
            for path in (folder / "battles").glob("*.json"):
                stage, _, player, seed = path.stem.split("__")
                if self.seeds is None or int(seed) in self.seeds:
                    found[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))
        return found

    def decisions(self):
        rows = []
        for folder in self.folders:
            path = folder / "tac_decisions.jsonl"
            if path.exists():
                for line in path.read_text(encoding="utf-8").splitlines():
                    row = json.loads(line)
                    if self.seeds is None or row["seed"] in self.seeds:
                        rows.append(row)
        return rows


def style_value(run, name):
    return pooled(list(run.style.values()), name)


def winning_shot_turns(run):
    """전투를 끝낸 이기는 수의 제 편 피해만으로 D5에 든 적 턴의 수(계획 TP-26의 2).

    적이 이긴 판의 마지막 적 턴만 본다. 그 턴의 자멸 사건(적 유닛의 추락, 적 공격이 적 유닛에 준 피해)이
    그 판의 마지막 공격에서 나온 것뿐이면 센다. 편은 시작 판과 증원 기록에서 읽는다."""
    from sim.assets import GameAssets
    from sim.player import deployment
    from sim.rules import start_battle
    from sim.state import new_battle
    from sim.targeting import Side
    assets = GameAssets()
    loadout = assets.player_loadout()
    found = 0
    for data in run.records().values():
        record = data["record"]
        if record["outcome"] != "enemy_win":
            continue
        stage = assets.stage(record["stage"])
        state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=int(record["seed"])))
        enemy = {uid for uid, unit in state.units.items() if unit.side is Side.ENEMY}
        log = data["actions"][-1]["log"]
        enemy.update(entry["uid"] for entry in log if entry["type"] == "reinforce")
        begin = max(i for i, entry in enumerate(log) if entry["type"] == "turn_begin" and entry["side"] == "enemy")
        segment = log[begin + 1:]
        attacks = [entry for entry in segment if entry["type"] == "attack"]
        harmful = []
        for entry in segment:
            if entry.get("uid") not in enemy:
                continue
            if entry["type"] == "fall":
                harmful.append(entry)
            elif entry["type"] == "attack" and any(h.get("kind", "unit") == "unit" and h["target"] in enemy
                                                  and h.get("damage", 0) > 0 for h in entry.get("hits", [])):
                harmful.append(entry)
        if harmful and attacks and all(entry is attacks[-1] for entry in harmful):
            found += 1
    return found


def self_harm(run):
    """(빼지 않은 D5, 이기는 한 방을 뺀 D5, 분자, 뺀 적 턴 수, 분모)."""
    rows = list(run.style.values())
    num, den = sum(float(r["D5_num"]) for r in rows), sum(float(r["D5_den"]) for r in rows)
    taken = winning_shot_turns(run)
    if not den:
        return None, None, num, taken, den
    return num / den, (num - taken) / den, num, taken, den


def style_clusters(base, new, name):
    """판·상대 묶음마다 모은 값이 기준보다 오른 묶음 수, 내린 묶음 수, 같은 묶음 수, 부호 뒤집기 정확 검정 p."""
    shared = distinct_keys(sorted(set(base.style) & set(new.style)), base.style, new.style)
    groups = defaultdict(list)
    for key in shared:
        groups[(key[0], key[2])].append(key)
    signs = []
    for keys in groups.values():
        a, b = pooled([base.style[k] for k in keys], name), pooled([new.style[k] for k in keys], name)
        if a is None or b is None:
            continue
        signs.append(1 if b - a > 1e-12 else -1 if b - a < -1e-12 else 0)
    return signs.count(1), signs.count(-1), signs.count(0), oc.flip_p(signs)


def fmt(value, digits=3):
    return "—" if value is None else f"{value:.{digits}f}"


# ---------------------------------------------------------------- 첫 적 턴(P1)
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
    found = {}
    for entry in segment:
        if entry["type"] == "move" and entry.get("path"):
            _, attack = found.get(entry["uid"], (None, None))
            found[entry["uid"]] = (tuple(entry["path"][-1]), attack)
        elif entry["type"] in ("attack", "self_destruct"):
            end, _ = found.get(entry["uid"], (None, None))
            targets = tuple(sorted(h["target"] for h in entry.get("hits", []) if h.get("kind", "unit") == "unit"))
            found[entry["uid"]] = (end, (tuple(entry.get("aim") or ()), targets))
    return found


def first_turn_difference(base, new):
    same_start = [k for k in base if k in new and first_turns(base[k])[0] == first_turns(new[k])[0]]
    whole = units = differ = 0
    for key in same_start:
        a, b = unit_summary(first_turns(base[key])[1]), unit_summary(first_turns(new[key])[1])
        whole += a != b
        for uid in set(a) | set(b):
            units += 1
            differ += a.get(uid, (None, None)) != b.get(uid, (None, None))
    return len(same_start), whole, differ, units


# ---------------------------------------------------------------- 성격 절
def persona_section(tac, personas, verdict):
    """P1·P2·P3을 찍고 verdict에 적는다. --part persona이면 이 절만 낸다(2026-12-07)."""
    print("\n## 성격\n")
    if personas:
        base_records = tac.records()
        print("**P1 첫 적 턴에서 tac과 다른 수를 둔 유닛 결정** (시작 판이 같은 판만)\n")
        print("| 성격 | 시작 판이 같은 판 | 턴 전체가 다름 | 유닛 결정이 다름 | 선(20% 이상) |\n|---|---|---|---|---|")
        for run in personas:
            n, whole, differ, units = first_turn_difference(base_records, run.records())
            share = differ / units if units else 0.0
            verdict[("P1", run.name)] = share >= P1_LINE
            print(f"| {run.name} | {n} | {whole}/{n} | {differ}/{units} = {share:.3f} | {'넘음' if share >= P1_LINE else '못 넘음'} |")

    rows = [r for r in tac.decisions() if r["how"] != "continued"]
    if rows:
        print(f"\n**P2 최고점 − Δ 안에 화면의 사실이 다른 후보가 둘 이상인 결정** (tac의 결정 기록 {len(rows)}개, 남겨 둔 공격을 잇는 결정은 뺌)\n")
        print("| 병종 | 결정 | Δ 50 | Δ 100 | Δ 200 | 선(Δ 100) |\n|---|---|---|---|---|---|")
        passed = True
        for kind, label in KIND_LABEL.items():
            found = [r for r in rows if r["category"] == kind]
            if not found:
                continue
            shares = {band: sum(r["distinct"][band] >= 2 for r in found) / len(found) for band in ("50", "100", "200")}
            line = P2_LINES.get(kind, P2_DEFAULT)
            ok = shares[P2_BAND] >= line
            passed = passed and ok
            print(f"| {label} | {len(found)} | {shares['50']:.3f} | {shares['100']:.3f} | {shares['200']:.3f} | "
                  f"{line:.2f} 이상 → {'넘음' if ok else '못 넘음'} |")
        verdict["P2"] = passed
    else:
        print("\n**P2**: tac의 결정 기록(tac_decisions.jsonl)이 없다.")

    if len(personas) == 2:
        print("\n**P3 태도 지표** (tac에서 성격으로, 묶음 오름/내림/같음과 p)\n")
        print("| 지표 | tac | " + " | ".join(f"{run.name} | 묶음(p)" for run in personas) + " | 반대 방향 |")
        print("|---|---|" + "---|---|" * len(personas) + "---|")
        opposite_any = False
        for name, label in PERSONA_METRICS:
            cells, moves = [], []
            for run in personas:
                up, down, same, p = style_clusters(tac, run, name)
                moves.append(0 if p >= ALPHA or up == down else (1 if up > down else -1))
                cells.append(f"{fmt(style_value(run, name))} | {up}/{down}/{same} ({p:.3f})")
            opposite = moves[0] * moves[1] == -1
            opposite_any = opposite_any or opposite
            print(f"| {name} {label} | {fmt(style_value(tac, name))} | " + " | ".join(cells) + f" | {'예' if opposite else '아니오'} |")
        verdict["P3"] = opposite_any


# ---------------------------------------------------------------- 출력
def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--seeds")
    parser.add_argument("--part", choices=("all", "persona"), default="all",
                        help="persona = 성격 절(P1·P2·P3)만 낸다. 품질과 병종 특성의 값은 내지 않는다")
    parser.add_argument("runs", nargs="+", help="이름=접두")
    args = parser.parse_args()
    seeds = None if not args.seeds else {int(s) for s in args.seeds.split(",")}
    args.data.mkdir(parents=True, exist_ok=True)
    runs = {}
    for item in args.runs:
        name, prefix = item.split("=", 1)
        runs[name] = Run(name, prefix, args.data, seeds)
    if "game" not in runs or "tac" not in runs:
        raise SystemExit("game=<접두>와 tac=<접두>가 있어야 합니다")
    game, tac = runs["game"], runs["tac"]
    personas = [runs[name] for name in ("reckless", "cautious") if name in runs]
    others = [run for name, run in runs.items() if name not in ("game", "tac", "reckless", "cautious")]
    verdict = {}
    if args.part == "persona":
        print(f"# 성격 값만 — 씨앗 {'모두' if seeds is None else sorted(seeds)} (품질과 병종 특성의 값은 내지 않았다)")
        persona_section(tac, personas, verdict)
        return

    print(f"# 값 — 씨앗 {'모두' if seeds is None else sorted(seeds)}")
    print("\n| 설정 | 적 이름 | 판 | 적 승 | 시간 초과 | 다시 돌린 기록이 같음 |\n|---|---|---|---|---|---|")
    for run in runs.values():
        rows = list(run.outcome.values())
        print(f"| {run.name} | `{run.enemy}` | {len(rows)} | {sum(r['outcome'] == 'enemy_win' for r in rows)} | "
              f"{sum(r['outcome'] == 'timeout' for r in rows)} | {run.same['same']}/{run.same['battles']}(씨앗 전체) |")

    print("\n## 품질\n\n**Q1 복제와의 승패 묶음 비교** (나아짐 = 새 쪽이 적에게 낫다)\n")
    print(oc.TABLE_HEADER)
    for run in [tac, *personas]:
        res = oc.compare(game.outcome, run.outcome)
        weaker = res["cluster_p"] < ALPHA and res["cluster_worse"] > res["cluster_better"]
        verdict[("Q1", run.name)] = not weaker
        print(oc.table_row(f"{run.name} 대 복제", res) + f" {'**뚜렷이 약하다**' if weaker else '뚜렷이 약하지 않다 → 넘음'}")

    print("\n**Q2·Q3·Q4 자연스러움, 제 편 맞힘, 시간 초과** (판을 모두 모은 값)\n")
    print("| 설정 | " + " | ".join(f"{name} {label}({line})" for name, label, _, line in QUALITY) + " | 시간 초과 판 | 선 |")
    print("|---|" + "---|" * (len(QUALITY) + 2))
    harm = {}
    for run in [game, tac, *personas, *others]:
        harm[run.name] = self_harm(run)
        values = [harm[run.name][1] if name == "D5" else style_value(run, name) for name, _, _, _ in QUALITY]
        timeouts = sum(r["outcome"] == "timeout" for r in run.outcome.values())
        failed = [name for (name, _, test, _), value in zip(QUALITY, values) if value is None or not test(value)]
        if timeouts:
            failed.append("시간 초과")
        verdict[("Q2", run.name)] = not failed
        print(f"| {run.name} | " + " | ".join(fmt(v, 4) for v in values) + f" | {timeouts} | "
              f"{'안' if not failed else '밖: ' + '·'.join(failed)} |")

    print("\n- D5를 두 가지로 센 것(계획 TP-26의 2. 선은 뺀 값으로 읽는다): "
          + ", ".join(f"{name} 빼지 않음 {fmt(raw, 4)}({num:.0f}/{den:.0f}) · 이기는 한 방 {taken}턴을 뺌 {fmt(cut, 4)}"
                      for name, (raw, cut, num, taken, den) in harm.items()))
    print("\n## 병종 특성\n")
    print(km.compare_text(game.k, tac.k, "**K1·K2·K4 복제 대 새 기준 tac** (판·상대 묶음, 같은 씨앗)"))
    a, _, _ = km.pooled(game.k, "multi", "attacks")
    b, _, _ = km.pooled(tac.k, "multi", "attacks")
    down, up, _ = km.clusters(game.k, tac.k, "multi", "attacks")
    verdict["K1"] = bool(a and b is not None and b <= K1_RATIO * a and down > up and oc.sign_p(down, up) < ALPHA)
    print(f"\n- **K1**: {fmt(b, 4)} ÷ {fmt(a, 4)} = {b / a:.2f}배(선 {K1_RATIO}배 이하), 묶음 내려감 {down} 대 올라감 {up}"
          f"(p {oc.sign_p(down, up):.3f}, 선 p < 0.05) → {'넘음' if verdict['K1'] else '못 넘음'}")
    a, _, _ = km.pooled(game.k, "lethal_cannon", "ends_cannon")
    b, _, _ = km.pooled(tac.k, "lethal_cannon", "ends_cannon")
    down, up, _ = km.clusters(game.k, tac.k, "lethal_cannon", "ends_cannon")
    verdict["K2"] = bool(a and b is not None and b <= K2_RATIO * a and down > up)
    print(f"- **K2**: {fmt(b, 4)} ÷ {fmt(a, 4)} = {b / a:.2f}배(선 {K2_RATIO}배 이하), 묶음 내려감 {down} 대 올라감 {up}"
          f"(선: 내려간 쪽이 많음, p {oc.sign_p(down, up):.3f}) → {'넘음' if verdict['K2'] else '못 넘음'}")

    print("\n**K3 맞은 몫과 전열** (보고)\n\n| 지표 | 복제 | tac | 묶음(오름/내림/같음) | p |\n|---|---|---|---|---|")
    for name, label in (("A12", "포병 맞은 몫(↓)"), ("A11", "중장 맞은 몫(↑)"), ("A5", "중장이 포병보다 앞(↑)")):
        up, down, same, p = style_clusters(game, tac, name)
        print(f"| {name} {label} | {fmt(style_value(game, name))} | {fmt(style_value(tac, name))} | {up}/{down}/{same} | {p:.3f} |")

    if others:
        print("\n**끄고 켜 본 설정** (새 기준 tac과 견줌, 보고)\n\n| 설정 | K1 | K2 | D1 | D2 | D3 | 적 승 |\n|---|---|---|---|---|---|---|")
        for run in [tac, *others]:
            k1, _, _ = km.pooled(run.k, "multi", "attacks")
            k2, _, _ = km.pooled(run.k, "lethal_cannon", "ends_cannon")
            print(f"| {run.name} | {fmt(k1, 4)} | {fmt(k2, 4)} | {fmt(style_value(run, 'D1'))} | {fmt(style_value(run, 'D2'))} | "
                  f"{fmt(style_value(run, 'D3'))} | {sum(r['outcome'] == 'enemy_win' for r in run.outcome.values())} |")

    persona_section(tac, personas, verdict)

    print("\n## 미리 적은 읽는 법으로 (눈 점검은 따로 받는다)\n")
    quality = {run.name: verdict[("Q1", run.name)] and verdict[("Q2", run.name)] for run in [tac, *personas]}
    print(f"- 품질(Q1~Q4): " + ", ".join(f"{name} {'넘음' if ok else '못 넘음'}" for name, ok in quality.items()))
    print(f"- 병종 특성: K1 {'넘음' if verdict['K1'] else '못 넘음'}, K2 {'넘음' if verdict['K2'] else '못 넘음'}")
    print(f"- **새 룰이 선다(눈 질문 1·2를 빼고)**: {'예' if quality['tac'] and (verdict['K1'] or verdict['K2']) else '아니오'}")
    if personas:
        p1 = all(verdict.get(("P1", run.name), False) for run in personas)
        print(f"- 성격: P1 {'넘음' if p1 else '못 넘음'}, P2 {'넘음' if verdict.get('P2') else '못 넘음'}, "
              f"P3 {'넘음' if verdict.get('P3') else '못 넘음'}")
        print(f"- **성격이 드러난다(눈 질문 3을 빼고)**: {'예' if (p1 or verdict.get('P3')) and all(quality.values()) else '아니오'}")


if __name__ == "__main__":
    main()
