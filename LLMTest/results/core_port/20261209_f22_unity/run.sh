#!/usr/bin/env bash
# RB-f2.2(Core에 결정을 받는 자리를 더함)의 되돌림 확인: 하네스의 tac · tacllm 기록이 더하기 전과 같은가, 전체 시험.
# 저장소 루트에서 부른다. 인자: 임시 폴더.
S="$1"
BOUND="LLMTest/results/playstyle/20261203_il/il_bound.py"
FIX="N5,N6,N8,A8,R8,X8,T8,H8,G16,W8,U8,MIX,TER,STL"
EXE="$S/f22/bin/Harness/debug/ProjectL.Tests.Core.exe"
export PYTHONIOENCODING=utf-8

gate() {
    for try in 1 2 3 4 5 6; do
        line=$(python "$S/cpu_now.py" 10)
        echo "$line"
        value=$(echo "$line" | sed -E 's/.*CPU ([0-9.]+)%.*/\1/')
        if python -c "import sys; sys.exit(0 if float(sys.argv[1]) < 50 else 1)" "$value"; then return 0; fi
        echo "50% 이상이라 5분 기다린다"
        sleep 300
    done
    return 1
}

echo "== tac 모드"
gate || exit 3
python "$BOUND" "$S/f22_cpu_tac.tsv" "$EXE" tac "$FIX" 1,7 "$S/f22_tac_records.jsonl" 3 > "$S/f22_tac.txt" 2>&1
echo "exit $?"; tail -1 "$S/f22_tac.txt"
cmp "$S/base_tac_records.jsonl" "$S/f22_tac_records.jsonl" && echo "tac 기록이 이 작업을 시작하기 전과 같다(2,151줄)"
echo "== tacllm 모드"
gate || exit 3
python "$BOUND" "$S/f22_cpu_tacllm.tsv" "$EXE" tacllm "$FIX" 1,7 "$S/f22_llm_records.jsonl" 3 > "$S/f22_tacllm.txt" 2>&1
echo "exit $?"; grep -E "text check|^totals|never passed|^tac llm" "$S/f22_tacllm.txt"
grep -c "listener exception swallowed" "$S/f22_tacllm.txt"
grep -c "Decided .* but the records\|LISTENER EXCEPTION" "$S/f22_tacllm.txt"
python "$S/diff_records.py" "$S/fix1_llm_records.jsonl" "$S/f22_llm_records.jsonl"
grep -c "" "$S/f22_llm_records.jsonl"
echo "== 전체 시험"
gate || exit 3
python "$BOUND" "$S/f22_cpu_tests.tsv" python -m unittest discover -s LLMTest/tests > "$S/f22_tests.txt" 2>&1
echo "exit $?"; tail -4 "$S/f22_tests.txt"
echo "== 끝"
