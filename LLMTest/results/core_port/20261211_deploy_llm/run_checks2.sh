#!/bin/bash
# 배포용 LLM 빌드의 남은 확인 D5 · D6(expect.txt). 첫 묶음(run_checks.sh)이 키보드 멈춤으로 D5에서 끊겨 나머지만 다시 돈다.
# 저장소 루트에서: bash LLMTest/results/core_port/20261211_deploy_llm/run_checks2.sh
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

# D5: 모델 폴더를 빼고 띄운다. 끝나면 되돌린다.
mv "$MODEL" "${MODEL}_off" || exit 1
launch ship_no_model2 "$SHIP" -Mode play -Bare -CloseAfterSeconds 40; code=$?
mv "${MODEL}_off" "$MODEL" || { echo "!! 모델 폴더를 되돌리지 못했다"; exit 1; }
[ $code -eq 0 ] || exit 1

# D6: 한글이 든 폴더 이름. 빌드를 가리키는 폴더 연결을 만들어 띄우고, 연결만 지운다.
powershell -NoProfile -Command "New-Item -ItemType Junction -Path '$LINK' -Target '$SHIP' | Out-Null"
launch ship_korean_folder "$LINK" -Mode play -Bare -CloseAfterSeconds 60; code=$?
powershell -NoProfile -Command "[IO.Directory]::Delete('$LINK', \$false)"
cat "$REL/ship_korean_folder/llm/load.json" 2>/dev/null; echo
echo "== 끝 $(date +%H:%M:%S), 모델 파일: $(ls "$MODEL" | tr '\n' ' ')"
exit $code
