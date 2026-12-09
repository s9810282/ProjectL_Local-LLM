#!/bin/bash
# RB-e 본 측정의 LLM 설정 하나를 묶음(판 셋씩 다섯)마다 차례로 돌린다. 한 번에 프로세스 하나다(LLM 요청은 한 번에 하나).
# 끝난 묶음(battles.csv가 있는 폴더)은 건너뛴다. 끊긴 묶음의 폴더는 results/sim/_interrupted_rbe3/로 치우고 처음부터 다시 돈다
# (앞의 답은 저장한 답에서 읽는다). 묶음마다 il_bound.py가 코어 10개로 묶고 우선순위를 낮추고 CPU를 10초마다 적는다.
# 사용(LLMTest에서): bash results/playstyle/20261208_rbe/rbe_llm_run.sh <도장> <꼬리표> <적 이름> [씨앗 시작=24] [씨앗 수=2]
STAMP=$1; TAG=$2; ENEMY=$3; SEED_START=${4:-24}; SEEDS=${5:-2}
R=results/playstyle/20261208_rbe
STAGE_GROUPS=("20 21 22" "23 24 25" "26 27 28" "29 30 31" "32 33 34")
FAILED=0
for i in 1 2 3 4 5; do
  NAME=${STAMP}_rbe3_${TAG}_g$i
  OUT=results/sim/$NAME
  if [ -f "$OUT/battles.csv" ]; then echo "건너뜀 $NAME (이미 끝남)"; continue; fi
  TRY=""
  if [ -d "$OUT" ]; then
    mkdir -p results/sim/_interrupted_rbe3
    TRY="_try$(date +%H%M%S)"
    mv "$OUT" "results/sim/_interrupted_rbe3/${NAME}${TRY}"
    echo "끊긴 폴더를 치움: ${NAME}${TRY}"
  fi
  STAGES=""; for n in ${STAGE_GROUPS[$((i-1))]}; do STAGES="$STAGES Combat_LD_P$n"; done
  python results/playstyle/20261203_il/il_bound.py "$R/cpu_e3_${TAG}_g$i$TRY.tsv" python sim/run.py --stages $STAGES     --player rush,plan8:c1,plan8:r0:c1 --enemy "$ENEMY" --seeds $SEEDS --seed-start $SEED_START --log --out "$OUT"     2> "results/sim/$NAME.err" | tr -d '\r' > "$R/e3_main_${TAG}_g$i$TRY.txt"
  CODE=${PIPESTATUS[0]}
  echo "끝 $NAME: $CODE ($(date +%H:%M:%S))"
  if [ "$CODE" != "0" ]; then FAILED=1; echo "멈춤: 종료 코드가 0이 아니다"; break; fi
done
exit $FAILED
