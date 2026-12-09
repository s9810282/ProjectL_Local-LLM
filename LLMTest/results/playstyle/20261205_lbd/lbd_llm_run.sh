#!/bin/bash
# LLM 단계 본 측정의 LLM 설정 셋을 차례로 돌린다(계획 §7.6). LLM 요청은 한 번에 하나만 보내므로 프로세스도 하나씩이다.
# 판 묶음(세 판씩 다섯)마다 폴더 하나. 끝난 묶음(run.json이 있음)은 건너뛰어, 끊겨도 다시 띄우면 이어서 돈다.
# 끊긴 묶음의 폴더는 지우지 않고 이름을 바꿔 둔다. 받은 답은 저장한 답에 남아 있어 다시 돌 때 묻지 않는다.
# 사용(LLMTest에서): bash results/playstyle/20261205_lbd/lbd_llm_run.sh <측정 접두(예: 20261205T…Z_lbd)>
PREFIX="$1"
L=results/playstyle/20261205_lbd
GROUPS_=("Combat_LD_P20 Combat_LD_P21 Combat_LD_P22" "Combat_LD_P23 Combat_LD_P24 Combat_LD_P25" "Combat_LD_P26 Combat_LD_P27 Combat_LD_P28" "Combat_LD_P29 Combat_LD_P30 Combat_LD_P31" "Combat_LD_P32 Combat_LD_P33 Combat_LD_P34")
# GPU 온도와 전력을 10초마다 적는다(2026-12-05에 PC가 두 번 비정상 종료돼, 재는 동안의 GPU 상태를 남긴다).
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv,noheader -l 10 >> $L/gpu_main.csv 2>/dev/null &
GPU_LOG=$!
for pair in "reckless:band80:llm:reckless" "cautious:band80:llm:cautious" "llm:llm"; do
  tag=${pair%%:*}; cfg=${pair#*:}
  for g in 1 2 3 4 5; do
    out=results/sim/${PREFIX}_${tag}_g${g}
    if [ -f "$out/run.json" ]; then echo "건너뜀(끝난 묶음) $out" >> $L/main_llm_progress.txt; continue; fi
    if [ -d "$out" ]; then n=1; while [ -e "${out}_interrupted_${n}" ]; do n=$((n + 1)); done; mv "$out" "${out}_interrupted_${n}"; fi
    # 같은 묶음을 다시 돌릴 때 앞의 로그와 CPU 기록을 덮어쓰지 않게 번호를 붙인다.
    k=""; n=2; while [ -e "$L/main_${tag}_g${g}${k}.log" ]; do k="_try${n}"; n=$((n + 1)); done
    PYTHONIOENCODING=utf-8 python results/playstyle/20261203_il/il_bound.py $L/cpu_main_${tag}_g${g}${k}.tsv python sim/run.py --stages ${GROUPS_[$((g - 1))]} --player rush,plan8:c1,plan8:r0:c1 --enemy $cfg --seeds 2 --log --out $out > $L/main_${tag}_g${g}${k}.log 2>&1
    code=$?      # 2026-12-05 고침: 앞에서는 date의 종료 코드(늘 0)가 찍혔다
    echo "$(date +%H:%M:%S) ${tag} g${g} 종료 코드 ${code}" >> $L/main_llm_progress.txt
    if [ "$code" != "0" ]; then echo "$(date +%H:%M:%S) 오류로 멈춤: $L/main_${tag}_g${g}${k}.log" >> $L/main_llm_progress.txt; kill $GPU_LOG 2>/dev/null; exit 1; fi
  done
done
kill $GPU_LOG 2>/dev/null
echo "$(date +%H:%M:%S) 모두 끝" >> $L/main_llm_progress.txt
