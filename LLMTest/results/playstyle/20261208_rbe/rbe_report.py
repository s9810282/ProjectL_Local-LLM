"""RB-e(새 룰 위의 고르는 층)의 값 도구. 설계 docs/2026-12-08-tac-llm-layer-design.md §5.2 · §5.5. 저장된 기록만 읽는다.

**본 측정(검증용 씨앗 24 · 25)의 기록에는 사용자의 눈 점검을 받은 뒤에만 돌린다.** 조정용 씨앗의 기록(폭 정하기)에는 바로 돌린다.
선과 읽는 법은 설계 문서에 재기 전에 적은 것 그대로다:
  승패      기준(복제 game)과의 승패 묶음 비교에서 뚜렷이 약하지 않다(나빠진 묶음이 더 많고 묶음째 p < 0.05이면 못 넘음). Q-E1 = 가
  자연스러움  D1 0.15 이하 · D2 0.10 미만 · D3 0.75 이상(판을 모두 모은 값)
  끝까지     시간 초과 판 10% 이하(LLM 설정은 못 읽은 답 · 응답 없음으로 복귀한 요청 1% 이하도)
tac과의 승패 비교, 제 편 맞힘 D5, 함께 맞음 K1, 포병 노출 K2, 룰과 다른 수를 둔 결정은 보고다.

사용(LLMTest에서):
  python results/playstyle/20261208_rbe/rbe_report.py --data <자료 폴더> game=<접두> tac=<접두> <이름>=<접두> [...]
         [--band b50,b100,b200,b400]   폭 정하기: 좁은 폭부터 적은 이름 순서로 고르는 규칙을 적용한다(이름 b<폭>)
         [--judge reckless,cautious]   본 측정: 이 이름들이 품질 선(Q1 · Q2 · Q3)을 넘는지 적는다
    접두 = results/sim 아래 폴더 이름의 앞부분. 자료 폴더의 재집계(ps_<이름>/, k_<이름>.csv)는 없으면 만든다.
"""
import argparse
from collections import Counter
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(HERE.parent / "20261207_rbc"))
sys.stdout.reconfigure(encoding="utf-8")

import rb_report as rb  # noqa: E402  (룰 다시 짜기의 값 도구: 기록 읽기와 지표 셈을 그대로 쓴다)

oc, km = rb.oc, rb.km
ALPHA = 0.05
NATURAL = (("D1", "칠 수 있는데 안 침", lambda v: v <= 0.15, "0.15 이하"),
           ("D2", "제자리", lambda v: v < 0.10, "0.10 미만"),
           ("D3", "칠 수 없을 때 접근", lambda v: v >= 0.75, "0.75 이상"))
TIMEOUT_SHARE = 0.10
ERROR_SHARE = 0.01


def jsonl(run, name):
    rows = []
    for folder in run.folders:
        path = folder / name
        if path.exists():
            for line in path.read_text(encoding="utf-8").splitlines():
                row = json.loads(line)
                if run.seeds is None or row["seed"] in run.seeds:
                    rows.append(row)
    return rows


def weaker(base, run):
    res = oc.compare(base.outcome, run.outcome)
    return res, res["cluster_p"] < ALPHA and res["cluster_worse"] > res["cluster_better"]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--seeds")
    parser.add_argument("--band", help="폭 정하기에 쓸 이름들(좁은 폭부터, 쉼표)")
    parser.add_argument("--judge", help="품질 선을 판정할 이름들(쉼표)")
    parser.add_argument("runs", nargs="+", help="이름=접두")
    args = parser.parse_args()
    seeds = None if not args.seeds else {int(s) for s in args.seeds.split(",")}
    args.data.mkdir(parents=True, exist_ok=True)
    runs = {}
    for item in args.runs:
        name, prefix = item.split("=", 1)
        runs[name] = rb.Run(name, prefix, args.data, seeds)
    if "game" not in runs or "tac" not in runs:
        raise SystemExit("game=<접두>와 tac=<접두>가 있어야 합니다")
    game, tac = runs["game"], runs["tac"]
    layered = [run for name, run in runs.items() if name not in ("game", "tac")]
    passed = {name: {} for name in runs}

    print(f"# RB-e 값 — 씨앗 {'모두' if seeds is None else sorted(seeds)}")
    print("\n| 설정 | 적 이름 | 판 | 적 승 | 시간 초과 | 다시 돌린 기록이 같음 |\n|---|---|---|---|---|---|")
    for run in runs.values():
        rows = list(run.outcome.values())
        print(f"| {run.name} | `{run.enemy}` | {len(rows)} | {sum(r['outcome'] == 'enemy_win' for r in rows)} | "
              f"{sum(r['outcome'] == 'timeout' for r in rows)} | {run.same['same']}/{run.same['battles']}(씨앗 전체) |")

    print("\n## 승패 묶음 비교 (나아짐 = 새 쪽이 적에게 낫다)\n\n**복제와** — 선: 뚜렷이 약하지 않다\n")
    print(oc.TABLE_HEADER)
    for run in [tac, *layered]:
        res, weak = weaker(game, run)
        passed[run.name]["win"] = not weak
        print(oc.table_row(f"{run.name} 대 복제", res) + f" {'**뚜렷이 약하다 → 못 넘음**' if weak else '뚜렷이 약하지 않다 → 넘음'}")
    if layered:
        print("\n**새 룰 `tac`과** — 보고(성격을 주면 룰에서 얼마를 내주나)\n")
        print(oc.TABLE_HEADER)
        for run in layered:
            res, weak = weaker(tac, run)
            print(oc.table_row(f"{run.name} 대 tac", res) + f" {'뚜렷이 약하다' if weak else '뚜렷이 약하지 않다'}")

    print("\n## 자연스러움과 끝까지 (판을 모두 모은 값)\n")
    print("| 설정 | " + " | ".join(f"{name} {label}({line})" for name, label, _, line in NATURAL)
          + " | 시간 초과 판(10% 이하) | 선 | D5 제 편 맞힘(이기는 한 방을 뺌 / 빼지 않음, 보고) |")
    print("|---|" + "---|" * (len(NATURAL) + 3))
    for run in runs.values():
        values = [rb.style_value(run, name) for name, _, _, _ in NATURAL]
        battles = len(run.outcome)
        timeouts = sum(r["outcome"] == "timeout" for r in run.outcome.values())
        failed = [name for (name, _, test, _), value in zip(NATURAL, values) if value is None or not test(value)]
        passed[run.name]["natural"] = not failed
        passed[run.name]["finish"] = timeouts <= TIMEOUT_SHARE * battles
        if not passed[run.name]["finish"]:
            failed.append("시간 초과")
        raw, cut, _, _, _ = rb.self_harm(run)
        print(f"| {run.name} | " + " | ".join(rb.fmt(v, 4) for v in values) + f" | {timeouts}/{battles} | "
              f"{'안' if not failed else '밖: ' + ' · '.join(failed)} | {rb.fmt(cut, 4)} / {rb.fmt(raw, 4)} |")

    if layered:
        print("\n## 고르는 층의 결정 (기록 `tac_pick.jsonl`. 이기는 수와 이어 둔 공격은 들어 있지 않다)\n")
        print("| 설정 | 고르는 자리의 결정 | 묶음이 둘 이상 | 룰과 다른 수 | 판당 룰과 다른 수 | 채택 · 불일치 · 오류(LLM) | 묶음이 잘린 결정 |\n|---|---|---|---|---|---|---|")
        for run in layered:
            rows = jsonl(run, "tac_pick.jsonl")
            if not rows:
                print(f"| {run.name} | 기록 없음 | | | | | |")
                continue
            multi = [r for r in rows if len(r["groups"]) >= 2]
            differ = sum(r["picked"] != r["rule"] for r in rows)
            how = Counter(r["how"] for r in rows)
            print(f"| {run.name} | {len(rows)} | {len(multi)} ({len(multi) / len(rows):.3f}) | {differ} ({differ / len(rows):.3f}) | "
                  f"{differ / len(run.outcome):.1f} | {how['adopted']} · {how['disagree']} · {how['error']} | {sum(r['cut'] > 0 for r in rows)} |")
        asked = {run.name: jsonl(run, "tac_llm_requests.jsonl") for run in layered}
        if any(asked.values()):
            print("\n**LLM 요청** — 선: 못 읽은 답 · 응답 없음으로 복귀한 요청 1% 이하\n")
            print("| 설정 | 요청(보낸 것 / 저장한 답) | 못 읽은 답 · 응답 없음 | 선 | 채택률(물은 결정 가운데) | 보낸 요청의 지연 중앙 |\n|---|---|---|---|---|---|")
            for run in layered:
                rows = asked[run.name]
                if not rows:
                    continue
                errors = sum(bool(r["error"]) for r in rows)
                sent = sorted(r["wallMs"] for r in rows if not r["cached"] and r["wallMs"] is not None)
                picks = [r for r in jsonl(run, "tac_pick.jsonl") if len(r["groups"]) >= 2]
                adopted = sum(r["how"] == "adopted" for r in picks)
                passed[run.name]["answers"] = errors <= ERROR_SHARE * len(rows)
                print(f"| {run.name} | {sum(not r['cached'] for r in rows)} / {sum(r['cached'] for r in rows)} | {errors}/{len(rows)} | "
                      f"{'넘음' if passed[run.name]['answers'] else '못 넘음'} | {adopted}/{len(picks)} = {adopted / len(picks):.3f} | "
                      f"{sent[len(sent) // 2] if sent else '—'}ms |")

    print("\n## 전투 단위의 태도 지표 (보고. 설계 §5.5의 C5)\n\n| 설정 | C2 노출 | D3 칠 수 없을 때 접근 | B5 교전 뒤 후퇴 | C1t 적 턴당 잃은 적 |\n|---|---|---|---|---|")
    for run in runs.values():
        print(f"| {run.name} | " + " | ".join(rb.fmt(rb.style_value(run, name)) for name in ("C2", "D3", "B5", "C1t")) + " |")

    print("\n## 병종 특성 (보고)\n\n| 설정 | K1 함께 맞은 공격 | K2 포병 노출 | 적 승 |\n|---|---|---|---|")
    for run in runs.values():
        k1, _, _ = km.pooled(run.k, "multi", "attacks")
        k2, _, _ = km.pooled(run.k, "lethal_cannon", "ends_cannon")
        print(f"| {run.name} | {rb.fmt(k1, 4)} | {rb.fmt(k2, 4)} | {sum(r['outcome'] == 'enemy_win' for r in run.outcome.values())} |")

    if args.band:
        names = args.band.split(",")
        print("\n## 폭 정하기 (설계 §5.2의 규칙: 좁은 폭부터, 셋을 모두 넘는 동안 넓힌다)\n")
        print("| 폭 | ① 승패(복제와) | ② 자연스러움 | ③ 끝까지 | 셋 다 |\n|---|---|---|---|---|")
        chosen = None
        stopped = False
        for name in names:
            marks = [passed[name]["win"], passed[name]["natural"], passed[name]["finish"]]
            ok = all(marks)
            if ok and not stopped:
                chosen = name
            stopped = stopped or not ok
            print(f"| {name[1:]} | " + " | ".join("넘음" if m else "**못 넘음**" for m in marks) + f" | {'넘음' if ok else '못 넘음'} |")
        print(f"\n- **정해진 폭: {'없음(가장 좁은 폭도 못 넘었다. 멈추고 보고한다)' if chosen is None else chosen[1:] + '‰'}**")
    if args.judge:
        print("\n## 품질 선 (설계 §5.5: Q1 승패 · Q2 자연스러움 · Q3 끝까지)\n")
        for name in args.judge.split(","):
            q3 = passed[name]["finish"] and passed[name].get("answers", True)
            marks = {"Q1": passed[name]["win"], "Q2": passed[name]["natural"], "Q3": q3}
            print(f"- {name}: " + ", ".join(f"{key} {'넘음' if ok else '못 넘음'}" for key, ok in marks.items())
                  + f" → **{'넘음' if all(marks.values()) else '못 넘음'}**")
        print(f"- **품질이 지켜진다(판정할 설정이 모두 넘음): {'예' if all(passed[n]['win'] and passed[n]['natural'] and passed[n]['finish'] and passed[n].get('answers', True) for n in args.judge.split(',')) else '아니오'}**")


if __name__ == "__main__":
    main()
