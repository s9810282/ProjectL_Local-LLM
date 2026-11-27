using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation
{
    /// <summary>
    /// 유닛들이 함께 참조하는 공격 표시 묶음입니다. 투사체 부품을 참조하고, 종류는 투사체 부품의 타입에서 나옵니다
    /// (범용 연출 구조 설계 G4, 결정 Q-G4 A — 부품 없음 = 근접, 직선 투사체 = 직선, 곡사 투사체 = 곡사). 규칙이나 런타임 상태는 포함하지 않습니다.
    /// 공격 동작은 유닛 외형의 공격 클립 하나입니다. 옛 코드 모션 부품 칸(<c>codeMotion</c>)은 코드 모션과 함께 걷었습니다(포효 설계 RA8).
    /// </summary>
    [CreateAssetMenu(fileName = "CombatAttackPresentation", menuName = "ProjectL/Database/View/Combat Attack Presentation")]
    internal sealed class CombatAttackPresentationSO : ScriptableObject
    {
        [Header("전달")]
        [Tooltip("투사체 부품입니다. 직선(Straight)·곡사(Arc) 투사체 SO를 넣습니다. 비우면 근접(투사체 없음)입니다.")]
        [SerializeField] private CombatProjectileSO projectile;

        [Header("큐")]
        [Tooltip("공격 칸의 연출 큐입니다(이펙트·흔들림). 공격 소리는 여러 유닛이 같이 쓰는 이 묶음이 아니라 유닛 외형의 \"전투 소리\" 줄입니다. 착탄·몸 접촉 이펙트는 이펙트 큐의 시점 Contact·Every·자리 Contact로 둡니다(지연 0, 근접은 맞은 대상 몸). "
            + "Event1~5는 공격 본 단계 몸 클립에 그 표식(ClipEvent~ClipEvent5)이 있는 유닛만 씁니다. 공격당 한 번은 Contact·FirstHit입니다. "
            + "이벤트 지점(ActorEventPoint)은 이벤트 컴포넌트 Event Points의 번호(Event Point, 기본 0)와 회전(지점·행위자)을 고릅니다. 클립 이벤트 번호와 별개입니다.")]
        [SerializeField] private CombatAttackCueInput cues = new();

        // 옛 칸(kind·투사체 값·발사 반동·곡사·근접 값)은 부품 SO로 옮겼고(범용 연출 구조 계획 Gb.3·Gb.8), 코드 모션 부품 칸은 걷었다(포효 설계 RA8).
        // 에셋 YAML의 옛 키는 Unity가 다시 저장할 때 지운다.

        /// <summary>
        /// 매번 새 불변 값을 만듭니다. 종류는 투사체 부품에서 정합니다.
        /// 수 값 조건의 원본은 값 객체 생성자이고, 여기서는 실패에 에셋·부품 이름을 붙입니다(범용 연출 구조 설계 G8).
        /// </summary>
        /// <exception cref="InvalidOperationException">값이 규칙에 맞지 않을 때입니다(부트의 DB 생성이 멈춥니다).</exception>
        internal CombatAttackPresentationData CreateData()
        {
            CombatAttackPresentationKind kind = projectile != null ? projectile.Kind : CombatAttackPresentationKind.Melee;

            // 부품 타입마다 가진 칸이 다르므로 값은 여기 한 곳에서 꺼냅니다. 그 종류에 없는 칸은 0입니다(값 객체가 읽지 않음).
            var straight = projectile as CombatStraightProjectileSO;
            var arc = projectile as CombatArcProjectileSO;
            try
            {
                return new CombatAttackPresentationData(
                    kind,
                    projectile != null ? projectile.Prefab : null,
                    projectile != null ? projectile.ReadEasing() : CombatProjectileEasing.Linear,
                    straight != null ? straight.Speed : 0f,
                    straight != null ? straight.Height : 0f,
                    arc != null ? arc.FlightDuration : 0f,
                    arc != null ? arc.ArcHeightInCells : 0f,
                    arc != null ? arc.SpinDegreesPerSecond : Vector3.zero,
                    cues: (cues ?? throw new ArgumentException("공격 큐 칸이 없습니다.", nameof(cues))).ToCues(),
                    // 투사체 소리는 투사체 부품이 주인입니다(투사체·피격 소리 설계 PS1). 근접(부품 없음)은 -1 = 소리 없음입니다.
                    impactSoundPreset: projectile != null ? projectile.ImpactSoundPreset : -1,
                    impactSoundDelay: projectile != null ? projectile.ImpactSoundDelay : 0f,
                    flightSoundPreset: projectile != null ? projectile.FlightSoundPreset : -1,
                    flightSoundDelay: projectile != null ? projectile.FlightSoundDelay : 0f,
                    arcRotationMode: arc != null ? arc.RotationMode : CombatArcRotationMode.Spin);
            }
            catch (ArgumentException e)
            {
                throw Invalid(e.ParamName, e.Message, kind, e);
            }
        }

        private InvalidOperationException Invalid(string field, string reason, CombatAttackPresentationKind kind, Exception inner = null)
        {
            return new InvalidOperationException(
                $"[CombatAttackPresentationSO] Invalid {field}: {reason}. Kind: {kind}, Asset: {name}, "
                + $"Projectile: {(projectile != null ? projectile.name : "없음")}",
                inner);
        }
    }
}
