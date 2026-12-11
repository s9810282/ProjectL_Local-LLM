"""에디터 재생 여섯과 빌드 실행을 원본 기록에서 다시 세어 한 표로 만든다(BM-4, 2026-12-11).
게임 안의 시간은 requests.jsonl에서, 게임 밖의 시간과 같은 답의 수는 u5_same_answer*.txt에서 읽는다.
사용: LLMTest에서 python results/core_port/20261211_build_llm/table_all.py"""
import json
import re
import statistics
from pathlib import Path

here = Path("results/core_port/20261211_build_llm")
editor = Path("results/core_port/20261211_f23_unity")


def lines(path):
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def row(name, folders, again):
    # 첫 에디터 재생은 폴더가 둘(02:35 · 02:37)이고 앞 문서가 하나로 셌다. 그래서 폴더를 여럿 받는다.
    requests = [item for folder in folders for item in lines(folder / "requests.jsonl") if item.get("ok") and not item.get("abandoned")]
    inside = statistics.median(item["ms"] for item in requests)
    units, first, seen, done = [], [], set(), False
    for item in (item for folder in folders for item in lines(folder / "decisions.jsonl")):
        pick = item["pick"]
        done = done or pick["unit"] in seen
        seen.add(pick["unit"])
        if pick.get("ms"):
            units.append(pick["ms"])
            if not done:
                first.append(pick["ms"])
    text = again.read_text(encoding="utf-8")
    same = re.search(r"같은 요청 (\d+)/(\d+)", text)
    out = re.search(r"게임 안 ([\d.]+) ms, 게임 밖 ([\d.]+) ms", text)
    kept, asked = int(same[1]), int(same[2])
    ratio = float(out[1]) / float(out[2])
    print(f"| {name} | {len(requests)} | {kept}/{asked} | {inside:,.0f} | {float(out[2]):,.0f} | {ratio:.2f} | {statistics.median(units) / 1000:.1f} | {len(first)} · {sum(first) / 1000:.1f} |")
    if abs(inside - float(out[1])) > 1:
        print(f"  !! 게임 안의 가운데값이 다르다: 기록 {inside} 대 출력 {out[1]}")
    return kept, asked, ratio


print("| 실행 | 답 | 게임 밖과 같은 답 | 게임 안(ms) | 게임 밖(ms) | 비 | 유닛 하나(초) | 첫 적 턴: 물은 유닛 수 · LLM 초 |")
print("|---|---|---|---|---|---|---|---|")
plays = [("에디터 02:35 · 02:37", "20261211_023518 20261211_023712", "u5_same_answer.txt"), ("에디터 05:03", "20261211_050301", "u5_same_answer_play3.txt"),
         ("에디터 05:22", "20261211_052256", "u5_same_answer_play4.txt"), ("에디터 05:39", "20261211_053943", "u5_same_answer_play5.txt"),
         ("에디터 05:52", "20261211_055252", "u5_same_answer_play6.txt"), ("에디터 06:04", "20261211_060408", "u5_same_answer_play7.txt")]
for title, group in (("에디터", [row(name, [Path("results/unity_llm") / one for one in folder.split()], editor / text) for name, folder, text in plays]),
                     ("Mono 빌드", [row("Mono " + name, [here / name / "llm"], here / name / "u5_same_answer.txt") for name in ("mono_auto1", "mono_run1", "mono_run2")]),
                     ("IL2CPP 빌드", [row("IL2CPP " + name, [here / name / "llm"], here / name / "u5_same_answer.txt") for name in ("il2cpp_run1", "il2cpp_run2")])):
    print(f"  -> {title}: 같은 답 {sum(item[0] for item in group)}/{sum(item[1] for item in group)}, 비 {min(item[2] for item in group):.2f} ~ {max(item[2] for item in group):.2f}")
