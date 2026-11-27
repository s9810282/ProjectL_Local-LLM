using System;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 사건 Presenter의 연출 값 묶음입니다(View 3라운드 W9-3, 결정 Q-V27 A). 운영 값의 원본은 View DB 설정 표입니다(<see cref="From"/>).
    /// 값 조건 검사는 이 생성자 한 곳에서 하며 설정 표의 조건 함수를 부릅니다. 소리 프리셋은 값이 아니라 표 조회라 여기 두지 않습니다.
    /// 이 생성자를 부르는 곳은 <see cref="From"/> 하나라(운영·특성 확인 표시 모두), 선택 인자(fallMotion·stepLook·leapMotion)도 늘 설정 값으로 채워집니다.
    /// </summary>
    internal sealed class CombatEventPresentationValues
    {
        /// <param name="stepSeconds">이동 한 걸음의 보간 시간입니다(유한한 양수).</param>
        /// <param name="enemyActionGapSeconds">적 행동 사이 간격입니다(유한한 0 이상).</param>
        /// <param name="enemyTurnGapSeconds">적 턴 사이 간격입니다(유한한 0 이상).</param>
        /// <param name="movementTurnSeconds">이동 전 회전·도착 뒤 방향 복귀 시간입니다(유한한 0 이상).</param>
        /// <param name="abilityMotion">소환 등장 동작 값입니다(포효는 보스 공격 클립으로 침, 포효 설계 RA5).</param>
        /// <param name="cameraMotion">포효 줌·흔들림과 기차 흔들림·줌 값입니다(피격·사망 흔들림은 반응 묶음 큐, 범용 연출 구조 설계 G7). "연출 없음"은 <see cref="CombatCameraMotionSettings.None"/>입니다.</param>
        /// <param name="stepClimbHop">높이가 다른 칸 사이 걸음의 뜀 높이입니다(유한한 0 이상).</param>
        /// <param name="flungStepSeconds">날려 가는 밀림(작렬)의 한 칸 시간입니다(유한한 양수, 작렬 View 설계 CV5).</param>
        /// <param name="fallMotion">낭떠러지 추락 연출 값입니다(임시). 넘기지 않으면 바로 끝나는 값(<see cref="CombatFallMotionSettings.Instant"/>)이고,
        /// 운영 조립(<see cref="From"/>)은 늘 설정 값을 넘깁니다.</param>
        /// <param name="stepLook">자발 이동의 걸음 모양과 뛰기 값입니다(걸음 모양 설계 ST4). 넘기지 않으면 걷기(<see cref="CombatStepLookSettings.Walk"/>, 지금과 같음)이고,
        /// 운영 조립(<see cref="From"/>)은 늘 설정 값을 넘깁니다.</param>
        /// <param name="leapMotion">실제 뛰어넘기 발동 구간 전체의 시간·높이입니다. 생략하면 View 설정의 기본값을 씁니다.</param>
        internal CombatEventPresentationValues(float stepSeconds, float enemyActionGapSeconds, float enemyTurnGapSeconds,
            float movementTurnSeconds, CombatAbilityMotionSettings abilityMotion, CombatCameraMotionSettings cameraMotion,
            float stepClimbHop, float flungStepSeconds, CombatFallMotionSettings fallMotion = null, CombatStepLookSettings stepLook = null,
            CombatLeapMotionSettings leapMotion = null, EffectType pillarBreakEffect = EffectType.Empty, float pillarBreakMaxSeconds = 2f,
            CombatEventCues pillarCrushCues = null, float launchHopSeconds = .6f, float launchHopHeight = 1.5f, AnimationClip pillarCollapseClip = null, float pillarCollapseImpactSeconds = 1f, CombatEventCues pillarImpactCues = null,
            QuicksandPresentationSettingsData quicksand = null, FumarolePresentationSettingsData fumarole = null, float pillarDebrisSwapSeconds = 0f)
        {
            // 순서는 옛 사건 Presenter 생성자와 같습니다. 여러 값이 함께 잘못됐을 때 먼저 알리는 값이 같습니다.
            ValidateStepSeconds(stepSeconds, nameof(stepSeconds));
            CombatPresentationSettingsData.ValidateStepClimbHop(stepClimbHop, nameof(stepClimbHop));
            CombatEnemyPresentationPacing.ValidateSeconds(movementTurnSeconds, nameof(movementTurnSeconds));
            CombatEnemyPresentationPacing.ValidateSeconds(enemyActionGapSeconds, nameof(enemyActionGapSeconds));
            CombatEnemyPresentationPacing.ValidateSeconds(enemyTurnGapSeconds, nameof(enemyTurnGapSeconds));
            ValidateStepSeconds(flungStepSeconds, nameof(flungStepSeconds));
            FlungStepSeconds = flungStepSeconds;
            StepSeconds = stepSeconds;
            EnemyActionGapSeconds = enemyActionGapSeconds;
            EnemyTurnGapSeconds = enemyTurnGapSeconds;
            MovementTurnSeconds = movementTurnSeconds;
            AbilityMotion = abilityMotion ?? throw new ArgumentNullException(nameof(abilityMotion));
            CameraMotion = cameraMotion ?? throw new ArgumentNullException(nameof(cameraMotion));
            StepClimbHop = stepClimbHop;
            FallMotion = fallMotion ?? CombatFallMotionSettings.Instant;
            StepLook = stepLook ?? CombatStepLookSettings.Walk;
            LeapMotion = leapMotion ?? CombatLeapMotionSettings.Default;
            ValidateStepSeconds(pillarBreakMaxSeconds, nameof(pillarBreakMaxSeconds));
            PillarBreakEffect = pillarBreakEffect;
            PillarBreakMaxSeconds = pillarBreakMaxSeconds;
            PillarCrushCues = pillarCrushCues ?? NoCues;
            PillarCollapseClip = pillarCollapseClip;
            CombatPresentationValueRules.RequireNonNegative(pillarCollapseImpactSeconds, nameof(pillarCollapseImpactSeconds));
            PillarCollapseImpactSeconds = pillarCollapseImpactSeconds;
            PillarImpactCues = pillarImpactCues ?? NoCues;
            // 기본값 0 = 닿는 순간에 바꿈(처리기가 닿는 시각 이상으로 맞춤). 운영 조립(From)은 늘 설정 값을 넘깁니다 — 기본값 원본은 설정 SO 한 곳입니다(2026-11-22 검토 L5).
            CombatPresentationValueRules.RequireNonNegative(pillarDebrisSwapSeconds, nameof(pillarDebrisSwapSeconds));
            PillarDebrisSwapSeconds = pillarDebrisSwapSeconds;
            ValidateStepSeconds(launchHopSeconds, nameof(launchHopSeconds));
            if (!float.IsFinite(launchHopHeight) || launchHopHeight < 0f)
                throw new ArgumentOutOfRangeException(nameof(launchHopHeight), launchHopHeight, "용암 분출 착지 호 높이는 0 이상의 유한한 값이어야 합니다.");
            LaunchHopSeconds = launchHopSeconds;
            LaunchHopHeight = launchHopHeight;
            Quicksand = quicksand;
            Fumarole = fumarole;
        }

        internal float StepSeconds { get; }
        internal float EnemyActionGapSeconds { get; }
        internal float EnemyTurnGapSeconds { get; }
        internal float MovementTurnSeconds { get; }
        internal CombatAbilityMotionSettings AbilityMotion { get; }
        internal CombatCameraMotionSettings CameraMotion { get; }
        internal float StepClimbHop { get; }
        /// <summary>날려 가는 밀림(작렬)의 한 칸 시간입니다. 걸음 모양 표가 읽습니다.</summary>
        internal float FlungStepSeconds { get; }
        internal CombatFallMotionSettings FallMotion { get; }
        internal CombatStepLookSettings StepLook { get; }
        internal CombatLeapMotionSettings LeapMotion { get; }
        /// <summary>부서진 기둥 칸에 낼 이펙트입니다. Empty면 없음입니다(기둥·플랫폼 View 설계 PP3).</summary>
        internal EffectType PillarBreakEffect { get; }
        /// <summary>기둥 파괴 이펙트 끝을 기다리는 최대 시간입니다(초).</summary>
        internal float PillarBreakMaxSeconds { get; }
        /// <summary>기둥 모델 사본에 재생하는 붕괴 클립입니다. null이면 옛 이펙트 대기 방식입니다(2026-11-21 사용자).</summary>
        internal AnimationClip PillarCollapseClip { get; }
        /// <summary>붕괴 클립에서 기둥이 땅에 닿는 시각입니다(초). 기둥 파괴 사건이 이때 끝납니다.</summary>
        internal float PillarCollapseImpactSeconds { get; }
        /// <summary>무너진 기둥이 땅에 닿는 순간 영향 칸마다 내는 큐입니다(설정 표 pillarImpactCues). 없으면 빈 묶음입니다.</summary>
        internal CombatEventCues PillarImpactCues { get; }
        /// <summary>붕괴 클립에서 모델을 지우고 잔해로 바꾸는 시각입니다(설정 표 pillarDebrisSwapSeconds).</summary>
        internal float PillarDebrisSwapSeconds { get; }
        /// <summary>기둥에 깔린 유닛의 사망에 덧붙이는 큐입니다(설정 표 pillarCrushCues). 없으면 빈 묶음입니다.</summary>
        internal CombatEventCues PillarCrushCues { get; }
        /// <summary>용암 분출이 날린 착지 한 번의 시간입니다(초, 용암 분출 표현 표). 걸음 모양 표가 읽습니다.</summary>
        internal float LaunchHopSeconds { get; }
        /// <summary>용암 분출이 날린 착지 호의 꼭대기 높이입니다(용암 분출 표현 표).</summary>
        internal float LaunchHopHeight { get; }
        /// <summary>
        /// 모래지옥 연출 설정입니다(모래지옥 지형 외형의 기본 모습, 모래지옥 View 계획 TP-1). 지형 외형 표에 모래지옥 줄이 없으면 null이고,
        /// 그때 모래지옥 처리기는 연출 없이 사실만 반영합니다.
        /// </summary>
        internal QuicksandPresentationSettingsData Quicksand { get; }
        /// <summary>
        /// 분기공 연출 설정입니다(분기공 지형 외형의 기본 모습, 분기공 View 계획 TP-3). 지형 외형 표에 분기공 줄이 없으면 null이고,
        /// 그때 분기공 처리기는 연출 없이 지나갑니다.
        /// </summary>
        internal FumarolePresentationSettingsData Fumarole { get; }

        private static readonly CombatEventCues NoCues = new(null, null, null);

        /// <summary>설정 표 값으로 만듭니다. 표시 Factory가 부르고, 기차 재생도 같은 카메라 연출 값(<see cref="CameraMotion"/>)을 씁니다.</summary>
        /// <param name="lavaEruption">용암 분출 표현 표입니다. 착지 호 값을 읽습니다(용암 분출 View 계획 TP-4).</param>
        /// <param name="terrains">지형 외형 표입니다. 모래지옥·분기공 줄의 연출 설정을 읽습니다(모래지옥 View 계획 TP-1, 분기공 View 계획 TP-3). 줄이 없으면 그 값은 null입니다.</param>
        internal static CombatEventPresentationValues From(CombatPresentationSettingsData settings, LavaEruptionVisualData lavaEruption,
            ITerrainVisualTableQuery terrains)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (lavaEruption == null) throw new ArgumentNullException(nameof(lavaEruption));
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            QuicksandPresentationSettingsData quicksand = terrains.TryGetTerrainVisual(TerrainContentKind.Quicksand, out TerrainVisualData visual)
                ? visual.QuicksandPresentation
                : null;
            FumarolePresentationSettingsData fumarole = terrains.TryGetTerrainVisual(TerrainContentKind.Fumarole, out TerrainVisualData vent)
                ? vent.FumarolePresentation
                : null;
            return new CombatEventPresentationValues(settings.MovementStepSeconds, settings.EnemyActionGapSeconds,
                settings.EnemyTurnGapSeconds, settings.MovementTurnSeconds, CombatAbilityMotionSettings.From(settings),
                CombatCameraMotionSettings.From(settings), settings.StepClimbHop, settings.FlungStepSeconds, CombatFallMotionSettings.From(settings),
                CombatStepLookSettings.From(settings), CombatLeapMotionSettings.From(settings), settings.PillarBreakEffect, settings.PillarBreakMaxSeconds,
                settings.PillarCrushCues, lavaEruption.LaunchHopSeconds, lavaEruption.LaunchHopHeight, settings.PillarCollapseClip, settings.PillarCollapseImpactSeconds, settings.PillarImpactCues,
                quicksand, fumarole, settings.PillarDebrisSwapSeconds);
        }

        /// <summary>
        /// 이동 한 걸음의 연출 시간 조건입니다(유한한 양수). 조건 원본은 View DB 설정 표 한 곳이며(연출 조립 설계 §9 I-5),
        /// 설정 검사와 이 생성자가 같은 조건을 씁니다(구조 개선 SV1).
        /// </summary>
        internal static void ValidateStepSeconds(float seconds, string name) =>
            CombatPresentationSettingsData.ValidateStepSeconds(seconds, name);
    }
}
