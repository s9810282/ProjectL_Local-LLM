"""유닛 하나에 드는 LLM의 시간을 저장된 기록에서 다시 센다(2026-12-18). 새로 묻지 않는다.

① 요청 하나의 시간이 입력 읽기와 답 쓰기에 얼마씩 드나(빌드 기록의 timings).
② 첫 답이 룰의 선택과 같을 때 둘째 요청을 보내지 않으면 요청이 얼마나 줄고, 결정이 달라지는 경우가 있나(본 측정 RB-e3).
③ 같은 셈을 게임에서 남긴 기록(빌드 · 나눠 줄 빌드 · 에디터 재생)에 대입한 시간.

저장소 루트에서: python LLMTest/results/playstyle/20261218_llm_wait/wait_count.py
"""
import collections
import json
import statistics as st
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
LLMTEST = HERE.parents[2]
SIM = LLMTEST / "results" / "sim"
BUILD = LLMTEST / "results" / "core_port" / "20261211_build_llm"
DEPLOY = LLMTEST / "results" / "core_port" / "20261211_deploy_llm"
EDITOR = LLMTEST / "results" / "unity_llm"
PLACE = ("cell", "move", "aim", "attack")
LINES = []


def say(text=""):
    LINES.append(text)


def rows(path):
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def split_times():
    say("① 요청 하나의 시간 (가운데값, ms)")
    for run in ("mono_run1", "mono_run2", "il2cpp_run1", "il2cpp_run2"):
        good = [r for r in rows(BUILD / run / "llm" / "requests.jsonl") if r.get("ok")]
        raws = [json.loads(r["raw"]) for r in good]
        say(f"  {run}: 요청 {len(good)}, 전체 {st.median(r['ms'] for r in good):.0f}, "
            f"입력 읽기 {st.median(w['timings']['prompt_ms'] for w in raws):.0f}, "
            f"답 쓰기 {st.median(w['timings']['predicted_ms'] for w in raws):.0f} | "
            f"입력 토큰 {st.median(w['tokens_evaluated'] for w in raws):.0f}"
            f"({min(w['tokens_evaluated'] for w in raws)}~{max(w['tokens_evaluated'] for w in raws)}), "
            f"답 토큰 {st.median(w['tokens_predicted'] for w in raws):.0f}, "
            f"n_keep {sorted({w['generation_settings']['n_keep'] for w in raws})}")
    say()


def main_measure(tag, label):
    total = fwd = rev = both = adopted = disagree = error = changed = broken = 0
    placed = moved = unexplained = 0
    folders = sorted(d for d in SIM.glob(f"20261208T161635Z_{tag}_g*") if d.is_dir())
    for folder in folders:
        where = lambda r: (r["stage"], r["seed"], r["player"], r["round"], r["uid"])
        asked, picks = collections.defaultdict(list), collections.defaultdict(list)
        for r in rows(folder / "tac_llm_requests.jsonl"):
            asked[where(r)].append(r)
        for p in rows(folder / "tac_pick.jsonl"):
            if p["how"] in ("adopted", "disagree", "error"):
                picks[where(p)].append(p)
        assert asked.keys() == picks.keys()
        for key, pairs in asked.items():
            assert len(pairs) == 2 * len(picks[key]), key
            for i, p in enumerate(picks[key]):
                a, b = pairs[2 * i], pairs[2 * i + 1]
                assert (a["order"], b["order"]) == ("fwd", "rev")
                first, second = a["choice"] == a["ruleAlias"], b["choice"] == b["ruleAlias"]
                total += 1
                fwd += first
                rev += second
                both += first and second
                adopted += p["how"] == "adopted"
                disagree += p["how"] == "disagree"
                error += p["how"] == "error"
                changed += p["picked"] != p["rule"]
                broken += (first or second) and p["picked"] != p["rule"]
        # 실제로 둔 수로 한 번 더: 룰의 묶음이 남은 결정에서 둔 수가 룰의 수와 같은가
        for x in rows(folder / "tac_decisions.jsonl"):
            placed += 1
            if {k: x["chosen"][k] for k in PLACE} == {k: x["rule"][k] for k in PLACE}:
                continue
            if x["how"] == "continued":          # 앞에서 정한 공격을 이어 둔 것. LLM에 묻지 않는다
                continue
            moved += 1
            unexplained += not any(p["picked"] != p["rule"] for p in picks[where(x)])
    say(f"  {label}: 폴더 {len(folders)}, 물은 결정 {total} (채택 {adopted}, 갈림 {disagree}, 오류 {error}), 룰과 다른 결정 {changed}")
    say(f"     정순을 먼저: 첫 답이 룰과 같음 {fwd} ({fwd / total:.1%}) → 요청 {2 * total} → {2 * total - fwd} (-{fwd / (2 * total):.1%})")
    say(f"     역순을 먼저: 첫 답이 룰과 같음 {rev} ({rev / total:.1%}) → 요청 {2 * total} → {2 * total - rev} (-{rev / (2 * total):.1%})")
    say(f"     생략했을 때 결정이 달라지는 경우 {broken}")
    say(f"     둔 수로 확인: 결정 줄 {placed}, 룰과 다르게 둔 것 {moved}, 그 가운데 LLM이 다른 묶음을 고른 것으로 설명되지 않는 것 {unexplained}")


def game(folder, label):
    good = [r for r in rows(folder / "requests.jsonl") if r.get("ok")]
    decisions = [d["pick"] for d in rows(folder / "decisions.jsonl")]
    at, units = 0, []
    for d in decisions:
        if d["how"] not in ("adopted", "disagree"):
            at += d["requests"] if d["how"] != "error" else 0
            continue
        if d["requests"] != 2:                   # 기억해 둔 답을 쓴 결정은 세지 않는다
            at += d["requests"]
            continue
        a, b = good[at], good[at + 1]
        at += 2
        front, back = json.loads(a["user"])["candidates"], json.loads(b["user"])["candidates"]
        bare = lambda c: {k: v for k, v in c.items() if k != "id"}
        assert [bare(c) for c in front] == [bare(c) for c in reversed(back)], "두 순서의 짝이 아니다"
        first = int(json.loads(a["content"])["choice"][1:]) - 1
        second = len(back) - int(json.loads(b["content"])["choice"][1:])
        assert (first == second) == (d["how"] == "adopted")
        skip = first == d["rule"]
        assert not skip or d["picked"] == d["rule"]
        units.append((a["totalMs"] + b["totalMs"], a["totalMs"] if skip else a["totalMs"] + b["totalMs"], skip, d["picked"] != d["rule"]))
    old, new = [u[0] for u in units], [u[1] for u in units]
    say(f"  {label}: 물은 유닛 {len(units)}, 둘째 요청 생략 {sum(u[2] for u in units)}, 룰과 다른 수 {sum(u[3] for u in units)} | "
        f"유닛 평균 {st.mean(old) / 1000:.2f} → {st.mean(new) / 1000:.2f}초 | 합 {sum(old) / 1000:.1f} → {sum(new) / 1000:.1f}초"
        + (f" | 첫 일곱 {sum(old[:7]) / 1000:.1f} → {sum(new[:7]) / 1000:.1f}초" if folder.is_relative_to(BUILD) else ""))
    return units


def main():
    split_times()
    say("② 첫 답이 룰의 선택과 같으면 둘째 요청을 보내지 않는다 — 본 측정(RB-e3, 시뮬레이터 90판씩)")
    main_measure("rbe3_lreck", "무모")
    main_measure("rbe3_lcaut", "신중")
    say()
    say("③ 게임에서 남긴 기록에 대입(잰 시간에서 둘째 요청의 시간을 뺀 셈)")
    for run in ("mono_run1", "mono_run2", "il2cpp_run1", "il2cpp_run2"):
        game(BUILD / run / "llm", f"빌드 {run}")
    game(DEPLOY / "user_play" / "llm", "나눠 줄 빌드, 사용자 플레이")
    everything = []
    for folder in sorted(p for p in EDITOR.iterdir() if (p / "requests.jsonl").exists()):
        everything += game(folder, f"에디터 {folder.name}")
    skipped = sum(u[2] for u in everything)
    say(f"  에디터 합: 물은 유닛 {len(everything)}, 생략 {skipped} ({skipped / len(everything):.1%}), "
        f"유닛 평균 {st.mean(u[0] for u in everything) / 1000:.2f} → {st.mean(u[1] for u in everything) / 1000:.2f}초")
    text = "\n".join(LINES) + "\n"
    (HERE / "wait_count.txt").write_bytes(text.encode("utf-8"))
    sys.stdout.buffer.write(text.encode("utf-8"))


if __name__ == "__main__":
    main()
