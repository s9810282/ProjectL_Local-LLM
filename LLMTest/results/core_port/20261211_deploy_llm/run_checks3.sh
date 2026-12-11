#!/bin/bash
# 한글 경로 고침의 확인 K1 ~ K4(expect_korean.txt). 저장소 루트에서: bash LLMTest/results/core_port/20261211_deploy_llm/run_checks3.sh
# 하나라도 온전히 끝나지 않으면(키보드 점검 실패, 남은 프로세스) 뒤의 것을 띄우지 않는다.
export PYTHONIOENCODING=utf-8
REL="LLMTest/results/core_port/20261211_deploy_llm"
WIN="$(cygpath -w "$(pwd)/$REL")"
TEMP_WIN='C:\Users\User\AppData\Local\Temp'
DEV="$TEMP_WIN\\ProjectL_ResearchBuild_MONO_LLM_MODEL_P30"
SHIP="$TEMP_WIN\\ProjectL_ResearchBuild_MONO_REL_LLM_MODEL_LOBBY"
MODEL="$(cygpath "$SHIP")/ProjectL_Research_Data/StreamingAssets/ResearchLlm"
LINK="$TEMP_WIN\\한글 폴더 시험"

launch() { # 이름, 빌드 폴더, 나머지 인자
  local name="$1" build="$2"; shift 2
  echo "== $name $(date +%H:%M:%S)"
  powershell -NoProfile -ExecutionPolicy Bypass -Command "[Console]::OutputEncoding=[Text.Encoding]::UTF8; & '$(cygpath -w "$(pwd)/LLMTest/core_port/autoplay/run_player_llm.ps1")' -Build '$build' -Out '$WIN\\$name' $*" 2>&1 | tr -d '\r' > "$REL/${name}_console.txt"
  local code=${PIPESTATUS[0]}
  cut -c1-260 "$REL/${name}_console.txt"
  if [ "$code" -ne 0 ] || [ ! -f "$REL/$name/end.txt" ] || ! grep -q "after5s game 0" "$REL/$name/end.txt"; then
    echo "!! $name: 실행이 온전히 끝나지 않았다(종료 값 $code)"; return 1
  fi
}

korean() { # 이름, 가리킬 빌드 폴더, 나머지 인자: 한글이 든 폴더 연결을 만들어 띄우고 연결만 지운다
  local name="$1" target="$2"; shift 2
  powershell -NoProfile -Command "New-Item -ItemType Junction -Path '$LINK' -Target '$target' | Out-Null"
  launch "$name" "$LINK" "$@"; local code=$?
  powershell -NoProfile -Command "[IO.Directory]::Delete('$LINK', \$false)"
  return $code
}

# K3: 배포 빌드, 한글 폴더, 인자 없이. 가장 먼저 본다(모델이 올라오지 않으면 뒤의 것을 볼 까닭이 없다).
korean ship_korean_fixed "$SHIP" -Mode play -Bare -CloseAfterSeconds 60 || exit 1
if ! grep -q "LLM service created successfully" "$REL/ship_korean_fixed/player.log"; then echo "!! 한글 폴더에서 모델이 올라오지 않았다"; exit 1; fi

# K4: 배포 빌드, 영문 경로, 인자 없이.
launch ship_bare_fixed "$SHIP" -Mode play -Bare -CloseAfterSeconds 60 || exit 1

# K1 · K2: 개발 빌드, 한글 폴더, 자동 재생. 같은 요청을 게임 밖에 다시 묻고, 앞의 Mono 실행과도 견준다.
korean dev_korean_auto "$DEV" -Mode auto -Model bundled || exit 1
cat "$REL/dev_korean_auto/llm/load.json"; echo
(cd LLMTest && python results/playstyle/20261203_il/il_bound.py "results/core_port/20261211_deploy_llm/dev_korean_auto/cpu_u5.tsv" \
  python results/core_port/20261211_f23_unity/u5_same_answer.py "results/core_port/20261211_deploy_llm/dev_korean_auto/llm" 2>&1 | tr -d '\r' > "results/core_port/20261211_deploy_llm/dev_korean_auto/u5_same_answer.txt")
tail -6 "$REL/dev_korean_auto/u5_same_answer.txt"
python LLMTest/results/core_port/20261211_build_llm/summary_run.py "$REL/dev_korean_auto/llm" | tr -d '\r' | tee "$REL/dev_korean_auto/summary.txt"
python LLMTest/results/core_port/20261211_build_llm/compare_runs.py LLMTest/results/core_port/20261211_build_llm/mono_run1/llm "$REL/dev_korean_auto/llm" | tr -d '\r' | tee "$REL/dev_korean_auto/compare_with_mono_run1.txt"
echo "== 끝 $(date +%H:%M:%S)"
