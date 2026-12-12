#!/bin/bash
# MT-b 관문의 본 40판과 다시 묻기를 차례로 돌린다(문서 §7.1 · §12.4). 한 번에 프로세스 하나다.
#   1) 9B가 둔 판: 스테이지 열(둘씩 다섯 묶음) × 상대 rush · plan8:c1 × 씨앗 141 · 142
#   2) 같은 판에 기억을 지운 물음, 다른 계획을 끼운 물음
#   3) 저장한 답만으로 다시 두어 같은지 확인, 기준과 조건문 계획의 같은 40판(CPU)
# 끝난 묶음(battles.csv가 있는 폴더)은 건너뛴다. 끊긴 묶음의 폴더는 results/sim/_interrupted_mtb로 치운다(앞의 답은 저장한 답에서 읽는다).
# 사용(LLMTest에서): bash results/playstyle/20261211_cmdplan/mtb_run.sh <도장> <GPU 기록을 임시로 받을 파일>
STAMP=$1; GPU_RAW=$2
if [ -z "$STAMP" ] || [ -z "$GPU_RAW" ]; then echo "사용: mtb_run.sh <도장> <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261211_cmdplan
BOUND=results/playstyle/20261203_il/il_bound.py
export LLM_RUNNER_CONFIG=config/llm_runner.9b.json PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
finish() { kill $GPU_PID 2>/dev/null; tr -d '\r' < "$GPU_RAW" > "$D/gpu_mtb_$STAMP.csv"; echo "[$(date +%H:%M:%S)] 끝 종료 코드 $1"; exit $1; }
GROUPS_OF=("22 23" "24 26" "29 30" "31 32" "33 34")
for i in 1 2 3 4 5; do
  NAME=${STAMP}_mtb_gate_g$i; OUT=results/sim/$NAME; TRY=""
  if [ -f "$OUT/battles.csv" ]; then echo "건너뜀 $NAME"; continue; fi
  if [ -d "$OUT" ]; then mkdir -p results/sim/_interrupted_mtb; TRY="_try$(date +%H%M%S)"; mv "$OUT" "results/sim/_interrupted_mtb/${NAME}${TRY}"; fi
  STAGES=""; for n in ${GROUPS_OF[$((i-1))]}; do STAGES="$STAGES Combat_LD_P$n"; done
  echo "[$(date +%H:%M:%S)] 시작 $NAME"
  python $BOUND "$D/cpu_mtb_gate_g$i$TRY.tsv" python sim/run.py --stages $STAGES --player rush,plan8:c1 --enemy tac:plan:llm \
    --seeds 2 --seed-start 141 --log --out "$OUT" 2> "$D/mtb_gate_g$i$TRY.err" | tr -d '\r' > "$D/mtb_gate_g$i$TRY.txt"
  CODE=${PIPESTATUS[0]}; if [ "$CODE" != "0" ]; then echo "멈춤: $NAME 종료 코드 $CODE"; finish 1; fi
done
for kind in none swap; do
  if [ -f "$D/${STAMP}_mtb_gate_$kind.jsonl" ]; then echo "건너뜀 $kind"; continue; fi
  echo "[$(date +%H:%M:%S)] 다시 묻기 $kind"
  python $BOUND "$D/cpu_mtb_$kind.tsv" python $D/plan_gate.py ask $kind ${STAMP}_mtb_gate 2> "$D/mtb_$kind.err" | tr -d '\r' > "$D/mtb_$kind.txt"
  CODE=${PIPESTATUS[0]}; if [ "$CODE" != "0" ]; then echo "멈춤: $kind 종료 코드 $CODE"; finish 1; fi
done
echo "[$(date +%H:%M:%S)] 저장한 답으로 다시 두기"
python $BOUND "$D/cpu_mtb_replay.tsv" python $D/plan_replay.py ${STAMP}_mtb_gate --jobs 4 2> "$D/mtb_replay.err" | tr -d '\r' > "$D/mtb_replay.txt"
echo "[$(date +%H:%M:%S)] 기준과 조건문 계획의 같은 판"
for i in 1 2 3 4 5; do
  STAGES=""; for n in ${GROUPS_OF[$((i-1))]}; do STAGES="$STAGES Combat_LD_P$n"; done
  python $BOUND "$D/cpu_mtb_ref_g$i.tsv" python sim/run.py --stages $STAGES --player rush,plan8:c1 --enemy tac,tac:plan:rule \
    --seeds 2 --seed-start 141 --log --out "results/sim/${STAMP}_mtb_ref_g$i" 2> "$D/mtb_ref_g$i.err" | tr -d '\r' > "$D/mtb_ref_g$i.txt"
  CODE=${PIPESTATUS[0]}; if [ "$CODE" != "0" ]; then echo "멈춤: 기준 묶음 $i 종료 코드 $CODE"; finish 1; fi
done
finish 0
