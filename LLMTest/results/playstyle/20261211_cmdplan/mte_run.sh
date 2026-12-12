#!/bin/bash
# MT-e 싼 관문 한 묶음을 묻는다(명령문 문서 §8). 새 판은 두지 않는다. 한 번에 프로세스 하나다.
#   tune: 조정용 76개(order_boards_tune.jsonl), gate: 본 315개(order_boards_gate.jsonl)
# 답은 캐시에도 쌓이니 끊겨도 다시 돌리면 앞의 답은 캐시에서 읽는다. 출력 파일이 있으면 멈춘다(덮어쓰지 않는다).
# 사용(LLMTest에서): bash results/playstyle/20261211_cmdplan/mte_run.sh <tune|gate> <꼬리표> <GPU 기록을 임시로 받을 파일> [지시문 파일 이름]
KIND=$1; TAG=$2; GPU_RAW=$3; PROMPT=$4
if [ -z "$KIND" ] || [ -z "$TAG" ] || [ -z "$GPU_RAW" ]; then echo "사용: mte_run.sh <tune|gate> <꼬리표> <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261211_cmdplan
BOUND=results/playstyle/20261203_il/il_bound.py
OUT=$D/order_answers_$TAG.jsonl
if [ -e "$OUT" ]; then echo "이미 있습니다: $OUT"; exit 2; fi
export LLM_RUNNER_CONFIG=config/llm_runner.9b.json PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
echo "[$(date +%H:%M:%S)] 시작 $KIND → $OUT ${PROMPT:-battle.order.v1.txt}"
python $BOUND "$D/cpu_mte_$TAG.tsv" python $D/order_gate.py ask "$D/order_boards_$KIND.jsonl" "$OUT" $PROMPT 2> "$D/mte_$TAG.err" | tr -d '\r' > "$D/mte_$TAG.txt"
CODE=${PIPESTATUS[0]}
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_mte_$TAG.csv"
if [ "$CODE" = "0" ]; then
  python $D/order_gate.py report "$OUT" | tr -d '\r' > "$D/mte_${TAG}_report.txt"
fi
echo "[$(date +%H:%M:%S)] 끝 종료 코드 $CODE"
exit $CODE
