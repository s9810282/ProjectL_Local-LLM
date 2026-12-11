"""빌드 실행 하나의 LLM 기록을 센다(T4): 요청, 답, 결정, 유닛 하나의 시간, 기다리는 동안의 프레임, 올리기.
사용: python summary_run.py <재생 기록 폴더> …"""
import json
import statistics
import sys
from pathlib import Path

for name in sys.argv[1:]:
    folder = Path(name)
    requests = [json.loads(line) for line in (folder / "requests.jsonl").read_text(encoding="utf-8").splitlines()]
    decisions = [json.loads(line) for line in (folder / "decisions.jsonl").read_text(encoding="utf-8").splitlines()]
    load = json.loads((folder / "load.json").read_text(encoding="utf-8"))
    good = [item for item in requests if item["ok"]]
    print(f"== {folder}")
    print(f"올리기 {load['loadMs']}ms, 가장 긴 프레임 {load['maxFrameMs']}ms, 실행기가 메인 스레드를 잡은 가장 긴 한 번 {load['loadCallLongestMs']}ms, {load['backendNote'].split('),')[0]})")
    bad = [(item["n"], item["error"], item["detail"], item["abandoned"]) for item in requests if not item["ok"] or item["abandoned"]]
    print(f"요청 {len(requests)}, 답 {len(good)}, 답이 오지 않은 것 {bad or 0}")
    how = {}
    for item in decisions:
        key = item["pick"]["how"] + ("/" + item["pick"]["skip"] if item["pick"].get("skip") else "")
        how[key] = how.get(key, 0) + 1
    asked = [item["pick"]["ms"] for item in decisions if item["pick"].get("requests", 0) > 0]
    print(f"결정 {len(decisions)}: {how}, 룰과 다른 수 {sum(1 for item in decisions if item['picked'])}")
    if not good:
        continue
    ms = [item["ms"] for item in good]
    raw = [json.loads(item["raw"]) for item in good]
    print(f"요청 시간 가운데값 {statistics.median(ms):.0f}ms ({min(ms)}~{max(ms)}), 입력 토큰 가운데값 {statistics.median(r['tokens_evaluated'] for r in raw):.0f}"
          f", 읽기 {statistics.median(r['timings']['prompt_per_second'] for r in raw):.0f} · 쓰기 {statistics.median(r['timings']['predicted_per_second'] for r in raw):.1f}토큰/초")
    if asked:
        print(f"물은 결정 {len(asked)}개: 유닛 하나 가운데값 {statistics.median(asked)/1000:.1f}초 ({min(asked)/1000:.1f}~{max(asked)/1000:.1f})")
    print(f"첫 요청이 줄에서 기다린 시간 {requests[0]['queuedMs']}ms")
    rate = [item["frames"] / item["ms"] * 1000 for item in good]
    longest = [item["maxFrameMs"] for item in good]
    print(f"기다리는 동안 초당 {statistics.median(rate):.1f}장, 가장 긴 프레임 가운데값 {statistics.median(longest):.0f}ms · 최대 {max(longest)}ms")
    print("요청 시각", requests[0]["time"], "~", requests[-1]["time"])
