"""U5 · U7 (RB-f2.3, 2026-12-11): Unity 에디터 재생이 남긴 요청을 게임 밖의 확인 프로그램(측정에 쓴 실행기)에 그대로 다시 묻는다.
  U5  같은 (지시문, 화면, 형식)에 게임 안의 답과 게임 밖의 답이 같은가.
  U7  같은 요청의 시간이 게임 안과 밖에서 얼마나 다른가(입력을 읽는 속도, 답을 쓰는 속도).
측정의 저장한 답(results/tac_llm_cache)에 같은 요청이 있는지도 본다. 저장한 답 파일에는 쓰지 않는다.
LLMTest에서 돌린다: python results/core_port/20261211_f23_unity/u5_same_answer.py [재생 기록 폴더 …]"""
import glob
import hashlib
import json
import statistics
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT))
from sim.llm_policy import AnswerCache, LlamaLibRunner  # noqa: E402
from sim.tac_llm import PROMPTS, PROMPT_FILES, cache_path  # noqa: E402

folders = sys.argv[1:] or sorted(glob.glob(str(ROOT / "results" / "unity_llm" / "*")))
prompts = {}
for persona, name in PROMPT_FILES.items():
    raw = (PROMPTS / name).read_bytes()
    prompts[hashlib.sha256(raw).hexdigest()] = (persona, raw.decode("utf-8"))

runner = LlamaLibRunner()
saved = AnswerCache(cache_path(runner.identity))
print("실행기:", json.dumps(runner.identity, ensure_ascii=False))
print("측정의 저장한 답 파일:", cache_path(runner.identity).name)

rows = []
for folder in folders:
    for line in (Path(folder) / "requests.jsonl").read_text(encoding="utf-8").splitlines():
        item = json.loads(line)
        if item.get("ok"):
            rows.append((Path(folder).name, item))
print(f"재생 기록 {len(folders)}개, 답이 온 요청 {len(rows)}개")

same = 0
choice_same = 0
in_cache = 0
unity_prompt, unity_predict, probe_prompt, probe_predict, unity_ms, probe_ms = [], [], [], [], [], []
asked = {}
for folder, item in rows:
    persona, system = prompts[item["promptSha256"]]
    schema = json.loads(item["schema"])
    assert json.dumps(schema, ensure_ascii=False, separators=(",", ":")) == item["schema"], "형식 글자가 다시 만든 것과 다르다"
    key = AnswerCache.key(runner.identity, system, item["user"], schema)
    hit = saved.get(key)
    in_cache += hit is not None
    if key not in asked:
        asked[key] = runner.ask(system, item["user"], schema)
    reply = asked[key]
    raw = json.loads(item["raw"])
    timing = raw["timings"]
    ok = reply.get("ok") and reply["content"] == item["content"]
    same += bool(ok)
    try:
        choice_ok = reply.get("ok") and json.loads(reply["content"])["choice"] == json.loads(item["content"])["choice"]
    except (ValueError, KeyError, TypeError):
        choice_ok = False
    choice_same += bool(choice_ok)
    unity_ms.append(item["ms"])
    unity_prompt.append(timing["prompt_per_second"])
    unity_predict.append(timing["predicted_per_second"])
    if reply.get("ok"):
        probe_ms.append(reply["ms"])
        if reply.get("promptMs") and reply.get("predictedMs"):
            probe_prompt.append(reply["tokensEvaluated"] / reply["promptMs"] * 1000)
            probe_predict.append(reply["tokensPredicted"] / reply["predictedMs"] * 1000)
    print(f'{folder} #{item["n"]:>2} {persona}  토큰 {raw["tokens_evaluated"]}/{raw["tokens_predicted"]}'
          f'  게임 안 {item["ms"]:>5} ms {item["content"]}'
          f'  | 게임 밖 {reply.get("ms")} ms (토큰 {reply.get("tokensEvaluated")}/{reply.get("tokensPredicted")}) {reply.get("content") if reply.get("ok") else reply}'
          f'  | {"같음" if ok else ("선택만 같음" if choice_ok else "다름")}'
          f'{"  (측정의 저장한 답: " + hit["content"] + ")" if hit else ""}')
runner.close()


def middle(values):
    return f"{statistics.median(values):.1f}" if values else "-"


print()
print(f"U5 답 글자가 같은 요청 {same}/{len(rows)}, 선택이 같은 요청 {choice_same}/{len(rows)}, 서로 다른 요청 글자 {len(asked)}개")
print(f"측정의 저장한 답에 있던 요청 {in_cache}/{len(rows)}")
print(f"U7 요청 시간의 가운데값: 게임 안 {middle(unity_ms)} ms, 게임 밖 {middle(probe_ms)} ms")
print(f"   입력을 읽는 속도(토큰/초) 가운데값: 게임 안 {middle(unity_prompt)}, 게임 밖 {middle(probe_prompt)}")
print(f"   답을 쓰는 속도(토큰/초) 가운데값: 게임 안 {middle(unity_predict)}, 게임 밖 {middle(probe_predict)}")
