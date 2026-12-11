"""GPU 몫의 기록을 요청의 시각으로 나눈다(빌드 측정 T4, 2026-12-11).
  답을 기다리는 동안  그 표본의 1초(성능 카운터가 재는 동안)가 요청 하나의 [보낸 때, 답이 온 때] 안에 모두 든다.
  묻지 않을 때        어느 요청과도 겹치지 않고, 첫 요청과 마지막 요청 사이에 있다(전투가 도는 동안만 본다).
  걸친 표본은 버린다. 에디터 재생의 기록(gpu_engine_play4.tsv)과 빌드의 기록(gpu.tsv)을 같은 방식으로 읽는다.
사용: python gpu_split.py <GPU 기록.tsv> <재생 기록 폴더(requests.jsonl)> [<GPU 기록> <재생 기록 폴더> …]"""
import json
import statistics
import sys
from pathlib import Path


def seconds(text: str) -> float:
    hours, minutes, rest = text.split(":")
    return int(hours) * 3600 + int(minutes) * 60 + float(rest)


def read(tsv: Path, folder: Path) -> None:
    spans = []
    for line in (folder / "requests.jsonl").read_text(encoding="utf-8").splitlines():
        item = json.loads(line)
        if item["ms"] > 0:
            spans.append((seconds(item["time"]) - item["ms"] / 1000, seconds(item["time"])))
    groups = {"묻지 않을 때": [], "답을 기다리는 동안": []}
    memory, clocks, dropped, broken = [], [], 0, 0
    for line in tsv.read_text(encoding="utf-8-sig").splitlines()[1:]:
        cells = line.split("\t")
        # 시각에 초 아래가 없는 기록(에디터 재생의 것)은 표본이 끝난 때가 [t, t + 1) 어디쯤이라 가운데로 본다.
        end = seconds(cells[0]) + (0.0 if "." in cells[0] else 0.5)
        start = end - 1.0
        if not spans or end < spans[0][0] or start > spans[-1][1]:
            continue
        # 다섯 값이 모두 0인 줄은 에디터 쪽 도구가 읽기에 실패했을 때 남긴 것이다.
        if cells[1] == "-" or all(float(cell) == 0 for cell in cells[1:6]):
            broken += 1
            continue
        values = [float(cell) for cell in cells[1:6]]
        if len(cells) > 8:
            memory.append(float(cells[7])) if cells[7] != "-" else None
            clocks.append(float(cells[8])) if cells[8] != "-" else None
        if any(a <= start and end <= b for a, b in spans):
            groups["답을 기다리는 동안"].append(values)
        elif all(end <= a or b <= start for a, b in spans):
            groups["묻지 않을 때"].append(values)
        else:
            dropped += 1
    print(f"{tsv.name} · {folder.name if folder.name != 'llm' else folder.parent.name}: 요청 {len(spans)}개, 걸쳐서 버린 표본 {dropped}, 읽지 못한 표본 {broken}")
    print("  때 | 표본 | 그리기 평균(가운데값, 최소~최대) | 계산 평균 | 다른 프로그램: 그리기 · 그 밖")
    for name, rows in groups.items():
        if not rows:
            print(f"  {name} | 0 |")
            continue
        draw = [row[0] for row in rows]
        mean = [statistics.mean(column) for column in zip(*rows)]
        print(f"  {name} | {len(rows)} | {mean[0]:.1f}% ({statistics.median(draw):.1f}, {min(draw):.1f}~{max(draw):.1f}) | {mean[1]:.1f}%"
              f" | {mean[3]:.1f}% · {mean[4]:.1f}%")
    if memory:
        print(f"  GPU 메모리 최대 {max(memory):.0f}MiB, 코어 클록 가운데값 {statistics.median(clocks):.0f}MHz")


pairs = sys.argv[1:]
for index in range(0, len(pairs), 2):
    read(Path(pairs[index]), Path(pairs[index + 1]))
