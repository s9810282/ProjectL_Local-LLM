#!/bin/bash
# 9B 지휘관의 본 측정을 차례로 돌린다: LLM 지휘관(GPU, 묶음 다섯을 차례로) -> 룰 쪽 설정 일곱(CPU, 한 번에 여섯 묶음까지).
# 둘은 겹치지 않는다. LLM 쪽이 오류로 끝나면 룰 쪽을 띄우지 않고 멈춘다. 기록 확인과 값은 이 스크립트가 하지 않는다.
# 사용(LLMTest에서): bash results/playstyle/20261210_cmd9bm/cmd9bm_chain.sh <도장> <씨앗 시작> <씨앗 수> <GPU 기록을 임시로 받을 파일>
#   GPU 기록은 nvidia-smi가 CRLF로 쓰므로 임시 파일에 받았다가 끝에 LF로 바꿔 이 폴더에 둔다.
#   [한 번에 띄울 룰 쪽 묶음 수=6]: 다른 프로그램(사용자의 게임)이 CPU를 쓰고 있으면 5로 낮춘다.
STAMP=$1; SEED_START=$2; SEEDS=$3; GPU_RAW=$4; MAX=${5:-6}
if [ -z "$GPU_RAW" ]; then echo "사용: cmd9bm_chain.sh <도장> <씨앗 시작> <씨앗 수> <GPU 임시 파일> [룰 쪽 묶음 수]"; exit 2; fi
D=results/playstyle/20261210_cmd9bm
if [ -e "$D/gpu_main_llm.csv" ] || [ -e "$D/main_cpu_launch.txt" ]; then echo "이미 돌린 폴더입니다(덮어쓰지 않는다)"; exit 2; fi
echo "[$(date +%H:%M:%S)] LLM 지휘관 시작: 도장 $STAMP, 씨앗 $SEED_START 부터 $SEEDS 개"
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
bash "$D/cmd9bm_llm_run.sh" "$STAMP" "$SEED_START" "$SEEDS"
code=$?
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_main_llm.csv"
echo "[$(date +%H:%M:%S)] LLM 지휘관 끝: 종료 코드 $code"
if [ $code -ne 0 ]; then echo "멈춤: LLM 쪽이 오류로 끝나 룰 쪽을 띄우지 않았습니다"; exit $code; fi
echo "[$(date +%H:%M:%S)] 룰 쪽 설정 일곱 시작(한 번에 $MAX 묶음까지)"
python results/playstyle/20261204_ra0/il_launch.py tac=tac reck=tac:reckless caut=tac:cautious rand=tac:cmd:rand rule=tac:cmd:rule3 \
  table=tac:cmd:table game=game --players rush,plan8:c1,plan8:r0:c1 --seeds "$SEEDS" --seed-start "$SEED_START" --max "$MAX" \
  --cpu-log "$D/cpu_main_cpu.tsv" --prefix cmd9bm 2> "$D/main_cpu_launch.err" | tr -d '\r' > "$D/main_cpu_launch.txt"
code=${PIPESTATUS[0]}
echo "[$(date +%H:%M:%S)] 룰 쪽 끝: 종료 코드 $code"
head -1 "$D/main_cpu_launch.txt"
tail -1 "$D/main_cpu_launch.txt" | cut -c1-80
exit $code
