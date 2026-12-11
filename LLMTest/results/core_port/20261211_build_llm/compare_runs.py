"""두 실행의 요청과 결정이 같은지 본다(시간과 시각은 빼고). BM-3의 I2.
사용: python compare_runs.py <실행 폴더 A의 llm> <실행 폴더 B의 llm>"""
import json
import statistics
import sys
from pathlib import Path


def read(folder, name):
    return [json.loads(line) for line in (Path(folder) / name).read_text(encoding="utf-8").splitlines() if line.strip()]


def flat(value, prefix=""):
    if isinstance(value, dict):
        for key, item in value.items():
            yield from flat(item, f"{prefix}{key}.")
    elif isinstance(value, list):
        for index, item in enumerate(value):
            yield from flat(item, f"{prefix}{index}.")
    else:
        yield prefix.rstrip("."), value


left, right = sys.argv[1], sys.argv[2]
for name in ("requests.jsonl", "decisions.jsonl"):
    a, b = read(left, name), read(right, name)
    differ = {}
    for one, two in zip(a, b):
        one, two = dict(flat(one)), dict(flat(two))
        for key in one.keys() | two.keys():
            if one.get(key) != two.get(key):
                differ[key] = differ.get(key, 0) + 1
    print(f"{name}: {len(a)}줄 대 {len(b)}줄, 다른 칸과 그 줄 수: {dict(sorted(differ.items())) or '없음'}")
    print("   칸 이름:", ", ".join(key for key, _ in flat(a[0])))
