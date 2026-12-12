#!/bin/bash
# 고친 확인 프로그램(UTF-8)으로 S4 두 순서 관문을 캐시 없이 다시 묻는다(설계 §10.10). 출력 파일이 있으면 멈춘다(덮어쓰지 않는다).
# 사용(LLMTest에서): bash results/playstyle/20261212_phrase/s4_llamalib_fix_run.sh <GPU 기록을 임시로 받을 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: s4_llamalib_fix_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_phrase
BOUND=results/playstyle/20261203_il/il_bound.py
OUT=$D/answers_s4_llamalib_fix.jsonl
if [ -e "$OUT" ]; then echo "이미 있습니다: $OUT"; exit 2; fi
export LLM_RUNNER_CONFIG=config/llm_runner.9b.json PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
echo "[$(date +%H:%M:%S)] 시작 → $OUT"
python $BOUND "$D/cpu_s4_llamalib_fix.tsv" python $D/s4_llamalib.py ask results/playstyle/20261211_cmdplan/order_boards_tune.jsonl "$OUT" --no-cache 2> "$D/s4_llamalib_fix.err" | tr -d '\r' > "$D/s4_llamalib_fix.txt"
CODE=${PIPESTATUS[0]}
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_s4_llamalib_fix.csv"
if [ "$CODE" = "0" ]; then
  python $D/probe_fix_check.py compare $D/answers_s4_llamalib.jsonl "$OUT" | tr -d '\r' > "$D/probe_fix_r2.txt"
  python $D/s4_llamalib.py report results/playstyle/20261211_cmdplan/order_answers_tune_v2.jsonl "$OUT" $D/answers_s4.jsonl $D/answers_s4_rep.jsonl | tr -d '\r' > "$D/s4_llamalib_fix_report.txt"
fi
echo "[$(date +%H:%M:%S)] 끝 종료 코드 $CODE"
exit $CODE
