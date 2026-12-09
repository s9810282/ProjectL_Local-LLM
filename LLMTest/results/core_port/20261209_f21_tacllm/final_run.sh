#!/usr/bin/env bash
# RB-f2.1의 마지막 확인을 차례로 돌린다(한 번에 하나씩, 코어를 묶고 우선순위를 낮춰). 저장소 루트에서 부른다.
# 인자: 임시 폴더. 결과는 그 폴더의 final_*.txt와 cpu_final_*.tsv에 남는다.
S="$1"
BOUND="LLMTest/results/playstyle/20261203_il/il_bound.py"
FIX="N5,N6,N8,A8,R8,X8,T8,H8,G16,W8,U8,MIX,TER,STL"
export PYTHONIOENCODING=utf-8
rm -rf "$S/final"
echo "== 1 하네스 빌드(평소 조건)"
python "$BOUND" "$S/cpu_final_build.tsv" dotnet build LLMTest/core_port/harness/Harness --artifacts-path "$S/final" -v q > "$S/final_build.txt" 2>&1
grep -E "경고 [0-9]+개|오류 [0-9]+개" "$S/final_build.txt" | sort -u
EXE="$S/final/bin/Harness/debug/ProjectL.Tests.Core.exe"
echo "== 2 tac 모드: 고치기 전 기록과 같은가"
python "$BOUND" "$S/cpu_final_tac.tsv" "$EXE" tac "$FIX" 1,7 "$S/final_tac_records.jsonl" 3 > "$S/final_tac.txt" 2>&1
echo "exit $?"; tail -1 "$S/final_tac.txt"
cmp "$S/base_tac_records.jsonl" "$S/final_tac_records.jsonl" && echo "기록 파일이 고치기 전과 같다(2,151줄)"
python - "$S/base_tac_stdout.txt" "$S/final_tac.txt" <<'EOF'
import sys
def actions(path):
    rows = []
    for line in open(path, encoding="utf-8", errors="replace"):
        parts = line.rstrip("\n").split(" | ")
        if len(parts) >= 7:
            rows.append((parts[0], parts[1], parts[4], parts[5], parts[6]))
    return rows
a, b = actions(sys.argv[1]), actions(sys.argv[2])
print("tac 모드의 줄(결정 수, 거절, 넘김, 벽 견줌, 되풀이, 행동 목록):", len(a), len(b), "같음" if a == b else "다름")
EOF
echo "== 3 tacllm 모드"
python "$BOUND" "$S/cpu_final_tacllm.tsv" "$EXE" tacllm "$FIX" 1,7 "$S/final_llm_records.jsonl" 3 > "$S/final_tacllm.txt" 2>&1
echo "exit $?"; grep -E "text check|^totals|never passed|^tac llm" "$S/final_tacllm.txt"; grep -c "" "$S/final_llm_records.jsonl"
grep -c "same as Tactical" "$S/final_tacllm.txt"; grep -c "DIFFERS" "$S/final_tacllm.txt"
echo "== 4 하네스 기록 대 시뮬레이터"
python "$BOUND" "$S/cpu_final_parity.tsv" python LLMTest/tools/core_tac_harness.py "$S/final_llm_records.jsonl" > "$S/final_parity.txt" 2>&1
echo "exit $?"; tail -3 "$S/final_parity.txt"; grep -c " OK$" "$S/final_parity.txt"; grep -c " DIFF$" "$S/final_parity.txt"
python "$BOUND" "$S/cpu_final_parity_tac.tsv" python LLMTest/tools/core_tac_harness.py "$S/final_tac_records.jsonl" > "$S/final_parity_tac.txt" 2>&1
echo "exit $?"; tail -3 "$S/final_parity_tac.txt"
echo "== 5 내보내기 시험 어셈블리 형 검사(개발 조건으로 빌드한 Core)"
python "$BOUND" "$S/cpu_final_devbuild.tsv" dotnet build LLMTest/core_port/harness/Application -p:ResearchDevelopment=true --artifacts-path "$S/final_dev" -v q > "$S/final_devbuild.txt" 2>&1
grep -E "경고 [0-9]+개|오류 [0-9]+개" "$S/final_devbuild.txt" | sort -u
python "$S/typecheck_dump.py" . "$S/final_dev/bin" "$S" > "$S/final_typecheck.txt" 2>&1
head -4 "$S/final_typecheck.txt"
echo "== 6 견줌 도구의 LLM 갈래(흉내 폴더, 배관 확인)"
rm -rf "$S/synth_dump"
python "$BOUND" "$S/cpu_final_synth.tsv" python "$S/synth_llm_dump.py" LLMTest LLMTest/results/core_compare/20261208_tac_base_gh "$S/synth_dump" > "$S/final_synth.txt" 2>&1
tail -2 "$S/final_synth.txt"
python "$BOUND" "$S/cpu_final_synthcompare.tsv" python LLMTest/tools/core_compare.py tac "$S/synth_dump" > "$S/final_synthcompare.txt" 2>&1
echo "exit $?"; grep -E "V3 같음|U2|U3|화면 글자|고르는 층|^\| (skip|single|adopted)" "$S/final_synthcompare.txt" | head -14
python LLMTest/tools/core_compare.py same LLMTest/results/core_compare/20261208_tac_base_gh "$S/synth_dump" | tail -2
echo "== 7 전체 시험"
python "$BOUND" "$S/cpu_final_tests.tsv" python -m unittest discover -s LLMTest/tests > "$S/final_tests.txt" 2>&1
echo "exit $?"; tail -4 "$S/final_tests.txt"
echo "== CPU"
for f in "$S"/cpu_final_*.tsv; do python - "$f" <<'EOF'
import sys
rows = [float(line.split("\t")[1]) for line in open(sys.argv[1], encoding="utf-8").read().splitlines()[1:] if "\t" in line]
print(sys.argv[1].split("cpu_final_")[1], "표본", len(rows), "최대", max(rows) if rows else None, "90% 넘음", sum(r > 90 for r in rows))
EOF
done
echo "== 끝"
