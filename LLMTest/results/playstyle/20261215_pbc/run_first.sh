#!/bin/bash
# PB-c의 첫 묶음: PB-b의 본 체가 끝나기를 기다렸다가 기준 룰 · 복제 · L · R의 싼 체(씨앗 151), 이어서 기준 룰 · 복제의 나머지 씨앗(152 ~ 158).
# 사용(LLMTest에서): bash results/playstyle/20261215_pbc/run_first.sh
B=results/playstyle/20261215_pbb; D=results/playstyle/20261215_pbc
until [ -s $B/launch_main.json ]; do sleep 5; done
STAMP=$(date -u +%Y%m%dT%H%M%SZ)_pbc; echo $STAMP > $D/stamp.txt
NAMES=$(cd $D; ls llm rand | grep json | sed 's/.json//' | tr '\n' ' ')
ARGS="--books $D/llm --books $D/rand --first-seed 151 --logs $D --max 8 --start-below 65"
python $B/launch.py cheap $STAMP $ARGS --log cheap tac game $NAMES > $D/launch_cheap.txt 2>&1 || exit 1
python $B/launch.py main $STAMP $ARGS --log base tac game > $D/launch_base.txt 2>&1 || exit 1
