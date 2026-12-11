#!/bin/bash
# BM-2(2026-12-11): 같은 빌드로 재는 실행 둘과 LLM을 끈 실행 하나. 재는 실행마다 바로 뒤에 같은 요청을 게임 밖에 다시 묻는다.
# 저장소 루트에서: bash LLMTest/results/core_port/20261211_build_llm/run_bm2.sh <빌드 폴더> <이름 앞머리>
# 하나라도 실패하면(키보드 점검, 남은 프로세스 등) 뒤의 것을 띄우지 않는다.
export PYTHONIOENCODING=utf-8
BUILD="$1"; TAG="$2"
REL="LLMTest/results/core_port/20261211_build_llm"
WIN="$(cygpath -w "$(pwd)/$REL")"

launch() { # 이름, 나머지 인자
  local name="$1"; shift
  echo "== $name $(date +%H:%M:%S)"
  powershell -NoProfile -ExecutionPolicy Bypass -Command "[Console]::OutputEncoding=[Text.Encoding]::UTF8; & '$(cygpath -w "$(pwd)/LLMTest/core_port/autoplay/run_player_llm.ps1")' -Build '$BUILD' -Out '$WIN\\$name' -Mode auto $*" > "$REL/${name}_console.txt" 2>&1
  local code=$?
  cut -c1-260 "$REL/${name}_console.txt"
  if [ $code -ne 0 ] || [ ! -f "$REL/$name/end.txt" ] || ! grep -q "after5s game 0" "$REL/$name/end.txt"; then
    echo "!! $name: 실행이 온전히 끝나지 않았다(종료 값 $code). 여기서 멈춘다"; exit 1
  fi
}

again() { # 이름
  echo "-- $1: 게임 밖에 다시 묻기 $(date +%H:%M:%S)"
  (cd LLMTest && python results/playstyle/20261203_il/il_bound.py "results/core_port/20261211_build_llm/$1/cpu_u5.tsv" \
    python results/core_port/20261211_f23_unity/u5_same_answer.py "results/core_port/20261211_build_llm/$1/llm" \
    > "results/core_port/20261211_build_llm/$1/u5_same_answer.txt" 2>&1)
  tail -6 "$REL/$1/u5_same_answer.txt"
  python "$REL/summary_run.py" "$REL/$1/llm" | tee "$REL/$1/summary.txt"
  python "$REL/gpu_split.py" "$REL/$1/gpu.tsv" "$REL/$1/llm" | tee "$REL/$1/gpu_split.txt"
}

launch "${TAG}_run1"
again "${TAG}_run1"
launch "${TAG}_run2" -CloseAfterSeconds 150
again "${TAG}_run2"
if [ "$3" != "nooff" ]; then launch "${TAG}_off" -Llm off; fi
echo "== 끝 $(date +%H:%M:%S)"
