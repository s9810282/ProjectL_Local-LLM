"""느린 층(RB-m)의 가름 실험을 모델만 바꿔 다시 묻는다. 상황판은 4B 때의 파일을 그대로 읽는다.

기록: docs/2026-12-10-llm-prediction-roles.md §8. 판정 선과 읽는 법은 지휘관 설계(docs/2026-12-09-tac-llm-commander-design.md §5.2 · §9.3) 그대로다.
- sim/ 과 4B 때의 도구(results/playstyle/20261209_rbm/rbm_gate.py)는 고치지 않는다. 그 도구의 ask()를 불러 쓴다.
- 지시문 파일 이름은 sim/tac_cmd.py에 박혀 있다(지금은 v2). 이 스크립트가 도는 동안만 그 이름을 바꿔 읽게 한다. 파일은 고치지 않는다.

사용(LLMTest에서):
  python results/playstyle/20261210_cmd9b/cmd9b_gate.py check <4B 관문 폴더> <지시문 파일 이름>
      GPU 없이 확인한다. 지금 코드가 만드는 화면 글자와 지시문이 4B가 받은 것과 같은가(4B의 저장한 답에 열쇠가 모두 있는가),
      저장한 답을 다시 읽으면 4B 때의 기록(picks.jsonl)과 같은 답이 나오는가.
  LLM_RUNNER_CONFIG=<실행기 설정> python results/playstyle/20261210_cmd9b/cmd9b_gate.py ask <4B 관문 폴더> <지시문 파일 이름> <출력 폴더>
      같은 상황판을 그 실행기로 두 순서씩 묻는다. 출력 폴더에 lists.jsonl(복사) · picks.jsonl · run.json을 쓴다.
      판정은 4B 때의 도구로 본다: python results/playstyle/20261209_rbm/rbm_gate.py report <출력 폴더>
"""
from collections import Counter
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

import sim.tac_cmd as tac_cmd  # noqa: E402
from sim.llm_policy import AnswerCache, answer_schema, read_answer  # noqa: E402
from sim.tac_llm import cache_path  # noqa: E402

GATE_TOOL = Path("results/playstyle/20261209_rbm/rbm_gate.py")


def load_source(folder: Path, prompt: str):
    """4B 때의 상황판(글자 그대로) · 그 목록 · 실행 기록 · 지시문 글자. 지시문이 그때와 다르면 멈춘다."""
    lists_raw = (folder / "lists.jsonl").read_bytes()
    found = [json.loads(line) for line in lists_raw.decode("utf-8").splitlines() if line.strip()]
    run = json.loads((folder / "run.json").read_text(encoding="utf-8"))
    raw = (tac_cmd.PROMPTS / prompt).read_bytes()
    sha = hashlib.sha256(raw).hexdigest()
    if run["prompt"] != prompt or run["promptSha256"] != sha:
        raise SystemExit(f"지시문이 4B 때와 다릅니다: {run['prompt']} {run['promptSha256'][:12]} 대 {prompt} {sha[:12]}")
    if run["lists"] != len(found):
        raise SystemExit(f"상황판 수가 4B 때의 기록과 다릅니다: {run['lists']} 대 {len(found)}")
    return lists_raw, found, run, raw.decode("utf-8")


def check(folder: Path, prompt: str) -> int:
    _, found, run, system = load_source(folder, prompt)
    identity = run["runner"]
    path = cache_path(identity)
    cache = AnswerCache(path)
    picks = {row["list"]: row for row in map(json.loads, (folder / "picks.jsonl").read_text(encoding="utf-8").splitlines())}
    keys = missing = same = differ = 0
    for item in found:
        old = {order["order"]: order["choice"] for order in picks[item["list"]]["orders"]}
        for order in tac_cmd.ORDERS:
            text, names = tac_cmd.render(item["situation"], order)
            aliases = [f"c{place + 1}" for place in range(len(names))]
            saved = cache.get(AnswerCache.key(identity, system, text, answer_schema(aliases)))
            keys += 1
            if saved is None:
                missing += 1
                continue
            _, alias, kind = read_answer(saved["content"], aliases)
            if not kind and alias == old.get(order):
                same += 1
            else:
                differ += 1
    print(f"4B 때의 폴더 {folder.as_posix()} · 상황판 {len(found)}개 · 지시문 {prompt} SHA256 {run['promptSha256'][:12]}(지금 파일과 같음)")
    print(f"4B의 저장한 답 파일 {path.name} · 모델 {identity['model'][:19]}")
    print(f"열쇠 {keys}개 가운데 저장한 답에 없는 것 {missing} · 저장한 답이 4B 때의 기록과 같은 것 {same} · 다른 것 {differ}")
    ok = missing == 0 and differ == 0
    print("확인: " + ("지금 코드가 만드는 화면과 지시문이 4B가 받은 것과 글자까지 같다" if ok else "같지 않다 — 묻기 전에 까닭을 본다"))
    return 0 if ok else 1


def ask(folder: Path, prompt: str, out: Path) -> int:
    config = os.environ.get("LLM_RUNNER_CONFIG")
    if not config:
        raise SystemExit("LLM_RUNNER_CONFIG에 실행기 설정을 주세요(주지 않으면 4B 기본 설정으로 돈다)")
    if out.exists():
        raise SystemExit(f"이미 있는 폴더입니다(덮어쓰지 않는다): {out}")
    lists_raw, found, run, _ = load_source(folder, prompt)
    spec = importlib.util.spec_from_file_location("rbm_gate", GATE_TOOL)
    gate = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(gate)
    tac_cmd.PROMPT_FILE = prompt          # 정책이 읽는 지시문(만들 때와 기록할 때 이 이름을 본다)
    gate.PROMPT_FILE = prompt             # run.json에 적히는 이름
    out.mkdir(parents=True)
    (out / "lists.jsonl").write_bytes(lists_raw)
    print(f"상황판 {len(found)}개 · 4B 때의 폴더 {folder.as_posix()} · 씨앗 {run['seed']} · 지시문 {prompt} · 실행기 설정 {config}", flush=True)
    gate.ask(found, out, run["seed"])
    new = json.loads((out / "run.json").read_text(encoding="utf-8"))
    how = Counter(json.loads(line)["how"] for line in (out / "picks.jsonl").read_text(encoding="utf-8").splitlines())
    print(f"실행기 모델 {new['runner']['model'][:19]}(4B 때 {run['runner']['model'][:19]}) · 지시문 SHA256 {new['promptSha256'][:12]}"
          f"(4B 때 {run['promptSha256'][:12]}) · 상황판의 갈래 {dict(how)}", flush=True)
    same_rest = {k: v for k, v in new["runner"].items() if k != "model"} == {k: v for k, v in run["runner"].items() if k != "model"}
    if new["promptSha256"] != run["promptSha256"] or new["runner"]["model"] == run["runner"]["model"] or not same_rest:
        print("확인 실패: 지시문이 다르거나, 모델이 4B 때와 같거나, 모델 밖의 조건이 다릅니다", flush=True)
        return 1
    print("확인: 4B 때와 다른 것은 모델뿐이다", flush=True)
    return 0


def main() -> int:
    command, folder, prompt = sys.argv[1], Path(sys.argv[2]), sys.argv[3]
    if command == "check":
        return check(folder, prompt)
    if command == "ask":
        return ask(folder, prompt, Path(sys.argv[4]))
    raise SystemExit(__doc__)


if __name__ == "__main__":
    raise SystemExit(main())
