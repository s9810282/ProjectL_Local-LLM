#!/bin/bash
# PB-c의 C8: 참고 무리 R′(조건의 수만 판에 실제로 나온 값에서 뽑은 무작위 40개)의 체. G2 판정(judge.txt, 12-15 18:43)이 나온 뒤에 돌린다. G2의 판정에는 쓰지 않는다(설계 §10.7).
# 사용(LLMTest에서): bash results/playstyle/20261215_pbc/run_third.sh
B=results/playstyle/20261215_pbb; D=results/playstyle/20261215_pbc; BACK=../20261215_pbc; IL=results/playstyle/20261203_il/il_bound.py
[ -s $D/judge.txt ] || { echo "G2 판정이 먼저다"; exit 1; }
S=$(tr -d '\r\n' < $D/stamp.txt)
N=$(ls $D/seen | grep json | sed 's/.json//' | tr '\n' ' ')
python $B/launch.py cheap $S --books $D/seen --first-seed 151 --logs $D --max 8 --start-below 65 --log seen_cheap $N > $D/launch_seen_cheap.txt 2>&1 || exit 1
python $B/sieve.py cheap $S $N --out $BACK/cheap_s.json > $D/cheap_s.txt 2>&1 || exit 1
python $D/verdict.py same $S $N --out $D/same_s.json > $D/same_s.txt 2>&1 || exit 1
M=$(python $D/verdict.py next $D/cheap_s.json $D/same_s.json | tr -d '\r')
echo "본 체로: R′ $M"
python $B/launch.py main $S --books $D/seen --first-seed 151 --logs $D --max 8 --start-below 65 --log seen_main $M > $D/launch_seen_main.txt 2>&1 || exit 1
python $IL $D/cpu_values_s.tsv python $B/sieve.py values $S --data $D/values $M > $D/values_s.txt 2>&1 || exit 1
python $B/sieve.py main $S --data $D/values --cheap $BACK/cheap_s.json --out $BACK/main_s.json $M > $D/main_s.txt 2>&1 || exit 1
python $D/verdict.py judge --l $D/cheap_l.json $D/same_l.json $D/main_l.json --r $D/cheap_s.json $D/same_s.json $D/main_s.json --other "R′(실제 값, 참고)" --asked 40 > $D/judge_seen.txt 2>&1 || exit 1
cat $D/judge_seen.txt
