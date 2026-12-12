#!/bin/bash
# S4를 게임 실행기(LlamaLib)로 두 순서 관문에 묻는다(설계 §10.7). 출력 파일이 있으면 멈춘다(덮어쓰지 않는다).
# 답은 캐시에도 쌓이니 끊겨도 다시 돌리면 앞의 답은 캐시에서 읽는다.
# 사용(LLMTest에서): bash results/playstyle/20261212_phrase/s4_llamalib_run.sh <GPU 기록을 임시로 받을 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: s4_llamalib_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_phrase
BOUND=results/playstyle/20261203_il/il_bound.py
OUT=$D/answers_s4_llamalib.jsonl
if [ -e "$OUT" ]; then echo "이미 있습니다: $OUT"; exit 2; fi
export LLM_RUNNER_CONFIG=config/llm_runner.9b.json PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
echo "[$(date +%H:%M:%S)] 시작 → $OUT"
python $BOUND "$D/cpu_s4_llamalib.tsv" python $D/s4_llamalib.py ask results/playstyle/20261211_cmdplan/order_boards_tune.jsonl "$OUT" 2> "$D/s4_llamalib.err" | tr -d '\r' > "$D/s4_llamalib.txt"
CODE=${PIPESTATUS[0]}
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_s4_llamalib.csv"
if [ "$CODE" = "0" ]; then
  python $D/s4_llamalib.py report results/playstyle/20261211_cmdplan/order_answers_tune_v2.jsonl "$OUT" $D/answers_s4.jsonl $D/answers_s4_rep.jsonl | tr -d '\r' > "$D/s4_llamalib_report.txt"
fi
echo "[$(date +%H:%M:%S)] 끝 종료 코드 $CODE"
exit $CODE
