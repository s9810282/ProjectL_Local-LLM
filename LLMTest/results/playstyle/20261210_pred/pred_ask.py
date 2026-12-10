"""상대 턴 예측 관문 실험(PR-b · PR-c)의 묻기. 설계 docs/2026-12-10-llm-opponent-turn-prediction-gate-design.md §4 · §5.

pred_collect.py가 남긴 판을 화면 글자로 바꿔 LLM에게 두 순서로 묻고 답을 남긴다. 전투는 돌리지 않는다.
실행기 · 답의 형식 · 답 저장은 LLM 단계의 것(sim/llm_policy.py)을 고치지 않고 불러 쓴다. 저장한 답은 results/tac_llm_cache/에 둔다.

화면(빈칸 없는 한 줄 JSON. 좌표 · 스테이지 이름 · 상대가 누구인지 · 새 룰의 손실 어림 값은 주지 않는다)
  a  사실: round, units[{id,kind,hp,maxHp,reachedBy[{by,damage,kills}],blastWith}], hq{hp,maxHp,reachedBy}, players[{n,kind,hp,maxHp,canReach}]
  b  사실 + 지난 턴: a에 history[{round,hit[{kind,by,killed}],reachedNotHit}]를 더한다(같은 전투의 앞선 플레이어 턴, 오래된 것부터)
순서
  fwd 유닛 번호 순, rev 그것을 뒤집은 순서. 별칭 u1…은 보이는 순서대로 붙는다(rev에서는 순서와 별칭이 함께 뒤집힌다).
  상대의 이름 P1…은 유닛 번호 순으로 붙고 두 순서에서 같다.
오류
  실행기 오류나 못 읽은 답이 나오면 그 자리에서 멈춘다(종료 코드 1). 룰의 답으로 채우지 않는다. 그때까지의 답은 저장돼 있어
  다른 출력 이름으로 다시 돌리면 이어서 묻는다.

사용(LLMTest에서): python results/playstyle/20261210_pred/pred_ask.py <판 파일> <a|b> <실행기 설정 json> <지시문 파일> <출력 jsonl> [--limit=N]
출력 파일이 이미 있으면 멈춘다(결과를 덮어쓰지 않는다). 실행 요약은 <출력>.run.json에 쓴다.
"""
from collections import defaultdict
import hashlib
import json
from pathlib import Path
import statistics
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.llm_policy import AnswerCache, LlamaLibRunner, answer_schema, read_answer  # noqa: E402
from sim.tac_llm import cache_path  # noqa: E402

ORDERS = ("fwd", "rev")


def with_history(boards):
    """판마다 같은 전투의 앞선 플레이어 턴 기록을 붙인다(우리 유닛이 하나뿐이던 판도 기록에는 넣는다)."""
    battles = defaultdict(list)
    for board in boards:
        battles[(board["seed"], board["stage"], board["player"])].append(board)
    for rows in battles.values():
        rows.sort(key=lambda b: b["turn"])
        past = []
        for board in rows:
            board["history"] = list(past)
            units = sorted(board["units"], key=lambda u: u["uid"])
            past.append({"round": board["round"],
                         "hit": [{"kind": u["kind"], "by": list(dict.fromkeys(u.get("hitBy", []))) or ["other"],
                                  "killed": u["killed"]} for u in units if u["hit"]],
                         "reachedNotHit": [u["kind"] for u in units if u["reach"] > 0 and not u["hit"]]})
    return boards


def render(board, view, order):
    """(화면 글자, 보이는 순서대로의 유닛 번호)."""
    units = sorted(board["units"], key=lambda u: u["uid"])
    if order == "rev":
        units.reverse()
    players = sorted(board["players"], key=lambda p: p["uid"])
    label = {p["uid"]: f"P{place + 1}" for place, p in enumerate(players)}
    ident = {u["uid"]: f"u{place + 1}" for place, u in enumerate(units)}
    shown = [{"id": ident[u["uid"]], "kind": u["kind"], "hp": u["hp"], "maxHp": u["maxHp"],
              "reachedBy": [{"by": label[r["by"]], "damage": r["damage"], "kills": r["kills"]}
                            for r in sorted(u["reachedBy"], key=lambda r: r["by"])],
              "blastWith": u["blastWith"]} for u in units]
    hq = board.get("hq")
    base = None
    if hq is not None:
        base = {"hp": hq["hp"], "maxHp": hq["maxHp"], "reachedBy": [label[uid] for uid in sorted(hq["reachedBy"])]}
    sides = []
    for p in players:
        can = [ident[u["uid"]] for u in units if any(r["by"] == p["uid"] for r in u["reachedBy"])]
        if hq is not None and p["uid"] in hq["reachedBy"]:
            can.append("hq")
        sides.append({"n": label[p["uid"]], "kind": p["kind"], "hp": p["hp"], "maxHp": p["maxHp"], "canReach": can})
    screen = {"round": board["round"], "units": shown, "hq": base, "players": sides}
    if view == "b":
        screen["history"] = board["history"]
    return json.dumps(screen, ensure_ascii=False, separators=(",", ":")), [u["uid"] for u in units]


def main():
    boards_path, view, config_path, prompt_path, out = (Path(sys.argv[1]), sys.argv[2], Path(sys.argv[3]),
                                                        Path(sys.argv[4]), Path(sys.argv[5]))
    limit = next((int(a.split("=", 1)[1]) for a in sys.argv[6:] if a.startswith("--limit=")), None)
    if view not in ("a", "b"):
        raise SystemExit(f"모르는 화면: {view}")
    if out.exists():
        raise SystemExit(f"출력 파일이 이미 있습니다: {out}")
    with boards_path.open(encoding="utf-8") as handle:
        boards = with_history([json.loads(line) for line in handle if line.strip()])
    asked = [b for b in boards if len(b["units"]) >= 2]
    if limit is not None:
        asked = asked[:limit]
    raw = prompt_path.read_bytes()
    system, system_sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    runner = LlamaLibRunner(json.loads(config_path.read_text(encoding="utf-8")))
    cache = AnswerCache(cache_path(runner.identity))
    started = time.perf_counter()
    sent = saved_count = 0
    waits, tokens = [], []
    problem = None
    try:
        with out.open("w", encoding="utf-8", newline="\n") as handle:
            for index, board in enumerate(asked):
                row = {"seed": board["seed"], "stage": board["stage"], "player": board["player"], "turn": board["turn"],
                       "view": view, "orders": []}
                for order in ORDERS:
                    text, uids = render(board, view, order)
                    aliases = [f"u{place + 1}" for place in range(len(uids))]
                    schema = answer_schema(aliases)
                    key = AnswerCache.key(runner.identity, system, text, schema)
                    saved = cache.get(key)
                    if saved is not None:
                        reply = {"ok": True, "content": saved["content"], "tokensEvaluated": saved.get("tokensEvaluated")}
                        saved_count += 1
                    else:
                        reply = runner.ask(system, text, schema)
                        sent += 1
                    kind = "" if reply["ok"] else reply.get("kind", "request")
                    scores = alias = None
                    if not kind:
                        scores, alias, kind = read_answer(reply["content"], aliases)
                    if kind:
                        problem = (f"{board['stage']} {board['player']} 턴 {board['turn']} {order}: {kind} "
                                   f"{reply.get('error', '')} {str(reply.get('content'))[:200]}")
                        break
                    if saved is None:
                        cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                                          "tokensPredicted": reply.get("tokensPredicted")})
                        waits.append(reply.get("wallMs") or 0)
                    if reply.get("tokensEvaluated") is not None:
                        tokens.append(reply["tokensEvaluated"])
                    row["orders"].append({"order": order, "uids": uids, "scores": scores, "choice": alias,
                                          "choiceUid": uids[aliases.index(alias)],
                                          "choiceIsMax": scores[aliases.index(alias)] == max(scores),
                                          "cached": saved is not None, "wallMs": reply.get("wallMs"),
                                          "tokensEvaluated": reply.get("tokensEvaluated"), "user": text})
                if problem:
                    break
                handle.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")
                handle.flush()
                if (index + 1) % 25 == 0:
                    print(f"  판 {index + 1}/{len(asked)} ({time.perf_counter() - started:.0f}초, 보낸 요청 {sent})", flush=True)
    finally:
        runner.close()
    run = {"boards": str(boards_path).replace("\\", "/"), "view": view, "asked": len(asked), "runner": runner.identity,
           "modelLabel": runner.config.get("modelLabel"), "prompt": prompt_path.name, "promptSha256": system_sha,
           "requestsSent": sent, "answersFromCache": saved_count, "cacheSkippedLines": cache.skipped,
           "waitMedianMs": statistics.median(waits) if waits else None,
           "tokensEvaluatedMedian": statistics.median(tokens) if tokens else None,
           "seconds": round(time.perf_counter() - started, 1), "loadMs": runner.load_ms, "stopped": problem}
    Path(str(out) + ".run.json").write_bytes((json.dumps(run, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print(f"묻기 끝: 판 {len(asked)} · 보낸 요청 {sent} · 저장한 답 {saved_count} · 지연 중앙 {run['waitMedianMs']}ms · "
          f"입력 토큰 중앙 {run['tokensEvaluatedMedian']} · {run['seconds']}초", flush=True)
    if problem:
        print(f"멈춤: {problem}", flush=True)
        raise SystemExit(1)


if __name__ == "__main__":
    main()
