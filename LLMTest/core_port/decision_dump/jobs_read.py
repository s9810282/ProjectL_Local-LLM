# Core 내보내기의 plan.made.jobs(일 크기)를 읽어 일꾼 수별 이상적인 배수를 낸다(여러 코어 설계 MC-0).
import gzip, json, sys, os, statistics as st
from collections import defaultdict
WORKERS = [1, 2, 3, 4, 6, 8]
def makespan(durations, workers):
    if not durations: return 0.0
    free = [0.0] * max(1, workers)
    for d in durations:
        i = min(range(len(free)), key=free.__getitem__)
        free[i] += d
    return max(free)
def estimates(j):
    steps = defaultdict(list)
    for job in j["jobs"]: steps[job["step"]].append(job)
    job_ms = sum(job["ms"] for job in j["jobs"]); rerank_ms = sum(j["rerank"])
    other = max(0.0, j["totalMs"] - job_ms - rerank_ms)
    unit = {w: other + sum(makespan([x["ms"] for x in s], w) for s in steps.values()) + makespan(j["rerank"], w) for w in WORKERS}
    item = {w: other + sum(makespan([i for x in s for i in x["items"]], w) for s in steps.values()) + makespan(j["rerank"], w) for w in WORKERS}
    perfect = {w: other + job_ms / w + makespan(j["rerank"], w) for w in WORKERS}
    return job_ms, rerank_ms, other, unit, item, perfect, steps
path = sys.argv[1]
f = gzip.open(path, "rt", encoding="utf-8") if path.endswith(".gz") else open(path, encoding="utf-8")
rows = []
for line in f:
    d = json.loads(line); made = (d.get("plan") or {}).get("made")
    if made and "jobs" in made: rows.append((d["stage"], d["script"], d["round"], d["ordinal"], made["jobs"], made["stats"]))
print(f"계획 {len(rows)}개, 탐침 계획이 실제 계획과 같음: {sum(r[4]['samePlan'] for r in rows)}/{len(rows)}")
agg = defaultdict(lambda: defaultdict(float)); stage_total = defaultdict(float); parts = defaultdict(float)
print("stage script R#  units steps jobs | probe s (real s) beam% rerank% | unit-level x@2/3/6 | item x@6 | perfect x@6 | 첫 단계 가장 큰 일 몫")
for stage, script, rnd, ordinal, j, stats in rows:
    job_ms, rerank_ms, other, unit, item, perfect, steps = estimates(j)
    total = j["totalMs"]
    first = steps[min(steps)] if steps else []
    share = max(x["ms"] for x in first) / sum(x["ms"] for x in first) if first else 0
    print(f"P{stage-1100:<3} {script:7s} R{rnd}#{ordinal:<2} {j['units']:3d} {j['steps']:4d} {len(j['jobs']):5d} | {total/1000:6.1f} ({stats['ms']/1000:5.1f}) {job_ms/total:5.0%} {rerank_ms/total:5.0%} | "
          f"{total/unit[2]:.2f} {total/unit[3]:.2f} {total/unit[6]:.2f} | {total/item[6]:.2f} | {total/perfect[6]:.2f} | {share:.0%}")
    for key in (stage, "ALL"):
        stage_total[key] += total
        for w in WORKERS:
            agg[key]["u%d" % w] += unit[w]; agg[key]["i%d" % w] += item[w]; agg[key]["p%d" % w] += perfect[w]
    parts["beam"] += job_ms; parts["rerank"] += rerank_ms; parts["other"] += other
tot = stage_total["ALL"]
print(f"\n전체 시간 몫: 빔 {parts['beam']/tot:.0%}, 다시 매김 {parts['rerank']/tot:.0%}, 나머지 {parts['other']/tot:.0%}")
print("일꾼 수:        " + "  ".join(f"{w:5d}" for w in WORKERS))
for key in list(sorted(k for k in stage_total if k != "ALL")) + ["ALL"]:
    name = "전체" if key == "ALL" else f"P{key-1100}"
    for label, pre in (("유닛 단위", "u"), ("후보 단위", "i"), ("완전히 고르게", "p")):
        print(f"{name:5s} {label:8s} " + "  ".join(f"{stage_total[key]/agg[key][pre + str(w)]:5.2f}" for w in WORKERS))
# 일 크기 분포
sizes = [job["ms"] for r in rows for job in r[4]["jobs"]]
items = [i for r in rows for job in r[4]["jobs"] for i in job["items"]]
q = lambda xs, p: sorted(xs)[int((len(xs) - 1) * p)]
print(f"\n일 {len(sizes)}개: 중앙 {st.median(sizes):.0f}ms, 90% {q(sizes, .9):.0f}ms, 최대 {max(sizes):.0f}ms | 후보 {len(items)}개: 중앙 {st.median(items):.1f}ms, 90% {q(items, .9):.1f}ms, 최대 {max(items):.0f}ms")
