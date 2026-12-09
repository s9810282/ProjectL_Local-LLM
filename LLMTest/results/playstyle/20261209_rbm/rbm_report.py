"""RB-m(느린 층: 적 턴마다 작전을 고른다)의 값 도구. 설계 docs/2026-12-09-tac-llm-commander-design.md §5. 저장된 기록만 읽는다.

선과 읽는 법은 설계 문서에 재기 전에 적은 것 그대로다:
  뚜렷이 강하다 / 약하다 = 승패 묶음 비교에서 그쪽 묶음이 더 많고 묶음째 p < 0.05
  N0 고정 셋의 방향(기준 >= 무모 > 신중)   N1 품질(LLM 지휘관이 기준보다 뚜렷이 약하지 않다 · 자연스러움 · 끝까지)
  N2 LLM 지휘관이 기준보다 뚜렷이 강한가    N3 무작위 전환보다    N4 조건문 지휘관과 스테이지 표보다(둘 다)
스테이지 표: 고정 작전 셋에서 스테이지마다 적 승이 가장 많은 작전(같으면 기준 -> 무모 -> 신중 순).
조건문 고르기: r1 · r2 · r3 가운데 적 승이 가장 많은 것(같으면 번호가 앞인 것).

사용(LLMTest에서):
  python results/playstyle/20261209_rbm/rbm_report.py --data <자료 폴더> tac=<접두> reck=<접두> caut=<접두>
         [rand=<접두>] [r1=<접두>] [r2=<접두>] [r3=<접두>] [rule=<접두>] [table=<접두>] [llm=<접두>] [game=<접두>]
         [--make-table <경로>]  스테이지 표를 만들어 쓴다(파일이 있으면 덮어쓰지 않고 같은지만 본다)
         [--pick-rule]          r1 · r2 · r3 가운데 하나를 고른다
         [--judge]              본 측정의 판정(N0~N4). rand · rule · table · llm이 있어야 한다
    접두 = results/sim 아래 폴더 이름의 앞부분. 자료 폴더의 재집계(ps_<이름>/, k_<이름>.csv)는 없으면 만든다.
"""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(HERE.parent / "20261207_rbc"))
sys.stdout.reconfigure(encoding="utf-8")

import rb_report as rb  # noqa: E402  (룰 다시 짜기의 값 도구: 기록 읽기와 지표 셈을 그대로 쓴다)

oc = rb.oc
ALPHA = 0.05
FIXED = (("tac", "balanced", "기준"), ("reck", "aggressive", "무모"), ("caut", "defensive", "신중"))
LABEL = {"tac": "기준 `tac`", "reck": "무모(고정)", "caut": "신중(고정)", "rand": "무작위 전환", "r1": "조건문 1", "r2": "조건문 2",
         "r3": "조건문 3", "rule": "조건문 지휘관", "table": "스테이지 표", "llm": "LLM 지휘관", "game": "복제"}
NATURAL = (("D1", "칠 수 있는데 안 침", lambda v: v <= 0.15, "0.15 이하"),
           ("D2", "제자리", lambda v: v < 0.10, "0.10 미만"),
           ("D3", "칠 수 없을 때 접근", lambda v: v >= 0.75, "0.75 이상"))


def wins(run) -> int:
    return sum(r["outcome"] == "enemy_win" for r in run.outcome.values())


def timeouts(run) -> int:
    return sum(r["outcome"] == "timeout" for r in run.outcome.values())


def versus(base, new) -> tuple[dict, str]:
    res = oc.compare(base.outcome, new.outcome)
    clear = res["cluster_p"] < ALPHA
    if clear and res["cluster_better"] > res["cluster_worse"]:
        return res, "stronger"
    if clear and res["cluster_worse"] > res["cluster_better"]:
        return res, "weaker"
    return res, "same"


WORD = {"stronger": "**뚜렷이 강하다**", "weaker": "**뚜렷이 약하다**", "same": "가를 수 없다"}


def jsonl(run, name):
    rows = []
    for folder in run.folders:
        path = folder / name
        if path.exists():
            rows.extend(json.loads(line) for line in path.read_text(encoding="utf-8").splitlines())
    return rows


def stage_table(runs) -> tuple[dict, dict]:
    """(스테이지 -> 작전, 스테이지 -> {이름: 적 승})."""
    by = defaultdict(Counter)
    for name, _, _ in FIXED:
        for key, row in runs[name].outcome.items():
            by[key[0]][name] += row["outcome"] == "enemy_win"
    table = {}
    for stage in sorted(by):
        best = max(by[stage][name] for name, _, _ in FIXED)
        table[stage] = next(doctrine for name, doctrine, _ in FIXED if by[stage][name] == best)   # 같으면 기준 -> 무모 -> 신중
    return table, by


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--make-table", type=Path)
    parser.add_argument("--pick-rule", action="store_true")
    parser.add_argument("--judge", action="store_true")
    parser.add_argument("runs", nargs="+", help="이름=접두")
    args = parser.parse_args()
    args.data.mkdir(parents=True, exist_ok=True)
    runs = {}
    for item in args.runs:
        name, prefix = item.split("=", 1)
        if name not in LABEL:
            raise SystemExit(f"모르는 이름: {name} (있는 것: {', '.join(LABEL)})")
        runs[name] = rb.Run(name, prefix, args.data, None)
    for name, _, _ in FIXED:
        if name not in runs:
            raise SystemExit("tac=<접두> reck=<접두> caut=<접두>가 있어야 합니다")
    tac = runs["tac"]
    seeds = sorted({key[1] for key in tac.outcome})

    print(f"# RB-m 값 — 씨앗 {seeds[0]}~{seeds[-1]}")
    print("\n| 설정 | 적 이름 | 판 | 적 승 | 시간 초과 | 다시 돌린 기록이 같음 |\n|---|---|---|---|---|---|")
    for name, run in runs.items():
        print(f"| {LABEL[name]} | `{run.enemy}` | {len(run.outcome)} | {wins(run)} | {timeouts(run)} | "
              f"{run.same['same']}/{run.same['battles']} |")

    print("\n## 기준 `tac`과의 승패 묶음 비교 (나아짐 = 그 설정이 적에게 낫다)\n")
    print(oc.TABLE_HEADER)
    against = {}
    for name, run in runs.items():
        if name == "tac":
            continue
        res, word = versus(tac, run)
        against[name] = word
        print(oc.table_row(f"{LABEL[name]} 대 기준", res) + f" {WORD[word]}")

    print("\n## 자연스러움과 끝까지 (판을 모두 모은 값)\n")
    print("| 설정 | " + " | ".join(f"{n} {label}({line})" for n, label, _, line in NATURAL) + " | 시간 초과 판(10% 이하) | 선 |")
    print("|---|" + "---|" * (len(NATURAL) + 2))
    natural = {}
    for name, run in runs.items():
        values = [rb.style_value(run, n) for n, _, _, _ in NATURAL]
        failed = [n for (n, _, test, _), value in zip(NATURAL, values) if value is None or not test(value)]
        if timeouts(run) > 0.10 * len(run.outcome):
            failed.append("시간 초과")
        natural[name] = not failed
        print(f"| {LABEL[name]} | " + " | ".join(rb.fmt(v, 4) for v in values) + f" | {timeouts(run)}/{len(run.outcome)} | "
              f"{'안' if not failed else '밖: ' + ' · '.join(failed)} |")

    table, by = stage_table(runs)
    print("\n## 스테이지별 적 승 (고정 작전 셋, 스테이지마다 24판)\n\n| 스테이지 | 기준 | 무모 | 신중 | 가장 좋은 고정 작전 |\n|---|---|---|---|---|")
    for stage in sorted(by):
        print(f"| {stage[-3:]} | {by[stage]['tac']} | {by[stage]['reck']} | {by[stage]['caut']} | {table[stage]} |")
    hindsight = sum(max(by[stage].values()) for stage in by)
    print(f"\n- 스테이지마다 가장 좋은 고정 작전을 고르면 {hindsight}승(이 자료로 고른 값이라 낙관적이다). 기준은 {wins(tac)}승이다.")
    print(f"- 표에서 기준이 아닌 스테이지: {', '.join(f'{s[-3:]} {d}' for s, d in table.items() if d != 'balanced') or '없음'}")
    if args.make_table:
        made = {"rule": "스테이지마다 적 승이 가장 많은 고정 작전(같으면 balanced -> aggressive -> defensive)",
                "madeFrom": {name: runs[name].prefix for name, _, _ in FIXED}, "seeds": seeds, "stages": table}
        text = json.dumps(made, ensure_ascii=False, indent=1) + "\n"
        if args.make_table.exists():
            same = json.loads(args.make_table.read_text(encoding="utf-8")).get("stages") == table
            print(f"- 표 파일이 이미 있다({args.make_table}). 덮어쓰지 않았다. 내용이 {'같다' if same else '**다르다**'}.")
        else:
            args.make_table.parent.mkdir(parents=True, exist_ok=True)
            args.make_table.write_bytes(text.encode("utf-8"))
            print(f"- 표를 썼다: {args.make_table}")

    if args.pick_rule:
        found = [(name, wins(runs[name])) for name in ("r1", "r2", "r3") if name in runs]
        best = max(score for _, score in found)
        picked = next(name for name, score in found if score == best)
        print("\n## 조건문 고르기\n")
        print("- " + ", ".join(f"{LABEL[name]} {score}승({WORD[against[name]]})" for name, score in found))
        print(f"- **고른 것: {LABEL[picked]}(`tac:cmd:rule{picked[1:]}`), {best}승**")

    cmd = [name for name in runs if jsonl(runs[name], "tac_cmd.jsonl")]
    if cmd:
        print("\n## 고른 작전 (기록 `tac_cmd.jsonl`)\n")
        print("| 설정 | 적 턴 | 무모 | 기준 | 신중 | 판당 바꾼 횟수 | 채택 · 불일치 · 오류(LLM) |\n|---|---|---|---|---|---|---|")
        for name in cmd:
            rows = jsonl(runs[name], "tac_cmd.jsonl")
            share = Counter(r["doctrine"] for r in rows)
            how = Counter(r["how"] for r in rows)
            ordered = defaultdict(list)
            for r in rows:
                ordered[(r["stage"], r["player"], r["seed"])].append((r["round"], r["doctrine"]))
            switches = sum(sum(a[1] != b[1] for a, b in zip(sorted(turns), sorted(turns)[1:])) for turns in ordered.values())
            llm = f"{how['adopted']} · {how['disagree']} · {how['error']}" if name == "llm" else "—"
            print(f"| {LABEL[name]} | {len(rows)} | " + " | ".join(f"{share[d]} ({share[d] / len(rows):.3f})" for d in
                  ("aggressive", "balanced", "defensive")) + f" | {switches / len(ordered):.2f} | {llm} |")
    asks = jsonl(runs["llm"], "tac_cmd_requests.jsonl") if "llm" in runs else []
    answers_ok = True
    if asks:
        errors = sum(bool(r["error"]) for r in asks)
        sent = sorted(r["wallMs"] for r in asks if not r["cached"] and r["wallMs"] is not None)
        turns = len(jsonl(runs["llm"], "tac_cmd.jsonl"))
        answers_ok = errors <= 0.01 * len(asks)
        print(f"\n- LLM 요청: 보낸 것 {sum(not r['cached'] for r in asks)} · 저장한 답 {sum(r['cached'] for r in asks)}, "
              f"못 읽은 답 · 응답 없음 {errors}/{len(asks)}(선 1% 이하: {'넘음' if answers_ok else '못 넘음'}), "
              f"보낸 요청의 지연 중앙 {sent[len(sent) // 2] if sent else '—'}ms, 적 턴당 요청 {len(asks) / turns:.2f}개")

    if args.judge:
        missing = [name for name in ("rand", "rule", "table", "llm") if name not in runs]
        if missing:
            raise SystemExit(f"판정에는 {missing}가 있어야 합니다")
        llm = runs["llm"]
        print("\n## 판정 (설계 §5.4)\n")
        n0 = wins(tac) >= wins(runs["reck"]) > wins(runs["caut"])
        print(f"- N0 지표 점검: 기준 {wins(tac)} · 무모 {wins(runs['reck'])} · 신중 {wins(runs['caut'])} → "
              f"{'앞 측정과 같은 방향' if n0 else '**앞 측정과 방향이 다르다**(그대로 읽는다)'}")
        n1 = against["llm"] != "weaker" and natural["llm"] and answers_ok
        print(f"- N1 품질: 기준과 견줘 {WORD[against['llm']]}, 자연스러움과 시간 초과 {'선 안' if natural['llm'] else '선 밖'}, "
              f"못 읽은 답 {'선 안' if answers_ok else '선 밖'} → **{'넘음' if n1 else '못 넘음'}**")
        n2 = against["llm"] == "stronger"
        print(f"- N2 고정보다: LLM 지휘관 {wins(llm)}승 대 기준 {wins(tac)}승, {WORD[against['llm']]} → **{'넘음' if n2 else '못 넘음'}**")
        marks = {}
        print("\n" + oc.TABLE_HEADER)
        for other in ("rand", "rule", "table"):
            res, word = versus(runs[other], llm)
            marks[other] = word == "stronger"
            print(oc.table_row(f"LLM 지휘관 대 {LABEL[other]}", res) + f" {WORD[word]}")
        n3, n4 = marks["rand"], marks["rule"] and marks["table"]
        print(f"\n- N3 무작위보다: **{'넘음' if n3 else '못 넘음'}** · N4 룰보다(조건문과 표 둘 다): **{'넘음' if n4 else '못 넘음'}**")
        print(f"- 보고: 조건문 지휘관 {wins(runs['rule'])}승({WORD[against['rule']]}), 스테이지 표 {wins(runs['table'])}승({WORD[against['table']]}), "
              f"무작위 전환 {wins(runs['rand'])}승({WORD[against['rand']]})")
        if not n2:
            reading = "느린 층에서도 LLM의 판단에 이점이 없다(고정 계수로 충분하다)"
        elif not n3:
            reading = "바꾸는 것 자체가 이득이고 판단은 아니다"
        elif not n4:
            reading = "이점은 있지만 조건문이나 표로도 얻는다"
        else:
            reading = "이 자리에서는 LLM의 판단에 룰로 쓰지 못한 이점이 있다"
        print(f"- **미리 적은 읽는 법으로: {reading}**")


if __name__ == "__main__":
    main()
