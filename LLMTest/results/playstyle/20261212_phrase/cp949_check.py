"""LlamaLib 답의 JSON이 깨진 까닭 확인(설계 §10.9). LLM은 부르지 않는다.

LlamaLib의 C# 래퍼는 본체가 돌려준 UTF-8 글을 Marshal.PtrToStringAnsi로 읽는다. .NET 8은 Windows에서 이것을
MultiByteToWideChar(CP_ACP)로 푼다. 이 PC의 CP_ACP는 949(한국어)다. 같은 함수를 ctypes로 불러 같은 변환을 해 본다.

  1) 9B가 outline 칸 끝에 쓴 한자(ollama 답에서 찾은 것)를 UTF-8 → CP949로 풀어, 뒤따르는 \\"(JSON 안의 따옴표)가 살아남는지 본다
  2) LlamaLib 답에 남은 깨진 글자(?띶눤 등)를 거꾸로 풀어, 모델이 실제로 쓴 글자를 찾는다
  3) answers_s4.jsonl(ollama)의 한자 끝 답 7개를 모두 1)처럼 풀어 깨지는 몫을 센다

사용(LLMTest에서): python results/playstyle/20261212_phrase/cp949_check.py
"""
import ctypes
import json
from pathlib import Path
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")
kernel32 = ctypes.windll.kernel32
CP_ACP, MB_PRECOMPOSED = 0, 1


def acp() -> int:
    return kernel32.GetACP()


def ansi(raw: bytes) -> str:
    """Marshal.PtrToStringAnsi와 같은 변환(.NET 8, Windows): MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED)."""
    size = kernel32.MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, raw, len(raw), None, 0)
    buf = ctypes.create_unicode_buffer(size)
    kernel32.MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, raw, len(raw), buf, size)
    return buf[:size]


def outer(content: str) -> str:
    """LlamaLib이 Chat(…, 답 전체를 JSON으로)에서 돌려주는 꼴을 흉내 낸다: content를 JSON 글로 감싼다."""
    return json.dumps({"content": content, "stop_type": "eos"}, ensure_ascii=False)


def parses(text: str) -> tuple[bool, str]:
    try:
        json.loads(text)
        return True, ""
    except json.JSONDecodeError as error:
        return False, f"{error.msg} (자리 {error.pos}: {text[max(0, error.pos - 12):error.pos + 12]!r})"


def main() -> None:
    print(f"이 PC의 ANSI 코드 페이지(CP_ACP): {acp()}\n")
    print("## 1) outline 끝의 한자 + JSON 따옴표를 CP949로 풀기\n")
    for tail in ["重整", "攻", "敌对", "反击", "主力"]:
        content = '{"outline": "... reduce the ' + tail + '", "plan": ["assault"]}'
        text = outer(content)
        got = ansi(text.encode("utf-8"))
        ok, why = parses(got)
        print(f"- {tail}: 풀린 글 {got[got.index('reduce'):got.index('reduce') + 28]!r} → JSON {'읽힘' if ok else '깨짐: ' + why}")
    print("\n## 2) LlamaLib 답에 남은 깨진 글자를 거꾸로 풀기\n")
    rows = [json.loads(line) for line in Path("results/playstyle/20261212_phrase/answers_s4_llamalib.jsonl").read_text(encoding="utf-8").splitlines() if line.strip()]
    found = set()
    for row in rows:
        for answer in row["answers"]:
            for match in re.finditer(r"\?([^\x00-\x7f]+)\"", answer["content"] or ""):
                found.add(match.group(1))
    for broken in sorted(found):
        tail = broken.encode("cp949")
        # '?' 하나가 먹은 바이트(1 ~ 2개)를 모른다. UTF-8 한자 두 개(6바이트)가 되도록 앞 바이트를 찾아 본다.
        hits = []
        for lead in range(0xE4, 0xEA):
            for mid in range(0x80, 0xC0):
                raw = bytes([lead, mid]) + tail
                try:
                    word = raw.decode("utf-8")
                except UnicodeDecodeError:
                    continue
                if ansi(raw + b'\\"') .startswith("?") and ansi(raw)[1:] == broken:
                    hits.append(word)
        print(f"- 깨진 글자 {broken!r} ← 모델이 쓴 글자 후보 {hits[:6]}{' …' if len(hits) > 6 else ''}")
    print("\n## 3) ollama 답(answers_s4.jsonl)의 한자 끝 답을 CP949로 풀면\n")
    rows = [json.loads(line) for line in Path("results/playstyle/20261212_phrase/answers_s4.jsonl").read_text(encoding="utf-8").splitlines() if line.strip()]
    total = broken_count = 0
    for row in rows:
        for answer in row["answers"]:
            content = answer["content"] or ""
            if not re.search(r"[^\x00-\x7f]", content):
                continue
            total += 1
            ok, why = parses(ansi(outer(content).encode("utf-8")))
            broken_count += not ok
            tail = re.search(r"[^\x00-\x7f]+", content).group(0)
            print(f"- {row['stage']} 라운드 {row['round']} {answer['order']}: 끝 글자 {tail} → {'읽힘(글자만 깨짐)' if ok else '**JSON 깨짐**'}")
    print(f"\n한자가 든 답 {total}개 가운데 LlamaLib에서 JSON이 깨질 답 {broken_count}개")


if __name__ == "__main__":
    main()
