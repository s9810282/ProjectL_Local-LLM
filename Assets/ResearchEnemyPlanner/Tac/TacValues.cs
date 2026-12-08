using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 새 룰 tac의 값(연구용, 설계 LLMTest/docs/2026-12-08-tac-core-port-design.md FP1). 시뮬레이터 <c>sim/tac_ai.py</c>의 상수와 같은 값이다.
    /// 모든 항은 정수 ‰(유닛 값 1,000 = 살아 있음 몫 500 + 체력 몫 500)이고 비율 계수는 백분율 정수다.
    /// 나눗셈은 음이 아닌 수에만 쓴다(FP11: 파이썬 <c>//</c>는 내림, C# <c>/</c>는 버림이라 음수에서 다르다). 부호는 나눈 뒤에 붙인다.
    /// 끄고 켜 보는 설정(c0·k0·p0·w0)과 값 토큰은 옮기지 않았다. 옮긴 것은 고침 5(기다리는 칸)를 켠 기준 줄이다.
    /// </summary>
    internal static class TacValues
    {
        /// <summary>살아 있음 몫(시뮬레이터 <c>ALIVE_SHARE</c>).</summary>
        internal const int AliveShare = 500;
        /// <summary>체력 몫(<c>HEALTH_SHARE</c>).</summary>
        internal const int HealthShare = 500;
        /// <summary>다음 턴 항의 상한, γ를 곱하기 전(<c>NEXT_TURN_CAP</c>).</summary>
        internal const int NextTurnCap = 1000;
        /// <summary>함께 맞음 항의 상한(<c>TOGETHER_CAP</c>).</summary>
        internal const int TogetherCap = 500;
        /// <summary>병종 자리 항 하나의 값(<c>PLACE_VALUE</c>).</summary>
        internal const int PlaceValue = 100;
        /// <summary>닿는 상대의 피해 합이 체력 이상일 때 잡힐 확률 %(<c>KILL_CHANCE</c>).</summary>
        internal const int KillChance = 55;
        /// <summary>닿기는 하지만 합이 체력에 못 미칠 때 %(<c>KILL_CHANCE_LOW</c>).</summary>
        internal const int KillChanceLow = 10;
        /// <summary>함께 덮일 수 있을 때 실제로 그렇게 맞을 확률 %(<c>TOGETHER_CHANCE</c>).</summary>
        internal const int TogetherChance = 35;
        /// <summary>아직 움직이지 않은 우리 유닛의 무게 %(<c>UNMOVED_WEIGHT</c>).</summary>
        internal const int UnmovedWeight = 50;
        /// <summary>기병이 상대 포병을 칠 때의 대상 값 %(<c>RIDER_CANNON_TARGET</c>).</summary>
        internal const int RiderCannonTarget = 120;

        // 기준 줄(시뮬레이터 BASE_ROW)
        /// <summary>λ: 잃는 것에 곱하는 %.</summary>
        internal const int Loss = 50;
        /// <summary>γ: 다음 턴 항의 할인 %.</summary>
        internal const int NextTurn = 50;
        /// <summary>μ: 함께 맞음에 곱하는 %.</summary>
        internal const int Together = 100;
        /// <summary>s: 공격 칸 쪽으로 한 걸음의 값 ‰.</summary>
        internal const int Step = 100;
        /// <summary>상대 메인의 대상 값 배수 %.</summary>
        internal const int MainTarget = 150;
        /// <summary>우리 본진에 닿는 상대의 대상 값 배수 %.</summary>
        internal const int HqThreat = 130;
        /// <summary>공격 의지: 상대를 맞히는 조준이 있는 후보에 더하는 값 ‰.</summary>
        internal const int Will = 100;

        /// <summary>결정 기록에 남기는 위쪽 후보 수(<c>TOP_KEPT</c>).</summary>
        internal const int TopKept = 6;
        /// <summary>
        /// 결정 기록에 실제로 남기는 수. 평소에는 <see cref="TopKept"/>다. 결정 내보내기의 진단 실행(RESEARCH_DUMP_TAC_TOP)만 늘린다.
        /// 기록에만 쓰이고 결정에는 쓰이지 않는다.
        /// </summary>
        internal static int RecordTop = TopKept;
        /// <summary>
        /// 기믹 무게 %: 기믹으로 잃는 유닛 값에 곱한다. 시뮬레이터에는 없고 게임 쪽 판에만 있다(설계 §12 GH4 · GH5).
        /// λ · 병종 줄 · 성격 줄은 곱하지 않는다(상대가 어떻게 칠지의 어림이 아니라 예보된 손실이다).
        /// </summary>
        internal const int Hazard = 100;
        /// <summary>
        /// 기믹 경고(공통 위험 예보)를 읽나(설계 §12 GH6). 평소에는 켠다. 결정 내보내기의 -TacHazard 0만 끈다.
        /// 끄면 예보를 만들지 않고, 결정과 기록이 기믹 읽기를 넣기 전과 같다.
        /// </summary>
        internal static bool ReadHazards = true;
        /// <summary>걸음을 셀 수 없는 칸의 걸음. 동점 규칙에서 모두 같게 본다(<c>FAR</c>).</summary>
        internal const int Far = 1 << 20;
        /// <summary>대치 깨기: 칠 수 있었는데 아무도 치지 않은 턴마다 공격 의지에 더하는 값 ‰(<c>STALL_STEP</c>).</summary>
        internal const int StallStep = 100;
        /// <summary>대치 깨기로 더하는 몫의 상한 ‰(<c>STALL_CAP</c>).</summary>
        internal const int StallCap = 500;
        /// <summary>칠 수 있는 칸이 없는 유닛이 기다리는 거리: 상대의 3×3 바깥(<c>WAIT_DISTANCE</c>).</summary>
        internal const int WaitDistance = 2;

        /// <summary>둘레 여덟 칸(<c>RING</c>). 순서는 시뮬레이터와 같다(dx 먼저, 그 안에서 dy).</summary>
        internal static readonly (int dx, int dy)[] Ring =
        {
            (-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)
        };

        /// <summary>상하좌우 걸음. 순서는 시뮬레이터 <c>_walk</c>와 같다.</summary>
        internal static readonly (int dx, int dy)[] Cardinal = { (0, 1), (1, 0), (0, -1), (-1, 0) };

        /// <summary>표적 보정 %(<c>TARGET_BIAS</c>): 그 병종이 실제로 얼마나 노려지는가.</summary>
        internal static int TargetBias(CategoryKey category)
        {
            switch (category)
            {
                case CategoryKey.Cannon: return 175;
                case CategoryKey.Rider: return 135;
                case CategoryKey.Heavy: return 80;
                case CategoryKey.Main: return 90;
                default: return 100;
            }
        }

        /// <summary>병종 줄: λ에 곱하는 %(<c>CLASS_LOSS</c>).</summary>
        internal static int ClassLoss(CategoryKey category) =>
            category == CategoryKey.Cannon ? 120 : category == CategoryKey.Heavy ? 70 : 100;

        /// <summary>병종 줄: μ에 곱하는 %(<c>CLASS_TOGETHER</c>).</summary>
        internal static int ClassTogether(CategoryKey category) => category == CategoryKey.Rider ? 150 : 100;

        /// <summary>유닛 순서의 차례(<c>ORDER_TIER</c>). 쏠 수 있는 포병의 차례 1은 부르는 쪽이 정한다.</summary>
        internal static int OrderTier(CategoryKey category)
        {
            switch (category)
            {
                case CategoryKey.Heavy: return 2;
                case CategoryKey.Main: return 3;
                case CategoryKey.Boss: return 3;
                case CategoryKey.Rider: return 4;
                case CategoryKey.Cannon: return 5;
                default: return 3;
            }
        }

        /// <summary>이번 턴의 공격 의지 ‰: 기준 줄의 값 + 대치 깨기(시뮬레이터 <c>TacPolicy.will</c>).</summary>
        internal static int WillOf(int stall) => Will + Math.Min(StallCap, StallStep * stall);

        /// <summary>
        /// 피해가 그 유닛에게서 깎는 유닛 값 ‰. 쓰러지면 살아 있음 몫까지(시뮬레이터 <c>value_loss</c>).
        /// 나눗셈의 두 수는 모두 음이 아니다(앞 줄에서 0 이하를 돌려보낸다).
        /// </summary>
        internal static int ValueLoss(int hp, int maxHp, int damage)
        {
            if (damage <= 0 || hp <= 0 || maxHp <= 0) return 0;
            return HealthShare * Math.Min(damage, hp) / maxHp + (damage >= hp ? AliveShare : 0);
        }
    }

    /// <summary>성격 줄(시뮬레이터 <c>PERSONAS</c>): λ에 곱하는 %와 s에 곱하는 %. 조정하지 않는 값이다.</summary>
    internal sealed class TacPersona
    {
        internal static readonly TacPersona None = new TacPersona("none", 100, 100);
        internal static readonly TacPersona Reckless = new TacPersona("reckless", 50, 150);
        internal static readonly TacPersona Cautious = new TacPersona("cautious", 150, 70);

        /// <summary>결정 기록에 적는 이름(none · reckless · cautious).</summary>
        internal string Name { get; }
        /// <summary>λ에 곱하는 %.</summary>
        internal int LossRow { get; }
        /// <summary>s에 곱하는 %.</summary>
        internal int StepRow { get; }

        private TacPersona(string name, int lossRow, int stepRow)
        {
            Name = name;
            LossRow = lossRow;
            StepRow = stepRow;
        }

        /// <summary>적 AI 종류에서 성격을 고른다(설계 FP3: 종류 값 셋).</summary>
        internal static TacPersona Of(EnemyDecisionModel model)
        {
            switch (model)
            {
                case EnemyDecisionModel.TacticalReckless: return Reckless;
                case EnemyDecisionModel.TacticalCautious: return Cautious;
                default: return None;
            }
        }
    }
}
