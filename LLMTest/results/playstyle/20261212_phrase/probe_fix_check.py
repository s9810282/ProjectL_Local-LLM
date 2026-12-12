"""확인 프로그램을 UTF-8로 고친 뒤 옛 답이 그대로 나오는지 본다 — 설계 docs/2026-12-12-commander-prompt-phrasing-design.md §10.10.

  v2 <MT-e 답 파일> <출력> [--limit K]     R1: 옛 v2 답의 판을 캐시 없이 다시 물어 답 글이 같은지 센다
  compare <옛 S4 LlamaLib 답> <새 S4 LlamaLib 답>   R2: ASCII만 든 답은 글자까지 같은가, 한자 답은 새 답을 CP949로 풀면 옛 답인가, 못 읽은 답은 읽히는가

사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261212_phrase/probe_fix_check.py …
"""
import ctypes
import hashlib
import json
from pathlib import Path
import re
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import ORDERS, PROMPTS  # noqa: E402
from sim.tac_order import plan_schema, render  # noqa: E402

NON_ASCII = re.compile(r"[^\x00-\x7f]")


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def cp949(raw: bytes) -> str:
    """옛 확인 프로그램(.NET 8, ANSI 코드 페이지 949)의 Marshal.PtrToStringAnsi와 같은 변환."""
    kernel32 = ctypes.windll.kernel32
    size = kernel32.MultiByteToWideChar(949, 1, raw, len(raw), None, 0)
    buf = ctypes.create_unicode_buffer(size)
    kernel32.MultiByteToWideChar(949, 1, raw, len(raw), buf, size)
    return buf[:size]


def v2(path: Path, out: Path, limit: int) -> None:
    from sim.llm_policy import shared_runner
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    rows = jsonl(path)[:limit]
    prompt = rows[0]["prompt"]
    raw = (PROMPTS / prompt).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    if sha != rows[0]["promptSha256"]:
        raise SystemExit(f"지시문이 옛 답 때와 다르다: {prompt}")
    runner = shared_runner()
    lines, same, total, started = [], 0, 0, time.time()
    for row in rows:
        for place, order in enumerate(ORDERS):
            text, orders = render(row["situation"], row["formation"], None, order)
            reply = runner.ask(system, text, plan_schema(orders))
            old = row["answers"][place]["content"]
            total += 1
            same += reply.get("content") == old
            lines.append({"stage": row["stage"], "round": row["round"], "player": row.get("player"), "seed": row.get("seed"),
                          "order": order, "ok": reply["ok"], "content": reply.get("content"), "old": old,
                          "same": reply.get("content") == old, "ms": reply.get("wallMs"), "error": reply.get("error")})
    out.write_bytes("".join(json.dumps(line, ensure_ascii=False) + "\n" for line in lines).encode("utf-8"))
    print(f"R1 옛 v2 답({prompt}, 앞 {len(rows)}판) 다시 묻기: 답 글이 같음 {same}/{total} · {time.time() - started:.0f}초")


def compare(old_path: Path, new_path: Path) -> None:
    key = lambda r: (r["stage"], r["round"], r.get("player"), r.get("seed"))
    new = {key(r): r for r in jsonl(new_path)}
    ascii_same = ascii_total = cjk_same = cjk_total = fixed = failed_total = 0
    notes = []
    for row in jsonl(old_path):
        for a, b in zip(row["answers"], new[key(row)]["answers"]):
            where = f"{row['stage']} 라운드 {row['round']} {a['order']}"
            if a["error"]:
                failed_total += 1
                ok = not b["error"]
                fixed += ok
                notes.append(f"- 못 읽었던 답 {where}: {'이제 읽힘' if ok else '여전히 못 읽음 ' + str(b.get('detail'))} | {b['content'][-70:] if b['content'] else ''}")
            elif NON_ASCII.search(a["content"]):
                cjk_total += 1
                again = cp949(b["content"].encode("utf-8")) if b["content"] else None
                ok = again == a["content"]
                cjk_same += ok
                notes.append(f"- 한자 답 {where}: 새 답을 CP949로 풀면 옛 답과 {'같음' if ok else '다름'} | 새 답 끝 {b['content'][-60:]!r}")
            else:
                ascii_total += 1
                if a["content"] == b["content"]:
                    ascii_same += 1
                else:
                    notes.append(f"- ASCII 답이 다름 {where}: 옛 {a['content'][-60:]!r} / 새 {(b['content'] or '')[-60:]!r}")
    print("# R2 옛 답 재현(S4, 옛 확인 프로그램 대 고친 확인 프로그램)\n")
    print(f"- ASCII만 든 답이 글자까지 같음: {ascii_same}/{ascii_total} (선: 모두)")
    print(f"- 한자가 깨져 들어온 답을 새 답에서 CP949로 풀면 옛 답과 같음: {cjk_same}/{cjk_total} (선: 모두)")
    print(f"- 못 읽었던 답이 이제 읽힘: {fixed}/{failed_total} (선: 모두)")
    passed = ascii_same == ascii_total and cjk_same == cjk_total and fixed == failed_total
    print(f"\n**R2: {'넘음' if passed else '못 넘음 — 판정하지 않는다'}**\n")
    print("\n".join(notes))


def main() -> None:
    args = sys.argv[1:]
    if len(args) >= 3 and args[0] == "v2":
        flags = args[3:]
        limit = int(flags[flags.index("--limit") + 1]) if "--limit" in flags else 10
        v2(Path(args[1]), Path(args[2]), limit)
    elif len(args) == 3 and args[0] == "compare":
        compare(Path(args[1]), Path(args[2]))
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
